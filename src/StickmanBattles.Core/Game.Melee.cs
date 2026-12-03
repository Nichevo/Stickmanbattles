namespace StickmanBattles.Core;

/// <summary>
/// v5.1 sword fighting: blades that meet lock together and the stronger fighter wins the shove,
/// a perfect parry can knock the weapon clean out of someone's hand, and big blows knock people flat.
/// </summary>
public sealed partial class Game
{
    /// <summary>Clashes, knockdowns and disarms seen (for the test bench).</summary>
    public int Clashes, Knockdowns, Disarms;

    private static bool MeleeSwing(Fighter f) =>
        !f.Weapon.Ranged && f.Attack is AttackKind.Normal or AttackKind.Quick or AttackKind.Heavy && !f.IsBoss && f.MechHp <= 0 && f.Horse == null;

    /// <summary>Two blades swinging at each other at the same moment meet in the middle. Returns true if they did.</summary>
    private bool TryClash(Fighter f, Fighter o)
    {
        if (!MeleeSwing(f) || !MeleeSwing(o) || o.Facing != -f.Facing) return false;
        bool swinging = o.State == FState.Strike && !o.HitLanded || o.State == FState.Windup && o.StateTime > o.StateDur * 0.35f;
        if (!swinging || Math.Abs(o.X - f.X) > o.Spec(o.Attack).Reach + 10) return false;
        if (_rng.NextDouble() > 0.6) return false;
        StartBind(f, o);
        return true;
    }

    private void StartBind(Fighter a, Fighter b)
    {
        Clashes++;
        float dur = _rng.Range(0.8f, 1.4f);
        float phase = _rng.Range(0f, 6.28f);
        a.BindPhase = b.BindPhase = phase;
        foreach (var (x, y) in new[] { (a, b), (b, a) })
        {
            x.FlushDecisions(Learning);
            x.SetState(FState.Block, dur);
            x.Binding = true; x.BindWith = y;
            x.HitLanded = true; x.Combo = 0; x.WalkVX = 0; x.PendingBlock = 0;
            x.LastCombatTime = Time;
        }
        var at = BindPoint(a, b);
        Sparks(at, new Rgba(255, 230, 120), 18, 1.3f);
        AddText("CLASH!", at + new Vec2(0, -26), 12, new Rgba(255, 210, 70));
        Emit(SoundKind.Parry, 0.8f, (a.X + b.X) / 2);
        ShakeScreen(0.15f);
    }

    private Vec2 BindPoint(Fighter a, Fighter b) => new((a.X + b.X) / 2, Ground - (a.Y + b.Y) / 2 - 52 * (a.Size + b.Size) / 2);

    /// <summary>One tick of a bind: both lean in and strain; sparks grind off the blades.</summary>
    private void UpdateBind(Fighter f, float dt)
    {
        if (f.BindWith is not { } o || !o.Alive || o.State != FState.Block || !o.Binding)
        {
            f.Binding = false; f.BindWith = null;
            return;
        }
        // keep them at arm's length, nose to nose
        float want = Math.Clamp((f.Weapon.Reach + o.Weapon.Reach) * 0.33f * f.Size, 26, 46);
        float gap = Math.Abs(o.X - f.X);
        f.WalkVX = 0;
        // the pair sways back and forth together as first one, then the other, gets the upper hand
        float sway = MathF.Sin(f.StateTime * 4.2f + f.BindPhase) * 70;
        f.KX = (gap - want) * 4 * Math.Sign(o.X - f.X) + sway + _rng.Range(-20f, 20f);
        f.Stamina = Math.Max(0, f.Stamina - dt * 8);
        if (_rng.NextDouble() < dt * 10) Sparks(BindPoint(f, o), new Rgba(255, 220, 140), 2, 0.6f);
        // the first of the pair to run out of time settles it for both
        if (f.StateTime >= f.StateDur) ResolveBind(f, o);
    }

    private float BindStrength(Fighter f)
    {
        float s = (f.G?.Strength ?? 1f) * f.DamageMul + f.Stamina / 120f + f.Skill * 0.3f + (float)_rng.NextDouble() * 0.45f;
        if (StyleOf(f) is FightStyle.Brawler or FightStyle.Berserker) s += 0.12f;
        if (f.Weapon.TwoHanded) s += 0.08f;
        if (f.Hp < f.MaxHp * 0.25f) s -= 0.1f;
        return s;
    }

