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

    /// <summary>Hands the fighter's place to its heir (also a panel button). The heir is born of two bloodlines.</summary>
    public void Retire(Fighter f)
    {
        if (f.IsBoss || f.Legend != null) return;
        var r = f.Record;
        EnsureGenes(r);
        string old = r.Shown;
        if (r.Generation < 1) r.Generation = 1;
        if (string.IsNullOrWhiteSpace(r.Family)) r.Family = StripNumeral(old);
        r.Ancestors.Add($"{old}: {r.Wins} wins, {r.Losses} losses, level {r.Level}, best streak {r.BestStreak}"
            + (r.Tournaments > 0 ? $", {r.Tournaments} tournaments" : "") + (r.BossKills > 0 ? $", {r.BossKills} bosses" : ""));
        r.Tree.Add(new FamilyEntry { Name = old, ParentA = r.ParentA, ParentB = r.ParentB, Wins = r.Wins, Losses = r.Losses, Level = r.Level, Gifts = new(r.Genes.Gifts), Flaws = new(r.Genes.Flaws) });
        r.FamilyWins += r.Wins;

        var partner = PickPartner(r);
        string partnerName = partner?.Shown ?? "a wandering fighter";
        r.ParentA = old;
        r.ParentB = partnerName;
        r.ChildWord = _rng.Next(2) == 0 ? "Son" : "Daughter";
        r.Genes = Blend(r.Genes, partner?.Genes ?? RollFounder(), out var note);
        if (partner != null)
        {
            if (_rng.NextDouble() < 0.5 && !string.IsNullOrEmpty(partner.Style)) r.Style = partner.Style;
            if (_rng.NextDouble() < 0.4 && !string.IsNullOrEmpty(partner.Trait)) r.Trait = partner.Trait;
            int pi = Array.FindIndex(Roster, x => x.Name == partner.Name);
            if (pi >= 0) { var pc = Roster[pi].Color; r.Accent = $"{pc.R},{pc.G},{pc.B}"; }
        }
        r.Match = "";

        r.Generation++;
        r.DisplayName = $"{r.Family} {Roman(r.Generation)}";
        r.Wins = r.Losses = r.Parries = r.Dodges = r.BestStreak = 0;
        r.Xp /= 2;
        r.RetireAt = _rng.Next(70, 111);
        r.GenStartFights = 0;
        if (_rng.NextDouble() < 0.3) r.Trait = "";   // sometimes a personality all their own
        EnsureTrait(r);
        AddText($"{old} retires. {r.DisplayName}, {r.ChildWord.ToLowerInvariant()} of {old} and {partnerName}, steps up!", new Vec2(Width / 2, Ground - 150), 11, f.Color, life: 3.5f);
        Announce($"{old} hangs up their boots. Make way for {r.DisplayName}, {r.ChildWord} of {old} and {partnerName}{note}", f.Color, important: true);
        Confetti(new Vec2(f.X, Ground - f.Y - 60), 20);
        f.Hp = Math.Min(f.Hp, f.MaxHp);
    }

    public static readonly string[] GiftNames = { "Strong arm", "Iron skin", "Quick feet", "Long arms", "Cat reflexes", "Eagle eye", "Second wind", "Thick skull" };
    public static readonly string[] FlawNames = { "Glass jaw", "Heavy-footed", "Daydreamer", "Hot-headed" };

    public static string GiftText(string g) => g switch
    {
        "Strong arm" => "hits 6% harder",
        "Iron skin" => "6% more health",
        "Quick feet" => "6% faster on foot",
        "Long arms" => "6% more reach",
        "Cat reflexes" => "a wider parry window",
        "Eagle eye" => "shoots straighter",
        "Second wind" => "gets a burst of health once when nearly beaten",
        "Thick skull" => "shakes off stuns faster",
        "Glass jaw" => "8% less health",
        "Heavy-footed" => "6% slower on foot",
        "Daydreamer" => "slower to react",
        "Hot-headed" => "attacks when they should wait",
        _ => "",
    };

    /// <summary>Who the heir's other parent is: your Matchmaker pick, or the fighter's own choice (a strong one they've fought).</summary>
    private FighterRecord? PickPartner(FighterRecord r)
    {
        if (!string.IsNullOrEmpty(r.Match) && Save.Fighters.TryGetValue(r.Match, out var m) && m != r) return m;
        var pool = Save.Fighters.Values.Where(o => o != r && o.Wins + o.Losses > 0).ToList();
        if (pool.Count == 0) return null;
        // the fighter admires whoever beat it most, or simply the best around
        var admired = r.KilledBy.OrderByDescending(kv => kv.Value).Select(kv => Save.Fighters.GetValueOrDefault(kv.Key)).FirstOrDefault(o => o != null && o != r);
        if (admired != null && _rng.NextDouble() < 0.4) return admired;
        pool = pool.OrderByDescending(o => o.Wins + o.Level * 3).Take(Math.Max(2, pool.Count / 2)).ToList();
        return pool[_rng.Next(pool.Count)];
    }

    /// <summary>The first generation gets a random set of strengths, so families start out different.</summary>
    private void EnsureGenes(FighterRecord r)
    {
        if (r.Genes.Gifts.Count > 0 || r.Genes.Flaws.Count > 0 || r.Genes.Strength != 1 || r.Genes.Speed != 1) return;
        r.Genes = RollFounder();
    }

    private Genes RollFounder()
    {
        float R() => _rng.Range(0.95f, 1.05f);
        var g = new Genes { Strength = R(), Toughness = R(), Speed = R(), Reach = R(), Reflex = R() };
        if (_rng.NextDouble() < 0.35) g.Gifts.Add(GiftNames[_rng.Next(GiftNames.Length)]);
        if (_rng.NextDouble() < 0.2) g.Flaws.Add(FlawNames[_rng.Next(FlawNames.Length)]);
        return g;
    }

    /// <summary>Mix two parents: each strength lands between theirs (with a little luck), gifts and flaws may pass down.</summary>
    private Genes Blend(Genes a, Genes b, out string note)
    {
        float Mix(float x, float y) => Math.Clamp(MathUtil.Lerp(x, y, (float)_rng.NextDouble()) + _rng.Range(-0.03f, 0.03f), 0.88f, 1.14f);
        var c = new Genes { Strength = Mix(a.Strength, b.Strength), Toughness = Mix(a.Toughness, b.Toughness), Speed = Mix(a.Speed, b.Speed), Reach = Mix(a.Reach, b.Reach), Reflex = Mix(a.Reflex, b.Reflex) };
        var inherited = new List<string>();
        foreach (var gft in a.Gifts.Concat(b.Gifts).Distinct())
            if (_rng.NextDouble() < 0.5 && c.Gifts.Count < 2) { c.Gifts.Add(gft); inherited.Add(gft); }
        string? fresh = null;
        if (_rng.NextDouble() < 0.25 && c.Gifts.Count < 2)
        {
            var g = GiftNames[_rng.Next(GiftNames.Length)];
            if (!c.Gifts.Contains(g)) { c.Gifts.Add(g); fresh = g; }
        }
        foreach (var fl in a.Flaws.Concat(b.Flaws).Distinct())
            if (_rng.NextDouble() < 0.35 && c.Flaws.Count < 2) c.Flaws.Add(fl);
        if (_rng.NextDouble() < 0.15 && c.Flaws.Count < 2)
        {
            var fl = FlawNames[_rng.Next(FlawNames.Length)];
            if (!c.Flaws.Contains(fl)) c.Flaws.Add(fl);
        }
        note = inherited.Count > 0 ? $". Inherited: {string.Join(", ", inherited).ToLowerInvariant()}!" : fresh != null ? $". A natural gift: {fresh.ToLowerInvariant()}!" : "!";
        // say which parent's strength shows most
        float best = new[] { c.Strength, c.Toughness, c.Speed, c.Reach, c.Reflex }.Max();
        if (best > 1.06f)
        {
            string what = best == c.Strength ? "a mighty arm" : best == c.Toughness ? "a tough hide" : best == c.Speed ? "quick feet" : best == c.Reach ? "long arms" : "lightning reflexes";
            note = note.TrimEnd('!', '.') + $" Born with {what}.";
        }
        return c;
    }

    /// <summary>The heir's lineage line, like "Son of Rex and Tilly".</summary>
    public static string Lineage(FighterRecord r) =>
        string.IsNullOrEmpty(r.ParentA) ? "" : $"{(string.IsNullOrEmpty(r.ChildWord) ? "Child" : r.ChildWord)} of {r.ParentA} and {r.ParentB}";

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
