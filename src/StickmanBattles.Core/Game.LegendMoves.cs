namespace StickmanBattles.Core;

/// <summary>Each legend's signature move.</summary>
public sealed partial class Game
{
    /// <summary>How hard the arena is shaking right now (decays quickly). The overlay jiggles by this many pixels.</summary>
    public float Shake { get; private set; }
    public void ShakeScreen(float amount) { if (Settings.ScreenShake) Shake = Math.Max(Shake, amount); }

    private Vec2 Chest(Fighter f) => new(f.X, Ground - f.Y - 45 * f.Size);

    /// <summary>Moves that take over the whole update (burrowing, a bull charge, being a frog). True if handled.</summary>
    private bool LegendOverride(Fighter f, float dt)
    {
        if (f.FrogUntil > Time)
        {
            // Ribbit. Hop about until the hex wears off.
            f.WalkVX = 0;
            f.PendingBlock = 0;
            if (f.State != FState.Idle) f.SetState(FState.Idle);
            if (!f.Airborne && _rng.NextDouble() < dt * 1.6)
            {
                f.Airborne = true; f.VY = 230; f.JumpVX = _rng.Range(-90f, 90f); f.FallStartY = f.Y;
            }
            Integrate(f, dt, clamp: true);
            if (f.FrogUntil - Time < dt * 1.5f) { Sparks(Chest(f), new Rgba(150, 80, 200), 10); AddText("un-frogged!", Chest(f) + new Vec2(0, -40), 9, f.Color); }
            return true;
        }
        if (f.Legend is not { } d) return false;
        if (d.Key == "mole" && f.Burrowed)
        {
            var t = f.Target ?? Fighters.Where(o => Enemies(f, o) && o.Targetable).OrderBy(o => Math.Abs(o.X - f.X)).FirstOrDefault();
            f.LegendTimer -= dt;
            if (t != null) f.X += Math.Clamp(t.X - f.X, -220 * dt, 220 * dt);
            f.X = Math.Clamp(f.X, 20, Width - 20);
            if (_rng.NextDouble() < dt * 14) Dust(f.X, Ground - f.FloorY, 0.6f);
            if (f.LegendTimer <= 0 || (t != null && Math.Abs(t.X - f.X) < 8 && f.LegendTimer < 1.6f)) MolePopUp(f);
            return true;
        }
        if (d.Key == "minotaur" && f.LegendTimer2 > 0)
        {
            f.LegendTimer2 -= dt;
            int dir = f.Facing;
            f.WalkVX = 0;
            f.KX = dir * 440;
            if (_rng.NextDouble() < dt * 16) Dust(f.X - dir * 20, Ground - f.FloorY, 1);
            Integrate(f, dt, clamp: true);
            foreach (var o in Fighters.ToArray())
            {
                if (!Enemies(f, o) || !o.Targetable || Math.Abs(o.FloorY - f.FloorY) > 15) continue;
                float dx = (o.X - f.X) * dir;
                if (dx < 0 || dx > 34 * f.Size) continue;
                var spec = new AttackSpec(0, 0, 0, 18, 520, 0, 0.6f, false, true, 0.5f);
                Resolve(f, o, spec, isProjectile: false, dir);
                AddText("GORED!", Chest(o) + new Vec2(0, -40), 11, new Rgba(160, 60, 30));
                f.LegendTimer2 = 0; f.KX = dir * 80;
                return true;
            }
            if (f.X <= 13 || f.X >= Width - 13)
            {
                // Straight into the edge of the screen. Ow.
                f.LegendTimer2 = 0; f.KX = -dir * 120;
                f.SetState(FState.Stunned, 1.7f);
                AddText("dazed!", Chest(f) + new Vec2(0, -70), 12, new Rgba(240, 190, 20));
                ShakeScreen(0.4f);
                Emit(SoundKind.HeavyHit, 0.8f, f.X);
            }
            else if (f.LegendTimer2 <= 0) f.KX = dir * 100;
            return true;
        }
        return false;
    }

