namespace StickmanBattles.Core;

/// <summary>v6.3: the Desert kingdom: warm sandstone, glazed blue domes, keyhole arches, awnings and palms; and the helpers kingdoms send out.</summary>
public static partial class Painter
{
    private static readonly Rgba Sand1 = new(240, 208, 152, 250), Sand2 = new(202, 156, 102, 250), Sand3 = new(150, 108, 70, 250);
    private static readonly Rgba Glaze = new(38, 140, 168, 250), GlazeDark = new(20, 82, 118, 250);
    private static readonly Rgba Palm = new(84, 146, 70, 250), PalmDark = new(48, 96, 48, 250), Shade = new(70, 44, 36, 245);

    private static void Dome(ICanvas c, float cx, float y, float half, float rise, Rgba col)
    {
        // an onion-ish dome: it swells a little before it draws in to the finial
        var p = new List<Vec2>();
        for (int k = 0; k <= 20; k++)
        {
            float a = k / 20f * 2 - 1, u = MathF.Abs(a), r = u > 0.8f ? 1 + (1 - u) * 0.35f : MathF.Cos(MathF.Asin(Math.Min(1, (0.8f - u) / 0.8f)) * 0.98f) * 1.07f;
            float up = u > 0.8f ? (1 - u) / 0.2f * 0.24f : 0.24f + (0.8f - u) / 0.8f * 0.76f;
            p.Add(V(cx + Math.Sign(a) * half * r, y - rise * up));
        }
        p[10] = V(cx, y - rise * 1.08f);
        Shape(c, p.ToArray(), col.Lighter(0.25f), col.Darker(0.62f), across: true);
        foreach (float s in new[] { -0.5f, 0f, 0.5f }) c.Line(V(cx + s * half, y - 1), V(cx + s * half * 0.5f, y - rise * 0.86f), col.Lighter(0.45f).WithAlpha(0.45f), 0.6f);
        c.Line(V(cx - half, y), V(cx + half, y), RoofGold, 1.4f);
        c.Line(V(cx, y - rise * 1.05f), V(cx, y - rise * 1.05f - 4.5f), RoofGold, 0.9f); c.FillCircle(V(cx, y - rise * 1.05f - 2), 1.2f, RoofGold);
    }

    private static void SandWall(ICanvas c, float x0, float x1, float top, float bottom, bool across = false)
    {
        ShadedBox(c, x0, top, x1 - x0, bottom - top, Sand1, Sand2, across);
        for (float y = bottom - 6; y > top + 2; y -= 6)
        {
            c.Line(V(x0, y), V(x1, y), Sand3.WithAlpha(0.35f), 0.5f);
            for (float x = x0 + 3 + ((int)(y / 6) & 1) * 5; x < x1; x += 10) c.Line(V(x, y), V(x, y + 6), Sand3.WithAlpha(0.28f), 0.45f);
        }
    }

    /// <summary>Stepped merlons, like little stairways.</summary>
    private static void StepMerlons(ICanvas c, float x0, float x1, float y, float size = 6)
    {
        int n = Math.Max(2, (int)((x1 - x0) / (size * 1.35f))); float gap = (x1 - x0 - size) / (n - 1);
        for (int k = 0; k < n; k++)
        {
            float x = x0 + k * gap;
            c.FillRect(x - 0.6f, y - size * 0.45f - 0.6f, size + 1.2f, size * 0.45f + 0.6f, Halo.WithAlpha(0.6f));
            c.FillRect(x, y - size * 0.45f, size, size * 0.5f, Sand1); c.FillRect(x + size * 0.25f, y - size * 0.85f, size * 0.5f, size * 0.45f, Sand1);
        }
    }

