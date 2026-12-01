namespace StickmanBattles.Core;

/// <summary>Optional arena backdrops. Off by default: the arena stays see-through over your desktop.</summary>
public static partial class Painter
{
    public static Backdrop ActiveBackdrop(Game g)
    {
        var b = g.Settings.Backdrop;
        if (b != Backdrop.Auto) return b;
        // Auto follows what's going on, otherwise changes once a day.
        if (g.Saucer != null || g.TimeRiftEra == "future") return Backdrop.MoonBase;
        if (g.TimeRiftEra is "ww1" or "ww2") return Backdrop.Trench;
        if (g.RaidTeam >= 0 || g.TimeRiftEra == "medieval") return Backdrop.Castle;
        if (g.TimeRiftEra == "ancient") return Backdrop.Colosseum;
        return (Backdrop)(1 + g.Clock().DayOfYear % 4);
    }

    private static void Rect(ICanvas c, float x, float y, float w, float h, Rgba top, Rgba bottom) =>
        c.FillPolygonGradient(new[] { new Vec2(x, y), new Vec2(x + w, y), new Vec2(x + w, y + h), new Vec2(x, y + h) }, new Vec2(x, y), top, new Vec2(x, y + h), bottom);

    private static void DrawBackdrop(Game g, ICanvas c)
    {
        var kind = ActiveBackdrop(g);
        if (kind == Backdrop.None) return;
        float W = g.Width, H = g.Height, gy = g.Ground, night = g.Night;
        var rng = new Random(11);
        switch (kind)
        {
            case Backdrop.Colosseum:
            {
                Rect(c, 0, 0, W, gy, Rgba.Mix(new Rgba(120, 180, 235), new Rgba(25, 30, 70), night), Rgba.Mix(new Rgba(245, 215, 170), new Rgba(80, 60, 90), night));
                float wallTop = gy - Math.Min(170, gy * 0.55f);
                Rect(c, 0, wallTop, W, gy - wallTop, new Rgba(205, 170, 120), new Rgba(150, 115, 80));
                // two tiers of arches with a crowd in them
                for (int tier = 0; tier < 2; tier++)
                {
                    float ty = wallTop + 12 + tier * (gy - wallTop) * 0.42f, th = (gy - wallTop) * 0.3f;
                    for (float x = 14; x < W; x += 46)
                    {
                        c.FillRect(x, ty + th * 0.35f, 26, th * 0.65f, new Rgba(90, 60, 45));
                        c.FillEllipse(new Vec2(x + 13, ty + th * 0.35f), 13, th * 0.35f, new Rgba(90, 60, 45));
                        for (int p = 0; p < 3; p++)
                            c.FillCircle(new Vec2(x + 6 + p * 7, ty + th * 0.55f + MathF.Sin(g.Time * 3 + x + p) * 1.2f), 2.6f, Crowd[(int)(x + p) % Crowd.Length]);
                    }
                }
                c.FillRect(0, wallTop - 6, W, 6, new Rgba(170, 135, 95));
                Rect(c, 0, gy, W, H - gy, new Rgba(225, 195, 140), new Rgba(190, 155, 105));
                break;
            }
            case Backdrop.Castle:
            {
                Rect(c, 0, 0, W, gy, Rgba.Mix(new Rgba(150, 190, 230), new Rgba(20, 22, 55), night), Rgba.Mix(new Rgba(220, 225, 235), new Rgba(60, 50, 90), night));
                // far hills
                Hills(c, W, gy - 60, 40, new Rgba(110, 140, 120).Darker(1 - night * 0.6f), 3);
                float top = gy - Math.Min(140, gy * 0.5f);
                c.FillRect(0, top, W, gy - top, new Rgba(130, 130, 140).Darker(1 - night * 0.5f));
                for (float x = 0; x < W; x += 24) c.FillRect(x, top - 12, 14, 12, new Rgba(130, 130, 140).Darker(1 - night * 0.5f));
                // stone courses
                for (float y = top + 14; y < gy; y += 16) c.Line(new Vec2(0, y), new Vec2(W, y), new Rgba(100, 100, 112, 120), 1);
                for (int i = 0; i < (int)(W / 320) + 1; i++)
                {
                    float tx = 120 + i * 320, tw = 70;
                    c.FillRect(tx - tw / 2, top - 70, tw, gy - top + 70, new Rgba(118, 118, 130).Darker(1 - night * 0.5f));
                    for (float x = tx - tw / 2; x < tx + tw / 2; x += 18) c.FillRect(x, top - 82, 11, 12, new Rgba(118, 118, 130).Darker(1 - night * 0.5f));
                    c.FillEllipse(new Vec2(tx, top - 30), 6, 11, night > 0.3f ? new Rgba(255, 200, 100) : new Rgba(40, 40, 50));
                    if (night > 0.3f && c.Rich) { c.Additive(true); c.Glow(new Vec2(tx, top - 30), 30, new Rgba(255, 180, 80, 90)); c.Additive(false); }
                    var flag = i % 2 == 0 ? new Rgba(200, 40, 40) : new Rgba(40, 80, 200);
                    c.Line(new Vec2(tx, top - 82), new Vec2(tx, top - 120), new Rgba(70, 50, 40), 2);
                    float wave = MathF.Sin(g.Time * 4 + i) * 3;
                    c.FillPolygon(new[] { new Vec2(tx, top - 120), new Vec2(tx + 26, top - 114 + wave), new Vec2(tx, top - 106) }, flag);
                }
                Rect(c, 0, gy, W, H - gy, new Rgba(110, 150, 80), new Rgba(80, 110, 60));
                break;
            }
            case Backdrop.Trench:
            {
                Rect(c, 0, 0, W, gy, Rgba.Mix(new Rgba(170, 170, 160), new Rgba(30, 30, 40), night), Rgba.Mix(new Rgba(205, 195, 175), new Rgba(70, 60, 60), night));
                // distant flashes and smoke
                float flash = MathF.Max(0, MathF.Sin(g.Time * 0.9f) - 0.93f) * 14;
                if (flash > 0 && c.Rich) { c.Additive(true); c.Glow(new Vec2(W * 0.7f, gy - 90), 120, new Rgba(255, 200, 120, (byte)(120 * Math.Min(1, flash)))); c.Additive(false); }
                for (int i = 0; i < 6; i++) c.SoftEllipse(new Vec2((i * 230 + g.Time * 6) % (W + 300) - 150, gy - 70 - (i % 3) * 25), 120, 22, new Rgba(120, 115, 110, 70));
                Hills(c, W, gy - 30, 18, new Rgba(105, 95, 75), 7);
                // posts and barbed wire
                for (float x = 30; x < W; x += 90)
                {
                    c.Line(new Vec2(x, gy - 10), new Vec2(x + 3, gy - 38), new Rgba(70, 55, 40), 2.5f);
                    c.Line(new Vec2(x + 3, gy - 34), new Vec2(x + 93, gy - 30), new Rgba(60, 60, 60, 180), 1);
                    c.Line(new Vec2(x + 3, gy - 24), new Vec2(x + 93, gy - 22), new Rgba(60, 60, 60, 180), 1);
                }
                // sandbags along the floor
                for (float x = 0; x < W; x += 22) c.FillEllipse(new Vec2(x + ((int)(x / 22) % 2) * 6, gy - 5), 12, 6, new Rgba(170, 150, 110));
                Rect(c, 0, gy, W, H - gy, new Rgba(110, 90, 65), new Rgba(80, 62, 45));
                break;
            }
            case Backdrop.MoonBase:
            {
                Rect(c, 0, 0, W, gy, new Rgba(5, 6, 18), new Rgba(25, 25, 45));
                for (int i = 0; i < (int)(W / 9); i++) c.FillCircle(new Vec2(rng.NextSingle() * W, rng.NextSingle() * gy * 0.85f), rng.NextSingle() * 1.2f + 0.3f, new Rgba(255, 255, 255, (byte)(120 + rng.Next(130))));
                var earth = new Vec2(W * 0.78f, Math.Min(70, gy * 0.25f));
                c.FillCircleShaded(earth, 26, earth + new Vec2(-12, -12), new Rgba(140, 200, 255), new Rgba(40, 110, 200), new Rgba(10, 20, 60));
                c.FillEllipse(earth + new Vec2(-6, 2), 9, 5, new Rgba(90, 170, 90, 200));
                if (c.Rich) { c.Additive(true); c.Glow(earth, 44, new Rgba(90, 150, 255, 70)); c.Additive(false); }
                Hills(c, W, gy - 40, 30, new Rgba(80, 80, 95), 5);
                for (int i = 0; i < (int)(W / 400) + 1; i++)
                {
                    var dome = new Vec2(160 + i * 400, gy);
                    c.FillCircleShaded(dome, 55, dome + new Vec2(-25, -40), new Rgba(220, 235, 255, 230), new Rgba(150, 170, 200, 220), new Rgba(70, 80, 110, 220));
                    c.FillRect(dome.X - 60, gy - 4, 120, 4, new Rgba(60, 60, 75));
                    for (int w = -1; w <= 1; w++) c.FillCircle(dome + new Vec2(w * 18, -22 + Math.Abs(w) * 6), 4, new Rgba(255, 220, 120, (byte)(200 + 55 * MathF.Sin(g.Time * 2 + w))));
                }
                Rect(c, 0, gy, W, H - gy, new Rgba(150, 150, 160), new Rgba(100, 100, 112));
                break;
            }
        }
    }

    private static readonly Rgba[] Crowd = { new(200, 60, 50), new(60, 100, 200), new(230, 200, 80), new(90, 170, 90), new(230, 230, 230), new(150, 90, 160) };

    private static void Hills(ICanvas c, float W, float y, float amp, Rgba col, int seed)
    {
        var pts = new List<Vec2> { new(0, y + amp * 3) };
        for (float x = 0; x <= W; x += 30) pts.Add(new Vec2(x, y - amp * MathF.Abs(MathF.Sin(x * 0.004f + seed) * 0.7f + MathF.Sin(x * 0.013f + seed * 3) * 0.3f)));
        pts.Add(new Vec2(W, y + amp * 3));
        c.FillPolygon(pts.ToArray(), col);
    }
}
