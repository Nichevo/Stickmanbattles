using System.Globalization;
using System.Text;
using StickmanBattles.Core;

// Headless test bench: runs the game without a window.
//   dotnet run -- stats [rounds]     plays rounds, prints balance and learning stats
//   dotnet run -- learn [rounds]     learner vs frozen (non-learning) fighter
//   dotnet run -- svg <out.svg> [seconds] [seed]   renders one frame to SVG

const float Dt = 1f / 60f;
string mode = args.Length > 0 ? args[0] : "stats";

switch (mode)
{
    case "stats": Stats(args.Length > 1 ? int.Parse(args[1]) : 400); break;
    case "learn": Learn(args.Length > 1 ? int.Parse(args[1]) : 1500); break;
    case "trace":
    {
        int wa = args.Length > 1 ? int.Parse(args[1]) : 1, wb = args.Length > 2 ? int.Parse(args[2]) : 8, seed = args.Length > 3 ? int.Parse(args[3]) : 42;
        var g = new Game(1600, 200, 2, new SaveData(), seed);
        g.Fighters[0].Loadout = new Loadout(Armory.Weapons[wa], null); g.Fighters[1].Loadout = new Loadout(Armory.Weapons[wb], null);
        for (int i = 0; i < 3600 && g.Save.Rounds == 0; i++)
        {
            g.Update(Dt);
            if (i % 15 == 0) Console.WriteLine($"{g.Time,5:F1} " + string.Join(" | ", g.Fighters.Select(f => $"{f.Weapon.Name,-5} hp{f.Hp,3:F0} st{f.Stamina,3:F0} x{f.X,5:F0} {f.State,-8} {f.CurrentAction,-7} {f.Attack,-6} L{(f.Loaded ? 1 : 0)}")));
        }
        break;
    }
    case "show": Show(args[1], args.Length > 2 ? args[2] : "FreeForAll", args.Length > 3 ? int.Parse(args[3]) : 4, args.Length > 4 ? int.Parse(args[4]) : 1); break;
    case "soak": Soak(args.Length > 1 ? int.Parse(args[1]) : 30, args.Length > 2 ? args[2] : "Duel"); break;
    case "matrix": Matrix(args.Length > 1 ? int.Parse(args[1]) : 30); break;
    case "kingdoms": Kingdoms(args.Length > 1 ? int.Parse(args[1]) : 4, args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 8); break;
    case "ages": Ages(args.Length > 1 ? int.Parse(args[1]) : 4, args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 10); break;
    case "classes": Classes(args.Length > 1 ? int.Parse(args[1]) : 20); break;
    case "frames":
    {
        // frames <dir> <startSeconds> <count> <seed>: renders consecutive frames at 30 fps
        var g = new Game(900, 200, GameMode.Teams, 4, new SaveData(), int.Parse(args[4]));
        for (float t0 = 0; t0 < float.Parse(args[2], CultureInfo.InvariantCulture); t0 += Dt) g.Update(Dt);
        for (int i = 0; i < int.Parse(args[3]); i++)
        {
            var cv = new SvgCanvas(1.5f);
            Painter.Draw(g, cv);
            File.WriteAllText(Path.Combine(args[1], $"{i:D4}.svg"), cv.Finish(g.Width, g.Height));
            g.Update(Dt); g.Update(Dt);
        }
        break;
    }
    case "interact":
    {
        // Scripted player interaction; renders frames to args[1].
        var g = new Game(900, 200, GameMode.Teams, 4, new SaveData(), 5);
        for (int i = 0; i < 120; i++) g.Update(Dt);
        var red = g.Fighters[0];
        g.Cheer(g.Fighters[2]);
        g.DropWeapon(450);
        var who = g.FighterAt(new Vec2(red.X, g.Ground - 50));
        Console.WriteLine($"hit-test found: {who?.Name}");
        g.Grab(red);
        int frame = 0;
        void Shot() { var cv = new SvgCanvas(1.5f); Painter.Draw(g, cv); File.WriteAllText(Path.Combine(args[1], $"{frame++:D4}.svg"), cv.Finish(g.Width, g.Height)); }
        for (int i = 0; i < 40; i++) { g.Drag(red, new Vec2(red.X + 3, g.Ground - 60 - i * 2)); g.Update(Dt); if (i % 2 == 0) Shot(); }
        g.Throw(red, new Vec2(700, -500));
        for (int i = 0; i < 400; i++) { g.Update(Dt); if (i % 2 == 0) Shot(); }
        Console.WriteLine(string.Join(" | ", g.Fighters.Select(f => $"{f.Name} {f.State} hp{f.Hp:F0} {f.Loadout.Describe}")));
        Console.WriteLine($"pickups left {g.Pickups.Count}");
        break;
    }
    case "projdbg":
    {
        var g = new Game(900, 200, GameMode.Teams, 4, new SaveData(), 21);
        for (int i = 0; i < 300 + 300 * 2; i++) { g.Update(Dt); if (i > 300 && i % 2 == 0) foreach (var p in g.Projectiles) if (p.Vel.X * (p.Owner.Target == null ? 1 : Math.Sign(p.Owner.Target.X - p.Owner.X)) < 0 || true) { if (i>=780 && i<=805) Console.WriteLine($"t{i} owner {p.Owner.Name} facing {p.Owner.Facing} vel {p.Vel.X:F0} pos {p.Pos.X:F0} ownerX {p.Owner.X:F0} state {p.Owner.State}"); } }
        break;
    }
    case "svg": Svg(args[1], args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 6f, args.Length > 3 ? int.Parse(args[3]) : 1); break;
}

