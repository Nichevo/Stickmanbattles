namespace StickmanBattles.Core;

public enum GameMode { Duel, Teams, FreeForAll }

/// <summary>
/// The whole simulation. World units: a stickman is about 80 tall. Y grows downward on screen;
/// Ground is the y coordinate of the floor line.
/// </summary>
public sealed class Game
{
    public static readonly (string Name, Rgba Color)[] Roster =
    {
        ("Red", new Rgba(215, 40, 40)), ("Blue", new Rgba(40, 95, 230)), ("Green", new Rgba(30, 150, 60)),
        ("Orange", new Rgba(235, 130, 20)), ("Purple", new Rgba(140, 60, 200)), ("Teal", new Rgba(20, 150, 150)),
        ("Pink", new Rgba(225, 70, 160)), ("Black", new Rgba(35, 35, 35)),
    };

    public const float RespawnDelay = 2.6f;
    public const float BaseParryWindow = 0.14f;

    public float Width { get; private set; }
    public float Height { get; private set; }
    public float Ground => Height - 6;
    public float Time { get; private set; }
    public bool Learning { get; set; } = true;
    public SaveData Save { get; }
    public GameMode Mode { get; }
    public int[] TeamKOs { get; } = new int[2];

    public readonly List<Fighter> Fighters = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<StuckProjectile> Stuck = new();
    public readonly List<Particle> Particles = new();
    public readonly List<Pickup> Pickups = new();
    public readonly List<FloatingText> Texts = new();

    /// <summary>Raised after every knockout (good moment to save).</summary>
    public event Action? KnockOut;

    private readonly Random _rng;

    public Game(float width, float height, GameMode mode, int ffaCount, SaveData save, int seed)
    {
        Width = width; Height = height; Save = save; Mode = mode;
        _rng = new Random(seed);
        int[] picks = mode switch
        {
            GameMode.Teams => new[] { 0, 3, 1, 5 },          // Red + Orange vs Blue + Teal
            GameMode.FreeForAll => Enumerable.Range(0, Math.Clamp(ffaCount, 3, Roster.Length)).ToArray(),
            _ => new[] { 0, 1 },
        };
        for (int i = 0; i < picks.Length; i++)
        {
            var (name, color) = Roster[picks[i]];
            var f = CreateFighter(name, color);
            f.Team = mode switch { GameMode.Teams => i < 2 ? 0 : 1, GameMode.FreeForAll => i, _ => i };
            f.X = mode == GameMode.Teams
                ? (f.Team == 0 ? Width * (0.15f + 0.12f * i) : Width * (0.85f - 0.12f * (i - 2)))
                : Width * (i + 1) / (picks.Length + 1);
            f.Facing = f.X < Width / 2 ? 1 : -1;
            Fighters.Add(f);
        }
    }

    public Game(float width, float height, int fighterCount, SaveData save, int seed)
        : this(width, height, fighterCount <= 2 ? GameMode.Duel : GameMode.FreeForAll, fighterCount, save, seed) { }

    /// <summary>Adds another fighter at runtime (it walks in from an edge). Free for all only.</summary>
    public Fighter AddFighter()
    {
        var (name, color) = Roster[Fighters.Count % Roster.Length];
        var f = CreateFighter(Fighters.Count >= Roster.Length ? $"{name} {Fighters.Count / Roster.Length + 1}" : name, color);
        f.Team = Fighters.Count == 0 ? 0 : Fighters.Max(o => o.Team) + 1;
        Fighters.Add(f);
        Respawn(f);
        return f;
    }

    private Fighter CreateFighter(string name, Rgba color)
    {
        if (!Save.Fighters.TryGetValue(name, out var rec))
        {
            rec = new FighterRecord { Name = name, Aggression = _rng.Range(-1f, 1f) };
            Save.Fighters[name] = rec;
        }
        // Brains from an older version with fewer moves can't be reused.
        if (rec.Brain.Q.Values.Any(q => q.Length != Brain.ActionCount)) rec.Brain = new BrainData();
        var brain = new Brain(rec.Brain, new Random(_rng.Next()));
        return new Fighter(name, color, rec, brain, Armory.RandomLoadout(_rng, null));
    }

    public void Resize(float width, float height)
    {
        Width = width; Height = height;
        foreach (var f in Fighters) f.X = Math.Clamp(f.X, 12, Width - 12);
    }

    public bool Enemies(Fighter a, Fighter b) => a != b && a.Team != b.Team;

    // ------------------------------------------------------------------ update

    public void Update(float dt)
    {
        Time += dt;
        foreach (var f in Fighters) UpdateFighter(f, dt);
        Separate();
        UpdatePickups(dt);
        UpdateProjectiles(dt);
        UpdateEffects(dt);
    }

