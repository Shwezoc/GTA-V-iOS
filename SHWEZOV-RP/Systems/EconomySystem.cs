using System;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class EconomySystem
{
    private readonly RPState _s;
    private readonly Action<string> _notify;
    public EconomySystem(RPState state, Action<string> notify) { _s = state; _notify = notify; }

    public bool Deposit(decimal amount)
    {
        if (amount <= 0 || _s.Economy.Cash < amount) return false;
        _s.Economy.Cash -= amount; _s.Economy.Bank += amount;
        Log("deposit", amount, "bank", "Cash deposit"); _notify($"Внесено в банк: {Money(amount)}"); return true;
    }
    public bool Withdraw(decimal amount)
    {
        if (amount <= 0 || _s.Economy.Bank < amount) return false;
        _s.Economy.Bank -= amount; _s.Economy.Cash += amount;
        Log("withdrawal", amount, "cash", "ATM withdrawal"); _notify($"Снято наличными: {Money(amount)}"); return true;
    }
    public bool SpendCash(decimal amount, string reason)
    {
        if (amount <= 0 || _s.Economy.Cash < amount) { _notify("Недостаточно наличных"); return false; }
        _s.Economy.Cash -= amount; Log("purchase", amount, "cash", reason); return true;
    }
    public bool SpendBank(decimal amount, string reason)
    {
        if (amount <= 0 || _s.Economy.Bank < amount) { _notify("Недостаточно средств на счёте"); return false; }
        _s.Economy.Bank -= amount; Log("payment", amount, "bank", reason); return true;
    }
    public void AddCash(decimal amount, string reason, bool dirty = false)
    {
        if (amount <= 0) return;
        if (dirty) _s.Economy.DirtyCash += amount; else _s.Economy.Cash += amount;
        Log(dirty ? "illegal_income" : "income", amount, dirty ? "dirty_cash" : "cash", reason);
    }
    public bool Launder(decimal amount)
    {
        if (amount <= 0 || _s.Economy.DirtyCash < amount) return false;
        decimal fee = Math.Round(amount * 0.20m, 2);
        _s.Economy.DirtyCash -= amount; _s.Economy.Cash += amount - fee;
        Log("laundering", amount, "dirty_cash", $"Laundering fee {Money(fee)}");
        _notify($"Легализовано {Money(amount - fee)}. Комиссия {Money(fee)}"); return true;
    }
    public void ChargeRent(decimal amount, string month)
    {
        if (_s.Housing.LastRentMonth == month) return;
        if (_s.Economy.Bank >= amount)
        {
            _s.Economy.Bank -= amount; Log("rent", amount, "bank", "Paleto Bay monthly rent");
            _notify($"Аренда оплачена: {Money(amount)}");
        }
        else { _s.Housing.RentArrears += amount; _notify("Не хватает денег на аренду. Образовалась задолженность."); }
        _s.Housing.LastRentMonth = month;
    }
    public static string Money(decimal amount) => "$" + amount.ToString("N2");
    private void Log(string type, decimal amount, string account, string description)
    {
        _s.Transactions.Insert(0, new RPTransaction { Type = type, Amount = amount, Account = account, Description = description });
        if (_s.Transactions.Count > 250) _s.Transactions.RemoveAt(250);
    }
}