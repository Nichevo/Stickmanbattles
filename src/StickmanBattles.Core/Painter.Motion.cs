namespace StickmanBattles.Core;

/// <summary>Where a blow lands, which decides how the body gives to it.</summary>
public enum BlowKind { High, Side, Overhead, Rising, Gut, Low }

/// <summary>
/// v6.2: what a fighter's body is doing between one tick and the next: easing from pose to pose, stepping so the
/// feet stay planted, giving to blows, and landing. It only changes how they look, never how the fight goes.
/// </summary>
public sealed class Motion
{
    internal Painter.Pose Shown, From;
    internal bool Ready;
    internal float BlendTime, BlendDur;
    internal FState LastState;
    internal float LastStateTime;
    internal int LastFacing;
    internal bool WasAirborne;
    internal float FallSpeed;

    internal float Gait;          // 0..1 through a full stride (both feet)
    internal float GaitAmount;    // 0 standing, 1 in full stride
    internal float Run;           // 0 walking, 1 running

    internal BlowKind Blow;
    internal int BlowDir = 1;
    internal float BlowAmount, BlowTime = 9;
    internal float JoltAmount, JoltTime = 9;     // a blow caught on the guard
    internal int JoltDir = 1;
    internal float BounceAmount, BounceTime = 9; // our own weapon bouncing off a guard
    internal float ParryTime = 9;
    internal float LandAmount, LandTime = 9;
    internal float TurnTime = 9;
    internal bool Trembling;                     // frozen at the moment of a hit we took

    /// <summary>Called before a blow is worked out, so a knockout falls the right way.</summary>
    public void Aim(BlowKind kind, int dir) { Blow = kind; BlowDir = dir; }
    public void Hit(float damage) { BlowAmount = Math.Clamp(damage / 20f, 0.35f, 1.3f); BlowTime = 0; Trembling = true; }
    public void Jolt(float damage, int dir) { JoltAmount = Math.Clamp(damage / 22f, 0.35f, 1.1f); JoltTime = 0; JoltDir = dir; }
    public void Bounce(float damage) { BounceAmount = Math.Clamp(damage / 22f, 0.4f, 1f); BounceTime = 0; }
    public void Parry() => ParryTime = 0;
}

public static partial class Painter
{
    private static float Wrap(float a) => MathF.IEEERemainder(a, MathF.Tau);

    /// <summary>How weighty a weapon looks in the hand: 0 for a dagger, 1 for a warhammer.</summary>
    private static float Heft(Fighter f)
    {
        var w = f.Weapon;
        float h = w.Shape switch
        {
            WeaponShape.Fists or WeaponShape.Dagger or WeaponShape.Rapier => 0f,
            WeaponShape.Longsword => 0.55f,
            _ => Game.ClassOf(w) switch { WeaponClass.Heavy => 0.9f, WeaponClass.Reach => 0.5f, _ => 0.25f },
        };
        return Math.Min(1.1f, h + (f.Attack == AttackKind.Heavy ? 0.2f : 0));
    }

    private static float EaseInOut(float t) { t = MathUtil.Clamp01(t); return t * t * (3 - 2 * t); }

    private static float BlendInto(FState s) => s switch
    {
        FState.Strike => 0.02f, FState.Recover => 0.03f, FState.Hurt or FState.Dodge or FState.Thrown => 0.05f,
        FState.Block or FState.Stunned => 0.06f, FState.Windup => 0.09f, _ => 0.1f,
    };