    private static void Keyhole(ICanvas c, float x, float bottom, float w, float h, Rgba inside, Rgba? trim = null)
    {
        void Hole(float grow, Rgba q) { c.FillRect(x - w * 0.36f - grow, bottom - h * 0.6f, w * 0.72f + grow * 2, h * 0.6f, q); c.FillCircle(V(x, bottom - h * 0.68f), w * 0.5f + grow, q); c.FillPolygon(new[] { V(x - w * 0.3f - grow, bottom - h * 0.86f), V(x, bottom - h - grow * 1.4f - 1), V(x + w * 0.3f + grow, bottom - h * 0.86f) }, q); }
        Hole(1.3f, trim ?? Glaze); Hole(0, inside);
    }

    private static void PalmTree(Game g, ICanvas c, float x, float gy, float tall, int lean)
    {
        var top = V(x + lean * tall * 0.18f, gy - tall); var mid = V(x + lean * tall * 0.04f, gy - tall * 0.5f);
        c.Line(V(x, gy), mid, Halo.WithAlpha(0.7f), 3.4f); c.Line(mid, top, Halo.WithAlpha(0.7f), 3);
        c.Line(V(x, gy), mid, new Rgba(140, 102, 64, 250), 2.2f); c.Line(mid, top, new Rgba(140, 102, 64, 250), 1.8f);
        for (float t = 0.12f; t < 0.95f; t += 0.13f) { var p = t < 0.5f ? Vec2.Lerp(V(x, gy), mid, t * 2) : Vec2.Lerp(mid, top, t * 2 - 1); c.Line(p + V(-1.1f, 0), p + V(1.1f, -0.6f), new Rgba(96, 66, 42, 220), 0.6f); }
        for (int k = 0; k < 7; k++)
        {
            float a = -MathF.PI / 2 + (k - 3) * 0.62f + MathF.Sin(g.Time * 1.2f + k + x) * 0.05f, len = tall * 0.34f;
            var e1 = top + Vec2.Polar(a, len * 0.6f); var e2 = e1 + V(MathF.Cos(a) * len * 0.5f, len * 0.34f);
            var q = k % 2 == 0 ? Palm : PalmDark; c.Line(top, e1, q, 2.1f); c.Line(e1, e2, q, 1.4f);
        }
        c.FillCircle(top + V(-1.2f, 1.6f), 1, new Rgba(176, 104, 40, 250)); c.FillCircle(top + V(1.1f, 2), 1, new Rgba(176, 104, 40, 250));
    }

    private static void Pennon(Game g, ICanvas c, float x, float bottom, float tall, Rgba team, int dir)
    {
        Pole(c, x, bottom, bottom - tall, 1.1f);
        float w = MathF.Sin(g.Time * 4 + x) * 1.5f, top = bottom - tall + 0.8f;
        c.FillPolygon(new[] { V(x, top), V(x + dir * 15, top + 3.4f + w), V(x, top + 7) }, team.WithAlpha(0.96f));
        c.FillCircle(V(x + dir * 3.6f, top + 3.5f + w * 0.2f), 1.2f, RoofGold);
    }

