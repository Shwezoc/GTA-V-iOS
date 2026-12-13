using System;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class LifeHousingSystem
{
    private readonly RPState _s; private readonly EconomySystem _economy; private readonly Action<string> _notify;
    private DateTime _nextTick = DateTime.UtcNow.AddMinutes(2);
    public LifeHousingSystem(RPState state, EconomySystem economy, Action<string> notify) { _s = state; _economy = economy; _notify = notify; }

    public void Tick()
    {
        if (DateTime.UtcNow < _nextTick) return;
        _nextTick = DateTime.UtcNow.AddMinutes(2);
        _s.Life.Hunger = Math.Max(0, _s.Life.Hunger - 1);
        _s.Life.Thirst = Math.Max(0, _s.Life.Thirst - 2);
        _s.Life.Energy = Math.Max(0, _s.Life.Energy - 1);
        _s.Life.Hygiene = Math.Max(0, _s.Life.Hygiene - 1);
        _s.Life.Stress = Math.Min(100, _s.Life.Stress + 1);
        _s.Life.LastNeedsTickUtc = DateTime.UtcNow;
        if (_s.Life.Hunger < 20 || _s.Life.Thirst < 20 || _s.Life.Energy < 15) _notify("Самочувствие ухудшается. Проверьте LIFE.");
    }
    public bool Eat() { if (!_economy.SpendCash(8m, "Food")) return false; _s.Life.Hunger = Math.Min(100, _s.Life.Hunger + 25); _notify("Перекус: голод уменьшен"); return true; }
    public bool Drink() { if (!_economy.SpendCash(4m, "Water")) return false; _s.Life.Thirst = Math.Min(100, _s.Life.Thirst + 35); _notify("Вода куплена"); return true; }
    public void Sleep() { _s.Life.Energy = 100; _s.Life.Stress = Math.Max(0, _s.Life.Stress - 30); _s.Life.Health = Math.Min(100, _s.Life.Health + 10); _notify("Вы отдохнули дома в Paleto Bay"); }
    public void Shower() { _s.Life.Hygiene = 100; _s.Life.Stress = Math.Max(0, _s.Life.Stress - 5); _notify("Вы приняли душ"); }
    public void PayArrears()
    {
        decimal due = _s.Housing.RentArrears;
        if (due <= 0) { _notify("Задолженности по аренде нет"); return; }
        if (_economy.SpendBank(due, "Rent arrears")) { _s.Housing.RentArrears = 0; _notify("Задолженность погашена"); }
    }
}