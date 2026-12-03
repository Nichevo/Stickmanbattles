namespace StickmanBattles.Core;

/// <summary>The eight special buildings: four European, then four Japanese, in the order each culture builds them.</summary>
public enum LandmarkKind { Forge, Stables, GreatHall, SiegeWorkshop, Swordsmith, Dojo, Shrine, FireTower }

/// <summary>A house or landmark on fire. Only the newest building of a village can burn, so the count stays a count.</summary>
public sealed class BuildingFire
{
    public int Team;
    public bool Landmark;
    public int Index;
    public float X;
    public float Burn;          // seconds it has burned
    public float Needed;        // seconds until it's gone
    public bool Raid;           // set by raiders: nobody can save it
    public float Out;           // > 0 while the last flames die away after it's put out
}

/// <summary>What's left after a fire: blackened posts and a beam, smoking for a while.</summary>
public sealed class Ruin
{
    public int Team;
    public bool Landmark;
    public int Index;
    public int Culture;
    public float X;
    public float Until;
    public float Born;
}

/// <summary>A building going up: scaffolding and a builder for a few seconds.</summary>
public sealed class Rising
{
    public int Team;
    public bool Landmark;
    public int Index;
    public float X;
    public float Start;
    public const float Time = 7f;
}

/// <summary>
/// v6.1: kingdoms with a culture. Each side of the arena is a European or a Japanese kingdom (picked at random, or as set),
/// with its own castle, houses, weapons and four special buildings. Buildings can catch fire, burn to ruins and be rebuilt.
/// </summary>
public sealed partial class Game
{
    public const int European = 0, Japanese = 1;
    public static readonly string[] CultureNames = { "European", "Japanese" };

    private readonly List<BuildingFire> _fires = new();
    private readonly List<Ruin> _ruins = new();
    private readonly List<Rising> _rising = new();
    public IReadOnlyList<BuildingFire> Fires => _fires;
    public IReadOnlyList<Ruin> Ruins => _ruins;
    public IReadOnlyList<Rising> RisingBuildings => _rising;
    public int FiresStarted, FiresPutOut, BuildingsBurned, HornsBlown, BellsRung;

    /// <summary>The culture of a kingdom: team 0 or 1, or -1 for the king's village in 1 vs 1 (fixed by the king's name).</summary>
    public int CultureOf(int team)
    {
        if (team is 0 or 1) return Math.Clamp(Save.Cultures.ElementAtOrDefault(team), 0, 1);
        if (CurrentReign is { } r)
        {
            if (Settings.Kingdoms == KingdomStyle.European) return European;
            if (Settings.Kingdoms == KingdomStyle.Japanese) return Japanese;
            int h = 0;
            foreach (char ch in r.King) h = h * 31 + ch;
            return (h & 1) == 0 ? European : Japanese;
        }
        return European;
    }

    /// <summary>Picks each side's culture when its kingdom is new (a bare palisade with no houses), or when the setting forces it.</summary>
    private void AssignCultures()
    {
        if (Save.Cultures.Length < 2) Save.Cultures = new[] { -1, -1 };
        if (Save.Landmarks.Length == 2) for (int t = 0; t < 2; t++) Save.Landmarks[t] = Math.Min(Save.Landmarks[t], MaxLandmarks);
        bool Fresh(int t) => Save.Cultures[t] < 0 || (Save.FortLevels.ElementAtOrDefault(t) <= 1 && Save.VillageHouses.ElementAtOrDefault(t) == 0 && Save.Landmarks.ElementAtOrDefault(t) == 0);
        switch (Settings.Kingdoms)
        {
            case KingdomStyle.European: Save.Cultures[0] = Save.Cultures[1] = European; return;
            case KingdomStyle.Japanese: Save.Cultures[0] = Save.Cultures[1] = Japanese; return;
            case KingdomStyle.OneOfEach:
                if (Save.Cultures[0] < 0 || Save.Cultures[0] == Save.Cultures[1] || Fresh(0) && Fresh(1))
                {
                    if (Fresh(0) && Fresh(1)) Save.Cultures[0] = _rng.Next(2);
                    else if (Save.Cultures[0] < 0) Save.Cultures[0] = 1 - Math.Max(0, Save.Cultures[1]);
                    Save.Cultures[1] = 1 - Save.Cultures[0];
                }
                return;
            default:
                for (int t = 0; t < 2; t++) if (Fresh(t)) Save.Cultures[t] = _rng.Next(2);
                return;
        }
    }

