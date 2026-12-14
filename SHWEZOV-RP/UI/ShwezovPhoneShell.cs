using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.UI;

/// <summary>
/// Independent SHWEZOV iOS 16-inspired phone shell with a compact handset layout.
/// It renders with GTA HUD natives and does not read or write iFruit globals.
/// Dynamic appearance follows the in-game clock.
/// </summary>
internal sealed class ShwezovPhoneShell
{
    private readonly RPState _state;
    private readonly Action<PhonePage, int> _activate;
    private readonly Action _save;
    private bool _open;
    private bool _unlocked;
    private int _selected;
    private PhonePage? _page;
    private List<MenuItem> _items = new();
    private DateTime _lastTouchLogUtc = DateTime.MinValue;
    private float _lastCursorX = float.NaN;
    private float _lastCursorY = float.NaN;

    private const float CenterX = 0.82f;
    // DrawRect uses normalized screen coordinates. Compress X so the phone keeps
    // a handset-like physical aspect ratio on a 16:9 landscape display.
    private const float ScaleX = 0.55f;
    private const float CenterY = 0.5f;
    private const float BodyW = 0.365f; // scaled to 0.201 normalized screen width
    private const float BodyH = 0.785f;
    private const float ScreenW = 0.348f; // scaled to 0.191 normalized screen width
    private const float ScreenH = 0.765f;

    private static readonly MenuItem[] Apps =
    {
        new("Профиль", "ID", PhonePage.Character),
        new("Банк", "$", PhonePage.Bank),
        new("Сообщения", "SMS", PhonePage.Messages),
        new("Контакты", "☎", PhonePage.Contacts),
        new("Карты", "⌖", PhonePage.Gps),
        new("Авто", "CAR", PhonePage.Transport),
        new("Работа", "JOB", PhonePage.Jobs),
        new("Дом", "HOME", PhonePage.Housing),
        new("Жизнь", "LIFE", PhonePage.Life),
        new("Соцсеть", "@", PhonePage.Social),
        new("Полиция", "POL", PhonePage.Police),
        new("Настройки", "⚙", PhonePage.Settings)
    };

    public ShwezovPhoneShell(RPState state, Action<PhonePage, int> activate, Action save)
    {
        _state = state;
        _activate = activate;
        _save = save;
    }

    public void Tick()
    {
        ProbeTouchCursor();
        // Always suppress GTA's built-in iFruit. Read the disabled control state
        // so the same key can open our independent shell instead.
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.Phone, true);
        if (!_open)
        {
            if (Pressed(Control.Phone))
            {
                _open = true;
                _unlocked = false;
                _page = null;
                _selected = 0;
            }
        }
        else
        {
            DisablePhoneControls();
            if (Pressed(Control.Phone) || Pressed(Control.PhoneCancel))
            {
                Close();
                return;
            }

            if (!_unlocked)
            {
                if (Pressed(Control.PhoneSelect) || Pressed(Control.PhoneUp))
                    _unlocked = true;
            }
            else if (_page == null)
            {
                HandleHomeInput();
            }
            else
            {
                HandleAppInput();
            }
        }

