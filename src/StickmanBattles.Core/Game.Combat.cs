namespace StickmanBattles.Core;

public enum HitResult { Evaded, Parried, Blocked, Hit }

public sealed partial class Game
{
    public const float ExplosionRadius = 75f;
    private float _lastHitDamage;

    // ------------------------------------------------------------------ melee

    private void TryMeleeHit(Fighter f)
    {
        var spec = f.Spec(f.Attack);
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(f, o) || !o.Targetable) continue;
            float dx = o.X - f.X;
            if (Math.Abs(dx) > 10 && Math.Sign(dx) != f.Facing) continue;
            float bodies = 8 * (o.Size - 1); // big targets are easier to reach
            if (Math.Abs(dx) > spec.Reach + 8 + bodies || Math.Abs(o.Y - f.Y) > 30 * Math.Max(f.Size, o.Size)) continue;
            f.HitLanded = true;
            if (TryClash(f, o)) return;
            if (f.BlindUntil > Time && _rng.NextDouble() < 0.45) { AddText("miss", new Vec2(o.X, Ground - o.Y - 70 * o.Size), 9, new Rgba(120, 120, 120)); continue; }
            var r = Resolve(f, o, spec, isProjectile: false, dir: f.Facing);
            if (r == HitResult.Hit && !f.IsKick) ApplySpecial(f, o, f.Weapon.Special, spec.Damage);
        }
        MeleeHitAnimals(f, spec);
        if (f.SiegeSwing) HitFort(f, spec);
        if (Siege.Count > 0) MeleeHitSiege(f, spec);
        if (Barricades.Count > 0) MeleeHitBarricades(f, spec);
    }

    // ------------------------------------------------------------------ ranged

    private Vec2 MuzzleOf(Fighter f) => new(f.X + f.Facing * 18 * f.Size, Ground - f.Y - 50 * f.Size);

    private (float angle, Vec2 origin, Vec2 vel) AimFor(Fighter f, Fighter t, float speedMul = 1f)
    {
        var w = f.Weapon;
        var origin = MuzzleOf(f);
        if (w.Special == WeaponSpecial.Lightning)
        {
            // Staff points up at the sky.
            return (-1.2f, origin, new Vec2(0, -1));
        }
        // Lead a moving target a little (better with experience).
        float tvx = t.WalkVX + t.KX * 0.3f + (t.Airborne ? t.JumpVX : 0);
        var target = new Vec2(t.X + tvx * 0.15f * f.Skill, Ground - t.Y - 45 * t.Size);
        float speed = w.ProjectileSpeed * speedMul;
        float dx = target.X - origin.X;
        int dir = Math.Abs(dx) < 1 ? f.Facing : Math.Sign(dx);
        float time = Math.Max(0.05f, Math.Abs(dx) / speed);
        float vy = (target.Y - origin.Y - 0.5f * w.ProjectileGravity * time * time) / time;
        var vel = new Vec2(dir * speed, vy);
        return (MathF.Atan2(vel.Y, Math.Abs(vel.X)), origin, vel);
    }

    private void Fire(Fighter f)
    {
        if (f.SiegeSwing && Forts.Length == 2 && f.Loaded) { FireAtFort(f); return; }
        if (f.Loaded && f.Weapon.Special == WeaponSpecial.Heal && Settings.Magic && CastHeal(f)) return;
        if (f.Loaded && f.Weapon.Special == WeaponSpecial.Necro && Settings.Magic && CastRaise(f)) return;
        var t = f.Target;
        if (t == null || !f.Loaded) return;
        var w = f.Weapon;
        bool power = f.Attack == AttackKind.Heavy, snap = f.Attack == AttackKind.Quick;
        f.Loaded = false;
        f.ReloadLeft = w.ReloadTime;

        if (w.Special == WeaponSpecial.Lightning)
        {
            // Call down a bolt where they're heading. The scorch mark gives a moment to get clear.
            float tvx = t.WalkVX + t.KX * 0.3f;
            float x = Math.Clamp(t.X + tvx * (0.5f + 0.3f * f.Skill) + _rng.Range(-14f, 14f), 10, Width - 10);
            Strikes.Add(new Strike
            {
                X = x, FloorY = t.Airborne ? SupportAt(x, t.Y) : t.FloorY, Timer = power ? 0.6f : 0.48f, BoltTime = 0.28f,
                Damage = w.Damage * (power ? 1.35f : 1f), Owner = f,
            });
            Emit(SoundKind.Zap, 0.3f, f.X);
            return;
        }

        if (w.Special == WeaponSpecial.Meteor) { CallMeteor(f, t, power); return; }

        float dmgMul = power ? 1.5f : snap ? 0.7f : 1f;
        if (w.Mag > 0)
        {
            if (f.AmmoFor != w) { f.AmmoFor = w; f.Ammo = w.Mag; }
            int shots = Math.Min(w.Burst, f.Ammo);
            f.Ammo -= shots;
            f.BurstLeft = shots - 1;
            f.BurstTimer = w.BurstGap;
            f.BurstDmg = dmgMul;
            if (f.Ammo <= 0)
            {
                f.ReloadLeft = w.MagReload;
                AddText("reloading", new Vec2(f.X, Ground - f.Y - 95 * f.Size), 8, new Rgba(110, 110, 120));
            }
        }
        FireShot(f, t, dmgMul, power, snap);
    }

    private void FireShot(Fighter f, Fighter t, float dmgMul, bool power, bool snap)
    {
        var w = f.Weapon;
        var (_, origin, vel) = AimFor(f, t, power && !w.Gun ? 1.25f : 1f);
        float spread = w.Spread >= 0 ? w.Spread * (snap ? 2f : power ? 0.5f : 1f) : snap ? 70 : power ? 12 : 25;
        if (w.Shape == WeaponShape.Bomb) spread *= 0.6f;
        if (f.G?.Gifts.Contains("Eagle eye") == true) spread *= 0.7f;
        if (f.BlindUntil > Time) spread = spread * 3 + 40;
        // Gun spread is an angle (Spread/400 radians), so it matters as much at 1500 px/s as it does at 300.
        vel = new Vec2(vel.X, vel.Y + (w.Gun ? Math.Abs(vel.X) * spread / 400f : spread) * _rng.Range(-1f, 1f));
        if (w.Shape == WeaponShape.Flamethrower) vel = new Vec2(vel.X * _rng.Range(0.85f, 1.1f), vel.Y);
        float dmg = w.Damage * dmgMul;
        // Hard to aim properly with someone in your face (but a flamethrower loves it).
        if (Math.Abs(t.X - f.X) < 60 && w.Shape != WeaponShape.Flamethrower) dmg *= 0.7f;
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = origin, Vel = vel, Gravity = w.ProjectileGravity,
            Damage = dmg, Knockback = w.Knockback * (power ? 1.5f : 1f), Kind = w.Shape, Special = w.Special,
            Life = w.Life, Bullet = w.Gun,
        });
        f.KX -= f.Facing * (w.Gun ? (w.Shape == WeaponShape.BoltRifle ? 60 : 18) : w.Shape == WeaponShape.Flamethrower ? 6 : power ? 70 : 40); // recoil
        if (w.Gun || w.Shape == WeaponShape.Bazooka) MuzzleFlash(f, origin, w);
        var sound = w.Thrown ? SoundKind.Throw : w.Shape == WeaponShape.Flamethrower ? SoundKind.Fire
            : w.Gun || w.Shape == WeaponShape.Bazooka ? SoundKind.Shoot : w.Magic || w.Laser ? SoundKind.Fire : SoundKind.Shoot;
        Emit(sound, w.Laser || w.Shape == WeaponShape.Flamethrower ? 0.3f : w.Gun ? 0.35f : 0.45f, f.X);
    }

    /// <summary>The rest of a burst (SMG, rifle, flamethrower), one shot every BurstGap.</summary>
    private void UpdateBurst(Fighter f, float dt)
    {
        if (f.BurstLeft <= 0) return;
        var t = f.Target;
        if (t == null || !t.Alive || f.State is FState.Hurt or FState.Stunned or FState.Dodge || !f.Weapon.Ranged) { f.BurstLeft = 0; return; }
        f.BurstTimer -= dt;
        if (f.BurstTimer > 0) return;
        f.BurstTimer += f.Weapon.BurstGap;
        f.BurstLeft--;
        f.Facing = t.X >= f.X ? 1 : -1;
        FireShot(f, t, f.BurstDmg, false, false);
    }

    private void UpdateProjectiles(float dt)
    {
        foreach (var p in Projectiles.ToArray())
        {
            if (p.Dead) continue;
            if (p.Fuse >= 0)
            {
                // A bomb sitting on the ground, fizzing.
                p.Fuse -= dt;
                if (_rng.NextDouble() < dt * 30) Sparks(p.Pos + new Vec2(0, -7), new Rgba(255, 210, 80), 1, 0.4f);
                if (p.Fuse <= 0) { Explode(p); p.Dead = true; }
                continue;
            }
            if (p.Life > 0 && (p.Life -= dt) <= 0) { p.Dead = true; continue; }
            var prev = p.Pos;
            p.Vel = new Vec2(p.Vel.X, p.Vel.Y + p.Gravity * dt);
            p.Pos += p.Vel * dt;
            p.Spin += dt * Math.Sign(p.Vel.X) * p.Kind switch { WeaponShape.ThrowingAxe => 15f, WeaponShape.Bomb => 6f, WeaponShape.StickGrenade => 11f, _ => 0f };
            if (p.Special == WeaponSpecial.Burn && _rng.NextDouble() < dt * (p.Kind == WeaponShape.Flamethrower ? 70 : 40)) FlameAt(p.Pos, 1);
            if (ProjectileHitsFort(p)) { p.Dead = true; continue; }

            foreach (var o in Fighters.ToArray())
            {
                if (!Enemies(p.Owner, o) || !o.Targetable) continue;
                float top = Ground - o.Y - o.Height * (o.State == FState.Dodge && o.Ducking ? 0.45f : 1f), bottom = Ground - o.Y;
                float halfW = (p.Kind == WeaponShape.Bomb ? 11 : 8) * o.Size;
                // test the whole step, so fast laser bolts can't skip through someone
                float lo = Math.Min(prev.X, p.Pos.X) - halfW, hi = Math.Max(prev.X, p.Pos.X) + halfW;
                if (o.X <= lo || o.X >= hi || p.Pos.Y <= top || p.Pos.Y >= bottom) continue;
                if (p.Special == WeaponSpecial.Explode) { Explode(p); p.Dead = true; break; }
                int dir = Math.Sign(p.Vel.X);
                var spec = new AttackSpec(0, 0, 0, p.Damage, p.Knockback, 0, 0, false, true, 0);
                var r = Resolve(p.Owner, o, spec, isProjectile: true, dir, p);
                if (r == HitResult.Hit && p.Special == WeaponSpecial.Burn) Ignite(o, p.Owner);
                if (r == HitResult.Hit) ApplySpecial(p.Owner, o, p.Special, p.Damage);
                if (r == HitResult.Hit && p.Hex) Hexed(o);
                if (p.Kind == WeaponShape.Flamethrower && r != HitResult.Hit) { p.Dead = true; break; }
                if (r == HitResult.Hit && p.Special == WeaponSpecial.Necro && p.Owner.Alive) p.Owner.Hp = Math.Min(p.Owner.MaxHp, p.Owner.Hp + p.Damage * 0.4f); // life drain
                if (r is HitResult.Blocked or HitResult.Parried && TryDeflect(p, o)) break;
                if (r != HitResult.Evaded) { p.Dead = true; break; }
            }
            if (p.Dead) continue;
            if (ProjectileHitsAnimal(p)) { p.Dead = true; continue; }

            float floor = FloorScreenY(p.Pos.X, prev.Y);
            if (p.Pos.Y >= floor - 1)
            {
                if (p.Special == WeaponSpecial.Explode && p.Kind == WeaponShape.Bazooka) { p.Pos = new Vec2(p.Pos.X, floor - 5); Explode(p); p.Dead = true; continue; }
                if (p.Special == WeaponSpecial.Explode)
                {
                    p.Pos = new Vec2(p.Pos.X, floor - 5);
                    p.Vel = default;
                    p.Fuse = 0.55f;
                    continue;
                }
                p.Dead = true;
                if (p.Kind == WeaponShape.Flamethrower) { FlameAt(new Vec2(p.Pos.X, floor - 2), 2); continue; }
                if (p.Special == WeaponSpecial.Burn) { FlameAt(new Vec2(p.Pos.X, floor - 2), 8); continue; }
                if (p.Bullet) { Dust(p.Pos.X, floor, 0.3f); continue; }
                if (p.Special == WeaponSpecial.Blind) { SunBurst(new Vec2(p.Pos.X, floor - 6), p.Owner); }
                if (p.Kind is WeaponShape.HealStaff or WeaponShape.NecroStaff) { Sparks(new Vec2(p.Pos.X, floor - 2), p.Kind == WeaponShape.HealStaff ? new Rgba(255, 240, 160) : new Rgba(150, 80, 200), 6); continue; }
                if (p.Kind == WeaponShape.Sling) { Dust(p.Pos.X, floor, 0.4f); continue; }
                Stuck.Add(new StuckProjectile { Pos = new Vec2(p.Pos.X, floor - 1), Angle = MathF.Atan2(p.Vel.Y, p.Vel.X), Life = 5, Kind = p.Kind });
            }
            else if (p.Pos.X < -60 || p.Pos.X > Width + 60 || p.Pos.Y < -400) p.Dead = true;
        }
        Projectiles.RemoveAll(p => p.Dead);
    }

    private void Ignite(Fighter f, Fighter by)
    {
        if (!f.Alive) return;
        if (!f.OnFire(Time)) Emit(SoundKind.Fire, 0.4f, f.X);
        f.BurnUntil = Time + 2f;
        f.LastHitBy = by;
    }

    private void Explode(Projectile p)
    {
        Explosion(p.Pos);
        BlastTerrain(p.Pos);
        ScareAnimals(p.Pos.X, 200);
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(p.Owner, o) || !o.Targetable) continue;
            var center = new Vec2(o.X, Ground - o.Y - 40 * o.Size);
            float d = (center - p.Pos).Length - 12 * o.Size;
            if (d > ExplosionRadius) continue;
            float falloff = 1 - Math.Max(0, d) / ExplosionRadius * 0.6f;
            int dir = o.X >= p.Pos.X ? 1 : -1;
            var spec = new AttackSpec(0, 0, 0, p.Damage * falloff, p.Knockback * falloff, 0, 0.2f, false, false, 0);
            var r = Resolve(p.Owner, o, spec, isProjectile: true, dir);
            if (r == HitResult.Hit && o.Alive && !o.Airborne && o.State != FState.Leap)
            {
                // The blast throws them up a little.
                o.Airborne = true;
                o.VY = 240 * falloff;
                o.JumpVX = 0;
                o.FallStartY = o.Y;
            }
        }
        ExplodeOnAnimals(p);
    }

    private void UpdateStrikes(float dt)
    {
        foreach (var s in Strikes)
        {
            if (!s.Fired)
            {
                s.Timer -= dt;
                if (s.Timer > 0) continue;
                s.Fired = true;
                if (s.Meteor) { MeteorImpact(s); continue; }
                Emit(SoundKind.Zap, 0.9f, s.X);
                Sparks(new Vec2(s.X, Ground - s.FloorY), new Rgba(180, 220, 255), 16, 1.3f);
                ScareAnimals(s.X, 150);
                foreach (var o in Fighters.ToArray())
                {
                    if (s.God ? !o.Targetable : !Enemies(s.Owner, o) || !o.Targetable) continue;
                    if (Math.Abs(o.X - s.X) > 24 * o.Size || o.Y < s.FloorY - 5) continue;
                    if (s.God) { SmiteHit(o, s); continue; }
                    var spec = new AttackSpec(0, 0, 0, s.Damage, 150, 0, 0.3f, false, false, 0.35f);
                    int dir = o.X >= s.X ? 1 : -1;
                    var r = Resolve(s.Owner, o, spec, isProjectile: true, dir);
                    if (r == HitResult.Hit && o.Alive) o.SetState(FState.Stunned, 0.45f);
                }
                StrikeAnimals(s);
            }
            else s.BoltTime -= dt;
        }
        Strikes.RemoveAll(s => s.Fired && s.BoltTime <= 0);
    }

    // ------------------------------------------------------------------ resolving a blow

    /// <summary>Works out a blow, then has both bodies react to it.</summary>
    private HitResult Resolve(Fighter att, Fighter def, AttackSpec spec, bool isProjectile, int dir, Projectile? proj = null)
    {
        def.Motion.Aim(KindOfBlow(att, isProjectile), dir);
        float hp = def.Hp;
        var result = ResolveBlow(att, def, spec, isProjectile, dir, proj);
        switch (result)
        {
            case HitResult.Hit: def.Motion.Hit(Math.Max(hp - def.Hp, spec.Damage * 0.5f)); break;
            case HitResult.Blocked: def.Motion.Jolt(spec.Damage, dir); if (!isProjectile) att.Motion.Bounce(spec.Damage); break;
            case HitResult.Parried: def.Motion.Parry(); break;
        }
        return result;
    }

    private static BlowKind KindOfBlow(Fighter att, bool isProjectile)
    {
        if (isProjectile || att.Weapon.Ranged) return BlowKind.Gut;
        if (att.Attack is AttackKind.Kick or AttackKind.Bash) return BlowKind.Low;
        if (att.Weapon.Thrust) return BlowKind.Gut;
        return att.SwingVariant switch
        {
            1 => BlowKind.Side, 2 => BlowKind.Rising, 3 => BlowKind.Gut, 5 => BlowKind.Overhead,
            _ => att.Attack is AttackKind.Heavy or AttackKind.Leap || ClassOf(att.Weapon) == WeaponClass.Heavy ? BlowKind.Overhead : BlowKind.High,
        };
    }

    /// <summary>The way a knockout throws the body: hammered down, lifted off its feet, or carried back.</summary>
    private Vec2 FallImpulse(Fighter loser, Fighter? winner, int dir)
    {
        var v = new Vec2(loser.KX * 0.8f + dir * 120, -180 - Math.Abs(loser.KX) * 0.3f);
        if (!Settings.SmoothAnimation || winner == null) return v;
        return loser.Motion.Blow switch
        {
            BlowKind.Overhead => new Vec2(v.X * 0.55f, 90),
            BlowKind.Rising => new Vec2(v.X * 0.75f, v.Y * 1.7f),
            BlowKind.Side => new Vec2(v.X * 1.35f, v.Y * 0.8f),
            BlowKind.Low => new Vec2(v.X * 0.8f, v.Y * 0.5f),
            _ => v,
        };
    }

    /// <summary>The heart of combat: dodge, parry, block or take the hit.</summary>
    private HitResult ResolveBlow(Fighter att, Fighter def, AttackSpec spec, bool isProjectile, int dir, Projectile? proj = null)
    {
        var hitPoint = new Vec2(def.X - dir * 6 * def.Size, Ground - def.Y - 50 * def.Size);
        att.LastCombatTime = def.LastCombatTime = Time;
        float dmg = spec.Damage, kb = spec.Knockback;

        // A full roll slips past everything; a backstep only works by getting out of reach.
        if (def.State == FState.Dodge && def.Rolling && def.StateTime > 0.03f && def.StateTime < 0.3f)
        {
            def.Record.Dodges++;
            def.Reward(0.35); att.Reward(-0.15);
            AddText("dodge", hitPoint + new Vec2(0, -20), 9, new Rgba(90, 90, 90));
            return HitResult.Evaded;
        }
        // Ducking under a flat, sideways cut.
        if (!isProjectile && def.State == FState.Dodge && def.Ducking && att.SwingVariant == 1 && att.Attack == AttackKind.Normal && def.StateTime < 0.38f)
        {
            def.Record.Dodges++;
            def.Reward(0.35); att.Reward(-0.15);
            AddText("ducked!", hitPoint + new Vec2(0, -20), 9, new Rgba(90, 90, 90));
            return HitResult.Evaded;
        }

        def.LastHitBy = att;
        bool finishing = att.Finisher && def.KnockedDown && !isProjectile;
        bool facingAttacker = def.Facing == -dir;
        bool blocked = false;
        if (def.State == FState.Block && facingAttacker)
        {
            // You can't parry a sword with a crossbow, but a shield works with anything.
            float window = def.Weapon.Ranged && def.Shield == null ? 0 : BaseParryWindow + (def.Shield?.ParryBonus ?? 0) + (def.GearSet == GearSets.Samurai ? 0.03f : 0) + (Has(def, LandmarkKind.Observatory) ? 0.03f : 0) + ((def.G?.Reflex ?? 1f) - 1f) * 0.2f + (def.G?.Gifts.Contains("Cat reflexes") == true ? 0.02f : 0);
            if (isProjectile && def.Shield == null) window *= 0.5f;
            if (!isProjectile) window *= att.Weapon.ParryMul; // flails swing around a guard
            if (spec.Parryable && def.StateTime <= window && !isProjectile && MeleeSwing(att) && !def.Weapon.Ranged && def.Weapon.Shape != WeaponShape.Fists
                && !def.IsBoss && def.Horse == null && _rng.NextDouble() < 0.3)
            {
                // caught it on the blade, but not cleanly: now they're locked together
                StartBind(att, def);
                return HitResult.Blocked;
            }
            if (spec.Parryable && def.StateTime <= window)
            {
                // Parry! The attacker is left open for a riposte.
                if (!isProjectile)
                {
                    att.SetState(FState.Stunned, 0.8f);
                    att.Combo = 0;
                    att.KX = -dir * 160;
                }
                if (!isProjectile && def.Shield != null && ClassOf(att.Weapon) == WeaponClass.Heavy) WearShield(att, def, dmg * 0.4f, false, hitPoint);
                // parrying an axe with a rapier is brave, and sometimes the rapier doesn't survive it
                else if (!isProjectile && def.Shield == null && MaybeBreakWeapon(att, def, hitPoint, 0.1f)) { def.SetState(FState.Stunned, 0.4f); return HitResult.Blocked; }
                def.Record.Parries++;
                GainXp(def, 2);
                def.Reward(0.6); att.Reward(-0.5);
                def.SetState(FState.Recover, 0.06f);
                Challenge("parry", def);
                AddText(isProjectile ? "DEFLECT!" : "PARRY!", hitPoint + new Vec2(0, -24), 13, new Rgba(240, 190, 20));
                // a really clean parry can twist the weapon right out of their hand
                if (!isProjectile && !att.Weapon.Ranged && att.Attack is not (AttackKind.Kick or AttackKind.Bash) && _rng.NextDouble() < 0.03 + def.Skill * 0.07) Disarm(att, def);
                Sparks(hitPoint, new Rgba(255, 220, 60), 14);
                Emit(SoundKind.Parry, 0.7f, def.X);
                return HitResult.Parried;
            }

            if (spec.BreaksGuard)
            {
                if (def.Shield != null) WearShield(att, def, dmg, isProjectile, hitPoint);
                dmg *= 0.5f;
                def.SetState(spec.Stun > 0 ? FState.Stunned : FState.Hurt, Math.Max(0.35f, spec.Stun));
                AddText("guard break", hitPoint + new Vec2(0, -20), 9, new Rgba(200, 90, 20));
                Emit(SoundKind.Kick, 0.6f, def.X);
            }
            else if (!isProjectile && MeleeSwing(att) && !def.Weapon.Ranged && def.Weapon.Shape != WeaponShape.Fists && !def.IsBoss && def.Horse == null && _rng.NextDouble() < 0.3)
            {
                // blade meets blade and they lock up
                StartBind(att, def);
                return HitResult.Blocked;
            }
            else
            {
                blocked = true;
                if (def.Shield != null) WearShield(att, def, dmg, isProjectile, hitPoint);
                else if (!isProjectile && WearWeapon(att, def, dmg, hitPoint)) def.SetState(FState.Stunned, 0.45f);
                float red = isProjectile
                    ? (def.Shield?.ProjectileBlock ?? def.Weapon.BlockReduction * 0.8f)
                    : (def.Shield?.BlockReduction ?? def.Weapon.BlockReduction);
                if (def.GearSet == GearSets.Knight) red = Math.Min(0.97f, red + 0.1f);
                red = Math.Max(0, red - spec.GuardBreak);
                // Soaking blows wears you out; with nothing left, the guard caves in.
                def.Stamina -= dmg * (def.Shield != null ? 0.5f : 0.8f);
                if (def.Stamina <= 0 && !isProjectile)
                {
                    def.Stamina = 0;
                    red *= 0.4f;
                    def.SetState(FState.Stunned, 0.5f);
                    AddText("guard crumbles!", hitPoint + new Vec2(0, -32), 9, new Rgba(200, 90, 20));
                }
                dmg *= 1 - red;
                kb *= 0.8f;
                def.StateDur = Math.Max(def.StateDur, def.StateTime + 0.12f);
                def.Reward(0.1);
                AddText(spec.GuardBreak > 0.3f ? "crushed!" : "block", hitPoint + new Vec2(0, -20), 9, new Rgba(110, 110, 130));
                Sparks(hitPoint, new Rgba(230, 230, 240), 6);
                Emit(SoundKind.Block, 0.5f, def.X);
            }
        }
        else
        {
            // A burst keeps hitting, but doesn't keep someone pinned: follow-up rounds don't re-stagger.
            if (proj is { Bullet: true } && def.State is FState.Hurt or FState.Stunned) { }
            else if (def.GearSet == GearSets.Viking && !def.ShrugUsed && spec.Stun <= 0)
            {
                def.ShrugUsed = true;
                AddText("shrugs it off", hitPoint + new Vec2(0, -34), 9, new Rgba(150, 120, 80));
            }
            else if (spec.Stun > 0) def.SetState(FState.Stunned, spec.Stun * (def.G?.Gifts.Contains("Thick skull") == true ? 0.7f : 1f));
            else def.SetState(FState.Hurt, dmg > 20 ? 0.4f : spec.BreaksGuard ? 0.3f : 0.25f);
            if (!isProjectile) MaybeKnockDown(att, def, spec, dmg, kb);
            def.PendingBlock = 0;
            Sparks(hitPoint, def.Color, dmg > 20 ? 18 : 10);
        }

        dmg *= _rng.Range(0.85f, 1.15f) * att.DamageMul * (1 - def.ArmorValue);
        dmg *= CounterMul(att, def, isProjectile, hitPoint) * KingdomMul(att, def);
        if (att.IsBoss && !def.IsBoss) dmg *= 1.15f; // v6.1.1: bosses and invaders hit a bit harder
        if (finishing)
        {
            Finishers++;
            dmg *= 1.25f;
            AddText("finishing blow!", hitPoint + new Vec2(0, -44), 11, att.Color);
            ShakeScreen(0.15f);
        }
        if (def.GearSet == GearSets.Rune && (att.Weapon.Magic || att.Weapon.Enchanted) && att.Attack is not (AttackKind.Kick or AttackKind.Bash)) dmg *= 0.6f;
        if (def.GearSet == GearSets.Starsteel && (proj is { Bullet: true } || proj?.Kind is WeaponShape.LaserPistol or WeaponShape.LaserRifle)) dmg *= 0.65f;
        if (IsTank(def)) dmg *= TankArmor(att, def, isProjectile, proj, hitPoint);
        if (def.Legend != null)
        {
            float lm = LegendDefense(att, def, isProjectile, hitPoint, dmg);
            if (lm < 0) return HitResult.Evaded;
            dmg *= lm;
        }
        if (att.MechHp > 0 && !isProjectile) { dmg *= 1.3f; kb *= 1.4f; }
        if (def.MechHp > 0)
        {
            // The suit takes it; whatever's left over gets through when it breaks.
            kb *= 0.3f;
            def.MechHp -= dmg;
            if (def.MechHp > 0) dmg = 0;
            else { dmg = -def.MechHp; ExitMech(def, wrecked: true); }
            Sparks(hitPoint, new Rgba(200, 220, 240), 4);
        }
        if (def.ArmorGear != null && !def.IsBoss) def.ArmorWear = Math.Min(1, def.ArmorWear + dmg / 260f);
        if (att.InspiredUntil > Time) dmg *= 1.3f;
        if (!isProjectile) dmg *= ChargeBonus(att, def, hitPoint);
        if (SuddenDeathOn) dmg *= 1.6f;
        if (!isProjectile && att.Plunging) { Challenge("plunge", att); dmg *= 1.3f; AddText("plunge!", hitPoint + new Vec2(0, -40), 9, att.Color); att.Plunging = false; }
        else if (!isProjectile && att.Y > def.Y + 15) dmg *= 1.15f; // high ground
        if (def.IsBoss) kb *= 0.4f;
        dmg = AfterHit6(att, def, blocked, isProjectile, dmg, ref kb, hitPoint);
        dmg = HomelandGuard(att, def, isProjectile, dmg, hitPoint);
        def.Hp -= dmg;
        _lastHitDamage = dmg;
        if (!blocked && def.Horse != null && (dmg >= 12 || spec.BreaksGuard) && _rng.NextDouble() < 0.4) Dismount(def, bolt: false);
        def.KX += dir * kb;
        if (!blocked && !isProjectile && dmg > 6)
        {
            // a split-second freeze on a solid hit, so blows land with weight
            float stop = dmg > 18 ? 0.075f : 0.045f;
            att.HitStop = Math.Max(att.HitStop, stop); def.HitStop = Math.Max(def.HitStop, stop);
            ImpactRing(hitPoint, dmg > 18);
        }
        if (!blocked) Emit(dmg > 20 ? SoundKind.HeavyHit : SoundKind.Hit, Math.Min(1, 0.35f + dmg / 40), def.X);
        // Landing a hit is worth a bit more than taking one costs, so they don't learn to turtle.
        att.Reward(dmg / 20 + (spec.BreaksGuard ? 0.05 : 0));
        def.Reward(-dmg / 30);
        DamageText(dmg, hitPoint + new Vec2(0, -30));

        if (def.Hp <= 0) KnockOutFighter(def, att);
        return blocked ? HitResult.Blocked : HitResult.Hit;
    }

    // ------------------------------------------------------------------ knockouts

    private void KnockOutFighter(Fighter loser, Fighter? winner)
    {
        if (!loser.Alive) return;
        if (winner != null && (winner == loser || !Enemies(winner, loser))) winner = null;
        int dir = winner != null ? (loser.X >= winner.X ? 1 : -1) : -loser.Facing;
        if (winner != null && winner.LowPoint < 0.3f && !winner.IsBoss) { Comebacks++; AddText("comeback!", new Vec2(winner.X, Ground - winner.Y - winner.Height - 30), 11, winner.Color, life: 1.3f); }

        // Fall over: a floppy ragdoll, thrown by the last blow.
        loser.Ragdoll = Settings.Ragdolls && loser.BossKind is not (BossKind.Dragon or BossKind.Tank or BossKind.Tentacle)
            ? new Ragdoll(Painter.ComputeSkeleton(this, loser), FallImpulse(loser, winner, dir), _rng)
            : null;
        loser.Hp = 0;
        loser.SetState(FState.Dead);
        loser.DeathTime = 0;
        loser.PendingBlock = 0;
        loser.BurnUntil = 0;
        loser.Streak = 0;
        loser.WantPickup = null;
        RecordWeaponResult(loser, won: false);
        DropLoadout(loser);
        loser.Reward(-0.8);
        loser.FlushDecisions(Learning);
        PetOwnerDown(loser);
        Dismount(loser, bolt: true);

        Save.Rounds++;
        Save.Points += 1; // a point just for watching
        Save.BestPoints = Math.Max(Save.BestPoints, Save.Points);
        AddText("K.O.!", new Vec2(loser.X, Ground - loser.FloorY - 110 * loser.Size), 18, new Rgba(200, 20, 20));
        Emit(SoundKind.KO, 0.8f, loser.X);
        if (Settings.SlowMotion) _slowMoLeft = loser.IsBoss || Tournament != null ? 1.4f : 0.9f;

        LegendKO(loser, winner);
        MaybeReplay(loser, winner, _lastHitDamage);
        if (!loser.IsBoss && loser.Legend == null) { loser.Record.Losses++; MaybeRetire(loser); }
        GainXp(loser, 6);

        if (winner != null)
        {
            if (!winner.IsBoss)
            {
                winner.Record.Wins++;
                winner.Streak++;
                winner.Record.BestStreak = Math.Max(winner.Record.BestStreak, winner.Streak);
                RecordWeaponResult(winner, won: true);
                GainXp(winner, 20 + Math.Clamp((loser.Level - winner.Level) * 5, 0, 20));
                if (!loser.IsBoss) Challenge("ko", winner, loser);
            }
            winner.Reward(0.8);
            winner.FlushDecisions(Learning);
            if (Mode == GameMode.Teams && Tournament == null && !winner.IsBoss && winner.Team is 0 or 1) TeamKOs[winner.Team]++;
            if (winner.Alive)
            {
                winner.Hp = Math.Min(winner.MaxHp, winner.Hp + (winner.IsBoss ? 20 : 35));
                HomelandKO(winner);
                if (winner.State is FState.Idle or FState.Recover or FState.Block) winner.SetState(FState.Victory, 1.3f);
            }
            CommentKO(winner, loser);
            MaybeRaiseFallen(loser);
            if (!winner.IsBoss && !loser.IsBoss && winner.Legend == null && loser.Legend == null) RecordRivalry(winner, loser);
            if (winner.Streak >= 3) AddText($"{winner.Shown} x{winner.Streak}!", new Vec2(winner.X, Ground - winner.Y - 130 * winner.Size), 12, winner.Color);
        }

        if (loser.Alien != null) AlienDown(loser, winner);
        else if (loser.Minion || (loser.IsBoss && loser.BossKind == BossKind.Tentacle && KrakenOn))
        {
            // one of the crew, or one arm of several: the boss itself is still up
            if (winner != null) GainXp(winner, 30);
        }
        else if (loser.IsBoss) BossDefeated(loser, winner);
        else if (Tournament != null) TournamentKO(loser, winner);
        // a hero who dropped in to spar doesn't win or lose the crown
        else if (Mode == GameMode.Duel && winner != null && !winner.IsBoss && winner.Legend == null && loser.Legend == null) UpdateReign(winner, loser);

        SettleBets(winner, loser);
        SuddenDeathOn = false;
        RoundStart = Time;
        KnockOut?.Invoke();
    }

    private void RecordRivalry(Fighter winner, Fighter loser)
    {
        string? oldRival = loser.Record.Rival;
        winner.Record.Kills[loser.Name] = winner.Record.Kills.GetValueOrDefault(loser.Name) + 1;
        loser.Record.KilledBy[winner.Name] = loser.Record.KilledBy.GetValueOrDefault(winner.Name) + 1;
        loser.LastKnockedOutBy = winner.Name;
        bool revenge = winner.LastKnockedOutBy == loser.Name && winner.Record.Rival == loser.Name;
        OnWin(winner, loser, revenge);
        if (revenge)
        {
            AddText("REVENGE!", new Vec2(winner.X, Ground - winner.Y - 115), 12, winner.Color, life: 1.4f);
            Announce($"Sweet revenge for {winner.Shown} over {loser.Shown}!", winner.Color);
            GainXp(winner, 10);
        }
        if (oldRival != winner.Name && loser.Record.Rival == winner.Name)
        {
            AddText($"{loser.Shown} now has a rival: {winner.Shown}", new Vec2(Width / 2, Ground - 140), 10, loser.Color, life: 2.5f);
            Announce($"A rivalry is born: {loser.Shown} vs {winner.Shown}.", loser.Color);
        }
    }

    /// <summary>The reign that is still going (king of the hill), if any.</summary>
    public Reign? CurrentReign => Save.Reigns.Count > 0 && Save.Reigns[^1].Ended == null ? Save.Reigns[^1] : null;

    private void UpdateReign(Fighter winner, Fighter loser)
    {
        var reign = CurrentReign;
        if (reign != null && reign.King == winner.Name)
        {
            reign.Survived++;
            reign.KingName = winner.Shown;
            if (reign.Survived is 5 or 10 or 20 or 50)
                AddText($"{winner.Shown} has held the hill for {reign.Survived} fights!", new Vec2(Width / 2, Ground - 150), 12, winner.Color, life: 2.5f);
            return;
        }
        if (reign != null)
        {
            reign.Ended = DateTime.Now;
            reign.EndedBy = winner.Shown;
            if (reign.Survived >= 3)
            {
                AddText($"{reign.KingName}'s reign ends after {reign.Survived}!", new Vec2(Width / 2, Ground - 150), 11, loser.Color, life: 2.5f);
                Announce($"The end of an era: {reign.KingName} falls after {reign.Survived}!", loser.Color);
            }
        }
        Say(winner, SayWhen.Crowned, loser, 0.5f);
        Announce($"{winner.Shown} takes the crown!", winner.Color);
        Save.Reigns.Add(new Reign { King = winner.Name, KingName = winner.Shown, Weapon = winner.Loadout.Describe, Started = DateTime.Now, Survived = 1 });
    }

    private void GainXp(Fighter f, int amount)
    {
        if (f.IsBoss || amount <= 0) return;
        if (Has(f, LandmarkKind.Dojo)) amount = (int)MathF.Ceiling(amount * 1.25f);
        int before = f.Level;
        f.Record.Xp += amount;
        if (f.Level <= before) return;
        Announce($"{f.Shown} reaches level {f.Level}.", f.Color, important: false);
        AddText($"{f.Shown} reached level {f.Level}!", new Vec2(f.X, Ground - f.Y - 140 * f.Size), 11, new Rgba(230, 170, 0), life: 2f);
        Emit(SoundKind.LevelUp, 0.6f, f.X);
        foreach (var id in GearCatalog.UnlockForLevel(f.Record))
            AddText($"unlocked: {GearCatalog.Get(id)!.Name}", new Vec2(f.X, Ground - f.Y - 125 * f.Size), 9, f.Color, life: 2.2f);
    }

    private void OnDeathTimeout(Fighter f)
    {
        if (f.IsBoss || f.Legend != null) { Fighters.Remove(f); if (Boss == f) Boss = Fighters.FirstOrDefault(o => o.IsBoss && o.BossKind == BossKind.Tentacle && o.Alive); return; }
        if (Tournament != null) { TournamentDeathTimeout(f); return; }
        if (MaybeStartEvent()) return;
        Respawn(f);
    }

    private void Respawn(Fighter f)
    {
        bool foesShoot = Fighters.Any(o => o != f && o.Alive && !o.IsBoss && Enemies(f, o) && o.Weapon.Ranged);
        f.Loadout = Armory.RandomLoadout(_rng, f.Loadout, Settings.SciFi, Settings.Enchanted, Settings.Eras, foesShoot ? 0.1f : Armory.RangedWeight);
        MaybeCultureLoadout(f);
        MaybePrizeWeapon(f);
        f.Hp = f.MaxHp;
        f.Loaded = true;
        f.KX = 0; f.Y = 0; f.FloorY = 0; f.VY = 0; f.JumpVX = 0; f.HopY = 0;
        f.Airborne = false;
        f.Ragdoll = null;
        f.BurnUntil = 0;
        f.Open.Clear();
        f.DodgeCooldown = 0; f.RollCooldown = 0; f.LeapCooldown = 0;
        f.Rolling = false; f.Ducking = false; f.ClearAilments();
        f.Stamina = Fighter.MaxStamina;
        f.Feinting = false; f.Plunging = false; f.WantPickup = null;
        f.Combo = 0;
        f.PendingBlock = 0;
        f.LastCombatTime = Time;
        f.LastHitBy = null;
        f.SaidHurt = false;
        f.Raiding = false;
        f.ClimbTop = -1; f.Climbing = false; f.Perch = null;   // knocked out half way up a window
        f.HitStop = 0; f.ChargeMode = 0; f.ThrowVX = f.ThrowVY = 0;

        bool right;
        if (Mode == GameMode.Teams && Tournament == null) right = f.Team == 1;
        else
        {
            Fighter? nearest = null;
            float best = float.MaxValue;
            foreach (var o in Fighters)
                if (Enemies(f, o) && o.Alive && Math.Abs(o.X - Width / 2) < best) { best = Math.Abs(o.X - Width / 2); nearest = o; }
            right = nearest == null ? _rng.Next(2) == 0 : nearest.X < Width / 2;
        }
        f.X = right ? Width + 30 : -30;
        f.Facing = right ? -1 : 1;
        f.SetState(FState.Entering);
        AddText($"{f.Shown} returns with {f.Loadout.Describe}!", new Vec2(right ? Width - 130 : 130, Ground - 120), 10, f.Color, life: 2.5f);
        Emit(SoundKind.Bell, 0.25f, f.X);
        MaybeBringPet(f);
        if (Settings.Mounts && f.Horse == null && Has(f, LandmarkKind.Stables) && _rng.NextDouble() < 0.25) { GiveHorse(f); f.SwiftHorse = CultureOf(PerkTeam(f)) == Desert; }
    }
}
