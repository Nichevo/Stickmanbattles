namespace StickmanBattles.Core;

/// <summary>
/// Tiny kingdoms: once a team's fort is a castle, it keeps building, a cottage at a time, into a village behind it
/// (up to six). Lose your fort down to the palisade and the raiders burn a cottage. In 1 vs 1 the king's village
/// grows with every challenger the king sees off, and the next king starts again from scratch.
/// </summary>
public sealed partial class Game
{
    public const int MaxHouses = 6;
    public const float HouseSpacing = 26;

    public int HousesOf(int team) =>
        !Settings.Villages ? 0
        : team is 0 or 1 ? Math.Clamp(Save.VillageHouses.ElementAtOrDefault(team), 0, MaxHouses)
        : Mode == GameMode.Duel && Tournament == null && CurrentReign is { } r ? Math.Min(MaxHouses, r.Survived / 2) : 0;

    // ------------------------------------------------------------------ v5.2 landmarks

    public const int MaxLandmarks = 4;

    /// <summary>Landmark i of each culture: its name and what it does for the team.</summary>
    public static readonly (string Name, string Perk)[][] LandmarkInfo =
    {
        new[]
        {
            ("a forge", "the team hits 6% harder and its weapons wear out slower"),
            ("a stable block", "a quarter of the team's fighters ride back in on a horse"),
            ("a great hall", "now and then a war horn sounds and the whole team fights inspired"),
            ("a siege workshop", "the team's raids always bring a siege engine, and a tougher one"),
        },
        new[]
        {
            ("a swordsmith", "the team hits 6% harder and its blades almost never snap"),
            ("a dojo", "the team learns faster (+25% XP) and swings a little quicker"),
            ("a shrine", "the team heals between fights and finds second winds more often"),
            ("a fire watchtower", "the team fights 15% harder at home, rings the bell on raiders and puts out fires fast"),
        },
        new[]
        {
            ("a clan forge", "the team hits 6% harder and its weapons wear out slower"),
            ("some beast pens", "now and then a war boar charges in and bowls the other side over"),
            ("a war-horn hall", "now and then a war horn sounds and the whole team fights inspired"),
            ("a ring of standing stones", "a rune shield sometimes swallows a killing blow, once a life"),
        },
        new[]
        {
            ("a lighthouse", "raiders are sighted early: they're dazzled and the team fights inspired"),
            ("a shipwright's yard", "now and then a catapult ship sails in and lobs stones at the other side"),
            ("an alchemist's shop", "badly hurt fighters gulp a healing potion, and raiders bring a fire bomb"),
            ("a cathedral", "a healer monk walks out to patch up the worst hurt"),
        },
        new[]
        {
            ("a mead hall", "every knockout is toasted: the winner heals more and fights inspired"),
            ("some rune stones", "arrows, bullets and magic hurt the team 25% less"),
            ("a smokehouse", "the team is well fed and heals between fights"),
            ("a longship dock", "raiders come by longship: one more of them, and inspired"),
        },
        new[]
        {
            ("a bazaar", "a third of the team's fighters carry a gilded weapon that hits 15% harder"),
            ("a desert stable", "a quarter of the team's fighters ride back in on a fast desert horse"),
            ("a water garden", "the team gets its breath back faster, and fires go out fast"),
            ("an observatory", "the team reads its foes: parries are easier to time"),
        },
    };

    public static string LandmarkName(int culture, int i) => LandmarkInfo[Math.Clamp(culture, 0, CultureCount - 1)][Math.Clamp(i, 0, MaxLandmarks - 1)].Name;
    /// <summary>The name without its "a", "an" or "some", for "the forge".</summary>
    public static string LandmarkPlain(int culture, int i) { string n = LandmarkName(culture, i); return n[(n.IndexOf(' ') + 1)..]; }
    public static string LandmarkPerk(int culture, int i) => LandmarkInfo[Math.Clamp(culture, 0, CultureCount - 1)][Math.Clamp(i, 0, MaxLandmarks - 1)].Perk;

    /// <summary>How many landmarks a team (or, with team -1, the reigning king in 1 vs 1) has built.</summary>
    public int LandmarksOf(int team) =>
        !Settings.Villages ? 0
        : team is 0 or 1 ? Math.Clamp(Save.Landmarks.ElementAtOrDefault(team), 0, MaxLandmarks)
        : Mode == GameMode.Duel && Tournament == null && CurrentReign is { } r ? Math.Clamp(r.Survived / 2 - MaxHouses, 0, MaxLandmarks) : 0;

