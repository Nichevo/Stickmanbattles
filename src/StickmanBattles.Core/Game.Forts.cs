namespace StickmanBattles.Core;

/// <summary>A team's little fort at its end of the arena. It grows as the team wins and can be raided.</summary>
public sealed class Fort
{
    public int Team;
    public float X;
    public int Level = 1;          // 1 palisade, 2 stone wall, 3 tower, 4 castle
    public float Hp;
    public float Progress;         // building towards the next level
    public float Flash;
    public float Width => 42 + Level * 10;
    public float Height => Level switch { 1 => 30, 2 => 38, 3 => 60, _ => 78 };
    public float MaxHp => 60 + 35 * Level;
}

public sealed partial class Game
{
    public Fort[] Forts { get; private set; } = Array.Empty<Fort>();
    public int RaidTeam { get; private set; } = -1;
    private float _raidUntil, _raidTimer = 45;
    private readonly int[] _fortKOs = new int[2];
    private Fort[]? _fortsHeld;    // put away while a tournament has the arena

    public bool FortsOn => Settings.Forts && Mode == GameMode.Teams && Tournament == null;
    public static readonly Rgba[] TeamColors = { new(215, 40, 40), new(40, 95, 230) };
    public static string TeamName(int team) => team == 0 ? "Red" : "Blue";

    private void UpdateForts(float dt)
    {
        UpdateSiege(dt);
        if (!FortsOn)
        {
            if (Forts.Length > 0)
            {
                if (Tournament != null) _fortsHeld = Forts;
                Forts = Array.Empty<Fort>();
                EndRaid(null);
            }
            if (Tournament == null) _fortsHeld = null;
            return;
        }
        if (_fortsHeld != null) { Forts = _fortsHeld; _fortsHeld = null; }
        if (Forts.Length == 0)
        {
            if (!Save.KingdomsStarted && !Settings.KingdomsCarryOver)
            {
                // v6.1.1: each time the game starts, both kingdoms start from a bare fort, so you see them grow
                Save.FortLevels = new[] { 1, 1 };
                Save.VillageHouses = new[] { 0, 0 };
                Save.Landmarks = new[] { 0, 0 };
                ResetAges();
                _fires.Clear(); _ruins.Clear(); _rising.Clear();
            }
            Save.KingdomsStarted = true;
            Forts = new[] { new Fort { Team = 0 }, new Fort { Team = 1 } };
            AssignCultures();
            Announce($"Red is {KingdomNames[CultureOf(0)]} and Blue is {KingdomNames[CultureOf(1)]}.", new Rgba(120, 100, 70), important: false);
            for (int i = 0; i < 2; i++)
            {
                Forts[i].Level = Math.Clamp(Save.FortLevels.ElementAtOrDefault(i), 1, 4);
                Forts[i].Hp = Forts[i].MaxHp;
                _fortKOs[i] = TeamKOs[i];
            }
            if (AgesOn) { MendAges(); MatchWeaponsToAge(); }
        }
        if (KingdomKey() != _kingdomKey) AssignCultures();
        foreach (var fort in Forts)
        {
            fort.X = fort.Team == 0 ? 6 + fort.Width / 2 : Width - 6 - fort.Width / 2;
            fort.Flash -= dt;
            // Teams build between fights, and faster when they're winning.
            int kos = TeamKOs[fort.Team] - _fortKOs[fort.Team];
            _fortKOs[fort.Team] = TeamKOs[fort.Team];
            // the team that's ahead builds faster
            int lead = TeamKOs[fort.Team] - TeamKOs[1 - fort.Team];
            if (_fires.Any(b => b.Team == fort.Team && b.Out <= 0)) kos = 0; // too busy fighting the fire to build
            fort.Progress += dt * 0.15f + kos * 8 * (1 + Math.Clamp(lead, 0, 20) * 0.04f);
            if (fort.Level == 4 && fort.Progress >= (Save.VillageHouses.ElementAtOrDefault(fort.Team) >= MaxHouses ? 320 : 160) && Settings.Villages) BuildHouse(fort);
            if (fort.Level < 4 && fort.Progress >= 55 * fort.Level)
            {
                fort.Progress = 0;
                fort.Level++;
                fort.Hp = fort.MaxHp;
                string what = FortWord(fort.Team, fort.Level);
                AddText($"{TeamName(fort.Team)} team builds {what}!", new Vec2(fort.X + (fort.Team == 0 ? 60 : -60), Ground - fort.Height - 30), 10, TeamColors[fort.Team], life: 2.2f);
                Emit(SoundKind.Bell, 0.3f, fort.X);
                Announce($"The {TeamName(fort.Team).ToLowerInvariant()} team builds {what}.", TeamColors[fort.Team]);
                SaveFortLevels();
            }
            if (RaidTeam != 1 - fort.Team) fort.Hp = Math.Min(fort.MaxHp, fort.Hp + dt * 3); // repairs
        }

        if (RaidTeam < 0)
        {
            _raidTimer -= dt;
            if (_raidTimer <= 0 && Boss == null) StartRaid();
        }
        else if (Saucer != null || (Boss is { Alive: true } && !BossWar)) EndRaid("The raid is called off!");
        else if (Time > _raidUntil || !Fighters.Any(f => f.Raiding && f.Alive)) EndRaid("The raid is over.");
    }

