namespace StickmanBattles.Core;

/// <summary>A single-elimination bracket. Every match is a 1v1; the others wait their turn.</summary>
public sealed class Tournament
{
    public List<string> Seeds { get; } = new();            // fighter ids in bracket order
    public List<string?[]> Results { get; } = new();       // winners, per round, per match
    public int Round { get; set; }
    public int Match { get; set; }
    public string? Champion { get; set; }

    public int RoundCount => (int)Math.Round(Math.Log2(Seeds.Count));
    public int MatchesIn(int round) => Seeds.Count >> (round + 1);

    /// <summary>Who is in a given round, in bracket order (null = not decided yet).</summary>
    public string?[] Entrants(int round) => round == 0 ? Seeds.ToArray<string?>() : Results[round - 1];

    public (string? A, string? B) Pairing(int round, int match)
    {
        var e = Entrants(round);
        return (e[match * 2], e[match * 2 + 1]);
    }

    public string RoundName(int round) => MatchesIn(round) switch
    {
        1 => "Final", 2 => "Semi-final", 4 => "Quarter-final", _ => $"Round {round + 1}",
    };
}

public sealed partial class Game
{
    public Tournament? Tournament { get; private set; }
    public Fighter? Boss { get; private set; }
    public bool SuddenDeathOn { get; private set; }
    /// <summary>When the current fight started (last knockout).</summary>
    public float RoundStart { get; private set; }
    public const float SuddenDeathAfter = 50f;

    private List<Fighter>? _stash;
    private float _bossSince;
    private int _kosSinceEvent;

    private void UpdateEvents(float dt)
    {
        if (Settings.SuddenDeath && !SuddenDeathOn && Time - RoundStart > SuddenDeathAfter && Fighters.Count(f => f.Alive) >= 2)
        {
            SuddenDeathOn = true;
            AddText("SUDDEN DEATH!", new Vec2(Width / 2, Ground - 150), 16, new Rgba(200, 20, 20), life: 2.2f);
            Emit(SoundKind.Bell, 0.6f);
        }
        if (Boss != null && Boss.Alive && Boss.BossKind is not (BossKind.Dragon or BossKind.Tank) && Time - _bossSince > 100 && Boss.State == FState.Idle)
        {
            AddText($"{Boss.Shown} gets bored and stomps off.", new Vec2(Boss.X, Ground - Boss.Y - 150), 11, Boss.Color, life: 2.5f);
            Fighters.Remove(Boss);
            Boss = null;
        }
        ReturnDeadBet(dt);
        UpdateTyping(dt);
        UpdateAnimals(dt);
    }

    /// <summary>After a knockout: maybe start a boss fight or a tournament. True if a tournament took over.</summary>
    private bool MaybeStartEvent()
    {
        // Bosses and monsters are on the event clock (see Game.Schedule); a queued tournament starts here, between fights.
        _kosSinceEvent++;
        if (_tournamentQueued && Boss == null && Saucer == null && StartTournament()) { _tournamentQueued = false; _kosSinceEvent = 0; return true; }
        return false;
    }

    // ------------------------------------------------------------------ boss

    private static readonly (string Name, string Weapon, string? Shield, Rgba Color)[] Bosses =
    {
        ("Grok the Ogre", "Warhammer", null, new Rgba(70, 110, 50)),
        ("The Iron Knight", "Longsword", null, new Rgba(90, 95, 110)),
        ("Old Bonecrusher", "Mace", "Tower shield", new Rgba(120, 70, 40)),
        ("The Headsman", "Axe", "Round shield", new Rgba(60, 20, 20)),
        ("Big Spike", "Spear", null, new Rgba(110, 40, 120)),
    };

