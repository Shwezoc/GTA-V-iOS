using System;
using System.Diagnostics;
using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;
using SHWEZOV.RP.Systems;
using SHWEZOV.RP.UI;

namespace SHWEZOV.RP;

public sealed class Runtime
{
    private readonly SaveService _save = new();
    private readonly RPState _s;
    private readonly EconomySystem _economy;
    private readonly JobSystem _jobs;
    private readonly LifeHousingSystem _life;
    private readonly CrimePoliceSystem _crime;
    private readonly SocialSystem _social;
    private readonly CharacterSystem _character;
    private readonly TransportSystem _transport;
    private readonly UiRenderer _ui;
    private readonly NativeIfruitProbe _ifruitProbe = new();
    private string _notification = "SHWEZOV RP loaded";
    private DateTime _notificationUntil = DateTime.UtcNow.AddSeconds(5);
    private DateTime _autosave = DateTime.UtcNow.AddMinutes(2);
    private DateTime _nextVehicleRuleCheck = DateTime.MinValue;
    private bool _vehicleExitRequested;

    public Runtime()
    {
        FileLogger.Info("BOOT", "Runtime constructor entered");
        _s = _save.Load();
        FileLogger.Info("SAVE", "Player state loaded; profileCreated=" + _s.Character.CharacterCreated);
        _economy = new EconomySystem(_s, Notify);
        _jobs = new JobSystem(_s, _economy, Notify);
        _life = new LifeHousingSystem(_s, _economy, Notify);
        _crime = new CrimePoliceSystem(_s, _economy, Notify);
        _social = new SocialSystem(_s, Notify);
        _character = new CharacterSystem(_s, Notify, Save);
        _transport = new TransportSystem(_s, _economy, Notify);
        _ui = new UiRenderer(_s, Activate, Save);
        ApplyOfflineSummary();
        Notify(_s.Character.CharacterCreated ? "SHWEZOV RP Alpha — системы загружены" : "Создайте персонажа через SHWEZOV в iFruit");
        FileLogger.Info("BOOT", "Runtime initialized; iFruit adapter constructed");
    }

    public void Shutdown()
    {
        _ui.Shutdown();
        FileLogger.Info("BOOT", "Runtime shutdown requested");
    }

    public void Tick(bool diagnosticSample)
    {
        // Sampled stage boundaries make a blocked native/UI call identifiable
        // without synchronous file I/O on every rendered frame.
        if (diagnosticSample)
        {
            RunSampledStage("ui.DrawHud", () => _ui.DrawHud(DateTime.UtcNow < _notificationUntil ? _notification : ""));
            RunSampledStage("ui.Tick", () => _ui.Tick());
            RunSampledStage("ifruit.Poll", () => LogPhoneDiagnostic(_ifruitProbe.Poll()));
            RunSampledStage("jobs.Tick", () => _jobs.Tick());
            RunSampledStage("life.Tick", () => _life.Tick());
            RunSampledStage("crime.Tick", () => _crime.Tick());
            RunSampledStage("social.Tick", () => _social.Tick());
            RunSampledStage("character.Tick", () => _character.Tick());
            RunSampledStage("transport.Tick", () => _transport.Tick());
            RunSampledStage("vehicleRules", EnforceVehicleRules);
            if (DateTime.UtcNow >= _autosave)
            {
                RunSampledStage("autosave", Save);
                _autosave = DateTime.UtcNow.AddMinutes(2);
            }
            return;
        }

        _ui.DrawHud(DateTime.UtcNow < _notificationUntil ? _notification : "");
        _ui.Tick();
        LogPhoneDiagnostic(_ifruitProbe.Poll());
        _jobs.Tick(); _life.Tick(); _crime.Tick(); _social.Tick(); _character.Tick(); _transport.Tick();
        EnforceVehicleRules();
        if (DateTime.UtcNow >= _autosave) { Save(); _autosave = DateTime.UtcNow.AddMinutes(2); }
    }

