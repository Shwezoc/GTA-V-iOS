using System;
using System.Text;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Read-only live diagnostics. Does not assume Legacy phone state values are
/// identical on VPORT; reports every observed state/Scaleform transition.
/// </summary>
public sealed class NativeIfruitProbe
{
    private const int PhoneOwnerIndex = 21649;
    private const int PhoneStateGlobal = PhoneOwnerIndex + 1;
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

    /// <summary>
    /// Reports first snapshot, every phone-state/Scaleform transition, and
    /// periodic snapshots while the phone Scaleform is alive.
    /// </summary>
    public string? Poll()
    {
        try
        {
            int owner = Read(PhoneOwnerIndex);
            int state = Read(PhoneStateGlobal);
            int selected = Read(SelectedAppGlobal);
            int scaleform = Read(PhoneScaleformHandleGlobal);

            bool changed = state != _lastState ||
                           selected != _lastSelected ||
                           scaleform != _lastScaleform;
            bool phoneAlive = scaleform != 0 || state != 0;
            bool refresh = phoneAlive && DateTime.UtcNow >= _lastReport.AddSeconds(1.5);

            _lastState = state;
            _lastSelected = selected;
            _lastScaleform = scaleform;

            if (!changed && !refresh && _lastReport != DateTime.MinValue)
                return null;

            _lastReport = DateTime.UtcNow;
            var report = new StringBuilder();
            report.Append("iFruit probe state=").Append(state)
                  .Append(" owner=").Append(owner)
                  .Append(" selected=").Append(selected)
                  .Append(" sf=").Append(scaleform);

            if (state == 6)
                AppendHomeSnapshot(report);
            else if (state == 7 || state == 8)
                AppendAppSnapshot(report, selected);

            return report.ToString();
        }
        catch (Exception ex)
        {
            if (_lastReport == DateTime.MinValue)
                _lastReport = DateTime.UtcNow;
            return "iFruit probe read failed: " + ex.GetType().Name;
        }
    }

    private static void AppendHomeSnapshot(StringBuilder report)
    {
        report.Append(" page=").Append(Read(GridPageGlobal))
              .Append(" highlight=").Append(Read(GridSelectionGlobal));

        foreach (int slot in CandidateSlots)
        {
            report.Append(" [").Append(slot).Append(':')
                  .Append(Read(AppField(slot, 4))).Append('/')
                  .Append(Read(AppField(slot, 11))).Append('/')
                  .Append(Read(AppField(slot, 10))).Append(']');
        }

        int cell = Read(GridSelectionGlobal);
        if (cell >= 0 && cell < 9)
            report.Append(" map=").Append(Read(GridMapBase + 1 + cell))
                  .Append(" used=").Append(Read(GridUsedBase + 1 + cell));
    }

    private static void AppendAppSnapshot(StringBuilder report, int selected)
    {
        int flags = Read(CellphoneFlagsGlobal);
        report.Append(" load23=").Append((flags >> 23) & 1);
        if (Array.IndexOf(CandidateSlots, selected) >= 0)
        {
            report.Append(" row=").Append(selected)
                  .Append(" pos=").Append(Read(AppField(selected, 4)))
                  .Append(" page=").Append(Read(AppField(selected, 11)))
                  .Append(" icon=").Append(Read(AppField(selected, 10)))
                  .Append(" hash=").Append(Read(AppField(selected, 9)));
        }
    }

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
