namespace StickmanBattles.Core;

/// <summary>v5 armour sets: knight, samurai, viking, rune and starsteel.</summary>
public static partial class Painter
{
    private static bool DrawHatV5(ICanvas c, GearDef g, float k, float alpha, Rgba owner, Func<float, float, Vec2> P, Func<float, float, int, Vec2[]> Dome)
    {
        var col = g.Color.WithAlpha(alpha);
        var dark = g.Color.Darker(0.6f).WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha * 0.9f);
        switch (g.Look)
        {
            case GearLook.GreatHelm:
            {
                var helm = new[] { P(-8.4f, -6.5f), P(8.6f, -6.5f), P(8.6f, 6), P(6, 9.5f), P(-6, 9.5f), P(-8.4f, 6) };
                c.FillPolygon(new[] { P(-9.4f, -7.5f), P(9.6f, -7.5f), P(9.6f, 6.5f), P(6.5f, 10.5f), P(-6.5f, 10.5f), P(-9.4f, 6.5f) }, halo);
                if (c.Rich) c.FillPolygonGradient(helm, P(6, 2), g.Color.Lighter(0.4f).WithAlpha(alpha), P(-8, 2), g.Color.Darker(0.65f).WithAlpha(alpha));
                else c.FillPolygon(helm, col);
                c.Line(P(1.5f, 1.4f), P(8.6f, 1.4f), new Rgba(20, 20, 25).WithAlpha(alpha), 1.6f * k);   // eye slit
                c.Line(P(6.5f, -5.5f), P(6.5f, -1), dark, 1.2f * k);                                       // breaths
                c.Line(P(4.5f, -1), P(4.5f, 8), owner.WithAlpha(alpha), 1.3f * k);                       // painted cross
                c.Line(P(2, 4.5f), P(7, 4.5f), owner.WithAlpha(alpha), 1.3f * k);
                return true;
            }
            case GearLook.Kabuto:
            {
                c.FillPolygon(Dome(8.6f, 0, 7), halo);
                c.FillPolygon(Dome(8f, 0.5f, 7), col);
                // flared neck guard sweeping back
                c.FillPolygon(new[] { P(-8, 1), P(-1, 1), P(-4, -4), P(-13, -6), P(-12, -2) }, new Rgba(150, 30, 35).WithAlpha(alpha));
                c.Line(P(-12.5f, -4), P(-2.5f, -1.5f), new Rgba(230, 200, 120).WithAlpha(alpha * 0.8f), 0.7f * k);
                // golden crest
                var gold = Gold.WithAlpha(alpha);
                c.Line(P(5, 5), P(9, 15), gold, 1.6f * k);
                c.Line(P(5, 5), P(2, 15), gold, 1.6f * k);
                c.FillCircle(P(5.5f, 5), 1.6f * k, gold);
                return true;
            }
            case GearLook.RuneHood:
            {
                var hood = new[] { P(5, 8), P(0, 11), P(-7, 9.5f), P(-10, 2), P(-9, -6), P(-5, -9), P(-2, -4), P(2, 1) };
                c.FillPolygon(new[] { P(6, 9), P(0, 12.2f), P(-8, 10.5f), P(-11.2f, 2), P(-10, -7), P(-5, -10.2f), P(-1, -4), P(3, 1) }, halo);
                c.FillPolygon(hood, col);
                c.Line(P(5, 8), P(2, 1), new Rgba(120, 190, 255).WithAlpha(alpha * 0.8f), 0.9f * k);
                if (c.Rich) c.Glow(P(-3, 6), 5 * k, new Rgba(120, 190, 255, (byte)(130 * alpha)));
                c.FillCircle(P(-3, 6), 1.2f * k, new Rgba(170, 220, 255).WithAlpha(alpha));
                return true;
            }
            case GearLook.StarVisor:
            {
                c.FillPolygon(Dome(9.2f, -1.5f, 9), halo);
                var dome = Dome(8.6f, -1, 9);
                if (c.Rich) c.FillPolygonGradient(dome, P(4, 8), g.Color.Lighter(0.5f).WithAlpha(alpha), P(-6, -1), g.Color.Darker(0.7f).WithAlpha(alpha));
                else c.FillPolygon(dome, col);
                c.FillPolygon(new[] { P(1, 4.5f), P(8.8f, 3.5f), P(8.6f, -0.5f), P(2, -0.5f) }, new Rgba(40, 200, 230).WithAlpha(alpha));
                c.Line(P(3, 3.6f), P(8, 3), new Rgba(230, 255, 255).WithAlpha(alpha * 0.8f), 0.8f * k);
                c.Line(P(-3, 8), P(-4, 12), dark, 1 * k);
                c.FillCircle(P(-4, 12.4f), 1.1f * k, new Rgba(255, 80, 70).WithAlpha(alpha));
                return true;
            }
        }
        return false;
    }

    private static bool DrawArmorV5(ICanvas c, Skeleton s, GearDef g, Vec2 fwd, float k, float alpha, Fighter? f,
        Vec2 top, Vec2 bottom, Vec2 side, float w0, float w1, Vec2 n)
    {
        Vec2 At(float u) => Vec2.Lerp(top, bottom, u);
        var dark = g.Color.Darker(0.6f).WithAlpha(alpha);
        bool drawn = true;
        switch (g.Look)
        {
            case GearLook.KnightPlate:
            {
                var tabard = (f?.Color ?? new Rgba(200, 40, 40)).WithAlpha(alpha);
                var t0 = At(0.15f); var t1 = bottom + n * 4 * k;
                c.FillPolygon(new[] { t0 + side * w0 * 0.55f, t0 - side * w0 * 0.55f, t1 - side * w1 * 0.65f, t1 + side * w1 * 0.65f }, tabard);
                var cm = At(0.42f);
                c.Line(cm + n * -3.5f * k, cm + n * 3.5f * k, new Rgba(255, 255, 255, (byte)(220 * alpha)), 1.2f * k);
                c.Line(cm + side * 2.4f * k, cm - side * 2.4f * k, new Rgba(255, 255, 255, (byte)(220 * alpha)), 1.2f * k);
                // pauldron
                c.FillCircle(s.Shoulder + fwd * 1 * k, 3.4f * k, g.Color.Lighter(0.2f).WithAlpha(alpha));
                break;
            }
            case GearLook.SamuraiDo:
                for (int i = 1; i < 6; i++)
                {
                    var m = At(i / 6f);
                    c.Line(m + side * w1, m - side * w1, new Rgba(20, 20, 25).WithAlpha(alpha * 0.85f), 0.9f * k);
                    c.FillCircle(m + fwd * 1.5f * k, 0.6f * k, Gold.WithAlpha(alpha));
                }
                // skirt plates
                var sk = bottom;
                c.FillPolygon(new[] { sk + side * w1, sk - side * w1, sk - side * w1 * 1.4f + n * 6 * k, sk + side * w1 * 1.4f + n * 6 * k }, g.Color.Darker(0.75f).WithAlpha(alpha));
                c.FillCircle(s.Shoulder, 3.2f * k, g.Color.Darker(0.85f).WithAlpha(alpha));
                break;
            case GearLook.VikingMail:
            {
                for (int i = 1; i < 6; i++)
                {
                    var m = At(i / 6f);
                    c.Line(m + side * w1 * 0.85f, m - side * w1 * 0.85f, g.Color.Darker(0.7f).WithAlpha(alpha * 0.8f), 0.7f * k);
                }
                var fur = new Rgba(120, 85, 55).WithAlpha(alpha);
                for (int i = -2; i <= 2; i++) c.FillCircle(top + side * (i * 2.4f * k) + n * 1 * k, 2.4f * k, fur);
                var belt = At(0.82f);
                c.Line(belt + side * w1, belt - side * w1, new Rgba(90, 60, 30).WithAlpha(alpha), 1.8f * k);
                c.FillCircle(belt + fwd * 0.5f * k, 1.1f * k, Gold.WithAlpha(alpha));
                break;
            }
            case GearLook.RuneRobe:
            {
                var glow = new Rgba(120, 190, 255);
                float pulse = 0.6f + 0.4f * MathF.Sin((f?.X ?? 0) * 0.02f + (f?.StateTime ?? 0) * 3);
                for (int i = 0; i < 3; i++)
                {
                    var m = At(0.3f + i * 0.25f) + fwd * 0.5f * k;
                    if (c.Rich) c.Glow(m, 3.5f * k, glow.WithAlpha(alpha * 0.5f * pulse));
                    c.Line(m - n * 1.4f * k, m + n * 1.4f * k + side * 1.2f * k, glow.WithAlpha(alpha * pulse), 0.8f * k);
                }
                c.Line(At(0.62f) + side * w1, At(0.62f) - side * w1, Gold.WithAlpha(alpha * 0.9f), 1.1f * k);
                break;
            }
            case GearLook.StarSuit:
            {
                c.Line(At(0.1f) + fwd * 2 * k, At(0.95f) + fwd * 2 * k, g.Color.Darker(0.75f).WithAlpha(alpha), 0.7f * k);
                c.Line(At(0.55f) + side * w1, At(0.55f) - side * w1, g.Color.Darker(0.75f).WithAlpha(alpha), 0.7f * k);
                var core = At(0.3f) + fwd * 1 * k;
                if (c.Rich) { c.Additive(true); c.Glow(core, 6 * k, new Rgba(60, 210, 240, (byte)(170 * alpha))); c.Additive(false); }
                c.FillCircle(core, 1.8f * k, new Rgba(140, 240, 255).WithAlpha(alpha));
                c.FillCircle(s.Shoulder, 3 * k, g.Color.Lighter(0.3f).WithAlpha(alpha));
                break;
            }
            default:
                drawn = false;
                break;
        }
        // Wear: dents and cracks show as the fight goes on.
        if (f != null && f.ArmorWear > 0.25f)
        {
            var crack = new Rgba(40, 35, 35, (byte)(170 * alpha));
            var a0 = At(0.35f) + side * w1 * 0.3f;
            c.Line(a0, a0 + n * 3 * k + side * 2 * k, crack, 0.7f * k);
            if (f.ArmorWear > 0.55f) { var b0 = At(0.65f) - side * w1 * 0.4f; c.Line(b0, b0 - n * 3 * k + side * 2.5f * k, crack, 0.7f * k); }
            if (f.ArmorWear > 0.8f) { var c0 = At(0.2f) - side * w1 * 0.2f; c.Line(c0, c0 + n * 2.5f * k - side * 2 * k, crack, 0.7f * k); }
        }
        return drawn;
    }
}
