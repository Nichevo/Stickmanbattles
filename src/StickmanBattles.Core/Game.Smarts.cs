namespace StickmanBattles.Core;

/// <summary>
/// v5 smarts: falling back to catch a breath (rarely, and chasers can still run them down), baiting a swing
/// and punishing the miss, longer combos for the skilled, shoving people off ledges, and skill stars.
/// </summary>
public sealed partial class Game
{
    public const float HealBelow = 0.25f, HealTo = 0.55f, HealRate = 7f;
    public int HealRetreatsStarted { get; private set; }

    /// <summary>Badly hurt? Sometimes (at most twice a life) break off, get some distance, and get your breath back.</summary>
    private bool HealRetreatStep(Fighter f, Fighter t, float dt)
    {
        if (f.Healing) return HealRetreat(f, t, dt);
        if (f.IsBoss || f.Legend != null || f.Horse != null || f.MechHp > 0 || Tournament != null || f.HealRetreats >= 2) return false;
        if (f.Hp > f.MaxHp * HealBelow) { if (f.Hp > f.MaxHp * 0.35f) f.HealTried = false; return false; }
        if (f.HealTried) return false;
        f.HealTried = true;
        // Proud fighters don't run; careful ones are more likely to.
        double chance = 0.3 + (f.Record.Aggression < 0 ? 0.15 : 0) - (StyleOf(f) is FightStyle.Berserker ? 0.25 : 0);
        if (_rng.NextDouble() > chance) return false;
        f.Healing = true;
        f.HealTime = 0;
        f.HealRetreats++;
        HealRetreatsStarted++;
        AddText("falls back!", new Vec2(f.X, Ground - f.Y - f.Height - 14), 9, f.Color, life: 1.2f);
        Say(f, _rng.Next(3) switch { 0 => "I need a breather!", 1 => "Hold on, hold on!", _ => "Tactical retreat!" }, 0.6f);
        if (_rng.NextDouble() < 0.6) Say(t, _rng.Next(2) == 0 ? "Get back here!" : "Running, are we?", 0.5f);
        return true;
    }

    private bool HealRetreat(Fighter f, Fighter t, float dt)
    {
        f.HealTime += dt;
        float d = Math.Abs(t.X - f.X);
        int away = t.X >= f.X ? -1 : 1;
        bool cornered = (away < 0 && f.X < 50) || (away > 0 && f.X > Width - 50);
        bool caught = d < 70 && t.Targetable && f.HealTime > 0.8f;
        if (caught || f.Hp >= f.MaxHp * HealTo || f.HealTime > 9)
        {
            f.Healing = false;
            if (caught) { AddText("caught!", new Vec2(f.X, Ground - f.Y - f.Height - 14), 9, t.Color, life: 1); f.DecisionTimer = 0; }
            else Say(f, "Right. Round two!", 0.6f);
            return false;
        }
        if (d < 260 && !cornered)
        {
            f.Facing = away;
            f.WalkVX = away * f.WalkSpeed * 1.15f;
            return true;
        }
        // Far enough (or nowhere left to run): hands on knees, breathing hard. Slowly getting better.
        f.Facing = -away;
        f.Hp = Math.Min(f.MaxHp, f.Hp + HealRate * dt);
        if (_rng.NextDouble() < dt * 2) AddText("+", new Vec2(f.X + _rng.Range(-8f, 8f), Ground - f.Y - f.Height), 9, new Rgba(60, 190, 70), life: 0.7f);
        if (d < 120) f.SetState(FState.Block, 0.3f);   // they're coming: guard up while you recover
        return true;
    }

    /// <summary>Step just out of reach to draw a swing, then punish the miss.</summary>
    private bool BaitStep(Fighter f, Fighter t)
    {
        if (f.BaitUntil > Time)
        {
            if (t.State == FState.Recover && !t.HitLanded && t.Attack is not (AttackKind.Kick or AttackKind.Bash)
                && Math.Abs(t.X - f.X) < f.Reach + 25)
            {
                f.BaitUntil = 0;
                f.Facing = t.X >= f.X ? 1 : -1;
                StartAttack(f, AttackKind.Heavy, 0.7f);
                AddText("baited!", new Vec2(f.X, Ground - f.Y - f.Height - 14), 9, f.Color, life: 1);
                f.Reward(0.3);
                return true;
            }
            if (t.State is FState.Windup or FState.Strike && Math.Abs(t.X - f.X) < t.Reach + 12)
            {
                f.WalkVX = (t.X >= f.X ? -1 : 1) * f.WalkSpeed * 0.9f;   // sway back out of it
                return true;
            }
            return false;
        }
        if (f.Weapon.Ranged || t.Weapon.Ranged || f.Skill < 0.45f || f.Stamina < 30 || f.IsBoss) return false;
        float d = Math.Abs(t.X - f.X);
        if (d > t.Reach + 30 || d < t.Reach * 0.6f || Math.Abs(t.Y - f.Y) > 10) return false;
        if (_rng.NextDouble() > 0.025 * f.Skill + (StyleOf(f) == FightStyle.Duelist ? 0.02 : 0)) return false;
        f.BaitUntil = Time + 1.1f;
        return false;
    }

    /// <summary>Kicks are worth more against someone standing near the end of a ledge: off they go.</summary>
    private void LedgeBias(Fighter f, Fighter t, double[] bias)
    {
        if (t.FloorY <= 0 || t.Airborne || Math.Abs(t.Y - f.Y) > 10) return;
        var p = Platforms.FirstOrDefault(q => Math.Abs(q.Height - t.FloorY) < 2 && q.Covers(t.X));
        if (p == null) return;
        int dir = t.X >= f.X ? 1 : -1;
        float edge = dir > 0 ? p.Right - t.X : t.X - p.Left;
        if (edge > 45) return;
        bias[(int)FAction.Kick] += 0.45 + 0.3 * f.Skill;
        bias[(int)FAction.Heavy] += 0.15;
    }

    /// <summary>0 to 5 stars: experience and win rate together.</summary>
    public static int Stars(Fighter f)
    {
        if (f.IsBoss || f.Legend != null) return 0;
        var r = f.Record;
        int fights = r.Wins + r.Losses;
        if (fights < 3) return 0;
        double rate = r.Wins / (double)fights;
        double score = Math.Min(1, fights / 80.0) * 3 + Math.Clamp((rate - 0.3) / 0.4, 0, 1) * 2;
        return (int)Math.Clamp(Math.Round(score), 0, 5);
    }
}