    /// <summary>Moves a fighter's body on by one tick (after the fight itself has moved on).</summary>
    public static void Animate(Game g, Fighter f, float dt)
    {
        var m = f.Motion;
        if (!g.Settings.SmoothAnimation || f.State is FState.Dead or FState.Waiting) { m.Ready = false; m.GaitAmount = 0; return; }

        bool frozen = f.HitStop > 0;
        if (!frozen) m.Trembling = false;
        float step = frozen ? dt * 0.4f : dt;   // while a hit hangs in the air the body still gives a little

        // stepping: the feet follow how fast the body really moves, whether it's walking or being knocked back
        float vx = f.WalkVX + (f.State == FState.Dodge ? 0 : f.KX);
        bool onFeet = !f.Airborne && f.Horse == null && f.ClimbTop < 0 && !f.KnockedDown
            && f.State is FState.Idle or FState.Entering or FState.Hurt or FState.Recover or FState.Stunned or FState.Block or FState.Windup;
        float speed = Math.Abs(vx) / f.Size;
        bool stepping = onFeet && speed > 12;
        m.GaitAmount = MathUtil.Clamp01(m.GaitAmount + (stepping ? 9 : -8) * step);
        m.Run += (MathUtil.Clamp01((speed - 80) / 60) - m.Run) * (1 - MathF.Exp(-8 * step));
        if (stepping && !frozen)
        {
            m.Gait += vx * f.Facing * dt / (StrideLength(m.Run) * f.Size);
            m.Gait -= MathF.Floor(m.Gait);
        }

        // landing
        if (f.Airborne || f.State == FState.Leap) { m.WasAirborne = true; m.FallSpeed = f.State == FState.Leap ? 260 : Math.Max(0, -f.VY); }
        else if (m.WasAirborne) { m.WasAirborne = false; m.LandAmount = Math.Clamp(m.FallSpeed / 480f, 0.2f, 1f); m.LandTime = 0; }
        if (m.Ready && f.Facing != m.LastFacing && f.State is FState.Idle or FState.Entering) m.TurnTime = 0;
        m.LastFacing = f.Facing;

        m.BlowTime += step; m.JoltTime += step; m.BounceTime += step; m.LandTime += dt; m.TurnTime += dt; m.ParryTime += dt;

        var want = ComputePose(g, f);
        AddReactions(f, m, ref want);
        if (!m.Ready)
        {
            m.Shown = want; m.Ready = true; m.BlendDur = 0;
        }
        else
        {
            if (f.State != m.LastState || f.StateTime < m.LastStateTime) { m.From = m.Shown; m.BlendTime = 0; m.BlendDur = BlendInto(f.State); }
            m.BlendTime += step;
            if (f.State == FState.Strike && f.HitLanded) m.BlendDur = 0;   // the blow has to be seen to land
            if (f.State == FState.Idle)
            {
                // drift into the stance rather than snapping to it
                float bob = want.Bob;
                m.Shown = Blend(m.Shown, want, 1 - MathF.Exp(-15 * step));
                m.Shown.Bob = bob;
            }
            else
            {
                float whole = m.BlendDur <= 0 ? 1 : EaseInOut(m.BlendTime / m.BlendDur);
                // struck mid-swing, the body jerks at once but a raised weapon takes a moment to drop
                float arms = f.State is FState.Hurt or FState.Stunned && m.BlendDur > 0 ? EaseInOut(m.BlendTime / 0.18f) : whole;
                m.Shown = Blend(m.From, want, whole, arms);
            }
        }
        m.LastState = f.State; m.LastStateTime = f.StateTime;
    }

    private static Pose Blend(in Pose a, in Pose b, float t, float arms = -1)
    {
        if (arms < 0) arms = t;
        float L(float x, float y) => x + (y - x) * t;
        float A(float x, float y, float at) => y + Wrap(x - y) * (1 - at);   // the short way round
        return new Pose
        {
            Lean = L(a.Lean, b.Lean), Crouch = L(a.Crouch, b.Crouch), ArmFront = A(a.ArmFront, b.ArmFront, arms), WeaponAng = A(a.WeaponAng, b.WeaponAng, arms),
            ArmBack = A(a.ArmBack, b.ArmBack, arms), Kick = L(a.Kick, b.Kick), BodyRot = A(a.BodyRot, b.BodyRot, t), RotAboutFeet = b.BodyRot != 0 ? b.RotAboutFeet : a.RotAboutFeet,
            Draw = L(a.Draw, b.Draw), Tuck = L(a.Tuck, b.Tuck), Lunge = L(a.Lunge, b.Lunge), Bob = L(a.Bob, b.Bob), Stance = L(a.Stance, b.Stance),
            HeadTilt = L(a.HeadTilt, b.HeadTilt), HipShift = L(a.HipShift, b.HipShift), FootLift = L(a.FootLift, b.FootLift),
        };
    }

