using System;
using System.Text;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Live, read-only iFruit probe for Legacy b3889. It waits for the phone
/// state machine to become active before reporting values; startup zeroes
/// are not treated as a successful compatibility check.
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

    /// <summary>
    /// Returns a diagnostic only when the phone enters a useful state or
    /// the selected app changes. No writes are made to game memory.
    /// </summary>
    public string? Poll()
    {
        try
        {
            int owner = Read(PhoneOwnerIndex);
            int state = Read(PhoneStateGlobal);
            int selected = Read(SelectedAppGlobal);
            int scaleform = Read(PhoneScaleformHandleGlobal);

            string? report = null;
            if (state == 6 && _lastState != 6)
            {
                report = BuildHomeReport(owner, state, selected, scaleform);
            }
            else if ((state == 7 || state == 8) &&
                     (state != _lastState || selected != _lastSelected))
            {
                report = BuildAppReport(owner, state, selected, scaleform);
            }

            _lastState = state;
            _lastSelected = selected;
            return report;
        }
        catch (Exception ex)
        {
            // Avoid repeating a persistent read error every frame.
            if (_lastState == int.MinValue)
            {
                _lastState = -1;
                return "iFruit live probe unavailable: " + ex.GetType().Name;
            }
            return null;
        }
    }

    private static string BuildHomeReport(int owner, int state, int selected, int scaleform)
    {
        int page = Read(GridPageGlobal);
        int highlight = Read(GridSelectionGlobal);
        var slots = new StringBuilder();
        foreach (int slot in CandidateSlots)
        {
            int pos = Read(AppField(slot, 4));
            int appPage = Read(AppField(slot, 11));
            int icon = Read(AppField(slot, 10));
            if (slots.Length > 0) slots.Append(',');
            slots.Append(slot).Append(':').Append(pos).Append('/').Append(appPage).Append('/').Append(icon);
        }

        var grid = new StringBuilder();
        for (int cell = 0; cell < 9; cell++)
        {
            if (cell > 0) grid.Append(',');
            grid.Append(Read(GridMapBase + 1 + cell)).Append('/')
                .Append(Read(GridUsedBase + 1 + cell));
        }

        return $"iFruit HOME s={state} own={owner} sf={scaleform} sel={selected} page={page} hi={highlight} rows[{slots}] grid[{grid}]";
    }

    private static string BuildAppReport(int owner, int state, int selected, int scaleform)
    {
        int flags = Read(CellphoneFlagsGlobal);
        int slot = Array.IndexOf(CandidateSlots, selected) >= 0 ? selected : -1;
        string row = slot < 0
            ? "row=not-addon"
            : $"row={slot}:pos={Read(AppField(slot, 4))},page={Read(AppField(slot, 11))},icon={Read(AppField(slot, 10))},hash={Read(AppField(slot, 9))}";
        return $"iFruit APP s={state} own={owner} sf={scaleform} selected={selected} load23={((flags >> 23) & 1)} {row}";
    }

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