    private static void DrawFortDesert(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1;
        var team = Game.TeamColors[fort.Team];
        bool lit = g.Night > 0.4f;
        var pane = lit ? new Rgba(255, 206, 116, 250) : Shade;
        if (fort.Level == 1)
        {
            // a low mud-brick wall in front of a striped tent
            float tx = fort.X + o * 4;
            Shape(c, new[] { V(tx - 17, gy), V(tx - 13, gy - 17), V(tx, gy - h - 3), V(tx + 13, gy - 17), V(tx + 17, gy) }, White1, Sand1);
            foreach (int s in new[] { -1, 1 }) c.FillPolygon(new[] { V(tx, gy - h - 3), V(tx + s * 5, gy - 17), V(tx + s * 6.5f, gy), V(tx + s * 11.5f, gy), V(tx + s * 9.4f, gy - 17) }, team.WithAlpha(0.92f));
            c.FillPolygon(new[] { V(tx - 3, gy), V(tx, gy - 17), V(tx + 3, gy) }, Shade);
            Pennon(g, c, tx, gy - h - 2, 15, team, -o);
            SandWall(c, x0, x1, gy - 12, gy); StepMerlons(c, x0, x1, gy - 12, 5);
            PalmTree(g, c, fort.X - o * 19, gy, 33, -o);
            return;
        }
        float wall = fort.Level == 2 ? h - 5 : 25;
        void Tower(float tx, float top, float half, bool dome, bool flag)
        {
            Shape(c, new[] { V(tx - half - 1.5f, gy), V(tx - half, top), V(tx + half, top), V(tx + half + 1.5f, gy) }, Sand1, Sand3, across: true);
            for (float y = top + 14; y < gy - 8; y += 16) Keyhole(c, tx, y, half * 0.55f, 7, pane, Sand3);
            c.FillRect(tx - half, top + 3, half * 2, 2.6f, Glaze); for (float x = tx - half + 1.4f; x < tx + half; x += 2.8f) c.FillCircle(V(x, top + 4.3f), 0.7f, White1);
            ShadedBox(c, tx - half - 2, top - 2, half * 2 + 4, 3, Sand1, Sand2);
            if (dome) { Dome(c, tx, top - 2, half, half * 1.15f, Glaze); if (flag) Pennon(g, c, tx, top - half * 1.2f - 5, 13, team, -o); }
            else { StepMerlons(c, tx - half - 2, tx + half + 2, top - 2, 5); if (flag) Pennon(g, c, tx, top - 4, 17, team, -o); }
        }
        if (fort.Level == 4)
        {
            // the palace: a great glazed dome over an arcade, slim towers either side
            float kx = fort.X, top = gy - 41;
            Tower(kx + o * 27, gy - h + 9, 5, true, false);
            Tower(kx - o * 25, gy - h + 23, 5, true, false);
            SandWall(c, kx - 20, kx + 20, top, gy - wall + 4);
            for (int k = -1; k <= 1; k++) { Keyhole(c, kx + k * 11.5f, gy - wall + 1, 6.4f, 12.5f, pane); if (lit) HearthGlow(c, V(kx + k * 11.5f, gy - wall - 6), 9, new Rgba(255, 180, 80, 110)); }
            c.FillRect(kx - 21, top - 1, 42, 2.4f, Glaze);
            ShadedBox(c, kx - 14, top - 6, 28, 5.4f, Sand1, Sand2);
            for (float x = kx - 11; x <= kx + 11.1f; x += 5.5f) c.FillRect(x - 0.9f, top - 5, 1.8f, 3.4f, pane);
            Dome(c, kx, top - 6, 14, 18, Glaze);
            Pennon(g, c, kx, top - 28, 14, team, -o);
        }
        if (fort.Level == 3) Tower(x0 + (o < 0 ? 11 : w - 11), gy - h + 14, 9, true, true);
        SandWall(c, x0, x1, gy - wall, gy); StepMerlons(c, x0, x1, gy - wall, 6.4f);
        c.FillRect(x0, gy - wall + 3, w, 2.2f, Glaze); for (float x = x0 + 2; x < x1; x += 4) c.FillPolygon(new[] { V(x, gy - wall + 3), V(x + 1.4f, gy - wall + 4.1f), V(x, gy - wall + 5.2f), V(x - 1.4f, gy - wall + 4.1f) }, White1);
        float gx = fort.X - o * (fort.Level == 2 ? 0 : fort.Level == 3 ? 12 : w / 2 - 20);
        SandWall(c, gx - 10, gx + 10, gy - wall - 3, gy); StepMerlons(c, gx - 10, gx + 10, gy - wall - 3, 5);
        Keyhole(c, gx, gy, 12, 19, Shade);
        for (int k = -1; k <= 1; k++) c.Line(V(gx + k * 2.8f, gy), V(gx + k * 2.8f, gy - 12), Timber, 2); c.FillCircle(V(gx - 1.4f, gy - 6), 0.6f, RoofGold); c.FillCircle(V(gx + 1.4f, gy - 6), 0.6f, RoofGold);
        // carpets hung over the wall in the side's colours
        foreach (int s in fort.Level == 2 ? new[] { -1, 1 } : new[] { o })
        {
            float bx = gx + s * (fort.Level == 2 ? 19 : 21);
            c.FillRect(bx - 4, gy - wall + 7, 8, 13, team.WithAlpha(0.96f)); c.FillRect(bx - 4, gy - wall + 9, 8, 1, RoofGold); c.FillRect(bx - 4, gy - wall + 17, 8, 1, RoofGold);
            c.FillPolygon(new[] { V(bx, gy - wall + 10.6f), V(bx + 2.6f, gy - wall + 13.4f), V(bx, gy - wall + 16.2f), V(bx - 2.6f, gy - wall + 13.4f) }, White1);
        }
        if (fort.Level == 2) Pennon(g, c, gx, gy - wall - 5, 20, team, -o);
        PalmTree(g, c, fort.X + o * (w / 2 - (fort.Level == 4 ? 14 : 5)), gy, fort.Level == 2 ? 46 : 30, o);
    }

