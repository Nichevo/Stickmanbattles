namespace StickmanBattles.Core;

/// <summary>v6.3: shared brushwork for the newer kingdoms, and the Highland clan: fieldstone, turf, thatch and heather.</summary>
public static partial class Painter
{
    // ------------------------------------------------------------------ shared brushwork

    private static Vec2 V(float x, float y) => new(x, y);
    /// <summary>A steady pseudo-random 0..1 for texture, so stones and straws don't crawl.</summary>
    private static float Grain(int n) { float v = MathF.Sin(n * 12.9898f) * 43758.547f; return v - MathF.Floor(v); }

    /// <summary>A shaded shape with a soft outline: light at the top to dark at the bottom, or lit across.</summary>
    private static void Shape(ICanvas c, Vec2[] pts, Rgba light, Rgba dark, bool across = false)
    {
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
        foreach (var p in pts) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
        float cx = (x0 + x1) / 2, cy = y1, sx = 1 + 2f / Math.Max(4, x1 - x0), sy = 1 + 2f / Math.Max(4, y1 - y0);
        c.FillPolygon(pts.Select(p => V(cx + (p.X - cx) * sx, cy + (p.Y - cy) * sy)).ToArray(), Halo.WithAlpha(0.8f));
        if (across) c.FillPolygonGradient(pts, V(x0, 0), dark, V(x0 + (x1 - x0) * 0.55f, 0), light);
        else c.FillPolygonGradient(pts, V(0, y0), light, V(0, y1), dark);
    }

    /// <summary>A pitched roof seen from the front.</summary>
    private static void Gable(ICanvas c, float cx, float y, float half, float rise, Rgba col)
    {
        Shape(c, new[] { V(cx - half, y), V(cx, y - rise), V(cx + half, y) }, col.Lighter(0.2f), col.Darker(0.75f), across: true);
        for (int k = 1; k <= 3; k++) c.Line(V(cx - half * k / 4f, y - rise * (1 - k / 4f)), V(cx + half * k / 4f, y - rise * (1 - k / 4f)), col.Darker(0.6f).WithAlpha(0.6f), 0.5f);
    }

    /// <summary>A pitched roof seen from the side: a long slope with courses.</summary>
    private static void LongRoof(ICanvas c, float cx, float y, float half, float rise, Rgba col, float slope = 4)
    {
        Shape(c, new[] { V(cx - half, y), V(cx - half + slope, y - rise), V(cx + half - slope, y - rise), V(cx + half, y) }, col.Lighter(0.2f), col.Darker(0.7f));
        int n = (int)(rise / 2.6f);
        for (int k = 1; k < n; k++)
        {
            float t = k / (float)n, w = half - slope * t;
            c.Line(V(cx - w, y - rise * t), V(cx + w, y - rise * t), col.Darker(0.6f).WithAlpha(0.55f), 0.45f);
        }
        c.Line(V(cx - half + slope, y - rise), V(cx + half - slope, y - rise), col.Lighter(0.35f), 0.9f);
    }

    private static void Smoke(Game g, ICanvas c, float x, float y, float seed, float amount = 1)
    {
        for (int k = 0; k < 3; k++)
        {
            float t = (g.Time * 0.4f + k / 3f + seed * 0.37f) % 1f;
            c.FillCircle(V(x + MathF.Sin(t * 5 + seed) * 3 + t * 6, y - t * 24), 1.4f + t * 3.2f, new Rgba(170, 170, 176, (byte)(120 * (1 - t) * amount)));
        }
    }

    private static void HearthGlow(ICanvas c, Vec2 at, float r, Rgba col) { c.Additive(true); c.Glow(at, r, col); c.Additive(false); }

    private static void Pole(ICanvas c, float x, float bottom, float top, float w = 1.3f)
    {
        c.Line(V(x, bottom), V(x, top), Halo.WithAlpha(0.7f), w + 1.3f);
        c.Line(V(x, bottom), V(x, top), TimberDark, w);
        c.FillCircle(V(x, top), w * 0.8f, RoofGold);
    }

