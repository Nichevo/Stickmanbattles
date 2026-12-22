namespace StickmanBattles.Core;

/// <summary>A biplane flying over. (Tanks are bosses, jeeps are mounts and mechs are something you wear.)</summary>
public sealed class Plane
{
    public float X, Alt, VX;      // Alt: height above the arena floor
    public bool Bombs;            // drops a few small bombs instead of a supply crate
    public int DropsLeft;
    public float NextDrop;
    public bool Down;             // shot down: spins and crashes
    public float VY, Spin, Phase;
    public bool Gone;
}

/// <summary>
/// v5 vehicles (eras pack): a tank boss you can beat by hitting its hatch or its rear armour, a biplane fly-by,
/// jeeps for a fast ride, and a mech suit that falls from the sky for whoever gets to it first (sci-fi).
/// </summary>
public sealed partial class Game
{
    public List<Plane> Planes { get; } = new();
    private float _tankGun, _tankMg, _tankRam;
    private Fighter? _skyCrew;   // owner of the biplane's bombs: an enemy to every fighter

    // ------------------------------------------------------------------ tank

    public bool SummonTank()
    {
        if (!CanSummon || !Settings.Eras) return false;
        var gun = Armory.Weapons.First(w => w.Shape == WeaponShape.Bazooka) with { Name = "Tank cannon", Damage = 24, ProjectileSpeed = 460, ProjectileGravity = 260, Mag = 0 };
        string name = new[] { "Iron Bertha", "The Rumbler", "Old Rusty", "Sergeant Clank" }[_rng.Next(4)];
        var f = NewBoss(name, new Rgba(96, 108, 64), new Loadout(gun, null), BossKind.Tank, 2.0f, 230 + 80 * Fighters.Count(o => o.Alive));
        f.X = _rng.Next(2) == 0 ? -90 : Width + 90;
        f.Facing = f.X < 0 ? 1 : -1;
        f.SetState(FState.Entering);
        Fighters.Add(f);
        Boss = f;
        _bossSince = Time;
        _tankGun = 3; _tankMg = 2; _tankRam = 0;
        AddText($"TANK: {name}!", new Vec2(Width / 2, Ground - 160), 16, new Rgba(110, 125, 70), life: 2.5f);
        Announce($"A tank rolls in! Hit {name} from behind, or jump up and bash the hatch!", new Rgba(110, 125, 70));
        Emit(SoundKind.Boss, 0.9f, f.X);
        ScareAnimals(f.X, 600);
        return true;
    }

    public bool IsTank(Fighter f) => f.IsBoss && f.BossKind == BossKind.Tank;