    private static void DrawHouseDesert(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        float w = i % 2 == 0 ? 20 : 18, h = i % 3 == 1 ? 17 : 13;
        var pane = lit ? new Rgba(255, 206, 116, 250) : Shade;
        bool domed = i % 3 == 2;
        if (domed) Dome(c, x, gy - h, 7, 8, i % 2 == 0 ? Glaze : White2);
        else if (i % 3 == 0) { ShadedBox(c, x + 1, gy - h - 8, w / 2 - 2, 8.5f, Sand1, Sand2); c.FillRect(x + 4, gy - h - 6, 2.6f, 3.4f, pane); }
        ShadedBox(c, x - w / 2, gy - h, w, h, Sand1, Sand2);
        ShadedBox(c, x - w / 2 - 0.8f, gy - h - 1.6f, w + 1.6f, 2.2f, Sand1.Lighter(0.2f), Sand2);
        for (float bx = x - w / 2 + 2.4f; bx < x + w / 2; bx += 3.8f) c.FillCircle(V(bx, gy - h + 2.8f), 0.8f, Timber);   // roof beams poking out
        float dx = x + (i % 2 == 0 ? -4.4f : 4.4f), wx = x - (dx - x);
        Keyhole(c, dx, gy, 5, 9, Rgba.Mix(Shade, team, 0.35f), Glaze);
        c.FillRect(wx - 1.8f, gy - 8.6f, 3.6f, 3.6f, pane); for (int k = -1; k <= 1; k++) c.Line(V(wx + k * 1.1f, gy - 8.6f), V(wx + k * 1.1f, gy - 5), Sand3, 0.4f);
        if (lit) HearthGlow(c, V(wx, gy - 7), 7, new Rgba(255, 180, 80, 120));
        // a striped awning over the window, a rug on the roof edge or a pot by the door
        for (int k = 0; k < 4; k++) c.FillPolygon(new[] { V(wx - 4 + k * 2, gy - 10), V(wx - 2 + k * 2, gy - 10), V(wx - 2.4f + k * 2.3f, gy - 7.6f), V(wx - 4.8f + k * 2.3f, gy - 7.6f) }, k % 2 == 0 ? team.WithAlpha(0.95f) : White1);
        c.FillEllipse(V(wx + (i % 2 == 0 ? 3.4f : -3.4f), gy - 1.9f), 1.7f, 1.9f, new Rgba(178, 96, 62, 250)); c.FillRect(wx + (i % 2 == 0 ? 3.4f : -3.4f) - 0.9f, gy - 4.4f, 1.8f, 0.9f, new Rgba(140, 72, 46, 250));
        if (i % 3 == 1) PalmTree(g, c, x + w / 2 + 2, gy, 25, 1);
    }

