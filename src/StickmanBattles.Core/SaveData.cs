using System.Text.Json;
using System.Text.Json.Serialization;

namespace StickmanBattles.Core;

public sealed class FighterRecord
{
    public string Name { get; set; } = "";          // fixed id (the color)
    public string DisplayName { get; set; } = "";   // what you call them
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Parries { get; set; }
    public int Dodges { get; set; }
    public int BestStreak { get; set; }
    public int Tournaments { get; set; }
    public int BossKills { get; set; }
    public float Aggression { get; set; }
    public int Xp { get; set; }
    public List<string> Owned { get; set; } = new();
    public string Hat { get; set; } = "";
    public string Armor { get; set; } = "";
    public string Cape { get; set; } = "";
    /// <summary>Wear the best unlocked gear automatically. Turned off when you dress the fighter yourself.</summary>
    public bool AutoGear { get; set; } = true;
    /// <summary>Personality (see Trait). Picked at random the first time; you can change it.</summary>
    public string Trait { get; set; } = "";
    /// <summary>Who this fighter has knocked out, and who has knocked it out (by fighter id).</summary>
    public Dictionary<string, int> Kills { get; set; } = new();
    public Dictionary<string, int> KilledBy { get; set; } = new();
    public BrainData Brain { get; set; } = new();
    /// <summary>
    /// What this fighter has noticed about each opponent's habits (by fighter id):
    /// shares of [attack, block, dodge, retreat] when they're close, plus how many times it has watched them.
    /// </summary>
    public Dictionary<string, float[]> Reads { get; set; } = new();
    /// <summary>Knockouts won and lost with each weapon (by weapon name): [wins, losses].</summary>
    public Dictionary<string, int[]> WeaponStats { get; set; } = new();

    [JsonIgnore] public int Level => 1 + (int)Math.Sqrt(Xp / 25.0);
    [JsonIgnore] public string Shown => string.IsNullOrWhiteSpace(DisplayName) ? Name : DisplayName;

    /// <summary>The fighter that has beaten this one most often (at least 3 times).</summary>
    [JsonIgnore]
    public string? Rival => KilledBy.Where(kv => kv.Value >= (Trait == "Vengeful" ? 2 : 3)).OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();

    public void SetSlot(GearSlot slot, string id)
    {
        switch (slot)
        {
            case GearSlot.Hat: Hat = id; break;
            case GearSlot.Armor: Armor = id; break;
            case GearSlot.Cape: Cape = id; break;
        }
    }
}

/// <summary>One king's time on the hill: how many challengers they beat before losing.</summary>
public sealed class Reign
{
    public string King { get; set; } = "";       // fighter id
    public string KingName { get; set; } = "";
    public string Weapon { get; set; } = "";
    public DateTime Started { get; set; }
    public DateTime? Ended { get; set; }
    public int Survived { get; set; }
    public string EndedBy { get; set; } = "";
}

public sealed class Bet
{
    public DateTime When { get; set; }
    public string Pick { get; set; } = "";       // fighter id, or "team0"/"team1"
    public string PickName { get; set; } = "";
    public int Amount { get; set; }
    public float Odds { get; set; }
    public int Payout { get; set; }              // 0 while open; -Amount if lost
    public bool Settled { get; set; }
}

public sealed class SaveData
{
    public int Version { get; set; } = 3;
    public int Rounds { get; set; }
    public int Points { get; set; } = 100;
    public int BestPoints { get; set; } = 100;
    public int TournamentsHeld { get; set; }
    public int BossesSlain { get; set; }
    public Dictionary<string, FighterRecord> Fighters { get; set; } = new();
    public List<Reign> Reigns { get; set; } = new();
    public List<Bet> Bets { get; set; } = new();
    /// <summary>How far each team (red, blue) has built its fort.</summary>
    public int[] FortLevels { get; set; } = { 1, 1 };

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static SaveData Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path), Options) ?? new SaveData();
        }
        catch
        {
            // Keep a copy of an unreadable save rather than silently losing it.
            try { File.Copy(path, path + ".broken", overwrite: true); } catch { }
        }
        return new SaveData();
    }

    public void Save(string path)
    {
        if (Reigns.Count > 500) Reigns.RemoveRange(0, Reigns.Count - 500);
        if (Bets.Count > 200) Bets.RemoveRange(0, Bets.Count - 200);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, path, overwrite: true);
    }
}

public enum ArenaSize { Strip, Half, FullScreen }
public enum TerrainMode { None, Generated, Windows, Both }
public enum EventRate { Off, Rare, Normal, Often }
public enum Corner { TopLeft, TopRight }

public sealed class Settings
{
    // game
    [JsonConverter(typeof(JsonStringEnumConverter))] public GameMode Mode { get; set; } = GameMode.Duel;
    public int Fighters { get; set; } = 4;
    /// <summary>Fighters per side in team fights (2 vs 2 up to 5 vs 5).</summary>
    public int TeamSize { get; set; } = 2;
    /// <summary>Fighters have personalities that change how they fight.</summary>
    public bool Personalities { get; set; } = true;
    /// <summary>Speech-bubble taunts and celebrations.</summary>
    public bool Taunts { get; set; } = true;
    /// <summary>Team forts, raids, and the king's banner.</summary>
    public bool Forts { get; set; } = true;
    [JsonConverter(typeof(JsonStringEnumConverter))] public WeatherSetting Weather { get; set; } = WeatherSetting.Seasons;
    /// <summary>Night falls on the real clock, and fighters light lanterns.</summary>
    public bool DayNight { get; set; } = true;
    /// <summary>Snow settling, autumn leaves, spring flowers, summer fireflies.</summary>
    public bool SeasonalTouches { get; set; } = true;
    public float Scale { get; set; } = 1.5f;
    public int StripHeight { get; set; } = 200;
    [JsonConverter(typeof(JsonStringEnumConverter))] public ArenaSize Arena { get; set; } = ArenaSize.Strip;
    [JsonConverter(typeof(JsonStringEnumConverter))] public TerrainMode Terrain { get; set; } = TerrainMode.Generated;
    public float GameSpeed { get; set; } = 1.0f;
    public bool Learning { get; set; } = true;
    public bool SlowMotion { get; set; } = true;
    public bool Ragdolls { get; set; } = true;
    public bool SuddenDeath { get; set; } = true;
    [JsonConverter(typeof(JsonStringEnumConverter))] public EventRate Bosses { get; set; } = EventRate.Rare;
    [JsonConverter(typeof(JsonStringEnumConverter))] public EventRate Tournaments { get; set; } = EventRate.Rare;
    public bool LevelBonuses { get; set; } = true;
    public bool FallDamage { get; set; } = true;
    /// <summary>Fighters sometimes bring a war dog along.</summary>
    public bool Companions { get; set; } = true;
    /// <summary>Birds and rabbits wander through and scatter.</summary>
    public bool Critters { get; set; } = true;
    public int Fps { get; set; } = 60;

    // reactions
    public bool ReactToMouse { get; set; } = true;
    public bool ReactToTyping { get; set; } = true;

    // display
    public bool ShowHud { get; set; } = true;
    public bool ShowDamageNumbers { get; set; } = true;
    public bool ShowLeaderboard { get; set; } = false;
    [JsonConverter(typeof(JsonStringEnumConverter))] public Corner LeaderboardCorner { get; set; } = Corner.TopRight;
    public bool ShowReignsOnLeaderboard { get; set; } = true;

    // sound
    public bool SoundOn { get; set; } = true;
    public float Volume { get; set; } = 0.2f;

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

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this, Options), Options)!;
}