    private void UpdateTank(Fighter f, float dt)
    {
        f.StateTime += dt;
        f.HitStop = 0;
        if (f.State == FState.Dead)
        {
            f.DeathTime += dt;
            if (_rng.NextDouble() < dt * 12) Smoke(new Vec2(f.X + _rng.Range(-30f, 30f), Ground - f.Y - 40), dark: true);
            if (_rng.NextDouble() < dt * 6) FlameAt(new Vec2(f.X + _rng.Range(-40f, 40f), Ground - f.Y - 25), 1);
            if (f.DeathTime >= RespawnDelay + 2) OnDeathTimeout(f);
            return;
        }
        f.KX = 0;
        f.Ragdoll = null;
        if (f.State is FState.Hurt or FState.Stunned && f.StateTime > 0.12f) f.SetState(FState.Idle);
        var t = f.Target = Fighters.Where(o => o != f && o.Targetable && Enemies(f, o)).OrderBy(o => Math.Abs(o.X - f.X)).FirstOrDefault();
        float speed = 42;
        f.WalkVX = 0;

        if (Time - _bossSince > 110)
        {
            // Out of fuel (or patience): it trundles off.
            f.Facing = f.X < Width / 2 ? -1 : 1;
            f.WalkVX = f.Facing * speed * 1.4f;
            f.X += f.WalkVX * dt;
            f.WalkPhase += Math.Abs(f.WalkVX) * dt * 0.12f;
            if (f.X < -150 || f.X > Width + 150)
            {
                Announce($"{f.Shown} rumbles off to another battle.", f.Color);
                Fighters.Remove(f);
                if (Boss == f) Boss = null;
            }
            return;
        }
        if (f.State == FState.Entering)
        {
            f.WalkVX = f.Facing * speed * 1.5f;
            if (f.X > 90 && f.X < Width - 90) f.SetState(FState.Idle);
        }
        else if (t != null)
        {
            // Keep a firing distance; turn the hull slowly toward them.
            float d = t.X - f.X;
            int want = Math.Sign(d);
            if (want != 0 && want != f.Facing && f.StateTime > 1.2f) { f.Facing = want; f.StateTime = 0; }
            float dist = Math.Abs(d);
            if (dist > 260) f.WalkVX = Math.Sign(d) * speed;
            else if (dist < 120 && _rng.NextDouble() < 0.5) f.WalkVX = Math.Sign(d) * speed * 1.3f;   // run them over
        }
        f.X = Math.Clamp(f.X + f.WalkVX * dt, f.State == FState.Entering ? -200 : 70, f.State == FState.Entering ? Width + 200 : Width - 70);
        f.WalkPhase += Math.Abs(f.WalkVX) * dt * 0.12f;
        if (Math.Abs(f.WalkVX) > 1 && _rng.NextDouble() < dt * 8) Dust(f.X - f.Facing * 50, Ground - f.FloorY, 0.8f);
        if (f.Hp < f.MaxHp * 0.5f && _rng.NextDouble() < dt * 6) Smoke(new Vec2(f.X - f.Facing * 20, Ground - f.Y - 50), dark: true);
        if (t == null || f.State == FState.Entering) return;

        // Main gun: a slow, heavy shell.
        var muzzle = TankMuzzle(f);
        var aimAt = new Vec2(t.X + (t.WalkVX + t.KX * 0.3f) * 0.4f, Ground - t.Y - 30 * t.Size);
        f.AimAngle = TankAim(muzzle, aimAt, 460, 260, out var vel);
        _tankGun -= dt;
        if (_tankGun <= 0 && Math.Sign(aimAt.X - f.X) == f.Facing)
        {
            _tankGun = _rng.Range(3.2f, 4.4f);
            Projectiles.Add(new Projectile
            {
                Owner = f, Pos = muzzle, Vel = vel + new Vec2(0, _rng.Range(-25f, 25f)), Gravity = 260,
                Damage = 24, Knockback = 320, Kind = WeaponShape.Bazooka, Special = WeaponSpecial.Explode,
            });
            MuzzleFlash(f, muzzle, f.Weapon);
            Emit(SoundKind.Explosion, 0.5f, f.X);
        }
        // Hull machine gun: short bursts at anyone close.
        _tankMg -= dt;
        if (_tankMg <= 0 && Math.Abs(t.X - f.X) < 300 && Math.Sign(t.X - f.X) == f.Facing)
        {
            _tankMg = _rng.Range(2.2f, 3.2f);
            var mg = new Vec2(f.X + f.Facing * 46, Ground - f.Y - 22);
            for (int i = 0; i < 4; i++)
            {
                var aim = (new Vec2(t.X, Ground - t.Y - 40 * t.Size) - mg).Normalized;
                Projectiles.Add(new Projectile
                {
                    Owner = f, Pos = mg - aim * (i * 26), Vel = aim * 1300 + new Vec2(0, _rng.Range(-60f, 60f)),
                    Damage = 3, Knockback = 20, Kind = WeaponShape.ModernRifle, Bullet = true,
                });
            }
            Emit(SoundKind.Shoot, 0.35f, f.X);
        }
        // Treads: anyone right in front gets shoved aside.
        _tankRam -= dt;
        if (_tankRam <= 0 && Math.Abs(f.WalkVX) > 1)
            foreach (var o in Fighters)
            {
                if (!Enemies(f, o) || !o.Targetable || o.Airborne || Math.Abs(o.FloorY - f.FloorY) > 10) continue;
                float dx = (o.X - f.X) * f.Facing;
                if (dx < 30 || dx > 70) continue;
                _tankRam = 0.8f;
                var spec = new AttackSpec(0, 0, 0, 8, 380, 0, 0.45f, false, false, 0.5f);
                Resolve(f, o, spec, isProjectile: false, f.Facing);
                AddText("run over!", new Vec2(o.X, Ground - o.Y - 80), 9, new Rgba(110, 125, 70));
            }
    }

