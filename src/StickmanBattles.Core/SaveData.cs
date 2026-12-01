using System.Text.Json;

namespace StickmanBattles.Core;

public sealed class FighterRecord
{
    public string Name { get; set; } = "";
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Parries { get; set; }
    public int Dodges { get; set; }
    public int BestStreak { get; set; }
    public float Aggression { get; set; }
    public BrainData Brain { get; set; } = new();
}

public sealed class SaveData
{
    public int Version { get; set; } = 2;
    public int Rounds { get; set; }
    public Dictionary<string, FighterRecord> Fighters { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static SaveData Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path), Options) ?? new SaveData();
        }
        catch { /* corrupt save: start fresh */ }
        return new SaveData();
    }

    public void Save(string path)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, path, overwrite: true);
    }
}

public sealed class Settings
{
    /// <summary>Duel (1v1 king of the hill), Teams (2v2) or FreeForAll.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
    public GameMode Mode { get; set; } = GameMode.Duel;
    /// <summary>How many stickmen in free for all (3 to 8).</summary>
    public int Fighters { get; set; } = 4;
    /// <summary>Size multiplier for the stickmen (also in the tray menu).</summary>
    public float Scale { get; set; } = 1.5f;
    /// <summary>Height of the battle strip at the bottom of the screen, in pixels at 100% Windows scaling.</summary>
    public int StripHeight { get; set; } = 200;
    /// <summary>1.0 is normal speed.</summary>
    public float GameSpeed { get; set; } = 1.0f;
    /// <summary>Set to false to stop the fighters learning (they keep what they already learned).</summary>
    public bool Learning { get; set; } = true;
    public bool ShowHud { get; set; } = true;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Settings LoadOrCreate(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new Settings();
            File.WriteAllText(path, JsonSerializer.Serialize(new Settings(), Options));
        }
        catch { }
        return new Settings();
    }

    public void Save(string path)
    {
        try { File.WriteAllText(path, JsonSerializer.Serialize(this, Options)); } catch { }
    }
}