static void Stats(int rounds)
{
    var modeName = Environment.GetEnvironmentVariable("MODE");
    var game = modeName is null ? new Game(1600, 200, 2, new SaveData(), 42)
        : new Game(1600, 200, Enum.Parse<GameMode>(modeName), 4, new SaveData(), 42);
    if (Environment.GetEnvironmentVariable("NOLEARN") == "1") game.Learning = false;
    var roundStart = 0f;
    var lengths = new List<float>();
    var weaponWins = new Dictionary<string, (int w, int l)>();
    var actionCounts = new int[2, Brain.ActionCount];
    int parriesEarly = 0, parriesLate = 0, dodgesEarly = 0, dodgesLate = 0;
    int lastParries = 0, lastDodges = 0;
    var prevLoadouts = game.Fighters.Select(f => f.Weapon.Name).ToArray();
    var prevHp = game.Fighters.Select(f => f.Hp).ToArray();

    game.KnockOut += () =>
    {
        lengths.Add(game.Time - roundStart);
        roundStart = game.Time;
    };

    float maxTime = rounds * 120f;
    int ko = 0;
    var prevActions = game.Fighters.Select(_ => -1).ToArray();
    while (game.Save.Rounds < rounds && game.Time < maxTime)
    {
        // track weapon at time of KO
        var before = game.Fighters.Select(f => (f.Alive, f.Weapon.Name)).ToArray();
        int beforeRounds = game.Save.Rounds;
        int openBefore = game.Fighters.Sum(f => f.Open.Count);
        game.Update(Dt);
        if (game.Save.Rounds != beforeRounds)
        {
            for (int i = 0; i < game.Fighters.Count; i++)
            {
                var f = game.Fighters[i];
                var w = before[i].Name;
                weaponWins.TryGetValue(w, out var s);
                if (before[i].Alive && !f.Alive) s.l++; else if (f.Alive) s.w++;
                weaponWins[w] = s;
            }
            ko++;
            int p = game.Fighters.Sum(f => f.Record.Parries), d = game.Fighters.Sum(f => f.Record.Dodges);
            if (ko <= rounds / 4) { parriesEarly += p - lastParries; dodgesEarly += d - lastDodges; }
            if (ko > rounds * 3 / 4) { parriesLate += p - lastParries; dodgesLate += d - lastDodges; }
            lastParries = p; lastDodges = d;
        }
        foreach (var f in game.Fighters)
            if (f.Open.Count > 0 && f.Open[^1].Age == 0)
                actionCounts[game.Save.Rounds < rounds / 2 ? 0 : 1, f.Open[^1].Action]++;
    }

    if (game.Mode == GameMode.Teams) Console.WriteLine($"Team KOs: red {game.TeamKOs[0]} blue {game.TeamKOs[1]}");
    Console.WriteLine($"Rounds: {game.Save.Rounds} in {game.Time / 60:F1} sim-minutes; avg round {lengths.DefaultIfEmpty(0).Average():F1}s, max {lengths.DefaultIfEmpty(0).Max():F1}s");
    foreach (var f in game.Fighters) Console.WriteLine($"  {f.Name}: W{f.Record.Wins} L{f.Record.Losses} parries {f.Record.Parries} dodges {f.Record.Dodges} best streak {f.Record.BestStreak} aggr {f.Record.Aggression:F2}");
    Console.WriteLine("Weapon results (rounds won / lost while holding it):");
    foreach (var (w, s) in weaponWins.OrderByDescending(kv => kv.Value.w / (double)Math.Max(1, kv.Value.w + kv.Value.l)))
        Console.WriteLine($"  {w,-10} {s.w,4} / {s.l,-4} {100.0 * s.w / Math.Max(1, s.w + s.l),5:F1}%");
    Console.WriteLine($"Parries per round: first quarter {parriesEarly / (rounds / 4.0):F2}, last quarter {parriesLate / (rounds / 4.0):F2}");
    Console.WriteLine($"Dodge kinds: backsteps {game.DodgeCount[0]}, ducks {game.DodgeCount[1]}, rolls {game.DodgeCount[2]}, vaults {game.DodgeCount[3]}");
    Console.WriteLine($"Heal retreats started: {game.HealRetreatsStarted}");
    Console.WriteLine($"Dodges per round:  first quarter {dodgesEarly / (rounds / 4.0):F2}, last quarter {dodgesLate / (rounds / 4.0):F2}");
    Console.WriteLine("Action mix (first half -> second half):");
    for (int a = 0; a < Brain.ActionCount; a++)
    {
        double t0 = Enumerable.Range(0, Brain.ActionCount).Sum(i => actionCounts[0, i]);
        double t1 = Enumerable.Range(0, Brain.ActionCount).Sum(i => actionCounts[1, i]);
        Console.WriteLine($"  {(FAction)a,-8} {100 * actionCounts[0, a] / t0,5:F1}% -> {100 * actionCounts[1, a] / t1,5:F1}%");
    }
}

static void Learn(int rounds)
{
    // Red learns, Blue is frozen at instinct. Same aggression so it is a fair start.
    var game = new Game(1600, 200, 2, new SaveData(), 7);
    var red = game.Fighters[0]; var blue = game.Fighters[1];
    red.Record.Aggression = blue.Record.Aggression = 0;
    blue.Brain.Frozen = true;
    if (Environment.GetEnvironmentVariable("BOTHFROZEN") == "1") red.Brain.Frozen = true;
    int block = rounds / 5;
    int lastRed = 0, lastTotal = 0;
    while (game.Save.Rounds < rounds && game.Time < rounds * 120f)
    {
        game.Update(Dt);
        if (game.Save.Rounds - lastTotal >= block)
        {
            int rw = red.Record.Wins - lastRed;
            Console.WriteLine($"rounds {lastTotal + 1,5}-{game.Save.Rounds,5}: learner (Red) won {100.0 * rw / (game.Save.Rounds - lastTotal):F1}%");
            lastRed = red.Record.Wins; lastTotal = game.Save.Rounds;
        }
    }
    Console.WriteLine($"Learner table size: {red.Record.Brain.Q.Count} situations");
}