    private static Vec2 TurretOf(Game g, Fighter f) => new(f.X - f.Facing * 4, g.Ground - f.Y - 46);
    private Vec2 TankMuzzle(Fighter f) => TurretOf(this, f) + Vec2.Polar(f.Facing > 0 ? f.AimAngle : MathF.PI - f.AimAngle, 44);

    /// <summary>Barrel elevation (radians, negative = up) for a lob that lands on 'to'.</summary>
    private static float TankAim(Vec2 from, Vec2 to, float speed, float gravity, out Vec2 vel)
    {
        float dx = to.X - from.X;
        float time = Math.Max(0.1f, Math.Abs(dx) / speed);
        float vy = (to.Y - from.Y - 0.5f * gravity * time * time) / time;
        vel = new Vec2(Math.Sign(dx == 0 ? 1 : dx) * speed, vy);
        return Math.Clamp(MathF.Atan2(vy, speed), -0.7f, 0.25f);
    }

    /// <summary>The tank's armour: thick in front, weaker behind, and the hatch on top is its weak spot.</summary>
    private float TankArmor(Fighter att, Fighter tank, bool isProjectile, Projectile? proj, Vec2 at)
    {
        if (proj?.Special == WeaponSpecial.Explode) return 1.2f;
        if (proj is { Bullet: true } || proj?.Kind is WeaponShape.Bow or WeaponShape.Crossbow or WeaponShape.Sling)
        {
            if (_rng.NextDouble() < 0.3) AddText("plink", at + new Vec2(0, -20), 8, new Rgba(120, 120, 120));
            return 0.3f;
        }
        if (isProjectile) return 0.8f;
        if (att.Airborne || att.Plunging || att.Y > tank.Y + 20)
        {
            AddText("HATCH!", at + new Vec2(0, -40), 11, new Rgba(240, 190, 20));
            return 2.2f;
        }
        if (Math.Sign(att.X - tank.X) == -tank.Facing)
        {
            if (_rng.NextDouble() < 0.4) AddText("rear armour!", at + new Vec2(0, -40), 9, new Rgba(200, 150, 40));
            return 1.6f;
        }
        return 0.7f;
    }

    private void Smoke(Vec2 at, bool dark = false)
    {
        float life = _rng.Range(0.8f, 1.5f);
        Particles.Add(new Particle
        {
            Pos = at, Vel = new Vec2(_rng.Range(-12f, 12f), _rng.Range(-45f, -25f)),
            Life = life, MaxLife = life, Size = _rng.Range(4f, 7f),
            Color = dark ? new Rgba(60, 58, 55, 140) : new Rgba(200, 200, 200, 120),
        });
    }

    // ------------------------------------------------------------------ biplane

    public bool SummonPlane()
    {
        if (!Settings.Eras || Height < 170 || Planes.Count > 0) return false;
        int dir = _rng.Next(2) == 0 ? 1 : -1;
        bool bombs = _rng.NextDouble() < 0.35;
        Planes.Add(new Plane
        {
            X = dir > 0 ? -80 : Width + 80, Alt = Math.Clamp(Height - 70, 120, 320), VX = dir * _rng.Range(150f, 190f),
            Bombs = bombs, DropsLeft = bombs ? 3 : 1, NextDrop = _rng.Range(0.25f, 0.45f),
        });
        Announce(bombs ? "A biplane! Heads up, it's dropping bombs!" : "A biplane drops by with supplies.", new Rgba(170, 60, 40));
        Emit(SoundKind.Fire, 0.3f, Width / 2);
        return true;
    }

