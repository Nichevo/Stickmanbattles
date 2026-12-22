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
    public readonly Motion Motion = new();      // v6.2: how the body moves between poses (looks only)
    public readonly List<Vec2> Trail = new();   // recent weapon-tip positions for the swoosh
    public float ThrowVX, ThrowVY;
    public bool HitLanded;
    public bool Loaded = true;
    public float ReloadLeft;
    // v5 guns: shots left in the magazine (for AmmoFor), and the rest of a burst still to come
    public int Ammo;
    public WeaponDef? AmmoFor;
    public int BurstLeft;
    public float BurstTimer, BurstDmg;
    // v5 enchantments
    public int Chill;                // frost stacks; three freeze you solid
    public float ChillUntil, FrozenUntil, RootedUntil, BlindUntil;
    public bool ShrugUsed;           // viking set: the first stagger of a fight is ignored
    public float DodgeCooldown;
    public int DodgeDir = -1; // -1 = backward, +1 = forward
    public bool Rolling;       // a full roll (rare, evades everything) rather than a quick backstep
    public bool Ducking;
    public float ClimbTop = -1, ClimbX, ClimbLandX;   // scaling the side of a window (ClimbTop < 0 = not climbing)
    public Platform? Perch;    // a high ledge it has decided to climb up to
    public float PerchCooldown = 20, PerchGiveUp;
    public int ChargeMode, ChargeDir;
    public bool ChargeStruck;   // on horseback: 1 charging in, 2 wheeling away to make room for the next charge       // crouched low: shots and flat cuts pass overhead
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
    public bool Targetable => !Burrowed && State is not (FState.Dead or FState.Entering or FState.Grabbed or FState.Thrown or FState.Waiting);
    public bool Free => State is FState.Idle;
    public bool OnFire(float time) => BurnUntil > time;
    /// <summary>Set every tick from chill and roots.</summary>
    public float SlowMul = 1f;

    public void ClearAilments()
    {
        Chill = 0; ChillUntil = FrozenUntil = RootedUntil = BlindUntil = 0; SlowMul = 1;
        BurstLeft = 0; AmmoFor = null; ShrugUsed = false; ArmorWear = 0;
        Binding = false; BindWith = null; KnockedDown = false; DroppedWeapon = null; ShieldWear = 0; Finisher = false; CounterNoted = null;
        FrogUntil = 0; Stone = false; Healing = false; HealTried = false; SecondWindUsed = false; RuneShieldUsed = false; PotionUsed = false; HealRetreats = 0; BaitUntil = 0;
        WeaponWear = 0; WearOn = null; LegHurt = ArmHurt = 0; HitRun = 0; WindedUntil = 0; LowPoint = 1; Duel = null;
        if (MechMax > 0) { Size = MechSize > 0 ? MechSize : 1; MechHp = MechMax = 0; }
    }

    /// <summary>0..1, grows with fights fought: faster reactions, better parry timing, more combos.</summary>
    public float Skill => Legend != null ? 0.9f : IsBoss ? 0.6f : Math.Min(1f, (Record.Wins + Record.Losses) / 60f);
    public int Level => Record.Level;

    public float MaxHp => IsBoss ? BossHp : (G?.Toughness ?? 1f) * (G?.Flaws.Contains("Glass jaw") == true ? 0.92f : G?.Gifts.Contains("Iron skin") == true ? 1.06f : 1f) * ((Legend != null ? 60 : 0) + BaseHp) + (LevelBonuses ? Math.Min(20f, (Level - 1) * 1.5f) : 0f);
    public Genes? G => IsBoss || Legend != null ? null : Record.Genes;
    public float DamageMul => (G?.Strength ?? 1f) * (G?.Gifts.Contains("Strong arm") == true ? 1.06f : 1f) * (IsBoss ? 1.2f : 1f) * (LevelBonuses ? 1f + Math.Min(0.1f, (Level - 1) * 0.01f) : 1f);

    public GearDef? HatGear => GearCatalog.Get(Record.Hat);
    public GearDef? ArmorGear => GearCatalog.Get(Record.Armor);
    public GearDef? CapeGear => GearCatalog.Get(Record.Cape);
    /// <summary>The set bonus, if hat and armour match.</summary>
    public string? GearSet => !IsBoss && HatGear?.Set is { } hs && ArmorGear?.Set == hs ? hs : null;
    /// <summary>How battered the armour is this fight (0..1); it cracks and dulls as it soaks blows.</summary>
    public float ArmorWear;
    public float ArmorValue => IsBoss ? 0.15f : (HatGear?.Armor ?? 0) + (ArmorGear?.Armor ?? 0);

    public float Height => (IsBoss && BossKind == BossKind.Tank ? 36 : Horse != null ? 94 : 80) * Size;
    /// <summary>The horse it is riding, if any (just its colour: the horse goes where the rider goes).</summary>
    public Rgba? Horse;
    // v5 legends
    public LegendDef? Legend;
    public bool Ally;                 // a hero helping everyone against the villain
    public bool Minion;               // a villain's crew
    public float LegendTimer, LegendTimer2, LegendLeaveAt;
    public int Heads;                 // hydra
    public bool Burrowed;             // mega mole underground
    public float FrogUntil;           // hexed into a frog
    public bool Stone;                // the freeze is the gorgon's (drawn grey)
    public float SpeedBoost = 1f;
    // v5 smarts
    public bool Healing, HealTried;   // falling back to catch a breath
    public int HealRetreats;
    public float HealTime, BaitUntil;
    public bool SecondWindUsed;
    public bool RuneShieldUsed, PotionUsed;      // v6.3: once a life each
    public WeaponDef? Prize;                     // v6.3: the gilded weapon a bazaar sent it out with
    public bool SwiftHorse;                      // v6.3: riding a desert horse
    public Fighter? Grabbed;          // kraken: who this tentacle is holding
    public float SlamX, GrabUntil;
    public int BossSide = -1;         // boss wars: which side this boss is on
    // v5.1 melee: locked blades, knockdowns, disarms
    public bool Binding;
    public Fighter? BindWith;
    public bool KnockedDown;
    public Pickup? DroppedWeapon;
    // v5.2
    public float ShieldWear;          // 0 new, 1 shattered
    public bool Finisher;             // this swing is a finishing blow on someone who's down
    public WeaponDef? CounterNoted;   // already announced our edge over this weapon
    // v6.0
    public float WeaponWear;          // 0 new, 1 snaps
    public WeaponDef? WearOn;         // the weapon WeaponWear belongs to
    public float LegHurt, ArmHurt;    // seconds left on an injured leg / weapon arm
    public int HitRun;                // hits landed in a row without taking one
    public float WindedUntil;         // blown after a flurry: slow to wind up
    public float LowPoint = 1;        // lowest health fraction this life (for comebacks)
    public Fighter? Duel;             // who this fighter has paired off with
    public float BindPhase;
    public float GangUpUntil;         // now and then, pile in on someone anyway
    public bool Jeep;            // the mount is a jeep, not a horse
    public float MechHp, MechMax, MechSize, MechGun;   // in a mech suit (MechHp > 0)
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
            AttackKind.Bash => new(0.15f, 0.1f, 0.25f, Shield == null && w.Ranged ? 7 : 4, 180, 38 * r, 0, true, false, 0.5f),
            _ => new(w.Windup, w.Active, w.Recovery, w.Damage, w.Knockback, w.Reach * r, w.GuardBreak, false, true, 0),
        };
    }

    public float Reach => Weapon.Ranged ? 0 : Weapon.Reach * Size * (G?.Reach ?? 1f) * (G?.Gifts.Contains("Long arms") == true ? 1.06f : 1f);

    public float WalkSpeed => BaseWalkSpeed * Weapon.SpeedMul * (Shield?.SpeedMul ?? 1f)
        * (InspiredUntil > 0 ? 1.15f : 1f) * (ArmorGear?.SpeedMul ?? 1f) * (IsBoss ? 0.85f : 1f) * (Exhausted ? 0.85f : 1f) * (Horse != null ? (Jeep ? 2.0f : SwiftHorse ? 1.65f : 1.45f) : 1f) * (MechHp > 0 ? 0.85f : 1f) * SpeedBoost * (Sleepy ? 0.85f : 1f) * SlowMul * (LegHurt > 0 ? 0.6f : 1f) * (G?.Speed ?? 1f) * (G?.Gifts.Contains("Quick feet") == true ? 1.06f : 1f) * (G?.Flaws.Contains("Heavy-footed") == true ? 0.94f : 1f);
    /// <summary>Set by the game when the laptop battery is nearly flat.</summary>
    public bool Sleepy;

    public void SetState(FState s, float dur = 0)
    {
        if (Binding && s != FState.Block) { Binding = false; if (BindWith is { Binding: true } o && o.BindWith == this) { o.Binding = false; o.BindWith = null; } BindWith = null; }
        KnockedDown = false;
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
