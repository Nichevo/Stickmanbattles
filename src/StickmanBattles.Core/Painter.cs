namespace StickmanBattles.Core;

/// <summary>Draws the game with procedural stickman poses.</summary>
public static class Painter
{
    private static readonly Rgba Halo = new(255, 255, 255, 150);
    private static readonly Rgba Steel = new(185, 192, 205);
    private static readonly Rgba DarkSteel = new(80, 85, 98);
    private static readonly Rgba Wood = new(125, 80, 40);
    private static readonly Rgba StringCol = new(235, 235, 225);

    public static void Draw(Game g, ICanvas c, bool hud = true)
    {
        foreach (var f in g.Fighters)
            if (f.State != FState.Entering || (f.X > -20 && f.X < g.Width + 20))
            {
                var shadow = g.Mode == GameMode.Teams
                    ? (f.Team == 0 ? new Rgba(220, 40, 40, (byte)(110 * FighterAlpha(f))) : new Rgba(40, 90, 230, (byte)(110 * FighterAlpha(f))))
                    : new Rgba(0, 0, 0, (byte)(60 * FighterAlpha(f)));
                c.FillEllipse(new Vec2(f.X, g.Ground + 1), g.Mode == GameMode.Teams ? 15 : 13, 2.8f, shadow);
            }

        foreach (var s in g.Stuck) DrawStuck(c, s);
        foreach (var pk in g.Pickups) DrawPickup(c, pk);
        foreach (var f in g.Fighters) if (!f.Alive) DrawFighter(g, c, f);
        foreach (var f in g.Fighters) if (f.Alive) DrawFighter(g, c, f);
        foreach (var p in g.Projectiles) DrawProjectile(c, p.Pos, MathF.Atan2(p.Vel.Y, p.Vel.X), p.Kind, 1f);

        foreach (var p in g.Particles)
            c.FillCircle(p.Pos, p.Size, p.Color.WithAlpha(MathUtil.Clamp01(p.Life / p.MaxLife * 1.5f)));

        if (hud) foreach (var f in g.Fighters) if (f.Alive) DrawHud(g, c, f);

        foreach (var t in g.Texts)
        {
            float a = MathUtil.Clamp01(t.Life / t.MaxLife * 2f);
            float pop = 1 + 0.4f * MathUtil.Clamp01((t.Life - t.MaxLife + 0.12f) / 0.12f);
            c.Text(t.Text, t.Pos, t.Size * pop, t.Color.WithAlpha(a), true);
        }

        if (hud) DrawScoreboard(g, c);
    }

    private static float FighterAlpha(Fighter f) =>
        f.State == FState.Dead ? MathUtil.Clamp01(1 - (f.DeathTime - 1.6f) / 0.8f) : 1f;

    // ---------------------------------------------------------------- stickman

    private struct Pose
    {
        public float Lean;       // torso tilt, radians, + = forward
        public float Crouch;     // 0..1
        public float ArmFront;   // facing-space angle: 0 forward, -pi/2 up, +pi/2 down
        public float WeaponAng;
        public float ArmBack;
        public float Kick;       // 0..1 leg extension
        public float BodyRot;    // whole-body rotation (rolls, falls)
        public bool RotAboutFeet;
        public float Draw;       // bow draw 0..1
        public float Tuck;       // 0..1 knees pulled up (in the air)
    }

