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
    case "trace": { var g = new Game(1600,200,2,new SaveData(),42); g.Fighters[0].Loadout = new Loadout(Armory.Weapons[1], null); g.Fighters[1].Loadout = new Loadout(Armory.Weapons[7], null); for (int i=0;i<2400 && g.Save.Rounds==0;i++){ g.Update(Dt); if(i%10==0) Console.WriteLine(string.Join(" | ", g.Fighters.Select(f=>$"{f.Name} {f.Weapon.Name} hp{f.Hp:F0} x{f.X:F0} {f.State} {f.CurrentAction} {f.Attack} L{f.Loaded} tgt={(f.Target?.Name)}"))); } break; }
    case "matrix": Matrix(args.Length > 1 ? int.Parse(args[1]) : 30); break;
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

static void Matrix(int duels)
{
    var ws = Armory.Weapons;
    Console.Write("row vs col win%  ");
    foreach (var w in ws) Console.Write($"{w.Name[..Math.Min(5, w.Name.Length)],6}");
    Console.WriteLine("   avg   len");
    for (int i = 0; i < ws.Count; i++)
    {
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
