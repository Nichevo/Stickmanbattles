namespace StickmanBattles.Core;

/// <summary>v5 vehicles: tank, biplane, jeep and mech suit.</summary>
public static partial class Painter
{
    private static readonly Rgba TankGreen = new(96, 108, 64);
    private static readonly Rgba TrackDark = new(45, 45, 42);

    private static void DrawTank(Game g, ICanvas c, Fighter f, float alpha)
    {
        float k = f.Size;
        int d = f.Facing;
        bool dead = f.State == FState.Dead;
        var foot = new Vec2(f.X, g.Ground - f.Y);
        Vec2 P(float x, float y) => foot + new Vec2(x * k * d, -y * k);
        bool flash = f.State is FState.Hurt or FState.Stunned && f.StateTime < 0.08f;
        var body = dead ? new Rgba(55, 52, 48) : flash ? new Rgba(200, 200, 190) : f.Color;
        var a = alpha;
        var rich = c.Rich && !g.Settings.ClassicLook;

        if (rich) c.SoftEllipse(foot + new Vec2(0, 1), 36 * k, 4 * k, new Rgba(0, 0, 0, (byte)(100 * a)));
        else c.FillEllipse(foot + new Vec2(0, 1), 34 * k, 3 * k, new Rgba(0, 0, 0, (byte)(60 * a)));

        // tracks and road wheels
        var track = new[] { P(-33, 3), P(33, 3), P(36, 8), P(33, 13), P(-33, 13), P(-36, 8) };
        c.FillPolygon(new[] { P(-34.5f, 2), P(34.5f, 2), P(37.5f, 8), P(34.5f, 14), P(-34.5f, 14), P(-37.5f, 8) }, Halo.WithAlpha(a * 0.8f));
        c.FillPolygon(track, TrackDark.WithAlpha(a));
        for (int i = 0; i < 6; i++)
        {
            var w = P(-27.5f + i * 11, 7.6f);
            c.FillCircle(w, 4.2f * k, new Rgba(80, 82, 78).WithAlpha(a));
            c.FillCircle(w, 1.4f * k, new Rgba(40, 40, 38).WithAlpha(a));
            float sp = f.WalkPhase * -d + i;
            c.Line(w + Vec2.Polar(sp, 3.6f * k), w - Vec2.Polar(sp, 3.6f * k), new Rgba(55, 55, 52).WithAlpha(a), 0.8f * k);
        }
        // track teeth along the top run
        for (int i = 0; i < 14; i++)
        {
            float x = -32 + ((i * 5 + f.WalkPhase * 4 * d) % 70 + 70) % 70 - 3;
            if (x < 34) c.Line(P(x, 13), P(x, 11.5f), new Rgba(70, 70, 66).WithAlpha(a), 1 * k);
        }

        // hull
        var hull = new[] { P(-32, 12), P(34, 12), P(28, 22), P(-30, 22) };
        if (rich) c.FillPolygonGradient(hull, P(0, 22), body.Lighter(0.25f).WithAlpha(a), P(0, 12), body.Darker(0.7f).WithAlpha(a));
        else c.FillPolygon(hull, body.WithAlpha(a));
        c.Line(P(-30, 22), P(28, 22), body.Lighter(0.35f).WithAlpha(a), 1 * k);
        c.Line(P(22, 17), P(28, 17), new Rgba(40, 40, 40).WithAlpha(a), 1.5f * k);     // hull MG port
        for (int i = 0; i < 4; i++) c.FillCircle(P(-22 + i * 14, 15), 0.7f * k, body.Darker(0.5f).WithAlpha(a)); // rivets

        // turret and barrel (the barrel droops on a wreck)
        var turret = foot + new Vec2(-d * 4, -46);
        float ang = dead ? 0.35f : f.AimAngle;
        var barrelDir = d > 0 ? Vec2.Polar(ang, 1) : Vec2.Polar(MathF.PI - ang, 1);
        var bEnd = turret + barrelDir * 44;
        c.Line(turret, bEnd, Halo.WithAlpha(a * 0.8f), 5.6f * k * 0.7f + 2.4f);
        c.Line(turret, bEnd, body.Darker(0.8f).WithAlpha(a), 3.4f * k * 0.7f);
        c.Line(bEnd - barrelDir * 6, bEnd, body.Darker(0.6f).WithAlpha(a), 4.6f * k * 0.7f);   // muzzle brake
        var dome = new Vec2[9];
        for (int i = 0; i <= 8; i++)
        {
            float t = MathF.PI * i / 8;
            dome[i] = turret + new Vec2(MathF.Cos(t) * 15 * k * 0.9f, -MathF.Sin(t) * 9 * k * 0.9f + 2 * k);
        }
        if (rich) c.FillPolygonGradient(dome, turret + new Vec2(0, -14), body.Lighter(0.3f).WithAlpha(a), turret + new Vec2(0, 4), body.Darker(0.7f).WithAlpha(a));
        else c.FillPolygon(dome, body.WithAlpha(a));

        // the commander, popping out of the hatch
        if (!dead)
        {
            var hatch = turret + new Vec2(-d * 6, -14);
            var head = hatch + new Vec2(0, -11);
            c.Line(hatch, hatch + new Vec2(0, -6), new Rgba(70, 80, 50).WithAlpha(a), 3 * k * 0.7f);
            c.FillCircle(head, 5, new Rgba(235, 200, 160).WithAlpha(a));
            c.FillPolygon(new[] { head + new Vec2(-5.6f, 0.5f), head + new Vec2(5.6f, 0.5f), head + new Vec2(4.5f, -4.5f), head + new Vec2(-4.5f, -4.5f) }, new Rgba(70, 80, 50).WithAlpha(a));
            c.FillCircle(head + new Vec2(d * 2.2f, 0.8f), 0.9f, new Rgba(30, 30, 30).WithAlpha(a));
            c.FillEllipse(hatch + new Vec2(-d * 8, 1), 6, 1.6f, body.Darker(0.6f).WithAlpha(a));   // open hatch lid
        }
    }

