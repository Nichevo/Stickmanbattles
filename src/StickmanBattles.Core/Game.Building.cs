namespace StickmanBattles.Core;

/// <summary>A wooden barricade a team builds in front of its fort. Enemies have to jump it or break it.</summary>
public sealed class Barricade
{
    public int Team;
    public float X;
    public float Hp, Build;    // Build goes 0..1 while it's being put up
    public float Flash;
    public const float MaxHp = 60, Height = 30, HalfWidth = 7;
    public bool Standing => Build >= 1 && Hp > 0;
}

/// <summary>A ladder someone built up to a ledge that is too high to jump to.</summary>
public sealed class Ladder
{
    public float X, Bottom, Top;
    public float Life = 60;
    public float Build;        // 0..1
}

/// <summary>Destructible terrain: bombs blast holes in ledges, teams build walls, and fighters build ladders.</summary>
public sealed partial class Game
{
    public List<Barricade> Barricades { get; } = new();
    public List<Ladder> Ladders { get; } = new();
    /// <summary>Damaged ledges: what each looked like whole, the pieces left of it (maybe none), and when it's patched up.</summary>
    private readonly List<(Platform Original, List<Platform> Pieces, float RepairAt)> _holes = new();

    // ------------------------------------------------------------------ holes

    /// <summary>A blast near a generated ledge knocks a chunk out of it. It's patched up after a while.</summary>
    private void BlastTerrain(Vec2 at)
    {
        if (!Settings.Building) return;
        for (int i = 0; i < _generated.Count; i++)
        {
            var p = _generated[i];
            float y = Ground - p.Height;
            if (Math.Abs(at.Y - y) > 28 || at.X < p.Left - 10 || at.X > p.Right + 10) continue;
            float r = 22;
            var pieces = new List<Platform>();
            if (at.X - r - p.Left >= 40) pieces.Add(p with { Right = at.X - r, Label = "cutR" });
            if (p.Right - (at.X + r) >= 40) pieces.Add(p with { Left = at.X + r, Label = "cutL" });
            _generated.RemoveAt(i);
            _generated.InsertRange(i, pieces);
            // a second hole in the same ledge: keep track of the pieces that weren't hit this time too
            int hole = _holes.FindIndex(h => h.Pieces.Contains(p));
            var orig = p;
            if (hole >= 0)
            {
                orig = _holes[hole].Original;
                pieces.AddRange(_holes[hole].Pieces.Where(o => o != p));
                _holes.RemoveAt(hole);
            }
            _holes.Add((orig, pieces, Time + 45));
            for (int k = 0; k < 14; k++)
                Particles.Add(new Particle
                {
                    Pos = new Vec2(at.X + _rng.Range(-r, r), y + 2), Vel = new Vec2(_rng.Range(-120f, 120f), _rng.Range(-160f, 20f)),
                    Life = 1, MaxLife = 1, Size = _rng.Range(1.5f, 3.5f), Color = new Rgba(125, 98, 70, 230), Gravity = true,
                });
            RebuildPlatforms();
            return;
        }
    }

    private void RepairTerrain()
    {
        for (int i = _holes.Count - 1; i >= 0; i--)
        {
            var (orig, pieces, at) = _holes[i];
            if (Time < at) continue;
            _generated.RemoveAll(pieces.Contains);
            _generated.Add(orig);
            _holes.RemoveAt(i);
            RebuildPlatforms();
        }
    }

    // ------------------------------------------------------------------ barricades

    private void UpdateBuilding(float dt)
    {
        RepairTerrain();
        foreach (var l in Ladders) { l.Life -= dt; }
        Ladders.RemoveAll(l => l.Life <= 0 || !Platforms.Any(p => Math.Abs(p.Height - l.Top) < 3 && p.Covers(l.X, 10)));

        if (!Settings.Building || !FortsOn) { Barricades.Clear(); return; }
        foreach (var fort in Forts)
        {
            var wall = Barricades.FirstOrDefault(b => b.Team == fort.Team);
            int dir = fort.Team == 0 ? 1 : -1;
            float x = fort.X + dir * (fort.Width / 2 + 80);
            if (wall == null)
            {
                if (fort.Level < 2) continue;
                wall = new Barricade { Team = fort.Team, X = x };
                Barricades.Add(wall);
            }
            wall.X = x;
            wall.Flash -= dt;
            if (wall.Hp <= 0 && wall.Build >= 1) { wall.Build = 0; continue; } // knocked down: start again
            // Someone from the team, with nobody hostile close by, puts it up (or patches it).
            var builder = Fighters.FirstOrDefault(f => f.Team == fort.Team && f.Alive && !f.IsBoss && f.FloorY < 5 && Math.Abs(f.X - x) < 70
                && f.State == FState.Idle && !Fighters.Any(o => o.Targetable && Enemies(f, o) && Math.Abs(o.X - f.X) < 160));
            if (builder == null) continue;
            if (wall.Build < 1)
            {
                wall.Build = Math.Min(1, wall.Build + dt / 6);
                wall.Hp = Barricade.MaxHp * wall.Build;
                if (_rng.NextDouble() < dt * 3) { Emit(SoundKind.Block, 0.12f, x); Sparks(new Vec2(x, Ground - 14), new Rgba(150, 110, 70), 2, 0.5f); }
                if (wall.Build >= 1) Announce($"The {TeamName(fort.Team).ToLowerInvariant()} team puts up a barricade.", TeamColors[fort.Team], important: false);
            }
            else wall.Hp = Math.Min(Barricade.MaxHp, wall.Hp + dt * 2);
        }
    }

