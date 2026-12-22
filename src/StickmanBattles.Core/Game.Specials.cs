namespace StickmanBattles.Core;

/// <summary>
/// v5 enchanted weapons and era guns: frost, chain lightning, roots, blinding sun, shadow steps, meteors,
/// plus muzzle flashes and shell casings.
/// </summary>
public sealed partial class Game
{
    public const float FreezeTime = 1.1f, RootTime = 0.9f, ChainRange = 130f;

    private void ApplySpecial(Fighter att, Fighter o, WeaponSpecial sp, float dmg)
    {
        if (!o.Alive) return;
        var at = new Vec2(o.X, Ground - o.Y - 45 * o.Size);
        switch (sp)
        {
            case WeaponSpecial.Frost:
                if (o.IsBoss) { o.ChillUntil = Time + 2; o.Chill = Math.Min(2, o.Chill + 1); break; }
                o.Chill++;
                o.ChillUntil = Time + 3f;
                Sparks(at, new Rgba(170, 220, 255), 6, 0.6f);
                if (o.Chill >= 3)
                {
                    o.Chill = 0;
                    o.FrozenUntil = Time + FreezeTime;
                    o.SetState(FState.Stunned, FreezeTime);
                    o.PendingBlock = 0;
                    AddText("frozen!", at + new Vec2(0, -50), 11, new Rgba(90, 160, 230));
                    Emit(SoundKind.Block, 0.5f, o.X);
                }
                break;
            case WeaponSpecial.Chain:
                var next = Fighters.Where(e => e != o && Enemies(att, e) && e.Targetable && Math.Abs(e.X - o.X) < ChainRange && Math.Abs(e.Y - o.Y) < 80)
                    .OrderBy(e => Math.Abs(e.X - o.X)).FirstOrDefault();
                if (next == null) break;
                var to = new Vec2(next.X, Ground - next.Y - 45 * next.Size);
                for (int i = 1; i < 8; i++)
                {
                    var p = at + (to - at) * (i / 8f) + new Vec2(0, _rng.Range(-8f, 8f));
                    Sparks(p, new Rgba(170, 210, 255), 2, 0.4f);
                }
                float d = dmg * 0.4f * (1 - next.ArmorValue);
                next.Hp -= d;
                next.LastHitBy = att;
                if (next.State is FState.Idle or FState.Block) next.SetState(FState.Hurt, 0.2f);
                DamageText(d, to + new Vec2(0, -30));
                Emit(SoundKind.Zap, 0.5f, next.X);
                if (next.Hp <= 0) KnockOutFighter(next, att);
                break;
            case WeaponSpecial.Root:
                if (o.Horse != null || o.IsBoss) break;
                o.RootedUntil = Time + RootTime;
                AddText("rooted", at + new Vec2(0, -50), 9, new Rgba(60, 140, 50));
                break;
            case WeaponSpecial.Blind:
                o.BlindUntil = Time + 2.5f;
                AddText("blinded!", at + new Vec2(0, -50), 10, new Rgba(230, 180, 30));
                SunBurst(at, att, hitOne: false);
                break;
        }
    }

    /// <summary>A flash of sunlight: everyone nearby on the other side can't see straight for a moment.</summary>
    private void SunBurst(Vec2 at, Fighter owner, bool hitOne = true)
    {
        for (int i = 0; i < 18; i++)
        {
            float life = _rng.Range(0.25f, 0.5f);
            Particles.Add(new Particle
            {
                Pos = at, Vel = Vec2.Polar(_rng.Range(0, MathF.Tau), _rng.Range(80f, 220f)),
                Life = life, MaxLife = life, Size = _rng.Range(2f, 3.5f), Color = new Rgba(255, 235, 140, 240),
            });
        }
        if (!hitOne) return;
        foreach (var o in Fighters)
            if (Enemies(owner, o) && o.Targetable && Math.Abs(o.X - at.X) < 70 && Math.Abs(Ground - o.Y - at.Y) < 90)
                o.BlindUntil = Math.Max(o.BlindUntil, Time + 1.5f);
    }

    /// <summary>Chill wears off; roots hold; the frozen stay frozen. Sets the walking slowdown.</summary>
    private void UpdateAilments(Fighter f, float dt)
    {
        if (f.Chill > 0 && f.ChillUntil < Time) f.Chill = 0;
        if (f.Stone && f.FrozenUntil < Time) f.Stone = false;
        f.SlowMul = f.RootedUntil > Time ? 0.05f : 1f - 0.15f * f.Chill;
        if (f.FrozenUntil > Time && f.State != FState.Stunned && f.Alive) f.SetState(FState.Stunned, f.FrozenUntil - Time);
        if (f.RootedUntil > Time && _rng.NextDouble() < dt * 10)
            Sparks(new Vec2(f.X + _rng.Range(-8f, 8f), Ground - f.FloorY - 3), new Rgba(70, 150, 50), 1, 0.2f);
    }