    /// <summary>The body giving to blows, jolts and landings, on top of whatever else it is doing.</summary>
    private static void AddReactions(Fighter f, Motion m, ref Pose p)
    {
        if (m.BlowTime < 0.6f && !f.KnockedDown)
        {
            // a sharp give, then a small sway back past upright
            float body = m.BlowAmount * MathF.Exp(-6.5f * m.BlowTime) * MathF.Cos(m.BlowTime * 9);
            float head = m.BlowAmount * MathF.Exp(-9f * m.BlowTime) * MathF.Cos(m.BlowTime * 12);
            float away = m.BlowDir * f.Facing;   // -1: knocked backwards, +1: hit from behind
            switch (m.Blow)
            {
                case BlowKind.High: p.Lean += away * 0.38f * body; p.HeadTilt += away * 0.6f * head; p.HipShift += away * 2 * body; break;
                case BlowKind.Side: p.Lean += away * 0.45f * body; p.HeadTilt += away * 0.8f * head; p.HipShift -= away * 2 * body; p.ArmBack -= 0.9f * body; break;
                case BlowKind.Overhead: p.Crouch += 0.75f * Math.Max(0, body); p.HeadTilt += 0.55f * head; p.Lean += 0.22f * body; break;
                case BlowKind.Rising: p.Bob -= 6 * Math.Max(0, body); p.Lean += away * 0.35f * body; p.HeadTilt += away * 0.95f * head; p.ArmBack -= 1.1f * body; break;
                case BlowKind.Gut: p.Lean -= away * 0.55f * body; p.HeadTilt -= away * 0.35f * head; p.HipShift += away * 6 * body; p.Crouch += 0.25f * Math.Max(0, body); break;
                case BlowKind.Low: p.Crouch += 0.45f * Math.Max(0, body); p.Lean -= away * 0.3f * body; p.HipShift += away * 5 * body; p.ArmBack -= 0.6f * body; break;
            }
            if (f.State == FState.Hurt) { p.ArmFront += 0.35f * body; p.WeaponAng += 0.5f * body; }
        }
        if (m.JoltTime < 0.4f)
        {
            float j = m.JoltAmount * MathF.Exp(-10 * m.JoltTime);
            float away = m.JoltDir * f.Facing;
            p.Lean += away * 0.22f * j; p.HipShift += away * 3 * j; p.Crouch += 0.2f * j;
            if (f.Shield != null) p.ArmBack += 0.5f * j; else { p.ArmFront += 0.35f * j; p.WeaponAng -= 0.45f * j; }
        }
        if (m.BounceTime < 0.4f && f.State is FState.Strike or FState.Recover)
        {
            float b = m.BounceAmount * MathF.Exp(-9 * m.BounceTime);
            p.WeaponAng -= 0.9f * b; p.ArmFront -= 0.45f * b; p.Lean -= 0.12f * b;
        }
        if (m.ParryTime < 0.24f && f.State is FState.Recover or FState.Idle)
        {
            // the guard sweeps the blade aside
            float s = MathF.Sin(MathF.PI * m.ParryTime / 0.24f);
            if (f.Shield != null) { p.ArmBack = MathUtil.Lerp(p.ArmBack, -0.7f, s); p.Lean += 0.15f * s; }
            else { p.ArmFront = MathUtil.Lerp(p.ArmFront, -0.1f, s); p.WeaponAng = MathUtil.Lerp(p.WeaponAng, -0.1f, s); p.Lean += 0.12f * s; }
        }
        if (m.LandTime < 0.4f && !f.Airborne) p.Crouch += 0.8f * m.LandAmount * MathF.Exp(-8 * m.LandTime) * MathUtil.Clamp01(m.LandTime * 30 + 0.3f);
        p.Crouch = Math.Min(p.Crouch, 1.3f);
    }