    /// <summary>Called when a fort falls back to a bare palisade with nothing behind it: the next kingdom there may be different.</summary>
    private void MaybeNewCulture(int team)
    {
        if (Settings.Kingdoms != KingdomStyle.Random || team is not (0 or 1)) return;
        if (Save.FortLevels.ElementAtOrDefault(team) > 1 || Save.VillageHouses.ElementAtOrDefault(team) > 0 || Save.Landmarks.ElementAtOrDefault(team) > 0) return;
        int was = Save.Cultures[team];
        Save.Cultures[team] = _rng.Next(2);
        if (was != Save.Cultures[team])
            Announce($"The {TeamName(team).ToLowerInvariant()} side starts over as a {CultureNames[Save.Cultures[team]]} kingdom.", TeamColors[team], important: false);
    }

    public string FortWord(int team, int level) => (CultureOf(team), level) switch
    {
        (Japanese, 1) => "a bamboo fence",
        (Japanese, 2) => "a plaster wall",
        (Japanese, 3) => "a turret",
        (Japanese, _) => "a castle keep",
        (_, 1) => "a palisade",
        (_, 2) => "a stone wall",
        (_, 3) => "a tower",
        _ => "a castle",
    };

    // ------------------------------------------------------------------ culture weapons

    private static readonly string[][] CultureWeapons =
    {
        new[] { "Longsword", "Axe", "Warhammer", "Mace", "Sword", "Flail", "Crossbow", "Halberd" },
        new[] { "Katana", "Spear", "Glaive", "Bow", "Bo staff", "Nunchaku", "Katana", "Spear" },
    };
    private static readonly float[] CultureShieldChance = { 0.6f, 0.15f };

    /// <summary>About half the time, a teams-mode fighter comes back with one of its kingdom's own weapons.</summary>
    private void MaybeCultureLoadout(Fighter f)
    {
        if (!Settings.CultureWeapons || Forts.Length != 2 || f.Team is not (0 or 1) || f.IsBoss || f.Legend != null || _rng.NextDouble() > 0.5) return;
        var names = CultureWeapons[CultureOf(f.Team)];
        var w = Armory.Weapons.FirstOrDefault(x => x.Name == names[_rng.Next(names.Length)]);
        if (w == null || (w.Ranged && _rng.NextDouble() > 0.5)) return;
        ShieldDef? s = null;
        if (!w.TwoHanded && _rng.NextDouble() < CultureShieldChance[CultureOf(f.Team)])
            s = Armory.Shields.Where(x => x.Shape != ShieldShape.Riot).ElementAt(_rng.Next(Armory.Shields.Count(x => x.Shape != ShieldShape.Riot)));
        f.Loadout = new Loadout(w, s);
    }

    // ------------------------------------------------------------------ building, ruins

    private float BuildingX(int team, bool landmark, int i) => landmark ? LandmarkX(team, i) : VillageHouseX(team, i);

    private void StartRising(int team, bool landmark, int i)
    {
        _ruins.RemoveAll(r => r.Team == team && r.Landmark == landmark && r.Index == i);
        _rising.RemoveAll(r => r.Team == team && r.Landmark == landmark && r.Index == i);
        _rising.Add(new Rising { Team = team, Landmark = landmark, Index = i, X = BuildingX(team, landmark, i), Start = Time });
    }

    private void AddRuin(int team, bool landmark, int i)
    {
        _ruins.RemoveAll(r => r.Team == team && r.Landmark == landmark && r.Index == i);
        _rising.RemoveAll(r => r.Team == team && r.Landmark == landmark && r.Index == i);
        _ruins.Add(new Ruin { Team = team, Landmark = landmark, Index = i, Culture = CultureOf(team), X = BuildingX(team, landmark, i), Until = Time + 45, Born = Time });
    }

    // ------------------------------------------------------------------ fire

    public bool IsBurning(int team, bool landmark, int i) => _fires.Any(f => f.Team == team && f.Landmark == landmark && f.Index == i && f.Out <= 0);

    /// <summary>Sets the newest building of a village alight (the castle never burns). Raid fires can't be put out.</summary>
    private bool IgniteNewest(int team, bool raid)
    {
        if (team is not (0 or 1) || Settings.Fire == FireMode.Off && !raid) return false;
        int lm = LandmarksOf(team), houses = HousesOf(team);
        bool landmark = lm > 0;
        int i = landmark ? lm - 1 : houses - 1;
        if (i < 0) return false;
        var fire = _fires.FirstOrDefault(f => f.Team == team && f.Landmark == landmark && f.Index == i);
        if (fire != null)
        {
            if (raid) { fire.Raid = true; fire.Out = 0; fire.Needed = Math.Min(fire.Needed, fire.Burn + 6); }
            return false;
        }
        _fires.Add(new BuildingFire
        {
            Team = team, Landmark = landmark, Index = i, X = BuildingX(team, landmark, i), Raid = raid,
            Needed = raid ? 6 : Settings.Fire == FireMode.Harsh ? _rng.Range(9f, 13f) : _rng.Range(14f, 20f),
        });
        FiresStarted++;
        string what = landmark ? $"the {LandmarkName(CultureOf(team), i)[2..].TrimStart()}" : $"a {(CultureOf(team) == Japanese ? "townhouse" : "cottage")}";
        AddText($"FIRE! {what} is burning!", new Vec2(BuildingX(team, landmark, i), Ground - 60), 10, new Rgba(230, 110, 30), life: 2.2f);
        Announce($"Fire in the {TeamName(team).ToLowerInvariant()} village: {what} is burning!", new Rgba(230, 110, 30), important: false);
        Emit(SoundKind.Fire, 0.4f, BuildingX(team, landmark, i));
        return true;
    }

