namespace StickmanBattles.Core;

/// <summary>
/// v6.0 part 1: fights that swing back and forth. Fighters pair off into one-on-one duels, a flurry
/// leaves you winded and the other fighter gets their chance, anyone can find a second wind, hard
/// blows hurt legs and arms, and weapons wear down and snap like shields do.
/// </summary>
public sealed partial class Game
{
    /// <summary>Counts for the test bench.</summary>
    public int Comebacks, SecondWinds, Winded, Injuries, LegInjuries, ShieldsDropped;

    /// <summary>How fast shields wear compared with v5.2 (where a shatter was a rare sight).</summary>
    private const float ShieldWearMul = 3.5f;
    private const float WeaponWearMul = 2.5f;

    // ------------------------------------------------------------------ pairing off

    /// <summary>
    /// Extra weight when picking a target: stick with whoever you're fighting, answer whoever's attacking you,
    /// and leave an enemy alone if a teammate already has them, so a 2 v 2 becomes two duels, not a 2 v 1.
    /// </summary>
    private float DuelTargetBonus(Fighter f, Fighter o)
    {
        if (f.IsBoss || o.IsBoss || Tournament != null || f.Legend != null) return 0;
        bool teams = Mode == GameMode.Teams;
        float bonus = 0;
        if (o == f.Target) bonus += 60;    // don't flip-flop between enemies
        if (o.Target == f) bonus += 90;    // they're coming for me
        if (!Settings.PairOff) return bonus + (teams ? TeamTargetBonus(f, o) : 0);
        int claims = 0; bool rescue = false;
        foreach (var a in Fighters)
        {
            if (a == f || !a.Alive || a.Target != o || a.IsBoss || Math.Abs(a.X - o.X) > 260) continue;
            if (teams ? Enemies(a, f) : o.Target != a) continue;   // in a free-for-all only a real duel counts as taken
            claims++;
        }
        if (teams)
            foreach (var a in Fighters)
                if (a != f && a.Alive && !Enemies(a, f) && o.Target == a && a.Hp < a.MaxHp * 0.3f) rescue = true;
        if (claims == 0) return bonus;
        if (rescue) return bonus + 80;                         // a teammate is about to go down: help them
        if (f.GangUpUntil > Time) return bonus + 40;           // a rare pile-on, for the drama
        return bonus - claims * (teams ? 420 : 160);
    }

    // ------------------------------------------------------------------ back and forth

    private float WindupMul6(Fighter f)
    {
        float m = 1;
        if (f.WindedUntil > Time) m *= 1.45f;
        if (f.ArmHurt > 0) m *= 1.25f;
        if (Has(f, LandmarkKind.Dojo)) m *= 0.92f;
        // v6.1.1: swinging at a weapon that counters yours is awkward (a heavy can't get its big swing in past a spear's tip)
        if (f.Target is { } t && Beats(ClassOf(t.Weapon), ClassOf(f.Weapon)) && !Overcomes(f, t))
            m *= ClassOf(t.Weapon) == WeaponClass.Reach ? 1.2f : 1.08f;
        return m;
    }

    /// <summary>Anyone hanging on by a thread may find a second wind, once a life. The Second wind gift makes it certain.</summary>
    private void SecondWind(Fighter f)
    {
        if (f.SecondWindUsed || !f.Alive || f.IsBoss || f.Legend != null || f.MaxHp <= 0 || f.Hp >= f.MaxHp * 0.25f) return;
        f.SecondWindUsed = true;
        bool gift = f.G?.Gifts.Contains("Second wind") == true;
        if (!gift && _rng.NextDouble() > (Has(f, LandmarkKind.Shrine) ? 0.6 : 0.35)) return;
        SecondWinds++;
        f.Hp += f.MaxHp * (gift ? 0.2f : 0.15f);
        f.Stamina = Math.Max(f.Stamina, 80);
        f.InspiredUntil = Time + 3f;
        var at = new Vec2(f.X, Ground - f.Y - f.Height * 0.6f);
        Sparks(at, new Rgba(120, 230, 120), 14, 1.2f);
        AddText("SECOND WIND!", new Vec2(f.X, Ground - f.Y - f.Height - 16), 12, new Rgba(60, 190, 70), life: 1.4f);
        Say(f, _rng.Next(3) switch { 0 => "Not yet!", 1 => "I'm not done!", _ => "Is that all?" }, 0.8f);
    }

    private void UpdateInjuries(Fighter f, float dt)
    {
        if (f.LegHurt > 0) f.LegHurt = Math.Max(0, f.LegHurt - dt);
        if (f.ArmHurt > 0) f.ArmHurt = Math.Max(0, f.ArmHurt - dt);
        if (f.WearOn != f.Weapon) { f.WeaponWear = 0; f.WearOn = f.Weapon; }
        if (f.GangUpUntil < Time && _rng.NextDouble() < dt * 0.008) f.GangUpUntil = Time + 5;
        // skidding back from a big shove kicks up dust
        if (!f.Airborne && Math.Abs(f.KX) > 220 && _rng.NextDouble() < dt * 12) Dust(f);
    }

