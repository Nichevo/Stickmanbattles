namespace StickmanBattles.Core;

/// <summary>How a fighter moves and swings. Changes its stance, its attacks and a few of its choices.</summary>
public enum FightStyle { Duelist, Brawler, Fencer, Berserker, Guardian, Acrobat }

public sealed partial class Game
{
    public static readonly FightStyle[] AllStyles = Enum.GetValues<FightStyle>();

    public static string Describe(FightStyle s) => s switch
    {
        FightStyle.Duelist => "Duelist: balanced, mixes up its swings",
        FightStyle.Brawler => "Brawler: fists up, kicks, quick combos",
        FightStyle.Fencer => "Fencer: side-on, lunges and parries",
        FightStyle.Berserker => "Berserker: weapon held high, huge swings",
        FightStyle.Guardian => "Guardian: low guard, blocks and shoves",
        FightStyle.Acrobat => "Acrobat: bouncy, leaps and flips",
        _ => s.ToString(),
    };

    public FightStyle StyleOf(Fighter f)
    {
        if (f.Alien is AlienKind.Bug or AlienKind.Raptor or AlienKind.Mite) return FightStyle.Acrobat;
        if (f.IsBoss) return f.BossKind is BossKind.Giant or BossKind.Robot or BossKind.Alien ? FightStyle.Berserker : FightStyle.Duelist;
        if (!Settings.FightingStyles) return FightStyle.Duelist;
        return Enum.TryParse<FightStyle>(f.Record.Style, out var s) ? s : FightStyle.Duelist;
    }

    private void EnsureStyle(FighterRecord rec)
    {
        if (!rec.RobotRolled) { rec.RobotRolled = true; rec.Robot = _rng.NextDouble() < 0.2; }
        if (!Enum.TryParse<FightStyle>(rec.Style, out _)) rec.Style = AllStyles[_rng.Next(AllStyles.Length)].ToString();
    }

    private void StyleBias(Fighter f, double[] bias, bool ranged)
    {
        if (ranged || !Settings.FightingStyles || f.IsBoss) return;
        void Add(FAction a, double v) => bias[(int)a] += v;
        switch (StyleOf(f))
        {
            case FightStyle.Brawler: Add(FAction.Kick, 0.15); Add(FAction.Quick, 0.1); Add(FAction.Bash, 0.05); Add(FAction.Heavy, -0.05); break;
            case FightStyle.Fencer: Add(FAction.Quick, 0.12); Add(FAction.Block, 0.08); Add(FAction.Retreat, 0.04); Add(FAction.Heavy, -0.08); break;
            case FightStyle.Berserker: Add(FAction.Heavy, 0.15); Add(FAction.Attack, 0.08); Add(FAction.Block, -0.1); break;
            case FightStyle.Guardian: Add(FAction.Block, 0.15); Add(FAction.Bash, 0.1); Add(FAction.Leap, -0.08); break;
            case FightStyle.Acrobat: Add(FAction.Leap, 0.15); Add(FAction.Dodge, 0.06); Add(FAction.Block, -0.05); break;
        }
    }

    /// <summary>Which way a swing goes: 0 overhead chop, 1 side slash, 2 rising cut, 3 lunge, 4 whirlwind.</summary>
    private int PickSwing(Fighter f, AttackKind kind)
    {
        if (f.Weapon.Ranged || f.Weapon.Thrust) return f.Weapon.Thrust ? 3 : 0;
        if (f.Weapon.Shape is WeaponShape.Whip or WeaponShape.Flail or WeaponShape.Nunchaku) return _rng.Next(2);
        var style = StyleOf(f);
        if (kind == AttackKind.Heavy && style == FightStyle.Berserker) return 4;
        if (style == FightStyle.Fencer && kind is AttackKind.Quick or AttackKind.Normal && _rng.NextDouble() < 0.6) return 3;
        if (kind == AttackKind.Heavy) return _rng.NextDouble() < 0.7 ? 0 : 1;
        // Mix it up, and don't swing the same way twice in a row too often.
        int v = _rng.Next(3);
        if (v == f.SwingVariant && _rng.NextDouble() < 0.6) v = (v + 1 + _rng.Next(2)) % 3;
        return v;
    }

    private void ImpactRing(Vec2 at, bool big)
    {
        if (Rings.Count > 30) return;
        Rings.Add(new Particle { Pos = at, Life = big ? 0.28f : 0.2f, MaxLife = big ? 0.28f : 0.2f, Size = big ? 26 : 16, Color = new Rgba(255, 245, 210) });
    }

    /// <summary>Remembers where the weapon tip has been during a swing, for the swoosh.</summary>
    private void RecordTrail(Fighter f)
    {
        var w = f.Weapon;
        bool swinging = f.Alive && !w.Ranged && !f.IsKick && f.Attack != AttackKind.Bash
            && (f.State == FState.Strike || (f.State == FState.Leap) || (f.State == FState.Recover && f.StateTime < 0.06f));
        if (!swinging)
        {
            if (f.Trail.Count > 0) f.Trail.RemoveAt(0);
            if (f.Trail.Count > 0) f.Trail.RemoveAt(0);
            return;
        }
        var s = Painter.ComputeSkeleton(this, f);
        f.Trail.Add(s.HandF + s.WeaponDir.Normalized * Painter.BladeLength(w) * f.Size);
        if (f.Trail.Count > 8) f.Trail.RemoveAt(0);
    }
}
