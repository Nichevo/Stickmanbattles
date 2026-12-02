namespace StickmanBattles.Core;

/// <summary>v5.2: the landmarks a winning kingdom builds past its cottages.</summary>
public static partial class Painter
{
    private static void DrawLandmark(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground;
        var halo = Halo.WithAlpha(0.8f);
        var stone = new Rgba(170, 165, 160, 240); var stoneDark = new Rgba(120, 115, 110, 240);
        var wood = new Rgba(140, 95, 55, 240); var woodDark = new Rgba(95, 62, 35, 240);
        var plaster = new Rgba(230, 220, 200, 240);
        var roof = color.Darker(0.75f).WithAlpha(0.92f);
        bool lit = g.Night > 0.4f;
        void Box(float x0, float y0, float w, float h, Rgba col) { c.FillRect(x0 - 1, y0 - 1, w + 2, h + 1, halo); c.FillRect(x0, y0, w, h, col); }
        void Roof(float x0, float x1, float y, float peak, Rgba col)
        {
            c.FillPolygon(new[] { new Vec2(x0 - 1, y + 1), new Vec2((x0 + x1) / 2, y - peak - 1), new Vec2(x1 + 1, y + 1) }, halo);
            c.FillPolygon(new[] { new Vec2(x0, y), new Vec2((x0 + x1) / 2, y - peak), new Vec2(x1, y) }, col);
        }
        void Flag(Vec2 top, float len)
        {
            c.Line(top, top + new Vec2(0, len), woodDark, 1.2f);
            float wave = MathF.Sin(g.Time * 4 + x) * 1.5f;
            c.FillPolygon(new[] { top, top + new Vec2(9, 2 + wave), top + new Vec2(0, 5) }, color.WithAlpha(0.95f));
        }
        switch (i)
        {
            case 0: // blacksmith: stone forge, open front, anvil and a glowing hearth
            {
                Box(x - 15, gy - 20, 30, 20, stone);
                Roof(x - 18, x + 18, gy - 20, 9, roof);
                c.FillRect(x - 10, gy - 14, 12, 14, new Rgba(50, 40, 35, 240));
                float glow = 0.6f + 0.4f * MathF.Sin(g.Time * 9 + x);
                c.FillCircle(new Vec2(x - 4, gy - 4), 4, new Rgba(255, 140, 40, (byte)(220 * glow)));
                c.FillCircle(new Vec2(x - 4, gy - 4), 9, new Rgba(255, 150, 60, (byte)(60 * glow)));
                // anvil outside
                c.FillRect(x + 6, gy - 7, 8, 3, new Rgba(60, 60, 70, 245));
                c.FillRect(x + 8.5f, gy - 4, 3, 4, new Rgba(60, 60, 70, 245));
                c.FillRect(x + 8, gy - 33, 5, 13, stoneDark);
                for (int k = 0; k < 3; k++)
                {
                    float t = (g.Time * 0.5f + k / 3f) % 1f;
                    c.FillCircle(new Vec2(x + 10.5f + t * 5, gy - 34 - t * 22), 2 + t * 3.5f, new Rgba(90, 90, 95, (byte)(140 * (1 - t))));
                }
                // sparks off the anvil now and then
                if ((g.Time * 1.3f + x) % 2 < 0.25f) for (int k = 0; k < 3; k++) c.FillCircle(new Vec2(x + 10 + k * 2 - 2, gy - 9 - k * 2), 0.8f, new Rgba(255, 220, 120, 230));
                break;
            }
            case 1: // chapel: whitewashed, a steeple with a bell
            {
                Box(x - 12, gy - 24, 24, 24, plaster);
                Roof(x - 15, x + 15, gy - 24, 10, roof);
                Box(x - 4, gy - 46, 8, 14, plaster);
                Roof(x - 6, x + 6, gy - 46, 9, roof);
                c.Line(new Vec2(x, gy - 55), new Vec2(x, gy - 62), new Rgba(200, 170, 60, 250), 1.2f);
                c.Line(new Vec2(x - 2.5f, gy - 59.5f), new Vec2(x + 2.5f, gy - 59.5f), new Rgba(200, 170, 60, 250), 1.2f);
                float swing = MathF.Sin(g.Time * 2) * 1.2f;
                c.FillCircle(new Vec2(x + swing, gy - 39), 2.2f, new Rgba(200, 160, 50, 250));
                c.FillRect(x - 3, gy - 10, 6, 10, woodDark);
                c.FillCircle(new Vec2(x, gy - 18), 2.6f, lit ? new Rgba(255, 210, 110, 250) : new Rgba(150, 180, 220, 240));
                break;
            }
            case 2: // training yard: a fence, a straw dummy and an archery target
            {
                for (int k = -3; k <= 3; k++) c.Line(new Vec2(x + k * 5, gy), new Vec2(x + k * 5, gy - 8), wood, 1.4f);
                c.Line(new Vec2(x - 16, gy - 6), new Vec2(x + 16, gy - 6), wood, 1.2f);
                float wob = MathF.Sin(g.Time * 3 + x) * 0.08f;
                var post = new Vec2(x - 6, gy);
                var top = post + new Vec2(MathF.Sin(wob) * 20, -20);
                c.Line(post, top, woodDark, 1.6f);
                c.FillEllipse(top + new Vec2(0, 6), 3.5f, 6, new Rgba(215, 185, 100, 245));
                c.FillCircle(top + new Vec2(0, -2), 3, new Rgba(215, 185, 100, 245));
                c.Line(top + new Vec2(-6, 4), top + new Vec2(6, 4), new Rgba(215, 185, 100, 245), 1.4f);
                var tc = new Vec2(x + 9, gy - 12);
                c.Line(tc, new Vec2(x + 12, gy), woodDark, 1.2f);
                c.FillCircle(tc, 5.5f, new Rgba(240, 235, 225, 245));
                c.FillCircle(tc, 3.8f, color.WithAlpha(0.95f));
                c.FillCircle(tc, 1.8f, new Rgba(240, 235, 225, 245));
                break;
            }
            case 3: // watchtower: tall timber legs, a lookout with a sentry and a flag
            {
                c.Line(new Vec2(x - 8, gy), new Vec2(x - 5, gy - 44), woodDark, 2);
                c.Line(new Vec2(x + 8, gy), new Vec2(x + 5, gy - 44), woodDark, 2);
                c.Line(new Vec2(x - 7, gy - 10), new Vec2(x + 6, gy - 26), wood, 1.2f);
                c.Line(new Vec2(x + 7, gy - 10), new Vec2(x - 6, gy - 26), wood, 1.2f);
                Box(x - 9, gy - 52, 18, 8, wood);
                Roof(x - 11, x + 11, gy - 58, 7, roof);
                c.Line(new Vec2(x - 9, gy - 52), new Vec2(x - 9, gy - 58), woodDark, 1.2f);
                c.Line(new Vec2(x + 9, gy - 52), new Vec2(x + 9, gy - 58), woodDark, 1.2f);
                // the sentry, looking out one way then the other
                int look = MathF.Sin(g.Time * 0.5f + x) > 0 ? 1 : -1;
                var head = new Vec2(x + look, gy - 56);
                c.FillCircle(head, 2, new Rgba(60, 50, 45, 240));
                c.Line(head + new Vec2(look * 2, 1), head + new Vec2(look * 2, -6), new Rgba(120, 120, 130, 240), 0.9f);
                Flag(new Vec2(x, gy - 74), 10);
                break;
            }
            default: // great hall: a long timber hall with banners in the kingdom's colours
            {
                Box(x - 18, gy - 22, 36, 22, wood);
                for (int k = -2; k <= 2; k++) c.Line(new Vec2(x + k * 7, gy - 22), new Vec2(x + k * 7, gy), woodDark, 0.8f);
                Roof(x - 22, x + 22, gy - 22, 13, roof);
                c.FillRect(x - 4, gy - 12, 8, 12, new Rgba(70, 45, 25, 245));
                foreach (int side in new[] { -1, 1 })
                {
                    var b = new Vec2(x + side * 12, gy - 20);
                    float wave = MathF.Sin(g.Time * 3 + side) * 1;
                    c.FillPolygon(new[] { b + new Vec2(-3, 0), b + new Vec2(3, 0), b + new Vec2(3 + wave, 12), b + new Vec2(wave, 9), b + new Vec2(-3 + wave, 12) }, color.WithAlpha(0.95f));
                    c.Line(b + new Vec2(-4, 0), b + new Vec2(4, 0), new Rgba(200, 170, 60, 250), 1);
                }
                Flag(new Vec2(x, gy - 47), 12);
                if (lit) c.FillCircle(new Vec2(x, gy - 6), 10, new Rgba(255, 200, 90, 45));
                break;
            }
        }
    }
}