    // ------------------------------------------------------------------ Highland palette

    private static readonly Rgba FieldLight = new(168, 165, 158, 245), FieldMid = new(130, 128, 124, 245), FieldDark = new(82, 80, 80, 245);
    private static readonly Rgba Thatch = new(198, 166, 98, 245), ThatchDark = new(138, 106, 56, 245);
    private static readonly Rgba Turf = new(112, 142, 70, 245), TurfDark = new(66, 90, 44, 245);
    private static readonly Rgba HearthLight = new(255, 168, 74, 250), DarkDoor = new(46, 34, 26, 245);

    /// <summary>Rough fieldstones of all sizes laid without much of a line.</summary>
    private static void Fieldstone(ICanvas c, float x0, float x1, float top, float bottom, int seed, float batter = 0)
    {
        for (float y = bottom - 2.4f; y > top + 1.6f; y -= 4.4f)
        {
            float t = (bottom - y) / Math.Max(1, bottom - top), l = x0 + batter * t, r = x1 - batter * t;
            int row = (int)(y * 0.23f);
            for (float x = l + 2 + Grain(row * 7 + seed) * 3; x < r - 1.5f;)
            {
                float gr = Grain((int)(x * 3) + row * 31 + seed), w = 2.4f + gr * 2.4f;
                c.FillEllipse(V(Math.Min(x, r - 2), y), Math.Min(w, 3.4f), 1.8f, gr > 0.5f ? FieldLight.Lighter(0.15f).WithAlpha(0.7f) : FieldDark.WithAlpha(0.38f));
                x += w * 2 + 0.8f;
            }
        }
    }

    private static void StoneWall(ICanvas c, float x0, float x1, float top, float bottom, int seed)
    {
        ShadedBox(c, x0, top, x1 - x0, bottom - top, FieldLight, FieldMid);
        Fieldstone(c, x0, x1, top, bottom, seed);
    }

    /// <summary>Shaggy thatch with rounded shoulders, tied down with ropes and stones.</summary>
    private static void ThatchRoof(ICanvas c, float cx, float y, float half, float rise, int seed, Rgba? main = null)
    {
        var light = main ?? Thatch; var dark = main is { } m ? m.Darker(0.62f) : ThatchDark;
        Shape(c, new[]
        {
            V(cx - half - 2, y + 1.5f), V(cx - half * 0.92f, y - rise * 0.42f), V(cx - half * 0.68f, y - rise * 0.88f), V(cx - half * 0.4f, y - rise),
            V(cx + half * 0.4f, y - rise), V(cx + half * 0.68f, y - rise * 0.88f), V(cx + half * 0.92f, y - rise * 0.42f), V(cx + half + 2, y + 1.5f),
        }, light, dark);
        for (int k = 0; k < half * 1.1f; k++)
        {
            float u = Grain(seed + k * 3) * 2 - 1, v = Grain(seed + k * 5 + 1);
            var a = V(cx + u * half * (0.95f - v * 0.4f), y - rise * v * 0.85f);
            c.Line(a, a + V(u * 1.4f, 2.6f), dark.WithAlpha(0.65f), 0.5f);
        }
        for (float u = -0.6f; u <= 0.61f; u += 0.4f)
        {
            c.Line(V(cx + u * half * 0.7f, y - rise * 0.97f), V(cx + u * half * 1.15f, y + 1), new Rgba(96, 76, 48, 220), 0.6f);
            c.FillCircle(V(cx + u * half * 1.15f, y + 1.6f), 1.1f, FieldMid);
        }
    }

