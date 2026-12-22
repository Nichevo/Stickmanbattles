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
    /// <summary>Fighting style (see FightStyle). Picked at random the first time; you can change it.</summary>
    public string Style { get; set; } = "";
    /// <summary>Drawn as a robot.</summary>
    public bool Robot { get; set; }
    public bool RobotRolled { get; set; }
    /// <summary>Dynasty: which generation this is (1 = the founder), the family name, and the ancestors' careers.</summary>
    public int Generation { get; set; } = 1;
    public string Family { get; set; } = "";
    public List<string> Ancestors { get; set; } = new();
    public int FamilyWins { get; set; }
    /// <summary>Bloodlines (v5): what this fighter was born with, and who its parents were.</summary>
    public Genes Genes { get; set; } = new();
    public string ParentA { get; set; } = "";
    public string ParentB { get; set; } = "";
    public string ChildWord { get; set; } = "";      // "Son" or "Daughter", for "Son of Rex and Tilly"
    /// <summary>The partner you picked in the Matchmaker for this fighter's next heir (fighter id), or "" to let them choose.</summary>
    public string Match { get; set; } = "";
    /// <summary>A second colour from the other parent: trims the cape and hat.</summary>
    public string Accent { get; set; } = "";
    [JsonIgnore] public Rgba? AccentColor
    {
        get
        {
            var p = Accent.Split(',');
            return p.Length == 3 && byte.TryParse(p[0], out var r) && byte.TryParse(p[1], out var g) && byte.TryParse(p[2], out var b) ? new Rgba(r, g, b) : null;
        }
    }
    public List<FamilyEntry> Tree { get; set; } = new();
    public int RetireAt { get; set; }
    public int GenStartFights { get; set; }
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
    public string? Rival => KilledBy.Where(kv => !kv.Key.StartsWith("legend-") && kv.Value >= (Trait == "Vengeful" ? 2 : 3)).OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();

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
    /// <summary>How many times each event has happened, and when it last did.</summary>
    public Dictionary<string, int> EventCounts { get; set; } = new();
    public Dictionary<string, DateTime> EventLast { get; set; } = new();
    /// <summary>The Hall of Legends: every legend that has turned up, and who beat them.</summary>
    public Dictionary<string, LegendRecord> Legends { get; set; } = new();
    public int BestPoints { get; set; } = 100;
    public int TournamentsHeld { get; set; }
    public int BossesSlain { get; set; }
    public Dictionary<string, FighterRecord> Fighters { get; set; } = new();
    public List<Reign> Reigns { get; set; } = new();
    public List<Bet> Bets { get; set; } = new();
    /// <summary>How far each team (red, blue) has built its fort.</summary>
    public int[] FortLevels { get; set; } = { 1, 1 };
    /// <summary>Houses in each team's village (grow once the fort is a castle; burned when a fort is sacked).</summary>
    public int[] VillageHouses { get; set; } = { 0, 0 };
    /// <summary>Landmarks each team has built after its village (blacksmith, chapel, training yard, watchtower, great hall).</summary>
    public int[] Landmarks { get; set; } = { 0, 0 };
    /// <summary>v6.1: each team's culture (see Game.CultureNames; -1 not picked yet).</summary>
    public int[] Cultures { get; set; } = { -1, -1 };
    /// <summary>v6.4: each team's age (see Age), what it has learned towards the next one, and the upgrades it picked (five a side: 0 none, 1 attack, 2 defence).</summary>
    public int[] Ages { get; set; } = { 0, 0 };
    public float[] Research { get; set; } = { 0, 0 };
    public int[] AgePicks { get; set; } = new int[10];
    /// <summary>Today's challenge (see Game.Challenges).</summary>
    public string ChallengeDay { get; set; } = "";
    public string ChallengeKind { get; set; } = "";
    public string ChallengeArg { get; set; } = "";
    public int ChallengeGoal { get; set; }
    public int ChallengeProgress { get; set; }
    public bool ChallengeDone { get; set; }
    public int ChallengesCompleted { get; set; }

    /// <summary>Set once this session's kingdoms have started from bare forts, so changing mode or team size doesn't flatten them again.</summary>
    [JsonIgnore] public bool KingdomsStarted { get; set; }

    /// <summary>The panel's "Forget everything": back to a new game, apart from today's challenge (so it can't be earned twice).</summary>
    public void ForgetEverything()
    {
        Fighters.Clear(); Reigns.Clear(); Bets.Clear(); Legends.Clear(); EventCounts.Clear(); EventLast.Clear();
        Rounds = TournamentsHeld = BossesSlain = ChallengesCompleted = 0;
        Points = BestPoints = 100;
        FortLevels = new[] { 1, 1 }; VillageHouses = new[] { 0, 0 }; Landmarks = new[] { 0, 0 }; Cultures = new[] { -1, -1 };
        Ages = new int[2]; Research = new float[2]; AgePicks = new int[10];
        KingdomsStarted = false;
    }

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
        foreach (var f in Fighters.Values) f.Brain.Trim();
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, path, overwrite: true);
    }
}