    /// <summary>Shadow daggers: melt into the dark and step out behind them.</summary>
    private bool ShadowStep(Fighter f, Fighter t)
    {
        if (f.Weapon.Special != WeaponSpecial.Shadow || !Settings.Magic || f.LeapCooldown > 0 || f.Horse != null) return false;
        float d = Math.Abs(t.X - f.X);
        if (d < 70 || d > 240 || Math.Abs(t.Y - f.Y) > 8 || t.Airborne || f.Airborne) return false;
        f.LeapCooldown = 4f;
        if (_rng.NextDouble() > 0.4) return false;
        int side = Math.Sign(t.X - f.X);
        float x = Math.Clamp(t.X + side * 30 * t.Size, 12, Width - 12);
        ShadowPuff(f);
        f.X = x;
        f.Facing = -side;
        ShadowPuff(f);
        Say(f, "Behind you.", 0.3f);
        StartAttack(f, AttackKind.Normal, 0.6f);
        return true;
    }

    private void ShadowPuff(Fighter f)
    {
        for (int i = 0; i < 12; i++)
        {
            float life = _rng.Range(0.3f, 0.6f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(f.X + _rng.Range(-10f, 10f), Ground - f.Y - _rng.Range(5f, 70f) * f.Size), Vel = new Vec2(_rng.Range(-30f, 30f), _rng.Range(-40f, -10f)),
                Life = life, MaxLife = life, Size = _rng.Range(3f, 5f), Color = new Rgba(40, 20, 60, 170),
            });
        }
    }

    private void CallMeteor(Fighter f, Fighter t, bool power)
    {
        float tvx = t.WalkVX + t.KX * 0.3f;
        float x = Math.Clamp(t.X + tvx * (0.8f + 0.3f * f.Skill) + _rng.Range(-20f, 20f), 10, Width - 10);
        Strikes.Add(new Strike
        {
            X = x, FloorY = t.Airborne ? SupportAt(x, t.Y) : t.FloorY, Timer = 0.9f, BoltTime = 0.5f,
            Damage = f.Weapon.Damage * (power ? 1.3f : 1f), Owner = f, Meteor = true,
        });
        Emit(SoundKind.Fire, 0.4f, f.X);
    }

    private void MeteorImpact(Strike s)
    {
        var at = new Vec2(s.X, Ground - s.FloorY - 4);
        Explosion(at);
        FlameAt(at, 10);
        BlastTerrain(at);
        ScareAnimals(s.X, 220);
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(s.Owner, o) || !o.Targetable) continue;
            float d = Math.Abs(o.X - s.X);
            if (d > 55 * Math.Max(1, o.Size) || Math.Abs(o.Y - s.FloorY) > 40) continue;
            int dir = o.X >= s.X ? 1 : -1;
            var spec = new AttackSpec(0, 0, 0, s.Damage * (1 - d / 110), 220, 0, 0.3f, false, false, 0.3f);
            if (Resolve(s.Owner, o, spec, isProjectile: true, dir) == HitResult.Hit) Ignite(o, s.Owner);
        }
    }

    /// <summary>Gun flash, a puff of smoke and a brass casing spinning out.</summary>
    private void MuzzleFlash(Fighter f, Vec2 at, WeaponDef w)
    {
        if (w.BlackPowder) { PowderSmoke(at + new Vec2(f.Facing * (w.Shape == WeaponShape.Musket ? 28 : w.Shape == WeaponShape.Blunderbuss ? 14 : 8), -3), f.Facing, w.Shape == WeaponShape.Blunderbuss ? 3 : 7); return; }
        bool big = w.Shape is WeaponShape.Bazooka or WeaponShape.BoltRifle;
        for (int i = 0; i < (big ? 6 : 3); i++)
        {
            float life = _rng.Range(0.04f, 0.09f);
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(f.Facing * _rng.Range(2f, 10f), _rng.Range(-2f, 2f)), Vel = new Vec2(f.Facing * 60, 0),
                Life = life, MaxLife = life, Size = _rng.Range(2.5f, big ? 5f : 3.5f), Color = new Rgba(255, 220, 120, 250),
            });
        }
        float sl = _rng.Range(0.4f, 0.8f);
        Particles.Add(new Particle
        {
            Pos = at + new Vec2(f.Facing * 8, -2), Vel = new Vec2(f.Facing * 20, -25),
            Life = sl, MaxLife = sl, Size = big ? 5 : 3, Color = new Rgba(170, 170, 170, 110),
        });
        if (w.Gun)
        {
            float cl = _rng.Range(0.5f, 0.8f);
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(-f.Facing * 12, 0), Vel = new Vec2(-f.Facing * _rng.Range(40f, 80f), _rng.Range(-160f, -110f)),
                Life = cl, MaxLife = cl, Size = 1.3f, Color = new Rgba(200, 160, 50), Gravity = true,
            });
        }
        if (w.Shape == WeaponShape.Bazooka) // back-blast
            for (int i = 0; i < 6; i++)
            {
                float life = _rng.Range(0.3f, 0.6f);
                Particles.Add(new Particle
                {
                    Pos = at + new Vec2(-f.Facing * 36, 0), Vel = new Vec2(-f.Facing * _rng.Range(60f, 140f), _rng.Range(-30f, 10f)),
                    Life = life, MaxLife = life, Size = _rng.Range(3f, 6f), Color = new Rgba(160, 155, 150, 150),
                });
            }
    }
}
