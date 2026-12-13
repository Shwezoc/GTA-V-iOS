using System;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class JobSystem
{
    private readonly RPState _s; private readonly EconomySystem _economy; private readonly Action<string> _notify;
    private DateTime _nextTick = DateTime.UtcNow;
    public JobSystem(RPState state, EconomySystem economy, Action<string> notify) { _s = state; _economy = economy; _notify = notify; }

    public void SelectJob(string name)
    {
        StopShift();
        _s.Work.CurrentJob = name;
        _s.Work.HourlyWage = name switch { "Store Clerk" => 16m, "Farm Worker" => 18m, "Mechanic Assistant" => 20m, "Lumber Worker" => 22m, _ => 0m };
        _notify(_s.Work.HourlyWage > 0 ? $"Новая работа: {name}, {_s.Work.HourlyWage:C0}/час" : "Вы безработный");
    }
    public void StartShift()
    {
        if (_s.Work.HourlyWage <= 0) { _notify("Сначала устройтесь на работу"); return; }
        if (_s.Work.OnShift) { _notify("Смена уже идёт"); return; }
        _s.Work.OnShift = true; _s.Work.ShiftStartedUtc = DateTime.UtcNow; _s.Work.LastPaidUtc = DateTime.UtcNow;
        _s.Work.WageRemainder = 0; _nextTick = DateTime.UtcNow.AddSeconds(15); _notify("Рабочая смена началась");
    }
    public void StopShift()
    {
        if (!_s.Work.OnShift) return;
        _s.Work.OnShift = false; _notify($"Смена завершена. Опыт: {_s.Work.ExperienceMinutes} минут");
    }
    public void Tick()
    {
        if (!_s.Work.OnShift || DateTime.UtcNow < _nextTick) return;
        _nextTick = DateTime.UtcNow.AddSeconds(15);
        decimal minutes = (decimal)(DateTime.UtcNow - _s.Work.LastPaidUtc).TotalMinutes;
        if (minutes <= 0) return;
        _s.Work.LastPaidUtc = DateTime.UtcNow; _s.Work.ExperienceMinutes += (int)Math.Floor(minutes);
        _s.Work.WageRemainder += _s.Work.HourlyWage * minutes / 60m;
        if (_s.Work.WageRemainder >= 1m)
        {
            decimal pay = Math.Floor(_s.Work.WageRemainder); _s.Work.WageRemainder -= pay;
            _economy.AddCash(pay, $"Shift pay — {_s.Work.CurrentJob}"); _notify($"Зарплата: {EconomySystem.Money(pay)}");
        }
    }
}