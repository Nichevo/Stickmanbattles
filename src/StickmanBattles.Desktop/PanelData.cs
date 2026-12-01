using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>A read-only copy of everything the settings window shows, made on the game thread twice a second.</summary>
internal sealed record PanelSnapshot(
    int ListVersion,
    Settings Settings,
    FighterRow[] Fighters,
    ReignRow[] Reigns,
    BetRow[] Bets,
    int Points, int BestPoints, int Rounds, int TournamentsHeld, int BossesSlain,
    bool BetsOpen, (string Id, string Name, float Odds)[] Choices, string? OpenBet,
    string Status, bool Paused, bool Muted,
    EventRow[] Events, LegendRow[] Legends);

internal sealed record EventRow(string Key, float? Next, int Count, DateTime? Last, bool Allowed, bool Going);

internal sealed record LegendRow(string Key, string Name, string Title, string Kind, string Ability, int Seen, int Beaten, int KOs, string LastBeatenBy, DateTime? LastSeen);

internal sealed record FighterRow(
    string Id, string Shown, Rgba Color, int Level, int Xp, int XpForNext, int Wins, int Losses, int Parries, int Dodges,
    int BestStreak, int Tournaments, int BossKills, string? Rival, string Hat, string Armor, string Cape, string[] Owned,
    bool AutoGear, string BestWeapon, string? NowHolding, int Habits, string Trait, string Style, bool Robot, int Generation, string[] Ancestors, int FamilyWins,
    string Lineage, Genes Genes, string Match, Crest Crest, FamilyEntry[] Tree);

internal sealed record ReignRow(string King, string KingName, string Weapon, DateTime Started, DateTime? Ended, int Survived, string EndedBy);

internal sealed record BetRow(DateTime When, string PickName, int Amount, float Odds, int Payout, bool Settled);

/// <summary>What the settings window can ask the game to do. Post runs an action on the game thread.</summary>
internal sealed class PanelHost
{
    public required Action<Action<Game>> Post { get; init; }
    public required Func<PanelSnapshot?> Snapshot { get; init; }
    public required Action<Settings> ApplySettings { get; init; }
    public required Action TogglePause { get; init; }
    public required Action Quit { get; init; }
    public required Action OpenFolder { get; init; }
    public required Action ResetAll { get; init; }
    public required Action TestSound { get; init; }
}

internal static class Snapshots
{
    public static PanelSnapshot Build(Game g, Settings settings, SaveData save, bool paused, bool muted, int renames)
    {
        var holding = g.Fighters.Where(f => !f.IsBoss).ToDictionary(f => f.Name, f => f.Loadout.Describe);
        var fighters = Game.Roster.Select(r => r.Name).Where(save.Fighters.ContainsKey).Select(id =>
        {
            var r = save.Fighters[id];
            var color = Game.Roster.First(x => x.Name == id).Color;
            int lvl = r.Level;
            string best = r.WeaponStats.Where(kv => kv.Value[0] + kv.Value[1] >= 3)
                .OrderByDescending(kv => (kv.Value[0] + 1.0) / (kv.Value[0] + kv.Value[1] + 2)).Select(kv => kv.Key).FirstOrDefault() ?? "-";
            string? rival = r.Rival is { } rv && save.Fighters.TryGetValue(rv, out var rr) ? rr.Shown : null;
            return new FighterRow(id, r.Shown, color, lvl, r.Xp, 25 * lvl * lvl, r.Wins, r.Losses, r.Parries, r.Dodges, r.BestStreak,
                r.Tournaments, r.BossKills, rival, r.Hat, r.Armor, r.Cape, r.Owned.ToArray(), r.AutoGear, best,
                holding.GetValueOrDefault(id), r.Reads.Count, r.Trait, r.Style, r.Robot, r.Generation, r.Ancestors.ToArray(), r.FamilyWins,
                Game.Lineage(r), r.Genes.Copy(), r.Match, Game.CrestOf(r, color), r.Tree.ToArray());
        }).ToArray();
        var reigns = save.Reigns.Select(r => new ReignRow(r.King, r.KingName, r.Weapon, r.Started, r.Ended, r.Survived, r.EndedBy)).ToArray();
        var bets = save.Bets.Select(b => new BetRow(b.When, b.PickName, b.Amount, b.Odds, b.Payout, b.Settled)).ToArray();
        string status = g.Tournament != null ? "Tournament in progress"
            : g.Boss != null ? $"Boss fight: {g.Boss.Shown}"
            : string.Join("  vs  ", g.Fighters.Select(f => $"{f.Shown} ({f.Loadout.Describe})"));
        if (settings.Weather != WeatherSetting.Off || settings.DayNight) status += $"\nOutside the window: {g.WeatherDescription}";
        if (g.ChallengeText is { } ch) status += $"\n{ch}  (worth {Game.ChallengeReward} points; {save.ChallengesCompleted} done so far)";
        var open = g.OpenBet;
        int version = save.Rounds * 31 + save.Bets.Count * 7 + save.Bets.Count(b => b.Settled) + renames * 1009 + save.Reigns.Count;
        var events = Game.EventKinds.Select(k => new EventRow(k.Key, g.SecondsUntil(k.Key), save.EventCounts.GetValueOrDefault(k.Key),
            save.EventLast.TryGetValue(k.Key, out var last) ? last : null, k.Enabled?.Invoke(g) ?? true, false)).ToArray();
        var legends = Game.Legends.Select(l =>
        {
            var lr = save.Legends.GetValueOrDefault(l.Key);
            return new LegendRow(l.Key, l.Name, l.Title, l.Kind switch
            {
                LegendKind.Hero => "Hero", LegendKind.Villain => "Villain", LegendKind.Beast => "Beast",
                LegendKind.SuperHero => "Superhero", _ => "Supervillain",
            }, l.Ability, lr?.Seen ?? 0, lr?.Beaten ?? 0, lr?.KOs ?? 0, lr?.LastBeatenBy ?? "", lr == null || lr.Seen == 0 ? null : lr.LastSeen);
        }).ToArray();
        return new PanelSnapshot(version, settings.Clone(), fighters, reigns, bets, save.Points, save.BestPoints, save.Rounds,
            save.TournamentsHeld, save.BossesSlain, g.BetsOpen, g.BetChoices().ToArray(),
            open == null ? null : $"{open.Amount} on {open.PickName} at {open.Odds:0.0}x", status, paused, muted, events, legends);
    }
}
