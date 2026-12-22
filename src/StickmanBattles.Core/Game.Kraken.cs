namespace StickmanBattles.Core;

/// <summary>
/// The desktop kraken: giant tentacles rise from behind the taskbar, slam the floor and grab fighters.
/// Each tentacle is a boss of its own; everyone hacks at them together.
/// </summary>
public sealed partial class Game
{
    public bool KrakenOn => Fighters.Any(f => f.IsBoss && f.BossKind == BossKind.Tentacle && f.Alive);
    private float _krakenSince;

    public bool SummonKraken()
    {
        if (!CanSummon || Height < 200) return false;
        int n = Width > 1100 ? 3 : 2;
        Fighter? first = null;
        for (int i = 0; i < n; i++)
        {
            var arm = Armory.Weapons.First(w => w.Shape == WeaponShape.Whip) with { Name = "Tentacle", Damage = 12 };
            var f = NewBoss("Kraken arm", new Rgba(150, 60, 90), new Loadout(arm, null), BossKind.Tentacle, 1.6f, 110 + 22 * Fighters.Count(o => o.Alive));
            f.Record.DisplayName = "Kraken";
            f.X = Width * (i + 1) / (n + 1f) + _rng.Range(-40f, 40f);
            f.Facing = f.X < Width / 2 ? 1 : -1;
            f.SetState(FState.Idle);
            f.LegendTimer = _rng.Range(2f, 3.5f);
            f.WalkPhase = _rng.Range(0f, 6f);
            f.LegendTimer2 = 0;   // rise progress
            Fighters.Add(f);
            first ??= f;
            Dust(f.X, Ground, 2);
        }
        Boss = first;
        _bossSince = _krakenSince = Time;
        AddText("THE KRAKEN!", new Vec2(Width / 2, Ground - 160), 18, new Rgba(150, 60, 90), life: 2.6f);
        Announce("Tentacles rise from behind the taskbar! Hack at them, everyone!", new Rgba(150, 60, 90));
        Emit(SoundKind.Boss, 0.9f, Width / 2);
        ShakeScreen(0.5f);
        ScareAnimals(Width / 2, 2000);
        return true;
    }

    /// <summary>Tentacles stay where they rose. They sway, slam down where someone is standing, or grab and fling them.</summary>
    private void UpdateTentacle(Fighter t, float dt)
    {
        t.StateTime += dt;
        t.WalkPhase += dt;
        t.KX = 0; t.HitStop = 0; t.Ragdoll = null;
        if (t.State == FState.Dead)
        {
            t.DeathTime += dt;
            ReleaseGrab(t, throwIt: false);
            if (t.DeathTime >= RespawnDelay) OnDeathTimeout(t);
            return;
        }
        t.LegendTimer2 = Math.Min(1, t.LegendTimer2 + dt * 0.8f);    // rising
        if (t.State is FState.Hurt or FState.Stunned && t.StateTime > 0.15f) { t.SetState(FState.Idle); }
        if (Time - _krakenSince > 75)
        {
            // it sinks back down
            ReleaseGrab(t, throwIt: false);
            t.LegendTimer2 -= dt * 2;
            if (t.LegendTimer2 <= 0)
            {
                Fighters.Remove(t);
                if (Boss == t) Boss = Fighters.FirstOrDefault(o => o.BossKind == BossKind.Tentacle && o.IsBoss && o.Alive);
                if (!KrakenOn) Announce("The kraken slinks back under the taskbar.", new Rgba(150, 60, 90));
            }
            return;
        }
        if (t.Grabbed is { } g)
        {
            // hold them up high, wriggling, then fling
            var tip = TentacleTip(t);
            g.X = Math.Clamp(tip.X, 12, Width - 12); g.Y = Math.Max(0, Ground - tip.Y - 30); g.FloorY = 0;
            if (!g.Alive || Time > t.GrabUntil) ReleaseGrab(t, throwIt: true);
            return;
        }
        t.LegendTimer -= dt;
        if (t.LegendTimer > 0 || t.LegendTimer2 < 1) return;
        var target = Fighters.Where(o => Enemies(t, o) && o.Targetable && Math.Abs(o.X - t.X) < 190 && o.State != FState.Grabbed)
            .OrderBy(o => Math.Abs(o.X - t.X)).FirstOrDefault();
        if (target == null) { t.LegendTimer = 0.5f; return; }
        t.Facing = target.X >= t.X ? 1 : -1;
        if (Math.Abs(target.X - t.X) < 90 && _rng.NextDouble() < 0.35 && !target.IsBoss && target.MechHp <= 0)
        {
            t.Grabbed = target;
            t.GrabUntil = Time + 1.6f;
            target.SetState(FState.Grabbed);
            target.ClimbTop = -1; target.Climbing = false;
            target.Airborne = false;
            t.StateTime = 0;
            AddText("GRABBED!", new Vec2(target.X, Ground - target.Y - 90), 11, new Rgba(150, 60, 90));
            Say(target, "Put me DOWN!", 0.8f);
            t.LegendTimer = _rng.Range(3.5f, 5f);
            return;
        }
        // slam: rear up, then crash down on where they're standing
        t.SlamX = target.X;
        t.SetState(FState.Windup, 0.7f);
        t.Attack = AttackKind.Heavy;
        t.LegendTimer = _rng.Range(2.5f, 4f);
    }

