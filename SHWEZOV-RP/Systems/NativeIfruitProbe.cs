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
    private const ulong GetMobilePhoneRenderIdHash = 0xB4A53E05F68B6FA1;
    private const int RawScanIntervalMs = 250;
    private const int RawScanDurationSeconds = 15;
    private const int RawScanLimit = 180;
    private const int AppsFirst = 9480;
    private const int AppsLast = 10220;
    private const int PhoneFirst = 21580;
    private const int PhoneLast = 21740;
    private int[]? _previousRawSnapshot;

    public string? Poll()
    {
        try
        {
            int owner = Read(PhoneOwnerIndex);
            int state = Read(PhoneStateGlobal);
            int selected = Read(SelectedAppGlobal);
            int scaleform = Read(PhoneScaleformHandleGlobal);
            int nativeRenderId = Function.Call<int>((Hash)GetMobilePhoneRenderIdHash);

            // Capture the initial (normally phone-closed) baseline before the user opens iFruit.
            if (_previousRawSnapshot == null)
                CaptureRawDifferences();

            bool phonePressed =
                Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, PhoneControl) ||
                Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, PhoneControl);
            if (phonePressed)
            {
                _rawScanUntil = DateTime.UtcNow.AddSeconds(RawScanDurationSeconds);
                FileLogger.Info("IFRUIT-INPUT", "INPUT_PHONE pressed; starting 15-second read-only differential scan (9480..10220, 21580..21740)");
            }

            bool changed = state != _lastState ||
                           selected != _lastSelected ||
                           scaleform != _lastScaleform;
            DateTime now = DateTime.UtcNow;
            bool refresh = now >= _lastReport.AddSeconds(2);
            bool scanDue = now <= _rawScanUntil &&
                           now >= _lastRawScan.AddMilliseconds(RawScanIntervalMs);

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
                      .Append(" scaleformGlobal=").Append(scaleform)
                      .Append(" nativeRenderId=").Append(nativeRenderId)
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
                if (nativeRenderId != 0 || state != 0 || scaleform != 0)
                    FileLogger.Info("IFRUIT-NATIVE", "GET_MOBILE_PHONE_RENDER_ID=" + nativeRenderId + " legacyState=" + state + " legacyScaleform=" + scaleform);
            }

            if (scanDue)
            {
                _lastRawScan = now;
                CaptureRawDifferences();
            }

            return null;
        }
        catch (Exception ex)
        {
            return "READ-ERROR " + ex.GetType().FullName + ": " + ex.Message;
        }
    }

    private void CaptureRawDifferences()
    {
        int appsLength = AppsLast - AppsFirst + 1;
        int phoneLength = PhoneLast - PhoneFirst + 1;
        var current = new int[appsLength + phoneLength];

        for (int i = 0; i < appsLength; i++)
            current[i] = Read(AppsFirst + i);
        for (int i = 0; i < phoneLength; i++)
            current[appsLength + i] = Read(PhoneFirst + i);

        if (_previousRawSnapshot == null)
        {
            _previousRawSnapshot = current;
            FileLogger.Info("IFRUIT-DIFF",
                "baseline captured; apps=" + AppsFirst + ".." + AppsLast +
                " phone=" + PhoneFirst + ".." + PhoneLast);
            return;
        }

        var changes = new StringBuilder(2048);
        int changed = 0;
        int omitted = 0;
        for (int i = 0; i < current.Length; i++)
        {
            if (current[i] == _previousRawSnapshot[i]) continue;
            int index = i < appsLength
                ? AppsFirst + i
                : PhoneFirst + (i - appsLength);
            if (changed < RawScanLimit)
            {
                if (changed > 0) changes.Append(' ');
                changes.Append(index).Append(':')
                       .Append(_previousRawSnapshot[i]).Append("->")
                       .Append(current[i]);
                changed++;
            }
            else omitted++;
        }

        if (changed > 0 || omitted > 0)
        {
            FileLogger.Info("IFRUIT-DIFF",
                "changed=" + (changed + omitted) +
                " values=[" + changes + "]" +
                (omitted > 0 ? " truncated=" + omitted : ""));
        }

        _previousRawSnapshot = current;
    }

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