    private Fighter? FindTarget(Fighter f)
    {
        Fighter? best = null;
        float bestD = float.MaxValue;
        foreach (var o in Fighters)
        {
            if (!Enemies(f, o) || !o.Targetable) continue;
            float d = Math.Abs(o.X - f.X);
            // Prefer a wounded enemy a little: finish them off.
            d -= (Fighter.MaxHp - o.Hp) * 0.4f;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best;
    }

    private void UpdateFighter(Fighter f, float dt)
    {
        f.StateTime += dt;
        f.DodgeCooldown -= dt;
        f.LeapCooldown -= dt;
        f.TickDecisions(dt, Learning);

        if (f.State == FState.Dead)
        {
            f.DeathTime += dt;
            f.WalkVX = 0;
            Integrate(f, dt, clamp: true);
            if (f.DeathTime >= RespawnDelay) Respawn(f);
            return;
        }

        if (f.InspiredUntil > 0 && f.InspiredUntil < Time) f.InspiredUntil = 0;
        if (f.State == FState.Grabbed) { f.WalkVX = 0; return; } // the mouse moves it
        if (f.State == FState.Thrown) { UpdateThrown(f, dt); return; }

        var t = f.Target = FindTarget(f);
        if (t != null && f.State is FState.Idle or FState.Block or FState.Windup or FState.Hurt or FState.Victory)
            f.Facing = t.X >= f.X ? 1 : -1;

        if (f.Weapon.Ranged && !f.Loaded && f.State is not (FState.Windup or FState.Strike))
        {
            // Reloading is much slower on the move.
            f.ReloadLeft -= Math.Abs(f.WalkVX) > 1 || f.State == FState.Dodge ? dt * 0.35f : dt;
            if (f.ReloadLeft <= 0) f.Loaded = true;
        }

        f.WalkVX = 0;
        switch (f.State)
        {
            case FState.Entering:
                int dir = f.X < Width / 2 ? 1 : -1;
                f.Facing = dir;
                f.WalkVX = dir * f.WalkSpeed * 1.2f;
                if (f.X > 60 && f.X < Width - 60) EnterIdle(f);
                break;

            case FState.Idle:
                if (t == null) { f.CurrentAction = FAction.Hold; f.PendingBlock = 0; break; }
                if (f.PendingBlock > 0)
                {
                    // Waiting to raise a timed block exactly when the blow lands.
                    f.PendingBlock -= dt;
                    if (f.PendingBlock <= 0) f.SetState(FState.Block, _rng.Range(0.3f, 0.45f));
                    break;
                }
                f.DecisionTimer -= dt;
                if (f.DecisionTimer <= 0) Decide(f, t);
                if (f.State != FState.Idle || f.PendingBlock > 0) break;
                float d = Math.Abs(t.X - f.X);
                switch (f.CurrentAction)
                {
                    case FAction.Advance:
                        float want = f.Weapon.Ranged ? 220 : f.Weapon.Reach * 0.85f;
                        float oppReach = t.Weapon.Ranged ? 0 : t.Weapon.Reach;
                        if (!f.Weapon.Ranged && f.Weapon.Reach > oppReach + 15)
                            want = Math.Min(f.Weapon.Reach * 0.95f, oppReach + 15); // stay just outside their reach
                        // Melee fighters sprint at an archer who is reloading.
                        float sprint = t.Weapon.Ranged && !f.Weapon.Ranged ? (t.Loaded ? 1.2f : 1.5f) : 1f;
                        if (d > want) f.WalkVX = f.Facing * f.WalkSpeed * sprint;
                        else f.DecisionTimer = Math.Min(f.DecisionTimer, 0.05f);
                        break;
                    case FAction.Retreat:
                        f.WalkVX = -f.Facing * f.WalkSpeed * 0.75f;
                        break;
                }
                break;

            case FState.Windup:
                if (f.Weapon.Ranged && f.Attack is not (AttackKind.Kick or AttackKind.Bash) && t != null) f.AimAngle = AimFor(f, t).angle;
                if (f.Attack == AttackKind.Heavy && _rng.NextDouble() < dt * 12) ChargeSpark(f);
                if (f.StateTime >= f.StateDur)
                {
                    if (f.Attack == AttackKind.Leap) StartLeap(f, t);
                    else EnterStrike(f);
                }
                break;

            case FState.Leap:
            {
                float k = MathUtil.Clamp01(f.StateTime / f.StateDur);
                f.WalkVX = f.LeapVX;
                f.Y = MathF.Sin(MathF.PI * k) * 38;
                if (f.StateTime >= f.StateDur) { f.Y = 0; Dust(f); EnterStrike(f); }
                break;
            }

            case FState.Strike:
                if (!f.HitLanded && (!f.Weapon.Ranged || f.Attack is AttackKind.Kick or AttackKind.Bash)) TryMeleeHit(f);
                if (f.StateTime >= f.StateDur)
                {
                    if (TryCombo(f, t)) break;
                    f.Combo = 0;
                    f.SetState(FState.Recover, f.Spec(f.Attack).Recovery);
                }
                break;

            case FState.Block:
                // With a shield up you can keep pushing toward an archer.
                if (f.Shield != null && t != null && t.Weapon.Ranged && Math.Abs(t.X - f.X) > 40)
                    f.WalkVX = f.Facing * f.WalkSpeed * 0.5f;
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;

            case FState.Dodge:
                f.Y = MathF.Sin(MathF.PI * MathUtil.Clamp01(f.StateTime / f.StateDur)) * 10;
                if (f.StateTime >= f.StateDur) { f.Y = 0; EnterIdle(f); }
                break;

            case FState.Victory:
                f.Y = f.StateTime < 0.5f ? MathF.Sin(MathF.PI * f.StateTime / 0.5f) * 14 : 0;
                if (f.StateTime >= f.StateDur) { f.Y = 0; EnterIdle(f); }
                break;

            default: // Recover, Hurt, Stunned
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;
        }

        f.WalkPhase += Math.Abs(f.State == FState.Leap ? 0 : f.WalkVX) * dt * 0.11f;
        Integrate(f, dt, clamp: f.State != FState.Entering);
    }

    private void Integrate(Fighter f, float dt, bool clamp)
    {
        f.X += (f.WalkVX + f.KX) * dt;
        f.KX *= MathF.Exp(-7f * dt);
        if (!clamp) return;
        if (f.X < 12) { f.X = 12; f.KX = Math.Max(0, f.KX); }
        if (f.X > Width - 12) { f.X = Width - 12; f.KX = Math.Min(0, f.KX); }
    }

    private void EnterIdle(Fighter f)
    {
        f.SetState(FState.Idle);
        f.Y = 0;
        f.Combo = 0;
        f.PendingBlock = 0;
        f.CurrentAction = FAction.Hold;
        f.DecisionTimer = _rng.Range(0f, 0.08f);
    }

    private void Separate()
    {
        for (int i = 0; i < Fighters.Count; i++)
        for (int j = i + 1; j < Fighters.Count; j++)
        {
            var a = Fighters[i]; var b = Fighters[j];
            if (!a.Targetable || !b.Targetable || !Enemies(a, b)) continue; // teammates may overlap
            if (a.State is FState.Dodge or FState.Leap || b.State is FState.Dodge or FState.Leap) continue; // rolls and leaps pass
            float dx = b.X - a.X;
            float overlap = 18 - Math.Abs(dx);
            if (overlap <= 0) continue;
            float s = dx >= 0 ? 1 : -1;
            a.X -= s * overlap / 2;
            b.X += s * overlap / 2;
        }
    }

    // ------------------------------------------------------------------ AI

    public (int band, int threat, bool cornered) Context(Fighter f, Fighter t)
    {
        float d = Math.Abs(t.X - f.X);
        float myR = f.Weapon.Ranged ? 0 : f.Weapon.Reach;
        float oppR = t.Weapon.Ranged ? 0 : t.Weapon.Reach;

        int band;
        if (f.Weapon.Ranged)
            band = d < 55 ? 0 : (oppR > 0 && d <= oppR + 25) ? 1 : d < 260 ? 2 : 3;
        else
            band = d <= myR * 0.95f ? 0 : (oppR > myR && d <= oppR + 10) ? 1 : d <= Math.Max(myR, oppR) + 90 ? 2 : 3;

        int threat = 0;
        foreach (var p in Projectiles)
        {
            if (!Enemies(p.Owner, f)) continue;
            float dx = f.X - p.Pos.X;
            if (Math.Abs(dx) < 220 && Math.Sign(p.Vel.X) == Math.Sign(dx)) { threat = 3; break; }
        }
        if (threat == 0)
        {
            var spec = t.Spec(t.Attack);
            if (t.State == FState.Leap && t.Target == f) threat = 1;
            else if (t.State is FState.Windup or FState.Strike)
            {
                bool shot = t.Weapon.Ranged && t.Attack is not (AttackKind.Kick or AttackKind.Bash);
                if (shot) threat = 3;
                else if (t.Attack == AttackKind.Leap || d <= spec.Reach + 25) threat = 1;
            }
            else if (t.State is FState.Recover or FState.Stunned or FState.Hurt || (t.Weapon.Ranged && !t.Loaded))
                threat = 2;
            else if (t.State == FState.Block && t.Facing == Math.Sign(f.X - t.X) && band == 0)
                threat = 4;
        }

        bool cornered = f.Facing == 1 ? f.X < 50 : f.X > Width - 50;
        return (band, threat, cornered);
    }

    private void Decide(Fighter f, Fighter t)
    {
        var (band, threat, cornered) = Context(f, t);
        float d = Math.Abs(t.X - f.X);
        bool ranged = f.Weapon.Ranged;
        float reach = f.Weapon.Reach;
        var valid = new bool[Brain.ActionCount];
        valid[(int)FAction.Advance] = ranged ? d > 230 : d > 22;
        valid[(int)FAction.Retreat] = !cornered;
        valid[(int)FAction.Hold] = true;
        valid[(int)FAction.Attack] = ranged ? f.Loaded : d <= reach * 1.05f;
        valid[(int)FAction.Quick] = ranged ? f.Loaded : d <= reach * 0.95f;
        valid[(int)FAction.Heavy] = ranged ? f.Loaded : d <= reach * 1.08f;
        valid[(int)FAction.Kick] = d <= Fighter.KickReach + 4;
        valid[(int)FAction.Bash] = f.Shield != null && d <= 42;
        valid[(int)FAction.Block] = true;
        valid[(int)FAction.Dodge] = f.DodgeCooldown <= 0;
        valid[(int)FAction.Leap] = !ranged && f.LeapCooldown <= 0 && d > 70 && d < 200;

        float oppReach = t.Weapon.Ranged ? 0 : t.Weapon.Reach;
        float theirLeft = t.State == FState.Windup ? t.StateDur - t.StateTime : 0;
        var situation = new Situation(band, threat, ranged, f.Loaded, f.Shield != null, f.Record.Aggression,
            Outrange: !ranged && reach > oppReach + 15 && d > oppReach,
            CanBeatWindup: !ranged && theirLeft > f.Spec(AttackKind.Quick).Windup + 0.04f && d <= reach * 0.95f,
            TargetRanged: t.Weapon.Ranged);
        var prior = Brain.Prior(situation);

        string ctx = $"{band}{threat}{(cornered ? 1 : 0)}";
        string general = (ranged ? "r" : "m") + ctx;
        string matchup = $"{f.Loadout.Key}>{t.Loadout.Key}:{ctx}";
        // Impatience: the longer nobody has landed a blow, the more they want to press in.
        // Not learned, so the fighters can't learn to just stand around.
        var bias = new double[Brain.ActionCount];
        float boredom = Math.Max(0, Time - Math.Max(f.LastCombatTime, t.LastCombatTime) - 1.5f);
        double b = Math.Min(0.8, boredom * 0.15);
        bias[(int)FAction.Advance] += b; bias[(int)FAction.Attack] += b; bias[(int)FAction.Kick] += b * 0.5;
        bias[(int)FAction.Leap] += b * 0.5; bias[(int)FAction.Heavy] += b * 0.5;
        bias[(int)FAction.Retreat] -= b; bias[(int)FAction.Hold] -= b * 0.5;
        if (threat == 0) bias[(int)FAction.Block] -= b * 0.5;
        int a = f.Brain.Choose(general, matchup, prior, valid, bias);
        // Close-range tactics are learned; long-range positioning stays on instinct
        // (its payoff comes too late for this simple learner to judge fairly).
        if (band <= 1 || threat != 0 || a == (int)FAction.Leap)
            f.Open.Add(new Decision { GeneralKey = general, MatchupKey = matchup, Action = a, Prior = prior[a] });
        Execute(f, t, (FAction)a, cornered);
    }

    private void Execute(Fighter f, Fighter t, FAction a, bool cornered)
    {
        f.CurrentAction = a;
        switch (a)
        {
            case FAction.Advance: f.DecisionTimer = _rng.Range(0.25f, 0.5f); break;
            case FAction.Retreat: f.DecisionTimer = _rng.Range(0.3f, 0.6f); break;
            case FAction.Hold: f.DecisionTimer = _rng.Range(0.15f, 0.4f); break;
            case FAction.Attack: StartAttack(f, AttackKind.Normal); break;
            case FAction.Quick: StartAttack(f, AttackKind.Quick); break;
            case FAction.Heavy: StartAttack(f, AttackKind.Heavy); break;
            case FAction.Kick: StartAttack(f, AttackKind.Kick); break;
            case FAction.Bash: StartAttack(f, AttackKind.Bash); break;
            case FAction.Leap: StartAttack(f, AttackKind.Leap); f.LeapCooldown = 3.5f; break;
            case FAction.Block:
            {
                // Skilled fighters time the block so the parry window lines up with the blow.
                float hitIn = TimeUntilHit(t);
                float window = BaseParryWindow + (f.Shield?.ParryBonus ?? 0);
                float sloppiness = MathUtil.Lerp(0.09f, 0.025f, f.Skill);
                float delay = hitIn - window * 0.5f + _rng.Range(-sloppiness, sloppiness);
                if (hitIn > 0 && delay > 0.02f) f.PendingBlock = delay;
                else f.SetState(FState.Block, _rng.Range(0.35f, 0.6f));
                break;
            }
            case FAction.Dodge:
                f.SetState(FState.Dodge, 0.38f);
                f.DodgeDir = cornered ? 1 : -1;
                f.KX = f.Facing * f.DodgeDir * 340;
                f.DodgeCooldown = 1.0f;
                Dust(f);
                break;
        }
    }

    /// <summary>Seconds until t's current melee attack connects, or -1 if it isn't attacking.</summary>
    private static float TimeUntilHit(Fighter t)
    {
        if (t.Weapon.Ranged && t.Attack is not (AttackKind.Kick or AttackKind.Bash)) return -1;
        return t.State switch
        {
            FState.Windup when t.Attack == AttackKind.Leap => t.StateDur - t.StateTime + 0.35f,
            FState.Windup => t.StateDur - t.StateTime,
            FState.Leap => t.StateDur - t.StateTime,
            _ => -1,
        };
    }

    private float ReactionTime(Fighter f) =>
        _rng.Range(MathUtil.Lerp(0.14f, 0.08f, f.Skill), MathUtil.Lerp(0.24f, 0.15f, f.Skill));

    private void StartAttack(Fighter f, AttackKind kind, float windupMul = 1f)
    {
        f.Attack = kind;
        f.HitLanded = false;
        f.SetState(FState.Windup, f.Spec(kind).Windup * windupMul);
        // Opponents see it coming and react after a human-ish delay.
        foreach (var o in Fighters)
            if (o.Target == f && o.Free && o.PendingBlock <= 0)
                o.DecisionTimer = Math.Min(o.DecisionTimer, ReactionTime(o));
    }

    private void StartLeap(Fighter f, Fighter? t)
    {
        float land = t == null ? f.X + f.Facing * 120 : t.X - f.Facing * f.Weapon.Reach * 0.7f;
        float dist = land - f.X;
        float dur = Math.Clamp(Math.Abs(dist) / 320f, 0.25f, 0.55f);
        f.LeapVX = dist / dur;
        f.SetState(FState.Leap, dur);
        Dust(f);
        foreach (var o in Fighters)
            if (o.Target == f && o.Free && o.PendingBlock <= 0)
                o.DecisionTimer = Math.Min(o.DecisionTimer, ReactionTime(o));
    }

    private void EnterStrike(Fighter f)
    {
        var spec = f.Spec(f.Attack);
        f.SetState(FState.Strike, spec.Active);
        bool shot = f.Weapon.Ranged && f.Attack is not (AttackKind.Kick or AttackKind.Bash);
        if (shot) Fire(f);
        else if (f.Attack is AttackKind.Normal or AttackKind.Heavy) f.KX += f.Facing * 110; // step into the swing
        else if (f.Attack == AttackKind.Bash) f.KX += f.Facing * 160;
    }

    /// <summary>After a clean hit, chain straight into another blow while they're reeling.</summary>
    private bool TryCombo(Fighter f, Fighter? t)
    {
        if (t == null || !f.HitLanded || f.Weapon.Ranged || f.Combo >= 2) return false;
        if (f.Attack is not (AttackKind.Normal or AttackKind.Quick or AttackKind.Leap)) return false;
        if (t.State is not (FState.Hurt or FState.Stunned) || Math.Abs(t.X - f.X) > f.Weapon.Reach * 1.1f) return false;
        if (_rng.NextDouble() > 0.3 + 0.4 * f.Skill) return false;
        f.Combo++;
        StartAttack(f, f.Combo == 2 && _rng.NextDouble() < 0.5 ? AttackKind.Heavy : AttackKind.Quick, 0.7f);
        if (f.Combo == 2) AddText("combo!", new Vec2(f.X, Ground - f.Y - 100), 9, f.Color);
        return true;
    }

    // ------------------------------------------------------------------ combat

    private void TryMeleeHit(Fighter f)
    {
        var spec = f.Spec(f.Attack);
        foreach (var o in Fighters)
        {
            if (!Enemies(f, o) || !o.Targetable) continue;
            float dx = o.X - f.X;
            if (Math.Abs(dx) > 10 && Math.Sign(dx) != f.Facing) continue;
            if (Math.Abs(dx) > spec.Reach + 8 || Math.Abs(o.Y - f.Y) > 30) continue;
            f.HitLanded = true;
            Resolve(f, o, spec, isProjectile: false, dir: f.Facing);
        }
    }

    private (float angle, Vec2 origin, Vec2 vel) AimFor(Fighter f, Fighter t, float speedMul = 1f)
    {
        var w = f.Weapon;
        var origin = new Vec2(f.X + f.Facing * 18, Ground - f.Y - 50);
        // Lead a moving target a little.
        var target = new Vec2(t.X + (t.WalkVX + t.KX * 0.3f) * 0.15f * f.Skill, Ground - t.Y - 45);
        float speed = w.ProjectileSpeed * speedMul;
        float dx = target.X - origin.X;
        float time = Math.Max(0.05f, Math.Abs(dx) / speed);
        float vy = (target.Y - origin.Y - 0.5f * w.ProjectileGravity * time * time) / time;
        var vel = new Vec2(f.Facing * speed, vy);
        return (MathF.Atan2(vel.Y, Math.Abs(vel.X)), origin, vel);
    }

    private void Fire(Fighter f)
    {
        var t = f.Target;
        if (t == null || !f.Loaded) return;
        bool power = f.Attack == AttackKind.Heavy, snap = f.Attack == AttackKind.Quick;
        var (_, origin, vel) = AimFor(f, t, power ? 1.3f : 1f);
        float spread = snap ? 70 : power ? 12 : 25;
        vel = new Vec2(vel.X, vel.Y + _rng.Range(-spread, spread));
        float dmg = f.Weapon.Damage * (power ? 1.5f : snap ? 0.7f : 1f);
        // Hard to aim properly with someone in your face.
        if (Math.Abs(t.X - f.X) < 60) dmg *= 0.7f;
        Projectiles.Add(new Projectile
        {
            Owner = f, Pos = origin, Vel = vel, Gravity = f.Weapon.ProjectileGravity,
            Damage = dmg, Knockback = f.Weapon.Knockback * (power ? 1.5f : 1f), Kind = f.Weapon.Shape,
        });
        f.Loaded = false;
        f.ReloadLeft = f.Weapon.ReloadTime;
        f.KX -= f.Facing * (power ? 70 : 40); // recoil
    }

    private void UpdateProjectiles(float dt)
    {
        foreach (var p in Projectiles)
        {
            p.Vel = new Vec2(p.Vel.X, p.Vel.Y + p.Gravity * dt);
            p.Pos += p.Vel * dt;
            foreach (var o in Fighters)
            {
                if (!Enemies(p.Owner, o) || !o.Targetable) continue;
                float top = Ground - o.Y - 80, bottom = Ground - o.Y;
                if (Math.Abs(p.Pos.X - o.X) < 8 && p.Pos.Y > top && p.Pos.Y < bottom)
                {
                    int dir = Math.Sign(p.Vel.X);
                    bool evaded = o.State == FState.Dodge && o.StateTime > 0.03f && o.StateTime < 0.3f;
                    var spec = new AttackSpec(0, 0, 0, p.Damage, p.Knockback, 0, 0, false, true, 0);
                    Resolve(p.Owner, o, spec, isProjectile: true, dir);
                    if (!evaded) { p.Dead = true; break; }
                }
            }
            if (p.Dead) continue;
            if (p.Pos.Y >= Ground - 1)
            {
                p.Dead = true;
                Stuck.Add(new StuckProjectile { Pos = new Vec2(p.Pos.X, Ground - 1), Angle = MathF.Atan2(p.Vel.Y, p.Vel.X), Life = 5, Kind = p.Kind });
            }
            else if (p.Pos.X < -60 || p.Pos.X > Width + 60) p.Dead = true;
        }
        Projectiles.RemoveAll(p => p.Dead);
    }

    /// <summary>The heart of combat: dodge, parry, block or take the hit.</summary>
    private void Resolve(Fighter att, Fighter def, AttackSpec spec, bool isProjectile, int dir)
    {
        var hitPoint = new Vec2(def.X - dir * 6, Ground - def.Y - 50);
        att.LastCombatTime = def.LastCombatTime = Time;
        float dmg = spec.Damage, kb = spec.Knockback;

        // Dodge: invulnerable during most of the roll.
        if (def.State == FState.Dodge && def.StateTime > 0.03f && def.StateTime < 0.3f)
        {
            def.Record.Dodges++;
            def.Reward(0.35); att.Reward(-0.15);
            AddText("dodge", hitPoint + new Vec2(0, -20), 9, new Rgba(90, 90, 90));
            return;
        }

        bool facingAttacker = def.Facing == -dir;
        if (def.State == FState.Block && facingAttacker)
        {
            // You can't parry a sword with a crossbow, but a shield works with anything.
            float window = def.Weapon.Ranged && def.Shield == null ? 0 : BaseParryWindow + (def.Shield?.ParryBonus ?? 0);
            if (isProjectile && def.Shield == null) window *= 0.5f;
            if (spec.Parryable && def.StateTime <= window)
            {
                // Parry! Attacker is left open for a riposte.
                if (!isProjectile)
                {
                    att.SetState(FState.Stunned, 0.8f);
                    att.Combo = 0;
                    att.KX = -dir * 160;
                }
                def.Record.Parries++;
                def.Reward(0.6); att.Reward(-0.5);
                def.SetState(FState.Recover, 0.06f);
                AddText(isProjectile ? "DEFLECT!" : "PARRY!", hitPoint + new Vec2(0, -24), 13, new Rgba(240, 190, 20));
                Sparks(hitPoint, new Rgba(255, 220, 60), 14);
                return;
            }

            if (spec.BreaksGuard)
            {
                dmg *= 0.5f;
                def.SetState(spec.Stun > 0 ? FState.Stunned : FState.Hurt, Math.Max(0.35f, spec.Stun));
                AddText("guard break", hitPoint + new Vec2(0, -20), 9, new Rgba(200, 90, 20));
            }
            else
            {
                float red = isProjectile
                    ? (def.Shield?.ProjectileBlock ?? def.Weapon.BlockReduction * 0.8f)
                    : (def.Shield?.BlockReduction ?? def.Weapon.BlockReduction);
                red = Math.Max(0, red - spec.GuardBreak);
                dmg *= 1 - red;
                kb *= 0.6f;
                def.StateDur = Math.Max(def.StateDur, def.StateTime + 0.12f);
                def.Reward(0.1);
                AddText(spec.GuardBreak > 0.3f ? "crushed!" : "block", hitPoint + new Vec2(0, -20), 9, new Rgba(110, 110, 130));
                Sparks(hitPoint, new Rgba(230, 230, 240), 6);
            }
        }
        else
        {
            if (spec.Stun > 0) def.SetState(FState.Stunned, spec.Stun);
            else def.SetState(FState.Hurt, dmg > 20 ? 0.4f : spec.BreaksGuard ? 0.3f : 0.25f);
            def.PendingBlock = 0;
            Sparks(hitPoint, def.Color, dmg > 20 ? 18 : 10);
        }

        dmg *= _rng.Range(0.85f, 1.15f);
        if (att.InspiredUntil > Time) dmg *= 1.3f;
        def.Hp -= dmg;
        def.KX += dir * kb;
        // Landing a hit is worth a bit more than taking one costs, so they don't learn to turtle.
        att.Reward(dmg / 20 + (spec.BreaksGuard ? 0.05 : 0));
        def.Reward(-dmg / 30);
        if (dmg >= 1) AddText(((int)MathF.Round(dmg)).ToString(), hitPoint + new Vec2(_rng.Range(-6f, 6f), -30), dmg > 20 ? 13 : 10, new Rgba(200, 30, 30));

        if (def.Hp <= 0) KnockOutFighter(def, att);
    }

    private void KnockOutFighter(Fighter loser, Fighter? winner)
    {
        loser.Hp = 0;
        loser.SetState(FState.Dead);
        loser.DeathTime = 0;
        loser.Y = 0;
        loser.PendingBlock = 0;
        loser.Record.Losses++;
        loser.Streak = 0;
        loser.Reward(-0.8);
        loser.FlushDecisions(Learning);

        Save.Rounds++;
        AddText("K.O.!", new Vec2(loser.X, Ground - 110), 18, new Rgba(200, 20, 20));
        if (winner == null) { KnockOut?.Invoke(); return; }

        winner.Record.Wins++;
        winner.Streak++;
        winner.Record.BestStreak = Math.Max(winner.Record.BestStreak, winner.Streak);
        winner.Reward(0.8);
        winner.FlushDecisions(Learning);
        if (Mode == GameMode.Teams && winner.Team is 0 or 1) TeamKOs[winner.Team]++;
        if (winner.Alive)
        {
            winner.Hp = Math.Min(Fighter.MaxHp, winner.Hp + 35);
            if (winner.State is FState.Idle or FState.Recover or FState.Block) winner.SetState(FState.Victory, 1.3f);
        }

        if (winner.Streak >= 3) AddText($"{winner.Name} x{winner.Streak}!", new Vec2(winner.X, Ground - 130), 12, winner.Color);
        KnockOut?.Invoke();
    }

    private void Respawn(Fighter f)
    {
        f.Loadout = Armory.RandomLoadout(_rng, f.Loadout);
        f.Hp = Fighter.MaxHp;
        f.Loaded = true;
        f.KX = 0; f.Y = 0;
        f.Open.Clear();
        f.DodgeCooldown = 0;
        f.LeapCooldown = 0;
        f.Combo = 0;
        f.PendingBlock = 0;
        f.LastCombatTime = Time;

        bool right;
        if (Mode == GameMode.Teams) right = f.Team == 1;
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
        AddText($"{f.Name} returns with {f.Loadout.Describe}!", new Vec2(right ? Width - 130 : 130, Ground - 120), 10, f.Color, life: 2.5f);
    }

    // ------------------------------------------------------------------ player interaction

    /// <summary>The fighter under a point (world coordinates), if any.</summary>
    public Fighter? FighterAt(Vec2 p)
    {
        Fighter? best = null;
        float bestD = 24;
        foreach (var f in Fighters)
        {
            if (f.State is FState.Dead or FState.Entering) continue;
            float top = Ground - f.Y - 95, bottom = Ground - f.Y + 4;
            if (p.Y < top || p.Y > bottom) continue;
            float d = Math.Abs(p.X - f.X);
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    public void Grab(Fighter f)
    {
        if (f.State is FState.Dead or FState.Entering) return;
        f.FlushDecisions(Learning);
        f.SetState(FState.Grabbed);
        f.PendingBlock = 0; f.Combo = 0; f.KX = 0;
        AddText(_rng.Next(3) switch { 0 => "hey!", 1 => "put me down!", _ => "whoa!" }, new Vec2(f.X, Ground - f.Y - 105), 9, f.Color);
    }

    /// <summary>Moves a grabbed fighter so it hangs from the mouse by its head.</summary>
    public void Drag(Fighter f, Vec2 mouse)
    {
        if (f.State != FState.Grabbed) return;
        f.X = Math.Clamp(mouse.X, 12, Width - 12);
        f.Y = Math.Clamp(Ground - mouse.Y - 80, 0, Ground - 95);
    }

    public void Throw(Fighter f, Vec2 velocity)
    {
        if (f.State != FState.Grabbed) return;
        f.ThrowVX = Math.Clamp(velocity.X, -1500, 1500);
        f.ThrowVY = Math.Clamp(-velocity.Y, -1500, 1500);
        f.SetState(FState.Thrown);
        if (f.Y <= 0.5f && Math.Abs(f.ThrowVY) < 50) { f.Y = 0; EnterIdle(f); }
    }

    private void UpdateThrown(Fighter f, float dt)
    {
        f.ThrowVY -= 900 * dt;
        f.X += f.ThrowVX * dt;
        f.Y += f.ThrowVY * dt;
        if (f.X < 12 || f.X > Width - 12) { f.X = Math.Clamp(f.X, 12, Width - 12); f.ThrowVX = -f.ThrowVX * 0.5f; }
        if (f.Y > Ground - 95) { f.Y = Ground - 95; f.ThrowVY = -Math.Abs(f.ThrowVY) * 0.3f; }
        if (f.Y > 0) return;

        f.Y = 0;
        float impact = MathF.Sqrt(f.ThrowVX * f.ThrowVX + f.ThrowVY * f.ThrowVY);
        float dmg = Math.Max(0, impact - 420) / 25;
        f.KX = f.ThrowVX * 0.4f;
        Dust(f); Dust(f);
        if (dmg >= 1)
        {
            f.Hp -= dmg;
            AddText(((int)dmg).ToString(), new Vec2(f.X, Ground - 80), 11, new Rgba(200, 30, 30));
            if (f.Hp <= 0) { KnockOutFighter(f, null); return; }
        }
        f.SetState(FState.Stunned, dmg > 5 ? 0.9f : 0.4f);
    }

    /// <summary>The player cheers a fighter on: hits 30% harder and moves faster for a while.</summary>
    public void Cheer(Fighter f)
    {
        if (!f.Alive) return;
        f.InspiredUntil = Time + 8;
        AddText(_rng.Next(3) switch { 0 => $"Go {f.Name}!", 1 => "You got this!", _ => $"{f.Name}! {f.Name}!" },
            new Vec2(f.X, Ground - f.Y - 120), 11, new Rgba(230, 160, 0), life: 1.4f);
        for (int i = 0; i < 12; i++)
        {
            float life = _rng.Range(0.5f, 1f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(f.X + _rng.Range(-14f, 14f), Ground - f.Y - _rng.Range(0f, 80f)), Vel = new Vec2(0, _rng.Range(-60f, -20f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 2.8f), Color = new Rgba(255, 200, 40),
            });
        }
    }

    /// <summary>Drops a crate with a random weapon (and maybe shield) from the top of the strip.</summary>
    public void DropWeapon(float x)
    {
        Pickups.Add(new Pickup { Pos = new Vec2(Math.Clamp(x, 20, Width - 20), 0), Loadout = Armory.RandomLoadout(_rng, null) });
    }

    private void UpdatePickups(float dt)
    {
        foreach (var p in Pickups)
        {
            p.Life -= dt;
            if (p.Pos.Y < Ground - 7)
            {
                p.VY += 700 * dt;
                p.Pos = new Vec2(p.Pos.X, Math.Min(Ground - 7, p.Pos.Y + p.VY * dt));
                continue;
            }
            foreach (var f in Fighters)
            {
                if (!f.Targetable || Math.Abs(f.X - p.Pos.X) > 14 || f.Y > 20) continue;
                if (f.State is FState.Windup or FState.Strike or FState.Leap) continue;
                f.Loadout = p.Loadout;
                f.Loaded = true;
                p.Taken = true;
                AddText($"{f.Name} grabs the {p.Loadout.Describe}!", new Vec2(f.X, Ground - 125), 10, f.Color, life: 1.8f);
                Sparks(new Vec2(p.Pos.X, Ground - 10), new Rgba(255, 220, 90), 10);
                break;
            }
        }
        Pickups.RemoveAll(p => p.Taken || p.Life <= 0);
    }

    // ------------------------------------------------------------------ effects

    private void UpdateEffects(float dt)
    {
        foreach (var p in Particles)
        {
            p.Life -= dt;
            if (p.Gravity) p.Vel = new Vec2(p.Vel.X, p.Vel.Y + 400 * dt);
            p.Pos += p.Vel * dt;
            if (p.Pos.Y > Ground) { p.Pos = new Vec2(p.Pos.X, Ground); p.Vel = new Vec2(p.Vel.X * 0.5f, 0); }
        }
        Particles.RemoveAll(p => p.Life <= 0);
        foreach (var t in Texts) { t.Life -= dt; t.Pos = new Vec2(t.Pos.X, t.Pos.Y - 18 * dt); }
        Texts.RemoveAll(t => t.Life <= 0);
        foreach (var s in Stuck) s.Life -= dt;
        Stuck.RemoveAll(s => s.Life <= 0);
    }

    public void AddText(string text, Vec2 pos, float size, Rgba color, float life = 0.9f)
    {
        float x = Math.Clamp(pos.X, 60, Math.Max(60, Width - 60));
        Texts.Add(new FloatingText { Text = text, Pos = new Vec2(x, Math.Max(4, pos.Y)), Size = size, Color = color, Life = life, MaxLife = life });
    }

    private void Sparks(Vec2 at, Rgba color, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float life = _rng.Range(0.2f, 0.45f);
            Particles.Add(new Particle
            {
                Pos = at, Vel = Vec2.Polar(_rng.Range(0, MathF.Tau), _rng.Range(60f, 200f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.2f, 2.4f), Color = color, Gravity = true,
            });
        }
    }

    private void Dust(Fighter f)
    {
        for (int i = 0; i < 6; i++)
        {
            float life = _rng.Range(0.25f, 0.5f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(f.X, Ground - 1), Vel = new Vec2(_rng.Range(-60f, 60f), _rng.Range(-40f, -10f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 3f), Color = new Rgba(140, 130, 120, 160),
            });
        }
    }

    private void ChargeSpark(Fighter f)
    {
        var at = new Vec2(f.X - f.Facing * 10 + _rng.Range(-12f, 12f), Ground - f.Y - 70 + _rng.Range(-12f, 12f));
        Particles.Add(new Particle
        {
            Pos = at, Vel = new Vec2(0, -30), Life = 0.3f, MaxLife = 0.3f, Size = _rng.Range(1.2f, 2.2f),
            Color = new Rgba(255, 200, 40, 220),
        });
    }
}
