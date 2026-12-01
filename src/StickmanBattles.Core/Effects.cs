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
    public bool Dead;
}

/// <summary>A weapon crate the player dropped. Whoever walks over it takes the weapon.</summary>
public sealed class Pickup
{
    public Vec2 Pos;
    public float VY;
    public required Loadout Loadout;
    public float Life = 25;
    public bool Taken;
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
