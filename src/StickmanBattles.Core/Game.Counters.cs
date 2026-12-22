namespace StickmanBattles.Core;

/// <summary>Four families of melee weapon. Heavy beats Blade, Reach beats Heavy, Blade beats Reach.</summary>
public enum WeaponClass { Blade, Heavy, Reach, Ranged, Magic }

/// <summary>
/// v5.2: weapon counters you can see, shields that crack and shatter, weapons that snap,
/// finishing blows on a fallen fighter, combos for each kind of weapon, and footwork.
/// </summary>
public sealed partial class Game
{
    public int Counters, ShieldsBroken, WeaponsBroken, Finishers;

    public static WeaponClass ClassOf(WeaponDef w) => w.Shape switch
    {
        _ when w.Magic => WeaponClass.Magic,
        _ when w.Ranged => WeaponClass.Ranged,
        WeaponShape.Axe or WeaponShape.Warhammer or WeaponShape.Mace or WeaponShape.Flail or WeaponShape.StormHammer
            or WeaponShape.TrenchClub or WeaponShape.Club or WeaponShape.SteamHammer or WeaponShape.Longsword => WeaponClass.Heavy,
        WeaponShape.Spear or WeaponShape.Halberd or WeaponShape.Glaive or WeaponShape.Trident or WeaponShape.BoStaff
            or WeaponShape.PlasmaStaff or WeaponShape.Whip or WeaponShape.VineWhip => WeaponClass.Reach,
        _ => WeaponClass.Blade,
    };

    public static string ClassName(WeaponClass c) => c switch
    {
        WeaponClass.Blade => "quick blade", WeaponClass.Heavy => "heavy weapon", WeaponClass.Reach => "long weapon",
        WeaponClass.Ranged => "ranged weapon", _ => "magic",
    };

    public static Rgba ClassColor(WeaponClass c) => c switch
    {
        WeaponClass.Blade => new Rgba(40, 110, 200), WeaponClass.Heavy => new Rgba(200, 90, 20), WeaponClass.Reach => new Rgba(30, 140, 60),
        WeaponClass.Ranged => new Rgba(110, 80, 160), _ => new Rgba(150, 60, 170),
    };

    /// <summary>Does weapon a have the edge on weapon b?</summary>
    public static bool Beats(WeaponClass a, WeaponClass b) =>
        a == WeaponClass.Heavy && b == WeaponClass.Blade || a == WeaponClass.Reach && b == WeaponClass.Heavy || a == WeaponClass.Blade && b == WeaponClass.Reach;

    public static string WhyBeats(WeaponClass a) => a switch
    {
        WeaponClass.Heavy => "heavy blows smash straight through a light blade's guard",
        WeaponClass.Reach => "a long weapon keeps a heavy one out of range",
        WeaponClass.Blade => "a quick blade slips inside a long weapon's reach",
        _ => "",
    };

    /// <summary>Weapons light enough to snap when a heavy blow lands on them.</summary>
    public static bool Fragile(WeaponDef w) => w.Shape is WeaponShape.Rapier or WeaponShape.BoStaff or WeaponShape.Katana or WeaponShape.Scimitar
        or WeaponShape.Sword or WeaponShape.Dagger or WeaponShape.Spear or WeaponShape.Glaive or WeaponShape.Baton or WeaponShape.Nunchaku;

    /// <summary>How much punishment a shield takes before it shatters.</summary>
    public static float ShieldToughness(ShieldDef s) => s.Shape switch
    {
        ShieldShape.Buckler => 30, ShieldShape.Round => 45, ShieldShape.Kite => 55, ShieldShape.Tower => 75, _ => 65,
    };

    public const float CounterMulBase = 1.4f, CounterMulReach = 1.65f, CounteredMul = 0.78f;

    /// <summary>A specialist with this weapon (10+ knockouts with it, winning most), or a far more talented fighter,
    /// can hold their own against the weapon that counters it.</summary>
    public bool Overcomes(Fighter f, Fighter foe)
    {
        if (f.IsBoss || f.Legend != null) return true;
        if (f.Record.WeaponStats.TryGetValue(f.Weapon.Name, out var s) && s[0] >= 10 && s[0] >= s[1] * 2) return true;
        if (f.Level >= foe.Level + 5) return true;
        return (f.G?.Gifts.Count ?? 0) >= 2 && (foe.G?.Gifts.Count ?? 0) == 0;
    }