    /// <summary>A boar's head on a tall banner, with streamers.</summary>
    private static void BoarBanner(Game g, ICanvas c, float x, float bottom, float tall, Rgba team, int dir)
    {
        Pole(c, x, bottom, bottom - tall);
        float w = MathF.Sin(g.Time * 3 + x) * 1.2f, top = bottom - tall + 1;
        c.FillPolygon(new[] { V(x, top), V(x + dir * 10, top + 1 + w * 0.4f), V(x + dir * 9.5f, top + 13 + w), V(x + dir * 5, top + 10.5f + w), V(x, top + 13) }, team.WithAlpha(0.96f));
        var b = V(x + dir * 4.6f, top + 5.2f + w * 0.4f);
        c.FillEllipse(b, 2.5f, 1.9f, Plaster); c.FillEllipse(b + V(dir * 2.2f, 0.6f), 1.5f, 1.1f, Plaster);
        c.Line(b + V(dir * 2.2f, 1.2f), b + V(dir * 3.2f, -0.6f), RoofGold, 0.7f);
        c.FillPolygon(new[] { b + V(-dir * 1.4f, -1.2f), b + V(-dir * 1.8f, -3.2f), b + V(dir * 0.2f, -1.8f) }, Plaster);
        for (int k = 0; k < 2; k++) c.Line(V(x, top), V(x - dir * (5 + w), top + 5 + k * 3 + w), team.Lighter(0.35f), 0.9f);
    }

    // ------------------------------------------------------------------ Highland castle

