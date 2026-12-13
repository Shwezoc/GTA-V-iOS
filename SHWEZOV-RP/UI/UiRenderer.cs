using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;
using SHWEZOV.RP.Systems;

namespace SHWEZOV.RP.UI;

public enum PhonePage { Home, Bank, Wallet, Documents, Contacts, Messages, Transport, Housing, Jobs, Gps, Social, Police, Crime, Life, Settings }

public sealed class UiRenderer
{
    private readonly Action<PhonePage, int> _activate; private readonly Action _save; private readonly RPState _s;
    private readonly string[] _apps = { "BANK", "WALLET", "GOV ID", "CONTACTS", "MESSAGES", "TRANSPORT", "HOUSING", "JOBS", "GPS", "SOCIAL", "POLICE", "CRIME", "LIFE", "SETTINGS" };
    private PhonePage _page = PhonePage.Home; private bool _open; private int _selected;
    public UiRenderer(RPState state, Action<PhonePage, int> activate, Action save) { _s = state; _activate = activate; _save = save; }
    public void Tick()
    {
        if (Game.IsControlJustPressed(0, Control.Phone)) { _open = !_open; _page = PhonePage.Home; _selected = 0; }
        if (!_open) return;
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.Phone, true);
        if (Game.IsControlJustPressed(0, Control.FrontendCancel))
        {
            if (_page == PhonePage.Home) _open = false; else { _page = PhonePage.Home; _selected = 0; }
            return;
        }
        int count = Items().Length;
        if (Game.IsControlJustPressed(0, Control.FrontendUp)) _selected = (_selected - 1 + count) % count;
        if (Game.IsControlJustPressed(0, Control.FrontendDown)) _selected = (_selected + 1) % count;
        if (Game.IsControlJustPressed(0, Control.FrontendAccept))
        {
            if (_page == PhonePage.Home) { _page = (PhonePage)(_selected + 1); _selected = 0; }
            else if (_page == PhonePage.Settings && _selected == 0) _save();
            else _activate(_page, _selected);
        }
    }
    public void DrawHud(string notification)
    {
        string clock = Function.Call<int>(Hash.GET_CLOCK_HOURS).ToString("00") + ":" + Function.Call<int>(Hash.GET_CLOCK_MINUTES).ToString("00");
        Rect(0.885f, 0.085f, 0.205f, 0.115f, 8, 10, 15, 205);
        Text("SHWEZOV", 0.795f, 0.038f, 0.34f, 245, 247, 250);
        Text(clock + "  |  SAN ANDREAS", 0.795f, 0.077f, 0.23f, 170, 180, 195);
        Text($"CASH {EconomySystem.Money(_s.Economy.Cash)}", 0.795f, 0.105f, 0.24f, 110, 225, 175);
        Text($"BANK {EconomySystem.Money(_s.Economy.Bank)}", 0.795f, 0.132f, 0.22f, 190, 200, 215);
        if (!string.IsNullOrEmpty(notification)) { Rect(0.5f, 0.925f, 0.46f, 0.042f, 8, 10, 15, 220); Text(notification, 0.29f, 0.912f, 0.23f, 245, 245, 248); }
        if (_open) DrawPhone();
    }
    private void DrawPhone()
    {
        Rect(0.5f, 0.5f, 0.34f, 0.79f, 4, 5, 8, 248); Rect(0.5f, 0.125f, 0.34f, 0.07f, 15, 18, 24, 255);
        Text("SHWEZOV OS", 0.37f, 0.106f, 0.34f, 248, 248, 250);
        Text(_page == PhonePage.Home ? "LOS SANTOS" : _page.ToString().ToUpperInvariant(), 0.37f, 0.205f, 0.24f, 100, 220, 180);
        var items = Items();
        for (int i = 0; i < items.Length; i++)
        {
            float y = 0.26f + i * (items.Length > 10 ? 0.038f : 0.052f);
            if (i == _selected) Rect(0.5f, y + 0.012f, 0.29f, 0.034f, 31, 45, 50, 255);
            Text((i == _selected ? "› " : "  ") + items[i], 0.37f, y, 0.235f, i == _selected ? 255 : 195, i == _selected ? 255 : 205, i == _selected ? 255 : 215);
        }
        Text("UP / DOWN SELECT   ACCEPT OPEN   BACK CLOSE", 0.37f, 0.86f, 0.15f, 125, 140, 155);
    }
    private string[] Items() => _page switch
    {
        PhonePage.Home => _apps,
        PhonePage.Bank => new[] { "ACCOUNT BALANCE", "DEPOSIT ALL CASH", "WITHDRAW $100", "LAUNDER $100 DIRTY CASH", "TRANSACTION HISTORY", "BACK" },
        PhonePage.Wallet => new[] { $"CASH: {EconomySystem.Money(_s.Economy.Cash)}", $"DIRTY: {EconomySystem.Money(_s.Economy.DirtyCash)}", $"DEBT: {EconomySystem.Money(_s.Economy.Debt)}", "BACK" },
        PhonePage.Documents => new[] { "STATE ID: " + _s.Character.StateId, "CLASS C LICENSE: " + (_s.Character.HasClassCLicense ? "VALID" : "NOT ISSUED"), "VEHICLE REGISTRATION", "BACK" },
        PhonePage.Contacts => new[] { "MEET A LOCAL", "BACK" },
        PhonePage.Messages => new[] { "SEND MESSAGE", "LATEST MESSAGE", "BACK" },
        PhonePage.Transport => new[] { "CALL TAXI", "MY VEHICLES", "BACK" },
        PhonePage.Housing => new[] { "PALETO BAY RENTAL — $450 / MONTH", "SLEEP", "SHOWER", "PAY RENT ARREARS", "BACK" },
        PhonePage.Jobs => new[] { "STORE CLERK — $16/H", "FARM WORKER — $18/H", "MECHANIC ASSISTANT — $20/H", "LUMBER WORKER — $22/H", "START / STOP SHIFT", "BACK" },
        PhonePage.Gps => new[] { "PALETO BAY", "SANDY SHORES", "LOS SANTOS", "HOSPITAL", "GAS STATION", "BACK" },
        PhonePage.Social => new[] { "CONTACTS: " + _s.Social.Contacts.Count, "SEND SMS", "BACK" },
        PhonePage.Police => new[] { "WANTED LEVEL: " + _s.Crime.Heat, "CLEAR RP HEAT", "BACK" },
        PhonePage.Crime => new[] { "UNLOCK CAR THIEF CAREER", "COMMIT STREET CRIME", "BACK" },
        PhonePage.Life => new[] { "EAT — $8", "DRINK — $4", "REST STATUS", "BACK" },
        PhonePage.Settings => new[] { "SAVE GAME", "ABOUT SHWEZOV RP", "BACK" },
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