static void Svg(string path, float seconds, int seed)
{
    var game = new Game(900, 200, 2, new SaveData(), seed);
    for (float t = 0; t < seconds; t += Dt) game.Update(Dt);
    var canvas = new SvgCanvas(2f);
    Painter.Draw(game, canvas);
    File.WriteAllText(path, canvas.Finish(game.Width, game.Height));
    Console.WriteLine($"{string.Join(" vs ", game.Fighters.Select(f => $"{f.Name} {f.Loadout.Describe} {f.State} hp {f.Hp:F0}"))}");
}

/// <summary>How often each weapon class beats each other class in 1 v 1 (every melee weapon pair, no shields).</summary>
static void Classes(int duels)
{
    var melee = Armory.Weapons.Where(w => !w.Ranged && !w.Magic && !w.SciFi && !w.Enchanted && !w.Era && !w.Powder && w.Shape is not (WeaponShape.Fists or WeaponShape.Club) && Game.ClassOf(w) is WeaponClass.Heavy or WeaponClass.Reach or WeaponClass.Blade).ToList();
    var classes = new[] { WeaponClass.Heavy, WeaponClass.Reach, WeaponClass.Blade };
    foreach (var a in classes)
        foreach (var b in classes)
        {
            if (a == b) continue;
            int wins = 0, total = 0, seed = 0;
            foreach (var wa in melee.Where(w => Game.ClassOf(w) == a))
                foreach (var wb in melee.Where(w => Game.ClassOf(w) == b))
                    for (int k = 0; k < duels; k++)
                    {
                        var g = new Game(1600, 200, 2, new SaveData(), seed++ * 7 + 1);
                        int me = k % 2;   // swap sides
                        g.Fighters[me].Loadout = new Loadout(wa, null);
                        g.Fighters[1 - me].Loadout = new Loadout(wb, null);
                        g.Fighters[0].Record.Aggression = g.Fighters[1].Record.Aggression = 0;
                        if (Environment.GetEnvironmentVariable("SPECIALIST") == "1") g.Fighters[1 - me].Record.WeaponStats[wb.Name] = new[] { 12, 3 };
                        while (g.Save.Rounds == 0 && g.Time < 300) g.Update(Dt);
                        if (g.Save.Rounds == 0) continue;
                        total++;
                        if (g.Fighters[me].Alive) wins++;
                    }
            Console.WriteLine($"{a,-6} vs {b,-6}: {100.0 * wins / Math.Max(1, total),5:F1}% of {total}{(Game.Beats(a, b) ? "   <- counter" : "")}");
        }
}

static void Matrix(int duels)
{
    var ws = Armory.Weapons;
    Console.Write("row vs col win%  ");
    foreach (var w in ws) Console.Write($"{w.Name[..Math.Min(5, w.Name.Length)],6}");
    Console.WriteLine("   avg   len");
    var only = Environment.GetEnvironmentVariable("ONLY")?.Split(',');
    for (int i = 0; i < ws.Count; i++)
    {
        if (only != null && !only.Contains(ws[i].Name)) continue;
        Console.Write($"{ws[i].Name,-16} ");
        double tot = 0; float len = 0; int n = 0;
        for (int j = 0; j < ws.Count; j++)
        {
            int wins = 0;
            for (int k = 0; k < duels; k++)
            {
                var g = new Game(1600, 200, 2, new SaveData(), k * 1000 + i * 31 + j);
                g.Fighters[0].Loadout = new Loadout(ws[i], null);
                g.Fighters[1].Loadout = new Loadout(ws[j], null);
                g.Fighters[0].Record.Aggression = g.Fighters[1].Record.Aggression = 0;
                while (g.Save.Rounds == 0 && g.Time < 300) g.Update(Dt);
                if (g.Fighters[0].Alive && g.Save.Rounds > 0) wins++;
                len += g.Time; n++;
            }
            double pct = 100.0 * wins / duels; tot += pct;
            Console.Write($"{pct,6:F0}");
        }
        Console.WriteLine($" {tot / ws.Count,5:F0} {len / n,5:F0}s");
    }
}

/// <summary>Every kingdom, fully built, against every other: share of the knockouts. Each game is played from both sides.</summary>
static void Kingdoms(int games, float minutes)
{
    int n = Game.CultureCount;
    int part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"), parts = int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "1");
    int perks = int.Parse(Environment.GetEnvironmentVariable("LANDMARKS") ?? "4"), pair = 0;
    var kos = new double[n, n];
    for (int a = 0; a < n; a++)
        for (int b = a + 1; b < n; b++)
        {
            if (pair++ % parts != part) continue;
            for (int k = 0; k < games * 2; k++)
            {
                int red = k % 2 == 0 ? a : b, blue = a + b - red;
                var settings = new Settings
                {
                    Mode = GameMode.Teams, TeamSize = 3, Terrain = TerrainMode.None, Bosses = EventRate.Off, Tournaments = EventRate.Off, WorldEvents = EventRate.Off,
                    KingdomsCarryOver = true, SlowMotion = false, LootChests = false, TaskbarEvents = false, Legends = false, Aliens = false, Dynasties = false,
                    RedKingdom = (KingdomChoice)(red + 1), BlueKingdom = (KingdomChoice)(blue + 1),
                };
                if (Environment.GetEnvironmentVariable("AGE") is { } ag) { settings.FirstAge = settings.LastAge = Enum.Parse<Age>(ag); }
                var save = new SaveData();
                var g = new Game(1600, 500, settings, save, 100 + k / 2);
                for (int i = 0; i < minutes * 60 / Dt; i++)
                {
                    if (i % 600 == 0) { save.Landmarks = new[] { perks, perks }; save.VillageHouses = new[] { 6, 6 }; save.FortLevels = new[] { 4, 4 }; foreach (var f in g.Forts) f.Level = 4; }
                    g.Update(Dt);
                }
                kos[red, blue] += g.TeamKOs[0]; kos[blue, red] += g.TeamKOs[1];
            }
            Console.WriteLine($"{Game.CultureNames[a],-9} v {Game.CultureNames[b],-9} {100 * kos[a, b] / Math.Max(1, kos[a, b] + kos[b, a]),4:F0}%  of {kos[a, b] + kos[b, a]}");
        }
}

