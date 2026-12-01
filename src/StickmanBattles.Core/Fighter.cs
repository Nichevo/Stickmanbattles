namespace StickmanBattles.Core;

public enum FState { Idle, Windup, Strike, Recover, Block, Dodge, Stunned, Hurt, Victory, Entering, Dead, Leap, Grabbed, Thrown }

public enum AttackKind { Normal, Quick, Heavy, Leap, Kick, Bash }

/// <summary>Numbers for one attack, derived from the weapon and the kind of attack.</summary>
public readonly record struct AttackSpec(
    float Windup, float Active, float Recovery, float Damage, float Knockback, float Reach,
    float GuardBreak, bool BreaksGuard, bool Parryable, float Stun);

public sealed class Fighter
{
    public const float MaxHp = 100f;
    public const float KickReach = 36f;
    public const float BaseWalkSpeed = 75f;

    public Fighter(string name, Rgba color, FighterRecord record, Brain brain, Loadout loadout)
    {
        Name = name; Color = color; Record = record; Brain = brain; Loadout = loadout;
    }

    public string Name { get; }
    public Rgba Color { get; }
    public FighterRecord Record { get; }
    public Brain Brain { get; }
    public Loadout Loadout { get; set; }
    public WeaponDef Weapon => Loadout.Weapon;
    public ShieldDef? Shield => Loadout.Shield;

    // Physics. X is the body center; Y is the height above the ground.
    public float X;
    public float Y;
    public float KX;          // knockback / dodge velocity (decays)
    public float WalkVX;      // intended walking velocity this frame
    public int Facing = 1;    // +1 right, -1 left

    public float Hp = MaxHp;
    public FState State = FState.Idle;
    public float StateTime;
    public float StateDur;

    public FAction CurrentAction = FAction.Hold;
    public float DecisionTimer;
    public AttackKind Attack;
    public bool IsKick => Attack == AttackKind.Kick;
    public int Team;
    public int Combo;
    public float LeapCooldown;
    public float LeapVX;
    public float PendingBlock;   // seconds until a timed block goes up
    public float InspiredUntil;  // cheered on by the player
    public float ThrowVX, ThrowVY;
    public bool HitLanded;
    public bool Loaded = true;
    public float ReloadLeft;
    public float DodgeCooldown;
    public int DodgeDir = -1; // -1 = roll backward, +1 = roll forward
    public float DeathTime;
    public float WalkPhase;
    public int Streak;
    public float AimAngle;
    public float LastCombatTime;
    public Fighter? Target;

    public readonly List<Decision> Open = new();

    public bool Alive => State != FState.Dead;
    public bool Targetable => State is not (FState.Dead or FState.Entering or FState.Grabbed or FState.Thrown);
    public bool Free => State is FState.Idle;
    /// <summary>0..1, grows with fights fought: faster reactions, better parry timing, more combos.</summary>
    public float Skill => Math.Min(1f, (Record.Wins + Record.Losses) / 60f);

    public AttackSpec Spec(AttackKind kind)
    {
        var w = Weapon;
        return kind switch
        {
            AttackKind.Quick => new(Math.Max(0.13f, w.Windup * 0.55f), w.Active, w.Recovery * 0.7f, w.Damage * 0.55f, w.Knockback * 0.5f, w.Reach * 0.92f, w.GuardBreak, false, true, 0),
            AttackKind.Heavy => new(w.Windup * 1.7f, w.Active * 1.2f, w.Recovery * 1.3f, w.Damage * 1.7f, w.Knockback * 1.6f, w.Reach * 1.05f, w.GuardBreak + 0.3f, false, true, 0),
            AttackKind.Leap => new(0.16f, w.Active, w.Recovery * 1.4f, w.Damage * 1.35f, w.Knockback * 1.3f, w.Reach * 0.95f, w.GuardBreak + 0.15f, false, true, 0),
            AttackKind.Kick => new(0.14f, 0.1f, 0.22f, 5, 220, KickReach, 0, true, false, 0),
            AttackKind.Bash => new(0.15f, 0.1f, 0.25f, 4, 180, 38, 0, true, false, 0.5f),
            _ => new(w.Windup, w.Active, w.Recovery, w.Damage, w.Knockback, w.Reach, w.GuardBreak, false, true, 0),
        };
    }

    public bool Inspired(float time) => InspiredUntil > time;
    public float WalkSpeed => BaseWalkSpeed * Weapon.SpeedMul * (Shield?.SpeedMul ?? 1f) * (InspiredUntil > 0 ? 1.15f : 1f);

    public void SetState(FState s, float dur = 0)
    {
        State = s;
        StateTime = 0;
        StateDur = dur;
    }

    public void Reward(double r)
    {
        foreach (var d in Open) d.Reward += r;
    }

    public void TickDecisions(float dt, bool learn)
    {
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            var d = Open[i];
            d.Age += dt;
            if (d.Age >= Brain.DecisionWindow)
            {
                if (learn) Brain.Learn(d);
                Open.RemoveAt(i);
            }
        }
    }

    public void FlushDecisions(bool learn)
    {
        if (learn) foreach (var d in Open) Brain.Learn(d);
        Open.Clear();
    }
}
