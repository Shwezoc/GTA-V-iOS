using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;
using SHWEZOV.RP.Systems;

namespace SHWEZOV.RP.UI;

public enum PhonePage { Home, Bank, Wallet, Documents, Contacts, Messages, Transport, Housing, Jobs, Gps, Social, Police, Crime, Life, Settings, Character }

public sealed class UiRenderer
{
    private readonly Action<PhonePage, int> _activate; private readonly Action _save; private readonly RPState _s;
    private readonly string[] _apps = { "BANK", "WALLET", "GOV ID", "CONTACTS", "MESSAGES", "TRANSPORT", "HOUSING", "JOBS", "GPS", "SOCIAL", "POLICE", "CRIME", "LIFE", "SETTINGS", "PROFILE" };
    private PhonePage _page = PhonePage.Home; private bool _open; private int _selected;
    public UiRenderer(RPState state, Action<PhonePage, int> activate, Action save) { _s = state; _activate = activate; _save = save; }
    public void Tick()
    {
        if (Pressed(Control.Phone)) { _open = !_open; _page = PhonePage.Home; _selected = 0; }
        if (!_open) return;
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.Phone, true);
        if (Pressed(Control.FrontendCancel))
        {
            if (_page == PhonePage.Home) _open = false; else { _page = PhonePage.Home; _selected = 0; }
            return;
        }
        int count = Items().Length;
        if (Pressed(Control.FrontendUp)) _selected = (_selected - 1 + count) % count;
        if (Pressed(Control.FrontendDown)) _selected = (_selected + 1) % count;
        if (Pressed(Control.FrontendAccept))
        {
            if (_page == PhonePage.Home) { _page = (PhonePage)(_selected + 1); _selected = 0; }
            else if (_page == PhonePage.Settings && _selected == 0) _save();
            else _activate(_page, _selected);
        }
    }
    public void DrawHud(string notification)
    {
        string clock = Function.Call<int>(Hash.GET_CLOCK_HOURS).ToString("00") + ":" + Function.Call<int>(Hash.GET_CLOCK_MINUTES).ToString("00");
        Rect(0.885f, 0.091f, 0.205f, 0.145f, 8, 10, 15, 210);
        Text("SHWEZOV", 0.795f, 0.038f, 0.34f, 245, 247, 250);
        Text(clock + "  |  SAN ANDREAS", 0.795f, 0.077f, 0.23f, 170, 180, 195);
        Text($"CASH {EconomySystem.Money(_s.Economy.Cash)}", 0.795f, 0.105f, 0.24f, 110, 225, 175);
        Text($"BANK {EconomySystem.Money(_s.Economy.Bank)}", 0.795f, 0.132f, 0.22f, 190, 200, 215);
        Text($"HP {_s.Life.Health}  FOOD {_s.Life.Hunger}  WATER {_s.Life.Thirst}  ENERGY {_s.Life.Energy}", 0.795f, 0.157f, 0.145f, 170, 185, 195);
        if (!string.IsNullOrEmpty(notification)) { Rect(0.5f, 0.925f, 0.46f, 0.042f, 8, 10, 15, 220); Text(notification, 0.29f, 0.912f, 0.23f, 245, 245, 248); }
        if (_open) DrawPhone();
    }
    private void DrawPhone()
    {
        Rect(0.5f, 0.5f, 0.34f, 0.79f, 4, 5, 8, 248);
        Rect(0.5f, 0.125f, 0.34f, 0.07f, 15, 18, 24, 255);
        Text("SHWEZOV OS", 0.37f, 0.106f, 0.34f, 248, 248, 250);
        if (_page == PhonePage.Home) { DrawHomeGrid(); return; }
        Text(_page.ToString().ToUpperInvariant(), 0.37f, 0.205f, 0.24f, 100, 220, 180);
        var items = Items();
        for (int i = 0; i < items.Length; i++)
        {
            float y = 0.26f + i * (items.Length > 10 ? 0.038f : 0.052f);
            if (i == _selected) Rect(0.5f, y + 0.012f, 0.29f, 0.034f, 31, 45, 50, 255);
            Text((i == _selected ? "› " : "  ") + items[i], 0.37f, y, 0.235f, i == _selected ? 255 : 195, i == _selected ? 255 : 205, i == _selected ? 255 : 215);
        }
        Text("UP / DOWN SELECT   ACCEPT OPEN   BACK CLOSE", 0.37f, 0.86f, 0.15f, 125, 140, 155);
    }
    private void DrawHomeGrid()
    {
        string clock = Function.Call<int>(Hash.GET_CLOCK_HOURS).ToString("00") + ":" + Function.Call<int>(Hash.GET_CLOCK_MINUTES).ToString("00");
        Text(clock, 0.37f, 0.195f, 0.34f, 245, 247, 250);
        Text("PALETO BAY  •  SAN ANDREAS", 0.37f, 0.235f, 0.15f, 155, 175, 190);
        Text($"CASH {EconomySystem.Money(_s.Economy.Cash)}   BANK {EconomySystem.Money(_s.Economy.Bank)}", 0.37f, 0.265f, 0.15f, 110, 220, 175);

        string[] labels = { "BANK", "WALLET", "ID", "CONTACTS", "MESSAGES", "CARS", "HOME", "JOBS", "GPS", "SOCIAL", "POLICE", "CRIME", "LIFE", "SETTINGS", "PROFILE" };
        string[] glyphs = { "$", "W", "ID", "C", "SMS", "CAR", "H", "JOB", "GPS", "♥", "PD", "X", "+", "SET", "ME" };
        int[,] colors = {
            { 30, 115, 82 }, { 70, 90, 130 }, { 65, 105, 145 }, { 80, 95, 130 },
            { 45, 130, 105 }, { 100, 100, 110 }, { 140, 95, 70 }, { 75, 110, 90 },
            { 45, 110, 155 }, { 140, 75, 115 }, { 45, 85, 145 }, { 145, 70, 65 },
            { 80, 125, 85 }, { 80, 85, 95 }, { 110, 95, 145 }
        };
        for (int i = 0; i < labels.Length; i++)
        {
            int col = i % 4;
            int row = i / 4;
            float cx = 0.385f + col * 0.076f;
            float cy = 0.345f + row * 0.105f;
            if (i == _selected) Rect(cx, cy + 0.012f, 0.069f, 0.082f, 42, 58, 65, 245);
            Rect(cx, cy, 0.048f, 0.048f, colors[i, 0], colors[i, 1], colors[i, 2], 255);
            Text(glyphs[i], cx - 0.014f, cy - 0.014f, 0.18f, 250, 250, 252);
            Text(labels[i], cx - 0.027f, cy + 0.034f, 0.105f, 220, 225, 232);
        }
        Rect(0.5f, 0.79f, 0.30f, 0.075f, 22, 26, 34, 240);
        string[] dock = { "CONTACTS", "SMS", "GPS", "BANK" };
        for (int i = 0; i < dock.Length; i++)
        {
            float x = 0.395f + i * 0.071f;
            Rect(x, 0.785f, 0.045f, 0.045f, 35, 75, 90, 255);
            Text(dock[i], x - 0.021f, 0.811f, 0.09f, 230, 235, 240);
        }
        Text("UP / DOWN SELECT   ACCEPT OPEN   BACK CLOSE", 0.37f, 0.86f, 0.13f, 125, 140, 155);
    }

    private static bool Pressed(Control control) =>
        Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)control);

    private string[] Items() => _page switch
    {
        PhonePage.Home => _apps,
        PhonePage.Bank => new[] { "ACCOUNT BALANCE", "DEPOSIT ALL CASH", "WITHDRAW $100", "LAUNDER $100 DIRTY CASH", "TRANSACTION HISTORY", "BACK" },
        PhonePage.Wallet => new[] { $"CASH: {EconomySystem.Money(_s.Economy.Cash)}", $"DIRTY: {EconomySystem.Money(_s.Economy.DirtyCash)}", $"DEBT: {EconomySystem.Money(_s.Economy.Debt)}", "BACK" },
        PhonePage.Documents => new[] { "STATE ID: " + _s.Character.StateId, "CLASS C LICENSE: " + (_s.Character.HasClassCLicense ? "VALID" : "NOT ISSUED"), "VEHICLE REGISTRATION", "BACK" },
        PhonePage.Contacts => new[] { "MEET A LOCAL", "BACK" },
        PhonePage.Messages => new[] { "SEND MESSAGE", "LATEST MESSAGE", "BACK" },
        PhonePage.Transport => new[] { "CALL TAXI", "BUY USED CAR — $2,500", "MY VEHICLES", "BACK" },
        PhonePage.Housing => new[] { "PALETO BAY RENTAL — $450 / MONTH", "SLEEP", "SHOWER", "PAY RENT ARREARS", "BACK" },
        PhonePage.Jobs => new[] { "STORE CLERK — $16/H", "FARM WORKER — $18/H", "MECHANIC ASSISTANT — $20/H", "LUMBER WORKER — $22/H", "START / STOP SHIFT", "BACK" },
        PhonePage.Gps => new[] { "PALETO BAY", "SANDY SHORES", "LOS SANTOS", "HOSPITAL", "GAS STATION", "BACK" },
        PhonePage.Social => new[] { "CONTACTS: " + _s.Social.Contacts.Count, "SEND SMS", "BACK" },
        PhonePage.Police => new[] { "WANTED LEVEL: " + _s.Crime.Heat, "CLEAR RP HEAT", "BACK" },
        PhonePage.Crime => new[] { "UNLOCK CAR THIEF CAREER", "COMMIT STREET CRIME", "BACK" },
        PhonePage.Life => new[] { "EAT — $8", "DRINK — $4", "REST STATUS", "BACK" },
        PhonePage.Settings => new[] { "SAVE GAME", "ABOUT SHWEZOV RP", "BACK" },
        PhonePage.Character => new[] { "EDIT FIRST NAME", "EDIT LAST NAME", "EDIT DATE OF BIRTH", "CREATE / UPDATE PROFILE", "SHOW STATE ID", "BACK" },
        _ => new[] { "BACK" }
    };
    private static void Rect(float x, float y, float w, float h, int r, int g, int b, int a) => Function.Call(Hash.DRAW_RECT, x, y, w, h, r, g, b, a);
    private static void Text(string value, float x, float y, float scale, int r, int g, int b)
    {
        Function.Call(Hash.SET_TEXT_FONT, 0); Function.Call(Hash.SET_TEXT_SCALE, 0f, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, 255); Function.Call(Hash.SET_TEXT_OUTLINE);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, value);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
    }
}