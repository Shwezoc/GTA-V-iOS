using System;
using System.Text;
using SHWEZOV.RP.Core;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Read-only VPORT diagnostics. Tracks differential changes in candidate phone
/// globals after INPUT_PHONE, alongside periodic state and app-table snapshots.
/// </summary>
public sealed class NativeIfruitProbe
{
    private const int PhoneOwnerIndex = 21649;
    private const int PhoneStateGlobal = 21611; // Legacy b3889: Global_21610.f_1
    private const int SelectedAppGlobal = PhoneOwnerIndex + 3;
    private const int PhoneScaleformHandleGlobal = 21630;
    private const int CellphoneFlagsGlobal = 9502;
    private const int AppTableBase = 9509;
    private const int GridMapBase = 10050;
    private const int GridUsedBase = 10087;
    private const int GridPageGlobal = 10124;
    private const int GridSelectionGlobal = PhoneOwnerIndex - 20;
    private const int AppStride = 15;
    private static readonly int[] CandidateSlots = { 19, 18, 22, 12, 8, 6 };

    private int _lastState = int.MinValue;
    private int _lastSelected = int.MinValue;
    private int _lastScaleform = int.MinValue;
    private DateTime _lastReport = DateTime.MinValue;
    private DateTime _rawScanUntil = DateTime.MinValue;
    private DateTime _lastRawScan = DateTime.MinValue;
    private const int PhoneControl = 27; // INPUT_PHONE
    private const int RawScanLimit = 256;

    public string? Poll()
    {
        try
        {
            int owner = Read(PhoneOwnerIndex);
            int state = Read(PhoneStateGlobal);
            int selected = Read(SelectedAppGlobal);
            int scaleform = Read(PhoneScaleformHandleGlobal);

            // Capture the initial (normally phone-closed) baseline before the user opens iFruit.
            if (_previousRawSnapshot == null)
                CaptureRawDifferences();

            bool phonePressed =
                Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, PhoneControl) ||
                Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, PhoneControl);
            if (phonePressed)
            {
                _rawScanUntil = DateTime.UtcNow.AddSeconds(4);
                FileLogger.Info("IFRUIT-INPUT", "INPUT_PHONE pressed; starting read-only global scan for 4 seconds");
            }

            bool changed = state != _lastState ||
                           selected != _lastSelected ||
                           scaleform != _lastScaleform;
            DateTime now = DateTime.UtcNow;
            bool refresh = now >= _lastReport.AddSeconds(2);
            bool scanDue = now <= _rawScanUntil &&
                           now >= _lastRawScan.AddMilliseconds(250);

            _lastState = state;
            _lastSelected = selected;
            _lastScaleform = scaleform;
            if (!changed && !refresh && !scanDue && !phonePressed)
                return null;

            if (changed || refresh || phonePressed)
            {
                _lastReport = now;
                var report = new StringBuilder(1200);
                report.Append("owner=").Append(owner)
                      .Append(" state=").Append(state)
                      .Append(" selected=").Append(selected)
                      .Append(" scaleform=").Append(scaleform)
                      .Append(" flags=").Append(Read(CellphoneFlagsGlobal))
                      .Append(" page=").Append(Read(GridPageGlobal))
                      .Append(" highlight=").Append(Read(GridSelectionGlobal))
                      .Append(" | PHONE_WINDOW");
                for (int index = 21600; index <= 21635; index++)
                    report.Append(' ').Append(index).Append('=').Append(Read(index));

                report.Append(" | APP_ROWS");
                foreach (int slot in CandidateSlots)
                {
                    report.Append(" slot").Append(slot).Append("=[");
                    for (int field = 0; field < AppStride; field++)
                    {
                        if (field > 0) report.Append(',');
                        report.Append(Read(AppField(slot, field)));
                    }
                    report.Append(']');
                }

                report.Append(" | GRID");
                for (int cell = 0; cell < 9; cell++)
                {
                    report.Append(" c").Append(cell).Append('=')
                          .Append(Read(GridMapBase + 1 + cell)).Append('/')
                          .Append(Read(GridUsedBase + 1 + cell));
                }
                FileLogger.Info("IFRUIT-SNAPSHOT", report.ToString());
            }

            if (scanDue)
            {
                _lastRawScan = now;
                DumpNonZeroWindow(21580, 21740, "PHONE_STRUCT");
                DumpNonZeroWindow(9480, 10220, "PHONE_APPS");
            }

            return null;
        }
        catch (Exception ex)
        {
            return "READ-ERROR " + ex.GetType().FullName + ": " + ex.Message;
        }
    }

    private void DumpNonZeroWindow(int first, int last, string label)
    {
        var values = new StringBuilder(2048);
        int found = 0;
        int omitted = 0;
        for (int index = first; index <= last; index++)
        {
            int value = Read(index);
            if (value == 0) continue;
            if (found < RawScanLimit)
            {
                if (found > 0) values.Append(' ');
                values.Append(index).Append('=').Append(value);
                found++;
            }
            else omitted++;
        }

        FileLogger.Info("IFRUIT-RAWSCAN",
            label + " range=" + first + ".." + last +
            " nonzero=" + (found + omitted) +
            " values=[" + values + "]" +
            (omitted > 0 ? " truncated=" + omitted : ""));
    }

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