    /// <summary>Damage multiplier for a counter, and the "counter!" pop when it lands.</summary>
    private float CounterMul(Fighter att, Fighter def, bool isProjectile, Vec2 at)
    {
        if (isProjectile || att.Attack is AttackKind.Kick or AttackKind.Bash) return 1;
        var a = ClassOf(att.Weapon); var d = ClassOf(def.Weapon);
        // v6.1.1: the countered side struggles too (unless they're a master of that weapon, or just that good)
        if (Beats(d, a)) return Overcomes(att, def) ? 0.97f : CounteredMul;
        float mul = 1;
        if (Beats(a, d)) mul = Overcomes(def, att) ? 1.1f : a == WeaponClass.Reach ? CounterMulReach : CounterMulBase;
        // long weapons are made for knocking riders off
        if (a == WeaponClass.Reach && def.Horse != null && !def.Jeep) mul = Math.Max(mul, 1.35f);
        if (mul <= 1) return 1;
        Counters++;
        AddText("counter!", at + new Vec2(0, -38), 9, ClassColor(a));
        if (att.CounterNoted != def.Weapon)
        {
            att.CounterNoted = def.Weapon;
            Announce(def.Horse != null && a == WeaponClass.Reach
                ? $"{att.Shown}'s {att.Weapon.Name.ToLowerInvariant()} is the answer to a rider."
                : $"{att.Shown}'s {att.Weapon.Name.ToLowerInvariant()} has the edge on {def.Shown}'s {def.Weapon.Name.ToLowerInvariant()}: {WhyBeats(a)}.", ClassColor(a), important: false);
        }
        return mul;
    }

    /// <summary>A blocked blow wears the shield (much faster from axes and hammers) until it shatters.</summary>
    private void WearShield(Fighter att, Fighter def, float dmg, bool isProjectile, Vec2 at)
    {
        if (def.Shield is not { } s || def.IsBoss) return;
        float hit = dmg * (isProjectile ? 0.6f : 1f);
        if (!isProjectile && ClassOf(att.Weapon) == WeaponClass.Heavy) hit *= 3f;
        if (att.Weapon.Special == WeaponSpecial.Explode) hit *= 2f;
        def.ShieldWear += hit * ShieldWearMul / ShieldToughness(s);
        if (def.ShieldWear < 1) return;
        ShieldsBroken++;
        def.ShieldWear = 0;
        def.Loadout = new Loadout(def.Weapon, null);
        att.HitStop = Math.Max(att.HitStop, 0.12f); def.HitStop = Math.Max(def.HitStop, 0.12f);
        def.SetState(FState.Stunned, 0.5f);
        for (int i = 0; i < 18; i++)
            Particles.Add(new Particle
            {
                Pos = at, Vel = new Vec2(_rng.Range(-200f, 200f), _rng.Range(-260f, -40f)), Life = 1.1f, MaxLife = 1.1f,
                Size = _rng.Range(2f, 4.5f), Color = i % 2 == 0 ? new Rgba(130, 90, 50) : new Rgba(170, 170, 180), Gravity = true,
            });
        AddText("SHIELD SHATTERED!", at + new Vec2(0, -30), 12, new Rgba(200, 90, 20));
        Emit(SoundKind.HeavyHit, 0.8f, def.X);
        ShakeScreen(0.22f);
        if (_rng.NextDouble() < 0.5) Say(att, _rng.NextDouble() < 0.5 ? "Splinters!" : "Hide behind that now!", 0.7f);
    }

    /// <summary>A heavy blow caught on a light weapon can snap it.</summary>
    private bool MaybeBreakWeapon(Fighter att, Fighter def, Vec2 at, float chance)
    {
        if (Beats(ClassOf(def.Weapon), ClassOf(att.Weapon))) chance *= 0.25f; // a spear keeps the hammer off its haft
        if (Overcomes(def, att)) chance *= 0.4f; // a master knows not to block a hammer flat-on
        if (def.IsBoss || def.Legend != null || !Fragile(def.Weapon) || ClassOf(att.Weapon) != WeaponClass.Heavy || _rng.NextDouble() > chance) return false;
        if (Has(def, LandmarkKind.Swordsmith) && _rng.NextDouble() < 0.8) return false; // a smith's blade bends and holds
        SnapWeapon(att, def, at);
        return true;
    }

    /// <summary>The weapon gives way: it snaps in two and the fighter is left with their fists.</summary>
    private void SnapWeapon(Fighter att, Fighter def, Vec2 at)
    {
        WeaponsBroken++;
        def.WeaponWear = 0; def.WearOn = null;
        att.HitStop = Math.Max(att.HitStop, 0.12f); def.HitStop = Math.Max(def.HitStop, 0.12f);
        ShakeScreen(0.2f);
        string name = def.Weapon.Name.ToLowerInvariant();
        def.Loadout = new Loadout(Armory.Fists, def.Shield);
        def.Loaded = true;
        for (int i = 0; i < 6; i++)
            Particles.Add(new Particle
            {
                Pos = at, Vel = new Vec2(_rng.Range(-160f, 160f), _rng.Range(-300f, -120f)), Life = 1.3f, MaxLife = 1.3f,
                Size = i < 2 ? 4.5f : 2.5f, Color = i % 2 == 0 ? new Rgba(200, 200, 210) : new Rgba(120, 85, 50), Gravity = true,
            });
        Sparks(at, new Rgba(255, 240, 200), 16, 1.3f);
        AddText($"{name} SNAPS!", at + new Vec2(0, -30), 12, new Rgba(200, 90, 20));
        Emit(SoundKind.Parry, 0.9f, def.X);
        Say(def, _rng.NextDouble() < 0.5 ? "My " + name + "!" : "That was my favourite!", 0.7f);
    }

