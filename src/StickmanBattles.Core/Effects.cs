namespace StickmanBattles.Core;

public sealed class Projectile
{
    public Vec2 Pos;
    public Vec2 Vel;
    public float Gravity;
    public float Damage;
    public float Knockback;
    public required Fighter Owner;
    public WeaponShape Kind;
    public WeaponSpecial Special;
    public float Fuse = -1;      // bombs: seconds left once resting on the ground
    public float Spin;
    public bool Dead;
    public bool Siege;           // aimed at a fort, not at anyone
    public bool Boulder;         // a catapult stone
    public bool CannonBall;      // from a wall cannon or the steam tank (drawn as iron)
    public float Life;           // >0: fizzles out after this long (flamethrower)
    public bool Bullet;          // a gun round: fast, flat, leaves a tracer
    public bool Hex;             // Professor Hexwick's frog bolt
}

/// <summary>A lightning strike: a warning mark on the floor, then the bolt.</summary>
public sealed class Strike
{
    public float X;
    public float FloorY;         // height of the floor it hits
    public float Timer;          // seconds until the bolt lands
    public float BoltTime;       // seconds the bolt stays visible
    public float Damage;
    public required Fighter Owner;
    public bool Fired;
    public bool God;             // from the cursor: hits everyone under it
    public bool Meteor;          // a falling rock from the meteor staff instead of a bolt
}

public enum SoundKind { Swing, Hit, HeavyHit, Block, Parry, Kick, Shoot, Throw, Explosion, Zap, Fire, KO, Cheer, Jump, Land, Boss, Bell, Pickup, LevelUp, Fanfare }

/// <summary>A weapon crate the player dropped. Whoever walks over it takes the weapon.</summary>
public sealed class Pickup
{
    public Vec2 Pos;
    public float VY;
    public required Loadout Loadout;
    public float Life = 25;
    public bool Dropped;      // fell from a knocked-out fighter rather than from the sky
    public bool Chest;        // a treasure chest: the prize is decided when it's opened
    public bool Food;         // a snack dropped by the god hand: heals whoever eats it
    public bool Taken;
    public Fighter? Owner;    // knocked out of this fighter's hand: others leave it for a moment
    public float OwnerOnlyUntil;
}

public sealed class StuckProjectile
{
    public Vec2 Pos;
    public float Angle;
    public float Life;
    public WeaponShape Kind;
}

public sealed class Particle
{
    public Vec2 Pos;
    public Vec2 Vel;
    public float Life;
    public float MaxLife;
    public float Size;
    public Rgba Color;
    public bool Gravity;
}

public sealed class FloatingText
{
    public required string Text;
    public Vec2 Pos;
    public float Life;
    public float MaxLife;
    public float Size;
    public Rgba Color;
}
