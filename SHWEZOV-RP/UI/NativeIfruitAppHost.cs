using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.UI;

/// <summary>
/// Adds SHWEZOV as an app inside GTA V's existing iFruit Scaleform.
/// Uses only the b3889 Legacy app table. Registration is guarded and the
/// adapter disables itself if any expected global cannot be read.
/// </summary>
internal sealed class NativeIfruitAppHost
{
    private const int PhoneOwnerIndex = 21649;
    private const int PhoneStateGlobal = PhoneOwnerIndex + 1;
    private const int SelectedAppGlobal = PhoneOwnerIndex + 3;
    private const int PhoneScaleformGlobal = 21630;
    private const int CellphoneFlagsGlobal = 9502;
    private const int AppTableBase = 9509;
    private const int GridMapBase = 10050;
    private const int GridUsedBase = 10087;
    private const int GridPageGlobal = 10124;
    private const int GridSelectionGlobal = PhoneOwnerIndex - 20;

    private const int AppStride = 15;
    private const int AppCount = 35;
    private const int NameOffset = 0;
    private const int PositionOffset = 4;
    private const int ScriptOffset = 5;
    private const int ScriptHashOffset = 9;
    private const int IconOffset = 10;
    private const int PageOffset = 11;
    private const int HiddenPosition = -99;

    // Known add-on rows in the Legacy b3889 app table. Never overwrite an occupied row.
    private static readonly int[] CandidateSlots = { 19, 18, 22, 12, 8, 6 };
    private int _appSlot = -1;
    private string? _appLabelKey;
    private const int DuplicateSettingsSlot = 10;
    private const int HomeView = 1;
    private const int SettingsView = 13;
    private const int PhoneStateHome = 6;
    private const int PhoneStateApp = 7;
    private const int PhoneStateNested = 8;
    private const int AppLoadingBit = 23;
    private const int HomeIconSave = 43;
    // CELL_2000 is only the Scaleform literal-string placeholder (~a~), not a
    // real app-name GXT label. The native home-grid builder resolves the row
    // name as a GXT key, so borrow an unused real label and replace its text.
    private static readonly string[] AppNameDonors =
    {
        "CELL_223", "CELL_224", "CELL_228", "CELL_230", "CELL_231", "CELL_234",
        "CELL_235", "CELL_236", "CELL_237", "CELL_238", "CELL_239", "CELL_242"
    };
    private const ulong GetLabelTextHash = 0x7B5280EBA9840C72;
    private const ulong DoesTextLabelExistHash = 0xAC09CA973C564252;
    private const string DecoyScript = "shwezov_rp_app";

    private readonly RPState _state;
    private readonly Action<PhonePage, int> _activate;
    private readonly Action _save;
    private bool _registered;
    private bool _disabled;
    private bool _opened;
    private bool _homeTileDrawn;
    private int _cell = -1;
    private int _page = 1;
    private int _decoyScriptHash;
    private int _lastScaleform;
    private int _selected;
    private DateTime _lastDraw = DateTime.MinValue;
    private DateTime _lastRegistrationNotice = DateTime.MinValue;
    private PhonePage? _activePage;
    private List<MenuEntry> _entries = new();

    private static readonly MenuEntry[] HomeEntries =
    {
        new("Профиль / ID", PhonePage.Character),
        new("Банк", PhonePage.Bank),
        new("Работа", PhonePage.Jobs),
        new("Транспорт", PhonePage.Transport),
        new("Недвижимость", PhonePage.Housing),
        new("GPS", PhonePage.Gps),
        new("Жизнь", PhonePage.Life),
        new("Контакты", PhonePage.Contacts),
        new("Сообщения", PhonePage.Messages),
        new("Социальная жизнь", PhonePage.Social),
        new("Полиция", PhonePage.Police),
        new("Криминал", PhonePage.Crime),
        new("Настройки", PhonePage.Settings)
    };

    public NativeIfruitAppHost(RPState state, Action<PhonePage, int> activate, Action save)
    {
        _state = state;
        _activate = activate;
        _save = save;
    }