// Ages: how long each age lasts in a normal session, and what a side one age (or more) ahead wins. ages <games> <minutes>
static void Ages(int games, float minutes)
{
    int part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"), parts = int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "1");
    Settings Plain() => new()
    {
        Mode = GameMode.Teams, TeamSize = 3, Terrain = TerrainMode.None, Bosses = EventRate.Off, Tournaments = EventRate.Off, WorldEvents = EventRate.Off, KingdomsCarryOver = true,
        SlowMotion = false, LootChests = false, TaskbarEvents = false, Legends = false, Aliens = false, Dynasties = false,
    };
    int n = 0;
    for (int a = 0; a < Game.AgeCount; a++)
        for (int b = a; b < Game.AgeCount; b++)
        {
            if (n++ % parts != part) continue;
            double won = 0, all = 0;
            for (int k = 0; k < games * 2; k++)
            {
                int ahead = k % 2;
                var save = new SaveData { FortLevels = new[] { 4, 4 }, VillageHouses = new[] { 6, 6 }, Landmarks = new[] { 2, 2 } };
                var g = new Game(1600, 500, Plain(), save, 300 + k / 2);
                for (int i = 0; i < minutes * 60 / Dt; i++)
                {
                    if (i % 60 == 0) { save.Ages = ahead == 0 ? new[] { b, a } : new[] { a, b }; save.Research = new float[2]; for (int t = 0; t < 2; t++) for (int q = 0; q < save.Ages[t]; q++) if (save.AgePicks[t * 5 + q] == 0) save.AgePicks[t * 5 + q] = 1 + (k + q) % 2; }
                    if (i % 600 == 0) { save.Landmarks = new[] { 2, 2 }; save.VillageHouses = new[] { 6, 6 }; foreach (var f in g.Forts) f.Level = 4; }
                    g.Update(Dt);
                }
                won += g.TeamKOs[ahead]; all += g.TeamKOs[0] + g.TeamKOs[1];
            }
            Console.WriteLine($"{(Age)b,-9} v {(Age)a,-9} {100 * won / Math.Max(1, all),4:F0}%  of {all}");
        }
    for (int seed = part; seed < games; seed += parts)
    {
        var s = Plain(); s.KingdomsCarryOver = false; s.Bosses = s.Tournaments = s.WorldEvents = EventRate.Normal; s.Aliens = true;
        var g = new Game(1600, 500, s, new SaveData(), 900 + seed);
        var at = new List<string>(); int seen = 0;
        for (int i = 0; i < 120 * 60 / Dt; i++) { g.Update(Dt); if (g.AgesReached > seen) { seen = g.AgesReached; at.Add($"{g.Time / 60:F0}m {g.AgeOf(0)}/{g.AgeOf(1)}"); } }
        Console.WriteLine($"session {seed}: {string.Join(", ", at)}  KOs {g.TeamKOs[0]}/{g.TeamKOs[1]}");
    }
}

