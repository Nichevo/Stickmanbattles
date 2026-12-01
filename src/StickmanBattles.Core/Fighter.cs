namespace StickmanBattles.Core;

public enum FState { Idle, Windup, Strike, Recover, Block, Dodge, Stunned, Hurt, Victory, Entering, Dead, Leap, Grabbed, Thrown, Waiting }

public enum AttackKind { Normal, Quick, Heavy, Leap, Kick, Bash }

/// <summary>Numbers for one attack, derived from the weapon and the kind of attack.</summary>
public readonly record struct AttackSpec(
    float Windup, float Active, float Recovery, float Damage, float Knockback, float Reach,
    float GuardBreak, bool BreaksGuard, bool Parryable, float Stun);

public sealed class Fighter
{
    public const float BaseHp = 100f;
    public const float KickReach = 36f;
    public const float BaseWalkSpeed = 75f;
    public const float Gravity = 900f;

    public Fighter(string name, Rgba color, FighterRecord record, Brain brain, Loadout loadout)
    {
        Name = name; Color = color; Record = record; Brain = brain; Loadout = loadout;
    }

    public string Name { get; }                    // id
    public string Shown => Record.Shown;           // display name
    public Rgba Color { get; }
    public FighterRecord Record { get; }
    public Brain Brain { get; }
    public Loadout Loadout { get; set; }
    public WeaponDef Weapon => Loadout.Weapon;
    public ShieldDef? Shield => Loadout.Shield;

    /// <summary>Body size multiplier (bosses are big).</summary>
    public float Size = 1f;
    public bool IsBoss;
    public BossKind BossKind;
    public AlienKind? Alien;     // an invader (see Game.Aliens)
    // Dragon flight.
    public int DragonPhase;
    public float DragonTimer;
    public bool Breathing;
    public readonly HashSet<Fighter> DragonHit = new();
    public float BossHp;
    public bool LevelBonuses = true;

    // Physics. X is the body center; Y is the height above the bottom of the arena.
    public float X;
    public float Y;
    public float FloorY;      // height of whatever it is standing on
    public bool Airborne;
    public float VY;          // vertical speed while airborne (up is positive)
    public float JumpVX;      // horizontal speed of a jump
    public float KX;          // knockback / dodge velocity (decays)
    public float WalkVX;      // intended walking velocity this frame
    public int Facing = 1;    // +1 right, -1 left
    public float FallStartY;

    public float Hp = BaseHp;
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
    public float LeapFromY, LeapToY;
    public float PendingBlock;   // seconds until a timed block goes up
    public float InspiredUntil;  // cheered on by the player
    public float BurnUntil;      // on fire
    public float FlinchCooldown;
    public float SayCooldown;
    public bool SaidHurt;
    public bool Raiding;         // off to attack the enemy fort
    public bool SiegeSwing;      // this attack is aimed at a fort
    public bool Climbing;
    public int SwingVariant;     // which way this attack swings (see Game.PickSwing)
    public float HitStop;        // a tiny freeze when a blow lands, so hits feel solid
    public readonly List<Vec2> Trail = new();   // recent weapon-tip positions for the swoosh
    public float ThrowVX, ThrowVY;
    public bool HitLanded;
    public bool Loaded = true;
    public float ReloadLeft;
    public float DodgeCooldown;
    public int DodgeDir = -1; // -1 = backward, +1 = forward
    public bool Rolling;       // a full roll (rare, evades everything) rather than a quick backstep
    public float RollCooldown;
    public float HopY;          // small hop drawn on top of the floor height (backsteps, victory jumps)
    public Animal? Pet;
    public float Stamina = MaxStamina;
    public const float MaxStamina = 100f;
    public bool Exhausted => Stamina < 15;
    public bool Feinting;       // this windup is a bluff: it will be pulled back to bait a block or dodge
    public bool Plunging;       // leaping down from higher ground
    public float FlankCooldown;
    public Pickup? WantPickup;
    public string? LastKnockedOutBy;  // for revenge  // a weapon crate it has decided to go and grab
    public float DeathTime;
    public float WalkPhase;
    public int Streak;
    public float AimAngle;
    public float LastCombatTime;
    public Fighter? Target;
    public Fighter? LastHitBy;
    public Ragdoll? Ragdoll;