        if (_open) Draw();
    }

    public void Shutdown() => Close();

    private void Close()
    {
        _open = false;
        _unlocked = false;
        _page = null;
        _items.Clear();
    }

    // The iOS port appears to place the GTA frontend cursor directly under the finger.
    // Sample the frontend cursor controls first; this is diagnostic only until their
    // coordinate range and click semantics are confirmed on the user's device.
    private void ProbeTouchCursor()
    {
        float x = Function.Call<float>(Hash.GET_CONTROL_NORMAL, 0, 239);
        float y = Function.Call<float>(Hash.GET_CONTROL_NORMAL, 0, 240);
        bool pressed = Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, 237);
        bool moved = float.IsNaN(_lastCursorX) || Math.Abs(x - _lastCursorX) > 0.002f ||
                     Math.Abs(y - _lastCursorY) > 0.002f;
        DateTime now = DateTime.UtcNow;
        if ((moved || pressed) && (now - _lastTouchLogUtc).TotalMilliseconds >= 100)
        {
            FileLogger.Info("TOUCH-CURSOR", $"x={x:F4} y={y:F4} accept={pressed} open={_open}");
            _lastTouchLogUtc = now;
            _lastCursorX = x;
            _lastCursorY = y;
        }
    }

    private void HandleHomeInput()
    {
        int next = _selected;
        if (Pressed(Control.PhoneLeft)) next--;
        else if (Pressed(Control.PhoneRight)) next++;
        else if (JustPressed(Control.PhoneUp)) next -= 3;
        else if (Pressed(Control.PhoneDown)) next += 3;

        _selected = Math.Clamp(next, 0, Apps.Length - 1);
        if (JustPressed(Control.PhoneSelect))
        {
            _page = Apps[_selected].Page;
            _items = BuildPage(_page.Value);
            _selected = 0;
        }
    }

    private void HandleAppInput()
    {
        if (JustPressed(Control.PhoneUp)) _selected = Math.Max(0, _selected - 1);
        else if (JustPressed(Control.PhoneDown)) _selected = Math.Min(_items.Count - 1, _selected + 1);
        if (JustPressed(Control.PhoneSelect) && _items.Count > 0)
        {
            MenuItem item = _items[_selected];
            if (item.ActionIndex >= 0)
            {
                _activate(_page!.Value, item.ActionIndex);
                _save();
                _items = BuildPage(_page.Value);
                _selected = Math.Min(_selected, Math.Max(0, _items.Count - 1));
            }
        }
        if (JustPressed(Control.PhoneLeft) || JustPressed(Control.PhoneRight))
        {
            _page = null;
            _items.Clear();
            _selected = 0;
        }
    }

    private List<MenuItem> BuildPage(PhonePage page)
    {
        return page switch
        {
            PhonePage.Character => Items(("Изменить имя", 0), ("Изменить фамилию", 1), ("Дата рождения", 2), ("Создать / обновить ID", 3), ("Посмотреть удостоверение", 4)),
            PhonePage.Bank => Items(("Баланс: $" + _state.Economy.Bank.ToString("N0"), 0), ("Внести наличные", 1), ("Снять $100", 2), ("Отмыть $100", 3), ("Последняя операция", 4)),
            PhonePage.Messages => Items(("Написать сообщение", 0), ("Последнее сообщение", 1)),
            PhonePage.Contacts => Items(("Добавить контакт", 0)),
            PhonePage.Gps => Items(("Paleto Bay", 0), ("Sandy Shores", 1), ("Los Santos", 2), ("Больница", 3), ("Заправка", 4)),
            PhonePage.Transport => Items(("Вызвать такси", 0), ("Купить автомобиль", 1), ("Мои автомобили", 2)),
            PhonePage.Jobs => Items(("Работа: магазин", 0), ("Работа: ферма", 1), ("Работа: механик", 2), ("Работа: лесопилка", 3), (_state.Work.OnShift ? "Завершить смену" : "Начать смену", 4)),
            PhonePage.Housing => Items(("Моё жильё", 0), ("Поспать", 1), ("Принять душ", 2), ("Оплатить аренду", 3)),
            PhonePage.Life => Items(("Поесть", 0), ("Попить", 1), ($"Голод {_state.Life.Hunger}% • Жажда {_state.Life.Thirst}%", 2)),
            PhonePage.Social => Items(("Мои контакты", 0), ("Отправить сообщение", 1)),
            PhonePage.Police => Items(("Уровень розыска: " + _state.Crime.Heat, 0), ("Снять розыск", 1)),
            PhonePage.Crime => Items(("Карьера угонщика", 0), ("Уличное преступление", 1)),
            PhonePage.Settings => Items(("Сохранить игру", 0), ("Внешний вид: Dynamic", -1), ("SHWEZOV PHONE • iOS 16", -1)),
            _ => new List<MenuItem>()
        };
    }

    private static List<MenuItem> Items(params (string text, int action)[] values)
    {
        var result = new List<MenuItem>(values.Length);
        foreach (var value in values) result.Add(new MenuItem(value.text, "", null, value.action));
        return result;
    }

    private void Draw()
    {
        int hour = Function.Call<int>(Hash.GET_CLOCK_HOURS);
        bool light = hour >= 7 && hour < 19;
        int bgR = light ? 242 : 20, bgG = light ? 244 : 22, bgB = light ? 249 : 29;
        int cardR = light ? 255 : 34, cardG = light ? 255 : 37, cardB = light ? 255 : 46;
        int fgR = light ? 25 : 245, fgG = light ? 29 : 247, fgB = light ? 38 : 250;
        int mutedR = light ? 105 : 165, mutedG = light ? 112 : 174, mutedB = light ? 126 : 190;
        int accentR = 48, accentG = 125, accentB = 246;

        Rect(CenterX, CenterY, BodyW, BodyH, 5, 6, 9, 245);
        Rect(CenterX, CenterY, ScreenW, ScreenH, bgR, bgG, bgB, 255);
        Rect(CenterX, 0.128f, ScreenW, 0.045f, bgR, bgG, bgB, 255);
        Text(GetClock(), 0.343f, 0.119f, 0.22f, fgR, fgG, fgB);
        Text("●  Wi-Fi  ▰", 0.575f, 0.119f, 0.15f, fgR, fgG, fgB);

        // iPhone 14-style Dynamic Island, kept separate from the status row.
        Rect(CenterX, 0.151f, 0.095f, 0.018f, 0, 0, 0, 255);
        Rect(0.535f, 0.151f, 0.009f, 0.009f, 18, 22, 30, 255);

        if (!_unlocked)
            DrawLockScreen(light, fgR, fgG, fgB, mutedR, mutedG, mutedB);
        else if (_page == null)
            DrawHome(light, bgR, bgG, bgB, cardR, cardG, cardB, fgR, fgG, fgB, mutedR, mutedG, mutedB, accentR, accentG, accentB);
        else
            DrawApp(light, cardR, cardG, cardB, fgR, fgG, fgB, mutedR, mutedG, mutedB, accentR, accentG, accentB);

        Rect(CenterX, 0.868f, 0.105f, 0.005f, light ? 45 : 235, light ? 48 : 238, light ? 55 : 245, 220);
    }

    private void DrawLockScreen(bool light, int r, int g, int b, int mr, int mg, int mb)
    {
        Text(GetClock(), 0.395f, 0.315f, 0.58f, r, g, b);
        Text(GetDate(), 0.414f, 0.385f, 0.22f, r, g, b);
        Rect(CenterX, 0.53f, 0.29f, 0.12f, light ? 255 : 48, light ? 255 : 51, light ? 255 : 61, 190);
        Text("SHWEZOV", 0.385f, 0.505f, 0.27f, r, g, b);
        Text("Новый день в San Andreas", 0.385f, 0.545f, 0.17f, mr, mg, mb);
        Text("Нажмите SELECT, чтобы разблокировать", 0.385f, 0.805f, 0.145f, mr, mg, mb);
    }

    private void DrawHome(bool light, int br, int bg, int bb, int cr, int cg, int cb,
        int r, int g, int b, int mr, int mg, int mb, int ar, int ag, int ab)
    {
        Text("SHWEZOV", 0.342f, 0.185f, 0.28f, r, g, b);
        Text(GetDate(), 0.342f, 0.215f, 0.16f, mr, mg, mb);
        for (int i = 0; i < Apps.Length; i++)
        {
            int col = i % 3, row = i / 3;
            float x = 0.385f + col * 0.115f;
            float y = 0.315f + row * 0.112f;
            bool selected = i == _selected;
            Rect(x + 0.025f, y + 0.018f, 0.061f, 0.061f,
                selected ? ar : AppColor(i, 0), selected ? ag : AppColor(i, 1), selected ? ab : AppColor(i, 2), 255);
            Text(Apps[i].Glyph, x + 0.004f, y + 0.006f, 0.17f, 255, 255, 255);
            Text(Apps[i].Title, x - 0.006f, y + 0.058f, 0.125f, r, g, b);
        }
        Rect(CenterX, 0.795f, 0.305f, 0.075f, cr, cg, cb, light ? 225 : 235);
        Text("Телефон      Сообщения      Карты      Настройки", 0.365f, 0.782f, 0.115f, r, g, b);
    }

    private void DrawApp(bool light, int cr, int cg, int cb, int r, int g, int b,
        int mr, int mg, int mb, int ar, int ag, int ab)
    {
        Text(PageTitle(_page!.Value), 0.342f, 0.185f, 0.30f, r, g, b);
        Text("SHWEZOV  •  iOS 16", 0.342f, 0.218f, 0.14f, mr, mg, mb);
        for (int i = 0; i < _items.Count; i++)
        {
            float y = 0.285f + i * 0.075f;
            bool selected = i == _selected;
            Rect(CenterX, y + 0.021f, 0.305f, 0.061f,
                selected ? ar : cr, selected ? ag : cg, selected ? ab : cb, 235);
            Text(_items[i].Title, 0.365f, y + 0.006f, 0.17f, selected ? 255 : r, selected ? 255 : g, selected ? 255 : b);
            if (i < _items.Count - 1)
                Rect(CenterX, y + 0.052f, 0.285f, 0.0015f, mr, mg, mb, 90);
        }
        Text("←  Назад", 0.365f, 0.805f, 0.16f, ar, ag, ab);
    }

    private static string PageTitle(PhonePage page) => page switch
    {
        PhonePage.Character => "Профиль",
        PhonePage.Bank => "Банк",
        PhonePage.Messages => "Сообщения",
        PhonePage.Contacts => "Контакты",
        PhonePage.Gps => "Карты",
        PhonePage.Transport => "Автомобили",
        PhonePage.Jobs => "Работа",
        PhonePage.Housing => "Дом",
        PhonePage.Life => "Здоровье",
        PhonePage.Social => "Соцсеть",
        PhonePage.Police => "Полиция",
        PhonePage.Crime => "Криминал",
        PhonePage.Settings => "Настройки",
        _ => "SHWEZOV"
    };

    private static int AppColor(int app, int channel)
    {
        int[,] colors = { { 72, 132, 245 }, { 42, 170, 104 }, { 55, 145, 245 }, { 45, 170, 125 },
            { 70, 145, 235 }, { 60, 110, 190 }, { 245, 155, 55 }, { 160, 115, 220 },
            { 235, 90, 90 }, { 80, 145, 220 }, { 60, 110, 180 }, { 115, 125, 145 } };
        return colors[app, channel];
    }

    private static string GetClock() =>
        Function.Call<int>(Hash.GET_CLOCK_HOURS).ToString("00") + ":" +
        Function.Call<int>(Hash.GET_CLOCK_MINUTES).ToString("00");

    private static string GetDate() =>
        Function.Call<int>(Hash.GET_CLOCK_DAY_OF_MONTH).ToString() + " " +
        new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" }[
            Math.Clamp(Function.Call<int>(Hash.GET_CLOCK_MONTH) - 1, 0, 11)];

    private static bool Pressed(Control control) =>
        Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)control);

    private static void DisablePhoneControls()
    {
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneUp, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneDown, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneLeft, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneRight, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneSelect, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneCancel, true);
    }

    private static void Rect(float x, float y, float w, float h, int r, int g, int b, int a) =>
        Function.Call(Hash.DRAW_RECT, CenterX + (x - 0.5f) * ScaleX, y, w * ScaleX, h, r, g, b, a);

    private static void Text(string value, float x, float y, float scale, int r, int g, int b)
    {
        Function.Call(Hash.SET_TEXT_FONT, 0);
        Function.Call(Hash.SET_TEXT_SCALE, 0f, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, 255);
        Function.Call(Hash.SET_TEXT_OUTLINE);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, value);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, CenterX + (x - 0.5f) * ScaleX, y);
    }

    private sealed class MenuItem
    {
        public string Title { get; }
        public string Glyph { get; }
        public PhonePage? Page { get; }
        public int ActionIndex { get; }

        public MenuItem(string title, string glyph, PhonePage? page, int actionIndex = -1)
        {
            Title = title;
            Glyph = glyph;
            Page = page;
            ActionIndex = actionIndex;
        }
    }
}