    private void UpdatePlanes(float dt)
    {
        foreach (var p in Planes)
        {
            p.Phase += dt;
            if (p.Down)
            {
                p.VY += 300 * dt;
                p.Alt -= p.VY * dt;
                p.X += p.VX * 0.7f * dt;
                p.Spin += dt * 4 * Math.Sign(p.VX);
                if (_rng.NextDouble() < dt * 40) Smoke(new Vec2(p.X, Ground - p.Alt), dark: true);
                if (_rng.NextDouble() < dt * 20) FlameAt(new Vec2(p.X, Ground - p.Alt), 1);
                float floor = SupportAt(p.X, p.Alt + 5);
                if (p.Alt <= floor + 4)
                {
                    var at = new Vec2(p.X, Ground - floor - 6);
                    Explosion(at);
                    FlameAt(at, 12);
                    BlastTerrain(at);
                    ScareAnimals(p.X, 300);
                    AddText("CRASH!", at + new Vec2(0, -40), 14, new Rgba(220, 80, 30), life: 1.4f);
                    p.Gone = true;
                }
                continue;
            }
            p.X += p.VX * dt;
            if (_rng.NextDouble() < dt * 18) Smoke(new Vec2(p.X - Math.Sign(p.VX) * 30, Ground - p.Alt + 4));
            float frac = p.VX > 0 ? p.X / Width : 1 - p.X / Width;
            if (p.DropsLeft > 0 && frac >= p.NextDrop)
            {
                p.DropsLeft--;
                p.NextDrop = frac + _rng.Range(0.1f, 0.18f);
                var at = new Vec2(p.X, Ground - p.Alt + 10);
                if (p.Bombs)
                {
                    _skyCrew ??= NewBoss("biplane", new Rgba(170, 60, 40), new Loadout(Armory.Weapons[0], null), BossKind.Brute, 1, 1);
                    Projectiles.Add(new Projectile
                    {
                        Owner = _skyCrew, Pos = at, Vel = new Vec2(p.VX * 0.5f, 20), Gravity = 600,
                        Damage = 14, Knockback = 200, Kind = WeaponShape.Bomb, Special = WeaponSpecial.Explode,
                    });
                }
                else if (Tournament == null) Pickups.Add(new Pickup { Pos = at, Loadout = Armory.RandomLoadout(_rng, null, Settings.SciFi, Settings.Enchanted, Settings.Eras), Chest = true, Life = 45 });
            }
            if (p.X < -150 || p.X > Width + 150) p.Gone = true;
        }
        Planes.RemoveAll(p => p.Gone);
    }

    /// <summary>The god hand's bolt brings a biplane down.</summary>
    private bool SmitePlane(Vec2 at)
    {
        foreach (var p in Planes)
            if (!p.Down && Math.Abs(p.X - at.X) < 45 && Math.Abs(Ground - p.Alt - at.Y) < 45)
            {
                p.Down = true;
                Sparks(new Vec2(p.X, Ground - p.Alt), new Rgba(180, 220, 255), 16, 1.2f);
                AddText("shot down!", new Vec2(p.X, Ground - p.Alt - 30), 11, new Rgba(220, 80, 30));
                Emit(SoundKind.Zap, 0.9f, p.X);
                return true;
            }
        return false;
    }

    // ------------------------------------------------------------------ jeep

    private static readonly Rgba[] JeepColors = { new(96, 108, 64), new(160, 140, 95), new(70, 80, 60) };