public enum ArenaSize { Strip, Half, FullScreen }
/// <summary>How quickly kingdoms move through the ages.</summary>
public enum AgePace { Off, Slow, Normal, Fast }
/// <summary>Who picks a side's upgrades.</summary>
public enum UpgradeChoice { Leader, Attack, Defence }
public enum KingdomStyle { Random, OneOfEach, European, Japanese }
/// <summary>v6.3: which kingdom one side gets.</summary>
public enum KingdomChoice { Random, European, Japanese, Highland, Harbour, Northern, Desert }
/// <summary>v6.3: who wears their homeland's clothes.</summary>
public enum ClothesMode { Off, TeamBattles, Everyone }
public enum FireMode { Off, Light, Harsh }
public enum TerrainMode { None, Generated, Windows, Both }
public enum Hemisphere { Auto, North, South }
public enum Backdrop { None, Colosseum, Castle, Trench, MoonBase, Auto }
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
    /// <summary>The announcer box that calls the action.</summary>
    public bool Commentator { get; set; } = true;
    /// <summary>Treasure chests float down now and then.</summary>
    public bool LootChests { get; set; } = true;
    /// <summary>Healers heal and necromancers raise skeletons.</summary>
    public bool Magic { get; set; } = true;
    /// <summary>Raiders roll out catapults, ballistas and battering rams.</summary>
    public bool SiegeWeapons { get; set; } = true;
    /// <summary>Bombs blast holes in ledges; teams build barricades and fighters build ladders.</summary>
    public bool Building { get; set; } = true;
    /// <summary>Fighters have their own fighting styles (stance, swings and habits).</summary>
    public bool FightingStyles { get; set; } = true;
    /// <summary>Draw fighters the old flat way (v4) instead of shaded and lit.</summary>
    public bool ClassicLook { get; set; }
    /// <summary>Use the old GDI+ renderer (slower, flat look) in case the new one has trouble on this PC.</summary>
    public bool CompatRenderer { get; set; }
    /// <summary>Which half of the world you're in, so the seasons are right (Auto guesses from the time zone).</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public Hemisphere Hemisphere { get; set; } = Hemisphere.Auto;
    /// <summary>Optional arena backdrop behind the fighters (None keeps the arena see-through).</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public Backdrop Backdrop { get; set; } = Backdrop.None;
    /// <summary>Plasma blades, laser guns, robots and drones.</summary>
    public bool SciFi { get; set; } = true;
    public bool Enchanted { get; set; } = true;
    public bool Eras { get; set; } = true;
    /// <summary>Legends: heroes and villains from history and myth, beasts and (original) superheroes.</summary>
    public bool Legends { get; set; } = true;
    /// <summary>Big hits, crashes and slams shake the arena.</summary>
    public bool ScreenShake { get; set; } = true;
    /// <summary>Skill stars over each fighter's name.</summary>
    public bool ShowStars { get; set; } = true;
    /// <summary>Replay the best knockout in a corner, in slow motion.</summary>
    public bool InstantReplay { get; set; } = true;
    /// <summary>Some fighters ride in on horses; lances joust.</summary>
    public bool Mounts { get; set; } = true;
    /// <summary>Old fighters retire and their heirs take over, keeping the family's gear and grudges.</summary>
    public bool Dynasties { get; set; } = true;
    /// <summary>What a left click does in interact mode: Grab (and drop crates), Smite, Heal or Food.</summary>
    public HandTool Hand { get; set; } = HandTool.Grab;
    /// <summary>Taskbar events: now and then they raid the Start button, and they react to your laptop's charger.</summary>
    public bool TaskbarEvents { get; set; } = true;
    /// <summary>A new challenge every day; finishing it earns betting points.</summary>
    public bool DailyChallenges { get; set; } = true;
    /// <summary>Winning teams build a little village behind their castle.</summary>
    public bool Villages { get; set; } = true;
    /// <summary>Now and then a flying saucer lands and its crew invades.</summary>
    public bool Aliens { get; set; } = true;
    /// <summary>How often a giant or a dragon turns up.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public EventRate WorldEvents { get; set; } = EventRate.Normal;
    /// <summary>Per-event rates (Off, Rare, Normal, Often) by event key. Missing keys follow the group settings.</summary>
    public Dictionary<string, string> EventRates { get; set; } = new();
    public float Scale { get; set; } = 1.5f;
    public int StripHeight { get; set; } = 200;
    [JsonConverter(typeof(JsonStringEnumConverter))] public ArenaSize Arena { get; set; } = ArenaSize.Strip;
    /// <summary>v6.2: which monitor they fight on (its Windows name, or empty for the main one).</summary>
    public string Monitor { get; set; } = "";
    /// <summary>v6.2: what happens while a game, video or slide show fills their screen.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public FullScreenMode FullScreenApps { get; set; } = FullScreenMode.PauseAndHide;
    /// <summary>v6.2: the smoother fight animation (off: the poses from before).</summary>
    public bool SmoothAnimation { get; set; } = true;
    [JsonConverter(typeof(JsonStringEnumConverter))] public TerrainMode Terrain { get; set; } = TerrainMode.Generated;
    public float GameSpeed { get; set; } = 1.0f;
    public bool Learning { get; set; } = true;
    public bool SlowMotion { get; set; } = true;
    public bool Ragdolls { get; set; } = true;
    public bool SuddenDeath { get; set; } = true;
    [JsonConverter(typeof(JsonStringEnumConverter))] public EventRate Bosses { get; set; } = EventRate.Normal;
    [JsonConverter(typeof(JsonStringEnumConverter))] public EventRate Tournaments { get; set; } = EventRate.Normal;
    public bool LevelBonuses { get; set; } = true;
    public bool FallDamage { get; set; } = true;
    /// <summary>Fighters sometimes bring a war dog along (off by default since v5.1).</summary>
    public bool Companions { get; set; } = false;
    /// <summary>Birds and rabbits wander through and scatter.</summary>
    public bool Critters { get; set; } = true;
    /// <summary>v6: critters are rarer by default; this brings back the old flocks.</summary>
    public bool LotsOfCritters { get; set; }
    /// <summary>v6: hard blows can hurt a leg (limp) or an arm (slower swings, dropped shield).</summary>
    public bool Injuries { get; set; } = true;
    /// <summary>v6: in team fights, fighters pair off into one-on-one duels.</summary>
    public bool PairOff { get; set; } = true;
    /// <summary>v6.3: which kingdom each side gets. Random picks two different ones from those not left out.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public KingdomChoice RedKingdom { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))] public KingdomChoice BlueKingdom { get; set; }
    /// <summary>v6.3: cultures that never turn up at random (names from Game.CultureNames).</summary>
    public List<string> KingdomsLeftOut { get; set; } = new();
    /// <summary>v6.3: fighters dress like their homeland.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public ClothesMode CultureClothes { get; set; } = ClothesMode.Everyone;
    /// <summary>v6.1's setting, from when there were two cultures. Read from old settings and turned into the two above.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public KingdomStyle Kingdoms { get; set; } = KingdomStyle.Random;
    /// <summary>v6.1: buildings can catch fire, burn down to ruins and be rebuilt.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public FireMode Fire { get; set; } = FireMode.Light;
    /// <summary>v6.1: each kingdom's fighters lean towards its own weapons (longswords and axes, or katanas and spears).</summary>
    public bool CultureWeapons { get; set; } = true;
    /// <summary>v6.1.1: off (the default) means kingdoms start from a bare fort each time the game starts.</summary>
    public bool KingdomsCarryOver { get; set; }
    /// <summary>v6.4: kingdoms move through the ages from Wood to Steam, at this pace.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public AgePace TechAges { get; set; } = AgePace.Normal;
    [JsonConverter(typeof(JsonStringEnumConverter))] public Age FirstAge { get; set; } = Age.Wood;
    [JsonConverter(typeof(JsonStringEnumConverter))] public Age LastAge { get; set; } = Age.Steam;
    /// <summary>v6.4: which upgrade each side goes for in every age.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public UpgradeChoice RedUpgrades { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))] public UpgradeChoice BlueUpgrades { get; set; }
    /// <summary>v6.4: muskets, blunderbusses, flintlocks, steam hammers and rivet guns.</summary>
    public bool Powder { get; set; } = true;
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

    /// <summary>Which version's defaults these settings have been brought up to.</summary>
    public int SettingsVersion { get; set; } = CurrentVersion;
    public const int CurrentVersion = 51;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// v5.1: war dogs off, and every extra event and feature switched on (anything set to Off goes back to its normal rate).
    /// Runs once on settings saved by an older version.
    /// </summary>
    public void Upgrade()
    {
        if (SettingsVersion >= CurrentVersion) return;
        Companions = false;
        Legends = Eras = Enchanted = SciFi = Aliens = Mounts = Magic = LootChests = TaskbarEvents = Villages = true;
        SiegeWeapons = Building = Forts = DailyChallenges = Dynasties = true;
        if (Bosses == EventRate.Off) Bosses = EventRate.Normal;
        if (Tournaments == EventRate.Off) Tournaments = EventRate.Normal;
        if (WorldEvents == EventRate.Off) WorldEvents = EventRate.Normal;
        foreach (var k in EventRates.Where(kv => kv.Value == nameof(EventRate.Off)).Select(kv => kv.Key).ToList()) EventRates.Remove(k);
        SettingsVersion = CurrentVersion;
    }

    /// <summary>v6.3: the old "Both European" and "Both Japanese" become a choice for each side.</summary>
    private void SplitKingdoms()
    {
        if (Kingdoms is KingdomStyle.European or KingdomStyle.Japanese) RedKingdom = BlueKingdom = Kingdoms == KingdomStyle.European ? KingdomChoice.European : KingdomChoice.Japanese;
        Kingdoms = KingdomStyle.Random;
    }

    public static Settings LoadOrCreate(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path);
                var s = JsonSerializer.Deserialize<Settings>(text, Options) ?? new Settings();
                // settings from before v5.1 don't have a version yet
                using (var doc = JsonDocument.Parse(text))
                    if (!doc.RootElement.TryGetProperty(nameof(SettingsVersion), out _)) s.SettingsVersion = 0;
                s.KingdomsLeftOut ??= new();
                s.SplitKingdoms();
                if (s.SettingsVersion < CurrentVersion) { s.Upgrade(); s.Save(path); }
                return s;
            }
            File.WriteAllText(path, JsonSerializer.Serialize(new Settings(), Options));
        }
        catch
        {
            // Keep a copy of unreadable settings: the next save would write the defaults over them.
            try { File.Copy(path, path + ".broken", overwrite: true); } catch { }
        }
        return new Settings();
    }

    public void Save(string path)
    {
        // write beside it and swap, so a crash or power cut half way can't leave a broken file
        try
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
            File.Move(tmp, path, overwrite: true);
        }
        catch { }
    }

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this, Options), Options)!;
}