    private static void DrawFortHighland(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1, seed = fort.Team * 17;
        var team = Game.TeamColors[fort.Team];
        bool lit = g.Night > 0.4f;
        if (fort.Level == 1)
        {
            // a drystone wall with turf on top, stakes behind it and a boar banner
            for (float x = x0 + 5; x < x1 - 3; x += 7)
            {
                float sh = h - 4 * Grain((int)x);
                Shape(c, new[] { V(x - 2, gy - 10), V(x - 1.6f, gy - sh + 4), V(x, gy - sh), V(x + 1.6f, gy - sh + 4), V(x + 2, gy - 10) }, TimberLight, TimberDark);
            }
            c.Line(V(x0 + 3, gy - h * 0.68f), V(x1 - 3, gy - h * 0.72f), TimberDark, 1.6f);
            StoneWall(c, x0, x1, gy - 15, gy, seed);
            Shape(c, new[] { V(x0 - 1, gy - 14), V(x0 + 3, gy - 18), V(x1 - 3, gy - 18), V(x1 + 1, gy - 14) }, Turf, TurfDark);
            BoarBanner(g, c, fort.X, gy - 14, 34, team, -o);
            return;
        }
        float wall = fort.Level == 2 ? h - 5 : 25;
        if (fort.Level == 4)
        {
            // a squat round keep with a timber fighting gallery and a thatched cap, standing behind the ring wall
            float kx = fort.X - o * 4, half = 18, top = gy - h + 20;
            Shape(c, new[] { V(kx - half - 3, gy), V(kx - half, top), V(kx + half, top), V(kx + half + 3, gy) }, FieldLight, FieldDark, across: true);
            Fieldstone(c, kx - half - 3, kx + half + 3, top, gy - wall + 4, seed + 5, 3);
            foreach (int s in new[] { -1, 1 })
            {
                c.FillRect(kx + s * 9 - 1.6f, top + 12, 3.2f, 7, lit ? HearthLight : DarkDoor);
                if (lit) HearthGlow(c, V(kx + s * 9, top + 15), 9, new Rgba(255, 130, 40, 130));
            }
            ShadedBox(c, kx - half - 3, top - 6, half * 2 + 6, 7.5f, TimberLight, Timber);
            for (float x = kx - half; x < kx + half + 3; x += 4.4f) c.Line(V(x, top - 6), V(x, top + 1.5f), TimberDark, 0.7f);
            for (float x = kx - half + 2; x < kx + half; x += 8.8f) c.FillRect(x - 1, top - 4, 2.4f, 2.6f, DarkDoor);
            for (float x = kx - half; x <= kx + half; x += 9) c.Line(V(x, top + 1.5f), V(x + (x < kx ? 3 : -3), top + 6), TimberDark, 1.1f);
            ThatchRoof(c, kx, top - 6, half + 4, 15, seed + 40);
            BoarBanner(g, c, kx, top - 19, 21, team, -o);
            c.FillPolygon(new[] { V(kx - 5, top + 9), V(kx + 5, top + 9), V(kx + 5, top + 27), V(kx, top + 23), V(kx - 5, top + 27) }, team.WithAlpha(0.95f));
            c.Line(V(kx - 6, top + 9), V(kx + 6, top + 9), RoofGold, 1.2f);
            c.FillCircle(V(kx, top + 15.5f), 2.6f, Plaster); c.FillCircle(V(kx, top + 15.5f), 1.2f, team.Darker(0.7f));
        }
        if (fort.Level >= 3)
        {
            // a round drum tower, wider at the foot, with a turf cap
            float tx = x0 + (o < 0 ? 11 : w - 11), half = fort.Level == 3 ? 10 : 9, top = gy - (fort.Level == 3 ? h - 13 : 46);
            Shape(c, new[] { V(tx - half - 3, gy), V(tx - half, top), V(tx + half, top), V(tx + half + 3, gy) }, FieldLight, FieldDark, across: true);
            Fieldstone(c, tx - half - 3, tx + half + 3, top, gy, seed + 9, 3);
            c.FillRect(tx - half - 1.5f, top - 2, half * 2 + 3, 3.4f, FieldMid);
            c.FillRect(tx - 1.2f, top + 8, 2.4f, 6.5f, lit ? HearthLight : DarkDoor);
            if (lit) HearthGlow(c, V(tx, top + 11), 8, new Rgba(255, 130, 40, 130));
            ThatchRoof(c, tx, top - 2, half + 2, 11, seed + 60, fort.Level == 3 ? Turf : null);
            if (fort.Level == 3) BoarBanner(g, c, tx, top - 12, 22, team, -o);
        }
        // the ring wall, a bit uneven along the top, with squat merlons
        StoneWall(c, x0, x1, gy - wall, gy, seed + 3);
        for (float x = x0; x < x1 - 4; x += 9.5f)
        {
            float mh = 3.6f + Grain((int)x + seed) * 1.6f;
            ShadedBox(c, x, gy - wall - mh, Math.Min(5.8f, x1 - x), mh + 0.5f, FieldLight, FieldMid);
        }
        // a big gate under a stone lintel
        float gx = fort.X + (fort.Level == 2 ? 0 : -o * (w / 2 - 17));
        c.FillRect(gx - 9.5f, gy - 17, 19, 17, FieldDark);
        c.FillRect(gx - 7, gy - 14.5f, 14, 14.5f, DarkDoor);
        for (float x = gx - 5; x <= gx + 5.1f; x += 3.3f) c.Line(V(x, gy - 14.5f), V(x, gy), Timber, 2.2f);
        c.Line(V(gx - 7, gy - 11), V(gx + 7, gy - 11), new Rgba(60, 60, 66, 245), 1.1f);
        c.Line(V(gx - 7, gy - 4), V(gx + 7, gy - 4), new Rgba(60, 60, 66, 245), 1.1f);
        ShadedBox(c, gx - 11, gy - 19, 22, 4, FieldLight, FieldMid);
        if (fort.Level == 2) { BoarBanner(g, c, x0 + 7, gy - wall, 24, team, 1); BoarBanner(g, c, x1 - 7, gy - wall, 24, team, -1); }
        // turf creeping up the foot of the wall
        for (float x = x0; x < x1; x += 4) c.FillEllipse(V(x + 2, gy), 3, 1.2f + Grain((int)x) * 1.4f, Turf.WithAlpha(0.8f));
    }

    // ------------------------------------------------------------------ Highland crofts and special buildings