    // ------------------------------------------------------------------ walking and running

    /// <summary>How far a body of size 1 travels in one full stride (two steps).</summary>
    private static float StrideLength(float run) => MathUtil.Lerp(40, 66, run);

    /// <summary>One foot at this point of the stride: how far in front of the hip, and how high off the ground.</summary>
    private static (float X, float Lift) StrideFoot(float at, float run)
    {
        at -= MathF.Floor(at);
        float planted = MathUtil.Lerp(0.6f, 0.36f, run);        // share of the stride this foot is on the ground
        float half = StrideLength(run) * planted / 2;           // so a planted foot stays exactly where it was put
        if (at < planted) return (half - 2 * half * at / planted, 0);
        float q = (at - planted) / (1 - planted);
        float lift = MathF.Sin(MathF.PI * MathF.Pow(q, 0.8f)) * MathUtil.Lerp(4, 9, run);
        return (-half + 2 * half * EaseInOut(q), lift);
    }

    /// <summary>Puts the hips and feet where a real step would have them. Heights are above the ground, x is ahead of the body.</summary>
    private static void PlaceLegs(Fighter f, Motion m, in Pose p, out float hipX, out float hipY, out Vec2 front, out Vec2 back)
    {
        float amt = m.GaitAmount * (1 - Math.Min(1, p.Tuck)) * (1 - p.Kick);
        float stance = 7 + 4 * p.Crouch + p.Stance;
        var (xf, lf) = StrideFoot(m.Gait, m.Run);
        var (xb, lb) = StrideFoot(m.Gait + 0.5f, m.Run);
        if (f.LegHurt > 0) { lf *= 0.25f; xf *= 0.55f; }        // a hurt leg drags
        front = new Vec2(MathUtil.Lerp(stance, xf + 1.5f, amt) + p.Lunge * 11 * (1 - amt * 0.6f), MathUtil.Lerp(p.FootLift, lf, amt));
        back = new Vec2(MathUtil.Lerp(-stance * 0.9f, xb - 1.5f, amt) - p.Lunge * 7 * (1 - amt * 0.6f), lb * amt);
        // walking, the hips are highest over the planted leg; running, they sink there and spring up between steps
        float wave = MathF.Cos(m.Gait * MathF.Tau * 2);
        float dip = amt * MathUtil.Lerp(1.1f * (1 + wave), 1.6f * (1 - MathF.Cos((m.Gait + 0.32f) * MathF.Tau * 2)), m.Run);
        if (f.LegHurt > 0) dip += amt * 2.2f * (0.5f + 0.5f * MathF.Cos((m.Gait - 0.15f) * MathF.Tau));
        hipX = p.Lunge * 4 + p.HipShift;
        hipY = 30 - 9 * p.Crouch - 4 * p.Lunge - p.Bob - dip;
        // legs don't stretch: if a planted foot is far away the hips come down to it
        const float leg = 29.7f;
        foreach (var foot in new[] { front, back })
        {
            if (foot.Y > 1.5f) continue;
            float dx = Math.Min(26, Math.Abs(foot.X - p.HipShift * 0.5f));
            hipY = Math.Min(hipY, foot.Y + MathF.Sqrt(leg * leg - dx * dx));
        }
    }

    /// <summary>Keeps a swung weapon's point from sinking into the ground.</summary>
    private static float ClearOfGround(float ang, float handHeight, float length)
    {
        float s = MathF.Sin(ang);
        if (s <= 0 || length <= 0 || s * length <= handHeight + 1) return ang;
        float a = MathF.Asin(MathUtil.Clamp01((handHeight + 1) / length));
        return MathF.Cos(ang) >= 0 ? a : MathF.PI - a;
    }