    /// <summary>For the panel and the test bench: the newest building in a village catches fire.</summary>
    public bool SetVillageAlight(int team) => IgniteNewest(team, raid: false);

    /// <summary>Explosions and fire magic near a village can set a building alight.</summary>
    private void MaybeIgniteAt(Vec2 at, float chance)
    {
        if (Settings.Fire == FireMode.Off || !FortsOn || Forts.Length != 2 || at.Y < Ground - 90) return;
        for (int team = 0; team < 2; team++)
        {
            int lm = LandmarksOf(team), houses = HousesOf(team);
            bool landmark = lm > 0;
            int i = landmark ? lm - 1 : houses - 1;
            if (i < 0) continue;
            if (Math.Abs(at.X - BuildingX(team, landmark, i)) > (landmark ? 22 : 15)) continue;
            if (_rng.NextDouble() < chance * (Settings.Fire == FireMode.Harsh ? 1.7f : 1f)) IgniteNewest(team, raid: false);
        }
    }

    private void UpdateFires(float dt)
    {
        UpdateMonstersInVillages();
        _ruins.RemoveAll(r => Time > r.Until);
        _rising.RemoveAll(r => Time - r.Start > Rising.Time || Time < r.Start);
        if (Forts.Length != 2) { _fires.Clear(); return; }
        for (int k = _fires.Count - 1; k >= 0; k--)
        {
            var f = _fires[k];
            // The building it was on has gone some other way (a reset, or the village shrank): let it go.
            int count = f.Landmark ? LandmarksOf(f.Team) : HousesOf(f.Team);
            if (f.Index != count - 1 || (!f.Landmark && LandmarksOf(f.Team) > 0)) { _fires.RemoveAt(k); continue; }
            if (f.Out > 0)
            {
                f.Out -= dt;
                if (f.Out <= 0) _fires.RemoveAt(k);
                continue;
            }
            f.Burn += dt;
            float heat = Math.Min(1, f.Burn / 3);
            int licks = (int)(dt * 26 * heat + _rng.NextDouble());
            float halfW = f.Landmark ? 15 : 10;
            for (int n = 0; n < licks; n++) FlameAt(new Vec2(f.X + _rng.Range(-halfW, halfW), Ground - _rng.Range(6f, f.Landmark ? 34f : 22f) * heat), 1);
            if (!f.Raid)
            {
                // The villagers' bucket chain, helped by rain and a fire watchtower.
                float chance = Settings.Fire == FireMode.Harsh ? 0.015f : 0.045f;
                if (HasLandmark(f.Team, LandmarkKind.FireTower)) chance *= 2.5f;
                if (Weather is WeatherKind.Rain or WeatherKind.Storm) chance += 0.12f * WeatherAmount;
                if (Weather == WeatherKind.Snow) chance += 0.05f * WeatherAmount;
                if (f.Burn > 1.5f && _rng.NextDouble() < chance * dt)
                {
                    f.Out = 1.2f;
                    FiresPutOut++;
                    AddText("fire's out!", new Vec2(f.X, Ground - 50), 9, new Rgba(70, 140, 220), life: 1.6f);
                    Announce($"The {TeamName(f.Team).ToLowerInvariant()} villagers put the fire out.", TeamColors[f.Team], important: false);
                    continue;
                }
            }
            if (f.Burn < f.Needed) continue;
            _fires.RemoveAt(k);
            BuildingsBurned++;
            EnsureVillageArray();
            if (f.Landmark) Save.Landmarks[f.Team] = Math.Max(0, Save.Landmarks[f.Team] - 1);
            else Save.VillageHouses[f.Team] = Math.Max(0, Save.VillageHouses[f.Team] - 1);
            AddRuin(f.Team, f.Landmark, f.Index);
            for (int n = 0; n < 4; n++) Dust(f.X + _rng.Range(-12f, 12f), Ground, 2);
            ShakeScreen(0.12f);
            string what = f.Landmark ? $"the {LandmarkName(CultureOf(f.Team), f.Index)[2..].TrimStart()}" : $"a {(CultureOf(f.Team) == Japanese ? "townhouse" : "cottage")}";
            AddText($"{what} burns down", new Vec2(f.X, Ground - 50), 10, new Rgba(120, 70, 40), life: 2f);
            Announce($"{char.ToUpper(what[0])}{what[1..]} in the {TeamName(f.Team).ToLowerInvariant()} village burns to the ground.", f.Raid ? TeamColors[1 - f.Team] : new Rgba(120, 70, 40));
            MaybeNewCulture(f.Team);
        }
    }