    private static void DrawHouseHighland(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        float w = i % 2 == 0 ? 23 : 20, h = i % 3 == 1 ? 10 : 9;
        StoneWall(c, x - w / 2, x + w / 2, gy - h, gy, i * 13);
        float dx = x + (i % 2 == 0 ? -4 : 4);
        c.FillRect(dx - 2.6f, gy - 7.5f, 5.2f, 7.5f, Rgba.Mix(Timber, team, 0.45f));
        c.Line(V(dx, gy - 7.5f), V(dx, gy), TimberDark, 0.5f);
        float wx = x + (i % 2 == 0 ? 5 : -5);
        c.FillRect(wx - 1.8f, gy - 6.6f, 3.6f, 3.2f, lit ? HearthLight : new Rgba(70, 66, 70, 245));
        if (lit) HearthGlow(c, V(wx, gy - 5), 8, new Rgba(255, 130, 40, 150));
        float cx = x + (i % 2 == 0 ? w * 0.3f : -w * 0.3f);
        ShadedBox(c, cx - 1.8f, gy - h - 11, 3.6f, 6, FieldLight, FieldMid);
        ThatchRoof(c, x, gy - h, w / 2 + 0.5f, i % 3 == 2 ? 9.5f : 8.5f, i * 29, i % 3 == 2 ? Turf : null);
        Smoke(g, c, cx, gy - h - 11, i);
        // peat stacked by the wall
        for (int k = 0; k < 3; k++) c.FillRect(x - (i % 2 == 0 ? -1 : 1) * (w / 2 + 1) - 2 + k % 2, gy - 1.6f - k * 1.5f, 3.6f, 1.3f, new Rgba(74, 54, 40, 245));
    }

