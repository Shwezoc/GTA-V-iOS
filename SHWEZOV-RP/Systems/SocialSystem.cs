using System;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.Systems;

public sealed class SocialSystem
{
    private readonly RPState _s; private readonly Action<string> _notify;
    public SocialSystem(RPState state, Action<string> notify) { _s = state; _notify = notify; }
    public void AddLocalContact()
    {
        if (_s.Social.Contacts.Count >= 12) { _notify("Список контактов заполнен"); return; }
        string[] names = { "Derek Miles", "Maya Reed", "Ethan Brooks", "Sofia Carter", "Noah Hayes" };
        string name = names[_s.Social.Contacts.Count % names.Length];
        if (_s.Social.Contacts.Exists(c => c.Name == name)) { _notify("Новых знакомств поблизости нет"); return; }
        _s.Social.Contacts.Add(new RPContact { Name = name, Phone = "555-01" + (10 + _s.Social.Contacts.Count), Trust = 5, Affinity = 5 });
        _notify($"Новый контакт: {name}");
    }
    public void SendMessage()
    {
        if (_s.Social.Contacts.Count == 0) { _notify("Пока нет контактов. Познакомьтесь с кем-нибудь."); return; }
        var c = _s.Social.Contacts[0];
        _s.Messages.Insert(0, new RPMessage { From = _s.Character.FirstName, To = c.Name, Body = "Привет! Как дела?" });
        c.LastContactUtc = DateTime.UtcNow; c.Affinity = Math.Min(100, c.Affinity + 1);
        _notify($"Сообщение отправлено: {c.Name}");
    }
    public void Tick()
    {
        if (_s.Social.Contacts.Count == 0) return;
        var c = _s.Social.Contacts[0];
        if (c.Muted || DateTime.UtcNow - c.LastContactUtc < TimeSpan.FromHours(4)) return;
        c.LastContactUtc = DateTime.UtcNow;
        _s.Messages.Insert(0, new RPMessage { From = c.Name, To = _s.Character.FirstName, Body = "Как ты? Давно не виделись." });
        _s.Notifications.Insert(0, $"{c.Name}: новое сообщение");
        if (_s.Messages.Count > 100) _s.Messages.RemoveAt(100);
        if (_s.Notifications.Count > 30) _s.Notifications.RemoveAt(30);
        _notify($"Новое сообщение от {c.Name}");
    }
}