namespace StickmanBattles.Core;

public enum SiegeKind { Catapult, Ballista, Ram }

/// <summary>A siege engine a raiding team rolls out against the other team's fort.</summary>
public sealed class SiegeEngine
{
    public SiegeKind Kind;
    public int Team;
    public float X;
    public int Facing;
    public float Hp = 70;
    public float Cooldown = 2;
    public float Swing;        // firing animation, 1 just after a shot
    public float Flash;
    public float Wheel;        // wheel rotation
    public float Fade = 1;     // fades away after the raid
    public bool Dead;
    public float HalfWidth => Kind == SiegeKind.Ram ? 30 : 24;
}

public sealed partial class Game
{
    public List<SiegeEngine> Siege { get; } = new();

    private void MaybeRollOutSiege(int team)
    {
        if (!Settings.SiegeWeapons || Forts.Length < 2) return;
        var home = Forts[team];
        bool workshop = HasLandmark(team, LandmarkKind.SiegeWorkshop);
        if (home.Level < 2 && _rng.NextDouble() < 0.6 && !workshop) return; // they need a bit of a fort first
        var kind = (SiegeKind)_rng.Next(3);
        int dir = team == 0 ? 1 : -1;
        Siege.Add(new SiegeEngine { Kind = kind, Team = team, Facing = dir, X = home.X + dir * (home.Width / 2 + 30), Hp = workshop ? 105 : 70 });
        string what = kind switch { SiegeKind.Catapult => "a catapult", SiegeKind.Ballista => "a ballista", _ => "a battering ram" };
        Announce($"The {TeamName(team).ToLowerInvariant()} team rolls out {what}!", TeamColors[team]);
    }

    private void UpdateSiege(float dt)
    {
        foreach (var e in Siege)
        {
            e.Flash -= dt;
            e.Swing = Math.Max(0, e.Swing - dt * 1.5f);
            if (e.Dead || RaidTeam != e.Team || Forts.Length < 2) { e.Fade -= dt * 0.7f; continue; }
            var target = Forts[1 - e.Team];
            float wall = target.X - e.Facing * target.Width / 2;
            float gap = Math.Abs(wall - e.X) - e.HalfWidth;
            float range = e.Kind switch { SiegeKind.Catapult => 380, SiegeKind.Ballista => 460, _ => 4 };
            // It only moves with a crew: a teammate close by pushing it.
            bool crewed = Fighters.Any(f => f.Team == e.Team && f.Alive && !f.IsBoss && Math.Abs(f.X - e.X) < 90 && f.FloorY < 5);
            if (gap > range)
            {
                float speed = (crewed ? 45 : 0) * (e.Kind == SiegeKind.Ram ? 1.3f : 1f);
                e.X += e.Facing * speed * dt;
                e.Wheel += speed * dt / 8;
                continue;
            }
            e.Cooldown -= dt * (crewed ? 1 : 0.5f);
            if (e.Cooldown > 0) continue;
            e.Swing = 1;
            switch (e.Kind)
            {
                case SiegeKind.Catapult:
                {
                    e.Cooldown = 3.8f;
                    var from = new Vec2(e.X - e.Facing * 6, Ground - 46);
                    var aim = new Vec2(target.X + _rng.Range(-10f, 10f), Ground - target.Height * 0.6f);
                    float time = 1.3f, grav = 420;
                    var vel = new Vec2((aim.X - from.X) / time, (aim.Y - from.Y) / time - 0.5f * grav * time);
                    Projectiles.Add(new Projectile { Owner = AnyCrew(e), Pos = from, Vel = vel, Gravity = grav, Damage = 26, Kind = WeaponShape.Sling, Siege = true, Boulder = true });
                    Emit(SoundKind.Throw, 0.5f, e.X);
                    break;
                }
                case SiegeKind.Ballista:
                {
                    e.Cooldown = 2.6f;
                    var from = new Vec2(e.X + e.Facing * 20, Ground - 26);
                    var aim = new Vec2(target.X, Ground - target.Height * 0.4f);
                    var vel = (aim - from).Normalized * 650;
                    Projectiles.Add(new Projectile { Owner = AnyCrew(e), Pos = from, Vel = vel, Gravity = 0, Damage = 16, Kind = WeaponShape.Javelin, Siege = true });
                    Emit(SoundKind.Shoot, 0.6f, e.X);
                    break;
                }
                default:
                    e.Cooldown = 1.7f;
                    DamageFort(target, 15, AnyCrew(e), new Vec2(wall, Ground - 18));
                    Dust(wall, Ground, 1.5f);
                    Emit(SoundKind.HeavyHit, 0.5f, e.X);
                    break;
            }
        }
        Siege.RemoveAll(e => e.Fade <= 0);
    }

    private Fighter AnyCrew(SiegeEngine e) =>
        Fighters.Where(f => f.Team == e.Team && !f.IsBoss).OrderBy(f => Math.Abs(f.X - e.X)).FirstOrDefault() ?? Fighters[0];

    /// <summary>Defenders can smash siege engines with melee blows.</summary>
    private void MeleeHitSiege(Fighter f, AttackSpec spec)
    {
        foreach (var e in Siege)
        {
            if (e.Dead || e.Team == f.Team || f.FloorY > 10) continue;
            float dx = e.X - f.X;
            if (Math.Abs(dx) > spec.Reach + e.HalfWidth || (Math.Abs(dx) > 10 && Math.Sign(dx) != f.Facing)) continue;
            e.Hp -= spec.Damage;
            e.Flash = 0.12f;
            Sparks(new Vec2(e.X - Math.Sign(dx) * e.HalfWidth, Ground - 20), new Rgba(150, 110, 70), 5);
            f.HitLanded = true;
            if (e.Hp <= 0)
            {
                e.Dead = true;
                Explosion(new Vec2(e.X, Ground - 20));
                Announce($"{f.Shown} smashes the {e.Kind.ToString().ToLowerInvariant()}!", f.Color);
                GainXp(f, 10);
            }
        }
    }
}
