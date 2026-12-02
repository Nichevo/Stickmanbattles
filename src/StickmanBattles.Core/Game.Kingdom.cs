namespace StickmanBattles.Core;

/// <summary>
/// Tiny kingdoms: once a team's fort is a castle, it keeps building, a cottage at a time, into a village behind it
/// (up to six). Lose your fort down to the palisade and the raiders burn a cottage. In 1 vs 1 the king's village
/// grows with every challenger the king sees off, and the next king starts again from scratch.
/// </summary>
public sealed partial class Game
{
    public const int MaxHouses = 6;

    public int HousesOf(int team) =>
        !Settings.Villages ? 0
        : team is 0 or 1 ? Math.Clamp(Save.VillageHouses.ElementAtOrDefault(team), 0, MaxHouses)
        : Mode == GameMode.Duel && Tournament == null && CurrentReign is { } r ? Math.Min(MaxHouses, r.Survived / 2) : 0;

    // ------------------------------------------------------------------ v5.2 landmarks

    public const int MaxLandmarks = 5;
    public static readonly string[] LandmarkNames = { "a blacksmith", "a chapel", "a training yard", "a watchtower", "a great hall" };
    public static readonly string[] LandmarkPerks =
    {
        "the team hits 6% harder", "the team heals between fights", "the team learns faster (+25% XP)",
        "the team fights 15% harder defending its own fort", "the team takes 8% less damage",
    };

    /// <summary>How many landmarks a team (or, with team -1, the reigning king in 1 vs 1) has built.</summary>
    public int LandmarksOf(int team) =>
        !Settings.Villages ? 0
        : team is 0 or 1 ? Math.Clamp(Save.Landmarks.ElementAtOrDefault(team), 0, MaxLandmarks)
        : Mode == GameMode.Duel && Tournament == null && CurrentReign is { } r ? Math.Clamp(r.Survived / 2 - MaxHouses, 0, MaxLandmarks) : 0;

    /// <summary>The landmarks that work for this fighter: its team's, or the king's own in 1 vs 1.</summary>
    private int PerksOf(Fighter f)
    {
        if (f.IsBoss || f.Legend != null || !Settings.Villages) return 0;
        if (Forts.Length == 2 && f.Team is 0 or 1) return LandmarksOf(f.Team);
        return Mode == GameMode.Duel && CurrentReign is { } r && r.King == f.Name ? LandmarksOf(-1) : 0;
    }

    /// <summary>Damage dealt and taken, after the landmarks have their say.</summary>
    private float KingdomMul(Fighter att, Fighter def)
    {
        float m = 1;
        int a = PerksOf(att), d = PerksOf(def);
        if (a >= 1) m *= 1.06f;
        if (a >= 4 && RaidTeam >= 0 && RaidTeam != att.Team && Forts.Length == 2 && Math.Abs(att.X - Forts[att.Team].X) < 260) m *= 1.15f;
        if (d >= 5) m *= 0.92f;
        return m;
    }

    private void UpdateKingdomPerks(float dt)
    {
        foreach (var f in Fighters)
            if (f.Alive && f.State == FState.Idle && Time - f.LastCombatTime > 3 && f.Hp < f.MaxHp && PerksOf(f) >= 2)
                f.Hp = Math.Min(f.MaxHp, f.Hp + 1.5f * dt);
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
        AddText($"{TeamName(fort.Team)} team builds {LandmarkNames[i]}!", at + new Vec2(0, -30), 10, TeamColors[fort.Team], life: 2.4f);
        Announce($"The {TeamName(fort.Team).ToLowerInvariant()} kingdom builds {LandmarkNames[i]}: {LandmarkPerks[i]}.", TeamColors[fort.Team]);
    }

    /// <summary>Raiders burn the newest landmark first, then cottages.</summary>
    private bool BurnLandmark(Fort fort)
    {
        if (Save.Landmarks.ElementAtOrDefault(fort.Team) <= 0) return false;
        int i = --Save.Landmarks[fort.Team];
        float x = LandmarkX(fort.Team, i);
        for (int k = 0; k < 8; k++) FlameAt(new Vec2(x + _rng.Range(-14f, 14f), Ground - _rng.Range(4f, 40f)), 2);
        Announce($"Raiders burn down the {TeamName(fort.Team).ToLowerInvariant()} {LandmarkNames[i][2..].TrimStart()}!", TeamColors[1 - fort.Team]);
        return true;
    }

    /// <summary>Where landmark i stands: past the end of the cottages.</summary>
    public float LandmarkX(int team, int i)
    {
        float fortW = team is 0 or 1 && Forts.Length == 2 ? Forts[team].Width : 0;
        float start = (team == -1 ? 66 : 6 + fortW + 18) + MaxHouses * 30 + 14;
        float x = start + i * 40;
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
        string what = n == 1 ? "a cottage" : n == MaxHouses ? "the last cottage: a whole village!" : $"cottage number {n}";
        AddText($"{TeamName(fort.Team)} team builds {what}", new Vec2(fort.X + (fort.Team == 0 ? 90 : -90), Ground - 60), 10, TeamColors[fort.Team], life: 2.2f);
        Announce($"The {TeamName(fort.Team).ToLowerInvariant()} kingdom grows: {what}.", TeamColors[fort.Team], important: false);
        Emit(SoundKind.Bell, 0.25f, fort.X);
    }

    private void BurnHouse(Fort fort)
    {
        EnsureVillageArray();
        if (BurnLandmark(fort)) return;
        if (Save.VillageHouses[fort.Team] <= 0) return;
        Save.VillageHouses[fort.Team]--;
        float x = VillageHouseX(fort.Team, Save.VillageHouses[fort.Team]);
        for (int i = 0; i < 6; i++) FlameAt(new Vec2(x + _rng.Range(-10f, 10f), Ground - _rng.Range(4f, 24f)), 2);
        Announce($"Raiders burn down a {TeamName(fort.Team).ToLowerInvariant()} cottage!", TeamColors[1 - fort.Team]);
    }

    /// <summary>Where cottage i of a team's village stands (screen x). Team -1 is the king's village in 1 vs 1.</summary>
    public float VillageHouseX(int team, int i)
    {
        float fortW = team is 0 or 1 && Forts.Length == 2 ? Forts[team].Width : 0;
        float start = team == -1 ? 66 : 6 + fortW + 18;
        float x = start + i * 30;
        return team == 1 ? Width - x : x;
    }
}
