namespace StickmanBattles.Core;

public enum BossKind { Brute, Giant, Dragon, Robot, Alien }

/// <summary>Rare world events: a giant or a dragon that everyone has to team up against.</summary>
public sealed partial class Game
{
    private float _monsterTimer = 240;

    private Fighter NewBoss(string name, Rgba color, Loadout loadout, BossKind kind, float size, float hp)
    {
        var rec = new FighterRecord { Name = "boss", DisplayName = name };
        var f = new Fighter("boss", color, rec, new Brain(new BrainData(), new Random(_rng.Next())), loadout)
        {
            IsBoss = true, Size = size, Team = -1, LevelBonuses = false, BossKind = kind,
        };
        f.BossHp = hp;
        f.Hp = f.MaxHp;
        f.LastCombatTime = Time;
        return f;
    }

    private bool CanSummon => Boss == null && Tournament == null && Saucer == null;

    /// <summary>A huge giant with a tree-trunk club. Its heavy blows shake the ground.</summary>
    public bool SummonGiant()
    {
        if (!CanSummon) return false;
        var club = Armory.Weapons.First(w => w.Shape == WeaponShape.Warhammer) with { Name = "Giant club", Damage = 26, Windup = 0.7f, Recovery = 0.7f };
        string name = new[] { "Grond the Giant", "Old Boulderfist", "Hilltop Hagar" }[_rng.Next(3)];
        var f = NewBoss(name, new Rgba(120, 100, 70), new Loadout(club, null), BossKind.Giant, 2.3f, 220 + 90 * Fighters.Count(o => o.Alive));
        f.X = _rng.Next(2) == 0 ? -60 : Width + 60;
        f.Facing = f.X < 0 ? 1 : -1;
        f.SetState(FState.Entering);
        Fighters.Add(f);
        Boss = f;
        _bossSince = Time;
        AddText($"A GIANT: {name}!", new Vec2(Width / 2, Ground - 160), 16, f.Color, life: 2.5f);
        Announce($"The ground shakes... {name} is here! Everyone, together!", f.Color);
        Emit(SoundKind.Boss, 0.9f, f.X);
        ScareAnimals(f.X, 500);
        return true;
    }

    /// <summary>A dragon that circles overhead, breathes fire and swoops down. Hit it when it comes low.</summary>
    public bool SummonDragon()
    {
        if (!CanSummon || Height < 170) return false;
        var fire = Armory.Weapons.First(w => w.Shape == WeaponShape.FireStaff);
        string name = new[] { "Scorchwing", "Emberclaw", "Old Smoky" }[_rng.Next(3)];
        var color = _rng.Next(2) == 0 ? new Rgba(170, 40, 30) : new Rgba(40, 120, 60);
        var f = NewBoss(name, color, new Loadout(fire, null), BossKind.Dragon, 1.8f, 160 + 70 * Fighters.Count(o => o.Alive));
        f.X = _rng.Next(2) == 0 ? -80 : Width + 80;
        f.Facing = f.X < 0 ? 1 : -1;
        f.Y = f.FloorY = DragonCruise;
        f.FloorY = 0;
        f.SetState(FState.Idle);
        f.DragonPhase = 0;
        f.DragonTimer = 3;
        Fighters.Add(f);
        Boss = f;
        _bossSince = Time;
        AddText($"DRAGON: {name}!", new Vec2(Width / 2, Ground - 160), 16, color, life: 2.5f);
        Announce($"A dragon! {name} circles overhead!", color);
        Emit(SoundKind.Boss, 0.9f, f.X);
        ScareAnimals(Width / 2, 2000);
        return true;
    }

    private float DragonCruise => Math.Clamp(Height - 90, 80, 280);

    private void UpdateMonsters(float dt)
    {
        UpdateRobotBoss(dt);
        UpdateInvasion(dt);
        if (Settings.WorldEvents != EventRate.Off && CanSummon && Time > 60)
        {
            _monsterTimer -= dt * (Settings.WorldEvents switch { EventRate.Rare => 0.5f, EventRate.Often => 2f, _ => 1f });
            if (_monsterTimer <= 0)
            {
                _monsterTimer = _rng.Range(300f, 600f);
                int pick = _rng.Next(4);
                if (pick == 3 && StartInvasion()) { }
                else if (pick == 2 && SummonRobot()) { }
                else if (pick == 0 || !SummonDragon()) SummonGiant();
            }
        }
    }

    /// <summary>The giant's heavy blow lands: a shockwave knocks everyone nearby off their feet.</summary>
    private void GiantStomp(Fighter g)
    {
        float x = g.X + g.Facing * g.Reach * 0.8f;
        Dust(x, Ground - g.FloorY, 3);
        Dust(x - 40, Ground - g.FloorY, 2);
        Dust(x + 40, Ground - g.FloorY, 2);
        Emit(SoundKind.Explosion, 0.5f, x);
        foreach (var o in Fighters)
        {
            if (o == g || !o.Targetable || o.Airborne || Math.Abs(o.X - x) > 150 || Math.Abs(o.FloorY - g.FloorY) > 10) continue;
            o.Hp -= 5;
            o.KX += Math.Sign(o.X - x) * 260;
            o.SetState(FState.Stunned, 0.55f);
            DamageText(5, new Vec2(o.X, Ground - o.Y - o.Height - 10));
            if (o.Hp <= 0) KnockOutFighter(o, g);
        }
        foreach (var a in Animals) if (Math.Abs(a.X - x) < 200) Scatter(a, a.X >= x ? 1 : -1);
    }

