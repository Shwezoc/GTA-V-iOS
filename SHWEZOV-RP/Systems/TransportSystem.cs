using System;
using GTA;
using GTA.Math;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class TransportSystem
{
    private readonly RPState _s; private readonly EconomySystem _economy; private readonly Action<string> _notify;
    private Vehicle? _taxi; private int _driver; private Vector3 _destination; private string _destinationName = "Paleto Bay"; private bool _active;
    public TransportSystem(RPState state, EconomySystem economy, Action<string> notify) { _s = state; _economy = economy; _notify = notify; }
    public void SetDestination(string name) { _destinationName = name; _s.Transport.SelectedDestination = name; _notify("GPS: " + name); }
    public void BuyUsedCar()
    {
        if (_s.Transport.OwnedVehicles.Contains("blista")) { _notify("У вас уже есть Blista"); return; }
        var player = Game.Player.Character;
        var model = new Model("blista");
        model.Request(3000);
        if (!model.IsLoaded) { _notify("Не удалось загрузить модель автомобиля"); return; }
        var car = Vehicle.Create(model, player.Position + player.ForwardVector * 5f, player.Heading);
        if (car == null || !car.Exists()) { _notify("Не удалось создать автомобиль"); return; }
        if (!_economy.SpendCash(2500m, "Used Blista purchase"))
        {
            car.Delete();
            return;
        }
        _s.Transport.OwnedVehicles.Add("blista");
        _s.Transport.HasRegisteredVehicle = true;
        _s.Transport.LastVehicleModel = "blista";
        _s.Transport.LastVehicleX = car.Position.X;
        _s.Transport.LastVehicleY = car.Position.Y;
        _s.Transport.LastVehicleZ = car.Position.Z;
        _s.Transport.LastVehicleHeading = car.Heading;
        _notify("Покупка оформлена: Blista зарегистрирована на ваше имя");
    }

    public void CallTaxi()
    {
        if (_active) { _notify("Такси уже в пути"); return; }
        var player = Game.Player.Character;
        var model = new Model("taxi"); model.Request(3000);
        if (!model.IsLoaded) { _notify("Не удалось загрузить модель такси"); return; }
        Vector3 spawn = player.Position + player.ForwardVector * 9f;
        _taxi = Vehicle.Create(model, spawn, player.Heading);
        if (_taxi == null || !_taxi.Exists()) { _notify("Не удалось создать такси"); return; }
        _driver = Function.Call<int>(Hash.CREATE_RANDOM_PED_AS_DRIVER, _taxi.Handle, true);
        if (_driver == 0) { _taxi.Delete(); _taxi = null; _notify("Не удалось создать водителя"); return; }
        _destination = Resolve(_destinationName);
        decimal fare = Math.Round(Math.Max(18m, (decimal)Vector3.Distance(player.Position, _destination) * 0.12m), 0);
        if (!_economy.SpendCash(fare, "Taxi fare"))
        {
            _taxi.Delete(); _taxi = null; Function.Call(Hash.DELETE_PED, _driver); _driver = 0; return;
        }
        Function.Call(Hash.SET_PED_INTO_VEHICLE, player.Handle, _taxi.Handle, 0);
        Function.Call(Hash.SET_VEHICLE_ENGINE_ON, _taxi.Handle, true, true, false);
        Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, _driver, _taxi.Handle, _destination.X, _destination.Y, _destination.Z, 18f, 786603, 5f);
        _active = true; _notify($"Такси отправилось в {_destinationName}. Оплата: {EconomySystem.Money(fare)}");
    }
    public void Tick()
    {
        if (!_active || _taxi == null || !_taxi.Exists()) return;
        if (Vector3.Distance(_taxi.Position, _destination) > 35f) return;
        Function.Call(Hash.TASK_VEHICLE_TEMP_ACTION, _driver, _taxi.Handle, 27, 5000);
        _active = false; _s.Transport.LastVehicleModel = "taxi"; _notify("Вы прибыли: " + _destinationName);
    }
    private static Vector3 Resolve(string name) => name switch
    {
        "Sandy Shores" => new Vector3(1853f, 3689f, 34f),
        "Los Santos" => new Vector3(-268f, -957f, 31f),
        "Hospital" => new Vector3(298f, -584f, 43f),
        "Gas Station" => new Vector3(49f, 2778f, 58f),
        _ => new Vector3(-97f, 6460f, 31f)
    };
}