    /// <summary>A giant joins the fight and everyone teams up against it.</summary>
    public bool SummonBoss()
    {
        if (Boss != null || Tournament != null) return false;
        var (name, weapon, shield, color) = Bosses[_rng.Next(Bosses.Length)];
        var rec = new FighterRecord { Name = "boss", DisplayName = name };
        var loadout = new Loadout(Armory.Weapons.First(w => w.Name == weapon), shield == null ? null : Armory.Shields.First(s => s.Name == shield));
        var f = new Fighter("boss", color, rec, new Brain(new BrainData(), new Random(_rng.Next())), loadout)
        {
            IsBoss = true, Size = 1.6f, Team = -1, LevelBonuses = false,
        };
        f.BossHp = 140 + 70 * Fighters.Count(o => o.Alive);
        f.Hp = f.MaxHp;
        f.X = Width + 50;
        f.Facing = -1;
        f.SetState(FState.Entering);
        f.LastCombatTime = Time;
        Fighters.Add(f);
        Boss = f;
        _bossSince = Time;
        AddText($"BOSS: {name}!", new Vec2(Width / 2, Ground - 160), 16, color, life: 2.5f);
        Announce($"{name} has arrived! Everyone against the boss!", color);
        AddText("Everyone teams up!", new Vec2(Width / 2, Ground - 138), 10, new Rgba(90, 90, 90), life: 2.5f);
        Emit(SoundKind.Boss, 0.9f, Width);
        ScareAnimals(Width - 100, 400);
        return true;
    }

    private void BossDefeated(Fighter boss, Fighter? by)
    {
        Challenge("boss", by);
        Save.BossesSlain++;
        Confetti(new Vec2(boss.X, Ground - boss.FloorY - 80), 50);
        Emit(SoundKind.Cheer, 0.7f, boss.X);
        if (by != null && !by.IsBoss)
        {
            by.Record.BossKills++;
            GainXp(by, 100);
            bool fresh = !by.Record.Owned.Contains("skull");
            GearCatalog.Award(by.Record, "skull", wear: by.Record.AutoGear);
            AddText($"{by.Shown} slays {boss.Shown}!", new Vec2(Width / 2, Ground - 160), 14, by.Color, life: 3f);
            Announce($"{by.Shown} slays {boss.Shown}! What a hero!", by.Color);
            if (fresh) AddText("won: Horned skull", new Vec2(Width / 2, Ground - 140), 10, by.Color, life: 3f);
        }
        foreach (var f in Fighters)
            if (f != by && f.Alive && !f.IsBoss) GainXp(f, 30);
    }

    // ------------------------------------------------------------------ tournament

    /// <summary>Starts an 8-fighter knockout bracket. The current fight is put on hold and resumes after.</summary>
    public bool StartTournament()
    {
        if (Tournament != null || Saucer != null) return false;
        Boss = null; _bossWarOther = null;
        var t = new Tournament();
        foreach (var i in Enumerable.Range(0, Roster.Length).OrderBy(_ => _rng.Next()).Take(8)) t.Seeds.Add(Roster[i].Name);
        for (int r = 0; r < t.RoundCount; r++) t.Results.Add(new string?[t.MatchesIn(r)]);
        Tournament = t;
        // only the regulars come back afterwards: bosses, their crews, kraken arms and visiting heroes don't wait around
        _stash = Fighters.Where(f => !f.IsBoss && f.Legend == null).ToList();
        foreach (var f in _stash) { f.FlushDecisions(Learning); RemovePet(f); }
        Animals.RemoveAll(a => a.Owner != null);   // their skeletons and drones too
        _startRaidUntil = 0;
        Fighters.Clear();
        Projectiles.Clear();
        Strikes.Clear();
        Save.TournamentsHeld++;
        AddText("TOURNAMENT!", new Vec2(Width / 2, Ground - 165), 18, new Rgba(230, 170, 0), life: 2.5f);
        Announce("Tournament time! Eight fighters, one crown.", new Rgba(200, 140, 0));
        Emit(SoundKind.Bell, 0.8f);
        StartMatch();
        return true;
    }

    private void StartMatch()
    {
        var t = Tournament!;
        var (a, b) = t.Pairing(t.Round, t.Match);
        Fighters.Clear();
        int team = 0;
        foreach (var id in new[] { a, b })
        {
            int idx = Array.FindIndex(Roster, r => r.Name == id);
            var f = CreateFighter(idx);
            f.Team = team;
            bool right = team == 1;
            f.X = right ? Width + 30 : -30;
            f.Facing = right ? -1 : 1;
            f.LastCombatTime = Time;
            f.SetState(FState.Entering);
            Fighters.Add(f);
            team++;
        }
        RoundStart = Time;
        SuddenDeathOn = false;
        string title = t.RoundName(t.Round);
        AddText($"{title}: {Fighters[0].Shown} vs {Fighters[1].Shown}", new Vec2(Width / 2, Ground - 150), 12, new Rgba(60, 60, 60), life: 2.5f);
        Emit(SoundKind.Bell, 0.5f);
    }