    /// <summary>The signature moves, on timers.</summary>
    private void UpdateLegend(Fighter f, float dt)
    {
        if (f.Legend is not { } d || !f.Alive || f.State is FState.Stunned or FState.Entering or FState.Grabbed) return;
        if (d.Key == "jarl" && f.Hp < f.MaxHp * 0.45f && f.InspiredUntil == 0 && f.LegendTimer2 == 0)
        {
            f.LegendTimer2 = 1;
            f.InspiredUntil = Time + 10;
            Say(f, "BERSERK!", 1);
            AddText("BERSERK!", Chest(f) + new Vec2(0, -60), 13, new Rgba(200, 40, 30));
        }
        if (d.Key == "hydra") UpdateHydra(f, dt);
        if (d.Key == "gorgon" && f.LegendTimer2 > 0)
        {
            f.LegendTimer2 -= dt;
            if (f.LegendTimer2 <= 0) GorgonGaze(f);
        }
        if (d.Key == "zipstreak" && f.Heads > 0) { ZipFlurry(f, dt); return; }
        f.LegendTimer -= dt;
        if (f.LegendTimer > 0) return;
        var t = f.Target;
        if (t == null || !t.Targetable) { f.LegendTimer = 1; return; }
        float dist = Math.Abs(t.X - f.X);
        bool level = Math.Abs(t.Y - f.Y) < 30 * f.Size;
        bool ready = f.State is FState.Idle or FState.Block or FState.Recover;
        if (!ready) { f.LegendTimer = 0.3f; return; }
        float again = 1;   // retry soon if the move didn't fit
        switch (d.Key)
        {
            case "hoplite" when dist > 130 && dist < 380:
                f.Facing = Math.Sign(t.X - f.X);
                LobAt(f, t, WeaponShape.Javelin, 14, 520, 300);
                Say(f, "Have at you!", 0.3f);
                again = 6;
                break;
            case "strongman" when dist < 120 && level:
                Slam(f, 130, 8);
                again = 6.5f;
                break;
            case "swift" when dist < 60 && level:
                // two stabs with the javelin in his hand, one in each step
                f.Facing = t.X >= f.X ? 1 : -1;
                for (int i = 0; i < 2 && t.Alive; i++) Resolve(f, t, new AttackSpec(0, 0, 0, 8, 90, 0, 0, false, true, 0), isProjectile: false, f.Facing);
                AddText("one-two!", Chest(f) + new Vec2(0, -60), 10, f.Color);
                f.SetState(FState.Recover, 0.25f);
                again = 4;
                break;
            case "samurai" when dist > 70 && dist < 240 && level && !t.Airborne:
                SamuraiDash(f, t);
                again = 5.5f;
                break;
            case "musketeer" or "highwayman" when dist > 90 && dist < 420:
                f.Facing = Math.Sign(t.X - f.X);
                ShootBullet(f, t, 12);
                again = 4.5f;
                if (d.Key == "highwayman" && _rng.NextDouble() < 0.4) { SmokeBlink(f, t); again = 6; }
                break;
            case "gunslinger" when dist < 420:
                f.Facing = Math.Sign(t.X - f.X);
                AddText("Quick draw!", Chest(f) + new Vec2(0, -60), 10, f.Color);
                for (int i = 0; i < 6; i++) ShootBullet(f, t, 5, delayIndex: i);
                again = 9;
                break;
            case "pirate":
                Say(f, "Fire the cannon!", 1);
                CannonShot(t);
                again = 10;
                break;
            case "mummy":
                if (Animals.Count(a => a.Kind == AnimalKind.Skeleton && a.Owner == f) < 2 && _rng.NextDouble() < 0.5)
                {
                    RaiseSkeleton(f, t.X + _rng.Range(-40f, 40f), t.FloorY);
                    Say(f, "Rise, my servants!", 0.6f);
                }
                else
                {
                    t.Chill = 2; t.ChillUntil = Time + 4;
                    AddText("cursed!", Chest(t) + new Vec2(0, -50), 10, new Rgba(140, 110, 50));
                    Sparks(Chest(t), new Rgba(200, 170, 80), 10, 0.5f);
                }
                again = 6;
                break;
            case "cyclops" when dist > 120:
                f.Facing = Math.Sign(t.X - f.X);
                LobAt(f, t, WeaponShape.Sling, 18, 420, 500, boulder: true);
                Say(f, "RAAH!", 0.3f);
                again = 5;
                break;
            case "minotaur" when dist > 140 && level && !f.Airborne:
                f.Facing = Math.Sign(t.X - f.X);
                f.LegendTimer2 = 2.2f;
                AddText("SNORT!", Chest(f) + new Vec2(0, -70), 11, new Rgba(160, 60, 30));
                Emit(SoundKind.Kick, 0.6f, f.X);
                again = 6;
                break;
            case "gorgon":
                AddText("Look into my eyes...", Chest(f) + new Vec2(0, -70), 10, new Rgba(90, 160, 90), life: 1.2f);
                f.LegendTimer2 = 0.9f;
                again = 7;
                break;
            case "voltwing":
                Strikes.Add(new Strike
                {
                    X = Math.Clamp(t.X + (t.WalkVX + t.KX * 0.3f) * 0.6f, 10, Width - 10), FloorY = t.FloorY, Timer = 0.5f, BoltTime = 0.28f,
                    Damage = 14, Owner = f,
                });
                f.LeapCooldown = 0;
                again = 3.5f;
                break;
            case "bulwark":
                ShieldWall(f);
                again = 8;
                break;
            case "zipstreak" when dist < 220 && level:
                f.Heads = 4;   // hits left in the flurry
                f.LegendTimer2 = 0;
                AddText("ZIP!", Chest(f) + new Vec2(0, -60), 12, f.Color);
                again = 4.5f;
                break;
            case "hexwick" when dist > 60:
                f.Facing = Math.Sign(t.X - f.X);
                var from = Chest(f) + new Vec2(f.Facing * 20, -10);
                var aim = (Chest(t) - from).Normalized;
                Projectiles.Add(new Projectile { Owner = f, Pos = from, Vel = aim * 380, Damage = 4, Knockback = 30, Kind = WeaponShape.NecroStaff, Hex = true });
                Say(f, "Abraca-ribbit!", 0.3f);
                Emit(SoundKind.Fire, 0.4f, f.X);
                again = 4;
                break;
            case "smog":
                SmogCloud(f, new Vec2(t.X, Ground - t.FloorY - 30));
                again = 5;
                break;
            case "mole" when !f.Airborne:
                f.Burrowed = true;
                f.LegendTimer = 2.8f;
                f.PendingBlock = 0;
                Dust(f.X, Ground - f.FloorY, 2.5f);
                AddText("*burrows*", Chest(f) + new Vec2(0, -40), 10, f.Color);
                Emit(SoundKind.Land, 0.6f, f.X);
                return;
        }
        f.LegendTimer = again;
    }

