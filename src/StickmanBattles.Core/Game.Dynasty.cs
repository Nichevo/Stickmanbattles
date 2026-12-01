namespace StickmanBattles.Core;

/// <summary>
/// Dynasties: after a long career a fighter retires (the next time it is knocked out) and its heir takes over:
/// "Rex II". The heir keeps the family's gear, grudges, fighting style and most of what its parent learned,
/// and starts with half the experience.
/// </summary>
public sealed partial class Game
{
    private void MaybeRetire(Fighter f)
    {
        if (!Settings.Dynasties || f.IsBoss || Tournament != null) return;
        var r = f.Record;
        // counted from when dynasties started for this fighter, so an old save doesn't retire everyone at once
        if (r.RetireAt <= 0) { r.RetireAt = _rng.Next(70, 111); r.GenStartFights = r.Wins + r.Losses; }
        if (r.Wins + r.Losses - r.GenStartFights < r.RetireAt) return;
        Retire(f);
    }

    /// <summary>Hands the fighter's place to its heir (also a panel button).</summary>
    public void Retire(Fighter f)
    {
        if (f.IsBoss) return;
        var r = f.Record;
        string old = r.Shown;
        if (r.Generation < 1) r.Generation = 1;
        if (string.IsNullOrWhiteSpace(r.Family)) r.Family = StripNumeral(old);
        r.Ancestors.Add($"{old}: {r.Wins} wins, {r.Losses} losses, level {r.Level}, best streak {r.BestStreak}"
            + (r.Tournaments > 0 ? $", {r.Tournaments} tournaments" : "") + (r.BossKills > 0 ? $", {r.BossKills} bosses" : ""));
        r.FamilyWins += r.Wins;
        r.Generation++;
        r.DisplayName = $"{r.Family} {Roman(r.Generation)}";
        r.Wins = r.Losses = r.Parries = r.Dodges = r.BestStreak = 0;
        r.Xp /= 2;
        r.RetireAt = _rng.Next(70, 111);
        r.GenStartFights = 0;
        if (_rng.NextDouble() < 0.5) r.Trait = "";   // a new personality, half the time
        EnsureTrait(r);
        AddText($"{old} retires. {r.DisplayName} takes up the family {f.Weapon.Name.ToLowerInvariant()}!", new Vec2(Width / 2, Ground - 150), 11, f.Color, life: 3f);
        Announce($"{old} hangs up their boots after a long career. Make way for {r.DisplayName}!", f.Color, important: true);
        Confetti(new Vec2(f.X, Ground - f.Y - 60), 20);
    }

    private static string StripNumeral(string name)
    {
        var parts = name.Split(' ');
        if (parts.Length > 1 && parts[^1].All(ch => "IVXLC".Contains(ch))) return string.Join(' ', parts[..^1]);
        return name;
    }

    private static string Roman(int n)
    {
        var map = new (int, string)[] { (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new System.Text.StringBuilder();
        foreach (var (v, s) in map) while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }
}