    private static void DrawLandmarkDesert(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground, t = g.Time;
        bool lit = g.Night > 0.4f;
        switch (i)
        {
            case 0: // bazaar: stalls under striped awnings, spice heaps, gilded blades and hanging lamps
            {
                SandWall(c, x - 17, x + 17, gy - 21, gy); StepMerlons(c, x - 17, x + 17, gy - 21, 5);
                for (int k = -1; k <= 1; k++) Keyhole(c, x + k * 11, gy, 7.4f, 16, Shade, Sand3);
                for (int s = 0; s < 2; s++)
                {
                    float ax = x - 9 + s * 18; var a = s == 0 ? color : Glaze; float wv = MathF.Sin(t * 1.7f + s) * 0.5f;
                    foreach (int p in new[] { -1, 1 }) c.Line(V(ax + p * 7.4f, gy), V(ax + p * 7.4f, gy - 11.5f), Timber, 1);
                    for (int k = 0; k < 6; k++) c.FillPolygon(new[] { V(ax - 6.6f + k * 2.2f, gy - 15), V(ax - 4.4f + k * 2.2f, gy - 15), V(ax - 6 + k * 2.8f, gy - 10.4f + wv), V(ax - 8.6f + k * 2.8f, gy - 10.4f + wv) }, k % 2 == 0 ? a.WithAlpha(0.97f) : White1);
                    ShadedBox(c, ax - 7, gy - 5, 14, 5, TimberLight, Timber);
                }
                Rgba[] spice = { new(214, 96, 30), new(236, 180, 50), new(150, 50, 40), new(110, 140, 60) };
                for (int k = 0; k < 4; k++) c.FillPolygon(new[] { V(x - 15 + k * 3.3f, gy - 5), V(x - 13.4f + k * 3.3f, gy - 8), V(x - 11.8f + k * 3.3f, gy - 5) }, spice[k]);
                for (int k = 0; k < 3; k++) { var b = V(x + 4.6f + k * 4, gy - 5.4f); c.Line(b, b + V(2, -4.2f), RoofGold, 1.2f); c.Line(b + V(0.1f, -1.3f), b + V(1.5f, -0.7f), Timber, 0.8f); if (MathF.Sin(t * 2 + k * 2) > 0.9f) c.FillCircle(b + V(2, -4.2f), 1.2f, White1); }
                for (int k = 0; k < 3; k++) { float lx = x - 11 + k * 11; c.Line(V(lx, gy - 21), V(lx, gy - 18), Shade, 0.5f); c.FillEllipse(V(lx, gy - 16.6f), 1.4f, 1.7f, lit ? new Rgba(255, 190, 90, 250) : RoofGold); if (lit) HearthGlow(c, V(lx, gy - 16.6f), 9, new Rgba(255, 170, 70, 150)); }
                break;
            }
            case 1: // desert stable: arches open to the yard, a horse in each, a trough
            {
                SandWall(c, x - 18, x + 18, gy - 20, gy); StepMerlons(c, x - 18, x + 18, gy - 20, 5.4f);
                c.FillRect(x - 18, gy - 18, 36, 1.8f, Glaze);
                for (int k = -1; k <= 1; k += 2)
                {
                    float hx = x + k * 8.5f; Keyhole(c, hx, gy, 10, 16, Shade, Sand3);
                    float nod = MathF.Sin(t * 0.8f + k * 2 + x) * 1.2f; var coat = k < 0 ? new Rgba(232, 222, 206, 250) : new Rgba(120, 66, 38, 250);
                    c.Line(V(hx + 2, gy - 3), V(hx - 1 , gy - 9 + nod), coat, 3.6f); c.FillEllipse(V(hx - 3, gy - 9.4f + nod), 3.1f, 1.7f, coat); c.Line(V(hx - 0.4f, gy - 10.4f + nod), V(hx, gy - 12.4f + nod), coat, 1);
                    c.Line(V(hx + 1, gy - 10 + nod), V(hx + 3, gy - 4), coat.Darker(0.55f), 1.1f); c.Line(V(hx - 4, gy - 10.6f + nod), V(hx - 3.6f, gy - 8 + nod), color, 0.8f); c.FillCircle(V(hx - 2.6f, gy - 10 + nod), 0.45f, Shade);
                    c.FillRect(hx - 5, gy - 5, 10, 1.4f, Timber);
                }
                ShadedBox(c, x - 5, gy - 3.4f, 10, 3.4f, Sand2, Sand3); c.FillRect(x - 4.4f, gy - 3.6f, 8.8f, 1.1f, new Rgba(90, 180, 210, 245));
                Dome(c, x, gy - 21, 6, 7, White2); PalmTree(g, c, x + 19, gy, 31, 1);
                break;
            }
            case 2: // water garden: a tiled basin with a fountain, flowers and palms
            {
                PalmTree(g, c, x - 14, gy, 34, -1); PalmTree(g, c, x + 13, gy, 28, 1);
                foreach (int s in new[] { -1, 1 }) { SandWall(c, x + s * 8.5f - 1.4f, x + s * 8.5f + 1.4f, gy - 21, gy); }
                Shape(c, new[] { V(x - 11, gy - 20), V(x - 9, gy - 23), V(x + 9, gy - 23), V(x + 11, gy - 20) }, Glaze.Lighter(0.2f), GlazeDark);
                for (int s = -1; s <= 1; s++) c.FillCircle(V(x + s * 5, gy - 18), 1.6f, new Rgba(214, 70, 120, 230));
                for (int k = 0; k < 6; k++) c.FillCircle(V(x - 7 + k * 2.8f, gy - 19 + (k & 1)), 1.5f, Palm);
                c.FillRect(x - 1.6f, gy - 10, 3.2f, 6, White2); c.FillEllipse(V(x, gy - 10), 5.6f, 1.6f, White1); c.FillEllipse(V(x, gy - 10.4f), 4.6f, 1, new Rgba(110, 200, 226, 245));
                for (int k = 0; k < 14; k++)
                {
                    float p = (t * 0.9f + k / 14f) % 1f; int s = k % 2 == 0 ? 1 : -1; float rch = 3 + k % 3 * 1.6f;
                    c.FillCircle(V(x + s * rch * p, gy - 11 - 12 * p + 18 * p * p), 0.75f, new Rgba(180, 228, 246, 235));
                }
                ShadedBox(c, x - 15, gy - 4.4f, 30, 4.4f, White1, White2); for (float q = x - 13.6f; q < x + 14; q += 3.4f) c.FillPolygon(new[] { V(q, gy - 3.6f), V(q + 1.4f, gy - 2.2f), V(q, gy - 0.8f), V(q - 1.4f, gy - 2.2f) }, Glaze);
                c.FillRect(x - 14, gy - 5, 28, 1.3f, new Rgba(110, 200, 226, 245)); for (int k = 0; k < 4; k++) { float gx = x - 12 + (k * 7 + t * 2) % 24; c.Line(V(gx, gy - 4.5f), V(gx + 2.4f, gy - 4.5f), White1.WithAlpha(0.8f), 0.6f); }
                break;
            }
            default: // observatory: a round tower with a split dome and a brass telescope following the sky
            {
                Shape(c, new[] { V(x - 12, gy), V(x - 9, gy - 30), V(x + 9, gy - 30), V(x + 12, gy) }, Sand1, Sand3, across: true);
                for (float y = gy - 8; y > gy - 28; y -= 7) c.Line(V(x - 11, y), V(x + 11, y), Sand3.WithAlpha(0.35f), 0.5f);
                Keyhole(c, x, gy, 6, 11, Shade); foreach (int s in new[] { -1, 1 }) Keyhole(c, x + s * 5, gy - 16, 3, 7, lit ? new Rgba(255, 206, 116, 250) : Shade, Sand3);
                // a painted band of stars
                c.FillRect(x - 9.6f, gy - 28.6f, 19.2f, 4, GlazeDark); for (int k = 0; k < 5; k++) Star(c, V(x - 7.4f + k * 3.7f, gy - 26.6f), 1.3f, RoofGold);
                ShadedBox(c, x - 11, gy - 32, 22, 2.6f, Sand1, Sand2);
                float aim = -1.05f + MathF.Sin(t * 0.18f + x) * 0.5f; int dir = team == 1 ? -1 : 1; var at = V(x, gy - 39);
                var u = V(MathF.Cos(aim) * dir, MathF.Sin(aim));
                c.Line(at, at + u * 17, Halo.WithAlpha(0.7f), 4.6f); c.Line(at, at + u * 11, RoofGold.Darker(0.8f), 3.4f); c.Line(at + u * 10, at + u * 17, RoofGold, 2.5f); c.FillCircle(at + u * 17, 1.4f, new Rgba(160, 220, 246, 250));
                Dome(c, x, gy - 32, 9, 12, Glaze);
                if (g.Night > 0.4f) c.Glow(at + u * 17, 9, new Rgba(160, 210, 255, 130));
                break;
            }
        }
    }