    private void ResolveBind(Fighter a, Fighter b)
    {
        bool aWins = BindStrength(a) >= BindStrength(b);
        var win = aWins ? a : b; var lose = aWins ? b : a;
        int dir = Math.Sign(lose.X - win.X); if (dir == 0) dir = win.Facing;
        var at = BindPoint(a, b);
        win.SetState(FState.Recover, 0.08f);
        double roll = _rng.NextDouble();
        if (MaybeBreakWeapon(win, lose, at, 0.4f)) lose.SetState(FState.Stunned, 0.5f);
        else if (roll < 0.12 + win.Skill * 0.1 && lose.Weapon.Shape != WeaponShape.Fists)
        {
            lose.SetState(FState.Stunned, 0.55f);
            Disarm(lose, win);
        }
        else if (roll < 0.55)
        {
            // shoved off balance: wide open for a moment
            lose.SetState(FState.Stunned, 0.5f);
            lose.KX = dir * 260;
            AddText("shoved!", at + new Vec2(0, -24), 10, win.Color);
            Emit(SoundKind.Kick, 0.5f, lose.X);
        }
        else
        {
            // a pommel strike or headbutt out of the bind
            lose.SetState(FState.Hurt, 0.3f);
            lose.KX = dir * 180;
            float dmg = 5 * win.DamageMul;
            lose.Hp -= dmg;
            win.Reward(0.3); lose.Reward(-0.2);
            AddText(_rng.NextDouble() < 0.5 ? "pommel!" : "headbutt!", at + new Vec2(0, -24), 10, win.Color);
            Sparks(at, lose.Color, 8);
            Emit(SoundKind.Hit, 0.5f, lose.X);
            if (lose.Hp <= 0) KnockOutFighter(lose, win);
        }
        win.Reward(0.2); lose.Reward(-0.1);
        win.DecisionTimer = 0;
    }

    /// <summary>Knocks a fighter's weapon out of its hand. It lands nearby; whoever gets there first keeps it.</summary>
    private void Disarm(Fighter loser, Fighter by)
    {
        if (loser.IsBoss || loser.Weapon.Shape == WeaponShape.Fists) return;
        Disarms++;
        int dir = Math.Sign(loser.X - by.X); if (dir == 0) dir = -loser.Facing;
        var p = new Pickup
        {
            Pos = new Vec2(Math.Clamp(loser.X + dir * _rng.Range(40f, 90f), 20, Width - 20), Ground - loser.Y - 60 * loser.Size),
            VY = -220, Loadout = new Loadout(loser.Weapon, null), Life = 20, Owner = loser, OwnerOnlyUntil = Time + 2.5f,
        };
        Pickups.Add(p);
        loser.Loadout = new Loadout(Armory.Fists, loser.Shield);
        loser.Loaded = true;
        loser.DroppedWeapon = p;
        loser.WantPickup = p;
        by.Reward(0.5); loser.Reward(-0.4);
        AddText("DISARMED!", new Vec2(loser.X, Ground - loser.Y - 80 * loser.Size), 13, by.Color);
        Sparks(new Vec2(loser.X, Ground - loser.Y - 50 * loser.Size), new Rgba(255, 240, 200), 12);
        Emit(SoundKind.Parry, 0.8f, loser.X);
        Say(by, _rng.NextDouble() < 0.5 ? "Looking for this?" : "Not so tough now!", 0.6f);
    }

    /// <summary>A crushing blow knocks the target off its feet; it takes a moment to get back up.</summary>
    private void MaybeKnockDown(Fighter att, Fighter def, AttackSpec spec, float dmg, float kb)
    {
        if (def.IsBoss || def.Horse != null || def.MechHp > 0 || def.Airborne || def.State != FState.Stunned && def.State != FState.Hurt) return;
        bool big = att.Attack == AttackKind.Heavy || att.Attack == AttackKind.Leap || kb >= 260 || dmg >= 20;
        if (!big || _rng.NextDouble() > (att.Attack == AttackKind.Heavy ? 0.28 : 0.12)) return;
        Knockdowns++;
        def.SetState(FState.Stunned, 1.15f * (def.G?.Gifts.Contains("Thick skull") == true ? 0.8f : 1f));
        def.KnockedDown = true;
        AddText("knocked down!", new Vec2(def.X, Ground - def.Y - 70 * def.Size), 10, new Rgba(200, 90, 20));
        Emit(SoundKind.Land, 0.6f, def.X);
    }
}