    private static void RunSampledStage(string name, Action action)
    {
        FileLogger.Info("STAGE", "BEGIN " + name);
        var timer = Stopwatch.StartNew();
        try
        {
            action();
            timer.Stop();
            FileLogger.Info("STAGE", "END " + name + " elapsedMs=" + timer.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            timer.Stop();
            FileLogger.Error("STAGE", "THREW " + name + " elapsedMs=" + timer.ElapsedMilliseconds, ex);
            throw;
        }
    }

    private static void LogPhoneDiagnostic(string? diagnostic)
    {
        if (!string.IsNullOrEmpty(diagnostic))
            FileLogger.Info("IFRUIT-SNAPSHOT", diagnostic);
    }

    private void Activate(PhonePage page, int i)
    {
        switch (page)
        {
            case PhonePage.Bank:
                if (i == 0) Notify($"Баланс: {EconomySystem.Money(_s.Economy.Bank)}");
                else if (i == 1) _economy.Deposit(_s.Economy.Cash);
                else if (i == 2) _economy.Withdraw(100m);
                else if (i == 3) _economy.Launder(100m);
                else if (i == 4) Notify(_s.Transactions.Count > 0 ? _s.Transactions[0].Description : "Операций пока нет");
                break;
            case PhonePage.Character:
                if (i == 0) _character.EditFirstName();
                else if (i == 1) _character.EditLastName();
                else if (i == 2) _character.EditDateOfBirth();
                else if (i == 3) _character.CreateProfile();
                else if (i == 4) Notify($"{_s.Character.FirstName} {_s.Character.LastName} • {_s.Character.StateId}");
                break;
            case PhonePage.Contacts: if (i == 0) _social.AddLocalContact(); break;
            case PhonePage.Messages:
                if (i == 0) _social.SendMessage();
                else if (i == 1) Notify(_s.Messages.Count > 0 ? _s.Messages[0].From + ": " + _s.Messages[0].Body : "Сообщений пока нет");
                break;
            case PhonePage.Transport:
                if (i == 0) _transport.CallTaxi();
                else if (i == 1) _transport.BuyUsedCar();
                else if (i == 2) Notify("Личных зарегистрированных автомобилей: " + _s.Transport.OwnedVehicles.Count);
                break;
            case PhonePage.Housing:
                if (i == 1) _life.Sleep(); else if (i == 2) _life.Shower(); else if (i == 3) _life.PayArrears(); else if (i == 0) Notify("Дом: Paleto Bay. Аренда $450/месяц.");
                break;
            case PhonePage.Jobs:
                if (i == 0) _jobs.SelectJob("Store Clerk"); else if (i == 1) _jobs.SelectJob("Farm Worker");
                else if (i == 2) _jobs.SelectJob("Mechanic Assistant"); else if (i == 3) _jobs.SelectJob("Lumber Worker");
                else if (i == 4) { if (_s.Work.OnShift) _jobs.StopShift(); else _jobs.StartShift(); }
                break;
            case PhonePage.Gps:
                if (i == 0) _transport.SetDestination("Paleto Bay"); else if (i == 1) _transport.SetDestination("Sandy Shores");
                else if (i == 2) _transport.SetDestination("Los Santos"); else if (i == 3) _transport.SetDestination("Hospital");
                else if (i == 4) _transport.SetDestination("Gas Station");
                break;
            case PhonePage.Social: if (i == 1) _social.SendMessage(); else Notify("Контактов: " + _s.Social.Contacts.Count); break;
            case PhonePage.Police: if (i == 0) Notify("Розыск: " + _s.Crime.Heat); else if (i == 1) _crime.ClearHeat(); break;
            case PhonePage.Crime: if (i == 0) _crime.UnlockCarThiefCareer(); else if (i == 1) _crime.CommitStreetCrime(); break;
            case PhonePage.Life:
                if (i == 0) _life.Eat(); else if (i == 1) _life.Drink();
                else Notify($"Голод {_s.Life.Hunger}% | Жажда {_s.Life.Thirst}% | Энергия {_s.Life.Energy}%");
                break;
            case PhonePage.Settings: if (i == 0) Save(); else Notify("SHWEZOV RP — single-player roleplay simulation"); break;
        }
        Save();
    }

    private void EnforceVehicleRules()
    {
        if (DateTime.UtcNow < _nextVehicleRuleCheck) return;
        _nextVehicleRuleCheck = DateTime.UtcNow.AddMilliseconds(500);
        var player = Game.Player.Character;
        if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, player.Handle, false))
        {
            _vehicleExitRequested = false;
            return;
        }
        int vehicle = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, player.Handle, false);
        if (vehicle == 0 || Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, vehicle, -1, false) != player.Handle)
        {
            _vehicleExitRequested = false;
            return;
        }
        uint model = Function.Call<uint>(Hash.GET_ENTITY_MODEL, vehicle);
        uint taxi = Function.Call<uint>(Hash.GET_HASH_KEY, "taxi");
        uint bus = Function.Call<uint>(Hash.GET_HASH_KEY, "bus");
        uint coach = Function.Call<uint>(Hash.GET_HASH_KEY, "coach");
        bool owned = _s.Transport.OwnedVehicles.Exists(name => Function.Call<uint>(Hash.GET_HASH_KEY, name) == model);
        if (owned || model == taxi || model == bus || model == coach || _crime.CanStealCars)
        {
            _vehicleExitRequested = false;
            return;
        }
        if (_vehicleExitRequested) return;
        Function.Call(Hash.TASK_LEAVE_VEHICLE, player.Handle, vehicle, 0);
        _vehicleExitRequested = true;
        Notify("Личный транспорт недоступен. Угон откроется в криминальной карьере.");
    }

    private void ApplyOfflineSummary()
    {
        double hours = Math.Clamp((DateTime.UtcNow - _s.LastSimulationUtc).TotalHours, 0, 12);
        int h = (int)Math.Floor(hours);
        _s.Life.Hunger = Math.Max(0, _s.Life.Hunger - h);
        _s.Life.Thirst = Math.Max(0, _s.Life.Thirst - h * 2);
        _s.Life.Energy = Math.Max(0, _s.Life.Energy - h);
        _s.LastSimulationUtc = DateTime.UtcNow;
        _economy.ChargeRent(_s.Housing.MonthlyRent, DateTime.UtcNow.ToString("yyyy-MM"));
    }

    private void Notify(string message)
    {
        FileLogger.Info("NOTIFY", message);
        _notification = message; _notificationUntil = DateTime.UtcNow.AddSeconds(4);
        _s.Notifications.Insert(0, message); if (_s.Notifications.Count > 30) _s.Notifications.RemoveAt(30);
    }
    private void Save()
    {
        try { _save.Save(_s); Notify("SHWEZOV: сохранено"); }
        catch (Exception ex)
        {
            FileLogger.Error("SAVE", "Failed to save player state", ex);
            Notify("Ошибка сохранения: " + ex.GetType().Name);
        }
    }
}