    /// <summary>The swing curves with some weight in them: the bigger the weapon, the slower it starts and the further it carries.</summary>
    private static void WeightySwing(Fighter f, float t, float idleA, float idleW, ref Pose p)
    {
        int v = f.SwingVariant;
        var w = f.Weapon;
        float h = Heft(f);
        bool thrust = w.Thrust || v == 3;
        var (wa, ww, sa, sw) = SwingArc(v);
        int way = Math.Sign(sa - wa);
        switch (f.State)
        {
            case FState.Windup:
            {
                float e = MathUtil.Lerp(MathUtil.EaseOut(t), EaseInOut(t), Math.Min(1, h));
                float cock = MathUtil.Clamp01((t - 0.7f) / 0.3f);    // drawn back that last bit further just before it goes
                if (f.Attack == AttackKind.Heavy) p.Crouch = 0.3f * e;
                if (thrust)
                {
                    p.ArmFront = MathUtil.Lerp(idleA, 1.9f, e); p.WeaponAng = MathUtil.Lerp(idleW, -0.1f, MathUtil.EaseOut(t));
                    p.Lean = -0.16f * e; p.HipShift = -2.5f * e; p.Crouch = Math.Max(p.Crouch, 0.28f * e); p.FootLift = 3 * MathF.Sin(MathF.PI * t);
                    break;
                }
                p.ArmFront = MathUtil.Lerp(idleA, wa, e) - way * 0.16f * h * cock;
                p.WeaponAng = MathUtil.Lerp(idleW, ww, e) - way * 0.3f * h * cock;
                p.Lean = (v == 1 ? -0.22f : -0.14f - 0.12f * h) * e; p.HipShift = -(1.5f + 2.5f * h) * e;
                if (v is 2 or 4) p.Crouch = Math.Max(p.Crouch, 0.4f * e);
                else p.FootLift = 5 * h * MathF.Sin(MathF.PI * MathUtil.Clamp01(t * 1.1f - 0.1f));   // a big swing is stepped into
                if (v == 5) { p.Lean = -0.24f * e; p.Stance = 4; }
                break;
            }
            case FState.Strike:
            {
                float e = MathUtil.Lerp(MathUtil.EaseOut(t), MathF.Pow(t, 1.5f), Math.Min(1, h));
                if (f.HitLanded) e = Math.Max(e, thrust ? 0.9f : 0.74f);
                float body = MathUtil.EaseOut(Math.Min(1, (f.HitLanded ? Math.Max(t, 0.6f) : t) * 1.5f));   // hips and shoulders lead, the weapon follows
                if (thrust)
                {
                    p.ArmFront = MathUtil.Lerp(1.9f, -0.1f, e); p.WeaponAng = 0; p.Lean = 0.36f * body; p.Lunge = 1.1f * body; p.ArmBack = f.Shield == null ? 0.9f + 1.4f * body : p.ArmBack;
                    break;
                }
                p.ArmFront = MathUtil.Lerp(wa, sa, e); p.WeaponAng = MathUtil.Lerp(ww, sw, e);
                p.Lean = (v == 2 ? -0.05f : 0.3f + 0.12f * h) * body; p.Lunge = (v == 1 ? 0.55f : 0.35f + 0.25f * h) * body;
                p.HipShift = 2 * h * body;
                if (v == 2) { p.Crouch = 0.4f * (1 - body); p.Bob = -2.5f * body; }
                if (v == 4) p.Crouch = 0.3f;
                if (v == 5) { p.Crouch = 0.55f * e; p.Lean = 0.45f * body; p.Lunge = 0.6f * body; p.Stance = 5; }
                if (f.Shield == null && !w.TwoHanded) p.ArmBack = 0.9f + way * 0.9f * body;   // the free arm swings back for balance
                break;
            }
            case FState.Recover:
            {
                float hold = 0.16f + 0.3f * h;           // the weapon carries on past the target before it can be pulled back
                float over = MathUtil.EaseOut(Math.Min(1, t / hold));
                float back = EaseInOut((t - hold) / (1 - hold));
                if (thrust)
                {
                    p.ArmFront = MathUtil.Lerp(-0.1f, idleA, back); p.WeaponAng = MathUtil.Lerp(0.06f * over, idleW, back);
                    p.Lean = 0.36f * (1 - back); p.Lunge = 1.1f * (1 - back); if (f.Shield == null) p.ArmBack = MathUtil.Lerp(2.3f, p.ArmBack, back);
                    break;
                }
                float ea = Wrap(sa) + way * (0.12f + 0.5f * h) * over, ew = Wrap(sw) + way * (0.2f + 0.7f * h) * over;
                p.ArmFront = MathUtil.Lerp(ea, idleA, back); p.WeaponAng = MathUtil.Lerp(ew, idleW, back);
                p.Lean = MathUtil.Lerp(v == 2 ? -0.1f : 0.3f + 0.12f * h + 0.14f * h * over, p.Lean, back);
                p.Lunge = (v == 1 ? 0.55f : 0.35f + 0.25f * h) * (1 - back); p.HipShift = 2 * h * (1 - back);
                p.Crouch = Math.Max(p.Crouch, (v == 2 ? 0 : 0.45f * h) * over * (1 - back));
                if (v == 5) p.Crouch = Math.Max(p.Crouch, 0.55f * (1 - back));
                if (f.Shield == null && !w.TwoHanded) p.ArmBack = MathUtil.Lerp(0.9f + way * 0.9f, p.ArmBack, back);
                break;
            }
        }
    }