    private static Pose ComputePose(Game g, Fighter f)
    {
        var w = f.Weapon;
        float t = f.StateDur > 0 ? MathUtil.Clamp01(f.StateTime / f.StateDur) : 0;
        var p = new Pose { ArmBack = 0.9f + MathF.Sin(f.WalkPhase) * 0.35f };

        // idle grip
        float idleA, idleW;
        if (w.Ranged) { idleA = 0.9f; idleW = 0.55f; }
        else if (w.Thrust) { idleA = 0.35f; idleW = -0.15f; }
        else { idleA = 0.6f; idleW = -1.0f; }
        p.ArmFront = idleA; p.WeaponAng = idleW;
        if (f.Shield != null) p.ArmBack = 0.75f;
        p.Lean = f.State == FState.Idle && Math.Abs(f.WalkVX) > 1 ? 0.12f * Math.Sign(f.WalkVX) * f.Facing : 0.04f;

        bool kick = f.IsKick && f.State is FState.Windup or FState.Strike or FState.Recover;
        switch (f.State)
        {
            case FState.Windup when kick:
                p.Kick = MathUtil.EaseOut(t) * 0.35f; p.Lean = -0.15f; break;
            case FState.Strike when kick:
                p.Kick = 0.35f + 0.65f * MathUtil.EaseOut(t); p.Lean = -0.3f; break;
            case FState.Recover when kick:
                p.Kick = 1 - MathUtil.EaseOut(t); p.Lean = -0.3f * (1 - t); break;

            case FState.Windup when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(0.75f, 1.7f, MathUtil.EaseOut(t)); p.Lean = -0.1f; break;
            case FState.Strike when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(1.7f, -0.1f, MathUtil.EaseOut(t)); p.Lean = 0.35f; break;
            case FState.Recover when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(-0.1f, 0.75f, MathUtil.EaseOut(t)); p.Lean = 0.35f * (1 - t); break;
            case FState.Windup when f.Attack == AttackKind.Leap:
            {
                float e = MathUtil.EaseOut(t);
                p.Crouch = 0.9f * e; p.Lean = 0.2f * e;
                p.ArmFront = MathUtil.Lerp(idleA, -1.6f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.2f, e);
                break;
            }
            case FState.Leap:
                p.Tuck = MathF.Sin(MathF.PI * t); p.Lean = 0.15f;
                p.ArmFront = -2.3f; p.WeaponAng = w.Thrust ? -0.6f : -2.6f; p.ArmBack = -1.2f;
                break;

            case FState.Windup:
            {
                float e = MathUtil.EaseOut(t);
                if (f.Attack == AttackKind.Heavy) { p.Crouch = 0.3f * e; e = Math.Min(1.15f, e * 1.15f); }
                if (w.Ranged) { p.ArmFront = MathUtil.Lerp(idleA, f.AimAngle, e); p.WeaponAng = MathUtil.Lerp(idleW, f.AimAngle, e); p.Draw = e; }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(idleA, 1.9f, e); p.WeaponAng = -0.1f; p.Lean = -0.1f * e; }
                else { p.ArmFront = MathUtil.Lerp(idleA, -2.3f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.6f, e); p.Lean = -0.12f * e; }
                break;
            }
            case FState.Strike:
            {
                float e = MathUtil.EaseIn(t) * 0.4f + MathUtil.EaseOut(t) * 0.6f;
                if (w.Ranged) { p.ArmFront = f.AimAngle - 0.15f; p.WeaponAng = f.AimAngle - 0.2f; }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(1.9f, -0.1f, e); p.WeaponAng = 0; p.Lean = 0.25f * e; }
                else { p.ArmFront = MathUtil.Lerp(-2.3f, 0.9f, e); p.WeaponAng = MathUtil.Lerp(-2.6f, 0.7f, e); p.Lean = 0.25f * e; }
                break;
            }
            case FState.Recover:
            {
                float e = MathUtil.EaseOut(t);
                if (w.Ranged) { p.ArmFront = MathUtil.Lerp(f.AimAngle, idleA, e); p.WeaponAng = MathUtil.Lerp(f.AimAngle, idleW, e); }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(-0.1f, idleA, e); p.WeaponAng = MathUtil.Lerp(0, idleW, e); p.Lean = 0.25f * (1 - e); }
                else { p.ArmFront = MathUtil.Lerp(0.9f, idleA, e); p.WeaponAng = MathUtil.Lerp(0.7f, idleW, e); p.Lean = 0.25f * (1 - e); }
                break;
            }
            case FState.Block:
                p.ArmFront = -0.35f; p.WeaponAng = w.Ranged ? -1.2f : -1.55f; p.Crouch = 0.25f; p.Lean = -0.05f;
                if (f.Shield != null) { p.ArmBack = -0.05f; p.ArmFront = 0.5f; p.WeaponAng = -0.9f; }
                break;
            case FState.Dodge:
                p.Crouch = 0.7f; p.ArmFront = 0.4f; p.WeaponAng = 0.2f;
                p.BodyRot = f.DodgeDir * f.Facing * MathF.Tau * MathUtil.EaseOut(t);
                break;
            case FState.Stunned:
                p.ArmFront = -2.0f + MathF.Sin(f.StateTime * 18) * 0.5f; p.WeaponAng = p.ArmFront - 0.4f;
                p.ArmBack = -1.8f + MathF.Cos(f.StateTime * 18) * 0.5f; p.Lean = -0.3f;
                break;
            case FState.Hurt:
                p.Lean = -0.35f * (1 - t); p.ArmFront = 1.0f; p.WeaponAng = 0.6f; p.Crouch = 0.15f;
                break;
            case FState.Victory:
                p.ArmFront = -1.8f; p.WeaponAng = w.Ranged ? -1.4f : -1.6f; p.ArmBack = -1.6f;
                break;
            case FState.Grabbed:
                p.ArmFront = -2.0f + MathF.Sin(f.StateTime * 14) * 0.6f; p.WeaponAng = p.ArmFront - 0.4f;
                p.ArmBack = -1.6f + MathF.Cos(f.StateTime * 14) * 0.6f; p.Tuck = 0.3f + 0.3f * MathF.Sin(f.StateTime * 9);
                break;
            case FState.Thrown:
                p.BodyRot = f.Facing * f.StateTime * 11; p.Tuck = 0.8f; p.ArmFront = -1.5f; p.ArmBack = -1.5f; p.WeaponAng = -1.2f;
                break;
            case FState.Dead:
                p.BodyRot = -f.Facing * MathF.PI / 2 * MathUtil.EaseOut(f.DeathTime * 2.5f);
                p.RotAboutFeet = true; p.ArmFront = 1.6f; p.WeaponAng = 1.8f; p.ArmBack = -2.4f;
                break;
        }
        return p;
    }

    public static void DrawFighter(Game g, ICanvas c, Fighter f)
    {
        float alpha = FighterAlpha(f);
        if (alpha <= 0) return;
        var p = ComputePose(g, f);
        int dir = f.Facing;
        float gy = g.Ground - f.Y;
        Vec2 F(float angle, float len) => new(MathF.Cos(angle) * len * dir, MathF.Sin(angle) * len);

        // skeleton in world space, before body rotation
        var hip = new Vec2(f.X, gy - 30 + 9 * p.Crouch);
        var neck = hip + new Vec2(MathF.Sin(p.Lean) * 26 * dir, -MathF.Cos(p.Lean) * 26);
        var head = neck + new Vec2(MathF.Sin(p.Lean) * 9 * dir, -MathF.Cos(p.Lean) * 9);
        var shoulder = neck + (hip - neck).Normalized * 4;

        // legs: IK toward foot targets on the ground
        bool moving = Math.Abs(f.WalkVX) > 1;
        float swing = moving ? MathF.Sin(f.WalkPhase) : 0;
        float stance = 7 + 4 * p.Crouch;
        var footFront = new Vec2(hip.X + dir * (stance + swing * 9), gy - (moving ? Math.Max(0, MathF.Sin(f.WalkPhase)) * 4 : 0));
        var footBack = new Vec2(hip.X - dir * (stance + swing * 9) * 0.9f, gy - (moving ? Math.Max(0, -MathF.Sin(f.WalkPhase)) * 4 : 0));
        if (p.Tuck > 0)
        {
            footFront = Vec2.Lerp(footFront, hip + new Vec2(dir * 10, 14), p.Tuck);
            footBack = Vec2.Lerp(footBack, hip + new Vec2(-dir * 6, 16), p.Tuck);
        }
        if (p.Kick > 0) footFront = Vec2.Lerp(footFront, hip + new Vec2(dir * 29, -2), p.Kick);
        var kneeFront = Knee(hip, footFront, dir);
        var kneeBack = Knee(hip, footBack, dir);

        var elbowF = shoulder + F(p.ArmFront + 0.35f, 11);
        var handF = elbowF + F(p.ArmFront - 0.35f, 11);
        var wdir = F(p.WeaponAng, 1);

        Vec2 elbowB, handB;
        if (f.Weapon.TwoHanded && f.State != FState.Stunned && f.State != FState.Dead)
        {
            handB = f.Weapon.Shape == WeaponShape.Spear ? handF - wdir * 11 : handF + wdir * (f.Weapon.Ranged ? 9 : 6);
            if (f.Weapon.Shape == WeaponShape.Bow) handB = handF - wdir * (5 + 10 * p.Draw);
            elbowB = Vec2.Lerp(shoulder, handB, 0.5f) + new Vec2(0, 4);
        }
        else
        {
            elbowB = shoulder + F(p.ArmBack + 0.35f, 11);
            handB = elbowB + F(p.ArmBack - 0.35f, 11);
        }

        // whole-body rotation (rolls and falls)
        var pivot = p.RotAboutFeet ? new Vec2(f.X, gy) : new Vec2(f.X, gy - 22);
        Vec2 R(Vec2 v) => p.BodyRot == 0 ? v : pivot + (v - pivot).Rotate(p.BodyRot);
        hip = R(hip); neck = R(neck); head = R(head); shoulder = R(shoulder);
        footFront = R(footFront); footBack = R(footBack); kneeFront = R(kneeFront); kneeBack = R(kneeBack);
        elbowF = R(elbowF); handF = R(handF); elbowB = R(elbowB); handB = R(handB);
        if (p.BodyRot != 0) wdir = wdir.Rotate(p.BodyRot);

        var col = f.Color.WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha);
        var bones = new (Vec2, Vec2)[]
        {
            (hip, kneeBack), (kneeBack, footBack), (hip, kneeFront), (kneeFront, footFront),
            (hip, neck), (shoulder, elbowB), (elbowB, handB), (shoulder, elbowF), (elbowF, handF),
        };

        foreach (var (a, b) in bones) c.Line(a, b, halo, 6.2f);
        c.FillCircle(head, 8.6f, halo);
        foreach (var (a, b) in bones) c.Line(a, b, col, 3.2f);
        c.FillCircle(head, 7, col);
        // eye, so you can tell which way they face
        if (f.State != FState.Dead)
        {
            var eye = head + new Vec2(dir * 3, -1);
            if (p.BodyRot != 0) eye = head + (eye - head).Rotate(p.BodyRot);
            c.FillCircle(eye, 1.3f, new Rgba(255, 255, 255, (byte)(230 * alpha)));
        }

        if (f.InspiredUntil > g.Time)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 8);
            c.FillEllipse(new Vec2(f.X, g.Ground), 16 + 3 * pulse, 4, new Rgba(255, 200, 40, (byte)(120 * alpha)));
        }
        DrawWeapon(c, f, handF, wdir, p.Draw, alpha);
        if (f.State == FState.Windup && f.Attack == AttackKind.Heavy)
        {
            // charging glow
            float pulse = 0.5f + 0.5f * MathF.Sin(f.StateTime * 30);
            c.FillCircle(handF, 6 + 4 * pulse, new Rgba(255, 200, 40, (byte)(90 * alpha)));
        }
        if (f.Shield != null) DrawShield(c, f.Shield, handB, dir, f.Color, alpha);
    }

    private static Vec2 Knee(Vec2 hip, Vec2 foot, int dir)
    {
        const float seg = 15f;
        var d = foot - hip;
        float len = Math.Min(d.Length, seg * 2 - 0.01f);
        var n = d.Normalized;
        var mid = hip + n * (len / 2);
        float h = MathF.Sqrt(Math.Max(0, seg * seg - len * len / 4));
        var perp = new Vec2(-n.Y, n.X); // perpendicular
        if (perp.X * dir < 0) perp = perp * -1; // knees bend forward
        return mid + perp * h;
    }

    // ---------------------------------------------------------------- weapons

    private static void DrawWeapon(ICanvas c, Fighter f, Vec2 hand, Vec2 wd, float draw, float alpha)
    {
        var edge = new Vec2(-wd.Y, wd.X);
        if (edge.X * f.Facing < 0 && wd.Y < 0) edge = edge * -1;
        Rgba S(Rgba x) => x.WithAlpha(alpha);
        void L(Vec2 a, Vec2 b, Rgba col, float w) { c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), w + 2.4f); c.Line(a, b, S(col), w); }

        switch (f.Weapon.Shape)
        {
            case WeaponShape.Dagger:
                L(hand - wd * 3, hand + wd * 15, Steel, 2.4f);
                c.Line(hand + wd * 2 + edge * 3, hand + wd * 2 - edge * 3, S(DarkSteel), 2);
                break;
            case WeaponShape.Sword:
                L(hand - wd * 4, hand + wd * 27, Steel, 3f);
                c.Line(hand - wd * 4, hand + wd * 2, S(Wood), 3);
                c.Line(hand + wd * 3 + edge * 5, hand + wd * 3 - edge * 5, S(DarkSteel), 2.2f);
                break;
            case WeaponShape.Longsword:
                L(hand - wd * 8, hand + wd * 37, Steel, 3.4f);
                c.Line(hand - wd * 8, hand + wd * 2, S(Wood), 3.4f);
                c.Line(hand + wd * 3 + edge * 6, hand + wd * 3 - edge * 6, S(DarkSteel), 2.4f);
                break;
            case WeaponShape.Mace:
            {
                L(hand - wd * 4, hand + wd * 20, Wood, 2.6f);
                var h = hand + wd * 22;
                for (int i = 0; i < 6; i++) c.Line(h, h + Vec2.Polar(i * MathF.PI / 3 + 0.3f, 7.5f), S(DarkSteel), 1.8f);
                c.FillCircle(h, 5.5f, S(DarkSteel));
                break;
            }
            case WeaponShape.Axe:
            {
                L(hand - wd * 4, hand + wd * 26, Wood, 2.6f);
                var h = hand + wd * 24;
                c.FillPolygon(new[] { h - wd * 6, h + edge * 9 - wd * 9, h + edge * 10 + wd * 4, h + wd * 2 }, S(Steel));
                break;
            }
            case WeaponShape.Warhammer:
            {
                L(hand - wd * 8, hand + wd * 32, Wood, 3f);
                var h = hand + wd * 32;
                c.FillPolygon(new[] { h + edge * 8 - wd * 4, h + edge * 8 + wd * 4, h - edge * 5 + wd * 2, h - edge * 5 - wd * 2 }, S(DarkSteel));
                break;
            }
            case WeaponShape.Spear:
            {
                L(hand - wd * 16, hand + wd * 42, Wood, 2.4f);
                var tip = hand + wd * 42;
                c.FillPolygon(new[] { tip + edge * 3, tip + wd * 11, tip - edge * 3 }, S(Steel));
                break;
            }
            case WeaponShape.Crossbow:
            {
                var front = hand + wd * 14;
                L(hand - wd * 6, front, Wood, 3.4f);
                var l1 = front + edge * 10 - wd * 4;
                var l2 = front - edge * 10 - wd * 4;
                c.Line(front, l1, S(DarkSteel), 2.2f);
                c.Line(front, l2, S(DarkSteel), 2.2f);
                var nock = f.Loaded ? hand + wd * 2 : front - wd * 2;
                c.Line(l1, nock, S(StringCol), 1);
                c.Line(l2, nock, S(StringCol), 1);
                if (f.Loaded) c.Line(nock, front + wd * 7, S(DarkSteel), 1.8f);
                break;
            }
            case WeaponShape.Bow:
            {
                var top = hand + edge * 15 - wd * 3;
                var bot = hand - edge * 15 - wd * 3;
                var um = hand + edge * 8 + wd * 2;
                var lm = hand - edge * 8 + wd * 2;
                L(top, um, Wood, 2.4f); L(um, hand, Wood, 2.4f); L(hand, lm, Wood, 2.4f); L(lm, bot, Wood, 2.4f);
                var nock = hand - wd * (3 + 11 * draw);
                c.Line(top, nock, S(StringCol), 1);
                c.Line(bot, nock, S(StringCol), 1);
                if (f.Loaded) c.Line(nock, nock + wd * 24, S(Wood), 1.6f);
                break;
            }
        }
    }

    private static void DrawShield(ICanvas c, ShieldDef s, Vec2 hand, int dir, Rgba owner, float alpha)
    {
        var center = hand + new Vec2(dir * 3, 0);
        var face = owner.Darker(0.75f).WithAlpha(alpha);
        var rim = new Rgba(200, 200, 210).WithAlpha(alpha);
        switch (s.Shape)
        {
            case ShieldShape.Buckler:
                c.FillCircle(center, 7.5f, rim); c.FillCircle(center, 6, face); c.FillCircle(center, 1.8f, rim);
                break;
            case ShieldShape.Round:
                c.FillCircle(center, 11, rim); c.FillCircle(center, 9.5f, face); c.FillCircle(center, 2.2f, rim);
                break;
            case ShieldShape.Kite:
            {
                Vec2[] Shape(float k) => new[]
                {
                    center + new Vec2(-7 * k, -10 * k), center + new Vec2(7 * k, -10 * k),
                    center + new Vec2(7 * k, 1 * k), center + new Vec2(0, 14 * k), center + new Vec2(-7 * k, 1 * k),
                };
                c.FillPolygon(Shape(1.15f), rim); c.FillPolygon(Shape(1f), face);
                break;
            }
            case ShieldShape.Tower:
                c.FillRect(center.X - 8, center.Y - 20, 16, 38, rim);
                c.FillRect(center.X - 6.5f, center.Y - 18.5f, 13, 35, face);
                break;
        }
    }

    public static void DrawProjectile(ICanvas c, Vec2 pos, float angle, WeaponShape kind, float alpha)
    {
        var d = Vec2.Polar(angle, 1);
        float len = kind == WeaponShape.Bow ? 22 : 13;
        c.Line(pos - d * len, pos, Halo.WithAlpha(alpha * 0.8f), 3.6f);
        c.Line(pos - d * len, pos, (kind == WeaponShape.Bow ? Wood : DarkSteel).WithAlpha(alpha), 1.6f);
        var n = new Vec2(-d.Y, d.X);
        c.FillPolygon(new[] { pos + d * 6, pos + n * 3 - d * 1, pos - n * 3 - d * 1 }, DarkSteel.WithAlpha(alpha));
        // fletching sweeps backward from the shaft
        c.Line(pos - d * (len - 5), pos - d * (len + 1) + n * 3f, new Rgba(220, 60, 60, (byte)(255 * alpha)), 1.4f);
        c.Line(pos - d * (len - 5), pos - d * (len + 1) - n * 3f, new Rgba(220, 60, 60, (byte)(255 * alpha)), 1.4f);
    }

    private static void DrawPickup(ICanvas c, Pickup p)
    {
        float a = MathUtil.Clamp01(p.Life / 2f);
        var wood = new Rgba(150, 100, 50).WithAlpha(a);
        var dark = new Rgba(90, 60, 30).WithAlpha(a);
        c.FillRect(p.Pos.X - 9, p.Pos.Y - 7, 18, 14, new Rgba(255, 255, 255, (byte)(150 * a)));
        c.FillRect(p.Pos.X - 8, p.Pos.Y - 6, 16, 12, wood);
        c.Line(p.Pos + new Vec2(-8, -6), p.Pos + new Vec2(8, 6), dark, 1.5f);
        c.Line(p.Pos + new Vec2(-8, 6), p.Pos + new Vec2(8, -6), dark, 1.5f);
        c.Text(p.Loadout.Describe, p.Pos + new Vec2(0, -20), 7.5f, new Rgba(90, 60, 30).WithAlpha(a), true);
    }

    private static void DrawStuck(ICanvas c, StuckProjectile s)
    {
        // Draw it half buried: the tip sits below ground level, so shift it back.
        var d = Vec2.Polar(s.Angle, 1);
        DrawProjectile(c, s.Pos + d * 3, s.Angle, s.Kind, MathUtil.Clamp01(s.Life));
    }

    // ---------------------------------------------------------------- HUD

    private static void DrawHud(Game g, ICanvas c, Fighter f)
    {
        float top = g.Ground - f.Y - 112;
        // Stack labels when fighters stand close together so they don't overlap.
        int idx = g.Fighters.IndexOf(f);
        for (int i = 0; i < idx; i++)
            if (g.Fighters[i].Alive && Math.Abs(g.Fighters[i].X - f.X) < 80) top -= 30;
        float x = f.X;
        bool king = g.Mode != GameMode.Teams && f.Streak >= 1 && f.Streak == g.Fighters.Max(o => o.Streak);
        string label = f.Streak >= 2 ? $"{f.Name}  x{f.Streak}" : f.Name;
        c.Text(label, new Vec2(x, top), 9.5f, f.Color, true);
        c.Text(f.Loadout.Describe, new Vec2(x, top + 11), 7.5f, new Rgba(70, 70, 80), true);
        if (king)
        {
            var b = new Vec2(x, top - 4);
            c.FillPolygon(new[] { b + new Vec2(-7, 0), b + new Vec2(-7, -7), b + new Vec2(-3.5f, -3.5f), b + new Vec2(0, -9), b + new Vec2(3.5f, -3.5f), b + new Vec2(7, -7), b + new Vec2(7, 0) }, new Rgba(240, 190, 20));
        }
        float bw = 36, by = top + 22;
        c.FillRect(x - bw / 2 - 1, by - 1, bw + 2, 6, new Rgba(255, 255, 255, 170));
        c.FillRect(x - bw / 2, by, bw, 4, new Rgba(60, 60, 60, 200));
        float frac = MathUtil.Clamp01(f.Hp / Fighter.MaxHp);
        var hpCol = frac > 0.5f ? new Rgba(60, 190, 70) : frac > 0.25f ? new Rgba(230, 180, 30) : new Rgba(220, 50, 40);
        c.FillRect(x - bw / 2, by, bw * frac, 4, hpCol);
        if (f.Weapon.Ranged && !f.Loaded)
            c.FillRect(x - bw / 2, by + 5, bw * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime)), 1.5f, new Rgba(90, 90, 200, 200));
    }

    private static void DrawScoreboard(Game g, ICanvas c)
    {
        var parts = g.Mode == GameMode.Teams
            ? new[] { $"Red team {g.TeamKOs[0]}", $"Blue team {g.TeamKOs[1]}" }
            : g.Fighters.Select(f => $"{f.Name} {f.Record.Wins}");
        c.Text(string.Join("   ", parts), new Vec2(8, 6), 8.5f, new Rgba(60, 60, 70, 220), false);
    }
}