    // ------------------------------------------------------------------ monsters in the village

    private readonly Dictionary<Fighter, float> _wreckAt = new();
    public int MonsterWrecks;

    /// <summary>Bosses and invaders that wander into a village wreck the newest building: giants, brutes, robots and
    /// tentacles knock it flat; dragons, tanks and ray-gun aliens set it alight.</summary>
    private void UpdateMonstersInVillages()
    {
        if (Forts.Length != 2 || !Settings.Villages) { _wreckAt.Clear(); return; }
        foreach (var m in Fighters)
        {
            if (!m.IsBoss || !m.Alive || m.Y > 140 || m.State == FState.Waiting) continue;
            if (_wreckAt.TryGetValue(m, out var next) && Time < next) continue;
            for (int team = 0; team < 2; team++)
            {
                int lm = LandmarksOf(team), houses = HousesOf(team);
                bool landmark = lm > 0;
                int i = landmark ? lm - 1 : houses - 1;
                if (i < 0 || IsBurning(team, landmark, i)) continue;
                float bx = BuildingX(team, landmark, i);
                if (Math.Abs(m.X - bx) > (landmark ? 18 : 12) + 14 * m.Size) continue;
                _wreckAt[m] = Time + _rng.Range(12f, 20f);
                if (_rng.NextDouble() < 0.35) break;   // it stomps past this time
                bool burns = m.BossKind is BossKind.Dragon or BossKind.Tank || m.Alien != null && (m.Weapon.Ranged || m.Weapon.Magic);
                if (burns && Settings.Fire != FireMode.Off && IgniteNewest(team, raid: false)) { MonsterWrecks++; break; }
                SmashNewest(team, m);
                break;
            }
        }
        if (_wreckAt.Count > 0) foreach (var gone in _wreckAt.Keys.Where(f => !Fighters.Contains(f)).ToList()) _wreckAt.Remove(gone);
    }

    private void SmashNewest(int team, Fighter by)
    {
        EnsureVillageArray();
        int lm = LandmarksOf(team), houses = HousesOf(team);
        bool landmark = lm > 0;
        int i = landmark ? lm - 1 : houses - 1;
        if (i < 0) return;
        if (landmark) Save.Landmarks[team] = Math.Max(0, Save.Landmarks[team] - 1);
        else Save.VillageHouses[team] = Math.Max(0, Save.VillageHouses[team] - 1);
        float x = BuildingX(team, landmark, i);
        AddRuin(team, landmark, i);
        MonsterWrecks++;
        BuildingsBurned++;
        for (int n = 0; n < 6; n++) Dust(x + _rng.Range(-14f, 14f), Ground, 2.5f);
        Sparks(new Vec2(x, Ground - 20), new Rgba(150, 120, 90), 12, 1.2f);
        ShakeScreen(0.25f);
        Emit(SoundKind.HeavyHit, 0.8f, x);
        string what = landmark ? $"the {LandmarkName(CultureOf(team), i)[2..].TrimStart()}" : $"a {(CultureOf(team) == Japanese ? "townhouse" : "cottage")}";
        AddText($"{by.Shown} smashes {what}!", new Vec2(x, Ground - 70), 11, by.Color, life: 2.2f);
        Announce($"{by.Shown} smashes {what} in the {TeamName(team).ToLowerInvariant()} village!", by.Color);
        MaybeNewCulture(team);
    }

    /// <summary>A watchtower rings its bell when raiders come: the defenders are inspired.</summary>
    private void RingTheBell(int team)
    {
        if (!HasLandmark(team, LandmarkKind.FireTower)) return;
        BellsRung++;
        foreach (var f in Fighters.Where(f => f.Alive && f.Team == team && !f.IsBoss)) f.InspiredUntil = Math.Max(f.InspiredUntil, Time + 4);
        float x = LandmarkX(team, 3);
        Emit(SoundKind.Bell, 0.5f, x);
        AddText("the bell rings!", new Vec2(x, Ground - 90), 10, TeamColors[team], life: 2f);
    }
}