    private static void DrawPlane(Game g, ICanvas c, Plane p)
    {
        int d = p.VX >= 0 ? 1 : -1;
        var at = new Vec2(p.X, g.Ground - p.Alt + MathF.Sin(p.Phase * 2.3f) * 3);
        float rot = p.Down ? p.Spin : MathF.Sin(p.Phase * 1.7f) * 0.05f;
        float cs = MathF.Cos(rot), sn = MathF.Sin(rot);
        Vec2 P(float x, float y) { x *= d; return at + new Vec2(x * cs - y * sn, x * sn + y * cs); }
        var red = new Rgba(185, 55, 40);
        var cream = new Rgba(235, 225, 195);
        bool rich = c.Rich && !g.Settings.ClassicLook;

        // lower wing, fuselage, upper wing (back to front)
        c.Line(P(-6, 6), P(10, 6), Halo, 6.5f);
        c.Line(P(-6, 6), P(10, 6), red.Darker(0.8f), 4.5f);
        var fus = new[] { P(-34, -3), P(-30, -1), P(14, -4), P(20, -2), P(20, 4), P(14, 5), P(-30, 2), P(-34, 0) };
        c.FillPolygon(new[] { P(-35.5f, -4.5f), P(15, -5.5f), P(21.5f, -3), P(21.5f, 5.5f), P(14, 6.5f), P(-35.5f, 1.5f) }, Halo);
        if (rich) c.FillPolygonGradient(fus, P(0, -5), cream, P(0, 5), cream.Darker(0.7f));
        else c.FillPolygon(fus, cream);
        c.FillPolygon(new[] { P(-34, -3), P(-38, -12), P(-30, -11), P(-27, -2) }, red);    // tail fin
        c.Line(P(-36, 0), P(-26, 0), red, 2.4f);                                        // tailplane
        c.Line(P(-12, -2), P(6, -2), red.Darker(0.85f), 1.2f);                           // stripe
        // pilot: goggles and a long scarf in the wind
        var head = P(-4, -8);
        c.FillCircle(head, 3.6f, new Rgba(120, 80, 50));
        c.FillCircle(head + new Vec2(d * 1.8f, 0.4f), 1.2f, new Rgba(140, 210, 230));
        float flap = MathF.Sin(p.Phase * 14) * 2;
        c.Line(head + new Vec2(-d * 2, 3), P(-16, -6 + flap), new Rgba(230, 230, 230), 1.6f);
        // upper wing and struts
        c.Line(P(-4, -12), P(-4, 4), new Rgba(90, 70, 50), 1);
        c.Line(P(10, -12), P(10, 4), new Rgba(90, 70, 50), 1);
        c.Line(P(-10, -13), P(14, -13), Halo, 6.5f);
        c.Line(P(-10, -13), P(14, -13), red, 4.5f);
        // propeller blur
        var nose = P(21, 1);
        c.FillEllipse(nose, 2, 10, new Rgba(90, 90, 90, 90));
        c.Line(nose + new Vec2(0, -10 * MathF.Cos(p.Phase * 60)), nose + new Vec2(0, 10 * MathF.Cos(p.Phase * 60)), new Rgba(70, 60, 50, 200), 1.6f);
        c.FillCircle(nose, 1.6f, new Rgba(60, 60, 60));
    }