    private static void DrawLandmarkHighland(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground, t = g.Time;
        int d = team == 1 ? -1 : 1;
        bool lit = g.Night > 0.4f;
        switch (i)
        {
            case 0: // clan forge: a stone bothy with a fat chimney, the fire showing through a wide door
            {
                ShadedBox(c, x - 14, gy - 33, 8, 24, FieldLight, FieldMid); Fieldstone(c, x - 14, x - 6, gy - 33, gy - 14, 3);
                StoneWall(c, x - 15, x + 13, gy - 15, gy, 71);
                c.FillRect(x - 9, gy - 12, 14, 12, DarkDoor);
                float glow = 0.6f + 0.4f * MathF.Sin(t * 9 + x);
                HearthGlow(c, V(x - 3, gy - 4), 13, new Rgba(255, 120, 40, (byte)(200 * glow)));
                c.FillEllipse(V(x - 3, gy - 2), 4, 2, new Rgba(255, 180, 70, 245));
                ThatchRoof(c, x - 1, gy - 15, 16, 9, 77, Turf);
                c.FillRect(x + 7, gy - 7, 8, 2.6f, new Rgba(58, 58, 66, 250)); c.FillRect(x + 9.6f, gy - 4.5f, 2.8f, 4.5f, new Rgba(58, 58, 66, 250));
                // axes leaning on the wall
                for (int k = 0; k < 2; k++) { float ax = x + 16 + k * 3; c.Line(V(ax, gy), V(ax - 1.5f, gy - 12), Timber, 1); c.FillPolygon(new[] { V(ax - 1.5f, gy - 12), V(ax + 2.4f, gy - 13.4f), V(ax + 2.2f, gy - 8.6f), V(ax - 1.2f, gy - 9.4f) }, StoneLight); }
                if ((t * 1.3f + x) % 2 < 0.25f) for (int k = 0; k < 3; k++) c.FillCircle(V(x + 11 + k * 2 - 2, gy - 9 - k * 2), 0.8f, new Rgba(255, 220, 120, 230));
                Smoke(g, c, x - 10, gy - 33, 1.3f, 1.4f);
                break;
            }
            case 1: // beast pens: wattle fences and a turf shelter, a boar or two rooting about
            {
                ShadedBox(c, x - 16, gy - 13, 15, 13, Timber, TimberDark);
                c.FillRect(x - 12, gy - 9, 8, 9, DarkDoor);
                ThatchRoof(c, x - 8.5f, gy - 13, 9, 7, 91, Turf);
                float rx = x + 8 + MathF.Sin(t * 0.35f + x) * 5; int rd = MathF.Cos(t * 0.35f + x) > 0 ? 1 : -1;
                DrawBoar(c, V(rx, gy), rd, t * 5, 0.72f, 1, color, false);
                for (float fx = x - 1; fx <= x + 18.1f; fx += 3.8f) c.Line(V(fx, gy), V(fx, gy - 8.5f), TimberDark, 1.3f);
                for (int k = 0; k < 3; k++) for (float fx = x - 1; fx < x + 17; fx += 3.8f) c.Line(V(fx, gy - 2 - k * 2.6f), V(fx + 3.8f, gy - 2.6f - k * 2.6f), k % 2 == 0 ? TimberLight : Timber, 1.1f);
                break;
            }
            case 2: // war-horn hall: a long hall on crooked timbers with a great curled horn over the door
            {
                StoneWall(c, x - 18, x + 18, gy - 9, gy, 101);
                ShadedBox(c, x - 17, gy - 18, 34, 9.5f, TimberLight, Timber);
                for (int k = -3; k <= 3; k++) c.Line(V(x + k * 5, gy - 18), V(x + k * 5, gy - 9), TimberDark, 0.8f);
                ThatchRoof(c, x, gy - 18, 20, 14, 111);
                Shape(c, new[] { V(x - 8, gy), V(x - 8, gy - 17), V(x, gy - 27), V(x + 8, gy - 17), V(x + 8, gy) }, TimberLight, Timber);
                c.Line(V(x - 9, gy - 16), V(x + 1.5f, gy - 29.5f), TimberDark, 1.6f); c.Line(V(x + 9, gy - 16), V(x - 1.5f, gy - 29.5f), TimberDark, 1.6f);
                c.FillRect(x - 4, gy - 11, 8, 11, DarkDoor);
                if (lit) HearthGlow(c, V(x, gy - 5), 12, new Rgba(255, 140, 50, 160));
                // the horn
                var horn = new Rgba(232, 214, 170, 250);
                c.Line(V(x - 5.5f, gy - 15), V(x - 1, gy - 17.5f), horn, 1.4f); c.Line(V(x - 1, gy - 17.5f), V(x + 3.5f, gy - 16.5f), horn, 2.4f); c.Line(V(x + 3.5f, gy - 16.5f), V(x + 6, gy - 19), horn, 3.4f);
                c.FillCircle(V(x + 6.4f, gy - 19.4f), 2, new Rgba(90, 66, 44, 250));
                BoarBanner(g, c, x - 16 * d, gy - 17, 26, color, d);
                break;
            }
            default: // standing stones: weathered slabs in a ring, runes glowing on them
            {
                c.FillEllipse(V(x, gy), 19, 2.4f, Turf);
                float pulse = 0.55f + 0.45f * MathF.Sin(t * 1.7f + x);
                (float X, float H, float W, float Lean)[] slabs = { (-9, 17, 4.6f, 0.6f), (8, 18, 4.6f, -0.8f), (-15, 22, 5.6f, 1.4f), (15, 21, 5.6f, -1.2f), (0, 29, 7, 0.4f) };
                foreach (var (sx, sh, sw, lean) in slabs)
                {
                    float bx = x + sx;
                    Shape(c, new[] { V(bx - sw / 2, gy), V(bx - sw / 2 + lean, gy - sh * 0.8f), V(bx - sw * 0.2f + lean, gy - sh), V(bx + sw * 0.35f + lean, gy - sh * 0.93f), V(bx + sw / 2 + lean * 0.5f, gy) }, FieldLight, FieldDark, across: true);
                    var rune = new Rgba(120, 220, 255, (byte)(90 + 150 * pulse));
                    if (sh > 20)
                    {
                        float ry = gy - sh * 0.6f, r2 = bx + lean * 0.6f;
                        if (c.Rich) HearthGlow(c, V(r2, ry), 7, new Rgba(90, 200, 255, (byte)(110 * pulse)));
                        c.Line(V(r2, ry - 4), V(r2, ry + 4), rune, 0.9f); c.Line(V(r2, ry - 3), V(r2 + 2, ry - 1), rune, 0.8f); c.Line(V(r2, ry), V(r2 - 2, ry + 2), rune, 0.8f);
                    }
                    c.FillEllipse(V(bx, gy), sw * 0.8f, 1.5f, TurfDark);
                }
                for (int k = 0; k < 5; k++) { float hx = x - 17 + k * 8.4f; c.FillCircle(V(hx, gy - 1.4f), 0.9f, new Rgba(170, 100, 180, 240)); c.FillCircle(V(hx + 1.4f, gy - 2.2f), 0.8f, new Rgba(190, 120, 200, 240)); }
                break;
            }
        }
    }