    /// <summary>Enemies can't walk through a standing barricade: they stop and then jump it.</summary>
    private void BlockByBarricades(Fighter f, float oldX)
    {
        if (Barricades.Count == 0 || f.Airborne || f.FloorY > 5 || f.State is FState.Leap or FState.Dead or FState.Entering) return;
        foreach (var b in Barricades)
        {
            if (!b.Standing || b.Team == f.Team || f.IsBoss) continue;
            float lo = b.X - Barricade.HalfWidth - 8, hi = b.X + Barricade.HalfWidth + 8;
            if (oldX <= lo && f.X > lo) { f.X = lo; Blocked(f, b, 1); }
            else if (oldX >= hi && f.X < hi) { f.X = hi; Blocked(f, b, -1); }
        }
    }

    private void Blocked(Fighter f, Barricade b, int dir)
    {
        f.KX = 0;
        if (f.LeapCooldown > 0 || f.State != FState.Idle) return;
        f.LeapCooldown = 1.5f;
        Jump(f, b.X + dir * 40, 0);
    }

    private void MeleeHitBarricades(Fighter f, AttackSpec spec)
    {
        foreach (var b in Barricades)
        {
            if (!b.Standing || b.Team == f.Team || f.FloorY > 10) continue;
            float dx = b.X - f.X;
            if (Math.Abs(dx) > spec.Reach + Barricade.HalfWidth || (Math.Abs(dx) > 8 && Math.Sign(dx) != f.Facing)) continue;
            b.Hp -= spec.Damage;
            b.Flash = 0.12f;
            Sparks(new Vec2(b.X, Ground - 16), new Rgba(150, 110, 70), 4);
            f.HitLanded = true;
            if (b.Hp <= 0)
            {
                Dust(b.X, Ground, 1.5f);
                Emit(SoundKind.HeavyHit, 0.4f, b.X);
                Announce($"{f.Shown} smashes through the barricade!", f.Color, important: false);
            }
        }
    }

    // ------------------------------------------------------------------ ladders

    /// <summary>
    /// The target is on a ledge too high to jump to. Use a ladder up to it, or build one.
    /// Returns true if it is handling movement.
    /// </summary>
    private bool TryLadder(Fighter f, Platform from, Platform to)
    {
        if (!Settings.Building || to.Height <= from.Height + Navigator.MaxJumpUp) return false;
        float lo = Math.Max(from.Left + 10, to.Left + 8), hi = Math.Min(from.Right - 10, to.Right - 8);
        if (lo > hi) return false; // the ledge isn't above where we are
        var ladder = Ladders.FirstOrDefault(l => Math.Abs(l.Bottom - from.Height) < 3 && Math.Abs(l.Top - to.Height) < 3);
        if (ladder == null)
        {
            float x = f.X < (to.Left + to.Right) / 2 ? lo : hi;
            ladder = new Ladder { X = x, Bottom = from.Height, Top = to.Height };
            Ladders.Add(ladder);
        }
        if (Math.Abs(f.X - ladder.X) > 6) { f.WalkVX = Math.Sign(ladder.X - f.X) * f.WalkSpeed; f.Facing = Math.Sign(f.WalkVX); return true; }
        if (ladder.Build < 1)
        {
            // Hammering it together.
            ladder.Build = Math.Min(1, ladder.Build + 1 / (60f * 2.5f)); // about two and a half seconds of work
            f.HopY = MathF.Abs(MathF.Sin(Time * 14)) * 2;
            if (_rng.NextDouble() < 0.08) Emit(SoundKind.Block, 0.1f, f.X);
            if (ladder.Build >= 1) AddText("ladder!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 8, f.Color);
            return true;
        }
        ladder.Life = Math.Max(ladder.Life, 30);
        Jump(f, ladder.X, to.Height);
        f.Climbing = true;
        return true;
    }
}