    private static void DrawJeep(ICanvas c, Vec2 foot, int d, Rgba col, float phase, float k, float alpha, bool ridden)
    {
        Vec2 P(float x, float y) => foot + new Vec2(x * k * d, -y * k);
        var a = alpha;
        var dark = col.Darker(0.65f).WithAlpha(a);
        c.FillEllipse(foot + new Vec2(0, 1), 30 * k, 3 * k, new Rgba(0, 0, 0, (byte)(60 * a)));
        var body = new[] { P(-30, 9), P(30, 9), P(31, 19), P(18, 22), P(-14, 22), P(-12, 29), P(-30, 29) };
        c.FillPolygon(new[] { P(-31.5f, 7.5f), P(31.5f, 7.5f), P(32.5f, 20), P(18, 23.5f), P(-13, 23.5f), P(-11, 30.5f), P(-31.5f, 30.5f) }, Halo.WithAlpha(a * 0.85f));
        c.FillPolygon(body, col.WithAlpha(a));
        c.Line(P(-14, 22), P(18, 22), col.Lighter(0.3f).WithAlpha(a), 0.9f * k);
        c.Line(P(18, 22), P(14, 36), new Rgba(60, 60, 60).WithAlpha(a), 1.3f * k);   // windscreen frame
        c.Line(P(18, 22), P(15.5f, 31), new Rgba(170, 210, 230, (byte)(150 * a)), 2.5f * k);
        c.Line(P(28, 13), P(31, 13), new Rgba(255, 240, 180).WithAlpha(a), 2 * k);     // headlight
        c.FillCircle(P(-31, 17), 5 * k, TrackDark.WithAlpha(a));                       // spare tyre
        foreach (var wx in new[] { -18f, 19f })
        {
            var w = P(wx, 7);
            c.FillCircle(w, 7.4f * k, Halo.WithAlpha(a * 0.8f));
            c.FillCircle(w, 6.6f * k, TrackDark.WithAlpha(a));
            c.FillCircle(w, 2.8f * k, dark);
            c.Line(w + Vec2.Polar(-phase * d, 2.6f * k), w - Vec2.Polar(-phase * d, 2.6f * k), new Rgba(30, 30, 30).WithAlpha(a), 0.8f * k);
        }
        c.FillPolygon(new[] { P(-24, 9), P(-10, 9), P(-12, 13), P(-22, 13) }, dark);   // wheel arch
    }