    /// <summary>Whose kingdom works for this fighter: its team (0 or 1), the king's (-1) in 1 vs 1, or nobody's (-2).</summary>
    private int PerkTeam(Fighter f)
    {
        if (f.IsBoss || f.Legend != null || !Settings.Villages) return -2;
        if (Forts.Length == 2 && f.Team is 0 or 1) return f.Team;
        return Mode == GameMode.Duel && CurrentReign is { } r && r.King == f.Name ? -1 : -2;
    }

    /// <summary>True if the kingdom has this landmark standing.</summary>
    public bool HasLandmark(int team, LandmarkKind k)
    {
        if (team < -1) return false;
        int built = LandmarksOf(team);
        if (built == 0) return false;
        int i = LandmarkSlot(CultureOf(team), k);
        return i >= 0 && i < built;
    }

    private bool Has(Fighter f, LandmarkKind k) => HasLandmark(PerkTeam(f), k);

    /// <summary>Damage dealt and taken, after the landmarks have their say.</summary>
    private float KingdomMul(Fighter att, Fighter def)
    {
        float m = 1;
        if (Has(att, LandmarkKind.Forge) || Has(att, LandmarkKind.Swordsmith)) m *= 1.06f;
        if (att.Prize != null && att.Prize == att.Weapon) m *= 1.15f;
        if (Has(att, LandmarkKind.FireTower) && RaidTeam >= 0 && RaidTeam != att.Team && Forts.Length == 2 && Math.Abs(att.X - Forts[att.Team].X) < 260) m *= 1.15f;
        return m;
    }

    private readonly float[] _hornAt = { 0, 0, 0 };

    private void UpdateKingdomPerks(float dt)
    {
        UpdateHomelands(dt);
        foreach (var f in Fighters)
            if (f.Alive && f.State == FState.Idle && Time - f.LastCombatTime > 3 && f.Hp < f.MaxHp && Has(f, LandmarkKind.Shrine))
                f.Hp = Math.Min(f.MaxHp, f.Hp + 2f * dt);
        // The great hall's war horn.
        for (int team = -1; team <= 1; team++)
        {
            ref float at = ref _hornAt[team + 1];
            if (!HasLandmark(team, LandmarkKind.GreatHall)) { at = 0; continue; }
            if (at == 0) { at = Time + _rng.Range(40f, 90f); continue; }
            if (Time < at) continue;
            at = Time + _rng.Range(130f, 180f);
            HornsBlown++;
            var mine = Fighters.Where(f => f.Alive && PerkTeam(f) == team).ToList();
            if (mine.Count == 0 || !mine.Any(f => Time - f.LastCombatTime < 4)) { at = Time + 10; continue; }
            foreach (var f in mine) f.InspiredUntil = Math.Max(f.InspiredUntil, Time + 4);
            float hx = LandmarkX(team, 2);
            Emit(SoundKind.Bell, 0.5f, hx);
            var col = team >= 0 ? TeamColors[team] : mine[0].Color;
            AddText("the war horn sounds!", new Vec2(hx, Ground - 70), 10, col, life: 2f);
            foreach (var f in mine) Sparks(new Vec2(f.X, Ground - f.Y - f.Height * 0.6f), new Rgba(255, 210, 90), 6, 0.8f);
        }
    }

    private void BuildLandmark(Fort fort)
    {
        fort.Progress = 0;
        if (Save.Landmarks.Length < 2) Save.Landmarks = new[] { Save.Landmarks.ElementAtOrDefault(0), 0 };
        if (Save.Landmarks[fort.Team] >= MaxLandmarks) return;
        int i = Save.Landmarks[fort.Team]++;
        var at = new Vec2(LandmarkX(fort.Team, i), Ground - 50);
        Confetti(at, 30);
        Emit(SoundKind.Bell, 0.4f, at.X);
        int cul = CultureOf(fort.Team);
        StartRising(fort.Team, true, i);
        AddText($"{TeamName(fort.Team)} team builds {LandmarkName(cul, i)}!", at + new Vec2(0, -30), 10, TeamColors[fort.Team], life: 2.4f);
        Announce($"The {TeamName(fort.Team).ToLowerInvariant()} kingdom builds {LandmarkName(cul, i)}: {LandmarkPerk(cul, i)}.", TeamColors[fort.Team]);
    }