public sealed class LegendRecord
{
    public int Seen { get; set; }
    public int Beaten { get; set; }
    public int KOs { get; set; }                 // fighters they knocked out
    public string LastBeatenBy { get; set; } = "";
    public DateTime LastSeen { get; set; }
}

/// <summary>Inherited strengths. 1.0 is average; each runs roughly 0.9 to 1.12.</summary>
public sealed class Genes
{
    public float Strength { get; set; } = 1;   // damage
    public float Toughness { get; set; } = 1;  // health
    public float Speed { get; set; } = 1;      // footwork
    public float Reach { get; set; } = 1;      // arm length
    public float Reflex { get; set; } = 1;     // parry timing and reactions
    public List<string> Gifts { get; set; } = new();
    public List<string> Flaws { get; set; } = new();

    public Genes Copy() => new() { Strength = Strength, Toughness = Toughness, Speed = Speed, Reach = Reach, Reflex = Reflex, Gifts = new(Gifts), Flaws = new(Flaws) };
}

/// <summary>One generation in a family tree.</summary>
public sealed class FamilyEntry
{
    public string Name { get; set; } = "";
    public string ParentA { get; set; } = "";
    public string ParentB { get; set; } = "";
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Level { get; set; }
    public List<string> Gifts { get; set; } = new();
    public List<string> Flaws { get; set; } = new();
}
