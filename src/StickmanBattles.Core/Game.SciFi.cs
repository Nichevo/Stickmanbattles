namespace StickmanBattles.Core;

/// <summary>
/// The sci-fi set: plasma blades that bat bolts back, laser guns, robot fighters, a robot boss and little
/// helper drones that hover over their owner and take pot shots. All of it goes away with Settings.SciFi off.
/// </summary>
public sealed partial class Game
{
    private float _robotGun = 2;

    /// <summary>Drawn with a metal head and bolts at the joints.</summary>
    public bool IsRobot(Fighter f) => Settings.SciFi && (f.Record.Robot || (f.IsBoss && f.BossKind == BossKind.Robot));

    /// <summary>A plasma blade that blocks a laser bolt or an arrow sends it straight back.</summary>
    private bool TryDeflect(Projectile p, Fighter o)
    {
        if (o.Weapon.Shape != WeaponShape.PlasmaBlade || p.Siege || p.Boulder) return false;
        if (p.Kind is not (WeaponShape.LaserPistol or WeaponShape.LaserRifle or WeaponShape.Bow or WeaponShape.Crossbow)) return false;
        int back = -Math.Sign(p.Vel.X);
        if (back == 0) back = o.Facing;
        float speed = Math.Max(500, Math.Abs(p.Vel.X));
        p.Vel = new Vec2(back * speed, -20 - Math.Abs(p.Vel.Y) * 0.2f);
        p.Pos = new Vec2(o.X + back * 16 * o.Size, p.Pos.Y);
        p.Owner = o;
        p.Damage *= 0.8f;
        AddText("deflected!", p.Pos + new Vec2(0, -24), 9, new Rgba(90, 200, 255));
        Sparks(p.Pos, new Rgba(140, 220, 255), 8);
        return true;
    }

    // ------------------------------------------------------------------ robot boss

    /// <summary>A big clanking robot with a plasma blade that zaps people from its eye.</summary>
    public bool SummonRobot()
    {
        if (!CanSummon || !Settings.SciFi) return false;
        var blade = Armory.Weapons.First(w => w.Shape == WeaponShape.PlasmaBlade) with { Name = "Mega plasma blade", Damage = 22, Windup = 0.42f, Recovery = 0.5f };
        string name = new[] { "Clankatron 3000", "The Iron Tinker", "Boltbreaker Mk. VII" }[_rng.Next(3)];
        var f = NewBoss(name, new Rgba(140, 150, 165), new Loadout(blade, null), BossKind.Robot, 2.0f, 200 + 80 * Fighters.Count(o => o.Alive));
        f.X = _rng.Next(2) == 0 ? -60 : Width + 60;
        f.Facing = f.X < 0 ? 1 : -1;
        f.SetState(FState.Entering);
        Fighters.Add(f);
        Boss = f;
        _bossSince = Time;
        _robotGun = 3;
        AddText($"ROBOT: {name}!", new Vec2(Width / 2, Ground - 160), 16, new Rgba(60, 170, 230), life: 2.5f);
        Announce($"Beep boop. {name} has come to tidy up. Everyone, together!", new Rgba(60, 170, 230));
        Emit(SoundKind.Boss, 0.9f, f.X);
        ScareAnimals(f.X, 500);
        return true;
    }

    /// <summary>Every couple of seconds the robot boss fires a laser from its eye at whoever it is fighting.</summary>
    private void UpdateRobotBoss(float dt)
    {
        if (Boss is not { BossKind: BossKind.Robot } r || !r.Alive || r.State is FState.Entering or FState.Stunned) return;
        _robotGun -= dt;
        var t = r.Target;
        if (_robotGun > 0 || t == null || !t.Targetable) return;
        _robotGun = _rng.Range(1.6f, 2.6f);
        var eye = new Vec2(r.X + r.Facing * 4 * r.Size, Ground - r.Y - 71 * r.Size);
        var aim = new Vec2(t.X, Ground - t.Y - 45 * t.Size) - eye;
        if (aim.Length < 30 || Math.Sign(aim.X) != r.Facing) return;
        Projectiles.Add(new Projectile
        {
            Owner = r, Pos = eye, Vel = aim.Normalized * 900, Damage = 10, Knockback = 80, Kind = WeaponShape.LaserRifle,
        });
        Emit(SoundKind.Fire, 0.3f, r.X);
    }

    // ------------------------------------------------------------------ drones

    private bool HasDrone(Fighter f) => Animals.Any(a => a.Kind == AnimalKind.Drone && a.Owner == f && !a.Gone);

    private void MaybeBringDrone(Fighter f)
    {
        if (!Settings.SciFi || !Settings.Companions || f.IsBoss || HasDrone(f)) return;
        double chance = IsRobot(f) ? 0.45 : f.Weapon.SciFi ? 0.3 : 0;
        if (_rng.NextDouble() < chance) GiveDrone(f);
    }

    /// <summary>A little hovering helper bot that follows its owner and takes pot shots at its enemies.</summary>
    public void GiveDrone(Fighter f)
    {
        if (HasDrone(f) || !f.Alive || f.IsBoss) return;
        var d = new Animal
        {
            Kind = AnimalKind.Drone, Owner = f, X = f.X - f.Facing * 30, Y = f.Y + 140, Facing = f.Facing,
            Color = new Rgba(150, 160, 175), Cooldown = 2, Hp = 1,
        };
        d.Set(AnimalState.Fly);
        Animals.Add(d);
        if (f.State != FState.Entering)
            AddText($"{f.Shown} launches a drone!", new Vec2(f.X, Ground - f.Y - f.Height - 30), 9, f.Color, life: 1.6f);
    }

    private void UpdateDrone(Animal a, float dt)
    {
        a.Phase += dt;
        var o = a.Owner;
        if (o == null || !o.Alive || !Settings.SciFi || !Settings.Companions)
        {
            // owner down: zip away off the top of the screen
            a.Owner = null;
            a.Y += 160 * dt;
            a.X += a.Facing * 90 * dt;
            if (a.Y > Height + 60) a.Gone = true;
            return;
        }
        // hover just behind the owner's shoulder, bobbing
        float tx = o.X - o.Facing * 30 * o.Size, ty = o.Y + o.Height * 0.85f + MathF.Sin(a.Phase * 3) * 5;
        a.X += (tx - a.X) * Math.Min(1, dt * 3.5f);
        a.Y += (ty - a.Y) * Math.Min(1, dt * 3.5f);
        var t = o.Target;
        a.Facing = t != null ? Math.Sign(t.X - a.X) is 0 ? 1 : Math.Sign(t.X - a.X) : o.Facing;
        if (a.Cooldown > 0 || t == null || !t.Targetable || !Enemies(o, t) || Math.Abs(t.X - a.X) > 380) return;
        a.Cooldown = _rng.Range(2.2f, 3.4f);
        var from = new Vec2(a.X + a.Facing * 8, Ground - a.Y);
        var aim = new Vec2(t.X, Ground - t.Y - 40 * t.Size) - from;
        Projectiles.Add(new Projectile { Owner = o, Pos = from, Vel = aim.Normalized * 850, Damage = 4, Knockback = 30, Kind = WeaponShape.LaserPistol });
        Emit(SoundKind.Fire, 0.15f, a.X);
    }
}
