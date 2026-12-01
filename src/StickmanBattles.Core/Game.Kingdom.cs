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
        : Mode == GameMode.Duel && Tournament == null && CurrentReign is { } r ? Math.Min(MaxHouses, r.Survived / 3) : 0;

    private void EnsureVillageArray()
    {
        if (Save.VillageHouses.Length < 2) Save.VillageHouses = new[] { Save.VillageHouses.ElementAtOrDefault(0), 0 };
    }

    private void BuildHouse(Fort fort)
    {
        fort.Progress = 0;
        EnsureVillageArray();
        if (Save.VillageHouses[fort.Team] >= MaxHouses) return;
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
