namespace StickmanBattles.Core;

/// <summary>Draws the game with procedural stickman poses.</summary>
public static class Painter
{
    private static readonly Rgba Halo = new(255, 255, 255, 150);
    private static readonly Rgba Steel = new(185, 192, 205);
    private static readonly Rgba DarkSteel = new(80, 85, 98);
    private static readonly Rgba Wood = new(125, 80, 40);
    private static readonly Rgba StringCol = new(235, 235, 225);
    private static readonly Rgba Ink = new(60, 60, 70);
    private static readonly Rgba Gold = new(240, 190, 20);

    public static void Draw(Game g, ICanvas c, bool hud = true)
    {
        foreach (var p in g.Platforms) if (p.Drawn) DrawPlatform(g, c, p);

        foreach (var f in g.Fighters)
        {
            if (f.State == FState.Entering && (f.X < -20 || f.X > g.Width + 20)) continue;
            float a = FighterAlpha(f);
            float x = f.Ragdoll != null ? f.Ragdoll.Center.X : f.X;
            float floor = g.Ground - g.SupportAt(x, f.Ragdoll != null ? g.Ground - f.Ragdoll.Center.Y : f.Y);
            var shadow = g.Mode == GameMode.Teams && g.Tournament == null && !f.IsBoss
                ? (f.Team == 0 ? new Rgba(220, 40, 40, (byte)(110 * a)) : new Rgba(40, 90, 230, (byte)(110 * a)))
                : new Rgba(0, 0, 0, (byte)(60 * a));
            float lift = Math.Max(0, (g.Ground - floor) - (g.Ground - (g.Ground - f.Y))) ;
            float shrink = f.Airborne ? Math.Max(0.4f, 1 - (f.Y - g.SupportAt(f.X, f.Y)) / 200) : 1;
            _ = lift;
            c.FillEllipse(new Vec2(x, floor + 1), (g.Mode == GameMode.Teams ? 15 : 13) * f.Size * shrink, 2.8f * f.Size * shrink, shadow);
        }

        foreach (var s in g.Stuck) DrawStuck(c, s);
        foreach (var pk in g.Pickups) DrawPickup(c, pk);
        foreach (var s in g.Strikes) if (!s.Fired) DrawStrike(g, c, s);
        foreach (var a in g.Animals) DrawAnimal(g, c, a);
        foreach (var f in g.Fighters) if (!f.Alive) DrawFighter(g, c, f);
        foreach (var f in g.Fighters) if (f.Alive) DrawFighter(g, c, f);
        foreach (var p in g.Projectiles) DrawProjectile(c, p, g.Time);
        foreach (var s in g.Strikes) if (s.Fired) DrawStrike(g, c, s);

        foreach (var p in g.Particles)
            c.FillCircle(p.Pos, p.Size, p.Color.WithAlpha(MathUtil.Clamp01(p.Life / p.MaxLife * 1.5f)));

        if (hud) foreach (var f in g.Fighters) if (f.Alive && f.State != FState.Waiting) DrawHud(g, c, f);

        foreach (var t in g.Texts)
        {
            float a = MathUtil.Clamp01(t.Life / t.MaxLife * 2f);
            float pop = 1 + 0.4f * MathUtil.Clamp01((t.Life - t.MaxLife + 0.12f) / 0.12f);
            c.Text(t.Text, t.Pos, t.Size * pop, t.Color.WithAlpha(a), true);
        }

        if (hud)
        {
            if (g.Tournament != null) DrawBracket(g, c, g.Tournament);
            else DrawScoreboard(g, c);
            if (g.SuddenDeathOn) c.Text("SUDDEN DEATH", new Vec2(g.Width / 2, 10), 9, new Rgba(200, 30, 30, (byte)(170 + 80 * MathF.Sin(g.Time * 6))), true);
        }
        if (g.Settings.ShowLeaderboard) DrawLeaderboard(g, c);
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
        if (w.Magic) { idleA = 0.7f; idleW = -1.3f; }
        else if (w.Thrown) { idleA = 0.9f; idleW = -0.6f; }
        else if (w.Ranged) { idleA = 0.9f; idleW = 0.55f; }
        else if (w.Thrust) { idleA = 0.35f; idleW = -0.15f; }
        else if (w.Shape is WeaponShape.Whip or WeaponShape.Flail) { idleA = 0.7f; idleW = -0.5f; }
        else { idleA = 0.6f; idleW = -1.0f; }
        p.ArmFront = idleA; p.WeaponAng = idleW;
        if (f.Shield != null) p.ArmBack = 0.75f;
        p.Lean = f.State == FState.Idle && Math.Abs(f.WalkVX) > 1 ? 0.12f * Math.Sign(f.WalkVX) * f.Facing : 0.04f;

        // Ranged and thrown weapons are "aimed" during the attack.
        bool shot = w.Ranged && f.Attack is not (AttackKind.Kick or AttackKind.Bash);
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
                if (shot && w.Special == WeaponSpecial.Lightning) { p.ArmFront = MathUtil.Lerp(idleA, -1.5f, e); p.WeaponAng = MathUtil.Lerp(idleW, -1.45f, e); p.ArmBack = -1.4f * e; }
                else if (shot && w.Thrown) { p.ArmFront = MathUtil.Lerp(idleA, -2.4f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.8f, e); p.Lean = -0.15f * e; }
                else if (shot) { p.ArmFront = MathUtil.Lerp(idleA, f.AimAngle, e); p.WeaponAng = MathUtil.Lerp(idleW, f.AimAngle, e); p.Draw = e; }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(idleA, 1.9f, e); p.WeaponAng = -0.1f; p.Lean = -0.1f * e; }
                else { p.ArmFront = MathUtil.Lerp(idleA, -2.3f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.6f, e); p.Lean = -0.12f * e; }
                break;
            }
            case FState.Strike:
            {
                float e = MathUtil.EaseIn(t) * 0.4f + MathUtil.EaseOut(t) * 0.6f;
                if (shot && w.Special == WeaponSpecial.Lightning) { p.ArmFront = -1.5f; p.WeaponAng = -1.45f; p.ArmBack = -1.4f; }
                else if (shot && w.Thrown) { p.ArmFront = 0.3f; p.WeaponAng = 0.4f; p.Lean = 0.2f; }
                else if (shot) { p.ArmFront = f.AimAngle - 0.15f; p.WeaponAng = f.AimAngle - 0.2f; }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(1.9f, -0.1f, e); p.WeaponAng = 0; p.Lean = 0.25f * e; }
                else if (w.Shape == WeaponShape.Whip) { p.ArmFront = MathUtil.Lerp(-2.3f, 0.1f, e); p.WeaponAng = MathUtil.Lerp(-2.6f, 0f, e); p.Lean = 0.2f * e; }
                else { p.ArmFront = MathUtil.Lerp(-2.3f, 0.9f, e); p.WeaponAng = MathUtil.Lerp(-2.6f, 0.7f, e); p.Lean = 0.25f * e; }
                break;
            }
            case FState.Recover:
            {
                float e = MathUtil.EaseOut(t);
                if (shot && (w.Thrown || w.Magic)) { p.ArmFront = MathUtil.Lerp(0.3f, idleA, e); p.WeaponAng = MathUtil.Lerp(0.4f, idleW, e); }
                else if (shot) { p.ArmFront = MathUtil.Lerp(f.AimAngle, idleA, e); p.WeaponAng = MathUtil.Lerp(f.AimAngle, idleW, e); }
                else if (w.Thrust) { p.ArmFront = MathUtil.Lerp(-0.1f, idleA, e); p.WeaponAng = MathUtil.Lerp(0, idleW, e); p.Lean = 0.25f * (1 - e); }
                else { p.ArmFront = MathUtil.Lerp(0.9f, idleA, e); p.WeaponAng = MathUtil.Lerp(0.7f, idleW, e); p.Lean = 0.25f * (1 - e); }
                break;
            }
            case FState.Block:
                p.ArmFront = -0.35f; p.WeaponAng = w.Ranged ? -1.2f : -1.55f; p.Crouch = 0.25f; p.Lean = -0.05f;
                if (f.Shield != null) { p.ArmBack = -0.05f; p.ArmFront = 0.5f; p.WeaponAng = -0.9f; }
                break;
            case FState.Dodge when f.Rolling:
                p.Crouch = 0.7f; p.ArmFront = 0.4f; p.WeaponAng = 0.2f;
                p.BodyRot = f.DodgeDir * f.Facing * MathF.Tau * MathUtil.EaseOut(t);
                break;
            case FState.Dodge:
                // quick hop back: lean away, knees up a little
                p.Lean = -0.25f; p.Crouch = 0.2f; p.Tuck = 0.35f * MathF.Sin(MathF.PI * t);
                p.ArmFront = 0.1f; p.WeaponAng = -0.9f;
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
        if (f.Airborne && f.State is not (FState.Thrown or FState.Leap or FState.Dead or FState.Grabbed))
        {
            p.Tuck = Math.Max(p.Tuck, f.VY > 0 ? 0.55f : 0.3f);
            if (f.State == FState.Idle) { p.ArmBack = -1.0f; p.ArmFront = Math.Min(p.ArmFront, -0.3f); }
        }
        return p;
    }

    /// <summary>Where every joint of a fighter is right now (screen coordinates).</summary>
    public static Skeleton ComputeSkeleton(Game g, Fighter f)
    {
        var p = ComputePose(g, f);
        float k = f.Size;
        int dir = f.Facing;
        float gy = g.Ground - f.Y;
        Vec2 F(float angle, float len) => new(MathF.Cos(angle) * len * k * dir, MathF.Sin(angle) * len * k);

        var hip = new Vec2(f.X, gy - (30 - 9 * p.Crouch) * k);
        var neck = hip + new Vec2(MathF.Sin(p.Lean) * 26 * k * dir, -MathF.Cos(p.Lean) * 26 * k);
        var head = neck + new Vec2(MathF.Sin(p.Lean) * 9 * k * dir, -MathF.Cos(p.Lean) * 9 * k);
        var shoulder = neck + (hip - neck).Normalized * 4 * k;

        // legs: IK toward foot targets on the ground
        bool moving = Math.Abs(f.WalkVX) > 1 && !f.Airborne;
        float swing = moving ? MathF.Sin(f.WalkPhase) : 0;
        float stance = (7 + 4 * p.Crouch) * k;
        var footF = new Vec2(hip.X + dir * (stance + swing * 9 * k), gy - (moving ? Math.Max(0, MathF.Sin(f.WalkPhase)) * 4 * k : 0));
        var footB = new Vec2(hip.X - dir * (stance + swing * 9 * k) * 0.9f, gy - (moving ? Math.Max(0, -MathF.Sin(f.WalkPhase)) * 4 * k : 0));
        if (p.Tuck > 0)
        {
            footF = Vec2.Lerp(footF, hip + new Vec2(dir * 10 * k, 14 * k), p.Tuck);
            footB = Vec2.Lerp(footB, hip + new Vec2(-dir * 6 * k, 16 * k), p.Tuck);
        }
        if (p.Kick > 0) footF = Vec2.Lerp(footF, hip + new Vec2(dir * 29 * k, -2 * k), p.Kick);
        var kneeF = Knee(hip, footF, dir, 15 * k);
        var kneeB = Knee(hip, footB, dir, 15 * k);

        var elbowF = shoulder + F(p.ArmFront + 0.35f, 11);
        var handF = elbowF + F(p.ArmFront - 0.35f, 11);
        var wdir = new Vec2(MathF.Cos(p.WeaponAng) * dir, MathF.Sin(p.WeaponAng));

        Vec2 elbowB, handB;
        var w = f.Weapon;
        if (w.TwoHanded && f.State != FState.Stunned && f.State != FState.Dead)
        {
            handB = w.Shape == WeaponShape.Spear ? handF - wdir * 11 * k
                : w.Magic ? handF - wdir * 9 * k
                : handF + wdir * (w.Ranged ? 9 : 6) * k;
            if (w.Shape == WeaponShape.Bow) handB = handF - wdir * (5 + 10 * p.Draw) * k;
            elbowB = Vec2.Lerp(shoulder, handB, 0.5f) + new Vec2(0, 4 * k);
        }
        else
        {
            elbowB = shoulder + F(p.ArmBack + 0.35f, 11);
            handB = elbowB + F(p.ArmBack - 0.35f, 11);
        }

        var s = new Skeleton
        {
            Head = head, Neck = neck, Shoulder = shoulder, Hip = hip, KneeF = kneeF, FootF = footF, KneeB = kneeB, FootB = footB,
            ElbowF = elbowF, HandF = handF, ElbowB = elbowB, HandB = handB, WeaponDir = wdir, BodyRot = p.BodyRot, Draw = p.Draw,
        };
        if (p.BodyRot != 0)
        {
            // whole-body rotation (rolls and falls)
            var pivot = p.RotAboutFeet ? new Vec2(f.X, gy) : new Vec2(f.X, gy - 22 * k);
            for (int i = 0; i < Skeleton.Count; i++) s[i] = pivot + (s[i] - pivot).Rotate(p.BodyRot);
            s.WeaponDir = wdir.Rotate(p.BodyRot);
        }
        return s;
    }

    public static void DrawFighter(Game g, ICanvas c, Fighter f)
    {
        float alpha = FighterAlpha(f);
        if (alpha <= 0) return;
        var s = f.State == FState.Dead && f.Ragdoll != null ? f.Ragdoll.Pose() : ComputeSkeleton(g, f);
        float k = f.Size;
        int dir = f.Facing;
        var col = f.Color.WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha);

        // local frame of the head: up and forward, so hats tilt with the body
        var up = (s.Head - s.Neck).Normalized;
        if (up.Length < 0.5f) up = new Vec2(0, -1);
        var fwd = new Vec2(-up.Y, up.X) * dir;

        if (f.CapeGear is { } cape) DrawCape(g, c, f, s, cape, fwd, alpha);

        foreach (var (a, b) in Skeleton.Bones) c.Line(s[a], s[b], halo, 6.2f * k);
        c.FillCircle(s.Head, 8.6f * k, halo);
        foreach (var (a, b) in Skeleton.Bones) c.Line(s[a], s[b], col, 3.2f * k);
        c.FillCircle(s.Head, 7 * k, col);
        if (f.ArmorGear is { } armor) DrawArmor(c, s, armor, fwd, k, alpha);
        // eye, so you can tell which way they face
        if (f.State != FState.Dead) c.FillCircle(s.Head + fwd * 3 * k + up * k, 1.3f * k, new Rgba(255, 255, 255, (byte)(230 * alpha)));
        else
        {
            // X eyes
            var e = s.Head + fwd * 3 * k + up * k;
            var dx = (fwd + up) * 1.3f * k; var dy = (fwd - up) * 1.3f * k;
            var ink = new Rgba(255, 255, 255, (byte)(230 * alpha));
            c.Line(e - dx, e + dx, ink, 1); c.Line(e - dy, e + dy, ink, 1);
        }
        if (f.HatGear is { } hat) DrawHat(c, s.Head, up, fwd, hat, k, alpha, f.Color);
        if (f.IsBoss && f.HatGear == null) DrawHat(c, s.Head, up, fwd, GearCatalog.Get("skull")!, k, alpha, f.Color);

        if (f.InspiredUntil > g.Time && f.Alive)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 8);
            c.FillEllipse(new Vec2(f.X, g.Ground - f.FloorY), (16 + 3 * pulse) * k, 4 * k, new Rgba(255, 200, 40, (byte)(120 * alpha)));
        }
        DrawWeapon(c, f, s.HandF, s.WeaponDir, s.Draw, alpha, k, g.Time);
        if (f.State == FState.Windup && f.Attack == AttackKind.Heavy)
        {
            // charging glow
            float pulse = 0.5f + 0.5f * MathF.Sin(f.StateTime * 30);
            c.FillCircle(s.HandF, (6 + 4 * pulse) * k, new Rgba(255, 200, 40, (byte)(90 * alpha)));
        }
        if (f.Shield != null) DrawShield(c, f.Shield, s.HandB, dir, f.Color, alpha, k);
    }

    private static Vec2 Knee(Vec2 hip, Vec2 foot, int dir, float seg)
    {
        var d = foot - hip;
        float len = Math.Min(d.Length, seg * 2 - 0.01f);
        var n = d.Normalized;
        var mid = hip + n * (len / 2);
        float h = MathF.Sqrt(Math.Max(0, seg * seg - len * len / 4));
        var perp = new Vec2(-n.Y, n.X);
        if (perp.X * dir < 0) perp = perp * -1; // knees bend forward
        return mid + perp * h;
    }

    // ---------------------------------------------------------------- gear

    private static void DrawHat(ICanvas c, Vec2 head, Vec2 up, Vec2 fwd, GearDef g, float k, float alpha, Rgba owner)
    {
        Vec2 P(float x, float y) => head + fwd * (x * k) + up * (y * k);
        var col = g.Color.WithAlpha(alpha);
        var dark = g.Color.Darker(0.7f).WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha * 0.9f);
        Vec2[] Dome(float r, float y0, int n = 7)
        {
            var pts = new Vec2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = MathF.PI * i / n;
                pts[i] = P(MathF.Cos(a) * r, y0 + MathF.Sin(a) * r);
            }
            return pts;
        }
        switch (g.Look)
        {
            case GearLook.Headband:
                c.Line(P(-7, 3), P(7, 3), col, 2.6f * k);
                c.Line(P(-7, 3), P(-13, 0), col, 1.6f * k);
                c.Line(P(-7, 3), P(-12, -3), col, 1.6f * k);
                break;
            case GearLook.Cap:
                c.FillPolygon(Dome(7.6f, 2), halo);
                c.FillPolygon(Dome(7, 2.5f), col);
                c.Line(P(3, 2.6f), P(12, 2), dark, 2.2f * k);
                break;
            case GearLook.Helmet:
            case GearLook.Viking:
                c.FillPolygon(Dome(8.4f, 0.5f), halo);
                c.FillPolygon(Dome(7.8f, 1), col);
                c.Line(P(-7.8f, 1), P(7.8f, 1), dark, 1.6f * k);
                if (g.Look == GearLook.Helmet) c.Line(P(5.5f, 1), P(6, -4), dark, 1.6f * k);
                else
                {
                    var horn = new Rgba(240, 235, 215).WithAlpha(alpha);
                    c.FillPolygon(new[] { P(5, 5), P(8, 6), P(13, 13), P(9, 8) }, horn);
                    c.FillPolygon(new[] { P(-5, 5), P(-8, 6), P(-13, 13), P(-9, 8) }, horn);
                }
                break;
            case GearLook.Wizard:
                c.FillPolygon(new[] { P(-10, 3), P(10, 3), P(-4, 22) }, halo);
                c.FillPolygon(new[] { P(-9, 3.5f), P(9, 3.5f), P(-4, 21) }, col);
                c.FillCircle(P(1, 9), 1.4f * k, Gold.WithAlpha(alpha));
                break;
            case GearLook.TopHat:
                c.Line(P(-9, 4), P(9, 4), halo, 4 * k);
                c.FillPolygon(new[] { P(-5.5f, 4), P(5.5f, 4), P(5.5f, 17), P(-5.5f, 17) }, col);
                c.Line(P(-9, 4), P(9, 4), col, 2.2f * k);
                c.Line(P(-5.5f, 6.5f), P(5.5f, 6.5f), new Rgba(180, 30, 30).WithAlpha(alpha), 1.8f * k);
                break;
            case GearLook.Pirate:
                c.FillPolygon(new[] { P(-11, 3), P(11, 3), P(6, 10), P(0, 12), P(-6, 10) }, col);
                c.FillCircle(P(0, 7), 1.6f * k, new Rgba(240, 240, 240).WithAlpha(alpha));
                break;
            case GearLook.Party:
                c.FillPolygon(new[] { P(-6, 4), P(6, 4), P(0, 18) }, col);
                c.Line(P(-3, 9), P(3, 9), new Rgba(250, 230, 80).WithAlpha(alpha), 1.4f * k);
                c.FillCircle(P(0, 18.5f), 1.8f * k, new Rgba(250, 230, 80).WithAlpha(alpha));
                break;
            case GearLook.Crown:
                c.FillPolygon(new[] { P(-6.5f, 4), P(-7, 11), P(-3.5f, 7.5f), P(0, 12), P(3.5f, 7.5f), P(7, 11), P(6.5f, 4) }, col);
                c.FillCircle(P(0, 6), 1.2f * k, new Rgba(200, 30, 40).WithAlpha(alpha));
                break;
            case GearLook.HornedSkull:
            {
                var bone = col;
                c.FillPolygon(Dome(8.2f, 0), bone);
                c.FillCircle(P(3.5f, 2), 1.5f * k, new Rgba(30, 30, 30).WithAlpha(alpha));
                c.FillPolygon(new[] { P(4, 6), P(7, 6), P(11, 14), P(7, 11) }, bone);
                c.FillPolygon(new[] { P(-4, 6), P(-7, 6), P(-11, 14), P(-7, 11) }, bone);
                break;
            }
        }
    }

    private static void DrawArmor(ICanvas c, Skeleton s, GearDef g, Vec2 fwd, float k, float alpha)
    {
        var along = (s.Hip - s.Shoulder);
        var n = along.Normalized;
        var side = new Vec2(-n.Y, n.X);
        float w0 = 5.2f * k, w1 = 4.4f * k;
        var top = s.Shoulder - n * 1.5f * k;
        var bottom = s.Hip - n * 2 * k;
        var body = new[] { top + side * w0, top - side * w0, bottom - side * w1, bottom + side * w1 };
        var col = g.Color.WithAlpha(alpha);
        c.FillPolygon(body, col);
        switch (g.Look)
        {
            case GearLook.Leather:
                c.Line(Vec2.Lerp(top, bottom, 0.6f) + side * w1, Vec2.Lerp(top, bottom, 0.6f) - side * w1, g.Color.Darker(0.6f).WithAlpha(alpha), 1.4f * k);
                break;
            case GearLook.Chainmail:
                for (int i = 1; i < 5; i++)
                {
                    var m = Vec2.Lerp(top, bottom, i / 5f);
                    c.Line(m + side * w1 * 0.8f, m - side * w1 * 0.8f, g.Color.Darker(0.7f).WithAlpha(alpha * 0.8f), 0.8f * k);
                }
                break;
            case GearLook.Plate:
            case GearLook.GoldArmor:
                c.Line(top + fwd * 2 * k + n * 2 * k, Vec2.Lerp(top, bottom, 0.7f) + fwd * 2 * k, new Rgba(255, 255, 255, (byte)(170 * alpha)), 1.2f * k);
                c.Line(Vec2.Lerp(top, bottom, 0.8f) + side * w1, Vec2.Lerp(top, bottom, 0.8f) - side * w1, g.Color.Darker(0.65f).WithAlpha(alpha), 1.2f * k);
                break;
        }
    }

    private static void DrawCape(Game g, ICanvas c, Fighter f, Skeleton s, GearDef cape, Vec2 fwd, float alpha)
    {
        float k = f.Size;
        float speed = Math.Abs(f.WalkVX) + Math.Abs(f.KX) * 0.5f + (f.Airborne ? 120 : 0);
        float flutter = MathF.Sin(g.Time * 9 + f.X * 0.05f) * (2 + speed * 0.02f) * k;
        var back = fwd * -1;
        var down = (s.Hip - s.Neck).Normalized;
        float spread = (10 + Math.Min(18, speed * 0.12f)) * k;
        var a = s.Neck + back * 1.5f * k;
        var b = s.Neck + fwd * 1.5f * k;
        var tip1 = s.Hip + down * 8 * k + back * spread + new Vec2(0, flutter);
        var tip2 = s.Hip + down * 6 * k + back * (spread * 0.4f) + new Vec2(0, -flutter * 0.5f);
        var col = cape.Look == GearLook.RoyalCape ? cape.Color : f.Color.Darker(0.7f);
        c.FillPolygon(new[] { b, a, tip1, tip2 }, col.WithAlpha(alpha * 0.95f));
        if (cape.Look == GearLook.RoyalCape) c.Line(tip1, tip2, Gold.WithAlpha(alpha), 1.6f * k);
    }

    // ---------------------------------------------------------------- weapons

    private static void DrawWeapon(ICanvas c, Fighter f, Vec2 hand, Vec2 unit, float draw, float alpha, float k, float time)
    {
        var wd = unit.Normalized * k;
        var edge = new Vec2(-wd.Y, wd.X);
        if (edge.X * f.Facing < 0 && wd.Y < 0) edge = edge * -1;
        Rgba S(Rgba x) => x.WithAlpha(alpha);
        void L(Vec2 a, Vec2 b, Rgba col, float w) { c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), (w + 2.4f) * k); c.Line(a, b, S(col), w * k); }
        float t = f.StateDur > 0 ? MathUtil.Clamp01(f.StateTime / f.StateDur) : 0;
        float baseAng = MathF.Atan2(unit.Y, unit.X);

        switch (f.Weapon.Shape)
        {
            case WeaponShape.Dagger:
                L(hand - wd * 3, hand + wd * 15, Steel, 2.4f);
                c.Line(hand + wd * 2 + edge * 3, hand + wd * 2 - edge * 3, S(DarkSteel), 2 * k);
                break;
            case WeaponShape.Sword:
                L(hand - wd * 4, hand + wd * 27, Steel, 3f);
                c.Line(hand - wd * 4, hand + wd * 2, S(Wood), 3 * k);
                c.Line(hand + wd * 3 + edge * 5, hand + wd * 3 - edge * 5, S(DarkSteel), 2.2f * k);
                break;
            case WeaponShape.Longsword:
                L(hand - wd * 8, hand + wd * 37, Steel, 3.4f);
                c.Line(hand - wd * 8, hand + wd * 2, S(Wood), 3.4f * k);
                c.Line(hand + wd * 3 + edge * 6, hand + wd * 3 - edge * 6, S(DarkSteel), 2.4f * k);
                break;
            case WeaponShape.Mace:
            {
                L(hand - wd * 4, hand + wd * 20, Wood, 2.6f);
                var h = hand + wd * 22;
                for (int i = 0; i < 6; i++) c.Line(h, h + Vec2.Polar(i * MathF.PI / 3 + 0.3f, 7.5f * k), S(DarkSteel), 1.8f * k);
                c.FillCircle(h, 5.5f * k, S(DarkSteel));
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
                c.Line(front, l1, S(DarkSteel), 2.2f * k);
                c.Line(front, l2, S(DarkSteel), 2.2f * k);
                var nock = f.Loaded ? hand + wd * 2 : front - wd * 2;
                c.Line(l1, nock, S(StringCol), 1);
                c.Line(l2, nock, S(StringCol), 1);
                if (f.Loaded) c.Line(nock, front + wd * 7, S(DarkSteel), 1.8f * k);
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
                if (f.Loaded) c.Line(nock, nock + wd * 24, S(Wood), 1.6f * k);
                break;
            }
            case WeaponShape.Whip:
            {
                L(hand - wd * 3, hand + wd * 9, Wood, 2.6f);
                // How far the lash is stretched out: limp at rest, snapping straight on the strike.
                float ext = f.State switch
                {
                    FState.Strike => MathUtil.EaseOut(t),
                    FState.Recover when !f.IsKick && f.Attack != AttackKind.Bash => 1 - MathUtil.EaseOut(t),
                    _ => 0,
                };
                float length = MathUtil.Lerp(30, 100, ext) * k;
                int n = 9;
                var pt = hand + wd * 9;
                float droop = 1 - ext;
                var lash = new Rgba(80, 50, 25);
                for (int i = 0; i < n; i++)
                {
                    float u = (i + 1f) / n;
                    float ang = MathUtil.Lerp(baseAng, MathF.PI / 2 + f.Facing * -0.4f, droop * u) + MathF.Sin(time * 5 + i) * 0.15f * droop;
                    var next = pt + Vec2.Polar(ang, length / n);
                    c.Line(pt, next, Halo.WithAlpha(alpha * 0.6f), (3.4f - 1.6f * u) * k);
                    c.Line(pt, next, S(lash), (1.8f - 0.9f * u) * k);
                    pt = next;
                }
                break;
            }
            case WeaponShape.Flail:
            {
                L(hand - wd * 3, hand + wd * 14, Wood, 2.6f);
                var pivot = hand + wd * 14;
                float ballAng = f.State switch
                {
                    FState.Windup when f.Attack is AttackKind.Normal or AttackKind.Heavy or AttackKind.Quick or AttackKind.Leap => time * 16 * f.Facing,
                    FState.Strike => baseAng,
                    FState.Recover => MathUtil.Lerp(baseAng, MathF.PI / 2, MathUtil.EaseOut(t)),
                    _ => MathF.PI / 2 + MathF.Sin(time * 3 + f.X * 0.01f) * 0.35f,
                };
                var ball = pivot + Vec2.Polar(ballAng, 14 * k);
                for (int i = 1; i <= 3; i++) c.FillCircle(Vec2.Lerp(pivot, ball, i / 4f), 1.2f * k, S(DarkSteel));
                for (int i = 0; i < 6; i++) c.Line(ball, ball + Vec2.Polar(i * MathF.PI / 3 + time, 7 * k), S(DarkSteel), 1.6f * k);
                c.FillCircle(ball, 5 * k, S(DarkSteel));
                break;
            }
            case WeaponShape.ThrowingAxe:
                if (f.Loaded) DrawHandAxe(c, hand, wd, edge, alpha, k);
                break;
            case WeaponShape.Bomb:
                if (f.Loaded) DrawBomb(c, hand + wd * 4, alpha, k, time, false);
                break;
            case WeaponShape.FireStaff:
            case WeaponShape.LightningStaff:
            {
                bool fire = f.Weapon.Shape == WeaponShape.FireStaff;
                L(hand - wd * 14, hand + wd * 30, fire ? Wood : new Rgba(70, 75, 95), 2.6f);
                var top = hand + wd * 33;
                float flicker = 0.5f + 0.5f * MathF.Sin(time * 17 + f.X);
                float charge = f.Loaded ? 1 : 0.35f + 0.65f * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime));
                if (!fire)
                {
                    c.Line(hand + wd * 29, top + wd * 4 + edge * 5, S(Steel), 1.4f * k);
                    c.Line(hand + wd * 29, top + wd * 4 - edge * 5, S(Steel), 1.4f * k);
                }
                var glow = fire ? new Rgba(255, 140, 30) : new Rgba(120, 180, 255);
                var core = fire ? new Rgba(255, 225, 100) : new Rgba(230, 245, 255);
                c.FillCircle(top, (6 + 2 * flicker) * k * charge, glow.WithAlpha(alpha * 0.35f * charge));
                c.FillCircle(top, 3.2f * k, core.WithAlpha(alpha * (0.4f + 0.6f * charge)));
                break;
            }
        }
    }

    private static void DrawHandAxe(ICanvas c, Vec2 hand, Vec2 wd, Vec2 edge, float alpha, float k)
    {
        c.Line(hand - wd * 3, hand + wd * 14, Halo.WithAlpha(alpha * 0.8f), 4.4f * k);
        c.Line(hand - wd * 3, hand + wd * 14, Wood.WithAlpha(alpha), 2.2f * k);
        var h = hand + wd * 12;
        c.FillPolygon(new[] { h - wd * 3, h + edge * 6 - wd * 5, h + edge * 7 + wd * 3, h + wd * 2 }, Steel.WithAlpha(alpha));
    }

    private static void DrawBomb(ICanvas c, Vec2 at, float alpha, float k, float time, bool flashing)
    {
        c.FillCircle(at, 7 * k, Halo.WithAlpha(alpha * 0.8f));
        c.FillCircle(at, 5.6f * k, (flashing ? new Rgba(200, 40, 30) : new Rgba(35, 35, 42)).WithAlpha(alpha));
        c.FillCircle(at + new Vec2(-1.8f, -1.8f) * k, 1.4f * k, new Rgba(255, 255, 255, (byte)(140 * alpha)));
        var fuse = at + new Vec2(2.5f, -6.5f) * k;
        c.Line(at + new Vec2(1.5f, -5) * k, fuse, new Rgba(150, 120, 80).WithAlpha(alpha), 1.2f * k);
        float sp = 0.5f + 0.5f * MathF.Sin(time * 40);
        c.FillCircle(fuse, (1.5f + sp) * k, new Rgba(255, 200, 60, (byte)(220 * alpha)));
    }

    private static void DrawShield(ICanvas c, ShieldDef s, Vec2 hand, int dir, Rgba owner, float alpha, float k)
    {
        var center = hand + new Vec2(dir * 3 * k, 0);
        var face = owner.Darker(0.75f).WithAlpha(alpha);
        var rim = new Rgba(200, 200, 210).WithAlpha(alpha);
        switch (s.Shape)
        {
            case ShieldShape.Buckler:
                c.FillCircle(center, 7.5f * k, rim); c.FillCircle(center, 6 * k, face); c.FillCircle(center, 1.8f * k, rim);
                break;
            case ShieldShape.Round:
                c.FillCircle(center, 11 * k, rim); c.FillCircle(center, 9.5f * k, face); c.FillCircle(center, 2.2f * k, rim);
                break;
            case ShieldShape.Kite:
            {
                Vec2[] Shape(float m) => new[]
                {
                    center + new Vec2(-7 * m, -10 * m), center + new Vec2(7 * m, -10 * m),
                    center + new Vec2(7 * m, 1 * m), center + new Vec2(0, 14 * m), center + new Vec2(-7 * m, 1 * m),
                };
                c.FillPolygon(Shape(1.15f * k), rim); c.FillPolygon(Shape(k), face);
                break;
            }
            case ShieldShape.Tower:
                c.FillRect(center.X - 8 * k, center.Y - 20 * k, 16 * k, 38 * k, rim);
                c.FillRect(center.X - 6.5f * k, center.Y - 18.5f * k, 13 * k, 35 * k, face);
                break;
        }
    }

    // ---------------------------------------------------------------- projectiles, strikes, terrain

    public static void DrawProjectile(ICanvas c, Projectile p, float time)
    {
        switch (p.Kind)
        {
            case WeaponShape.ThrowingAxe:
            {
                var wd = Vec2.Polar(p.Spin, 1);
                var edge = new Vec2(-wd.Y, wd.X);
                DrawHandAxe(c, p.Pos - wd * 6, wd, edge, 1, 1);
                break;
            }
            case WeaponShape.Bomb:
                DrawBomb(c, p.Pos, 1, 1, time, p.Fuse >= 0 && p.Fuse < 0.3f && MathF.Sin(time * 50) > 0);
                break;
            case WeaponShape.FireStaff:
            {
                var back = p.Vel.Normalized * -1;
                c.FillCircle(p.Pos + back * 10, 2.5f, new Rgba(220, 60, 20, 150));
                c.FillCircle(p.Pos + back * 5, 4, new Rgba(250, 130, 20, 190));
                c.FillCircle(p.Pos, 6.5f, new Rgba(255, 150, 30, 120));
                c.FillCircle(p.Pos, 4, new Rgba(255, 225, 110, 240));
                break;
            }
            default:
                DrawArrow(c, p.Pos, MathF.Atan2(p.Vel.Y, p.Vel.X), p.Kind, 1f);
                break;
        }
    }

    public static void DrawArrow(ICanvas c, Vec2 pos, float angle, WeaponShape kind, float alpha)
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

    private static void DrawStuck(ICanvas c, StuckProjectile s)
    {
        float a = MathUtil.Clamp01(s.Life);
        var d = Vec2.Polar(s.Angle, 1);
        if (s.Kind == WeaponShape.ThrowingAxe)
        {
            // Blade buried in the floor, handle sticking up.
            var wd = new Vec2(-d.X * 0.4f, -1).Normalized;
            DrawHandAxe(c, s.Pos - wd * 10, wd, new Vec2(-wd.Y, wd.X), a, 1);
            return;
        }
        // Draw it half buried: the tip sits below ground level, so shift it back.
        DrawArrow(c, s.Pos + d * 3, s.Angle, s.Kind, a);
    }

    private static void DrawStrike(Game g, ICanvas c, Strike s)
    {
        var floor = new Vec2(s.X, g.Ground - s.FloorY);
        float top = Math.Max(2, floor.Y - 320);
        if (!s.Fired)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 25);
            c.FillEllipse(floor, 15, 3.2f, new Rgba(120, 180, 255, (byte)(70 + 90 * pulse)));
            c.FillEllipse(new Vec2(s.X, top + 6), 24, 7, new Rgba(80, 85, 105, 110));
            c.FillEllipse(new Vec2(s.X + 10, top + 3), 16, 6, new Rgba(80, 85, 105, 90));
            return;
        }
        float a = MathUtil.Clamp01(s.BoltTime / 0.28f);
        var pts = new List<Vec2>();
        int n = 9;
        for (int i = 0; i <= n; i++)
        {
            float y = MathUtil.Lerp(top, floor.Y, i / (float)n);
            float jitter = i == 0 || i == n ? 0 : MathF.Sin(i * 12.9f + s.X * 0.37f + g.Time * 30) * 9;
            pts.Add(new Vec2(s.X + jitter, y));
        }
        for (int i = 0; i < n; i++) c.Line(pts[i], pts[i + 1], new Rgba(150, 200, 255, (byte)(130 * a)), 8);
        for (int i = 0; i < n; i++) c.Line(pts[i], pts[i + 1], new Rgba(255, 255, 255, (byte)(255 * a)), 2.6f);
        c.FillEllipse(floor, 24, 5, new Rgba(200, 225, 255, (byte)(160 * a)));
    }

    private static void DrawPlatform(Game g, ICanvas c, Platform p)
    {
        float y = g.Ground - p.Height;
        c.FillRect(p.Left - 1.5f, y - 1.5f, p.Width + 3, 9, new Rgba(255, 255, 255, 150));
        c.FillRect(p.Left, y, p.Width, 6, new Rgba(125, 98, 70, 225));
        c.Line(new Vec2(p.Left, y + 0.6f), new Vec2(p.Right, y + 0.6f), new Rgba(170, 140, 100, 240), 1.4f);
        // little brackets underneath
        for (float x = p.Left + 12; x < p.Right - 6; x += 46)
            c.Line(new Vec2(x, y + 6), new Vec2(x + 5, y + 12), new Rgba(110, 85, 60, 180), 1.6f);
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

    // ---------------------------------------------------------------- animals

    private static void DrawAnimal(Game g, ICanvas c, Animal a)
    {
        var foot = new Vec2(a.X, g.Ground - a.Y);
        int d = a.Facing;
        var halo = Halo;
        switch (a.Kind)
        {
            case AnimalKind.Dog:
            {
                var col = a.Color;
                bool run = Math.Abs(a.VX) > 5 || a.Airborne;
                float ph = a.Phase;
                bool bite = a.State == AnimalState.Bite;
                var back = foot + new Vec2(-d * 10, -15);
                var front = foot + new Vec2(d * 9, -16 - (bite ? 1 : 0));
                if (a.State == AnimalState.Hurt) { back += new Vec2(0, 2); }
                var neck = front + new Vec2(d * 3, -4);
                var head = neck + new Vec2(d * 5, bite ? 1 : -3);
                Vec2 Leg(Vec2 hip, float phase) => run
                    ? hip + new Vec2(MathF.Sin(phase) * 6 * d, 14 - Math.Max(0, MathF.Cos(phase)) * 3)
                    : hip + new Vec2(0, 15);
                var legs = new[] { (back, Leg(back, ph)), (back, Leg(back, ph + 2.6f)), (front, Leg(front, ph + 1.3f)), (front, Leg(front, ph + 3.9f)) };
                var tailTip = back + new Vec2(-d * 7, -6 + MathF.Sin(g.Time * (run ? 18 : 8)) * 2);
                foreach (var (p0, p1) in legs) c.Line(p0, p1, halo, 4.4f);
                c.Line(back, front, halo, 6.5f); c.Line(front, neck, halo, 5);
                c.Line(back, tailTip, halo, 3.6f);
                c.FillCircle(head, 6.2f, halo);
                foreach (var (p0, p1) in legs) c.Line(p0, p1, col.Darker(0.85f), 2.2f);
                c.Line(back, front, col, 4.6f);
                c.Line(front, neck, col, 3.4f);
                c.Line(back, tailTip, col, 1.8f);
                c.FillCircle(head, 4.6f, col);
                c.FillPolygon(new[] { head + new Vec2(d * 2, -1), head + new Vec2(d * 9, bite ? 1 : 0.5f), head + new Vec2(d * 8, 3.5f), head + new Vec2(d * 2, 3) }, col);
                c.FillPolygon(new[] { head + new Vec2(-d * 1, -3), head + new Vec2(-d * 4, -8), head + new Vec2(-d * 4, -2) }, col.Darker(0.7f));
                c.FillCircle(head + new Vec2(d * 1.5f, -1), 0.9f, new Rgba(20, 20, 20));
                c.FillCircle(head + new Vec2(d * 8.8f, 0.8f), 1.1f, new Rgba(20, 20, 20));
                if (bite && a.StateTime < 0.25f) c.Line(head + new Vec2(d * 3, 3), head + new Vec2(d * 8, 4.5f), new Rgba(250, 250, 250), 1);
                if (a.Owner != null) c.Line(neck + new Vec2(-d * 1, -2), neck + new Vec2(d * 1, 2.5f), a.Owner.Color, 2.2f); // collar
                break;
            }
            case AnimalKind.Rabbit:
            {
                var col = a.Color;
                var body = foot + new Vec2(0, -6);
                var head = body + new Vec2(d * 6, -4);
                float earWobble = MathF.Sin(g.Time * 3 + a.X) * 0.5f;
                c.FillEllipse(body, 8.5f, 6.5f, halo);
                c.FillCircle(head, 5, halo);
                c.FillEllipse(body, 7, 5, col);
                c.FillCircle(head, 3.8f, col);
                c.Line(head + new Vec2(-d * 1, -2), head + new Vec2(-d * (3 + earWobble), -11), col, 2.2f);
                c.Line(head + new Vec2(d * 0.5f, -2), head + new Vec2(d * (0.5f + earWobble), -11), col.Darker(0.9f), 2.2f);
                c.FillCircle(body + new Vec2(-d * 7, -1), 2.4f, new Rgba(250, 250, 250));
                c.FillCircle(head + new Vec2(d * 1.6f, -0.8f), 0.9f, new Rgba(20, 20, 20));
                break;
            }
            case AnimalKind.Bird:
            {
                var col = a.Color;
                bool flying = a.State == AnimalState.Fly;
                var body = foot + new Vec2(0, flying ? 0 : -5);
                float peck = !flying && MathF.Sin(a.Phase * 2) > 0.6f ? 1 : 0;
                var head = body + new Vec2(d * 4, -3 + peck * 3);
                c.FillEllipse(body, 5.5f, 3.8f, halo);
                c.FillEllipse(body, 4.2f, 2.8f, col);
                c.FillCircle(head, 2.3f, col);
                c.FillPolygon(new[] { head + new Vec2(d * 1.5f, -0.6f), head + new Vec2(d * 4.5f, 0.3f), head + new Vec2(d * 1.5f, 1) }, new Rgba(240, 170, 40));
                if (flying)
                {
                    float flap = MathF.Sin(a.Phase);
                    c.Line(body, body + new Vec2(-d * 4, -6 * flap - 1), col.Darker(0.8f), 1.8f);
                    c.Line(body, body + new Vec2(d * 1, -7 * flap - 1), col.Darker(0.8f), 1.8f);
                }
                else
                {
                    c.Line(body + new Vec2(-1, 2), foot + new Vec2(-1.5f, 0), new Rgba(200, 140, 40), 0.9f);
                    c.Line(body + new Vec2(1, 2), foot + new Vec2(1.5f, 0), new Rgba(200, 140, 40), 0.9f);
                    c.Line(body + new Vec2(-d * 3, 0), body + new Vec2(-d * 7, -1.5f), col.Darker(0.8f), 1.6f);
                }
                break;
            }
        }
    }

    // ---------------------------------------------------------------- HUD

    private static void DrawHud(Game g, ICanvas c, Fighter f)
    {
        float top = g.Ground - f.Y - f.Height - 32;
        // Stack labels when fighters stand close together so they don't overlap.
        int idx = g.Fighters.IndexOf(f);
        for (int i = 0; i < idx; i++)
        {
            var o = g.Fighters[i];
            if (o.Alive && Math.Abs(o.X - f.X) < 80 && Math.Abs(o.Y - f.Y) < 60) top -= 30;
        }
        top = Math.Max(10, top);
        float x = Math.Clamp(f.X, 30, g.Width - 30);
        bool king = g.Mode == GameMode.Duel && g.Tournament == null && g.CurrentReign?.King == f.Name;
        string label = f.IsBoss ? $"BOSS {f.Shown}" : f.Streak >= 2 ? $"{f.Shown} Lv{f.Level}  x{f.Streak}" : $"{f.Shown} Lv{f.Level}";
        c.Text(label, new Vec2(x, top), 9.5f, f.Color, true);
        c.Text(f.Loadout.Describe, new Vec2(x, top + 11), 7.5f, new Rgba(70, 70, 80), true);
        if (king)
        {
            var b = new Vec2(x, top - 7);
            c.FillPolygon(new[] { b + new Vec2(-7, 0), b + new Vec2(-7, -7), b + new Vec2(-3.5f, -3.5f), b + new Vec2(0, -9), b + new Vec2(3.5f, -3.5f), b + new Vec2(7, -7), b + new Vec2(7, 0) }, Gold);
        }
        float bw = f.IsBoss ? 70 : 36, by = top + 22;
        c.FillRect(x - bw / 2 - 1, by - 1, bw + 2, 6, new Rgba(255, 255, 255, 170));
        c.FillRect(x - bw / 2, by, bw, 4, new Rgba(60, 60, 60, 200));
        float frac = MathUtil.Clamp01(f.Hp / f.MaxHp);
        var hpCol = frac > 0.5f ? new Rgba(60, 190, 70) : frac > 0.25f ? new Rgba(230, 180, 30) : new Rgba(220, 50, 40);
        if (f.OnFire(g.Time)) hpCol = new Rgba(250, 120, 20);
        c.FillRect(x - bw / 2, by, bw * frac, 4, hpCol);
        if (f.Stamina < Fighter.MaxStamina - 1 && !f.IsBoss)
            c.FillRect(x - bw / 2, by + 7, bw * MathUtil.Clamp01(f.Stamina / Fighter.MaxStamina), 1.5f,
                f.Exhausted ? new Rgba(220, 120, 30, 220) : new Rgba(200, 190, 40, 200));
        if (f.Weapon.Ranged && !f.Loaded)
            c.FillRect(x - bw / 2, by + 5, bw * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime)), 1.5f, new Rgba(90, 90, 200, 200));
    }

    private static void DrawScoreboard(Game g, ICanvas c)
    {
        string text;
        if (g.Mode == GameMode.Teams) text = $"Red team {g.TeamKOs[0]}   Blue team {g.TeamKOs[1]}";
        else if (g.Mode == GameMode.Duel && g.CurrentReign is { } r) text = $"King of the hill: {r.KingName} ({r.Survived} beaten)";
        else text = string.Join("   ", g.Fighters.Where(f => !f.IsBoss).Select(f => $"{f.Shown} {f.Record.Wins}"));
        var bet = g.OpenBet;
        if (bet != null) text += $"     Bet: {bet.Amount} on {bet.PickName}";
        float x = g.Settings.ShowLeaderboard && g.Settings.LeaderboardCorner == Corner.TopLeft ? g.Width / 2 - 100 : 8;
        c.Text(text, new Vec2(x, 6), 8.5f, new Rgba(60, 60, 70, 220), false);
    }

    private static void DrawBracket(Game g, ICanvas c, Tournament t)
    {
        var ink = new Rgba(60, 60, 70, 230);
        if (g.Height < 260)
        {
            // Not enough room for the whole bracket: one line.
            var (a, b) = t.Pairing(t.Round, t.Match);
            string s = t.Champion != null
                ? $"Tournament champion: {Shown(g, t.Champion)}"
                : $"Tournament {t.RoundName(t.Round)} ({t.Match + 1}/{t.MatchesIn(t.Round)}): {Shown(g, a)} vs {Shown(g, b)}";
            c.Text(s, new Vec2(8, 6), 8.5f, ink, false);
            return;
        }
        float colW = 74, rowH = 11;
        int rounds = t.RoundCount;
        float width = colW * (rounds + 1);
        float x0 = g.Width / 2 - width / 2, y0 = 8;
        float height = rowH * t.Seeds.Count;
        c.FillRect(x0 - 6, y0 - 4, width + 12, height + 18, new Rgba(255, 255, 255, 170));
        c.Text("TOURNAMENT", new Vec2(g.Width / 2, y0 + 2), 8, new Rgba(200, 140, 0), true);
        y0 += 10;
        for (int r = 0; r <= rounds; r++)
        {
            var list = r < rounds ? t.Entrants(r) : new[] { t.Champion };
            float span = height / list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var id = list[i];
                float y = y0 + span * i + span / 2;
                bool current = r == t.Round && i / 2 == t.Match && t.Champion == null;
                bool lost = r < rounds && id != null && t.Results[r][i / 2] != null && t.Results[r][i / 2] != id;
                var col = id == null ? new Rgba(170, 170, 170) : ColorOf(id);
                if (lost) col = col.WithAlpha(0.35f);
                string name = id == null ? "?" : Shown(g, id);
                if (current) c.FillRect(x0 + colW * r - 2, y - 5, colW - 6, 10, new Rgba(255, 220, 90, 120));
                c.Text(name, new Vec2(x0 + colW * r, y + 3), r == rounds ? 9 : 7.5f, col, false);
            }
        }
    }

    private static string Shown(Game g, string? id) =>
        id == null ? "?" : g.Save.Fighters.TryGetValue(id, out var r) ? r.Shown : id;

    private static Rgba ColorOf(string id)
    {
        foreach (var r in Game.Roster) if (r.Name == id) return r.Color;
        return Ink;
    }

    private static void DrawLeaderboard(Game g, ICanvas c)
    {
        var rows = g.Save.Fighters.Values.OrderByDescending(r => r.Wins).ThenByDescending(r => r.Level).ToList();
        if (g.Height < 240)
        {
            // Short strip: a single line, so it doesn't sit on top of the fighters.
            var parts = rows.Take(5).Select((r, i) => $"{i + 1}. {r.Shown} {r.Wins}").ToList();
            if (g.Settings.ShowReignsOnLeaderboard && g.Save.Reigns.Count > 0)
            {
                var top = g.Save.Reigns.OrderByDescending(r => r.Survived).First();
                parts.Add($"best reign {top.KingName} {top.Survived}");
            }
            parts.Add($"{g.Save.Points} pts");
            string line = string.Join("   ", parts);
            float lx = g.Settings.LeaderboardCorner == Corner.TopLeft ? 8 : Math.Max(8, g.Width - line.Length * 5.2f - 8);
            float ly = g.Settings.ShowHud && g.Settings.LeaderboardCorner == Corner.TopLeft ? 18 : 6;
            c.Text(line, new Vec2(lx, ly), 8, new Rgba(60, 60, 70, 220), false);
            return;
        }
        bool reigns = g.Settings.ShowReignsOnLeaderboard && g.Save.Reigns.Count > 0;
        float rowH = 10.5f;
        int maxRows = (int)Math.Max(2, Math.Min(8, (g.Height - 30) / rowH - (reigns ? 3 : 1)));
        rows = rows.Take(maxRows).ToList();
        float w = 190;
        var extra = new List<(string Text, Rgba Color)>();
        if (reigns)
        {
            var best = g.Save.Reigns.OrderByDescending(r => r.Survived).First();
            if (g.CurrentReign is { } cur) extra.Add(($"King now: {cur.KingName} ({cur.Survived})", ColorOf(cur.King)));
            extra.Add(($"Longest reign: {best.KingName} ({best.Survived})", ColorOf(best.King)));
        }
        float h = 16 + rowH * (rows.Count + extra.Count) + 4;
        float x0 = g.Settings.LeaderboardCorner == Corner.TopLeft ? 6 : g.Width - w - 6;
        float y0 = g.Settings.ShowHud ? 18 : 6;
        c.FillRect(x0, y0, w, h, new Rgba(255, 255, 255, 185));
        c.Text("LEADERBOARD", new Vec2(x0 + 6, y0 + 10), 8, new Rgba(90, 90, 100), false);
        c.Text($"{g.Save.Points} pts", new Vec2(x0 + w - 44, y0 + 10), 8, new Rgba(30, 130, 60), false);
        float y = y0 + 10 + rowH;
        int rank = 1;
        foreach (var r in rows)
        {
            var col = ColorOf(r.Name);
            c.Text($"{rank}. {r.Shown}", new Vec2(x0 + 6, y), 8, col, false);
            c.Text($"Lv{r.Level}  {r.Wins}-{r.Losses}  best x{r.BestStreak}", new Vec2(x0 + 80, y), 7.5f, Ink, false);
            y += rowH;
            rank++;
        }
        foreach (var (text, color) in extra) { c.Text(text, new Vec2(x0 + 6, y), 7.5f, color, false); y += rowH; }
    }
}