static void Soak(int minutes, string modeName)
{
    // Everything on: terrain, bosses, tournaments, pets, critters, plus random player pokes.
    var settings = new Settings
    {
        Mode = Enum.Parse<GameMode>(modeName), Fighters = int.Parse(Environment.GetEnvironmentVariable("N") ?? "5"), TeamSize = int.Parse(Environment.GetEnvironmentVariable("TEAM") ?? "5"), Terrain = TerrainMode.Generated, Bosses = Enum.Parse<EventRate>(Environment.GetEnvironmentVariable("RATE") ?? "Often"), Tournaments = Enum.Parse<EventRate>(Environment.GetEnvironmentVariable("RATE") ?? "Often"),
        SlowMotion = true, Ragdolls = true, SuddenDeath = true, Companions = true, Critters = true, KingdomsCarryOver = true, WorldEvents = Enum.Parse<EventRate>(Environment.GetEnvironmentVariable("RATE") ?? "Often"),
    };
    if (Environment.GetEnvironmentVariable("FIREMODE") is { } fm) settings.Fire = Enum.Parse<FireMode>(fm);
    if (Environment.GetEnvironmentVariable("KINGDOMS") is { } ks) { var two = ks.Split(','); settings.RedKingdom = Enum.Parse<KingdomChoice>(two[0]); settings.BlueKingdom = Enum.Parse<KingdomChoice>(two[^1]); }
    var save = new SaveData();
    if (Environment.GetEnvironmentVariable("HOUSES") is { } houses) save.VillageHouses = new[] { int.Parse(houses), int.Parse(houses) };
    if (Environment.GetEnvironmentVariable("LANDMARKS") is { } lm) { save.Landmarks = new[] { int.Parse(lm), int.Parse(lm) }; save.FortLevels = new[] { 4, 4 }; }
    var g = new Game(1600, 700, settings, save, 11);
    if (Environment.GetEnvironmentVariable("WINDOWS") is { } wins) { settings.Terrain = TerrainMode.Both; g.SetWindowPlatforms(ParseWindows(wins)); }
    var rng = new Random(3);
    int speech = 0; var seen = new HashSet<Speech>();
    long critSum = 0, catSum = 0, dogSum = 0, rangedN = 0, armedN = 0;
    long pairSamples = 0, gangUps = 0;
    int bosses = 0, tournaments = 0, maxAnimals = 0, dogs = 0, crit = 0, airborne = 0, maxFighters = 0;
    var texts = new Dictionary<string, int>();
    float lastBoss = -1;
    int frames = (int)(minutes * 60 / Dt);
    for (int i = 0; i < frames; i++)
    {
        if (rng.NextDouble() < 0.002) g.DropWeapon(rng.Range(0f, g.Width));
        if (rng.NextDouble() < 0.001 && g.Fighters.Count > 0) g.Cheer(g.Fighters[rng.Next(g.Fighters.Count)]);
        if (rng.NextDouble() < 0.01) g.MouseMoved(new Vec2(rng.Range(0f, g.Width), rng.Range(0f, g.Height)), 800);
        if (rng.NextDouble() < 0.02) g.Typing(5);
        if (rng.NextDouble() < 0.0008 && g.BetsOpen) { var c = g.BetChoices(); if (c.Count > 0) g.PlaceBet(c[rng.Next(c.Count)].Id, 10); }
        if (rng.NextDouble() < 0.0005 && g.Fighters.Count > 0) { var f = g.Fighters[rng.Next(g.Fighters.Count)]; g.Grab(f); g.Drag(f, new Vec2(f.X, g.Ground - 300)); g.Throw(f, new Vec2(600, -300)); }
        if (i % 60 == 0) foreach (var f in g.Fighters) if (f.Alive && !f.IsBoss && f.State != FState.Waiting) { armedN++; if (f.Weapon.Ranged) rangedN++; }
        if (i % 60 == 0 && g.Mode == GameMode.Teams && g.Boss == null)
        {
            // a "gang-up": two fighters on one enemy while another enemy has nobody on them
            var live = g.Fighters.Where(f => f.Alive && !f.IsBoss && f.Targetable && f.Legend == null).ToList();
            foreach (var team in new[] { 0, 1 })
            {
                var foes = live.Where(o => o.Team != team).ToList(); var mine = live.Where(o => o.Team == team).ToList();
                if (foes.Count < 2 || mine.Count < 2) continue;
                pairSamples++;
                bool doubled = foes.Any(o => mine.Count(m => m.Target == o && Math.Abs(m.X - o.X) < 160) >= 2);
                bool free = foes.Any(o => !mine.Any(m => m.Target == o));
                if (doubled && free) gangUps++;
            }
        }
        int before = g.Texts.Count;
        g.Update(Dt);
        for (int t = before; t < g.Texts.Count; t++)
        {
            var key = g.Texts[t].Text.Split(' ', ':')[0];
            if (key == "20" && Environment.GetEnvironmentVariable("DBG") == "1") Console.WriteLine("20 at " + g.Time + " " + string.Join(";", g.Fighters.Select(f => $"{f.Shown} {f.Weapon.Name} {f.State} y{f.Y:F0} air{f.Airborne}")) + new System.Diagnostics.StackTrace());
            if (g.Texts[t].Text.Contains("sacked")) key = "SACKED";
            if (g.Texts[t].Text.Contains(" builds ")) key = "BUILT";
            if (g.Texts[t].Text.Length < 14 || key is "BOSS" or "TOURNAMENT!" or "RAID!" or "SACKED" or "BUILT") texts[key] = texts.GetValueOrDefault(key) + 1;
        }
        if (Environment.GetEnvironmentVariable("RAIDDBG") == "1" && g.RaidTeam >= 0 && i % 60 == 0)
            Console.WriteLine($"raid t={g.Time:F0} fort hp {g.Forts[1 - g.RaidTeam].Hp:F0}/{g.Forts[1 - g.RaidTeam].MaxHp} x{g.Forts[1 - g.RaidTeam].X:F0} " + string.Join(" | ", g.Fighters.Where(f => f.Raiding).Select(f => $"{f.Shown} {f.Weapon.Name} {f.State} x{f.X:F0} y{f.Y:F0}")));
        foreach (var sp in g.Speeches) if (seen.Add(sp)) { speech++; if (speech <= 40 && Environment.GetEnvironmentVariable("SAY") == "1") Console.WriteLine($"  say {sp.Who.Shown} ({g.TraitOf(sp.Who)}): {sp.Text}"); }
        {
        }
        if (g.Boss != null && lastBoss < 0) { bosses++; lastBoss = 1; } else if (g.Boss == null) lastBoss = -1;
        maxAnimals = Math.Max(maxAnimals, g.Animals.Count);
        maxFighters = Math.Max(maxFighters, g.Fighters.Count);
        dogs = Math.Max(dogs, g.Animals.Count(a => a.Kind == AnimalKind.Dog));
        crit = Math.Max(crit, g.Animals.Count(a => a.Kind != AnimalKind.Dog));
        critSum += g.Animals.Count(a => a.Kind != AnimalKind.Dog); catSum += g.Animals.Count(a => a.Kind == AnimalKind.Cat);
        dogSum += g.Animals.Count(a => a.Kind == AnimalKind.Dog);
        airborne += g.Fighters.Count(f => f.Airborne);
        foreach (var f in g.Fighters)
            if (float.IsNaN(f.X) || float.IsNaN(f.Y) || f.Y < -1 || f.X < -200 || f.X > g.Width + 200) throw new Exception($"bad fighter {f.Name} {f.X} {f.Y} {f.State}");
        if (i % (60 * 60 * 5) == 0) Console.WriteLine($"t={g.Time / 60:F0}min rounds {save.Rounds} fighters {g.Fighters.Count} platforms {g.Platforms.Count} tournament {(g.Tournament != null)} points {save.Points}");
    }
    Console.WriteLine("events per hour: " + string.Join(", ", Game.EventKinds.Select(k => $"{k.Key} {save.EventCounts.GetValueOrDefault(k.Key) * 60.0 / minutes:F1} (set {k.Rate(g.RateOf(k)):F1})")));
    Console.WriteLine($"ranged share {100.0 * rangedN / Math.Max(1, armedN):F0}% of fighters at any moment");
    Console.WriteLine($"gang-ups (2 on 1 while a foe is free) {100.0 * gangUps / Math.Max(1, pairSamples):F1}% of team samples");
    Console.WriteLine($"counters {g.Counters}, shields broken {g.ShieldsBroken}, weapons broken {g.WeaponsBroken}, finishing blows {g.Finishers}, landmarks {string.Join("/", save.Landmarks)}");
    Console.WriteLine($"clashes {g.Clashes}, knockdowns {g.Knockdowns}, disarms {g.Disarms}");
    Console.WriteLine($"v6: comebacks {g.Comebacks}, second winds {g.SecondWinds}, winded {g.Winded}, injuries {g.Injuries} (legs {g.LegInjuries}, shields dropped {g.ShieldsDropped})");
    Console.WriteLine($"kingdoms {string.Join("/", save.Cultures)}, forts {string.Join("/", save.FortLevels)}, houses {string.Join("/", save.VillageHouses)}, landmarks {string.Join("/", save.Landmarks)}, fires {g.FiresStarted} (put out {g.FiresPutOut}, burned down {g.BuildingsBurned}), boars {g.BoarsSent}, monks {g.MonksSent}, ships {g.ShipsSent}, longships {g.LongshipsSent}, rune shields {g.RuneShields}, potions {g.PotionsDrunk}, gilded {g.PrizeWeapons}, fire bombs {g.FireBombs}, ages {g.AgeOf(0)}/{g.AgeOf(1)} reached {g.AgesReached}, upgrades {g.UpgradesPicked}, cannon shots {g.CannonShots}, tanks {g.TanksSent}, horns {g.HornsBlown}, bells {g.BellsRung}, monster wrecks {g.MonsterWrecks}");
    Console.WriteLine($"climbs {g.Climbs}, perches {g.Perches}, dodges: backstep {g.DodgeCount[0]} duck {g.DodgeCount[1]} roll {g.DodgeCount[2]} vault {g.DodgeCount[3]}");
    Console.WriteLine($"rounds {save.Rounds}, tournaments held {save.TournamentsHeld}, bosses seen {bosses}, slain {save.BossesSlain}, reigns {save.Reigns.Count}, bets {save.Bets.Count}");
    Console.WriteLine($"max animals {maxAnimals} (dogs {dogs}, critters {crit}), max fighters {maxFighters}, airborne fighter-frames {airborne}");
    Console.WriteLine($"speech bubbles {speech}, fort levels {string.Join("/", save.FortLevels)}");
    Console.WriteLine($"on screen on average: critters {critSum / (double)frames:F1} (cats {catSum / (double)frames:F1}), dogs {dogSum / (double)frames:F1}");
    foreach (var r in save.Fighters.Values) Console.WriteLine($"  {r.Shown,-6} Lv{r.Level} W{r.Wins} L{r.Losses} hat={r.Hat} armor={r.Armor} cape={r.Cape} rival={r.Rival} reads={r.Reads.Count} weapons={r.WeaponStats.Count}");
    foreach (var r in save.Fighters.Values.Where(r => r.Generation > 1).Take(4)) Console.WriteLine($"    {r.Shown}: {Game.Lineage(r)} | str {r.Genes.Strength:F2} tough {r.Genes.Toughness:F2} spd {r.Genes.Speed:F2} reach {r.Genes.Reach:F2} reflex {r.Genes.Reflex:F2} gifts [{string.Join(",", r.Genes.Gifts)}] flaws [{string.Join(",", r.Genes.Flaws)}] tree {r.Tree.Count} retireAt {r.RetireAt}");
    Console.WriteLine(string.Join(", ", texts.OrderByDescending(kv => kv.Value).Take(400).Select(kv => $"{kv.Key}:{kv.Value}")));
    Console.WriteLine($"longest reign: {save.Reigns.OrderByDescending(r => r.Survived).FirstOrDefault()?.KingName} {save.Reigns.Max(r => (int?)r.Survived)}");
    var path = Path.Combine(Path.GetTempPath(), "soak-save.json");
    save.Save(path);
    var back = SaveData.Load(path);
    Console.WriteLine($"save round-trip: {back.Fighters.Count} fighters, {back.Reigns.Count} reigns, {new FileInfo(path).Length / 1024} KB");
}