    private void SaveFortLevels() => Save.FortLevels = Forts.Select(f => f.Level).ToArray();

    /// <summary>Sends some of a team to attack the other team's fort.</summary>
    public bool StartRaid(int team = -1)
    {
        if (!FortsOn || RaidTeam >= 0 || Forts.Length < 2 || OccupiedTeam >= 0 || Saucer != null || Truce) return false;
        if (team < 0) team = TeamKOs[0] == TeamKOs[1] ? _rng.Next(2) : _rng.NextDouble() < 0.65 ? (TeamKOs[0] > TeamKOs[1] ? 0 : 1) : (TeamKOs[0] > TeamKOs[1] ? 1 : 0);
        var target = Forts[1 - team];
        var raiders = Fighters.Where(f => f.Team == team && f.Alive && !f.IsBoss && f.State != FState.Waiting)
            .OrderBy(f => Math.Abs(f.X - target.X)).Take(Math.Max(1, (TeamSize + 1) / 2 + (HasLandmark(team, LandmarkKind.LongshipDock) ? 1 : 0))).ToList();
        if (raiders.Count == 0) return false;
        foreach (var f in raiders) f.Raiding = true;
        RaidTeam = team;
        _raidUntil = Time + 30;
        _raidTimer = _rng.Range(50f, 90f);
        AddText($"RAID! {TeamName(team)} team storms the {TeamName(1 - team).ToLowerInvariant()} fort!", new Vec2(Width / 2, Ground - 150), 13, TeamColors[team], life: 2.5f);
        Emit(SoundKind.Bell, 0.4f, target.X);
        Announce($"Raid! The {TeamName(team).ToLowerInvariant()} team charges the {TeamName(1 - team).ToLowerInvariant()} fort!", TeamColors[team]);
        MaybeRollOutSiege(team);
        RingTheBell(1 - team);
        HomelandRaid(team);
        foreach (var f in raiders) Say(f, SayWhen.Greet, null, 0.5f);
        return true;
    }

    private void EndRaid(string? message)
    {
        foreach (var f in Fighters) f.Raiding = false;
        if (RaidTeam >= 0 && message != null) AddText(message, new Vec2(Width / 2, Ground - 140), 10, new Rgba(90, 90, 90), life: 1.6f);
        RaidTeam = -1;
    }

    /// <summary>A raider's turn: walk to the enemy fort and hack at it. Returns false to fight normally instead.</summary>
    private bool RaidStep(Fighter f, Fighter? t, float dt)
    {
        if (!f.Raiding || RaidTeam != f.Team || Forts.Length < 2) return false;
        // Anyone right on top of you gets dealt with first.
        // Raiders push past everyone else.
        if (t != null && t.Target == f && Math.Abs(t.X - f.X) < 55 && Math.Abs(t.Y - f.Y) < 40 && _rng.NextDouble() < 0.5) return false;
        var fort = Forts[1 - f.Team];
        int dir = Math.Sign(fort.X - f.X);
        float wall = fort.X - dir * fort.Width / 2;
        float dist = Math.Abs(wall - f.X);
        float range = f.Weapon.Ranged ? 230 : Math.Max(20, f.Reach * 0.8f);
        f.Facing = dir == 0 ? f.Facing : dir;
        if (dist > range || (!f.Weapon.Ranged && f.FloorY > 0))
        {
            f.WalkVX = f.Facing * f.WalkSpeed;
            return true;
        }
        f.DecisionTimer -= dt;
        if (f.DecisionTimer <= 0)
        {
            f.DecisionTimer = _rng.Range(0.15f, 0.4f);
            if (!f.Weapon.Ranged || f.Loaded)
            {
                StartAttack(f, _rng.NextDouble() < 0.3 ? AttackKind.Heavy : AttackKind.Normal);
                f.SiegeSwing = true;
            }
        }
        return true;
    }