    private void TournamentKO(Fighter loser, Fighter? winner)
    {
        var t = Tournament!;
        if (t.Results[t.Round][t.Match] != null) return; // both went down; the first knockout counts
        // only the opponent can win the match, even when it was a bomb from a passing biplane that did it
        if (winner == null || winner == loser || !Fighters.Contains(winner) || winner.IsBoss) winner = Fighters.FirstOrDefault(f => f != loser && !f.IsBoss);
        if (winner == null) return;
        t.Results[t.Round][t.Match] = winner.Name;
        if (t.Round == t.RoundCount - 1)
        {
            t.Champion = winner.Name;
            winner.Record.Tournaments++;
            GainXp(winner, 80);
            bool fresh = !winner.Record.Owned.Contains("crown");
            GearCatalog.Award(winner.Record, "crown", wear: winner.Record.AutoGear);
            Announce($"{winner.Shown} wins the tournament!", winner.Color);
            AddText($"{winner.Shown} is the CHAMPION!", new Vec2(Width / 2, Ground - 165), 16, winner.Color, life: 3.5f);
            if (fresh) AddText("won: Champion's crown", new Vec2(Width / 2, Ground - 143), 10, winner.Color, life: 3.5f);
            Confetti(new Vec2(winner.X, Ground - winner.Y - 90), 70);
            Emit(SoundKind.Cheer, 0.8f, winner.X);
        }
        else GainXp(winner, 10);
    }

    private void TournamentDeathTimeout(Fighter f)
    {
        var t = Tournament!;
        if (!Fighters.Contains(f)) return;
        if (t.Results[t.Round][t.Match] == null) { TournamentKO(f, null); }
        if (t.Champion != null) { EndTournament(); return; }
        t.Match++;
        if (t.Match >= t.MatchesIn(t.Round)) { t.Round++; t.Match = 0; }
        StartMatch();
    }

    /// <summary>Ends the bracket early (or after the final) and brings back the regular fighters.</summary>
    public void EndTournament()
    {
        if (Tournament == null) return;
        Tournament = null;
        foreach (var f in Fighters) f.FlushDecisions(Learning);
        Fighters.Clear();
        Projectiles.Clear();
        Strikes.Clear();
        if (_stash != null) Fighters.AddRange(_stash);
        _stash = null;
        foreach (var f in Fighters) { f.FlushDecisions(Learning); Respawn(f); }
        RoundStart = Time;
        SuddenDeathOn = false;
    }

    // ------------------------------------------------------------------ betting

    public Bet? OpenBet => Save.Bets.Count > 0 && !Save.Bets[^1].Settled ? Save.Bets[^1] : null;

    /// <summary>Bets are taken at the start of a fight (or while someone is walking in).</summary>
    public bool BetsOpen => OpenBet == null && (Time - RoundStart < 8 || Fighters.Any(f => f.State == FState.Entering));