static void Show(string dir, string modeName, int count, int seed)
{
    // Stills from a dressed-up game with terrain, gear, a dog, critters and the leaderboard.
    Directory.CreateDirectory(dir);
    var save = new SaveData();
    var settings = new Settings
    {
        Mode = Enum.Parse<GameMode>(modeName), Fighters = int.Parse(Environment.GetEnvironmentVariable("N") ?? "4"), TeamSize = int.Parse(Environment.GetEnvironmentVariable("TEAM") ?? "2"), Terrain = TerrainMode.Generated, Bosses = EventRate.Off, Tournaments = EventRate.Off,
        ShowLeaderboard = true, Companions = true, Critters = true, KingdomsCarryOver = true,
    };
    var g = new Game(float.Parse(Environment.GetEnvironmentVariable("ARENA_W") ?? "900", CultureInfo.InvariantCulture), float.Parse(Environment.GetEnvironmentVariable("ARENA_H") ?? "420", CultureInfo.InvariantCulture), settings, save, seed);
    if (Environment.GetEnvironmentVariable("CLOCK") is { } clock) { var when = DateTime.Parse(clock, CultureInfo.InvariantCulture); g.Clock = () => when; }
    if (Environment.GetEnvironmentVariable("WINDOWS") is { } wins) { settings.Terrain = TerrainMode.Windows; g.SetWindowPlatforms(ParseWindows(wins)); }
    if (Environment.GetEnvironmentVariable("BACKDROP") is { } bd) settings.Backdrop = Enum.Parse<Backdrop>(bd);
    if (Environment.GetEnvironmentVariable("CLASSIC") == "1") settings.ClassicLook = true;
    if (Environment.GetEnvironmentVariable("WEATHER") is { } wx) settings.Weather = Enum.Parse<WeatherSetting>(wx);
    if (Environment.GetEnvironmentVariable("FIREMODE") is { } fm) settings.Fire = Enum.Parse<FireMode>(fm);
    string[] hats = Environment.GetEnvironmentVariable("HATS")?.Split(',') ?? new[] { "viking", "wizard", "tophat", "crown", "pirate", "party", "helmet", "skull" };
    string[] armor = Environment.GetEnvironmentVariable("ARMORS")?.Split(',') ?? new[] { "plate", "leather", "chain", "gold", "", "plate", "chain", "leather" };
    int i = 0;
    foreach (var r in save.Fighters.Values)
    {
        r.Xp = 25 * i * i; r.Wins = 10 - i; r.Losses = i;
        GearCatalog.Award(r, hats[i % hats.Length]);
        if (armor[i % armor.Length] != "") GearCatalog.Award(r, armor[i % armor.Length]);
        GearCatalog.Award(r, i % 2 == 0 ? "cape" : "royal");
        i++;
    }
    var weapons = Environment.GetEnvironmentVariable("WEAPONS")?.Split(',') ?? new[] { "Whip", "Flail", "Fire staff", "Lightning staff", "Bombs", "Throwing axes" };
    if (Environment.GetEnvironmentVariable("STYLES")?.Split(',') is { } styles)
        for (int k = 0; k < g.Fighters.Count; k++) g.Fighters[k].Record.Style = styles[k % styles.Length];
    for (int k = 0; k < g.Fighters.Count; k++)
        g.Fighters[k].Loadout = new Loadout(Armory.Weapons.First(w => w.Name == weapons[(k + seed) % weapons.Length]), null);
    g.GivePet(g.Fighters[0]);
    if (Environment.GetEnvironmentVariable("BOSS") == "1") g.SummonBoss();
    if (Environment.GetEnvironmentVariable("BOSS") == "giant") g.SummonGiant();
    if (Environment.GetEnvironmentVariable("BOSS") == "dragon") g.SummonDragon();
    if (Environment.GetEnvironmentVariable("BOSS") == "robot") g.SummonRobot();
    if (Environment.GetEnvironmentVariable("BOSS") == "aliens") g.StartInvasion();
    if (Environment.GetEnvironmentVariable("EVENT") is { } evs)
        foreach (var ev in evs.Split(',')) Console.WriteLine($"event {ev}: " + (ev.StartsWith("legend:") ? g.SummonLegend(ev[7..]) : Game.EventKinds.First(k => k.Key == ev).Start(g)));
    if (Environment.GetEnvironmentVariable("BOSS") == "zoo") g.InvadeWith(Enum.GetValues<AlienKind>());
    if (Environment.GetEnvironmentVariable("ROBOTS") is { } robots)
        foreach (var idx in robots.Split(',')) g.Fighters[int.Parse(idx)].Record.Robot = true;
    if (Environment.GetEnvironmentVariable("HORSES") is { } horses)
        foreach (var idx in horses.Split(',')) g.GiveHorse(g.Fighters[int.Parse(idx)]);
    if (Environment.GetEnvironmentVariable("DRONES") is { } drones)
        foreach (var idx in drones.Split(',')) g.GiveDrone(g.Fighters[int.Parse(idx)]);
    if (Environment.GetEnvironmentVariable("CHEST") == "1") g.DropChest(g.Width / 2);
    if (Environment.GetEnvironmentVariable("STARTRAID") == "1") { g.StartButtonX = 60; g.StartStartRaid(); }
    if (Environment.GetEnvironmentVariable("HOUSES") is { } houses) save.VillageHouses = new[] { int.Parse(houses), int.Parse(houses) };
    if (Environment.GetEnvironmentVariable("LANDMARKS") is { } lm) { save.Landmarks = new[] { int.Parse(lm), int.Parse(lm) }; save.FortLevels = new[] { 4, 4 }; }
    if (Environment.GetEnvironmentVariable("FORTLEVELS") is { } fl) save.FortLevels = fl.Split(',').Select(int.Parse).ToArray();
    if (Environment.GetEnvironmentVariable("CULTURES") is { } cu) save.Cultures = cu.Split(',').Select(int.Parse).ToArray();
    if (Environment.GetEnvironmentVariable("OCCUPY") is { } oc) { for (float t = 0; t < float.Parse(oc, CultureInfo.InvariantCulture); t += Dt) g.Update(Dt); Console.WriteLine("seize: " + g.AliensSeizeCastle() + " team " + g.OccupiedTeam); }
    if (Environment.GetEnvironmentVariable("SETFIRE") is { } sf) { for (float t = 0; t < 0.5f; t += Dt) g.Update(Dt); foreach (var team in sf.Split(',')) Console.WriteLine($"fire {team}: {g.SetVillageAlight(int.Parse(team))} houses {g.HousesOf(int.Parse(team))} lm {g.LandmarksOf(int.Parse(team))}"); }
    if (Environment.GetEnvironmentVariable("RAID") is { } raid) { for (float t = 0; t < 1; t += Dt) g.Update(Dt); g.StartRaid(int.Parse(raid)); }
    float step = float.Parse(Environment.GetEnvironmentVariable("STEP") ?? "2.5", CultureInfo.InvariantCulture);
    float warm = float.Parse(Environment.GetEnvironmentVariable("WARM") ?? "0", CultureInfo.InvariantCulture);
    for (float t = 0; t < warm; t += Dt) g.Update(Dt);
    if (Environment.GetEnvironmentVariable("CRATE") == "1") g.DropWeapon(g.Width / 2);
    if (Environment.GetEnvironmentVariable("WEAPONS") is { } wl)
    {
        var names = wl.Split(',');
        for (int k = 0; k < g.Fighters.Count && k < names.Length; k++)
            g.Fighters[k].Loadout = new Loadout(Armory.Weapons.First(x => x.Name == names[k]), null);
    }
    for (int n = 0; n < count; n++)
    {
        for (float t = 0; t < step; t += Dt) g.Update(Dt);
        if (Environment.GetEnvironmentVariable("TRACE") == "1") Console.WriteLine($"{g.Time,5:F1} " + string.Join(" | ", g.Fighters.Select(f => $"{f.Shown} x{f.X,4:F0} {f.State,-7}{(f.Binding ? "BIND" : f.KnockedDown ? "DOWN" : f.Weapon.Shape == WeaponShape.Fists ? "FIST" : "")} cm{f.ChargeMode} vx{f.WalkVX + f.KX,4:F0} h{(f.Horse != null ? 1 : 0)}")));
        if (Environment.GetEnvironmentVariable("FIRETRACE") == "1") Console.WriteLine($"{g.Time:F1} occ {g.OccupiedTeam} aliens {g.Fighters.Count(f => f.Alien != null && f.Alive)} houses {g.HousesOf(0)}/{g.HousesOf(1)} lm {g.LandmarksOf(0)}/{g.LandmarksOf(1)} fires " + string.Join(", ", g.Fires.Select(b => $"t{b.Team} lm{b.Landmark} i{b.Index} x{b.X:F0} burn{b.Burn:F1}/{b.Needed:F0} out{b.Out:F1}")) + $" ruins {g.Ruins.Count}");
        if (Environment.GetEnvironmentVariable("CLEAR") == "1") foreach (var f in g.Fighters) f.X = g.Width / 2 + (f.Team == 0 ? -40 : 40) + g.Fighters.IndexOf(f) * 10;
        if (Environment.GetEnvironmentVariable("PNG") == "1") { PngFrame(g, Path.Combine(dir, $"{n:D4}.png")); continue; }
        var cv = new SvgCanvas(1.5f);
        Painter.Draw(g, cv);
        File.WriteAllText(Path.Combine(dir, $"{n:D4}.svg"), cv.Finish(g.Width, g.Height));
    }
    Console.WriteLine(string.Join(" | ", g.Fighters.Select(f => $"{f.Shown} {f.Loadout.Describe} {f.State} y{f.Y:F0}")) + $" animals {g.Animals.Count} platforms {g.Platforms.Count}");
}