    /// <summary>Standing and moving about: arms that swing with the stride, tired breathing, a hammer on the shoulder.</summary>
    private static void NaturalStance(Game g, Fighter f, bool squaredUp, ref Pose p)
    {
        var m = f.Motion;
        var w = f.Weapon;
        float swing = MathF.Cos(m.Gait * MathF.Tau) * m.GaitAmount * (0.35f + 0.45f * m.Run);
        if (f.Shield == null) p.ArmBack = squaredUp ? p.ArmBack + swing * 0.4f : MathUtil.Lerp(p.ArmBack, 1.15f + swing * 1.3f, m.GaitAmount);
        if (!w.Ranged) { p.ArmFront -= swing * 0.35f; p.WeaponAng -= swing * 0.2f; }
        float forward = Math.Sign(f.WalkVX) * f.Facing;
        p.Lean = MathUtil.Lerp(p.Lean, (forward < 0 ? -0.05f : 0.1f + 0.16f * m.Run) + (squaredUp ? 0.04f : 0), m.GaitAmount);
        if (!squaredUp && Game.ClassOf(w) == WeaponClass.Heavy) { p.ArmFront = 0.75f - swing * 0.15f; p.WeaponAng = -2.65f; }   // rests on the shoulder
        bool blown = f.Exhausted || f.WindedUntil > g.Time;
        if (blown || f.Hp < f.MaxHp * 0.25f)
        {
            // out of breath, or badly hurt: hunched over, chest heaving, the guard sagging
            float heave = MathF.Sin(g.Time * (blown ? 8 : 5) + f.X * 0.01f);
            float tired = 1 - 0.6f * m.GaitAmount;
            p.Lean += (0.16f + 0.05f * heave) * tired; p.Crouch += (0.16f + 0.06f * heave) * tired; p.HeadTilt += 0.2f * tired;
            if (!w.Ranged) { p.ArmFront += 0.28f * tired; p.WeaponAng += 0.35f * tired; }
            if (f.Shield == null && !w.TwoHanded && !blown) p.ArmBack = 1.35f;   // a hand to the wound
        }
    }
}