    /// <summary>Raiders burn the newest landmark first, then houses. With fire off it's gone at once, as before.</summary>
    private bool BurnLandmark(Fort fort)
    {
        if (Save.Landmarks.ElementAtOrDefault(fort.Team) <= 0) return false;
        int i = --Save.Landmarks[fort.Team];
        float x = LandmarkX(fort.Team, i);
        for (int k = 0; k < 8; k++) FlameAt(new Vec2(x + _rng.Range(-14f, 14f), Ground - _rng.Range(4f, 40f)), 2);
        AddRuin(fort.Team, true, i);
        Announce($"Raiders burn down the {TeamName(fort.Team).ToLowerInvariant()} {LandmarkPlain(CultureOf(fort.Team), i)}!", TeamColors[1 - fort.Team]);
        return true;
    }

    /// <summary>Where landmark i stands: past the end of the cottages.</summary>
    public float LandmarkX(int team, int i)
    {
        float fortW = team is 0 or 1 && Forts.Length == 2 ? Forts[team].Width : 0;
        float start = (team == -1 ? 66 : 6 + fortW + 18) + MaxHouses * HouseSpacing + 16;
        float x = start + i * 38;
        return team == 1 ? Width - x : x;
    }

    private void EnsureVillageArray()
    {
        if (Save.VillageHouses.Length < 2) Save.VillageHouses = new[] { Save.VillageHouses.ElementAtOrDefault(0), 0 };
    }

    private void BuildHouse(Fort fort)
    {
        fort.Progress = 0;
        EnsureVillageArray();
        if (Save.VillageHouses[fort.Team] >= MaxHouses) { BuildLandmark(fort); return; }
        Save.VillageHouses[fort.Team]++;
        int n = Save.VillageHouses[fort.Team];
        StartRising(fort.Team, false, n - 1);
        string house = HouseWord(CultureOf(fort.Team));
        string what = n == 1 ? $"a {house}" : n == MaxHouses ? $"the last {house}: a whole village!" : $"{house} number {n}";
        AddText($"{TeamName(fort.Team)} team builds {what}", new Vec2(fort.X + (fort.Team == 0 ? 90 : -90), Ground - 60), 10, TeamColors[fort.Team], life: 2.2f);
        Announce($"The {TeamName(fort.Team).ToLowerInvariant()} kingdom grows: {what}.", TeamColors[fort.Team], important: false);
        Emit(SoundKind.Bell, 0.25f, fort.X);
    }

    /// <summary>A sacked palisade: the raiders torch the newest building in the village.</summary>
    private void BurnHouse(Fort fort)
    {
        EnsureVillageArray();
        if (Settings.Fire != FireMode.Off) { IgniteNewest(fort.Team, raid: true); return; }
        BurnHouseNow(fort);
    }

    private void BurnHouseNow(Fort fort)
    {
        if (BurnLandmark(fort)) return;
        if (Save.VillageHouses[fort.Team] <= 0) return;
        Save.VillageHouses[fort.Team]--;
        float x = VillageHouseX(fort.Team, Save.VillageHouses[fort.Team]);
        for (int i = 0; i < 6; i++) FlameAt(new Vec2(x + _rng.Range(-10f, 10f), Ground - _rng.Range(4f, 24f)), 2);
        AddRuin(fort.Team, false, Save.VillageHouses[fort.Team]);
        Announce($"Raiders burn down a {TeamName(fort.Team).ToLowerInvariant()} {HouseWord(CultureOf(fort.Team))}!", TeamColors[1 - fort.Team]);
    }

    /// <summary>Where cottage i of a team's village stands (screen x). Team -1 is the king's village in 1 vs 1.</summary>
    public float VillageHouseX(int team, int i)
    {
        float fortW = team is 0 or 1 && Forts.Length == 2 ? Forts[team].Width : 0;
        float start = team == -1 ? 66 : 6 + fortW + 16;
        float x = start + i * HouseSpacing;
        return team == 1 ? Width - x : x;
    }
}
