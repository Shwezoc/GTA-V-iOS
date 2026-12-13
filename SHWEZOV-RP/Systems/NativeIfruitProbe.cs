using System;
using System.Text;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Read-only VPORT diagnostics. Dumps raw phone globals, candidate app rows,
/// and the complete 3x3 home-grid map to the root log every two seconds.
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
            bool refresh = DateTime.UtcNow >= _lastReport.AddSeconds(2);

            _lastState = state;
            _lastSelected = selected;
            _lastScaleform = scaleform;
            if (!changed && !refresh && _lastReport != DateTime.MinValue)
                return null;

            _lastReport = DateTime.UtcNow;
            var report = new StringBuilder(1200);
            report.Append("owner=").Append(owner)
                  .Append(" state=").Append(state)
                  .Append(" selected=").Append(selected)
                  .Append(" scaleform=").Append(scaleform)
                  .Append(" flags=").Append(Read(CellphoneFlagsGlobal))
                  .Append(" page=").Append(Read(GridPageGlobal))
                  .Append(" highlight=").Append(Read(GridSelectionGlobal));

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

            return report.ToString();
        }
        catch (Exception ex)
        {
            return "READ-ERROR " + ex.GetType().FullName + ": " + ex.Message;
        }
    }

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
