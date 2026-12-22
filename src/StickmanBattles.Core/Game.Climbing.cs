namespace StickmanBattles.Core;

/// <summary>
/// Climbing: window tops are usually far too high to jump to, so fighters scale the side of the window hand
/// over hand. A climber can't fight back and falls off if hit. Now and then a fighter decides to perch up
/// high (high ground hits harder, and it can plunge down on whoever follows).
/// </summary>
public sealed partial class Game
{
    public const float ClimbSpeed = 150f;
    /// <summary>Climbs started and perches reached (for the test bench).</summary>
    public int Climbs, Perches;

    /// <summary>Walks to the takeoff spot and jumps up to n, or walks to its side and starts climbing.</summary>
    private bool GoUp(Fighter f, Platform cur, Platform n)
    {
        if (n.Height - cur.Height <= Navigator.MaxJumpUp)
        {
            float landX = Math.Clamp(f.X, n.Left + 14, n.Right - 14);
            if (n.Width < 30) landX = n.Center;
            float takeoff = Math.Clamp(landX, Math.Max(cur.Left + 4, 12), Math.Min(cur.Right - 4, Width - 12));
            if (Math.Abs(f.X - takeoff) > 8) { f.WalkVX = Math.Sign(takeoff - f.X) * f.WalkSpeed * 1.1f; f.Facing = Math.Sign(f.WalkVX); return false; }
            Jump(f, landX, n.Height);
            return true;
        }
        if (Navigator.ClimbX(cur, n, f.X) is not { } cx || cx < 10 || cx > Width - 10) return false;
        if (Math.Abs(f.X - cx) > 5) { f.WalkVX = Math.Sign(cx - f.X) * f.WalkSpeed * 1.1f; f.Facing = Math.Sign(f.WalkVX); return false; }
        f.X = f.ClimbX = cx;
        f.ClimbTop = n.Height;
        f.ClimbLandX = cx < n.Left ? n.Left + 12 : n.Right - 12;
        f.Facing = cx < n.Left ? 1 : -1;
        f.Climbing = true;
        f.WalkVX = 0;
        Climbs++;
        if (_rng.NextDouble() < 0.5) Say(f, _rng.NextDouble() < 0.5 ? "Up we go!" : "Hup!");
        return true;
    }

    /// <summary>One step of a climb. Returns true while still on the wall.</summary>
    private bool Climb(Fighter f, float dt)
    {
        // the window was closed, moved or minimised under them
        bool gone = !Platforms.Any(p => Math.Abs(p.Height - f.ClimbTop) < 3 && p.Covers(f.ClimbLandX, 6));
        if (gone || !f.Alive || f.State is FState.Hurt or FState.Stunned or FState.Thrown or FState.Grabbed or FState.Dead || f.Airborne)
        {
            // knocked off the wall
            f.ClimbTop = -1; f.Climbing = false;
            if (!f.Airborne && f.Alive) { f.Airborne = true; f.VY = 0; f.JumpVX = 0; f.FallStartY = f.Y; }
            return false;
        }
        f.X = f.ClimbX; f.WalkVX = 0; f.KX = 0; f.HopY = 0;
        // tall windows get scrambled up faster, so a climb never takes more than about three seconds
        float speed = Math.Max(ClimbSpeed, (f.ClimbTop - f.FloorY) / 3f);
        f.Y += speed * f.Size * dt * (f.Stamina < 20 ? 0.6f : 1f);
        if (f.Y < f.ClimbTop) return true;
        f.X = f.ClimbLandX;
        f.Y = f.FloorY = f.ClimbTop;
        f.ClimbTop = -1; f.Climbing = false;
        Dust(f);
        return true;
    }

    /// <summary>Now and then a melee fighter heads for a high window ledge nearby. Returns true while it is on its way.</summary>
    private bool PerchStep(Fighter f, Fighter? t)
    {
        if (f.Perch is { } goal)
        {
            int ci = PlatformIndex(f.X, f.FloorY);
            var cur = Platforms[ci];
            bool there = Math.Abs(cur.Height - goal.Height) < 2 && cur.Covers(f.X) && goal.Covers(f.X, 2);
            // give up if it's gone, or someone is about to hit us
            if (there || !Platforms.Contains(goal) || Time > f.PerchGiveUp || (t != null && Context(f, t).threat is 1 or 3))
            {
                if (there) Perches++;
                if (there && t != null) Say(f, _rng.NextDouble() < 0.5 ? "Come up here and fight!" : "King of the castle!");
                f.Perch = null;
                return false;
            }
            int next = Navigator.NextHop(Platforms, ci, Platforms.IndexOf(goal));
            if (next < 0) { f.Perch = null; return false; }
            var n = Platforms[next];
            if (n.Height > cur.Height + 5) GoUp(f, cur, n);
            else { f.Perch = null; return false; }
            return true;
        }
        if (f.PerchCooldown > 0 || t == null || f.IsBoss || f.Horse != null || f.Weapon.Ranged || Platforms.Count <= 1) return false;
        f.PerchCooldown = _rng.Range(20f, 45f);
        if (_rng.NextDouble() > (TraitOf(f) is Trait.Showoff or Trait.Reckless or Trait.Brave ? 0.65 : 0.45)) return false;
        int c = PlatformIndex(f.X, f.FloorY);
        Platform? best = null;
        foreach (var p in Platforms)
        {
            if (p.Label != "window" || p.Height < Platforms[c].Height + 60 || p.Covers(t.X, 30)) continue;
            // big desktop windows are wide: measure to the nearest corner we could climb, not the middle
            float near = Math.Min(Math.Abs(p.Left - f.X), Math.Abs(p.Right - f.X));
            if (f.X > p.Left && f.X < p.Right) near = 0;
            if (near > 500 || Navigator.NextHop(Platforms, c, Platforms.IndexOf(p)) < 0) continue;
            if (best == null || p.Height < best.Height) best = p;
        }
        if (best == null) return false;
        f.Perch = best;
        f.PerchGiveUp = Time + 14;
        return true;
    }
}