    public void Tick()
    {
        if (_disabled) return;

        try
        {
            int phoneState = Read(PhoneStateGlobal);
            int scaleform = Read(PhoneScaleformGlobal);
            if (scaleform != _lastScaleform)
            {
                _lastScaleform = scaleform;
                _homeTileDrawn = false;
            }

            if (!_registered)
            {
                // Retry while the native phone is fully raised. A busy row or a
                // transiently unavailable grid must not permanently disable RP.
                if (phoneState == PhoneStateHome && scaleform != 0)
                    RegisterApp(scaleform);
                return;
            }

            // The native controller can rebuild all 35 rows on phone startup,
            // character switches, and scripted app launches. Verify our complete
            // row every tick, but write only when one of its fields was changed.
            KeepAppRowAlive();

            if (phoneState == PhoneStateHome)
            {
                // The movie keeps a grid snapshot. Repaint only when we arrive
                // home or the controller has rebuilt/claimed our cell; this avoids
                // issuing Scaleform calls every frame on the iPhone port.
                bool cellOwned = _cell >= 0 &&
                    Read(GridMapBase + 1 + _cell) == _appSlot &&
                    Read(GridUsedBase + 1 + _cell) != 0;
                if (!_homeTileDrawn || !cellOwned)
                {
                    DrawHomeTile(scaleform);
                    _homeTileDrawn = scaleform != 0;
                }
                _lastDraw = DateTime.UtcNow;
                _opened = false;
                _activePage = null;
                return;
            }

            _homeTileDrawn = false;
            if (phoneState != PhoneStateApp && phoneState != PhoneStateNested)
            {
                _opened = false;
                _activePage = null;
                return;
            }

            if (!_opened && Read(SelectedAppGlobal) == _appSlot)
            {
                ClearLoadingFlag();
                _opened = true;
                _activePage = null;
                ShowHomeMenu();
                return;
            }

            if (_opened)
            {
                HandlePhoneInput();
                if (DateTime.UtcNow >= _lastDraw.AddMilliseconds(180))
                {
                    DrawCurrentMenu();
                    _lastDraw = DateTime.UtcNow;
                }
            }
        }
        catch (Exception ex)
        {
            _disabled = true;
            FileLogger.Error("IFRUIT-ERROR", "Native iFruit adapter stopped", ex);
            NotifyStatus("SHWEZOV iFruit adapter stopped: " + ex.GetType().Name + " — " + ex.Message);
            // Do not repeatedly touch memory if the VPORT implementation differs.
            Function.Call(Hash.BEGIN_TEXT_COMMAND_PRINT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME,
                "SHWEZOV iFruit adapter disabled: " + ex.GetType().Name);
            Function.Call(Hash.END_TEXT_COMMAND_PRINT, 4000, true);
        }
    }

    private void RegisterApp(int scaleform)
    {
        int observedState = Read(PhoneStateGlobal);
        FileLogger.Info("IFRUIT-REGISTER", "Registration attempt; state=" + observedState + " scaleform=" + scaleform);
        if (observedState != PhoneStateHome || scaleform == 0) return;

        // Slot 19 is the conventional first choice, but another script may own it.
        // Scan only the add-on rows known to be unused by the base game.
        _appSlot = FindFreeAppSlot();
        if (_appSlot < 0)
        {
            FileLogger.Info("IFRUIT-REGISTER", "No candidate app row was free; slots=19,18,22,12,8,6");
            NotifyRegistrationIssue("нет свободной строки iFruit (19/18/22/12/8/6)");
            return;
        }

        _appLabelKey = AcquireAppNameLabel("SHWEZOV");
        if (string.IsNullOrEmpty(_appLabelKey))
        {
            FileLogger.Info("IFRUIT-REGISTER", "Could not acquire an unused GXT donor label");
            _appSlot = -1;
            NotifyRegistrationIssue("не удалось получить GXT-метку для названия приложения");
            return;
        }

        int page = 1;
        int cell = FindFreeCell(page);
        if (cell < 0)
        {
            int settingsPage = Read(AppField(DuplicateSettingsSlot, PageOffset));
            int settingsCell = Read(AppField(DuplicateSettingsSlot, PositionOffset));
            if (settingsPage != page || settingsCell < 0 || settingsCell >= 9)
            {
                FileLogger.Info("IFRUIT-REGISTER", "No free grid cell; settingsPage=" + settingsPage + " settingsCell=" + settingsCell);
                _appSlot = -1;
                NotifyRegistrationIssue("главный экран заполнен; безопасная ячейка не найдена");
                return;
            }

            // Slot 10 is the duplicate Settings tile in the stock single-player grid.
            Write(AppField(DuplicateSettingsSlot, PositionOffset), HiddenPosition);
            cell = settingsCell;
        }

        _page = page;
        _cell = cell;
        _decoyScriptHash = unchecked((int)Function.Call<uint>(Hash.GET_HASH_KEY, DecoyScript));

        WriteLabel(AppField(_appSlot, NameOffset), _appLabelKey);
        WriteLabel(AppField(_appSlot, ScriptOffset), DecoyScript);
        Write(AppField(_appSlot, ScriptHashOffset), _decoyScriptHash);
        Write(AppField(_appSlot, IconOffset), HomeIconSave);
        Write(AppField(_appSlot, PageOffset), _page);
        Write(AppField(_appSlot, PositionOffset), _cell);

        _registered = true;
        FileLogger.Info("IFRUIT-REGISTER", "Writing app row=" + _appSlot + " page=" + _page + " cell=" + _cell + " label=" + _appLabelKey + " script=" + DecoyScript + " scriptHash=" + _decoyScriptHash + " icon=" + HomeIconSave);
        DrawHomeTile(scaleform);
        _homeTileDrawn = true;
        NotifyStatus("SHWEZOV добавлен в iFruit • слот " + _appSlot + " • ячейка " + _cell);
    }