    private void HitFort(Fighter f, AttackSpec spec)
    {
        if (Forts.Length < 2 || f.Team is not (0 or 1)) return;
        var fort = Forts[1 - f.Team];
        float dist = Math.Abs(fort.X - f.X) - fort.Width / 2;
        if (dist > spec.Reach + 14 || f.FloorY > fort.Height) return;
        float x = fort.X - Math.Sign(fort.X - f.X) * fort.Width / 2;
        DamageFort(fort, spec.Damage, f, new Vec2(x, Ground - f.Y - 40));
        f.HitLanded = true;
    }

    private void FireAtFort(Fighter f)
    {
        var fort = Forts[1 - f.Team];
        var w = f.Weapon;
        f.Loaded = false;
        f.ReloadLeft = w.ReloadTime;
        var origin = MuzzleOf(f);
        var aim = new Vec2(fort.X + _rng.Range(-8f, 8f), Ground - fort.Height * _rng.Range(0.3f, 0.7f));
        if (w.Special == WeaponSpecial.Lightning)
        {
            DamageFort(fort, w.Damage, f, aim);
            Explosion(new Vec2(aim.X, aim.Y));
            Emit(SoundKind.Zap, 0.3f, f.X);
            return;
        }
        float speed = w.Shape == WeaponShape.Bomb ? 300 : 480;
        float dx = aim.X - origin.X, dy = aim.Y - origin.Y;
        float time = Math.Max(0.15f, Math.Abs(dx) / speed);
        var vel = new Vec2(dx / time, dy / time - 0.5f * w.ProjectileGravity * time);
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = origin, Vel = vel, Gravity = w.ProjectileGravity, Damage = w.Damage, Knockback = 0,
            Kind = w.Shape, Special = w.Special == WeaponSpecial.Explode ? WeaponSpecial.Explode : WeaponSpecial.None, Siege = true,
        });
        Emit(w.Thrown ? SoundKind.Throw : w.Magic ? SoundKind.Fire : SoundKind.Shoot, 0.4f, f.X);
    }

    /// <summary>Siege shots only hit the fort they were aimed at.</summary>
    private bool ProjectileHitsFort(Projectile p)
    {
        if (!p.Siege || Forts.Length < 2 || p.Owner.Team is not (0 or 1)) return false;
        var fort = Forts[1 - p.Owner.Team];
        if (Math.Abs(p.Pos.X - fort.X) > fort.Width / 2 || p.Pos.Y < Ground - fort.Height) return false;
        if (p.Boulder) Dust(p.Pos.X, p.Pos.Y + 6, 2);
        if (p.Special == WeaponSpecial.Explode) { Explosion(p.Pos); DamageFort(fort, p.Damage * 1.5f, p.Owner, p.Pos); }
        else DamageFort(fort, p.Damage, p.Owner, p.Pos);
        return true;
    }

    private void DamageFort(Fort fort, float dmg, Fighter by, Vec2 at)
    {
        if (fort.Hp <= 0) return;
        fort.Hp -= dmg * AgeSiegeMul(1 - fort.Team, fort.Team);
        fort.Flash = 0.12f;
        Sparks(at, new Rgba(150, 120, 90), 5, 0.8f);
        Emit(SoundKind.Block, 0.25f, fort.X);
        if (fort.Hp > 0) return;

        // Sacked! It loses a level and has to be rebuilt.
        AddText($"{TeamName(by.Team)} team sacked the {TeamName(fort.Team).ToLowerInvariant()} fort!", new Vec2(Width / 2, Ground - 160), 13, TeamColors[by.Team], life: 2.8f);
        Announce($"The {TeamName(fort.Team).ToLowerInvariant()} fort has been sacked!", TeamColors[by.Team]);
        for (int i = 0; i < 3; i++) Explosion(new Vec2(fort.X + _rng.Range(-fort.Width / 2, fort.Width / 2), Ground - _rng.Range(10f, fort.Height)));
        Confetti(new Vec2(by.X, Ground - by.Y - 60), 30);
        if (fort.Level == 1) BurnHouse(fort);
        fort.Level = Math.Max(1, fort.Level - 1);
        fort.Progress = 0;
        Challenge("sack", by);
        fort.Hp = fort.MaxHp * 0.5f;
        SaveFortLevels();
        MaybeNewCulture(fort.Team);
        foreach (var f in Fighters.Where(f => f.Raiding)) { GainXp(f, 15); Say(f, SayWhen.Win, null, 0.5f); }
        TeamKOs[by.Team] += 2;
        EndRaid(null);
    }

    /// <summary>Defenders go after raiders near their fort.</summary>
    private float DefendBonus(Fighter f, Fighter o)
    {
        if (!o.Raiding || Forts.Length < 2 || f.Team is not (0 or 1)) return 0;
        return Math.Abs(o.X - Forts[f.Team].X) < 320 ? 120 : 0;
    }
}