    /// <summary>What you can bet on: who scores the next knockout, with odds.</summary>
    public List<(string Id, string Name, float Odds)> BetChoices()
    {
        var picks = new List<(string Id, string Name, double Strength)>();
        double Strength(Fighter f)
        {
            if (f.IsBoss) return 1.3 * (0.4 + 0.6 * f.Hp / f.MaxHp);
            var r = f.Record;
            double rate = (r.Wins + 5.0) / (r.Wins + r.Losses + 10.0) + 0.02 * r.Level;
            double hp = f.State == FState.Dead ? 0.15 : 0.4 + 0.6 * Math.Max(0, f.Hp) / f.MaxHp;
            return rate * hp;
        }
        var live = Fighters.Where(f => f.State != FState.Waiting).ToList();
        if (Mode == GameMode.Teams && Tournament == null)
        {
            for (int team = 0; team < 2; team++)
            {
                var members = live.Where(f => f.Team == team && !f.IsBoss).ToList();
                if (members.Count == 0) continue;
                picks.Add(($"team{team}", string.Join(" + ", members.Select(m => m.Shown)), members.Sum(Strength)));
            }
        }
        else
            foreach (var f in live.Where(f => !f.IsBoss)) picks.Add((f.Name, f.Shown, Strength(f)));
        if (Boss != null && Boss.Alive) picks.Add(("boss", Boss.Shown, Strength(Boss)));

        double total = picks.Sum(p => p.Strength * p.Strength);
        return picks.Select(p =>
        {
            double prob = total <= 0 ? 0.5 : p.Strength * p.Strength / total;
            float odds = (float)Math.Round(Math.Clamp(0.92 / Math.Max(0.01, prob), 1.1, 8.0), 1);
            return (p.Id, p.Name, odds);
        }).ToList();
    }

    /// <summary>Bet points on who scores the next knockout. Returns a message for the player.</summary>
    public string PlaceBet(string pick, int amount)
    {
        if (OpenBet != null) return "You already have a bet riding.";
        if (!BetsOpen) return "Bets are closed until the next fight starts.";
        if (amount <= 0) return "Bet at least 1 point.";
        if (amount > Save.Points) return $"You only have {Save.Points} points.";
        var choice = BetChoices().FirstOrDefault(c => c.Id == pick);
        if (choice.Id == null) return "That fighter isn't in this fight.";
        Save.Points -= amount;
        Save.Bets.Add(new Bet { When = DateTime.Now, Pick = pick, PickName = choice.Name, Amount = amount, Odds = choice.Odds });
        AddText($"Bet: {amount} on {choice.Name} at {choice.Odds:0.0}x", new Vec2(Width / 2, Ground - 120), 10, new Rgba(30, 130, 60), life: 2f);
        return $"{amount} points on {choice.Name} at {choice.Odds:0.0} to 1.";
    }

    private float _betCheck;

    /// <summary>If whoever you backed is gone (the mode changed, a tournament began, the boss left), you get your points back.</summary>
    private void ReturnDeadBet(float dt)
    {
        _betCheck -= dt;
        if (_betCheck > 0) return;
        _betCheck = 1;
        if (OpenBet is not { } bet || BetChoices().Any(c => c.Id == bet.Pick)) return;
        Save.Bets.Remove(bet);
        Save.Points += bet.Amount;
        AddText($"{bet.PickName} left the fight: your {bet.Amount} points are back", new Vec2(Width / 2, Ground - 128), 10, new Rgba(100, 100, 100), life: 2.5f);
    }

    private void SettleBets(Fighter? winner, Fighter loser)
    {
        var bet = OpenBet;
        if (bet == null || winner == null) return; // no clear winner: the bet rides to the next knockout
        if (winner.Legend != null && !winner.IsBoss && bet.Pick != winner.Name) return; // a visiting hero got there first: it rides on
        string id = winner.IsBoss ? "boss" : Mode == GameMode.Teams && Tournament == null ? $"team{winner.Team}" : winner.Name;
        bet.Settled = true;
        if (id == bet.Pick)
        {
            bet.Payout = (int)MathF.Round(bet.Amount * bet.Odds);
            Save.Points += bet.Payout;
            Save.BestPoints = Math.Max(Save.BestPoints, Save.Points);
            AddText($"You win {bet.Payout} points!", new Vec2(Width / 2, Ground - 128), 12, new Rgba(30, 150, 60), life: 2.2f);
            Emit(SoundKind.Pickup, 0.5f);
        }
        else
        {
            bet.Payout = -bet.Amount;
            AddText($"Bet lost ({bet.Amount})", new Vec2(Width / 2, Ground - 128), 10, new Rgba(160, 60, 60), life: 2f);
            if (Save.Points < 10)
            {
                Save.Points += 40;
                AddText("A kind stranger slips you 40 points.", new Vec2(Width / 2, Ground - 112), 9, new Rgba(100, 100, 100), life: 2.5f);
            }
        }
    }
}