    // ------------------------------------------------------------------ finishing blows

    /// <summary>Someone is down in front of you: bring the weapon straight down on them.</summary>
    private bool TryFinisher(Fighter f, Fighter? t)
    {
        if (t == null || !t.KnockedDown || t.State != FState.Stunned || f.Weapon.Ranged || f.Horse != null || f.IsBoss) return false;
        if (Math.Abs(t.Y - f.Y) > 20 || t.StateTime > t.StateDur * 0.7f) return false;
        float d = Math.Abs(t.X - f.X);
        if (d > f.Reach * 1.15f + 10)
        {
            // close in on them before they get up
            if (d > 260) return false;
            f.Facing = Math.Sign(t.X - f.X);
            f.WalkVX = f.Facing * f.WalkSpeed * 1.35f;
            return true;
        }
        if (_rng.NextDouble() > 0.6 + f.Skill * 0.3) return false;
        f.Facing = Math.Sign(t.X - f.X) is var s && s != 0 ? s : f.Facing;
        StartAttack(f, AttackKind.Heavy, 0.75f);
        f.SwingVariant = 5;
        f.Finisher = true;
        return true;
    }

    // ------------------------------------------------------------------ combos by weapon

    /// <summary>What the next hit of a combo is for this weapon, and what the combo is called once it's done.</summary>
    private (AttackKind kind, int swing, string? name) ComboStep(Fighter f, int step)
    {
        var c = ClassOf(f.Weapon);
        if (f.Weapon.Shape == WeaponShape.Fists)
            return step == 2 ? (AttackKind.Quick, 3, null) : (AttackKind.Normal, 1, "jab, jab, hook!");
        return c switch
        {
            // cut, cut back the other way, then run them through
            WeaponClass.Blade => step == 2 ? (AttackKind.Quick, f.SwingVariant == 1 ? 2 : 1, null) : (AttackKind.Normal, 3, "slash, slash, thrust!"),
            // chop, hook round the guard, then a windmill
            WeaponClass.Heavy => step == 2 ? (AttackKind.Quick, 1, null) : (AttackKind.Heavy, 4, "chop, hook, whirlwind!"),
            // jab, jab, then sweep the legs
            WeaponClass.Reach => step == 2 ? (AttackKind.Quick, 3, null) : (AttackKind.Normal, 2, "jab, jab, sweep!"),
            _ => (AttackKind.Quick, 0, null),
        };
    }

    // ------------------------------------------------------------------ footwork

    /// <summary>Squared up just outside range, fighters bounce in and out instead of standing still.</summary>
    private void Footwork(Fighter f, Fighter t)
    {
        if (f.Weapon.Ranged || f.Horse != null || f.Airborne || f.IsBoss) return;
        float d = Math.Abs(t.X - f.X);
        if (d > Math.Max(f.Reach, t.Reach) * 1.9f + 20) return;
        float ph = Time * (3.2f + f.Skill * 2) + f.Name.Length * 1.7f;
        float step = MathF.Sin(ph);
        // step in when the other one is recovering, step out when they wind up
        if (t.State is FState.Recover or FState.Stunned or FState.Hurt) step = Math.Abs(step) + 0.3f;
        else if (t.State == FState.Windup) step = -Math.Abs(step) - 0.3f;
        if (d < f.Reach * 0.6f) step = -0.8f;   // too close: give yourself room
        // fight to your weapon: long weapons keep them at the tip, quick blades slip inside a long one
        var mine = ClassOf(f.Weapon); var theirs = ClassOf(t.Weapon);
        if (mine == WeaponClass.Reach && d < f.Reach * 0.85f) step = Math.Min(step, -0.9f);
        else if (mine == WeaponClass.Blade && theirs == WeaponClass.Reach && t.State != FState.Windup) step = Math.Max(step, 0.7f);
        else if (mine == WeaponClass.Heavy && t.State is FState.Recover or FState.Stunned) step = Math.Max(step, 1f);
        if (f.LegHurt > 0) step *= 0.6f;
        f.WalkVX = f.Facing * f.WalkSpeed * 0.55f * step;
    }
}
