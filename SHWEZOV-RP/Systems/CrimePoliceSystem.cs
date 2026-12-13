using System;
using GTA;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class CrimePoliceSystem
{
    private readonly RPState _s; private readonly EconomySystem _economy; private readonly Action<string> _notify;
    public CrimePoliceSystem(RPState state, EconomySystem economy, Action<string> notify) { _s = state; _economy = economy; _notify = notify; }
    public bool CanStealCars => _s.Crime.CarThiefCareerUnlocked;
    public void UnlockCarThiefCareer() { _s.Crime.CarThiefCareerUnlocked = true; _s.Character.CriminalReputation++; _notify("Открыта криминальная специализация: угонщик автомобилей"); }
    public void CommitStreetCrime()
    {
        int heat = 1 + (DateTime.UtcNow.Second % 2);
        _s.Crime.Heat = Math.Min(5, _s.Crime.Heat + heat);
        _s.Character.CriminalReputation += 2; _economy.AddCash(35m, "Street crime", true);
        ApplyWantedLevel(); _notify("Преступление совершено. Грязные деньги +$35. Риск полиции вырос.");
    }
    public void ApplyWantedLevel()
    {
        int level = Math.Clamp(_s.Crime.Heat, 0, 5);
        Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player.Handle, level, false);
        Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player.Handle, false);
    }
    public void ClearHeat()
    {
        _s.Crime.Heat = 0; Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player.Handle);
        _notify("Розыск снят в рамках RP-системы");
    }
    public void Tick() { if (_s.Crime.Heat > 0) ApplyWantedLevel(); }
}