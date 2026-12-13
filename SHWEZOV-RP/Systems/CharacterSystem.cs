using System;
using System.Globalization;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class CharacterSystem
{
    private readonly RPState _s;
    private readonly Action<string> _notify;
    private readonly Action _save;
    private Action<string>? _completed;
    private bool _keyboardOpen;

    public CharacterSystem(RPState state, Action<string> notify, Action save)
    { _s = state; _notify = notify; _save = save; }

    public void EditFirstName() => Begin("First name", _s.Character.FirstName, value =>
    {
        _s.Character.FirstName = value;
        _notify("Имя персонажа обновлено");
        _save();
    });

    public void EditLastName() => Begin("Last name", _s.Character.LastName, value =>
    {
        _s.Character.LastName = value;
        _notify("Фамилия персонажа обновлена");
        _save();
    });

    public void EditDateOfBirth() => Begin("Date of birth YYYY-MM-DD", _s.Character.DateOfBirth, value =>
    {
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            _notify("Неверная дата. Используйте YYYY-MM-DD");
            return;
        }
        _s.Character.DateOfBirth = value;
        _notify("Дата рождения обновлена");
        _save();
    });

    public void CreateProfile()
    {
        if (string.IsNullOrWhiteSpace(_s.Character.FirstName) || string.IsNullOrWhiteSpace(_s.Character.LastName))
        {
            _notify("Сначала укажите имя и фамилию");
            return;
        }
        _s.Character.CharacterCreated = true;
        if (_s.Character.StateId == "SA-000001")
            _s.Character.StateId = "SA-" + (DateTime.UtcNow.Ticks % 1000000).ToString("D6");
        _notify($"Профиль создан: {_s.Character.FirstName} {_s.Character.LastName}");
        _save();
    }

    public void Tick()
    {
        if (!_keyboardOpen) return;
        int status = Function.Call<int>(Hash.UPDATE_ONSCREEN_KEYBOARD);
        if (status == 0) return;
        string result = status == 1 ? Function.Call<string>(Hash.GET_ONSCREEN_KEYBOARD_RESULT) : "";
        _keyboardOpen = false;
        var callback = _completed;
        _completed = null;
        if (!string.IsNullOrWhiteSpace(result)) callback?.Invoke(Clean(result));
    }

    private void Begin(string title, string initial, Action<string> callback)
    {
        if (_keyboardOpen) return;
        _completed = callback;
        _keyboardOpen = true;
        Function.Call(Hash.DISPLAY_ONSCREEN_KEYBOARD, 1, "FMMC_KEY_TIP8", title, initial, "", "", "", 24);
    }

    private static string Clean(string value)
    {
        value = value.Trim();
        if (value.Length > 24) value = value.Substring(0, 24);
        return value;
    }
}