    /// <summary>A bristly war boar with a painted harness, running when phase moves.</summary>
    private static void DrawBoar(ICanvas c, Vec2 foot, int d, float phase, float k, float alpha, Rgba harness, bool charging)
    {
        var hide = new Rgba(92, 66, 48).WithAlpha(alpha); var dark = new Rgba(56, 40, 32).WithAlpha(alpha); var halo = Halo.WithAlpha(alpha);
        Vec2 P(float x, float y) => foot + V(x * d * k, -y * k);
        for (int i = 0; i < 4; i++)
        {
            float lx = i < 2 ? -7 : 7, ph = phase + i * 1.57f, sw = charging ? MathF.Sin(ph) * 5 : MathF.Sin(phase * 0.3f + i) * 0.6f, lift = charging ? Math.Max(0, MathF.Cos(ph)) * 3 : 0;
            c.Line(P(lx + i % 2 * 2, 8), P(lx + sw, lift), halo, 3.6f * k); c.Line(P(lx + i % 2 * 2, 8), P(lx + sw, lift), i % 2 == 0 ? dark : hide, 2.3f * k);
        }
        c.FillEllipse(P(0, 11.5f), 12.6f * k, 7.6f * k, halo); c.FillEllipse(P(9, 10.5f), 7 * k, 5.6f * k, halo);
        c.FillEllipse(P(0, 11.5f), 11.6f * k, 6.6f * k, hide); c.FillEllipse(P(-1, 9.5f), 9.5f * k, 4 * k, dark.WithAlpha(0.6f));
        c.FillEllipse(P(9, 10.5f), 6 * k, 4.7f * k, hide); c.FillEllipse(P(14, 9), 2.8f * k, 2 * k, new Rgba(140, 100, 84).WithAlpha(alpha));
        for (int i = 0; i < 7; i++) c.Line(P(-9 + i * 2.6f, 17 + MathF.Sin(i * 0.9f)), P(-10.5f + i * 2.6f, 20 + MathF.Sin(i * 0.9f)), dark, 1.1f * k);
        c.FillPolygon(new[] { P(6, 14), P(7, 18), P(9.4f, 14.4f) }, dark);
        c.Line(P(12.6f, 8), P(14.8f, 11.6f), new Rgba(245, 240, 220).WithAlpha(alpha), 1.4f * k);
        c.FillCircle(P(9.8f, 12), 0.9f * k, (charging ? new Rgba(255, 90, 50) : new Rgba(20, 18, 18)).WithAlpha(alpha));
        c.Line(P(-10, 13), P(-14, 15 + MathF.Sin(phase)), dark, 1.1f * k);
        c.Line(P(3, 17.6f), P(3, 5.6f), harness.WithAlpha(alpha), 1.8f * k); c.Line(P(-5, 17.4f), P(-5, 5.8f), harness.WithAlpha(alpha), 1.4f * k);
    }
}
