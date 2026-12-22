namespace StickmanBattles.Core;

public enum GameMode { Duel, Teams, FreeForAll }

/// <summary>
/// The whole simulation. World units: a stickman is about 80 tall. Screen y grows downward;
/// Ground is the screen y of the arena floor, and a fighter's Y is its height above that floor.
/// </summary>
public sealed partial class Game
{
    public static readonly (string Name, Rgba Color, string Nick)[] Roster =
    {
        ("Red", new Rgba(215, 40, 40), "Rex"), ("Blue", new Rgba(40, 95, 230), "Bjorn"), ("Green", new Rgba(30, 150, 60), "Gus"),
        ("Orange", new Rgba(235, 130, 20), "Ora"), ("Purple", new Rgba(140, 60, 200), "Vex"), ("Teal", new Rgba(20, 150, 150), "Tilly"),
        ("Pink", new Rgba(225, 70, 160), "Pip"), ("Black", new Rgba(35, 35, 35), "Grim"),
        ("Yellow", new Rgba(230, 190, 20), "Sunny"), ("Brown", new Rgba(130, 85, 45), "Bruno"),
    };

    /// <summary>Roster indexes for each side in team fights, in the order they join as the team size grows.</summary>
    private static readonly int[][] TeamPicks = { new[] { 0, 3, 6, 8, 9 }, new[] { 1, 5, 4, 7, 2 } };
    public int TeamSize => Math.Clamp(Settings.TeamSize, 2, 5);

    public const float RespawnDelay = 2.6f;
    public const float BaseParryWindow = 0.14f;

    public float Width { get; private set; }
    public float Height { get; private set; }
    public float Ground => Height - 6;
    /// <summary>
    /// Seconds played. Added up as a double: the overlay can run for days, and a float that size loses whole frames
    /// (after about six days a 60th of a second no longer registers at all, and every timer stops).
    /// </summary>
    public float Time => (float)_elapsed;
    private double _elapsed;
    public bool Learning { get; set; } = true;
    public SaveData Save { get; }
    public Settings Settings { get; private set; }
    public GameMode Mode { get; }
    public int[] TeamKOs { get; } = new int[2];

    /// <summary>1 normally; drops briefly for slow-motion finishers.</summary>
    public float TimeScale { get; private set; } = 1f;
    private float _slowMoLeft;

    public readonly List<Fighter> Fighters = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<Strike> Strikes = new();
    public readonly List<StuckProjectile> Stuck = new();
    public readonly List<Particle> Particles = new();
    public readonly List<Particle> Rings = new();   // impact shockwaves (Size = final radius)
    public readonly List<FloatingText> Texts = new();
    public readonly List<Pickup> Pickups = new();

    /// <summary>Raised after every knockout (good moment to save).</summary>
    public event Action? KnockOut;
    /// <summary>Sound cue: kind, volume 0..1, pan -1..1.</summary>
    public event Action<SoundKind, float, float>? Sound;

    private readonly Random _rng;
    private readonly List<Action> _pending = new();

    public Game(float width, float height, Settings settings, SaveData save, int seed)
    {
        Width = width; Height = height; Save = save; Settings = settings; Mode = settings.Mode;
        Learning = settings.Learning;
        _rng = new Random(seed);
        RegenerateTerrain();
        SpawnForMode();
    }

    /// <summary>Simple setup used by the test bench: flat ground, no events, no slow motion.</summary>
    public Game(float width, float height, GameMode mode, int ffaCount, SaveData save, int seed)
        : this(width, height, new Settings
        {
            Mode = mode, Fighters = ffaCount, Terrain = TerrainMode.None, SlowMotion = false, Ragdolls = true,
            Bosses = EventRate.Off, Tournaments = EventRate.Off, SuddenDeath = false, LevelBonuses = false, FallDamage = true,
            Companions = false, Critters = false, LootChests = false, Building = false, WorldEvents = EventRate.Off, Weather = WeatherSetting.Off, DayNight = false, Personalities = false, Taunts = false, Forts = false, Aliens = false, Mounts = false, Dynasties = false, TaskbarEvents = false, DailyChallenges = false, Villages = false,
        }, save, seed) { }

    public Game(float width, float height, int fighterCount, SaveData save, int seed)
        : this(width, height, fighterCount <= 2 ? GameMode.Duel : GameMode.FreeForAll, fighterCount, save, seed) { }

    private void SpawnForMode()
    {
        Fighters.Clear();
        int[] picks = Mode switch
        {
            GameMode.Teams => TeamPicks[0].Take(TeamSize).Concat(TeamPicks[1].Take(TeamSize)).ToArray(), // warm colours vs cool
            GameMode.FreeForAll => Enumerable.Range(0, Math.Clamp(Settings.Fighters, 3, Roster.Length)).ToArray(),
            _ => new[] { 0, 1 },
        };
        for (int i = 0; i < picks.Length; i++)
        {
            var f = CreateFighter(picks[i]);
            int n = TeamSize;
            f.Team = Mode switch { GameMode.Teams => i < n ? 0 : 1, _ => i };
            f.X = Mode == GameMode.Teams
                ? (f.Team == 0 ? Width * (0.08f + 0.07f * i) : Width * (0.92f - 0.07f * (i - n)))
                : Width * (i + 1) / (picks.Length + 1);
            f.Facing = f.X < Width / 2 ? 1 : -1;
            Fighters.Add(f);
        }
        RoundStart = Time;
    }

    /// <summary>Adds another fighter at runtime (it walks in from an edge). Free for all only.</summary>
    public Fighter? AddFighter()
    {
        if (Mode != GameMode.FreeForAll || Tournament != null) return null;
        var used = Fighters.Select(f => f.Name).ToHashSet();
        int idx = Enumerable.Range(0, Roster.Length).FirstOrDefault(i => !used.Contains(Roster[i].Name), -1);
        if (idx < 0) return null;
        var f = CreateFighter(idx);
        f.Team = Fighters.Count == 0 ? 0 : Fighters.Max(o => o.Team) + 1;
        Fighters.Add(f);
        Respawn(f);
        return f;
    }

