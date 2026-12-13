using System;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Read-only compatibility probe for GTA V Legacy build b3889.
/// It deliberately performs no writes to the game's global memory.
/// </summary>
public sealed class NativeIfruitProbe
{
    // GTA V Legacy Online 1.73 / game build b3889 indices.
    private const int PhoneOwnerIndex = 21649;
    private const int PhoneStateGlobal = PhoneOwnerIndex + 1;
    private const int SelectedAppGlobal = PhoneOwnerIndex + 3;
    private const int PhoneScaleformHandleGlobal = 21630;

    public string ReadSnapshot()
    {
        try
        {
            int owner = GlobalVariable.Get(PhoneOwnerIndex).Read<int>();
            int state = GlobalVariable.Get(PhoneStateGlobal).Read<int>();
            int selected = GlobalVariable.Get(SelectedAppGlobal).Read<int>();
            int scaleform = GlobalVariable.Get(PhoneScaleformHandleGlobal).Read<int>();

            bool plausible = owner >= 0 && owner <= 2 &&
                             state >= 0 && state <= 12 &&
                             selected >= -1 && selected < 64 &&
                             scaleform >= 0;

            return plausible
                ? $"iFruit globals OK • owner={owner} state={state} app={selected} sf={scaleform}"
                : $"iFruit globals readable, values unusual • owner={owner} state={state} app={selected} sf={scaleform}";
        }
        catch (Exception ex)
        {
            return "iFruit globals unavailable • " + ex.GetType().Name + ": " + ex.Message;
        }
    }
}
