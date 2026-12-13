using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;
using SHWEZOV.RP.Systems;

namespace SHWEZOV.RP.UI;

// Kept as the RP page contract while pages are migrated into native iFruit.
public enum PhonePage
{
    Bank, Character, Contacts, Messages, Transport, Housing, Jobs, Gps, Social, Police, Crime, Life, Settings
}

/// <summary>
/// HUD-only renderer. GTA V owns the real iFruit phone: opening, animation,
/// screen rendering and dismissal are never intercepted or replaced here.
/// </summary>
public sealed class UiRenderer
{
    private readonly RPState _s;

    public UiRenderer(RPState state) => _s = state;

    // Compatibility overload for Runtime while the native iFruit app host is
    // being implemented. The callbacks are intentionally not used by a fake UI.
    public UiRenderer(RPState state, Action<PhonePage, int> activate, Action save) => _s = state;

    public void Tick()
    {
        // Native iFruit registration/update will be driven by its own adapter.
    }

    public void DrawHud(string notification)
    {
        string clock = Function.Call<int>(Hash.GET_CLOCK_HOURS).ToString("00") + ":" +
                       Function.Call<int>(Hash.GET_CLOCK_MINUTES).ToString("00");
        Rect(0.885f, 0.091f, 0.205f, 0.145f, 8, 10, 15, 210);
        Text("SHWEZOV", 0.795f, 0.038f, 0.34f, 245, 247, 250);
        Text(clock + "  |  SAN ANDREAS", 0.795f, 0.077f, 0.23f, 170, 180, 195);
        Text($"CASH {EconomySystem.Money(_s.Economy.Cash)}", 0.795f, 0.105f, 0.24f, 110, 225, 175);
        Text($"BANK {EconomySystem.Money(_s.Economy.Bank)}", 0.795f, 0.132f, 0.22f, 190, 200, 215);
        Text($"HP {_s.Life.Health}  FOOD {_s.Life.Hunger}  WATER {_s.Life.Thirst}  ENERGY {_s.Life.Energy}",
             0.795f, 0.157f, 0.145f, 170, 185, 195);
        if (!string.IsNullOrEmpty(notification))
        {
            Rect(0.5f, 0.925f, 0.46f, 0.042f, 8, 10, 15, 220);
            Text(notification, 0.29f, 0.912f, 0.23f, 245, 245, 248);
        }
    }

    private static void Rect(float x, float y, float w, float h, int r, int g, int b, int a) =>
        Function.Call(Hash.DRAW_RECT, x, y, w, h, r, g, b, a);

    private static void Text(string value, float x, float y, float scale, int r, int g, int b)
    {
        Function.Call(Hash.SET_TEXT_FONT, 0);
        Function.Call(Hash.SET_TEXT_SCALE, 0f, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, 255);
        Function.Call(Hash.SET_TEXT_OUTLINE);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, value);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
    }
}