    public FighterRecord RecordFor(int rosterIndex)
    {
        var (name, _, nick) = Roster[rosterIndex];
        if (!Save.Fighters.TryGetValue(name, out var rec))
        {
            rec = new FighterRecord { Name = name, DisplayName = nick, Aggression = _rng.Range(-1f, 1f) };
            Save.Fighters[name] = rec;
        }
        if (string.IsNullOrWhiteSpace(rec.DisplayName)) rec.DisplayName = nick;
        EnsureTrait(rec);
        EnsureGenes(rec);
        EnsureStyle(rec);
        // Brains from an older version with fewer moves can't be reused.
        if (rec.Brain.Q.Values.Any(q => q.Length != Brain.ActionCount)) rec.Brain = new BrainData();
        return rec;
    }

    private Fighter CreateFighter(int rosterIndex)
    {
        var rec = RecordFor(rosterIndex);
        GearCatalog.UnlockForLevel(rec);
        var brain = new Brain(rec.Brain, new Random(_rng.Next()));
        var f = new Fighter(rec.Name, Roster[rosterIndex].Color, rec, brain, Armory.RandomLoadout(_rng, null, Settings.SciFi, Settings.Enchanted, Settings.Eras))
        {
            LevelBonuses = Settings.LevelBonuses,
        };
        f.Hp = f.MaxHp;
        return f;
    }

    public void Resize(float width, float height)
    {
        Width = width; Height = height;
        foreach (var f in Fighters) f.X = Math.Clamp(f.X, 12, Width - 12);
        RegenerateTerrain();
    }

    /// <summary>Change settings that don't need a new game.</summary>
    public void ApplySettings(Settings s)
    {
        bool terrainChanged = s.Terrain != Settings.Terrain;
        Settings = s;
        Learning = s.Learning;
        foreach (var f in Fighters) f.LevelBonuses = s.LevelBonuses;
        if (terrainChanged) RegenerateTerrain();
    }

    /// <summary>Queue a change to run at the start of the next update (safe from any thread-free callback).</summary>
    public void Post(Action a) => _pending.Add(a);

    public bool Enemies(Fighter a, Fighter b)
    {
        if (a == b) return false;
        if (a.Ally || b.Ally) { var o = a.Ally ? b : a; return !o.Ally && o.IsBoss; }
        if (BossWarEnemies(a, b) is { } bw) return bw;
        if (a.IsBoss || b.IsBoss) return a.IsBoss != b.IsBoss;
        if (((Boss != null && Boss.Alive) || KrakenOn) && !(BossWar && Mode == GameMode.Teams && Tournament == null)) return false; // everyone teams up against the boss
        if (Truce || InvasionOn) return false;   // everyone together against the invaders
        return a.Team != b.Team;
    }

    private void Emit(SoundKind kind, float volume = 1f, float x = -1)
    {
        float pan = x < 0 ? 0 : Math.Clamp((x / Math.Max(1, Width)) * 2 - 1, -1, 1);
        Sound?.Invoke(kind, volume, pan);
    }

    // ------------------------------------------------------------------ update

    public void Update(float realDt)
    {
        if (_pending.Count > 0)
        {
            var todo = _pending.ToArray();
            _pending.Clear();
            foreach (var a in todo) a();
        }

        if (_slowMoLeft > 0)
        {
            _slowMoLeft -= realDt;
            TimeScale = _slowMoLeft > 0 ? 0.3f : 1f;
        }
        float dt = realDt * TimeScale;
        _elapsed += dt;

        foreach (var f in Fighters.ToArray())
            if (f.IsBoss && f.BossKind == BossKind.Dragon) UpdateDragon(f, dt);
            else if (IsTank(f)) UpdateTank(f, dt);
            else if (f.IsBoss && f.BossKind == BossKind.Tentacle) UpdateTentacleFull(f, dt);
            else { UpdateFighter(f, dt); Painter.Animate(this, f, dt); RecordTrail(f); }
        Separate();
        UpdatePickups(dt);
        UpdateProjectiles(dt);
        UpdateStrikes(dt);
        UpdateEffects(dt);
        UpdateSpeech(dt);
        UpdateForts(dt);
        UpdateWeather(dt);
        UpdateLoot(dt);
        UpdateKingdomPerks(dt);
        UpdateFires(dt);
        UpdateMonsters(dt);
        UpdateBuilding(dt);
        UpdateChallenge(dt);
        UpdateTaskbar(dt);
        UpdateCommentary(dt);
        UpdateEvents(dt);
        UpdateLegendVisits();
        UpdateTimeRift(dt);
        RecordReplay(dt);
        UpdateDelayedShots();
        Shake = Math.Max(0, Shake - realDt * 1.5f);
    }