    /// <summary>Everything v6 adds to a blow that lands: flurries, pinning against the edge, bigger shoves and injuries.</summary>
    private float AfterHit6(Fighter att, Fighter def, bool blocked, bool isProjectile, float dmg, ref float kb, Vec2 at)
    {
        // v6.1.1: a counter hit shoves harder; a long weapon keeps a heavy one out at the tip
        if (!isProjectile && Beats(ClassOf(att.Weapon), ClassOf(def.Weapon)) && !Overcomes(def, att))
            kb *= ClassOf(att.Weapon) == WeaponClass.Reach ? 1.6f : 1.15f;
        if (dmg <= 0) return dmg;
        if (att.ArmHurt > 0 && !isProjectile) dmg *= 0.85f;
        if (blocked) return dmg;
        att.HitRun++; def.HitRun = 0;
        if (!isProjectile && att.HitRun >= 3 && !att.IsBoss && att.Legend == null && _rng.NextDouble() < 0.35)
        {
            // a flurry takes it out of you, and the other fighter sees their chance
            att.HitRun = 0;
            att.WindedUntil = Time + 1.6f;
            att.Stamina = Math.Max(0, att.Stamina - 25);
            Winded++;
            AddText("winded!", new Vec2(att.X, Ground - att.Y - att.Height - 14), 9, new Rgba(150, 150, 160));
            if (!def.IsBoss && def.Hp - dmg > 0)
            {
                def.InspiredUntil = Math.Max(def.InspiredUntil, Time + 2f);
                AddText("fights back!", new Vec2(def.X, Ground - def.Y - def.Height - 28), 9, def.Color);
            }
        }
        if (isProjectile) return dmg;
        if (att.Attack == AttackKind.Heavy) kb *= 1.25f;
        // driven back against the edge of the screen there's nowhere to go
        int dir = Math.Sign(def.X - att.X);
        if ((dir < 0 && def.X < 80) || (dir > 0 && def.X > Width - 80))
        {
            dmg *= 1.1f;
            if (_rng.NextDouble() < 0.25) AddText("pinned!", at + new Vec2(0, -46), 9, att.Color);
        }
        MaybeInjure(att, def, dmg, at);
        return dmg;
    }

    private void MaybeInjure(Fighter att, Fighter def, float dmg, Vec2 at)
    {
        if (!Settings.Injuries || dmg < 9 || def.IsBoss || def.Legend != null || def.MechHp > 0 || Tournament != null) return;
        if (_rng.NextDouble() > 0.1) return;
        bool low = att.Attack == AttackKind.Kick || (ClassOf(att.Weapon) == WeaponClass.Reach && att.SwingVariant == 2);
        bool leg = def.Horse == null && def.LegHurt <= 0 && _rng.NextDouble() < (low ? 0.8 : 0.4);
        var col = new Rgba(200, 90, 20);
        if (leg)
        {
            def.LegHurt = _rng.Range(50f, 80f);
            Injuries++; LegInjuries++;
            AddText("leg hurt!", at + new Vec2(0, -46), 10, col);
            Say(def, _rng.NextDouble() < 0.5 ? "My leg!" : "Argh, my knee!", 0.6f);
        }
        else if (def.Shield != null && _rng.NextDouble() < 0.5)
        {
            // shield arm: it drops to the ground
            ShieldsDropped++; Injuries++;
            def.Loadout = new Loadout(def.Weapon, null);
            AddText("drops shield!", at + new Vec2(0, -46), 10, col);
        }
        else if (def.ArmHurt <= 0 && def.Weapon.Shape != WeaponShape.Fists)
        {
            def.ArmHurt = _rng.Range(40f, 70f);
            Injuries++;
            AddText("arm hurt!", at + new Vec2(0, -46), 10, col);
            Say(def, _rng.NextDouble() < 0.5 ? "My arm!" : "Can barely lift it...", 0.6f);
        }
    }

    // ------------------------------------------------------------------ weapons that wear out

    /// <summary>A blow caught on a weapon wears it down (much faster from heavy weapons) until it snaps.</summary>
    private bool WearWeapon(Fighter att, Fighter def, float dmg, Vec2 at)
    {
        var w = def.Weapon;
        if (def.IsBoss || def.Legend != null || w.Shape == WeaponShape.Fists || w.Ranged || w.Magic || def.MechHp > 0) return false;
        if (MaybeBreakWeapon(att, def, at, 0.12f)) return true;
        if (def.WearOn != w) { def.WeaponWear = 0; def.WearOn = w; }
        float hit = dmg * WeaponWearMul;
        if (ClassOf(att.Weapon) == WeaponClass.Heavy) hit *= 2.5f;
        if (Beats(ClassOf(w), ClassOf(att.Weapon))) hit *= 0.4f;
        if (Has(def, LandmarkKind.Forge)) hit *= 0.6f;
        if (Has(def, LandmarkKind.Swordsmith)) hit *= 0.4f;
        def.WeaponWear += hit / (Fragile(w) ? 45f : 80f);
        if (def.WeaponWear < 1) return false;
        SnapWeapon(att, def, at);
        return true;
    }

    /// <summary>v6 smarts: a weapon that beats what the enemy is holding is worth going for, one it loses to isn't.</summary>
    private static float MatchupGain(WeaponDef cand, WeaponDef mine, Fighter? t)
    {
        if (t == null) return 0;
        var e = ClassOf(t.Weapon);
        static float V(WeaponDef w, WeaponClass e) => Beats(ClassOf(w), e) ? 0.12f : Beats(e, ClassOf(w)) ? -0.08f : 0;
        return V(cand, e) - V(mine, e);
    }
}