    private static void DrawMechFrame(Game g, ICanvas c, Fighter f, Skeleton s, float k, float alpha)
    {
        var metal = new Rgba(150, 160, 175);
        var dark = new Rgba(70, 76, 88).WithAlpha(alpha);
        bool rich = c.Rich && !g.Settings.ClassicLook;
        void Limb(Vec2 a, Vec2 b, float w)
        {
            c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), (w + 2.2f) * k);
            if (rich) c.LineGradient(a, b, metal.Lighter(0.2f).WithAlpha(alpha), metal.Darker(0.75f).WithAlpha(alpha), w * k);
            else c.Line(a, b, metal.WithAlpha(alpha), w * k);
        }
        Limb(s.Hip, s.KneeB, 4.2f); Limb(s.KneeB, s.FootB, 3.8f);
        Limb(s.Shoulder, s.ElbowB, 3.4f); Limb(s.ElbowB, s.HandB, 3f);
        // cockpit around the torso: frame plus a tinted canopy
        var up = (s.Neck - s.Hip).Normalized;
        var side = new Vec2(-up.Y, up.X);
        var hi = s.Neck + up * 9 * k; var lo = s.Hip - up * 2 * k;
        var box = new[] { hi + side * 8 * k, hi - side * 8 * k, lo - side * 7 * k, lo + side * 7 * k };
        c.FillPolygon(box, metal.Darker(0.85f).WithAlpha(alpha));
        var glassTop = hi - up * 1.5f * k; var glassBot = Vec2.Lerp(hi, lo, 0.55f);
        c.FillPolygon(new[] { glassTop + side * 6.5f * k, glassTop - side * 6.5f * k, glassBot - side * 6 * k, glassBot + side * 6 * k }, new Rgba(140, 200, 230, (byte)(110 * alpha)));
        c.Line(glassTop + side * 6.5f * k, glassTop - side * 6.5f * k, dark, 1.4f * k);
        // shoulder rocket pod
        int d = f.Facing;
        var pod = s.Shoulder + new Vec2(-d * 7 * k, -6 * k);
        c.FillPolygon(new[] { pod + new Vec2(-4, -3) * k, pod + new Vec2(5, -3) * k, pod + new Vec2(5, 3) * k, pod + new Vec2(-4, 3) * k }, dark);
        c.FillCircle(pod + new Vec2(d * 5, 0) * k, 1.3f * k, new Rgba(220, 70, 50).WithAlpha(alpha));
        Limb(s.Hip, s.KneeF, 4.4f); Limb(s.KneeF, s.FootF, 4f);
        Limb(s.Shoulder, s.ElbowF, 3.6f); Limb(s.ElbowF, s.HandF, 3.2f);
        foreach (var j in new[] { s.KneeF, s.KneeB, s.ElbowF, s.Hip })
        {
            c.FillCircle(j, 2.8f * k, dark);
            c.FillCircle(j, 1.2f * k, new Rgba(120, 220, 255).WithAlpha(alpha));
        }
        foreach (var ft in new[] { s.FootB, s.FootF })
            c.FillPolygon(new[] { ft + new Vec2(-5, -2) * k, ft + new Vec2(7 * d, -2) * k + new Vec2(-5 + 5, 0) * k, ft + new Vec2(7 * d, 1) * k, ft + new Vec2(-5, 1) * k }, dark);
    }

    private static void DrawMechPod(Game g, ICanvas c, Animal m)
    {
        float k = 1.45f;
        var foot = new Vec2(m.X, g.Ground - m.Y);
        int d = m.Facing;
        Vec2 P(float x, float y) => foot + new Vec2(x * k * d, -y * k);
        var metal = new Rgba(150, 160, 175);
        var dark = new Rgba(70, 76, 88);
        if (m.State == AnimalState.Fly)
        {
            float fl = 0.7f + 0.3f * MathF.Sin(g.Time * 40);
            if (c.Rich) { c.Additive(true); c.Glow(P(0, -4), 18 * fl, new Rgba(255, 170, 60, 180)); c.Additive(false); }
            c.FillPolygon(new[] { P(-6, 0), P(6, 0), P(0, -16 * fl) }, new Rgba(255, 190, 80, 230));
            float hgt = m.Y - m.FloorY;
            c.FillEllipse(new Vec2(m.X, g.Ground - m.FloorY + 1), 16 * MathUtil.Clamp01(1 - hgt / 400) + 4, 3, new Rgba(0, 0, 0, 60));
        }
        // empty suit, kneeling, canopy open
        c.Line(P(-6, 0), P(-4, 14), Halo, 7 * k); c.Line(P(6, 0), P(5, 14), Halo, 7 * k);
        c.Line(P(-6, 0), P(-4, 14), metal, 4.6f * k); c.Line(P(6, 0), P(5, 14), metal, 4.6f * k);
        var box = new[] { P(-9, 14), P(9, 14), P(10, 40), P(-9, 40) };
        c.FillPolygon(new[] { P(-10.5f, 12.5f), P(10.5f, 12.5f), P(11.5f, 41.5f), P(-10.5f, 41.5f) }, Halo);
        c.FillPolygon(box, metal.Darker(0.85f));
        c.FillPolygon(new[] { P(-6, 24), P(7, 24), P(7, 37), P(-6, 37) }, new Rgba(30, 35, 45));       // empty seat
        c.FillPolygon(new[] { P(-8, 40), P(9, 40), P(13, 52), P(-4, 50) }, new Rgba(140, 200, 230, 140)); // canopy flipped up
        c.Line(P(-9, 30), P(-14, 16), metal, 3.6f * k); c.Line(P(9, 30), P(15, 18), metal, 3.6f * k);    // arms
        bool blink = (int)(g.Time * 2) % 2 == 0;
        c.FillCircle(P(0, 44), 1.6f * k, blink ? new Rgba(120, 220, 255) : dark);
        if (m.State != AnimalState.Fly && m.StateTime < 6 && blink) c.Text("climb in!", P(0, 60), 8, new Rgba(60, 170, 230), true);
    }
}