    public readonly List<Decision> Open = new();

    public bool Alive => State != FState.Dead;
    public bool Targetable => State is not (FState.Dead or FState.Entering or FState.Grabbed or FState.Thrown or FState.Waiting);
    public bool Free => State is FState.Idle;
    public bool OnFire(float time) => BurnUntil > time;

    /// <summary>0..1, grows with fights fought: faster reactions, better parry timing, more combos.</summary>
    public float Skill => IsBoss ? 0.6f : Math.Min(1f, (Record.Wins + Record.Losses) / 60f);
    public int Level => Record.Level;

    public float MaxHp => IsBoss ? BossHp : BaseHp + (LevelBonuses ? Math.Min(20f, (Level - 1) * 1.5f) : 0f);
    public float DamageMul => (IsBoss ? 1.2f : 1f) * (LevelBonuses ? 1f + Math.Min(0.1f, (Level - 1) * 0.01f) : 1f);

    public GearDef? HatGear => GearCatalog.Get(Record.Hat);
    public GearDef? ArmorGear => GearCatalog.Get(Record.Armor);
    public GearDef? CapeGear => GearCatalog.Get(Record.Cape);
    public float ArmorValue => IsBoss ? 0.15f : (HatGear?.Armor ?? 0) + (ArmorGear?.Armor ?? 0);

    public float Height => (Horse != null ? 94 : 80) * Size;
    /// <summary>The horse it is riding, if any (just its colour: the horse goes where the rider goes).</summary>
    public Rgba? Horse;
    public const float SaddleHeight = 14;

    public AttackSpec Spec(AttackKind kind)
    {
        var w = Weapon;
        float r = Size;
        return kind switch
        {
            AttackKind.Quick => new(Math.Max(0.13f, w.Windup * 0.55f), w.Active, w.Recovery * 0.7f, w.Damage * 0.55f, w.Knockback * 0.5f, w.Reach * 0.92f * r, w.GuardBreak, false, true, 0),
            AttackKind.Heavy => new(w.Windup * 1.7f, w.Active * 1.2f, w.Recovery * 1.3f, w.Damage * 1.7f, w.Knockback * 1.6f, w.Reach * 1.05f * r, w.GuardBreak + 0.3f, false, true, 0),
            AttackKind.Leap => new(0.16f, w.Active, w.Recovery * 1.4f, w.Damage * 1.35f, w.Knockback * 1.3f, w.Reach * 0.95f * r, w.GuardBreak + 0.15f, false, true, 0),
            AttackKind.Kick => new(0.14f, 0.1f, 0.22f, 5, 220, KickReach * r, 0, true, false, 0),
            AttackKind.Bash => new(0.15f, 0.1f, 0.25f, 4, 180, 38 * r, 0, true, false, 0.5f),
            _ => new(w.Windup, w.Active, w.Recovery, w.Damage, w.Knockback, w.Reach * r, w.GuardBreak, false, true, 0),
        };
    }

    public float Reach => Weapon.Ranged ? 0 : Weapon.Reach * Size;

    public float WalkSpeed => BaseWalkSpeed * Weapon.SpeedMul * (Shield?.SpeedMul ?? 1f)
        * (InspiredUntil > 0 ? 1.15f : 1f) * (ArmorGear?.SpeedMul ?? 1f) * (IsBoss ? 0.85f : 1f) * (Exhausted ? 0.85f : 1f) * (Horse != null ? 1.45f : 1f) * (Sleepy ? 0.85f : 1f);
    /// <summary>Set by the game when the laptop battery is nearly flat.</summary>
    public bool Sleepy;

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
                if (learn && !IsBoss) Brain.Learn(d);
                Open.RemoveAt(i);
            }
        }
    }

    public void FlushDecisions(bool learn)
    {
        if (learn && !IsBoss) foreach (var d in Open) Brain.Learn(d);
        Open.Clear();
    }
}