    /// <summary>A jeep comes tearing in and picks someone up (a gunner, if there is one).</summary>
    public bool SummonJeep()
    {
        if (!Settings.Eras || !Settings.Mounts) return false;
        var who = Fighters.Where(f => f.Alive && !f.IsBoss && f.Horse == null && f.MechHp <= 0 && !f.Airborne && f.Y < 5)
            .OrderByDescending(f => f.Weapon.Ranged ? 1 : 0).ThenBy(_ => _rng.Next()).FirstOrDefault();
        if (who == null) return false;
        int from = who.X < Width / 2 ? -1 : 1;
        Animals.Add(new Animal
        {
            Kind = AnimalKind.Jeep, X = from < 0 ? -70 : Width + 70, Y = 0, FloorY = 0, Facing = -from, Color = JeepColors[_rng.Next(JeepColors.Length)],
            Life = 14, TargetX = who.X, State = AnimalState.Run,
        });
        Announce($"A jeep tears in to pick up {who.Shown}!", new Rgba(110, 125, 70));
        return true;
    }

    private void UpdateJeep(Animal j, float dt)
    {
        j.Phase += Math.Abs(j.VX) * dt * 0.1f;
        if (j.Y > 0) j.Y = Math.Max(SupportAt(j.X, j.Y), j.Y - 300 * dt);
        if (j.State == AnimalState.Run)
        {
            float d = j.TargetX - j.X;
            j.Facing = Math.Sign(d) == 0 ? j.Facing : Math.Sign(d);
            j.VX = Math.Abs(d) < 25 ? 0 : j.Facing * 280;
            if (j.VX == 0) j.Set(AnimalState.Idle);
        }
        else if (j.State == AnimalState.Flee) j.VX = j.Facing * 260;
        else j.VX *= MathF.Exp(-2.5f * dt);   // rolls to a stop
        j.X += j.VX * dt;
        if (Math.Abs(j.VX) > 60 && _rng.NextDouble() < dt * 10) Dust(j.X - j.Facing * 20, Ground - j.Y, 0.7f);
        if (j.State == AnimalState.Flee) { if (j.X < -100 || j.X > Width + 100) j.Gone = true; return; }
        j.Life -= dt;
        if (j.Life <= 0 || !Settings.Mounts) { j.Set(AnimalState.Flee); j.Facing = j.X < Width / 2 ? -1 : 1; return; }
        if (j.State == AnimalState.Idle && j.StateTime < 0.6f) return;
        foreach (var f in Fighters)
        {
            if (!f.Alive || f.IsBoss || f.Horse != null || f.MechHp > 0 || f.Airborne) continue;
            if (Math.Abs(f.X - j.X) > (j.State == AnimalState.Run ? 50 : 32) || Math.Abs(f.FloorY - j.Y) > 8) continue;
            if (f.State is not (FState.Idle or FState.Block)) continue;
            f.Horse = j.Color;
            f.Jeep = true;
            j.Gone = true;
            AddText($"{f.Shown} jumps in!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 9, f.Color, life: 1.3f);
            Emit(SoundKind.Jump, 0.3f, f.X);
            return;
        }
    }

    // ------------------------------------------------------------------ mech suit

    public const float MechSizeMul = 1.45f, MechArmor = 160f;

    /// <summary>An empty mech suit drops out of the sky beside someone. First to reach it climbs in.</summary>
    public bool SummonMech()
    {
        if (!Settings.SciFi || Animals.Any(a => a.Kind == AnimalKind.MechSuit) || Fighters.Any(f => f.MechHp > 0)) return false;
        var near = Fighters.Where(f => f.Alive && !f.IsBoss && f.Horse == null).OrderBy(_ => _rng.Next()).FirstOrDefault();
        if (near == null) return false;
        float x = Math.Clamp(near.X + _rng.Range(-70f, 70f), 40, Width - 40);
        float floor = SupportAt(x, near.FloorY + 1);
        Animals.Add(new Animal
        {
            Kind = AnimalKind.MechSuit, X = x, Y = Math.Max(floor + 200, Height + 60), FloorY = floor, Facing = _rng.Next(2) == 0 ? 1 : -1,
            Life = 25, State = AnimalState.Fly, Color = new Rgba(150, 160, 175),
        });
        Announce("A mech suit is dropping in! First one there gets to drive it!", new Rgba(60, 170, 230));
        return true;
    }

    private void UpdateMechSuit(Animal m, float dt)
    {
        if (m.State == AnimalState.Fly)
        {
            m.VY = Math.Min(m.VY + 500 * dt, 420);
            m.Y -= m.VY * dt;
            if (m.Y - m.FloorY < 60) { m.VY *= MathF.Exp(-8 * dt); if (_rng.NextDouble() < dt * 30) FlameAt(new Vec2(m.X, Ground - m.Y + 4), 1); }
            if (m.Y <= m.FloorY)
            {
                m.Y = m.FloorY;
                m.Set(AnimalState.Idle);
                Dust(m.X, Ground - m.Y, 2);
                Emit(SoundKind.Land, 0.8f, m.X);
            }
            return;
        }
        m.Life -= dt;
        if (m.Life <= 0 || !Settings.SciFi) { Sparks(new Vec2(m.X, Ground - m.Y - 40), new Rgba(140, 220, 255), 14); m.Gone = true; return; }
        foreach (var f in Fighters)
        {
            if (!f.Alive || f.IsBoss || f.Horse != null || f.MechHp > 0 || f.Airborne) continue;
            if (Math.Abs(f.X - m.X) > 30 || Math.Abs(f.FloorY - m.Y) > 8) continue;
            EnterMech(f);
            m.Gone = true;
            return;
        }
    }

    private void EnterMech(Fighter f)
    {
        f.MechSize = f.Size;
        f.Size *= MechSizeMul;
        f.MechHp = f.MechMax = MechArmor;
        f.MechGun = 2.5f;
        AddText($"{f.Shown} climbs into the mech!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 10, f.Color, life: 1.6f);
        Say(f, "Now we're talking!", 0.6f);
        Emit(SoundKind.LevelUp, 0.5f, f.X);
    }

    private void ExitMech(Fighter f, bool wrecked)
    {
        if (f.MechMax <= 0) return;
        f.Size = f.MechSize > 0 ? f.MechSize : 1;
        f.MechHp = f.MechMax = 0;
        if (!wrecked) return;
        var at = new Vec2(f.X, Ground - f.Y - 30);
        Explosion(at);
        Sparks(at, new Rgba(140, 220, 255), 20, 1.3f);
        AddText("EJECT!", at + new Vec2(0, -50), 12, new Rgba(60, 170, 230), life: 1.2f);
        if (f.Alive && f.Y <= f.FloorY + 1)
        {
            f.Airborne = true; f.VY = 330; f.JumpVX = 0; f.FallStartY = f.Y;
        }
    }

    /// <summary>The mech's shoulder rockets.</summary>
    private void UpdateMechPilot(Fighter f, float dt)
    {
        if (f.MechHp <= 0) return;
        if (_rng.NextDouble() < dt * 3) Sparks(new Vec2(f.X - f.Facing * 8 * f.Size, Ground - f.Y - 60 * f.Size), new Rgba(140, 220, 255), 1, 0.2f);
        f.MechGun -= dt;
        var t = f.Target;
        if (f.MechGun > 0 || t == null || !t.Targetable || f.State is FState.Stunned or FState.Dead) return;
        if (Math.Abs(t.X - f.X) < 90 || Math.Sign(t.X - f.X) != f.Facing) return;
        f.MechGun = _rng.Range(4f, 6f);
        var from = new Vec2(f.X - f.Facing * 6 * f.Size, Ground - f.Y - 66 * f.Size);
        var to = new Vec2(t.X, Ground - t.Y - 40 * t.Size);
        float speed = 420;
        float time = Math.Max(0.1f, Math.Abs(to.X - from.X) / speed);
        float vy = (to.Y - from.Y - 0.5f * 120 * time * time) / time;
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = from, Vel = new Vec2(Math.Sign(to.X - from.X) * speed, vy), Gravity = 120,
            Damage = 15, Knockback = 220, Kind = WeaponShape.Bazooka, Special = WeaponSpecial.Explode,
        });
        Emit(SoundKind.Shoot, 0.4f, f.X);
    }
}
