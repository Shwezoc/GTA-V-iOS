using System;
using System.IO;
using System.Text.Json;

namespace SHWEZOV.RP.Core;

public sealed class SaveService
{
    private readonly string _directory;
    private readonly string _savePath;
    private readonly string _backupPath;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public SaveService()
    {
        _directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SHWEZOV_RP");
        _savePath = Path.Combine(_directory, "player.json");
        _backupPath = Path.Combine(_directory, "player.backup.json");
        Directory.CreateDirectory(_directory);
    }

    public RPState Load()
    {
        try
        {
            if (File.Exists(_savePath))
            {
                var state = JsonSerializer.Deserialize<RPState>(File.ReadAllText(_savePath), Options);
                if (state != null) return Normalize(state);
            }
        }
        catch { }
        try
        {
            if (File.Exists(_backupPath))
            {
                var state = JsonSerializer.Deserialize<RPState>(File.ReadAllText(_backupPath), Options);
                if (state != null) return Normalize(state);
            }
        }
        catch { }
        return new RPState();
    }

    public void Save(RPState state)
    {
        Directory.CreateDirectory(_directory);
        state.LastSavedUtc = DateTime.UtcNow;
        string temp = _savePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, Options));
        if (File.Exists(_savePath)) File.Copy(_savePath, _backupPath, true);
        File.Move(temp, _savePath, true);
    }

    private static RPState Normalize(RPState s)
    {
        s.Character ??= new CharacterData(); s.Economy ??= new EconomyData();
        s.Work ??= new WorkData(); s.Life ??= new LifeData(); s.Housing ??= new HousingData();
        s.Crime ??= new CrimeData(); s.Social ??= new SocialData(); s.Transport ??= new TransportData();
        s.Transactions ??= new(); s.Messages ??= new(); s.Notifications ??= new();
        s.SchemaVersion = 1;
        return s;
    }
}