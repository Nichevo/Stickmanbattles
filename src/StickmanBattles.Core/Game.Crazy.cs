namespace StickmanBattles.Core;

/// <summary>A knockout worth seeing again: the last couple of seconds of everyone's poses.</summary>
public sealed class ReplayClip
{
    public required List<ReplayFrame> Frames;
    public Vec2 Focus;
    public string Caption = "";
    public float Started;
    public float Score;
}

public sealed class ReplayFrame
{
    public float T;
    public List<(Vec2[] Pts, Rgba Color, float Size, bool Hit)> Bodies = new();
}

/// <summary>
/// v5 crazy ideas: the tentacle driver, instant replays, shaking the windows fighters stand on,
/// boss wars and clan crests.
/// </summary>
public sealed partial class Game
{
    private void UpdateTentacleFull(Fighter t, float dt)
    {
        UpdateTentacle(t, dt);
        if (t.State == FState.Windup && t.StateTime >= t.StateDur) TentacleSlam(t);
        else if (t.State == FState.Recover && t.StateTime >= t.StateDur) t.SetState(FState.Idle);
    }

    // ------------------------------------------------------------------ instant replay

    private readonly Queue<ReplayFrame> _replayBuf = new();
    private float _replayTick;
    public ReplayClip? Replay { get; private set; }
    private float _bestKoScore, _bestKoAt = -999;
    public const float ReplayLength = 2.4f, ReplaySpeed = 0.4f;

    /// <summary>Remember the last couple of seconds of poses (12 points per fighter, 20 times a second).</summary>
    private void RecordReplay(float dt)
    {
        if (!Settings.InstantReplay) return;
        _replayTick -= dt;
        if (_replayTick > 0) return;
        _replayTick = 0.05f;
        var fr = new ReplayFrame { T = Time };
        foreach (var f in Fighters)
        {
            if (f.State == FState.Entering || f.IsBoss && f.BossKind is BossKind.Dragon or BossKind.Tank or BossKind.Tentacle) continue;
            if (f.Legend?.Key == "hydra" || f.Burrowed || f.FrogUntil > Time) continue;
            var s = f.State == FState.Dead && f.Ragdoll != null ? f.Ragdoll.Pose() : Painter.ComputeSkeleton(this, f);
            var pts = new Vec2[Skeleton.Count];
            for (int i = 0; i < Skeleton.Count; i++) pts[i] = s[i];
            fr.Bodies.Add((pts, f.Color, f.Size, f.State is FState.Hurt or FState.Stunned));
        }
        _replayBuf.Enqueue(fr);
        while (_replayBuf.Count > 0 && Time - _replayBuf.Peek().T > ReplayLength) _replayBuf.Dequeue();
        if (Replay != null && Time - Replay.Started > ReplayLength / ReplaySpeed + 0.6f) Replay = null;
    }

    /// <summary>A knockout just happened. If it's the best in ten minutes, play it back in a corner, slowly.</summary>
    private void MaybeReplay(Fighter loser, Fighter? winner, float lastHit)
    {
        if (!Settings.InstantReplay || Replay != null || _replayBuf.Count < 10) return;
        if (loser.IsBoss && loser.BossKind is BossKind.Dragon or BossKind.Tank or BossKind.Tentacle || loser.Legend?.Key == "hydra") return;   // no skeleton to replay
        float score = lastHit + (loser.IsBoss ? 40 : 0) + (loser.Legend != null ? 30 : 0) + (winner?.Streak ?? 0) * 2 + (Math.Abs(loser.KX) > 300 ? 10 : 0);
        if (Time - _bestKoAt > 600) _bestKoScore = 0;
        if (score < Math.Max(25, _bestKoScore)) return;
        _bestKoScore = score; _bestKoAt = Time;
        Replay = new ReplayClip
        {
            Frames = _replayBuf.ToList(), Focus = new Vec2(winner != null && Math.Abs(winner.X - loser.X) < 220 ? (winner.X + loser.X) / 2 : loser.X, Ground - loser.Y - 40), Started = Time, Score = score,
            Caption = winner != null ? $"REPLAY: {winner.Shown} KOs {loser.Shown}" : $"REPLAY: {loser.Shown} goes down",
        };
    }

    // ------------------------------------------------------------------ shaking the windows

    private float _windowsAt;