    private static int FindFreeAppSlot()
    {
        foreach (int slot in CandidateSlots)
        {
            int position = Read(AppField(slot, PositionOffset));
            if (position < 0 || position >= 9)
                return slot;
        }
        return -1;
    }

    private void NotifyRegistrationIssue(string message)
    {
        if (DateTime.UtcNow < _lastRegistrationNotice.AddSeconds(5)) return;
        FileLogger.Info("IFRUIT-REGISTER", "Registration issue: " + message);
        _lastRegistrationNotice = DateTime.UtcNow;
        NotifyStatus("SHWEZOV iFruit: " + message);
    }

    private static void NotifyStatus(string message)
    {
        FileLogger.Info("IFRUIT-STATUS", message);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_THEFEED_POST, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, message);
        Function.Call(Hash.END_TEXT_COMMAND_THEFEED_POST_TICKER, false, true);
    }

    private int FindFreeCell(int page)
    {
        var occupied = new bool[9];
        for (int slot = 0; slot < AppCount; slot++)
        {
            if (slot == _appSlot) continue;
            int slotPage = Read(AppField(slot, PageOffset));
            int pos = Read(AppField(slot, PositionOffset));
            if (slotPage == page && pos >= 0 && pos < 9) occupied[pos] = true;
        }
        for (int i = 0; i < occupied.Length; i++)
            if (!occupied[i]) return i;
        return -1;
    }

    private static void ClearLoadingFlag()
    {
        int flags = Read(CellphoneFlagsGlobal);
        Write(CellphoneFlagsGlobal, flags & ~(1 << AppLoadingBit));
    }

    private void KeepAppRowAlive()
    {
        int row = AppField(_appSlot, 0);
        int expectedHash = _decoyScriptHash;
        bool intact = ReadLabel(row) == (_appLabelKey ?? "CELL_223") &&
                      ReadLabel(row + ScriptOffset) == DecoyScript &&
                      Read(row + ScriptHashOffset) == expectedHash &&
                      Read(row + IconOffset) == HomeIconSave &&
                      Read(row + PageOffset) == _page &&
                      Read(row + PositionOffset) == _cell;
        if (intact) return;

        FileLogger.Info("IFRUIT-REPAIR", "App row changed; rewriting slot=" + _appSlot + " current pos=" + Read(row + PositionOffset) + " page=" + Read(row + PageOffset) + " icon=" + Read(row + IconOffset) + " hash=" + Read(row + ScriptHashOffset));
        WriteLabel(row + NameOffset, _appLabelKey ?? "CELL_223");
        WriteLabel(row + ScriptOffset, DecoyScript);
        Write(row + ScriptHashOffset, expectedHash);
        Write(row + IconOffset, HomeIconSave);
        Write(row + PageOffset, _page);
        // Position is the visibility switch, so write it last.
        Write(row + PositionOffset, _cell);
    }

    private void DrawHomeTile(int scaleform)
    {
        if (scaleform == 0 || _cell < 0) return;
        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "SET_DATA_SLOT");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, HomeView);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, _cell);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, HomeIconSave);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
        PushText("SHWEZOV");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 255);
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);

        Write(GridMapBase + 1 + _cell, _appSlot);
        Write(GridUsedBase + 1 + _cell, 1);

        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "DISPLAY_VIEW");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, HomeView);
        int highlight = Read(GridSelectionGlobal);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, highlight >= 0 && highlight < 9 ? highlight : 0);
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
    }

    private void ShowHomeMenu()
    {
        _activePage = null;
        _entries = new List<MenuEntry>(HomeEntries);
        _selected = 0;
        DrawCurrentMenu();
    }

    private void ShowPage(PhonePage page)
    {
        _activePage = page;
        _selected = 0;
        _entries = BuildPage(page);
        DrawCurrentMenu();
    }

    private List<MenuEntry> BuildPage(PhonePage page)
    {
        return page switch
        {
            PhonePage.Character => new() {
                new("Изменить имя", page, 0), new("Изменить фамилию", page, 1),
                new("Дата рождения", page, 2), new("Создать / обновить ID", page, 3),
                new("Посмотреть удостоверение", page, 4) },
            PhonePage.Bank => new() {
                new("Баланс: $" + _state.Economy.Bank.ToString("N0"), page, 0),
                new("Внести все наличные", page, 1), new("Снять $100", page, 2),
                new("Отмыть $100", page, 3), new("Последняя операция", page, 4) },
            PhonePage.Jobs => new() {
                new("Работа: магазин", page, 0), new("Работа: ферма", page, 1),
                new("Работа: механик", page, 2), new("Работа: лесопилка", page, 3),
                new(_state.Work.OnShift ? "Завершить смену" : "Начать смену", page, 4) },
            PhonePage.Transport => new() {
                new("Вызвать такси", page, 0), new("Купить подержанный автомобиль", page, 1),
                new("Мои автомобили: " + _state.Transport.OwnedVehicles.Count, page, 2) },
            PhonePage.Housing => new() {
                new("Жильё: " + _state.Housing.Address, page, 0), new("Поспать", page, 1),
                new("Принять душ", page, 2), new("Оплатить долг аренды", page, 3) },
            PhonePage.Gps => new() {
                new("Маршрут: Paleto Bay", page, 0), new("Маршрут: Sandy Shores", page, 1),
                new("Маршрут: Los Santos", page, 2), new("Маршрут: больница", page, 3),
                new("Маршрут: заправка", page, 4) },
            PhonePage.Life => new() {
                new("Поесть", page, 0), new("Попить", page, 1),
                new($"Голод {_state.Life.Hunger}% • Жажда {_state.Life.Thirst}%", page, 2) },
            PhonePage.Social => new() {
                new("Контакты: " + _state.Social.Contacts.Count, page, 0),
                new("Отправить сообщение", page, 1) },
            PhonePage.Messages => new() {
                new("Написать сообщение", page, 0),
                new(_state.Messages.Count > 0 ? "Последнее сообщение" : "Сообщений нет", page, 1) },
            PhonePage.Police => new() {
                new("Уровень розыска: " + _state.Crime.Heat, page, 0),
                new("Снять розыск", page, 1) },
            PhonePage.Crime => new() {
                new("Открыть карьеру угонщика", page, 0), new("Уличное преступление", page, 1) },
            PhonePage.Settings => new() {
                new("Сохранить игру", page, 0),
                new("SHWEZOV RP • одиночная ролевая система", page, 1) },
            _ => new()
        };
    }

    private void HandlePhoneInput()
    {
        if (JustPressed(Control.PhoneUp))
        {
            if (_selected > 0) _selected--;
            DrawCurrentMenu();
        }
        else if (JustPressed(Control.PhoneDown))
        {
            if (_selected < _entries.Count - 1) _selected++;
            DrawCurrentMenu();
        }

        if (JustPressed(Control.PhoneCancel))
        {
            if (_activePage.HasValue) ShowHomeMenu();
            else
            {
                Write(PhoneStateGlobal, PhoneStateHome);
                _opened = false;
                _homeTileDrawn = false;
            }
            return;
        }

        if (JustPressed(Control.PhoneSelect) && _entries.Count > 0)
        {
            MenuEntry item = _entries[_selected];
            if (item.Page.HasValue)
            {
                _activate(item.Page.Value, item.ActionIndex);
                _save();
                // Rebuild visible values after an action without closing iFruit.
                if (_activePage.HasValue) _entries = BuildPage(_activePage.Value);
            }
            else if (item.TargetPage.HasValue)
            {
                ShowPage(item.TargetPage.Value);
            }
            DrawCurrentMenu();
        }
    }

    private void DrawCurrentMenu()
    {
        int scaleform = Read(PhoneScaleformGlobal);
        if (scaleform == 0) return;

        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "SET_DATA_SLOT_EMPTY");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, SettingsView);
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);

        for (int i = 0; i < _entries.Count; i++)
        {
            Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "SET_DATA_SLOT");
            Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, SettingsView);
            Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, i);
            Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
            PushText(_entries[i].Text);
            Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
        }

        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "DISPLAY_VIEW");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, SettingsView);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, _entries.Count == 0 ? 0 : _selected);
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);

        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "SET_HEADER");
        PushText(_activePage.HasValue ? _entries.Count > 0 ? PageTitle(_activePage.Value) : "SHWEZOV" : "SHWEZOV");
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);

        DrawSoftKey(scaleform, 1, 2);
        DrawSoftKey(scaleform, 2, 1);
        DrawSoftKey(scaleform, 3, 4);
    }

    private static string PageTitle(PhonePage page) => page switch
    {
        PhonePage.Character => "ПРОФИЛЬ / ID", PhonePage.Bank => "БАНК",
        PhonePage.Jobs => "РАБОТА", PhonePage.Transport => "ТРАНСПОРТ",
        PhonePage.Housing => "НЕДВИЖИМОСТЬ", PhonePage.Gps => "GPS",
        PhonePage.Life => "ЖИЗНЬ", PhonePage.Social => "КОНТАКТЫ",
        PhonePage.Messages => "СООБЩЕНИЯ", PhonePage.Police => "ПОЛИЦИЯ",
        PhonePage.Crime => "КРИМИНАЛ", PhonePage.Settings => "НАСТРОЙКИ",
        _ => "SHWEZOV"
    };

    private static void DrawSoftKey(int scaleform, int button, int label)
    {
        Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, scaleform, "SET_SOFT_KEYS");
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, button);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, label == 1 ? 0 : 1);
        Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, label);
        Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
    }

    private static void PushText(string value)
    {
        Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, value ?? "");
        Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
    }

    private static bool JustPressed(Control control) =>
        Game.IsControlJustPressed(control) ||
        Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)control);

    private static int AppField(int slot, int offset) => AppTableBase + 1 + slot * AppStride + offset;
    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
    private static void Write(int index, int value) => GlobalVariable.Get(index).Write<int>(value);

    private static string? AcquireAppNameLabel(string value)
    {
        try
        {
            byte[] replacement = Encoding.UTF8.GetBytes(value + "\0");
            foreach (string donor in AppNameDonors)
            {
                if (!Function.Call<bool>((Hash)DoesTextLabelExistHash, donor)) continue;
                IntPtr address = Function.Call<IntPtr>((Hash)GetLabelTextHash, donor);
                if (address == IntPtr.Zero) continue;

                int length = 0;
                while (length < 256 && Marshal.ReadByte(address, length) != 0) length++;
                if (length >= 256 || replacement.Length > length + 1) continue;

                // Keep the original label intact in the GXT allocation. The
                // selected donor is deliberately from the unused-label pool.
                byte[] original = new byte[length + 1];
                Marshal.Copy(address, original, 0, original.Length);
                Marshal.Copy(replacement, 0, address, replacement.Length);
                return donor;
            }
        }
        catch (Exception ex)
        {
            NotifyStatus("SHWEZOV iFruit GXT: " + ex.GetType().Name);
        }
        return null;
    }

    private static string ReadLabel(int global)
    {
        byte[] bytes = new byte[16];
        for (int word = 0; word < 4; word++)
        {
            int value = Read(global + word);
            bytes[word * 4] = (byte)value;
            bytes[word * 4 + 1] = (byte)(value >> 8);
            bytes[word * 4 + 2] = (byte)(value >> 16);
            bytes[word * 4 + 3] = (byte)(value >> 24);
        }
        int length = Array.IndexOf(bytes, (byte)0);
        return Encoding.ASCII.GetString(bytes, 0, length < 0 ? bytes.Length : length);
    }

    private static void WriteLabel(int global, string text)
    {
        byte[] bytes = new byte[16];
        byte[] source = Encoding.ASCII.GetBytes(text ?? "");
        Array.Copy(source, bytes, Math.Min(source.Length, 15));
        for (int word = 0; word < 4; word++)
        {
            int value = bytes[word * 4] | (bytes[word * 4 + 1] << 8) |
                        (bytes[word * 4 + 2] << 16) | (bytes[word * 4 + 3] << 24);
            Write(global + word, value);
        }
    }

    private sealed class MenuEntry
    {
        public string Text { get; }
        public PhonePage? TargetPage { get; }
        public PhonePage? Page { get; }
        public int ActionIndex { get; }

        public MenuEntry(string text, PhonePage targetPage)
        {
            Text = text; TargetPage = targetPage; Page = null; ActionIndex = 0;
        }

        public MenuEntry(string text, PhonePage page, int actionIndex)
        {
            Text = text; Page = page; ActionIndex = actionIndex; TargetPage = null;
        }
    }
}