    /// <summary>Called when a tentacle's slam windup ends.</summary>
    private void TentacleSlam(Fighter t)
    {
        float x = t.SlamX;
        Dust(x, Ground, 2.5f);
        ShakeScreen(0.35f);
        Emit(SoundKind.HeavyHit, 0.8f, x);
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(t, o) || !o.Targetable || Math.Abs(o.X - x) > 40 || o.Y > 80) continue;
            var spec = new AttackSpec(0, 0, 0, 14, 300, 0, 0.45f, false, true, 0.3f);
            Resolve(t, o, spec, isProjectile: false, o.X >= x ? 1 : -1);
        }
        t.SetState(FState.Recover, 0.6f);
    }

    private void ReleaseGrab(Fighter t, bool throwIt)
    {
        if (t.Grabbed is not { } g) return;
        t.Grabbed = null;
        if (!g.Alive || g.State != FState.Grabbed) return;
        g.SetState(FState.Thrown);
        g.Airborne = true;
        g.FallStartY = g.Y;
        g.VY = throwIt ? 380 : 0;
        g.JumpVX = g.ThrowVX = throwIt ? (g.X < Width / 2 ? 1 : -1) * 320 : 0;
        if (throwIt)
        {
            g.Hp -= 8;
            g.LastHitBy = t;
            AddText("FLUNG!", new Vec2(g.X, Ground - g.Y - 60), 11, new Rgba(150, 60, 90));
            Emit(SoundKind.Throw, 0.6f, g.X);
            if (g.Hp <= 0) KnockOutFighter(g, t);
        }
    }

    /// <summary>The tentacle's tip in screen coordinates (for drawing and grabbing).</summary>
    public Vec2 TentacleTip(Fighter t)
    {
        float rise = MathUtil.Clamp01(t.LegendTimer2);
        float len = 190 * t.Size / 1.6f * rise;
        float sway = MathF.Sin(t.WalkPhase * 1.3f) * 0.35f;
        float bend = t.State == FState.Windup ? -0.25f * t.Facing : t.State == FState.Recover ? 0.9f * t.Facing * (1 - MathUtil.Clamp01(t.StateTime / 0.6f)) + 0.2f * t.Facing : sway;
        if (t.Grabbed != null) bend = 0.15f * t.Facing;
        if (t.State == FState.Recover) return new Vec2(t.SlamX, Ground - 10);
        return new Vec2(t.X + MathF.Sin(bend) * len, Ground - MathF.Cos(bend) * len);
    }
}