/// <summary>Window ledges for the test bench: "left-right@height,..."</summary>
static List<Platform> ParseWindows(string spec) => spec.Split(',').Select(w =>
{
    var lr = w.Split('@'); var x = lr[0].Split('-');
    return new Platform(float.Parse(x[0], CultureInfo.InvariantCulture), float.Parse(x[1], CultureInfo.InvariantCulture), float.Parse(lr[1], CultureInfo.InvariantCulture), Drawn: false, "window");
}).ToList();

/// <summary>Renders one frame with the real Skia renderer over a stand-in desktop (wallpaper, windows, taskbar).</summary>
static void PngFrame(Game g, string path)
{
    const float k = 1.5f;
    int w = (int)(g.Width * k), h = (int)(g.Height * k);
    using var surf = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(w, h, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul));
    var sc = surf.Canvas;
    if (Environment.GetEnvironmentVariable("BG") != "none")
    {
        using var p = new SkiaSharp.SKPaint { IsAntialias = true };
        p.Shader = SkiaSharp.SKShader.CreateLinearGradient(new(0, 0), new(w, h), new[] { new SkiaSharp.SKColor(58, 111, 176), new SkiaSharp.SKColor(143, 182, 220) }, SkiaSharp.SKShaderTileMode.Clamp);
        sc.DrawRect(0, 0, w, h, p);
        p.Shader = null;
        foreach (var pl in g.Platforms.Where(q => q.Label == "window"))
        {
            float top = (g.Ground - pl.Height) * k;
            p.Color = new SkiaSharp.SKColor(245, 247, 250, 240); sc.DrawRect((pl.Left - 2) * k, top, (pl.Width + 4) * k, h - top, p);
            p.Color = new SkiaSharp.SKColor(225, 230, 238); sc.DrawRect((pl.Left - 2) * k, top, (pl.Width + 4) * k, 18 * k, p);
        }
    }
    using var cv = new StickmanBattles.Render.SkiaCanvas { C = sc, Scale = k };
    Painter.Draw(g, cv);
    using var img = surf.Snapshot();
    using var data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
    using var fs = File.Create(path);
    data.SaveTo(fs);
}
