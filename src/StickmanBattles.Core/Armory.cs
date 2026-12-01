namespace StickmanBattles.Core;

public enum WeaponShape { Dagger, Sword, Longsword, Mace, Axe, Spear, Warhammer, Crossbow, Bow }
public enum ShieldShape { Buckler, Round, Kite, Tower }

/// <summary>
/// A weapon. Distances are in world units (a stickman is about 80 tall), times in seconds.
/// BlockReduction: share of damage removed when blocking with the weapon alone (no shield).
/// GuardBreak: how much this weapon cuts through the defender's block reduction.
/// </summary>
public sealed record WeaponDef(
    string Name, WeaponShape Shape,
    float Reach, float Damage,
    float Windup, float Active, float Recovery,
    float Knockback, float SpeedMul, bool TwoHanded,
    float BlockReduction, float GuardBreak = 0f,
    bool Ranged = false, float ProjectileSpeed = 0f, float ReloadTime = 0f, float ProjectileGravity = 0f)
{
    public bool Thrust => Shape is WeaponShape.Spear or WeaponShape.Dagger;
}

/// <summary>A shield. ParryBonus widens the parry window (seconds). ProjectileBlock: damage removed from bolts and arrows.</summary>
public sealed record ShieldDef(string Name, ShieldShape Shape, float BlockReduction, float ParryBonus, float SpeedMul, float ProjectileBlock);

public sealed record Loadout(WeaponDef Weapon, ShieldDef? Shield)
{
    public string Describe => Shield is null ? Weapon.Name : $"{Weapon.Name} + {Shield.Name}";
    public string Key => Shield is null ? Weapon.Name : $"{Weapon.Name}+{Shield.Name}";
}

/// <summary>All weapons and shields. Add a line here to add a new one.</summary>
public static class Armory
{
    public static readonly List<WeaponDef> Weapons = new()
    {
        //            name         shape                   reach dmg  windup active recov  knock speed 2H     block  guardBreak
        new("Dagger",     WeaponShape.Dagger,     44, 13,  0.14f, 0.08f, 0.14f,  60, 1.25f, false, 0.35f),
        new("Sword",      WeaponShape.Sword,      58, 14,  0.28f, 0.10f, 0.28f, 110, 1.00f, false, 0.55f),
        new("Longsword",  WeaponShape.Longsword,  72, 16,  0.42f, 0.12f, 0.38f, 160, 0.92f, true,  0.65f),
        new("Mace",       WeaponShape.Mace,       54, 19,  0.34f, 0.10f, 0.34f, 150, 0.95f, false, 0.45f, 0.35f),
        new("Axe",        WeaponShape.Axe,        58, 19,  0.40f, 0.10f, 0.40f, 140, 0.95f, false, 0.40f, 0.20f),
        new("Spear",      WeaponShape.Spear,      92, 12,  0.32f, 0.12f, 0.40f, 120, 0.95f, true,  0.40f),
        new("Warhammer",  WeaponShape.Warhammer,  66, 28,  0.52f, 0.12f, 0.55f, 240, 0.82f, true,  0.50f, 0.45f),
        new("Crossbow",   WeaponShape.Crossbow,   40, 24,  0.30f, 0.05f, 0.22f,  90, 0.90f, true,  0.20f,
            Ranged: true, ProjectileSpeed: 620, ReloadTime: 2.3f, ProjectileGravity: 40),
        new("Bow",        WeaponShape.Bow,        40, 13,  0.38f, 0.05f, 0.15f,  60, 1.00f, true,  0.20f,
            Ranged: true, ProjectileSpeed: 470, ReloadTime: 1.1f, ProjectileGravity: 260),
    };

    public static readonly List<ShieldDef> Shields = new()
    {
        new("Buckler",      ShieldShape.Buckler, 0.60f,  0.10f, 1.00f, 0.60f),
        new("Round shield", ShieldShape.Round,   0.75f,  0.03f, 0.95f, 0.80f),
        new("Kite shield",  ShieldShape.Kite,    0.82f,  0.00f, 0.90f, 0.90f),
        new("Tower shield", ShieldShape.Tower,   0.92f, -0.05f, 0.78f, 1.00f),
    };

    public const float ShieldChance = 0.6f;

    /// <summary>Random loadout, with a different weapon from the previous one when possible.</summary>
    public static Loadout RandomLoadout(Random rng, Loadout? previous)
    {
        for (int i = 0; i < 20; i++)
        {
            var w = Weapons[rng.Next(Weapons.Count)];
            if (previous is not null && previous.Weapon == w && Weapons.Count > 1) continue;
            ShieldDef? s = null;
            if (!w.TwoHanded && rng.NextDouble() < ShieldChance) s = Shields[rng.Next(Shields.Count)];
            return new Loadout(w, s);
        }
        return new Loadout(Weapons[0], null);
    }
}