    private Fighter? FindTarget(Fighter f)
    {
        Fighter? best = null;
        float bestD = float.MaxValue;
        foreach (var o in Fighters)
        {
            if (!Enemies(f, o) || !o.Targetable) continue;
            float d = Math.Abs(o.X - f.X) + Math.Abs(o.Y - f.Y) * 1.5f;
            // Prefer a wounded enemy a little (finish them off), and hold a grudge against a rival.
            d -= (o.MaxHp - o.Hp) * 0.4f + DuelTargetBonus(f, o) + DefendBonus(f, o) + (o.LegHurt > 0 ? 25 : 0);
            if (f.Record.Rival == o.Name) d -= 60;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best;
    }

    private void UpdateFighter(Fighter f, float dt)
    {
        if (f.HitStop > 0 && f.State != FState.Dead) { f.HitStop -= dt; return; }
        f.StateTime += dt;
        f.DodgeCooldown -= dt;
        f.RollCooldown -= dt;
        f.LeapCooldown -= dt;
        f.FlinchCooldown -= dt;
        f.SayCooldown -= dt;
        if (!f.SaidHurt && f.Alive && f.Hp < f.MaxHp * 0.35f) OnHurt(f, f.LastHitBy);
        SecondWind(f);
        if (f.Alive && f.MaxHp > 0) f.LowPoint = Math.Min(f.LowPoint, f.Hp / f.MaxHp);
        f.FlankCooldown -= dt;
        f.PerchCooldown -= dt;
        UpdateStamina(f, dt);
        f.TickDecisions(dt, Learning);
        if (f.InspiredUntil > 0 && f.InspiredUntil < Time) f.InspiredUntil = 0;

        if (f.State == FState.Waiting) return;
        if (f.State == FState.Dead)
        {
            f.DeathTime += dt;
            if (f.Ragdoll != null) f.Ragdoll.Step(dt, FloorScreenY, Width);
            else { f.WalkVX = 0; Integrate(f, dt, clamp: true); }
            if (f.DeathTime >= RespawnDelay) OnDeathTimeout(f);
            return;
        }
        if (f.State == FState.Grabbed) { f.WalkVX = 0; return; } // the mouse moves it
        if ((f.Legend != null || f.FrogUntil > 0) && LegendOverride(f, dt)) return;

        if (f.OnFire(Time))
        {
            if (Raining) f.BurnUntil -= dt; // the rain puts it out twice as fast
            f.Hp -= 2.5f * dt;
            if (_rng.NextDouble() < dt * 20) Flame(f);
            if (f.Hp <= 0) { KnockOutFighter(f, f.LastHitBy); return; }
        }

        var prevTarget = f.Target;
        var t = f.Target = FindTarget(f);
        if (t != null && t != prevTarget && f.State != FState.Entering) OnNewTarget(f, t);
        if (t != null && f.State is FState.Idle or FState.Block or FState.Windup or FState.Hurt or FState.Victory)
            f.Facing = t.X >= f.X ? 1 : -1;

        if (f.Weapon.Ranged && !f.Loaded && f.State is not (FState.Windup or FState.Strike))
        {
            // Reloading is slower on the move (but archers can still back off while they do it).
            bool moving = Math.Abs(f.WalkVX) > 1 || f.State == FState.Dodge || f.Airborne;
            f.ReloadLeft -= moving ? dt * 0.6f : dt;
            if (f.ReloadLeft <= 0)
            {
                f.Loaded = true;
                if (f.AmmoFor == f.Weapon && f.Ammo <= 0) f.Ammo = f.Weapon.Mag;
            }
        }
        UpdateBurst(f, dt);
        UpdateMechPilot(f, dt);
        UpdateLegend(f, dt);
        UpdateAilments(f, dt);
        UpdateInjuries(f, dt);

        f.WalkVX = 0;
        f.HopY = 0;
        switch (f.State)
        {
            case FState.Entering:
                int dir = f.X < Width / 2 ? 1 : -1;
                f.Facing = dir;
                f.WalkVX = dir * f.WalkSpeed * 1.2f;
                if (f.X > 60 && f.X < Width - 60) EnterIdle(f);
                break;

            case FState.Idle:
                if (f.Airborne || f.ClimbTop >= 0) break; // no decisions mid-jump or mid-climb
                if (PerchStep(f, t)) break;
                if (t != null && ChargeStep(f, t)) break;
                if (t != null && ShadowStep(f, t)) break;
                if (t != null && HealRetreatStep(f, t, dt)) break;
                if (t != null && BaitStep(f, t)) break;
                if (StartRaidStep(f, dt)) break;
                if (RaidStep(f, t, dt)) break;
                if (t == null) { f.CurrentAction = FAction.Hold; f.PendingBlock = 0; WanderHome(f); break; }
                if (f.PendingBlock > 0)
                {
                    // Waiting to raise a timed block exactly when the blow lands.
                    f.PendingBlock -= dt;
                    if (f.PendingBlock <= 0) f.SetState(FState.Block, _rng.Range(0.3f, 0.45f));
                    break;
                }
                f.DecisionTimer -= dt;
                if (f.DecisionTimer <= 0) ConsiderPickup(f, t);
                if (f.WantPickup is { } want && !want.Taken)
                {
                    // Going for a weapon on the ground; only stop to deal with an incoming blow.
                    var (_, danger, _) = Context(f, t);
                    if (danger is 1 or 3 && f.DecisionTimer <= 0) { f.WantPickup = null; Decide(f, t); }
                    else
                    {
                        f.WalkVX = Math.Sign(want.Pos.X - f.X) * f.WalkSpeed * 1.15f;
                        if (f.WalkVX != 0) f.Facing = Math.Sign(f.WalkVX);
                        if (Math.Abs(want.Pos.X - f.X) < 6) f.WantPickup = null;
                        if (f.DecisionTimer <= 0) f.DecisionTimer = 0.2f;
                        break;
                    }
                }
                if (TryFinisher(f, t)) break;
                if (f.DecisionTimer <= 0) Decide(f, t);
                if (f.State != FState.Idle || f.PendingBlock > 0) break;
                MoveForAction(f, t);
                break;

            case FState.Windup:
                UpdateFeint(f, t);
                if (f.State != FState.Windup) break;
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
                f.Y = MathUtil.Lerp(f.LeapFromY, f.LeapToY, k) + MathF.Sin(MathF.PI * k) * 38;
                if (f.StateTime >= f.StateDur)
                {
                    f.Y = f.LeapToY;
                    f.FloorY = SupportAt(f.X + f.LeapVX * dt, f.Y);
                    if (f.FloorY < f.Y - 2) { f.Airborne = true; f.VY = 0; f.FallStartY = f.Y; }
                    else f.Y = f.FloorY;
                    Dust(f);
                    EnterStrike(f);
                }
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
                if (f.Binding) { UpdateBind(f, dt); if (f.Binding || f.State != FState.Block) break; }
                // With a shield up you can keep pushing toward an archer.
                if (f.Shield != null && t != null && t.Weapon.Ranged && Math.Abs(t.X - f.X) > 40)
                    f.WalkVX = f.Facing * f.WalkSpeed * 0.5f;
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;

            case FState.Dodge:
                f.HopY = f.Ducking ? 0 : MathF.Sin(MathF.PI * MathUtil.Clamp01(f.StateTime / f.StateDur)) * (f.Rolling ? 10 : 7);
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;

            case FState.Victory:
                f.HopY = f.StateTime < 0.5f ? MathF.Sin(MathF.PI * f.StateTime / 0.5f) * 14 : 0;
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;

            case FState.Thrown:
                break; // flying; landing handled in Integrate

            default: // Recover, Hurt, Stunned
                if (f.StateTime >= f.StateDur) EnterIdle(f);
                break;
        }

        f.WalkPhase += Math.Abs(f.State == FState.Leap || f.Airborne ? 0 : f.WalkVX) * dt * 0.11f / f.Size;
        Integrate(f, dt, clamp: f.State != FState.Entering);
    }

    // ------------------------------------------------------------------ movement and terrain physics

    private void Integrate(Fighter f, float dt, bool clamp)
    {
        float oldX = f.X;
        f.X += (f.WalkVX * WeatherWalkMul + f.KX + (f.Airborne ? f.JumpVX : 0)) * dt;
        BlockByBarricades(f, oldX);
        f.KX *= MathF.Exp((f.Horse != null && f.ChargeMode == 1 ? -1.5f : -7f) * dt);   // a galloping horse carries on through the swing
        if (clamp)
        {
            if (f.X < 12) { f.X = 12; f.KX = Math.Max(0, f.KX); f.JumpVX = Math.Max(0, f.JumpVX) * 0.5f; }
            if (f.X > Width - 12) { f.X = Width - 12; f.KX = Math.Min(0, f.KX); f.JumpVX = Math.Min(0, f.JumpVX) * 0.5f; }
        }
        if (f.State == FState.Leap) return; // the leap sets Y itself
        if (f.ClimbTop >= 0 && Climb(f, dt)) return;

        if (f.Airborne)
        {
            float before = f.Y;
            f.VY -= Fighter.Gravity * dt;
            f.Y += f.VY * dt;
            float ceiling = Ground - f.Height - 8;
            if (f.Y > ceiling) { f.Y = ceiling; f.VY = Math.Min(0, f.VY); }
            float support = SupportAt(f.X, Math.Max(before, f.Y));
            if (f.VY <= 0 && f.Y <= support)
            {
                float landingSpeed = -f.VY;
                f.Y = f.FloorY = support;
                f.Airborne = false;
                f.JumpVX = 0;
                f.VY = 0;
                Land(f, f.Climbing ? 0 : landingSpeed);
                f.Climbing = false;
            }
            return;
        }

        float floor = SupportAt(f.X, f.FloorY);
        if (floor < f.FloorY - 1)
        {
            // Walked or got knocked off an edge.
            f.Airborne = true;
            f.VY = 0;
            f.JumpVX = f.WalkVX * 0.6f;
            f.FallStartY = f.FloorY;
            f.Y = f.FloorY + f.HopY;
            return;
        }
        f.FloorY = floor;
        f.Y = f.FloorY + f.HopY;
    }

    private void Land(Fighter f, float landingSpeed)
    {
        float drop = f.FallStartY - f.Y;
        if (f.State == FState.Thrown)
        {
            float impact = MathF.Sqrt(f.ThrowVX * f.ThrowVX + landingSpeed * landingSpeed);
            float dmg = Math.Max(0, impact - 420) / 25;
            f.KX = f.ThrowVX * 0.4f;
            Dust(f); Dust(f);
            Emit(SoundKind.Land, 0.8f, f.X);
            if (dmg >= 1)
            {
                f.Hp -= dmg;
                DamageText(dmg, new Vec2(f.X, Ground - f.Y - 80));
                if (f.Hp <= 0) { KnockOutFighter(f, f.LastHitBy); return; }
            }
            f.SetState(FState.Stunned, dmg > 5 ? 0.9f : 0.4f);
            return;
        }
        if (drop > 80) { Dust(f); Emit(SoundKind.Land, Math.Min(1, drop / 300), f.X); }
        if (Settings.FallDamage && drop > 260)
        {
            float dmg = (drop - 260) / 12;
            f.Hp -= dmg;
            DamageText(dmg, new Vec2(f.X, Ground - f.Y - 80));
            if (f.State is FState.Idle or FState.Recover) f.SetState(FState.Hurt, 0.3f);
            if (f.Hp <= 0) KnockOutFighter(f, f.LastHitBy);
        }
    }

    /// <summary>Height of the highest platform under x that is at or below height y.</summary>
    public float SupportAt(float x, float y)
    {
        float best = 0;
        foreach (var p in Platforms)
            if (p.Height <= y + 3 && p.Height > best && p.Covers(x)) best = p.Height;
        return best;
    }

    private float FloorScreenY(float x, float screenY) => Ground - SupportAt(x, Ground - screenY);

    private int PlatformIndex(float x, float floorY)
    {
        int best = 0;
        float bestDiff = float.MaxValue;
        for (int i = 0; i < Platforms.Count; i++)
        {
            var p = Platforms[i];
            if (!p.Covers(x, 2)) continue;
            float diff = Math.Abs(p.Height - floorY);
            if (diff < bestDiff) { bestDiff = diff; best = i; }
        }
        return best;
    }

    private void Jump(Fighter f, float landX, float landHeight)
    {
        float rise = Math.Max(30, landHeight - f.FloorY + 30);
        f.VY = MathF.Sqrt(2 * Fighter.Gravity * rise);
        float dh = landHeight - f.FloorY;
        float disc = f.VY * f.VY - 2 * Fighter.Gravity * dh;
        float tFlight = (f.VY + MathF.Sqrt(Math.Max(0, disc))) / Fighter.Gravity;
        f.JumpVX = (landX - f.X) / Math.Max(0.2f, tFlight);
        f.Airborne = true;
        f.FallStartY = Math.Max(f.FloorY, landHeight);
        if (Math.Abs(landX - f.X) > 2) f.Facing = landX > f.X ? 1 : -1;
        Dust(f);
        Emit(SoundKind.Jump, 0.4f, f.X);
    }

    /// <summary>Walks (or jumps) toward the platform the target is on. Returns true if it is handling movement.</summary>
    private bool Navigate(Fighter f, Fighter t)
    {
        if (Platforms.Count <= 1) return false;
        int cur = PlatformIndex(f.X, f.FloorY);
        int dst = PlatformIndex(t.X, t.Airborne ? SupportAt(t.X, t.Y) : t.FloorY);
        if (cur == dst) return false;
        int next = Navigator.NextHop(Platforms, cur, dst);
        var c = Platforms[cur];
        if (next < 0 && TryLadder(f, Platforms[cur], Platforms[dst])) return true;
        if (next < 0)
        {
            // Can't get there: wait below them.
            float wait = Math.Clamp(t.X, c.Left + 10, c.Right - 10);
            if (Math.Abs(wait - f.X) > 10) f.WalkVX = Math.Sign(wait - f.X) * f.WalkSpeed;
            return true;
        }
        var n = Platforms[next];
        if (n.Height > c.Height + 5)
            GoUp(f, c, n);
        else
        {
            // Drop down: walk off the edge closest to where we want to land.
            float aim = Math.Clamp(t.X, n.Left, n.Right);
            float edge = Math.Abs(aim - c.Left) < Math.Abs(aim - c.Right) ? c.Left - 6 : c.Right + 6;
            if (c.Covers(aim)) edge = aim < c.Center ? c.Left - 6 : c.Right + 6;
            f.WalkVX = Math.Sign(edge - f.X) * f.WalkSpeed;
            if (f.WalkVX != 0) f.Facing = Math.Sign(f.WalkVX);
        }
        return true;
    }

    private void MoveForAction(Fighter f, Fighter t)
    {
        float d = Math.Abs(t.X - f.X);
        bool sameLevel = Math.Abs(t.Y - f.Y) < 30 * f.Size;
        switch (f.CurrentAction)
        {
            case FAction.Advance:
                if (TryFlank(f, t)) break;
                if (!sameLevel && !f.Weapon.Ranged && Navigate(f, t)) break;
                float want = f.Weapon.MaxRange > 0 ? f.Weapon.MaxRange * 0.7f : f.Weapon.Ranged ? 280 : f.Reach * 0.85f;
                float oppReach = t.Reach;
                if (!f.Weapon.Ranged && f.Reach > oppReach + 15)
                    want = Math.Min(f.Reach * 0.95f, oppReach + 15); // stay just outside their reach
                // Melee fighters sprint at an archer who is reloading.
                bool closer = !f.Weapon.Ranged || f.Weapon.MaxRange > 0;   // melee, or a gun that only works up close
                float sprint = t.Healing ? 1.35f : t.Weapon.Ranged && t.Weapon.MaxRange <= 0 && closer ? (t.Loaded ? 1.3f : 1.5f) : 1f;
                if (d > want) f.WalkVX = f.Facing * f.WalkSpeed * sprint;
                else f.DecisionTimer = Math.Min(f.DecisionTimer, 0.05f);
                break;
            case FAction.Hold:
                if (f.Weapon.Ranged) TryTakeHighGround(f, t);
                else Footwork(f, t);
                break;
            case FAction.Retreat:
                // Archers back off at full speed (and climb onto ledges to get away); melee fighters step back more carefully.
                if (f.Weapon.Ranged && TryEscapeUp(f, t)) break;
                f.WalkVX = -f.Facing * f.WalkSpeed * (f.Weapon.Ranged ? 0.72f : 0.75f);
                break;
        }
    }

    /// <summary>A ranged fighter jumps up onto a ledge behind or above it, to get away from someone close.</summary>
    private bool TryEscapeUp(Fighter f, Fighter t)
    {
        if (Platforms.Count <= 1 || f.LeapCooldown > 0 || Math.Abs(t.X - f.X) > 200) return false;
        var cur = Platforms[PlatformIndex(f.X, f.FloorY)];
        int away = -f.Facing;
        foreach (var p in Platforms)
        {
            if (p.Height <= cur.Height + 40 || p.Height > cur.Height + Navigator.MaxJumpUp || !Navigator.CanHop(cur, p)) continue;
            // The ledge must be reachable just behind us (or overhead), not past the enemy.
            float landX = Math.Clamp(f.X + away * 30, p.Left + 14, p.Right - 14);
            if (Math.Abs(landX - f.X) > 90 || Math.Sign(landX - t.X) != Math.Sign(f.X - t.X)) continue;
            if (!cur.Covers(f.X)) continue;
            f.LeapCooldown = 2.5f;
            Jump(f, landX, p.Height);
            f.Facing = t.X >= f.X ? 1 : -1; // keep looking at them
            return true;
        }
        return false;
    }

    private void WanderHome(Fighter f)
    {
        // Nobody to fight: drift back toward the middle of the arena floor.
        if (f.FloorY > 0 || Math.Abs(f.X - Width / 2) < Width * 0.3f) return;
        f.WalkVX = Math.Sign(Width / 2 - f.X) * f.WalkSpeed * 0.5f;
    }

    private void EnterIdle(Fighter f)
    {
        f.SetState(FState.Idle);
        f.HopY = 0;
        f.Combo = 0;
        f.PendingBlock = 0;
        f.Feinting = false;
        f.Plunging = false;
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
            if ((a.State == FState.Dodge && a.Rolling) || a.State == FState.Leap
                || (b.State == FState.Dodge && b.Rolling) || b.State == FState.Leap) continue; // rolls and leaps pass
            if ((a.Horse != null && a.ChargeMode == 1) || (b.Horse != null && b.ChargeMode == 1)) continue; // so does a galloping horse
            if (Math.Abs(a.Y - b.Y) > 30) continue;
            float dx = b.X - a.X;
            float overlap = 16 * (a.Size + b.Size) / 2 + 2 - Math.Abs(dx);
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
        float myR = f.Reach, oppR = t.Reach;
        bool sameLevel = Math.Abs(t.Y - f.Y) < 30 * f.Size;

        int band;
        if (f.Weapon.Ranged)
            band = d < 70 ? 0 : (oppR > 0 && d <= oppR + 60) ? 1 : d < 300 ? 2 : 3;
        else if (!sameLevel)
            band = 3;
        else
            band = d <= myR * 0.95f ? 0 : (oppR > myR && d <= oppR + 10) ? 1 : d <= Math.Max(myR, oppR) + 90 ? 2 : 3;

        int threat = 0;
        foreach (var p in Projectiles)
        {
            if (!Enemies(p.Owner, f)) continue;
            float dx = f.X - p.Pos.X;
            if (Math.Abs(dx) < 220 && (Math.Sign(p.Vel.X) == Math.Sign(dx) || (p.Fuse >= 0 && Math.Abs(dx) < 80))) { threat = 3; break; }
        }
        foreach (var s in Strikes)
            if (!s.Fired && (s.God || Enemies(s.Owner, f)) && Math.Abs(s.X - f.X) < 40) { threat = 3; break; }
        if (threat == 0)
        {
            var spec = t.Spec(t.Attack);
            if (t.State == FState.Leap && t.Target == f) threat = 1;
            else if (t.State is FState.Windup or FState.Strike)
            {
                bool shot = t.Weapon.Ranged && t.Attack is not (AttackKind.Kick or AttackKind.Bash);
                // A bow being drawn far away isn't worth reacting to yet: keep closing in, react to the arrow itself.
                if (shot) { if (d < 200 || t.Weapon.Special == WeaponSpecial.Lightning) threat = 3; }
                else if (sameLevel && (t.Attack == AttackKind.Leap || d <= spec.Reach + 25)) threat = 1;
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
        bool sameLevel = Math.Abs(t.Y - f.Y) < 30 * f.Size;
        float reach = f.Reach;
        var valid = new bool[Brain.ActionCount];
        // Archers never walk toward a fighter that is already close.
        float maxR = f.Weapon.MaxRange;
        valid[(int)FAction.Advance] = maxR > 0 ? d > maxR * 0.75f : ranged ? d > 330 : d > 22 * f.Size || !sameLevel;
        valid[(int)FAction.Retreat] = !cornered;
        valid[(int)FAction.Hold] = true;
        valid[(int)FAction.Attack] = ranged ? f.Loaded && (maxR <= 0 || d < maxR) : sameLevel && d <= reach * 1.05f;
        valid[(int)FAction.Quick] = ranged ? f.Loaded && f.Weapon.Special is not (WeaponSpecial.Lightning or WeaponSpecial.Meteor) && (maxR <= 0 || d < maxR) : sameLevel && d <= reach * 0.95f;
        valid[(int)FAction.Heavy] = ranged ? f.Loaded && (maxR <= 0 || d < maxR) : sameLevel && d <= reach * 1.08f && f.Stamina >= StaminaCost(AttackKind.Heavy);
        valid[(int)FAction.Kick] = sameLevel && d <= Fighter.KickReach * f.Size + 4;
        // a shield bash
        valid[(int)FAction.Bash] = sameLevel && f.Shield != null && d <= 42 * f.Size;
        valid[(int)FAction.Block] = true;
        // Against a wall the only way out is a (rare) roll past them; otherwise a quick backstep.
        // A backstep can't outrun an arrow, so against shots only a roll counts.
        // Shots are ducked under (or stepped away from), not rolled through.
        bool needRoll = cornered && threat != 3;
        valid[(int)FAction.Dodge] = (needRoll ? f.RollCooldown <= 0 && f.Stamina >= 22 : f.DodgeCooldown <= 0) && f.Stamina >= 8;
        // A plunge: jump down onto someone below for extra damage.
        bool plunge = !ranged && !t.Airborne && t.Y < f.Y - 20 && d < 200 && d > 20;
        valid[(int)FAction.Leap] = !ranged && f.LegHurt <= 0 && f.LeapCooldown <= 0 && f.Stamina >= StaminaCost(AttackKind.Leap)
            && ((sameLevel && d > 70 && d < 200) || plunge);

        float oppReach = t.Reach;
        float theirLeft = t.State == FState.Windup ? t.StateDur - t.StateTime : 0;
        var situation = new Situation(band, threat, ranged, f.Loaded, f.Shield != null, f.Record.Aggression,
            Outrange: !ranged && reach > oppReach + 15 && d > oppReach,
            CanBeatWindup: !ranged && theirLeft > f.Spec(AttackKind.Quick).Windup + 0.04f && d <= reach * 0.95f,
            TargetRanged: t.Weapon.Ranged, Cornered: cornered);
        var prior = Brain.Prior(situation);

        string ctx = $"{band}{threat}{(cornered ? 1 : 0)}";
        string general = (ranged ? "r" : "m") + ctx;
        string matchup = $"{f.Loadout.Key}>{t.Loadout.Key}:{ctx}";
        // Impatience: the longer nobody has landed a blow, the more they want to press in.
        // Not learned, so the fighters can't learn to just stand around.
        var bias = new double[Brain.ActionCount];
        float boredom = Math.Max(0, Time - Math.Max(f.LastCombatTime, t.LastCombatTime) - 1.5f);
        double b = Math.Min(0.8, boredom * 0.15);
        if (ranged)
        {
            // An archer's impatience means shooting more, never walking in.
            bias[(int)FAction.Attack] += b; bias[(int)FAction.Heavy] += b * 0.5;
        }
        else
        {
            bias[(int)FAction.Advance] += b; bias[(int)FAction.Attack] += b; bias[(int)FAction.Kick] += b * 0.5;
            bias[(int)FAction.Leap] += b * 0.5; bias[(int)FAction.Heavy] += b * 0.5;
            bias[(int)FAction.Retreat] -= b; bias[(int)FAction.Hold] -= b * 0.5;
        }
        if (threat == 0) bias[(int)FAction.Block] -= b * 0.5;
        TraitBias(f, t, bias, ranged);
        StyleBias(f, bias, ranged);
        LedgeBias(f, t, bias);
        if (f.G?.Flaws.Contains("Hot-headed") == true) { bias[(int)FAction.Attack] += 0.2; bias[(int)FAction.Hold] -= 0.2; bias[(int)FAction.Block] -= 0.1; }
        if (t.Healing) { bias[(int)FAction.Advance] += 0.7; bias[(int)FAction.Attack] += 0.3; bias[(int)FAction.Retreat] -= 0.5; }
        if (f.Record.Rival == t.Name) { bias[(int)FAction.Attack] += 0.15; bias[(int)FAction.Heavy] += 0.15; bias[(int)FAction.Advance] += 0.1; }
        if (!sameLevel && !ranged) bias[(int)FAction.Advance] += 0.5;
        // A short-range gun (the flamethrower) has to walk in to use it, whatever the other side holds.
        if (f.Weapon.MaxRange > 0 && d > f.Weapon.MaxRange * 0.8f) { bias[(int)FAction.Advance] += 1.2; bias[(int)FAction.Hold] -= 0.6; bias[(int)FAction.Retreat] -= 0.6; }
        if (plunge) bias[(int)FAction.Leap] += 0.6;
        ReadsBias(f, t, bias, band);
        StaminaBias(f, t, bias, ranged);
        int a = f.Brain.Choose(general, matchup, prior, valid, bias);
        Observe(f, (FAction)a);
        // Close-range tactics are learned; long-range positioning stays on instinct
        // (its payoff comes too late for this simple learner to judge fairly).
        if (sameLevel && (band <= 1 || threat != 0 || a == (int)FAction.Leap))
            f.Open.Add(new Decision { GeneralKey = general, MatchupKey = matchup, Action = a, Prior = prior[a] });
        Execute(f, t, (FAction)a, cornered, threat);
    }

    private void Execute(Fighter f, Fighter t, FAction a, bool cornered, int threat)
    {
        f.CurrentAction = a;
        switch (a)
        {
            case FAction.Advance: f.DecisionTimer = _rng.Range(0.25f, 0.5f); break;
            case FAction.Retreat: f.DecisionTimer = _rng.Range(0.3f, 0.6f); break;
            case FAction.Hold: f.DecisionTimer = _rng.Range(0.15f, 0.4f); break;
            case FAction.Attack:
                StartAttack(f, AttackKind.Normal);
                if (_rng.NextDouble() < FeintChance(f, t)) f.Feinting = true;
                break;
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
            {
                // Mostly a quick hop back out of reach. Shots and flat cuts get ducked under. A full roll
                // (which slips past anything) is rare and always goes forward, past the enemy: to escape a
                // corner, or now and then for flair when they're right in your face.
                bool duck = threat == 3 ? IncomingShot(f) : threat == 1 && t.SwingVariant == 1 && t.Attack == AttackKind.Normal;
                bool roll = !duck && f.LegHurt <= 0 && f.RollCooldown <= 0 && f.Stamina >= 22 && threat != 3
                    && (cornered || (Math.Abs(t.X - f.X) < f.Reach * 0.8f && _rng.NextDouble() < 0.05));
                f.Stamina -= roll ? 22 : duck ? 6 : 8;
                f.Rolling = roll;
                f.Ducking = duck;
                f.DodgeCooldown = 0.8f;
                if (duck)
                {
                    f.SetState(FState.Dodge, 0.42f);
                    f.DodgeDir = 0;
                    DodgeCount[1]++;
                }
                else if (roll && cornered && !f.Airborne && !t.Airborne && Math.Abs(t.Y - f.Y) < 20 && _rng.NextDouble() < 0.7
                    && TryVault(f, t))
                {
                    f.Rolling = false;
                }
                else if (roll)
                {
                    DodgeCount[2]++;
                    f.SetState(FState.Dodge, 0.38f);
                    f.DodgeDir = 1;
                    f.KX = f.Facing * f.DodgeDir * 340;
                    f.RollCooldown = 3.5f;
                    Dust(f);
                }
                else
                {
                    DodgeCount[0]++;
                    f.SetState(FState.Dodge, 0.22f);
                    f.DodgeDir = -1;
                    f.KX = -f.Facing * 330;
                }
                break;
            }
        }
    }

    /// <summary>Backed into a corner: spring right over the enemy's head and land behind them.</summary>
    private bool TryVault(Fighter f, Fighter t)
    {
        int side = Math.Sign(t.X - f.X); if (side == 0) side = -f.Facing;
        float landX = t.X + side * 44 * t.Size;
        if (landX < 20 || landX > Width - 20 || Math.Abs(SupportAt(landX, t.FloorY) - t.FloorY) > 3) return false;
        Jump(f, landX, t.FloorY);
        f.VY = Math.Max(f.VY, MathF.Sqrt(2 * Fighter.Gravity * (95 * t.Size)));
        float tFlight = 2 * f.VY / Fighter.Gravity;
        f.JumpVX = (landX - f.X) / tFlight;
        AddText("vault!", new Vec2(f.X, Ground - f.Y - f.Height - 18), 8, f.Color);
        DodgeCount[3]++;
        return true;
    }

    /// <summary>How often each kind of dodge was used: backstep, duck, roll, vault (for the test bench).</summary>
    public readonly int[] DodgeCount = new int[4];

    /// <summary>Is an enemy arrow, bolt or thrown weapon flying at f (something a duck gets under)?</summary>
    private bool IncomingShot(Fighter f)
    {
        foreach (var p in Projectiles)
        {
            if (!Enemies(p.Owner, f) || p.Fuse >= 0 || p.Special == WeaponSpecial.Explode) continue;
            float dx = f.X - p.Pos.X;
            if (Math.Abs(dx) < 260 && Math.Sign(p.Vel.X) == Math.Sign(dx)) return true;
        }
        return false;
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
        _rng.Range(MathUtil.Lerp(0.14f, 0.08f, f.Skill), MathUtil.Lerp(0.24f, 0.15f, f.Skill)) / (f.G?.Reflex ?? 1f)
        * (f.G?.Flaws.Contains("Daydreamer") == true ? 1.15f : 1f);

    private void StartAttack(Fighter f, AttackKind kind, float windupMul = 1f)
    {
        f.Attack = kind;
        f.HitLanded = false;
        f.Feinting = false;
        f.SiegeSwing = false;
        f.SwingVariant = PickSwing(f, kind);
        f.Finisher = false;
        bool shot = f.Weapon.Ranged && kind is not (AttackKind.Kick or AttackKind.Bash);
        f.Stamina = Math.Max(0, f.Stamina - (shot ? 5 : StaminaCost(kind)));
        if (f.Exhausted) windupMul *= 1.3f;
        windupMul *= WindupMul6(f);
        f.SetState(FState.Windup, f.Spec(kind).Windup * windupMul);
        // Opponents see it coming and react after a human-ish delay.
        foreach (var o in Fighters)
            if (o.Target == f && o.Free && o.PendingBlock <= 0)
                o.DecisionTimer = Math.Min(o.DecisionTimer, ReactionTime(o));
    }

    private void StartLeap(Fighter f, Fighter? t)
    {
        float land = t == null ? f.X + f.Facing * 120 : t.X - f.Facing * f.Reach * 0.7f;
        land = Math.Clamp(land, 12, Width - 12);
        float dist = land - f.X;
        float dur = Math.Clamp(Math.Abs(dist) / 320f, 0.25f, 0.55f);
        f.LeapVX = dist / dur;
        f.LeapFromY = f.Y;
        f.LeapToY = t != null && !t.Airborne ? t.FloorY : SupportAt(land, f.Y);
        f.Plunging = f.LeapToY < f.LeapFromY - 20;
        f.SetState(FState.Leap, dur);
        Dust(f);
        Emit(SoundKind.Jump, 0.5f, f.X);
        foreach (var o in Fighters)
            if (o.Target == f && o.Free && o.PendingBlock <= 0)
                o.DecisionTimer = Math.Min(o.DecisionTimer, ReactionTime(o));
    }

    private void EnterStrike(Fighter f)
    {
        var spec = f.Spec(f.Attack);
        f.SetState(FState.Strike, spec.Active);
        bool shot = f.Weapon.Ranged && f.Attack is not (AttackKind.Kick or AttackKind.Bash);
        if (shot) { Fire(f); return; }
        if (f.Attack is AttackKind.Normal or AttackKind.Heavy) f.KX += f.Facing * 110; // step into the swing
        if (f.BossKind == BossKind.Giant && f.IsBoss && (f.Attack == AttackKind.Heavy || _rng.NextDouble() < 0.35)) GiantStomp(f);
        else if (f.Attack == AttackKind.Bash) f.KX += f.Facing * 160;
        Emit(f.Attack == AttackKind.Kick ? SoundKind.Kick : SoundKind.Swing, f.Attack == AttackKind.Heavy ? 0.8f : 0.45f, f.X);
    }

    /// <summary>After a clean hit, chain straight into another blow while they're reeling.</summary>
    private bool TryCombo(Fighter f, Fighter? t)
    {
        if (t == null || !f.HitLanded || f.Weapon.Ranged || f.Combo >= (f.Skill > 0.7f ? 3 : 2)) return false;
        if (f.Attack is not (AttackKind.Normal or AttackKind.Quick or AttackKind.Leap)) return false;
        if (t.State is not (FState.Hurt or FState.Stunned) || Math.Abs(t.X - f.X) > f.Reach * 1.1f) return false;
        if (_rng.NextDouble() > 0.3 + 0.4 * f.Skill + (StyleOf(f) == FightStyle.Brawler ? 0.2 : 0)) return false;
        f.Combo++;
        // each kind of weapon has its own string; brawlers finish with a kick to send them flying
        if (f.Combo == 3 && StyleOf(f) == FightStyle.Brawler)
        {
            StartAttack(f, AttackKind.Kick, 0.7f);
            AddText("3-hit combo!", new Vec2(f.X, Ground - f.Y - 112), 10, f.Color);
            return true;
        }
        var (next, swing, name) = ComboStep(f, f.Combo);
        StartAttack(f, next, 0.7f);
        f.SwingVariant = swing;
        if (f.Combo == 2) AddText("combo!", new Vec2(f.X, Ground - f.Y - 100), 9, f.Color);
        if (f.Combo == 3) AddText(name ?? "3-hit combo!", new Vec2(f.X, Ground - f.Y - 112), 10, f.Color);
        return true;
    }
}
