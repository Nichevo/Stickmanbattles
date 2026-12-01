namespace StickmanBattles.Core;

/// <summary>
/// Taskbar events. Every so often everyone calls a truce and charges the Start button together, hacking at it for a
/// few seconds. And they notice your laptop's battery: plugging the charger in perks everybody up (and heals them a
/// bit); a nearly flat battery makes them sleepy and slow until it's charging again.
/// </summary>
public sealed partial class Game
{
    /// <summary>Where the Start button is, in arena x. The desktop app sets it from the real taskbar.</summary>
    public float StartButtonX { get; set; } = 24;
    public bool StartRaidOn => _startRaidUntil > Time;
    public float StartButtonShake { get; private set; }
    public int StartButtonHits { get; private set; }
    public const int StartButtonHp = 30;
    private float _startRaidUntil, _startRaidTimer = 600, _truceUntil;
    public bool Sleepy { get; private set; }
    private float _zzzTimer;

    /// <summary>Everyone stops fighting while they charge the Start button.</summary>
    private bool Truce => StartRaidOn || _truceUntil > Time;

    private void UpdateTaskbar(float dt)
    {
        StartButtonShake = Math.Max(0, StartButtonShake - dt * 3);
        foreach (var f in Fighters) f.Sleepy = Sleepy && Settings.TaskbarEvents && !f.IsBoss;
        if (StartRaidOn)
        {
            foreach (var f in Fighters)
            {
                // every swing (or shot) at the button counts
                if (f.IsBoss || f.State != FState.Strike || f.HitLanded || Math.Abs(f.X - StartButtonX) > (f.Weapon.Ranged ? 200 : 70)) continue;
                f.HitLanded = true;
                StartButtonHits++;
                StartButtonShake = 1;
                Sparks(new Vec2(StartButtonX, Ground - 16), new Rgba(255, 220, 90), 6);
                Emit(SoundKind.Block, 0.2f, StartButtonX);
            }
            if (StartButtonHits >= StartButtonHp) EndStartRaid(true);
        }
        else if (_startRaidUntil > 0)
        {
            EndStartRaid(false);
        }
        else if (Settings.TaskbarEvents && Boss == null && Tournament == null && RaidTeam < 0)
        {
            _startRaidTimer -= dt;
            if (_startRaidTimer <= 0) StartStartRaid();
        }

        if (Sleepy && Settings.TaskbarEvents)
        {
            _zzzTimer -= dt;
            if (_zzzTimer <= 0)
            {
                _zzzTimer = _rng.Range(2f, 4f);
                var f = Fighters.Where(o => o.Alive && !o.IsBoss).OrderBy(_ => _rng.Next()).FirstOrDefault();
                if (f != null) AddText("z z z", new Vec2(f.X + 10, Ground - f.Y - f.Height - 12), 9, new Rgba(120, 120, 160));
            }
        }
    }

    /// <summary>Everybody drops what they're doing and charges the Start button.</summary>
    public void StartStartRaid()
    {
        if (StartRaidOn || Boss != null || Tournament != null) return;
        _startRaidUntil = Time + 22;
        _startRaidTimer = _rng.Range(600f, 1200f);
        StartButtonHits = 0;
        if (RaidTeam >= 0) EndRaid(null);
        AddText("RAID THE START BUTTON!", new Vec2(Width / 2, Ground - 160), 15, new Rgba(220, 120, 0), life: 2.5f);
        Announce("Truce! Everyone charges the Start button!", new Rgba(220, 120, 0));
        Emit(SoundKind.Bell, 0.4f, StartButtonX);
        foreach (var f in Fighters.Where(o => o.Alive && !o.IsBoss)) Say(f, SayWhen.Win, null, 0.4f);
    }

    private void EndStartRaid(bool broke)
    {
        _startRaidUntil = 0;
        _truceUntil = Time + 1.5f;
        if (broke)
        {
            AddText("They pressed Start!", new Vec2(StartButtonX + 40, Ground - 120), 12, new Rgba(220, 120, 0), life: 2.2f);
            Announce("Victory! The Start button has been well and truly pressed.", new Rgba(220, 120, 0));
            Confetti(new Vec2(StartButtonX, Ground - 30), 40);
            foreach (var f in Fighters.Where(o => o.Alive && !o.IsBoss && o.State is FState.Idle or FState.Recover)) f.SetState(FState.Victory, 1.2f);
            Save.Points += 5;
        }
        else Announce("The Start button holds. Back to the fighting!", new Rgba(220, 120, 0), important: false);
    }

    /// <summary>During a Start button raid: walk over and hack at it. Returns true while it's taking over.</summary>
    private bool StartRaidStep(Fighter f, float dt)
    {
        if (!StartRaidOn || f.IsBoss || !f.Alive) return false;
        float dx = StartButtonX - f.X;
        int dir = Math.Sign(dx);
        float range = (f.Weapon.Ranged ? 150 : 24) + (f.Name.Length * 7 % 20);
        if (Math.Abs(dx) > range)
        {
            if (f.State == FState.Idle) { f.Facing = dir == 0 ? f.Facing : dir; f.WalkVX = f.Facing * f.WalkSpeed * 1.2f; }
            return true;
        }
        f.WalkVX = 0;
        f.Facing = dx == 0 ? f.Facing : Math.Sign(dx);
        f.DecisionTimer -= dt;
        if (f.DecisionTimer <= 0)
        {
            f.DecisionTimer = _rng.Range(0.3f, 0.7f);
            if (!f.Weapon.Ranged || f.Loaded) StartAttack(f, AttackKind.Normal);
        }
        return true;
    }

    /// <summary>The desktop app reports the battery now and then. Plugging in the charger perks everyone up.</summary>
    public void PowerChanged(bool charging, int percent, bool hasBattery)
    {
        if (!Settings.TaskbarEvents || !hasBattery) { Sleepy = false; return; }
        if (charging && _lastCharging == false)
        {
            Announce("Charger plugged in: everyone feels recharged!", new Rgba(40, 160, 60));
            foreach (var f in Fighters.Where(o => o.Alive && !o.IsBoss))
            {
                f.Hp = Math.Min(f.MaxHp, f.Hp + f.MaxHp * 0.25f);
                f.Stamina = Fighter.MaxStamina;
                AddText("charged!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 9, new Rgba(40, 160, 60));
                Glitter(f, 6);
            }
            Emit(SoundKind.Cheer, 0.4f, Width / 2);
        }
        bool sleepy = !charging && percent <= 15;
        if (sleepy && !Sleepy) Announce($"Battery at {percent}%... the fighters are getting sleepy.", new Rgba(120, 120, 160));
        Sleepy = sleepy;
        _lastCharging = charging;
    }
    private bool? _lastCharging;
}