    // ------------------------------------------------------------------ dragon

    private void UpdateDragon(Fighter d, float dt)
    {
        d.StateTime += dt;
        if (d.State == FState.Dead)
        {
            d.DeathTime += dt;
            d.VY -= 500 * dt;
            d.Y = Math.Max(0, d.Y + d.VY * dt);
            if (d.DeathTime >= RespawnDelay + 1) OnDeathTimeout(d);
            return;
        }
        d.KX = 0;
        if (d.State is FState.Hurt or FState.Stunned && d.StateTime > 0.15f) d.SetState(FState.Idle);
        var target = Fighters.Where(o => o != d && o.Targetable).OrderBy(o => Math.Abs(o.X - d.X)).FirstOrDefault();
        float cruise = DragonCruise;
        d.DragonTimer -= dt;
        d.WalkPhase += dt * 6;

        // Leaving: after a while it gets bored and flies off.
        if (Time - _bossSince > 100)
        {
            d.Facing = d.X < Width / 2 ? -1 : 1;
            d.X += d.Facing * 220 * dt;
            d.Y += 80 * dt;
            if (d.X < -150 || d.X > Width + 150)
            {
                Announce($"{d.Shown} flies away to find easier prey.", d.Color);
                Fighters.Remove(d);
                Boss = null;
            }
            return;
        }

        switch (d.DragonPhase)
        {
            case 0: // circling: fly back and forth up high
            {
                d.Y += (cruise - d.Y) * Math.Min(1, dt * 1.5f);
                d.X += d.Facing * 150 * dt;
                if ((d.X > Width - 60 && d.Facing > 0) || (d.X < 60 && d.Facing < 0)) d.Facing = -d.Facing;
                if (d.DragonTimer <= 0 && target != null)
                {
                    d.DragonPhase = _rng.NextDouble() < 0.55 ? 1 : 2;
                    d.DragonTimer = d.DragonPhase == 1 ? 1.4f : 2.2f;
                    d.DragonHit.Clear();
                    if (d.DragonPhase == 2) d.Facing = target.X >= d.X ? 1 : -1;
                }
                break;
            }
            case 1: // hover and breathe fire down at someone
            {
                d.Y += (cruise - d.Y) * Math.Min(1, dt * 1.5f);
                if (target != null) d.Facing = target.X >= d.X ? 1 : -1;
                d.Breathing = true;
                if (target != null && _rng.NextDouble() < dt * 9)
                {
                    var mouth = DragonMouth(d);
                    var aim = new Vec2(target.X + _rng.Range(-25f, 25f), Ground - target.Y - 30) - mouth;
                    Projectiles.Add(new Projectile
                    {
                        Owner = d, Pos = mouth, Vel = aim.Normalized * 330, Gravity = 0, Damage = 5, Knockback = 40,
                        Kind = WeaponShape.FireStaff, Special = WeaponSpecial.Burn,
                    });
                    if (_rng.NextDouble() < 0.3) Emit(SoundKind.Fire, 0.3f, d.X);
                }
                if (d.DragonTimer <= 0) EndDragonMove(d);
                break;
            }
            case 2: // swoop: dive low across the arena, bowling people over
            {
                float k = 1 - MathUtil.Clamp01(d.DragonTimer / 2.2f);
                float low = 22;
                d.Y = MathUtil.Lerp(cruise, low, MathF.Sin(MathF.PI * k));
                d.X += d.Facing * 330 * dt;
                d.X = Math.Clamp(d.X, -40, Width + 40);
                if (d.Y < 60)
                {
                    foreach (var o in Fighters)
                    {
                        if (o == d || !o.Targetable || d.DragonHit.Contains(o) || Math.Abs(o.X - d.X) > 45 * d.Size || o.Y > d.Y + 50) continue;
                        d.DragonHit.Add(o);
                        var spec = new AttackSpec(0, 0, 0, 11, 300, 0, 0, false, false, 0);
                        Resolve(d, o, spec, isProjectile: false, dir: d.Facing);
                    }
                }
                if (d.DragonTimer <= 0) EndDragonMove(d);
                break;
            }
        }
    }

    private void EndDragonMove(Fighter d)
    {
        d.DragonPhase = 0;
        d.Breathing = false;
        d.DragonTimer = _rng.Range(2.5f, 4.5f);
        if (d.X < 60) d.Facing = 1;
        if (d.X > Width - 60) d.Facing = -1;
    }

    public Vec2 DragonMouth(Fighter d) => new(d.X + d.Facing * 40 * d.Size, Ground - d.Y - 34 * d.Size);
}