    private void LobAt(Fighter f, Fighter t, WeaponShape kind, float dmg, float speed, float gravity, bool boulder = false)
    {
        var from = new Vec2(f.X + f.Facing * 14 * f.Size, Ground - f.Y - 60 * f.Size);
        var to = Chest(t);
        float time = Math.Max(0.15f, Math.Abs(to.X - from.X) / speed);
        float vy = (to.Y - from.Y - 0.5f * gravity * time * time) / time;
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = from, Vel = new Vec2(Math.Sign(to.X - from.X) * speed, vy), Gravity = gravity,
            Damage = dmg, Knockback = boulder ? 300 : 150, Kind = kind, Boulder = boulder,
        });
        Emit(SoundKind.Throw, 0.5f, f.X);
    }

    private readonly List<(float At, Fighter Who, Fighter Target, float Dmg)> _delayedShots = new();

    private void ShootBullet(Fighter f, Fighter t, float dmg, int delayIndex = 0)
    {
        if (delayIndex > 0) { _delayedShots.Add((Time + delayIndex * 0.09f, f, t, dmg)); return; }
        var from = new Vec2(f.X + f.Facing * 16 * f.Size, Ground - f.Y - 52 * f.Size);
        var aim = (Chest(t) - from).Normalized;
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = from, Vel = aim * 1300 + new Vec2(0, _rng.Range(-40f, 40f)), Damage = dmg, Knockback = 60,
            Kind = WeaponShape.ServicePistol, Bullet = true,
        });
        MuzzleFlash(f, from, Armory.Weapons.First(w => w.Shape == WeaponShape.ServicePistol));
        Emit(SoundKind.Shoot, 0.4f, f.X);
    }

    private void UpdateDelayedShots()
    {
        for (int i = _delayedShots.Count - 1; i >= 0; i--)
        {
            var (at, who, t, dmg) = _delayedShots[i];
            if (Time < at) continue;
            _delayedShots.RemoveAt(i);
            if (who.Alive && t.Targetable) ShootBullet(who, t, dmg);
        }
    }

    private void Slam(Fighter f, float radius, float dmg)
    {
        Dust(f.X, Ground - f.FloorY, 2.5f);
        Dust(f.X - 40, Ground - f.FloorY, 1.5f);
        Dust(f.X + 40, Ground - f.FloorY, 1.5f);
        ShakeScreen(0.3f);
        Emit(SoundKind.Explosion, 0.5f, f.X);
        AddText("SLAM!", Chest(f) + new Vec2(0, -60), 13, f.Color.Darker(0.8f));
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(f, o) || !o.Targetable || o.Airborne || Math.Abs(o.X - f.X) > radius || Math.Abs(o.FloorY - f.FloorY) > 10) continue;
            o.Hp -= dmg * (1 - o.ArmorValue);
            o.LastHitBy = f;
            o.KX += Math.Sign(o.X - f.X) * 300;
            o.SetState(FState.Stunned, 0.6f);
            DamageText(dmg, Chest(o) + new Vec2(0, -30));
            if (o.Hp <= 0) KnockOutFighter(o, f);
        }
    }

    private void SamuraiDash(Fighter f, Fighter t)
    {
        int side = Math.Sign(t.X - f.X);
        var start = Chest(f);
        float x = Math.Clamp(t.X + side * 45 * t.Size, 12, Width - 12);
        for (int i = 0; i < 10; i++) Sparks(Vec2.Lerp(start, new Vec2(x, start.Y), i / 10f), new Rgba(230, 240, 255), 1, 0.2f);
        Rings.Add(new Particle { Pos = Chest(t), Life = 0.25f, MaxLife = 0.25f, Size = 30 });
        f.X = x;
        f.Facing = -side;
        AddText("Iaido!", Chest(f) + new Vec2(0, -60), 12, new Rgba(230, 230, 240));
        var spec = new AttackSpec(0, 0, 0, 17, 160, 0, 0, false, true, 0.2f);
        Resolve(f, t, spec, isProjectile: false, side);
        f.SetState(FState.Recover, 0.35f);
    }

    private void SmokeBlink(Fighter f, Fighter t)
    {
        ShadowPuff(f);
        int side = Math.Sign(t.X - f.X);
        f.X = Math.Clamp(t.X + side * 40 * t.Size, 12, Width - 12);
        f.Facing = -side;
        ShadowPuff(f);
        Say(f, "Over here, dearie.", 0.5f);
    }

    private void CannonShot(Fighter t)
    {
        int from = t.X < Width / 2 ? 1 : -1;
        var pos = new Vec2(from > 0 ? Width + 30 : -30, Ground - Math.Min(Height - 40, 220));
        var to = Chest(t);
        float speed = 520, g = 300;
        float time = Math.Max(0.2f, Math.Abs(to.X - pos.X) / speed);
        float vy = (to.Y - pos.Y - 0.5f * g * time * time) / time;
        Projectiles.Add(new Projectile
        {
            Owner = Boss ?? t, Pos = pos, Vel = new Vec2(-from * speed, vy), Gravity = g, Damage = 16, Knockback = 260,
            Kind = WeaponShape.Sling, Boulder = true, Special = WeaponSpecial.Explode,
        });
        Emit(SoundKind.Explosion, 0.4f, pos.X);
    }

    private void GorgonGaze(Fighter g)
    {
        Rings.Add(new Particle { Pos = Chest(g) + new Vec2(0, -25 * g.Size), Life = 0.4f, MaxLife = 0.4f, Size = 80 });
        int stoned = 0;
        foreach (var o in Fighters)
        {
            if (!Enemies(g, o) || !o.Targetable || Math.Abs(o.X - g.X) > 320) continue;
            bool looking = o.Facing == Math.Sign(g.X - o.X);
            if (!looking || o.State == FState.Dodge) { AddText("looked away!", Chest(o) + new Vec2(0, -50), 8, new Rgba(90, 90, 90)); continue; }
            o.FrozenUntil = Time + 1.8f;
            o.Stone = true;
            o.SetState(FState.Stunned, 1.8f);
            AddText("turned to stone!", Chest(o) + new Vec2(0, -50), 10, new Rgba(120, 120, 120));
            stoned++;
        }
        if (stoned > 0) Emit(SoundKind.Block, 0.7f, g.X);
    }

    private void ShieldWall(Fighter f)
    {
        AddText("SHIELD WALL!", Chest(f) + new Vec2(0, -70), 12, f.Color);
        Rings.Add(new Particle { Pos = Chest(f), Life = 0.5f, MaxLife = 0.5f, Size = 160 });
        foreach (var o in Fighters)
        {
            if (o == f || !o.Alive || Enemies(f, o) || Math.Abs(o.X - f.X) > 170) continue;
            o.InspiredUntil = Time + 5;
            o.Hp = Math.Min(o.MaxHp, o.Hp + 8);
        }
        f.InspiredUntil = Time + 5;
    }

    private void ZipFlurry(Fighter f, float dt)
    {
        f.LegendTimer2 -= dt;
        if (f.LegendTimer2 > 0) return;
        f.LegendTimer2 = 0.12f;
        var t = f.Target;
        if (t == null || !t.Targetable || Math.Abs(t.X - f.X) > 240) { f.Heads = 0; return; }
        // blink to alternate sides of the target and jab
        int side = f.Heads % 2 == 0 ? 1 : -1;
        var old = Chest(f);
        f.X = Math.Clamp(t.X + side * 26 * t.Size, 12, Width - 12);
        f.Facing = -side;
        for (int i = 0; i < 5; i++) Sparks(Vec2.Lerp(old, Chest(f), i / 5f), f.Color, 1, 0.15f);
        var spec = new AttackSpec(0, 0, 0, 5, 40, 0, 0, false, true, 0);
        Resolve(f, t, spec, isProjectile: false, -side);
        f.Heads--;
    }

    private void SmogCloud(Fighter f, Vec2 at)
    {
        for (int i = 0; i < 26; i++)
        {
            float life = _rng.Range(1.2f, 2.2f);
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(_rng.Range(-50f, 50f), _rng.Range(-30f, 30f)), Vel = new Vec2(_rng.Range(-15f, 15f), _rng.Range(-15f, 5f)),
                Life = life, MaxLife = life, Size = _rng.Range(7f, 12f), Color = new Rgba(110, 120, 95, 120),
            });
        }
        foreach (var o in Fighters)
            if (Enemies(f, o) && o.Targetable && Math.Abs(o.X - at.X) < 85 && Math.Abs(Ground - o.Y - 30 - at.Y) < 80)
            {
                o.BlindUntil = Math.Max(o.BlindUntil, Time + 2.5f);
                AddText("*cough*", Chest(o) + new Vec2(0, -50), 9, new Rgba(100, 110, 90));
            }
        Emit(SoundKind.Fire, 0.3f, at.X);
    }

    private void MolePopUp(Fighter f)
    {
        f.Burrowed = false;
        f.LegendTimer = _rng.Range(5f, 7f);
        Dust(f.X, Ground - f.FloorY, 3);
        ShakeScreen(0.25f);
        AddText("POP!", Chest(f) + new Vec2(0, -60), 14, f.Color);
        Emit(SoundKind.Explosion, 0.5f, f.X);
        foreach (var o in Fighters.ToArray())
        {
            if (!Enemies(f, o) || !o.Targetable || Math.Abs(o.X - f.X) > 55 || Math.Abs(o.FloorY - f.FloorY) > 10) continue;
            var spec = new AttackSpec(0, 0, 0, 16, 120, 0, 0.4f, false, false, 0.3f);
            if (Resolve(f, o, spec, isProjectile: false, o.X >= f.X ? 1 : -1) == HitResult.Hit && o.Alive)
            {
                o.Airborne = true; o.VY = 330; o.JumpVX = 0; o.FallStartY = o.Y;
            }
        }
        f.SetState(FState.Recover, 0.4f);
    }

    private void UpdateHydra(Fighter h, float dt)
    {
        h.LegendTimer2 -= dt;
        // each head bites on its own clock
        if (_rng.NextDouble() > dt * h.Heads * 0.55) return;
        var t = Fighters.Where(o => Enemies(h, o) && o.Targetable && Math.Abs(o.X - h.X) < 175 && Math.Abs(o.Y - h.Y) < 80).OrderBy(_ => _rng.Next()).FirstOrDefault();
        if (t == null) return;
        if (_rng.NextDouble() < 0.2)
        {
            var mouth = new Vec2(h.X + Math.Sign(t.X - h.X) * 40, Ground - h.Y - 110);
            Projectiles.Add(new Projectile { Owner = h, Pos = mouth, Vel = (Chest(t) - mouth).Normalized * 330, Damage = 5, Knockback = 40, Kind = WeaponShape.FireStaff, Special = WeaponSpecial.Burn });
            return;
        }
        var spec = new AttackSpec(0, 0, 0, 7, 90, 0, 0, false, true, 0);
        Resolve(h, t, spec, isProjectile: false, Math.Sign(t.X - h.X) == 0 ? 1 : Math.Sign(t.X - h.X));
        Emit(SoundKind.Hit, 0.3f, h.X);
    }

    /// <summary>Legend-specific twists on a blow landing. Returns the damage multiplier; -1 means it passed through.</summary>
    private float LegendDefense(Fighter att, Fighter def, bool isProjectile, Vec2 at, float dmg)
    {
        if (def.Legend is not { } d) return 1;
        switch (d.Key)
        {
            case "cyclops" when !isProjectile && (att.Airborne || att.Plunging || att.Y > def.Y + 25):
                AddText("right in the eye!", at + new Vec2(0, -60), 11, new Rgba(240, 190, 20));
                return 1.6f;
            case "hydra" when dmg >= 10:
                if (def.OnFire(Time) || att.Weapon.Special == WeaponSpecial.Burn) { if (_rng.NextDouble() < 0.5) AddText("cauterised!", at + new Vec2(0, -60), 9, new Rgba(240, 120, 20)); }
                else if (def.LegendTimer2 <= 0 && def.Heads < 7)
                {
                    def.Heads++;
                    def.LegendTimer2 = 3.5f;
                    AddText("it grows another head!", at + new Vec2(0, -70), 10, def.Color.Darker(0.7f));
                }
                return 1;
            case "smog" when _rng.NextDouble() < 0.3:
                AddText("passes through!", at + new Vec2(0, -50), 9, new Rgba(110, 120, 95));
                return -1;
            case "minotaur" when def.State == FState.Stunned:
                return 1.3f;
        }
        return 1;
    }

    /// <summary>A hex bolt landing.</summary>
    private void Hexed(Fighter o)
    {
        if (!o.Alive || o.IsBoss) return;
        o.FrogUntil = Time + 4f;
        o.PendingBlock = 0;
        o.BurstLeft = 0;
        AddText("ribbit!", Chest(o) + new Vec2(0, -40), 11, new Rgba(80, 170, 60));
        Sparks(Chest(o), new Rgba(160, 90, 220), 14);
    }
}