    /// <summary>A window moved: fighters on it ride along, wobble, or get flung off if it was yanked.</summary>
    private void CarryOnWindows(List<Platform> old, List<Platform> now)
    {
        float dt = Time - _windowsAt;
        if (dt <= 0) dt = 1;   // paused, or the first look: they just ride along
        dt = Math.Max(0.016f, dt);
        _windowsAt = Time;
        foreach (var o in old)
        {
            var riders = Fighters.Where(f => f.Alive && !f.Airborne && Math.Abs(f.FloorY - o.Height) < 2 && o.Covers(f.X) && f.State != FState.Grabbed).ToList();
            if (riders.Count == 0) continue;
            var n = now.Where(p => Math.Abs(p.Width - o.Width) < 6).OrderBy(p => Math.Abs(p.Left - o.Left) + Math.Abs(p.Height - o.Height)).FirstOrDefault();
            if (n == null) continue;
            float dx = n.Left - o.Left, dh = n.Height - o.Height;
            if (Math.Abs(dx) + Math.Abs(dh) < 0.5f || Math.Abs(dx) + Math.Abs(dh) > 400) continue;
            float vx = dx / dt, vy = dh / dt;
            foreach (var f in riders)
            {
                if (Math.Abs(vx) + Math.Abs(vy) > 1100)
                {
                    // Flung!
                    f.SetState(FState.Thrown);
                    f.Airborne = true;
                    f.FallStartY = f.Y = n.Height;
                    f.VY = Math.Clamp(vy * 0.5f, 120, 700);
                    f.JumpVX = f.ThrowVX = Math.Clamp(vx * 0.6f, -700, 700);
                    AddText("WHOA!", new Vec2(f.X, Ground - f.Y - f.Height - 10), 11, f.Color, life: 1);
                    continue;
                }
                f.X = Math.Clamp(f.X + dx, 12, Width - 12);
                f.Y = f.FloorY = n.Height;
                if (Math.Abs(vx) + Math.Abs(vy) > 300 && f.State is FState.Idle or FState.Block && _rng.NextDouble() < 0.5)
                {
                    f.SetState(FState.Stunned, 0.35f);
                    if (_rng.NextDouble() < 0.4) AddText("whoa!", new Vec2(f.X, Ground - f.Y - f.Height - 10), 9, f.Color, life: 0.8f);
                }
            }
        }
    }

    // ------------------------------------------------------------------ boss wars

    public bool BossWar => _bossWarOther is { Alive: true } && Boss is { Alive: true };
    private Fighter? _bossWarOther;

    /// <summary>Two bosses at once, from opposite sides. In team games each team sides with one of them.</summary>
    public bool StartBossWar()
    {
        if (!CanSummon) return false;
        var kinds = new List<Func<bool>> { SummonGiant, SummonRobot, SummonDragon };
        if (Settings.Eras) kinds.Add(SummonTank);
        if (Settings.Legends) kinds.Add(SummonBeast);
        if (!Settings.SciFi) kinds.Remove(SummonRobot);
        var order = kinds.OrderBy(_ => _rng.Next()).ToList();
        Fighter? first = null;
        foreach (var k in order)
        {
            if (first == null)
            {
                if (!k()) continue;
                first = Boss;
                Boss = null;    // let the second one in
                continue;
            }
            if (!k()) continue;
            var second = Boss!;
            _bossWarOther = first;
            first.BossSide = 0; second.BossSide = 1;
            if (first.State == FState.Entering || first.BossKind == BossKind.Dragon) { first.X = -60; first.Facing = 1; }
            if (second.State == FState.Entering || second.BossKind == BossKind.Dragon) { second.X = Width + 60; second.Facing = -1; }
            AddText("BOSS WAR!", new Vec2(Width / 2, Ground - 190), 20, new Rgba(200, 30, 30), life: 3f);
            Announce(Mode == GameMode.Teams ? $"BOSS WAR! {first.Shown} fights for the red team, {second.Shown} for the blue!"
                : $"BOSS WAR! {first.Shown} against {second.Shown}, and everyone's caught in the middle!", new Rgba(200, 30, 30));
            return true;
        }
        if (first != null) { Boss = first; return true; }   // only one turned up: an ordinary boss fight
        return false;
    }

    /// <summary>One of the two is beaten or has left: whoever's left is an ordinary boss (everyone against it, and it gets bored in time).</summary>
    private void SettleBossWar()
    {
        if (_bossWarOther is not { } other || BossWar) return;
        if (Boss is { Alive: false }) return;   // still falling over
        if (other.Alive && Fighters.Contains(other)) { if (Boss == null) Boss = other; }
        _bossWarOther = null;
        foreach (var f in Fighters) f.BossSide = -1;
    }

    /// <summary>Who fights whom while a boss war is on. Null when there's no special rule.</summary>
    private bool? BossWarEnemies(Fighter a, Fighter b)
    {
        if (a.BossSide < 0 && b.BossSide < 0) return null;
        if (!(_bossWarOther is { Alive: true })) return null;
        if (a.BossSide >= 0 && b.BossSide >= 0) return a.BossSide != b.BossSide;
        var boss = a.BossSide >= 0 ? a : b;
        var other = boss == a ? b : a;
        if (other.IsBoss) return null;
        if (Mode == GameMode.Teams && Tournament == null && other.Team is 0 or 1) return other.Team != boss.BossSide;
        return true;
    }

    // ------------------------------------------------------------------ clan crests

    /// <summary>A family's crest, worked out from its name; it grows fancier with every generation.</summary>
    public static Crest CrestOf(FighterRecord r, Rgba color)
    {
        string fam = string.IsNullOrWhiteSpace(r.Family) ? r.Shown : r.Family;
        int h = 7;
        foreach (char ch in fam) h = h * 31 + ch;
        uint u = (uint)h;
        return new Crest((CrestDivision)(u % 5), (CrestCharge)((u / 5) % 6), color, r.AccentColor ?? ((u / 30) % 2 == 0 ? new Rgba(240, 190, 20) : new Rgba(235, 235, 240)), Math.Max(1, r.Generation));
    }
}

public enum CrestDivision { Plain, PerPale, PerFess, PerBend, Quarterly }
public enum CrestCharge { Star, Cross, Chevron, Roundel, Crown, Sword }
public readonly record struct Crest(CrestDivision Division, CrestCharge Charge, Rgba Main, Rgba Second, int Generation);