    // ------------------------------------------------------------------ helpers sent out by special buildings

    private static void DrawHelper(Game g, ICanvas c, Helper h)
    {
        float a = MathUtil.Clamp01(h.Fade), gy = g.Ground;
        var col = h.Team is 0 or 1 ? Game.TeamColors[h.Team] : g.CurrentReign is { } r ? ColorOf(r.King) : RoofGold;
        switch (h.Kind)
        {
            case HelperKind.Tank: DrawSteamTank(g, c, h, col, a); break;
            case HelperKind.Boar: DrawBoar(c, V(h.X, gy), h.Dir, h.Phase * 0.11f, 1.15f, a, col, true); break;
            case HelperKind.Monk:
            {
                var robe = new Rgba(150, 108, 72).WithAlpha(a); var dark = new Rgba(104, 72, 48).WithAlpha(a);
                float st = MathF.Sin(h.Phase * 0.22f) * 4, x = h.X; int d = h.Dir;
                c.SoftEllipse(V(x, gy + 1), 11, 2.4f, new Rgba(0, 0, 0, 80).WithAlpha(a));
                c.Line(V(x - st, gy - 8), V(x - st, gy - 1), dark, 3.4f); c.Line(V(x + st, gy - 8), V(x + st, gy - 1), dark, 3.4f);
                Shape(c, new[] { V(x - 9, gy - 4), V(x - 5.4f, gy - 46), V(x + 5.4f, gy - 46), V(x + 9, gy - 4) }, new Rgba(176, 130, 88).WithAlpha(a), dark);
                c.Line(V(x - 6.6f, gy - 28), V(x + 6.6f, gy - 28), new Rgba(240, 230, 200).WithAlpha(a), 1.8f); c.Line(V(x + d * 2, gy - 28), V(x + d * 3, gy - 15), new Rgba(240, 230, 200).WithAlpha(a), 1.2f);
                c.FillCircle(V(x + d, gy - 53), 8.4f, dark); c.FillCircle(V(x + d * 2.4f, gy - 53), 6.4f, new Rgba(226, 184, 148).WithAlpha(a));
                c.FillPolygon(new[] { V(x - d * 7.4f, gy - 48), V(x - d * 6, gy - 60), V(x + d * 2, gy - 62.4f), V(x + d * 3, gy - 58), V(x - d * 2, gy - 54), V(x - d * 2, gy - 45) }, robe);
                c.FillCircle(V(x + d * 5, gy - 54), 0.9f, new Rgba(30, 24, 22).WithAlpha(a)); c.Line(V(x + d * 3, gy - 49), V(x + d * 5, gy - 44), new Rgba(236, 232, 224).WithAlpha(a), 3);
                var hand = V(x + d * 11, gy - 40 - (h.Healing ? 4 : 0)); c.Line(V(x + d * 3, gy - 42), hand, robe, 3.8f);
                c.Line(V(hand.X, gy), V(hand.X, gy - 66), new Rgba(130, 90, 54).WithAlpha(a), 2); Star(c, V(hand.X, gy - 69), 4, RoofGold.WithAlpha(a));
                if (h.Healing) HearthGlow(c, V(hand.X, gy - 66), 22 + 3 * MathF.Sin(g.Time * 8), new Rgba(255, 226, 130, (byte)(190 * a)));
                break;
            }
            case HelperKind.Ship:
            {
                float x = h.X, bob = MathF.Sin(g.Time * 2) * 1.2f, y = gy - 2 + bob; int d = h.Dir; Vec2 P(float px, float py) => V(x + px * d, y - py); Rgba A(Rgba q) => q.WithAlpha(a);
                c.Line(P(-6, 10), P(-6, 62), A(TimberDark), 2.2f); c.Line(P(-21, 58), P(9, 58), A(TimberDark), 1.7f);
                float bl = 5 + MathF.Sin(g.Time * 1.7f) * 1.3f;
                Shape(c, new[] { P(-20, 57), P(8, 57), P(9 + bl, 42), P(8, 27), P(-20, 27), P(-19 + bl, 42) }, A(White1), A(White2));
                Star(c, P(-5 + bl * 0.6f, 42), 7, A(col)); Flag(g, c, P(-6, 69), 15, 6, A(col), d); c.Line(P(-6, 58), P(-6, 69), A(TimberDark), 1.3f);
                // the catapult on the foredeck
                float sw = h.Left < 2 && h.Wait > 1.9f ? 1 : 0; c.Line(P(8, 13), P(14, 22), A(Timber), 2); c.Line(P(20, 13), P(14, 22), A(Timber), 2);
                var arm = P(14 + (sw > 0 ? 6 : -10), sw > 0 ? 35 : 25); c.Line(P(14, 21), arm, A(TimberLight), 2.2f); if (sw == 0 && h.Left > 0 && !h.GoingHome) c.FillCircle(arm, 3, A(StoneMid));
                Shape(c, new[] { P(-34, 20), P(-29, 7), P(-20, 1), P(18, 1), P(28, 8), P(34, 17), P(24, 13.5f), P(-22, 13.5f), P(-24, 20) }, A(Pale), A(PaleDark));
                for (int k = 0; k < 3; k++) c.Line(P(-27 + k * 2, 10.5f - k * 3), P(27 - k * 3, 10.5f - k * 3), A(PaleDark.Darker(0.7f)), 0.7f);
                c.Line(P(-23, 13.5f), P(25, 13.5f), A(SlateBlue), 1.8f); c.Line(P(33, 16.5f), P(43, 21), A(TimberDark), 1.6f);
                var ink = A(new Rgba(66, 56, 52)); foreach (float mx in new[] { -15f, 2f }) { c.Line(P(mx, 14), P(mx, 21), ink, 1.9f); c.FillCircle(P(mx, 23.6f), 2.3f, ink); }
                for (int k = 0; k < 12; k++) { float fx = x - 36 + k * 6.4f, wv = MathF.Sin(g.Time * 3.4f + k); c.Line(V(fx, gy - 1.6f + wv), V(fx + 5, gy - 1.6f - wv), new Rgba(150, 206, 234, 230).WithAlpha(a), 2.2f); c.Line(V(fx, gy - 3 + wv), V(fx + 3, gy - 3 - wv), new Rgba(235, 248, 255, 230).WithAlpha(a), 1); }
                break;
            }
            default: DrawLongship(g, c, V(h.X, gy - 1 + MathF.Sin(g.Time * 3)), h.Dir, h.Phase + 1, 1.25f, a, col, sail: true, crew: 5); break;
        }
    }
}
