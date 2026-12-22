namespace StickmanBattles.Core;

public enum WeaponShape { Dagger, Sword, Longsword, Mace, Axe, Spear, Warhammer, Crossbow, Bow, Whip, Flail, ThrowingAxe, Bomb, FireStaff, LightningStaff,
    Katana, Rapier, Scimitar, Halberd, Glaive, Nunchaku, BoStaff, Trident, Javelin, Sling, HealStaff, NecroStaff,
    PlasmaBlade, PlasmaStaff, LaserPistol, LaserRifle,
    // v5 magic set
    FrostBlade, StormHammer, VineWhip, SunSpear, ShadowDaggers, MeteorStaff,
    // v5 eras pack
    BoltRifle, TrenchClub, StickGrenade, DrumSmg, Flamethrower, Bazooka, ModernRifle, Baton, ServicePistol,
    // v6.4: the ages
    Club, Musket, Blunderbuss, Flintlock, SteamHammer, RivetGun,
    // bare hands (after being disarmed; never handed out at random)
    Fists }

/// <summary>Extra behaviour for some weapons.</summary>
public enum WeaponSpecial { None, Explode, Burn, Lightning, Heal, Necro, Frost, Chain, Root, Blind, Shadow, Meteor }
public enum ShieldShape { Buckler, Round, Kite, Tower, Riot }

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
    bool Ranged = false, float ProjectileSpeed = 0f, float ReloadTime = 0f, float ProjectileGravity = 0f,
    WeaponSpecial Special = WeaponSpecial.None, float ParryMul = 1f,
    int Mag = 0, float MagReload = 0f, int Burst = 1, float BurstGap = 0.08f, float Life = 0f, float Spread = -1f)
{
    public bool Magic => Shape is WeaponShape.FireStaff or WeaponShape.LightningStaff or WeaponShape.HealStaff or WeaponShape.NecroStaff or WeaponShape.MeteorStaff;
    /// <summary>The v5 enchanted weapons (can be switched off).</summary>
    public bool Enchanted => Shape is WeaponShape.FrostBlade or WeaponShape.StormHammer or WeaponShape.VineWhip or WeaponShape.SunSpear or WeaponShape.ShadowDaggers or WeaponShape.MeteorStaff;
    /// <summary>The v5 eras pack: WW1, WW2 and modern (can be switched off).</summary>
    public bool Era => Shape is WeaponShape.BoltRifle or WeaponShape.TrenchClub or WeaponShape.StickGrenade or WeaponShape.DrumSmg or WeaponShape.Flamethrower
        or WeaponShape.Bazooka or WeaponShape.ModernRifle or WeaponShape.Baton or WeaponShape.ServicePistol;
    /// <summary>v6.4: the powder and steam weapons (can be switched off).</summary>
    public bool Powder => Shape is WeaponShape.Musket or WeaponShape.Blunderbuss or WeaponShape.Flintlock or WeaponShape.SteamHammer or WeaponShape.RivetGun;
    /// <summary>Fires bullets.</summary>
    public bool Gun => Shape is WeaponShape.BoltRifle or WeaponShape.DrumSmg or WeaponShape.ModernRifle or WeaponShape.ServicePistol or WeaponShape.RivetGun || BlackPowder;
    /// <summary>Old guns: a flash, a cloud of white smoke and no brass.</summary>
    public bool BlackPowder => Shape is WeaponShape.Musket or WeaponShape.Blunderbuss or WeaponShape.Flintlock;
    public bool Thrown => Shape is WeaponShape.ThrowingAxe or WeaponShape.Bomb or WeaponShape.Javelin or WeaponShape.Sling or WeaponShape.SunSpear or WeaponShape.StickGrenade;
    public bool Thrust => Shape is WeaponShape.Spear or WeaponShape.Dagger or WeaponShape.Rapier or WeaponShape.Trident or WeaponShape.Fists;
    /// <summary>Long-hafted weapons held with both hands apart.</summary>
    /// <summary>The sci-fi set: glowing blades and laser guns (can be switched off).</summary>
    public bool SciFi => Shape is WeaponShape.PlasmaBlade or WeaponShape.PlasmaStaff or WeaponShape.LaserPistol or WeaponShape.LaserRifle;
    /// <summary>Short-range ranged weapons (the flamethrower and blunderbuss) have to get close; 0 = no limit.</summary>
    public float MaxRange => Shape == WeaponShape.Flamethrower ? 150 : Shape == WeaponShape.Blunderbuss ? 170 : 0;
    public bool Laser => Shape is WeaponShape.LaserPistol or WeaponShape.LaserRifle;
    public bool Polearm => Shape is WeaponShape.Spear or WeaponShape.Halberd or WeaponShape.Glaive or WeaponShape.Trident or WeaponShape.BoStaff;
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
    /// <summary>What a disarmed fighter fights with until it gets its weapon back.</summary>
    public static readonly WeaponDef Fists = new("Fists", WeaponShape.Fists, 34, 6, 0.12f, 0.08f, 0.16f, 90, 1.15f, false, 0.15f);

    public static readonly List<WeaponDef> Weapons = new()
    {
        //            name         shape                   reach dmg  windup active recov  knock speed 2H     block  guardBreak
        new("Dagger",     WeaponShape.Dagger,     44, 10,  0.14f, 0.08f, 0.14f,  60, 1.25f, false, 0.35f),
        new("Sword",      WeaponShape.Sword,      58, 14,  0.28f, 0.10f, 0.28f, 110, 1.00f, false, 0.55f),
        new("Longsword",  WeaponShape.Longsword,  72, 18,  0.38f, 0.12f, 0.38f, 160, 0.92f, true,  0.65f),
        new("Mace",       WeaponShape.Mace,       54, 20,  0.34f, 0.10f, 0.34f, 150, 0.95f, false, 0.45f, 0.35f),
        new("Axe",        WeaponShape.Axe,        58, 21,  0.40f, 0.10f, 0.40f, 140, 0.95f, false, 0.40f, 0.20f),
        new("Spear",      WeaponShape.Spear,      92, 13,  0.28f, 0.12f, 0.40f, 120, 0.95f, true,  0.40f),
        new("Warhammer",  WeaponShape.Warhammer,  66, 28,  0.48f, 0.12f, 0.55f, 240, 0.82f, true,  0.50f, 0.45f),
        new("Crossbow",   WeaponShape.Crossbow,   40, 21,  0.30f, 0.05f, 0.22f,  90, 0.90f, true,  0.20f,
            Ranged: true, ProjectileSpeed: 620, ReloadTime: 2.3f, ProjectileGravity: 40),
        new("Bow",        WeaponShape.Bow,        40, 12,  0.38f, 0.05f, 0.15f,  60, 1.00f, true,  0.20f,
            Ranged: true, ProjectileSpeed: 470, ReloadTime: 1.1f, ProjectileGravity: 260),
        // Long reach but flimsy, and poor for blocking.
        new("Whip",       WeaponShape.Whip,      112, 11,  0.26f, 0.12f, 0.28f,  70, 1.05f, false, 0.15f),
        // The ball swings around a guard: harder to parry and cuts through blocks.
        new("Flail",      WeaponShape.Flail,      60, 17,  0.36f, 0.12f, 0.38f, 160, 0.95f, false, 0.35f, 0.35f, ParryMul: 0.5f),
        new("Throwing axes", WeaponShape.ThrowingAxe, 40, 11, 0.22f, 0.05f, 0.20f, 110, 1.00f, false, 0.30f,
            Ranged: true, ProjectileSpeed: 430, ReloadTime: 1.15f, ProjectileGravity: 520),
        new("Bombs",      WeaponShape.Bomb,       40, 22,  0.30f, 0.05f, 0.25f, 260, 0.95f, false, 0.20f,
            Ranged: true, ProjectileSpeed: 360, ReloadTime: 2.4f, ProjectileGravity: 600, Special: WeaponSpecial.Explode),
        new("Fire staff", WeaponShape.FireStaff,  40, 10,  0.34f, 0.05f, 0.20f,  70, 1.00f, true,  0.30f,
            Ranged: true, ProjectileSpeed: 360, ReloadTime: 1.5f, ProjectileGravity: 0, Special: WeaponSpecial.Burn),
        new("Lightning staff", WeaponShape.LightningStaff, 40, 25, 0.40f, 0.05f, 0.25f, 150, 1.00f, true, 0.30f,
            Ranged: true, ProjectileSpeed: 1, ReloadTime: 2.6f, ProjectileGravity: 0, Special: WeaponSpecial.Lightning),

        // Traditional blades.
        new("Katana",     WeaponShape.Katana,     66, 15,  0.30f, 0.10f, 0.28f, 120, 1.05f, true,  0.55f),
        new("Rapier",     WeaponShape.Rapier,     74, 10,  0.22f, 0.10f, 0.20f,  60, 1.15f, false, 0.50f),
        new("Scimitar",   WeaponShape.Scimitar,   56, 13,  0.24f, 0.10f, 0.24f, 110, 1.10f, false, 0.45f),
        // Polearms: long reach, slow to recover once someone gets inside.
        new("Halberd",    WeaponShape.Halberd,    98, 21,  0.46f, 0.12f, 0.50f, 200, 0.85f, true,  0.50f, 0.30f),
        new("Glaive",     WeaponShape.Glaive,     96, 17,  0.36f, 0.12f, 0.44f, 160, 0.90f, true,  0.45f),
        new("Trident",    WeaponShape.Trident,    88, 15,  0.30f, 0.12f, 0.40f, 130, 0.92f, true,  0.45f),
        new("Bo staff",   WeaponShape.BoStaff,    78, 10,  0.20f, 0.10f, 0.22f, 170, 1.05f, true,  0.65f),
        // Fast little blows that are awkward to parry.
        new("Nunchaku",   WeaponShape.Nunchaku,   46,  8,  0.13f, 0.10f, 0.13f,  70, 1.20f, false, 0.25f, ParryMul: 0.6f),
        new("Javelins",   WeaponShape.Javelin,    40, 17,  0.30f, 0.05f, 0.22f, 150, 0.95f, false, 0.25f,
            Ranged: true, ProjectileSpeed: 520, ReloadTime: 1.8f, ProjectileGravity: 300),
        new("Sling",      WeaponShape.Sling,      40, 10,  0.32f, 0.05f, 0.18f,  90, 1.05f, false, 0.20f,
            Ranged: true, ProjectileSpeed: 540, ReloadTime: 1.0f, ProjectileGravity: 220),
        // Magic schools. Healers mend their friends (or themselves) and otherwise throw bolts of light;
        // necromancers raise skeletons to fight for them.
        new("Healing staff", WeaponShape.HealStaff, 40, 12, 0.34f, 0.05f, 0.20f, 80, 1.00f, true, 0.35f,
            Ranged: true, ProjectileSpeed: 400, ReloadTime: 1.4f, ProjectileGravity: 0, Special: WeaponSpecial.Heal),
        new("Necromancer's staff", WeaponShape.NecroStaff, 40, 11, 0.36f, 0.05f, 0.22f, 80, 1.00f, true, 0.30f,
            Ranged: true, ProjectileSpeed: 380, ReloadTime: 1.5f, ProjectileGravity: 0, Special: WeaponSpecial.Necro),
        // Sci-fi set. A plasma blade bats laser bolts and arrows straight back when it blocks them.
        new("Plasma blade", WeaponShape.PlasmaBlade, 62, 12, 0.25f, 0.10f, 0.26f, 100, 1.08f, false, 0.55f, 0.25f),
        new("Twin plasma staff", WeaponShape.PlasmaStaff, 70, 10, 0.20f, 0.10f, 0.22f, 130, 1.05f, true, 0.60f, 0.15f),
        new("Laser pistol", WeaponShape.LaserPistol, 40, 9, 0.22f, 0.04f, 0.16f, 50, 1.05f, true, 0.20f,
            Ranged: true, ProjectileSpeed: 1050, ReloadTime: 0.9f, ProjectileGravity: 0),
        new("Laser rifle", WeaponShape.LaserRifle, 40, 17, 0.34f, 0.05f, 0.20f, 90, 0.95f, true, 0.20f,
            Ranged: true, ProjectileSpeed: 1250, ReloadTime: 1.9f, ProjectileGravity: 0),

        // v5 magic set: each has one clear trick.
        new("Frost blade", WeaponShape.FrostBlade, 60, 13, 0.28f, 0.10f, 0.28f, 100, 1.00f, false, 0.55f, Special: WeaponSpecial.Frost),
        new("Storm hammer", WeaponShape.StormHammer, 64, 22, 0.40f, 0.12f, 0.50f, 200, 0.85f, true, 0.50f, 0.35f, Special: WeaponSpecial.Chain),
        new("Vine whip", WeaponShape.VineWhip, 106, 11, 0.26f, 0.12f, 0.28f, 60, 1.05f, false, 0.15f, Special: WeaponSpecial.Root),
        new("Sun spear", WeaponShape.SunSpear, 40, 14, 0.30f, 0.05f, 0.22f, 140, 0.95f, false, 0.25f,
            Ranged: true, ProjectileSpeed: 560, ReloadTime: 1.8f, ProjectileGravity: 280, Special: WeaponSpecial.Blind),
        new("Shadow daggers", WeaponShape.ShadowDaggers, 46, 8, 0.13f, 0.08f, 0.14f, 60, 1.25f, false, 0.30f, Special: WeaponSpecial.Shadow),
        new("Meteor staff", WeaponShape.MeteorStaff, 40, 30, 0.45f, 0.05f, 0.25f, 200, 1.00f, true, 0.30f,
            Ranged: true, ProjectileSpeed: 1, ReloadTime: 2.6f, ProjectileGravity: 0, Special: WeaponSpecial.Meteor),

        // v5 eras pack: WW1, WW2 and modern. Guns hit hard but carry a few shots, then reload slowly.
        new("Bolt-action rifle", WeaponShape.BoltRifle, 40, 18, 0.34f, 0.05f, 0.25f, 120, 0.95f, true, 0.25f,
            Ranged: true, ProjectileSpeed: 1500, ReloadTime: 1.9f, ProjectileGravity: 0, Mag: 5, MagReload: 3.6f, Spread: 10),
        new("Trench club", WeaponShape.TrenchClub, 50, 16, 0.26f, 0.10f, 0.28f, 130, 1.05f, false, 0.35f, 0.30f),
        new("Stick grenades", WeaponShape.StickGrenade, 40, 22, 0.32f, 0.05f, 0.25f, 260, 0.95f, false, 0.20f,
            Ranged: true, ProjectileSpeed: 380, ReloadTime: 2.6f, ProjectileGravity: 620, Special: WeaponSpecial.Explode),
        new("Drum SMG", WeaponShape.DrumSmg, 40, 2.6f, 0.22f, 0.05f, 0.18f, 30, 1.00f, true, 0.20f,
            Ranged: true, ProjectileSpeed: 1300, ReloadTime: 1.4f, ProjectileGravity: 0, Mag: 30, MagReload: 3.6f, Burst: 5, BurstGap: 0.07f, Spread: 38),
        new("Flamethrower", WeaponShape.Flamethrower, 40, 2.2f, 0.20f, 0.05f, 0.20f, 20, 0.90f, true, 0.20f,
            Ranged: true, ProjectileSpeed: 300, ReloadTime: 0.6f, ProjectileGravity: -60, Special: WeaponSpecial.Burn, Mag: 36, MagReload: 3.0f, Burst: 6, BurstGap: 0.05f, Life: 0.5f, Spread: 60),
        new("Bazooka", WeaponShape.Bazooka, 40, 25, 0.40f, 0.05f, 0.30f, 300, 0.88f, true, 0.20f,
            Ranged: true, ProjectileSpeed: 430, ReloadTime: 1f, ProjectileGravity: 30, Special: WeaponSpecial.Explode, Mag: 1, MagReload: 4.4f, Spread: 8),
        new("Modern rifle", WeaponShape.ModernRifle, 40, 4, 0.26f, 0.05f, 0.20f, 50, 1.00f, true, 0.25f,
            Ranged: true, ProjectileSpeed: 1700, ReloadTime: 1.5f, ProjectileGravity: 0, Mag: 30, MagReload: 3.0f, Burst: 3, BurstGap: 0.08f, Spread: 22),
        new("Baton", WeaponShape.Baton, 48, 10, 0.18f, 0.10f, 0.20f, 90, 1.10f, false, 0.40f),
        new("Service pistol", WeaponShape.ServicePistol, 40, 8, 0.20f, 0.04f, 0.16f, 50, 1.05f, false, 0.20f,
            Ranged: true, ProjectileSpeed: 1200, ReloadTime: 0.75f, ProjectileGravity: 0, Mag: 8, MagReload: 2.0f, Spread: 18),

        // v6.4, the ages: a knobbly club for the Wood Age, then black powder, then steam.
        new("Club", WeaponShape.Club, 55, 18, 0.34f, 0.10f, 0.36f, 170, 0.98f, false, 0.35f, 0.25f),
        new("Musket", WeaponShape.Musket, 40, 26, 0.39f, 0.05f, 0.28f, 170, 0.92f, true, 0.30f,
            Ranged: true, ProjectileSpeed: 1350, ReloadTime: 1f, ProjectileGravity: 0, Mag: 1, MagReload: 3.4f, Spread: 14),
        new("Blunderbuss", WeaponShape.Blunderbuss, 40, 6.2f, 0.31f, 0.05f, 0.28f, 70, 0.98f, true, 0.30f,
            Ranged: true, ProjectileSpeed: 1000, ReloadTime: 1f, ProjectileGravity: 0, Mag: 5, MagReload: 2.7f, Burst: 5, BurstGap: 0.01f, Life: 0.22f, Spread: 50),
        new("Flintlock pistols", WeaponShape.Flintlock, 40, 15, 0.26f, 0.05f, 0.18f, 90, 1.03f, true, 0.25f,
            Ranged: true, ProjectileSpeed: 1150, ReloadTime: 0.9f, ProjectileGravity: 0, Mag: 2, MagReload: 2.8f, Spread: 26),
        new("Steam hammer", WeaponShape.SteamHammer, 64, 24, 0.40f, 0.12f, 0.50f, 270, 0.86f, true, 0.50f, 0.45f),
        new("Rivet gun", WeaponShape.RivetGun, 40, 4.6f, 0.26f, 0.05f, 0.20f, 50, 0.97f, true, 0.25f,
            Ranged: true, ProjectileSpeed: 900, ReloadTime: 1.4f, ProjectileGravity: 0, Mag: 12, MagReload: 3.0f, Burst: 3, BurstGap: 0.11f, Spread: 26),
    };

    public static readonly List<ShieldDef> Shields = new()
    {
        new("Buckler",      ShieldShape.Buckler, 0.60f,  0.10f, 1.00f, 0.60f),
        new("Round shield", ShieldShape.Round,   0.75f,  0.03f, 0.95f, 0.80f),
        new("Kite shield",  ShieldShape.Kite,    0.82f,  0.00f, 0.90f, 0.90f),
        new("Tower shield", ShieldShape.Tower,   0.92f, -0.05f, 0.78f, 1.00f),
        new("Riot shield",  ShieldShape.Riot,    0.85f,  0.00f, 0.92f, 1.00f),
    };

    public const float ShieldChance = 0.6f;

    /// <summary>Random loadout, with a different weapon from the previous one when possible.</summary>
    /// <summary>How likely a ranged weapon is, compared with a melee one (most fights should be up close).</summary>
    public const float RangedWeight = 0.25f;

    public static Loadout RandomLoadout(Random rng, Loadout? previous, Func<WeaponDef, bool>? allow = null, Func<ShieldDef, bool>? allowShield = null, float rangedWeight = RangedWeight)
    {
        for (int i = 0; i < 60; i++)
        {
            var w = Weapons[rng.Next(Weapons.Count)];
            if (w.Ranged && rng.NextDouble() > rangedWeight) continue;
            if (allow != null && !allow(w)) continue;
            if (previous is not null && previous.Weapon == w && Weapons.Count > 1) continue;
            ShieldDef? s = null;
            if (!w.TwoHanded && rng.NextDouble() < ShieldChance)
            {
                // the riot shield mostly turns up with a baton or pistol
                do s = Shields[rng.Next(Shields.Count)]; while ((allowShield != null && !allowShield(s)) || s.Shape == ShieldShape.Riot && !(w.Era || rng.NextDouble() < 0.2));
            }
            return new Loadout(w, s);
        }
        return new Loadout(Weapons[0], null);
    }
}
