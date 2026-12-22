namespace StickmanBattles.Core;

/// <summary>
/// v6.4: what each age looks like. The Stone Age is the look each kingdom had before. The Wood Age has its own timber
/// castles and huts; Iron, Gunpowder and Steam dress the stone ones with straps and braziers, bastions and cannons,
/// then clocks, chimneys, pipes and gas lamps. Every kingdom keeps its own style throughout.
/// </summary>
public static partial class Painter
{
    private static readonly Rgba Iron = new(62, 64, 72, 250), IronLight = new(112, 116, 128, 250);
    private static readonly Rgba BrassLight = new(236, 196, 96, 250), BrassDark = new(150, 108, 44, 250);
    private static readonly Rgba Brick = new(168, 92, 68, 248), BrickDark = new(112, 58, 46, 248);
    private static readonly Rgba GasLight = new(196, 255, 214, 250);

    // ------------------------------------------------------------------ timber versions of stone things

    /// <summary>Draws through another canvas with stone, slate and plaster turned to timber, thatch and daub.</summary>
    private sealed class TimberCanvas : ICanvas
    {
        private readonly ICanvas _c;
        public TimberCanvas(ICanvas inner) => _c = inner;
        private static Rgba T(Rgba q)
        {
            int hi = Math.Max(q.R, Math.Max(q.G, q.B)), lo = Math.Min(q.R, Math.Min(q.G, q.B));
            if (q.A < 200 || hi - lo > 46 + (q.B >= q.R ? 14 : 0) || hi < 58) return q;       // smoke, colours and ink stay as they are
            float lum = (q.R + q.G + q.B) / 765f;
            var to = lum < 0.6f ? Rgba.Mix(new Rgba(78, 52, 32), new Rgba(178, 134, 84), (lum - 0.2f) / 0.4f) : Rgba.Mix(new Rgba(178, 134, 84), new Rgba(222, 192, 142), (lum - 0.6f) / 0.4f);
            return to with { A = q.A };
        }
        public void Line(Vec2 a, Vec2 b, Rgba color, float width) => _c.Line(a, b, T(color), width);
        public void Circle(Vec2 c, float r, Rgba color, float width) => _c.Circle(c, r, T(color), width);
        public void FillCircle(Vec2 c, float r, Rgba color) => _c.FillCircle(c, r, T(color));
        public void FillEllipse(Vec2 c, float rx, float ry, Rgba color) => _c.FillEllipse(c, rx, ry, T(color));
        public void FillPolygon(Vec2[] pts, Rgba color) => _c.FillPolygon(pts, T(color));
        public void FillRect(float x, float y, float w, float h, Rgba color) => _c.FillRect(x, y, w, h, T(color));
        public void Text(string text, Vec2 pos, float size, Rgba color, bool centered) => _c.Text(text, pos, size, color, centered);
        public bool Rich => _c.Rich;
        public void FillPolygonGradient(Vec2[] pts, Vec2 p0, Rgba c0, Vec2 p1, Rgba c1) => _c.FillPolygonGradient(pts, p0, T(c0), p1, T(c1));
        public void FillCircleShaded(Vec2 c, float r, Vec2 light, Rgba hi, Rgba mid, Rgba lo) => _c.FillCircleShaded(c, r, light, T(hi), T(mid), T(lo));
        public void Glow(Vec2 c, float r, Rgba color) => _c.Glow(c, r, color);
        public void SoftEllipse(Vec2 c, float rx, float ry, Rgba color) => _c.SoftEllipse(c, rx, ry, color);
        public void Additive(bool on) => _c.Additive(on);
        public void LineGradient(Vec2 a, Vec2 b, Rgba c0, Rgba c1, float width) => _c.LineGradient(a, b, T(c0), T(c1), width);
    }

    // ------------------------------------------------------------------ Wood Age castles

    /// <summary>A roof of whatever grows nearby: thatch, a swept Japanese thatch, planks or striped cloth.</summary>
    private static void WoodRoof(ICanvas c, int culture, float cx, float y, float half, float rise, Rgba team, int seed)
    {
        switch (culture)
        {
            case Game.Japanese: JRoof(c, cx, y, half, rise, Thatch); break;
            case Game.Harbour:
                Gable(c, cx, y, half, rise, PaleDark);
                c.Line(V(cx - half, y), V(cx, y - rise), Pale, 1.2f); c.Line(V(cx, y - rise), V(cx + half, y), Pale, 1.2f);
                break;
            case Game.Desert:
                Shape(c, new[] { V(cx - half, y), V(cx - half * 0.35f, y - rise * 0.5f), V(cx, y - rise), V(cx + half * 0.35f, y - rise * 0.5f), V(cx + half, y) }, White1, Sand1);
                foreach (int s in new[] { -1, 1 }) c.FillPolygon(new[] { V(cx, y - rise), V(cx + s * half * 0.2f, y - rise * 0.5f), V(cx + s * half * 0.36f, y), V(cx + s * half * 0.7f, y), V(cx + s * half * 0.35f, y - rise * 0.5f) }, team.WithAlpha(0.92f));
                for (float x = cx - half; x < cx + half - 1; x += 3) c.FillPolygon(new[] { V(x, y), V(x + 3, y), V(x + 1.5f, y + 2) }, team.WithAlpha(0.92f));
                break;
            default: ThatchRoof(c, cx, y, half, rise, seed); break;
        }
    }

    private static void WoodBanner(Game g, ICanvas c, int culture, float x, float bottom, float tall, Rgba team, int dir)
    {
        switch (culture)
        {
            case Game.Japanese: Nobori(g, c, x, bottom, tall + 4, team, x); break;
            case Game.Highland: BoarBanner(g, c, x, bottom, tall, team, dir); break;
            case Game.Desert: Pennon(g, c, x, bottom, tall, team, dir); break;
            default: Pole(c, x, bottom, bottom - tall); Flag(g, c, V(x, bottom - tall), 14, 8, team, dir); break;
        }
    }

    /// <summary>The wall: sharpened logs, bamboo, woven wattle, driftwood or palm trunks.</summary>
    private static void WoodWall(ICanvas c, int culture, float x0, float x1, float gy, float h, int seed)
    {
        var (light, dark) = culture switch
        {
            Game.Japanese => (Bamboo.Lighter(0.15f), BambooDark), Game.Highland => (new Rgba(158, 124, 82, 248), new Rgba(98, 74, 48, 248)),
            Game.Harbour => (Pale, PaleDark), Game.Desert => (new Rgba(190, 148, 96, 248), new Rgba(124, 88, 54, 248)), _ => (TimberLight, Timber.Darker(0.85f)),
        };
        float step = culture == Game.Japanese ? 3.6f : 5;
        for (float x = x0 + step / 2; x < x1; x += step)
        {
            float sh = h - 4 * Grain((int)(x * 3) + seed), hw = step / 2 - 0.1f, tip = culture is Game.Japanese or Game.Harbour or Game.Desert ? 0.6f : 4;
            c.FillPolygon(new[] { V(x - hw - 0.8f, gy), V(x - hw - 0.8f, gy - sh + tip - 0.8f), V(x, gy - sh - 1.4f), V(x + hw + 0.8f, gy - sh + tip - 0.8f), V(x + hw + 0.8f, gy) }, Halo.WithAlpha(0.6f));
            c.FillPolygonGradient(new[] { V(x - hw, gy), V(x - hw, gy - sh + tip), V(x, gy - sh), V(x + hw, gy - sh + tip), V(x + hw, gy) }, V(x - hw, 0), light, V(x + hw, 0), dark);
            if (culture == Game.Japanese) for (float y = gy - 7; y > gy - sh + 3; y -= 8) c.Line(V(x - hw, y), V(x + hw, y), BambooDark.Darker(0.8f), 0.5f);
            if (culture == Game.Desert) for (float y = gy - 4; y > gy - sh + 3; y -= 4) c.Line(V(x - hw, y), V(x + hw, y - 0.8f), dark.WithAlpha(0.6f), 0.5f);
        }
        if (culture == Game.Highland)
        {
            // wattle woven between the posts, daubed near the foot
            for (float y = gy - 3; y > gy - h * 0.72f; y -= 3)
                for (float x = x0 + 1; x < x1 - 2; x += 5) { bool over = ((int)(x / 5) + (int)(y / 3)) % 2 == 0; c.Line(V(x, y + (over ? -0.6f : 0.6f)), V(x + 5, y + (over ? 0.6f : -0.6f)), over ? light.Lighter(0.18f) : dark, 1.5f); }
        }
        else foreach (float f in new[] { 0.3f, 0.7f })
        {
            c.Line(V(x0 + 0.5f, gy - h * f), V(x1 - 0.5f, gy - h * f), dark.Darker(0.68f), 1.8f);
            for (float x = x0 + step; x < x1 - 1; x += step * 2) c.Line(V(x - 0.9f, gy - h * f - 1.7f), V(x + 0.9f, gy - h * f + 1.7f), new Rgba(214, 192, 142, 240), 0.8f);
        }
    }

    private static void DrawFortWood(Game g, ICanvas c, Fort fort, int culture)
    {
        float gy = g.Ground, w = fort.Width, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1, seed = fort.Team * 13 + culture;
        var team = Game.TeamColors[fort.Team];
        bool lit = g.Night > 0.4f;
        float wall = fort.Level == 2 ? 32 : 25;
        if (fort.Level == 4)
        {
            // the chief's hall on an earth mound behind the wall
            float kx = fort.X - o * 3, half = 19, foot = gy - 22, top = gy - 43;
            var mound = culture == Game.Desert ? (Sand1, Sand3) : (Turf, TurfDark);
            Shape(c, new[] { V(kx - half - 10, gy), V(kx - half - 3, foot), V(kx + half + 3, foot), V(kx + half + 10, gy) }, mound.Item1, mound.Item2);
            var (hl, hd) = culture == Game.Harbour ? (Pale, PaleDark) : culture == Game.Desert ? (White1, Sand2) : (TimberLight, Timber);
            ShadedBox(c, kx - half, top, half * 2, foot - top, hl, hd);
            for (float x = kx - half + 4; x < kx + half; x += 4.6f) c.Line(V(x, top), V(x, foot), hd.Darker(0.7f), 0.7f);
            foreach (int s in new[] { -1, 1 })
            {
                c.FillRect(kx + s * 11 - 2, top + 7, 4, 5, lit ? HearthLight : DarkDoor);
                if (lit) HearthGlow(c, V(kx + s * 11, top + 9), 10, new Rgba(255, 140, 50, 130));
            }
            c.FillPolygon(new[] { V(kx - 4.5f, top + 1), V(kx + 4.5f, top + 1), V(kx + 4.5f, top + 15), V(kx, top + 12), V(kx - 4.5f, top + 15) }, team.WithAlpha(0.95f));
            c.FillCircle(V(kx, top + 7), 2, Plaster);
            WoodRoof(c, culture, kx, top + 1, half + 5, culture == Game.Japanese ? 15 : 19, team, seed + 3);
            float ridge = top - (culture == Game.Japanese ? 13 : 17);
            WoodBanner(g, c, culture, kx, ridge, 19, team, -o);
            if (culture != Game.Desert) Smoke(g, c, kx + 7, ridge + 2, 1);
        }
        if (fort.Level >= 3)
        {
            // a lookout on stilts at the outer corner
            float tx = fort.X + o * (w / 2 - 11), top = gy - 42;
            foreach (int s in new[] { -1, 1 }) { c.Line(V(tx + s * 8.5f, gy), V(tx + s * 5.5f, top), Halo.WithAlpha(0.7f), 3.4f); c.Line(V(tx + s * 8.5f, gy), V(tx + s * 5.5f, top), Timber, 2.1f); }
            for (float y = gy - 24; y > top + 6; y -= 9) { c.Line(V(tx - 7, y), V(tx + 6.4f, y - 7), TimberDark, 1); c.Line(V(tx + 7, y), V(tx - 6.4f, y - 7), TimberDark, 1); }
            ShadedBox(c, tx - 8.5f, top - 1, 17, 6, TimberLight, Timber);
            for (float x = tx - 6.5f; x < tx + 8; x += 3.2f) c.Line(V(x, top - 1), V(x, top + 5), TimberDark, 0.6f);
            c.Line(V(tx - 6.6f, top - 1), V(tx - 6.6f, top - 9), Timber, 1.3f); c.Line(V(tx + 6.6f, top - 1), V(tx + 6.6f, top - 9), Timber, 1.3f);
            int look = MathF.Sin(g.Time * 0.5f + tx) > 0 ? 1 : -1; var ink = new Rgba(60, 50, 45, 245);
            c.Line(V(tx + look * 2, top - 1), V(tx + look * 2, top - 4), ink, 1.2f); c.FillCircle(V(tx + look * 2, top - 5.4f), 1.6f, ink);
            WoodRoof(c, culture, tx, top - 8, 10.5f, 8.5f, team, seed + 9);
            if (fort.Level == 3) WoodBanner(g, c, culture, tx, top - 15, 17, team, -o);
        }
        WoodWall(c, culture, x0, x1, gy, wall, seed);
        // a gate of split logs under a crossbeam
        float gx = fort.X - o * (fort.Level == 2 ? 0 : 9);
        c.FillRect(gx - 7.5f, gy - 17, 15, 17, DarkDoor);
        for (float x = gx - 5; x <= gx + 5.1f; x += 3.3f) c.Line(V(x, gy - 16), V(x, gy), Timber, 2.5f);
        c.Line(V(gx - 6.5f, gy - 4), V(gx + 6.5f, gy - 13), TimberDark, 1.3f);
        foreach (int s in new[] { -1, 1 }) { c.Line(V(gx + s * 8.5f, gy), V(gx + s * 8.5f, gy - 21), Halo.WithAlpha(0.6f), 4); c.Line(V(gx + s * 8.5f, gy), V(gx + s * 8.5f, gy - 21), TimberDark, 2.5f); }
        ShadedBox(c, gx - 11, gy - 20.5f, 22, 2.8f, TimberLight, Timber);
        if (culture == Game.Japanese) c.Line(V(gx - 13, gy - 23.4f), V(gx + 13, gy - 23.4f), Vermilion, 1.8f);
        else { c.FillEllipse(V(gx, gy - 23), 2.6f, 2.2f, Plaster); c.FillCircle(V(gx - 0.9f, gy - 23.2f), 0.6f, DarkDoor); c.FillCircle(V(gx + 0.9f, gy - 23.2f), 0.6f, DarkDoor); }   // a skull over the gate
        if (fort.Level == 2) { WoodBanner(g, c, culture, x0 + 7, gy - wall + 5, 25, team, 1); WoodBanner(g, c, culture, x1 - 7, gy - wall + 5, 25, team, -1); }
        if (culture == Game.Desert) PalmTree(g, c, fort.X + o * (w / 2 - 5), gy, 31, o);
        if (culture == Game.Harbour) { c.FillCircle(V(fort.X + o * 13, gy - 11), 3.4f, White1); c.FillCircle(V(fort.X + o * 13, gy - 11), 1.5f, PaleDark); }
    }

    // ------------------------------------------------------------------ Wood Age huts

    private static void DrawHouseWood(Game g, ICanvas c, int culture, float x, int i, Rgba team, bool lit, float gy)
    {
        var glow = lit ? HearthLight : DarkDoor;
        switch (culture)
        {
            case Game.Japanese:
            {
                // a hut on short stilts with a steep thatch that comes well down
                foreach (int s in new[] { -1, 1 }) c.Line(V(x + s * 7, gy), V(x + s * 7, gy - 5), TimberDark, 1.5f);
                ShadedBox(c, x - 8.5f, gy - 11, 17, 7, Bamboo.Lighter(0.2f), BambooDark);
                for (float sx = x - 7; sx < x + 8; sx += 2.2f) c.Line(V(sx, gy - 11), V(sx, gy - 4), BambooDark, 0.5f);
                c.FillRect(x - 2.4f, gy - 10, 4.8f, 6, glow);
                c.Line(V(x - 2, gy), V(x - 1, gy - 4), TimberLight, 1); c.Line(V(x + 2, gy), V(x + 1, gy - 4), TimberLight, 1);
                Shape(c, new[] { V(x - 12, gy - 9), V(x - 3, gy - 24), V(x + 3, gy - 24), V(x + 12, gy - 9) }, Thatch, ThatchDark);
                for (int k = 0; k < 8; k++) { float u = Grain(k + i * 7) * 2 - 1, v = Grain(k * 3 + i); c.Line(V(x + u * (10 - v * 7), gy - 10 - v * 12), V(x + u * (10.6f - v * 7), gy - 7.6f - v * 12), ThatchDark, 0.5f); }
                foreach (int s in new[] { -1, 1 }) c.Line(V(x + s * 0.5f, gy - 22), V(x + s * 4, gy - 27), TimberDark, 1);
                break;
            }
            case Game.Harbour:
            {
                // an upturned boat on driftwood walls
                ShadedBox(c, x - 9, gy - 9, 18, 9, Pale, PaleDark);
                for (float sx = x - 7; sx < x + 9; sx += 3) c.Line(V(sx, gy - 9), V(sx, gy), PaleDark.Darker(0.75f), 0.6f);
                c.FillRect(x - 5, gy - 7.4f, 4.6f, 7.4f, DarkDoor); c.FillRect(x + 3, gy - 6.4f, 3.4f, 3, glow);
                Shape(c, new[] { V(x - 13, gy - 9), V(x - 10, gy - 14), V(x - 4, gy - 17.5f), V(x + 5, gy - 17.5f), V(x + 11, gy - 13), V(x + 13, gy - 8) }, PaleDark.Lighter(0.2f), PaleDark.Darker(0.7f));
                c.Line(V(x - 11.5f, gy - 12), V(x + 11.5f, gy - 11.6f), PaleDark.Darker(0.6f), 0.7f); c.Line(V(x - 7, gy - 16), V(x + 8, gy - 16), PaleDark.Darker(0.6f), 0.7f);
                c.Line(V(x - 6, gy - 16.8f), V(x - 6, gy - 24), TimberDark, 1); c.FillPolygon(new[] { V(x - 6, gy - 24), V(x + 1, gy - 22.4f), V(x - 6, gy - 20.6f) }, team.WithAlpha(0.95f));
                break;
            }
            case Game.Northern: DrawHouseNorthern(g, c, x, i, team, lit, gy); return;
            case Game.Desert:
            {
                // a striped tent with its flap tied back
                float h = i % 2 == 0 ? 21 : 18;
                WoodRoof(c, culture, x, gy - 7, 11, h - 7, team, i);
                Shape(c, new[] { V(x - 12, gy), V(x - 10.5f, gy - 7), V(x + 10.5f, gy - 7), V(x + 12, gy) }, White1, Sand1);
                for (int k = -2; k <= 2; k += 2) c.FillPolygon(new[] { V(x + k * 4.4f - 1.6f, gy - 7), V(x + k * 4.4f + 1.6f, gy - 7), V(x + k * 4.9f + 1.8f, gy), V(x + k * 4.9f - 1.8f, gy) }, team.WithAlpha(0.8f));
                c.FillPolygon(new[] { V(x - 3.4f, gy), V(x, gy - 8.6f), V(x + 3.4f, gy) }, glow);
                c.Line(V(x + 11, gy - 7), V(x + 14, gy), TimberDark, 0.6f); c.Line(V(x - 11, gy - 7), V(x - 14, gy), TimberDark, 0.6f);
                c.Line(V(x, gy - h), V(x, gy - h - 3), TimberDark, 0.9f);
                break;
            }
            default:
            {
                // a round wattle hut under a cone of thatch
                float hw = i % 2 == 0 ? 9 : 8, h = 9;
                Shape(c, new[] { V(x - hw, gy), V(x - hw + 0.6f, gy - h), V(x + hw - 0.6f, gy - h), V(x + hw, gy) }, new Rgba(196, 160, 108, 248), new Rgba(130, 98, 62, 248), across: true);
                for (float y = gy - 2; y > gy - h; y -= 2.6f) for (float sx = x - hw + 1; sx < x + hw - 2; sx += 3) c.Line(V(sx, y + (((int)(sx + y) & 1) == 0 ? 0.5f : -0.5f)), V(sx + 3, y), new Rgba(104, 76, 46, 180), 0.6f);
                c.FillRect(x - 2.6f, gy - 7, 5.2f, 7, glow);
                Shape(c, new[] { V(x - hw - 4, gy - h + 2.5f), V(x - 1.6f, gy - h - 13), V(x + 1.6f, gy - h - 13), V(x + hw + 4, gy - h + 2.5f) }, Thatch, ThatchDark, across: true);
                for (int k = 0; k < 10; k++) { float u = Grain(k + i * 9) * 2 - 1, v = Grain(k * 3 + i); float px = x + u * (hw + 2) * (1 - v * 0.8f), py = gy - h + 1 - v * 12; c.Line(V(px, py), V(px + u * 1.4f, py + 2.4f), ThatchDark, 0.5f); }
                c.Line(V(x - hw - 1, gy - h - 1), V(x + hw + 1, gy - h - 1), ThatchDark.WithAlpha(0.8f), 0.6f);
                c.FillRect(x + (i % 2 == 0 ? 4 : -8), gy - h - 0.5f, 4, 4.5f, team.WithAlpha(0.9f));      // a scrap of the side's cloth
                Smoke(g, c, x, gy - h - 13, i, 0.8f);
                break;
            }
        }
        if (lit) HearthGlow(c, V(x, gy - 5), 12, new Rgba(255, 140, 50, 130));
    }

    // ------------------------------------------------------------------ dressing for the later ages

    /// <summary>Where the parts of a stone castle are, so the later ages know where to put things. Heights are above the ground.</summary>
    private readonly record struct FortPlan(float GateX, float GateHalf, float GateTop, float Wall, float ClockX, float ClockY, float ClockR, Rgba Stone, Rgba StoneShade);

    private static FortPlan PlanOf(Fort f, int culture)
    {
        float x = f.X, w = f.Width; int o = f.Team == 0 ? -1 : 1, l = f.Level;
        if (l == 1) return new(x, 0, 0, 14, x, 0, 0, StoneLight, StoneMid);
        return culture switch
        {
            Game.Japanese => l switch
            {
                2 => new(x - o * w * 0.14f, 6.5f, 14, 38, x + o * w * 0.2f, 24, 4.2f, StoneLight, StoneDark),
                3 => new(x - o * w * 0.14f, 6.5f, 14, 30, x + o * (w / 2 - 12), 22.5f, 4.2f, StoneLight, StoneDark),
                _ => new(o < 0 ? (x + o * 6 + 18 + x + w / 2) / 2 : (x - w / 2 + x + o * 6 - 18) / 2, 6.5f, 14, 30, x + o * 6, 43.5f, 4.4f, StoneLight, StoneDark),
            },
            Game.Highland => l switch
            {
                2 => new(x, 7, 14.5f, 33, x, 25.5f, 4.4f, FieldLight, FieldDark),
                3 => new(x - o * (w / 2 - 17), 7, 14.5f, 25, x + o * (w / 2 - 11), 36, 4.6f, FieldLight, FieldDark),
                _ => new(x - o * (w / 2 - 17), 7, 14.5f, 25, x + o * (w / 2 - 11), 35, 4.6f, FieldLight, FieldDark),
            },
            Game.Harbour => l switch
            {
                2 => new(x - o * 6, 6.8f, 16, 35, x + o * 14, 21, 4.4f, White1, White2),
                3 => new(x - o * (w / 2 - 16), 6.8f, 16, 27, x + o * (w / 2 - 11), 18, 4.4f, White1, White2),
                _ => new(x - o * 13, 6.8f, 16, 27, x - o * (w / 2 - 9), 19, 4.2f, White1, White2),
            },
            Game.Northern => l switch
            {
                2 => new(x, 7, 18, 34, x, 28, 4.2f, FieldLight, FieldDark),
                3 => new(x - o * (w / 2 - 18), 7, 18, 26, x + o * (w / 2 - 11), 45.5f, 4.2f, FieldLight, FieldDark),
                _ => new(x - o * (w / 2 - 18), 7, 18, 26, x + o * (w / 2 - 11), 49.5f, 4.2f, FieldLight, FieldDark),
            },
            Game.Desert => l switch
            {
                2 => new(x, 5.6f, 15, 33, x, 28, 4.2f, Sand1, Sand3),
                3 => new(x - o * 12, 5.6f, 15, 25, x + o * (w / 2 - 11), 37, 4.4f, Sand1, Sand3),
                _ => new(x - o * (w / 2 - 20), 5.6f, 15, 25, x, 43.5f, 4.4f, Sand1, Sand3),
            },
            _ => l switch
            {
                2 => new(x - o * w * 0.12f, 7, 16, 38, x - o * w * 0.12f, 30.5f, 4.4f, StoneLight, StoneMid),
                3 => new(x - o * w * 0.12f, 7, 16, 32, x + o * (w / 2 - 9), 35, 4.6f, StoneLight, StoneMid),
                _ => new(x + o * 2, 7, 16, 32, x + o * (w / 2 - 9), 48, 4.6f, StoneLight, StoneMid),
            },
        };
    }

    /// <summary>What stands behind the castle: the Steam Age's brick chimneys.</summary>
    private static void DrawFortBehind(Game g, ICanvas c, Fort fort, Age look)
    {
        if (look != Age.Steam) return;
        var plan = PlanOf(fort, g.CultureOf(fort.Team)); int o = fort.Team == 0 ? -1 : 1;
        Chimney(g, c, fort.X - o * (fort.Width / 2 - 8), g.Ground, plan.Wall + (fort.Level >= 3 ? 32 : 24), 3.6f, 0);
        if (fort.Level >= 2) Chimney(g, c, fort.X - o * (fort.Width / 2 - 18), g.Ground, plan.Wall + (fort.Level >= 3 ? 23 : 16), 3.1f, 1.7f);
    }

    private static void Chimney(Game g, ICanvas c, float x, float gy, float tall, float half, float seed)
    {
        Shape(c, new[] { V(x - half - 1.2f, gy), V(x - half, gy - tall), V(x + half, gy - tall), V(x + half + 1.2f, gy) }, Brick.Lighter(0.12f), BrickDark, across: true);
        for (float y = gy - 4; y > gy - tall + 2; y -= 3.4f) c.Line(V(x - half, y), V(x + half, y), BrickDark.WithAlpha(0.6f), 0.5f);
        ShadedBox(c, x - half - 1.2f, gy - tall - 2, half * 2 + 2.4f, 3, Brick.Lighter(0.2f), Brick);
        c.Line(V(x - half, gy - tall + 6), V(x + half, gy - tall + 6), BrassDark, 1.3f);
        for (int k = 0; k < 6; k++)
        {
            float t = (g.Time * 0.22f + k / 6f + seed) % 1f;
            c.FillCircle(V(x + MathF.Sin(t * 4 + seed) * 2 + t * 15, gy - tall - 3 - t * 36), 2 + t * 6.5f, new Rgba(128, 126, 130, (byte)(140 * (1 - t))));
        }
    }

    /// <summary>What the later ages add to the front of a stone castle.</summary>
    private static void DrawFortDressing(Game g, ICanvas c, Fort fort, Age look)
    {
        if (look < Age.Iron) return;
        float gy = g.Ground, w = fort.Width, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1;
        var p = PlanOf(fort, g.CultureOf(fort.Team));
        bool lit = g.Night > 0.4f;
        if (fort.Level == 4 && g.CultureOf(fort.Team) == Game.Japanese)
        {
            // the keep stands on its own base; the wall only runs along the inner side
            if (o < 0) x0 = fort.X + o * 6 + 20; else x1 = fort.X + o * 6 - 20;
        }
        // iron spikes along the top of the wall, and straps and studs on the gate
        for (float x = x0 + 5; x < x1 - 3; x += 6.2f) c.FillPolygon(new[] { V(x - 0.9f, gy - p.Wall), V(x, gy - p.Wall - 6.5f), V(x + 0.9f, gy - p.Wall) }, Iron);
        c.Line(V(x0 + 2, gy - p.Wall + 0.4f), V(x1 - 2, gy - p.Wall + 0.4f), Iron, 1);
        if (p.GateHalf > 0)
        {
            foreach (float f in new[] { 0.25f, 0.62f })
            {
                c.Line(V(p.GateX - p.GateHalf, gy - p.GateTop * f), V(p.GateX + p.GateHalf, gy - p.GateTop * f), Iron, 2);
                for (float x = p.GateX - p.GateHalf + 1.6f; x < p.GateX + p.GateHalf; x += 3.3f) c.FillCircle(V(x, gy - p.GateTop * f), 0.65f, IronLight);
            }
            if (look < Age.Steam) foreach (int s in new[] { -1, 1 }) Brazier(g, c, p.GateX + s * (p.GateHalf + 4.5f), gy, s + fort.Team);
        }
        if (look < Age.Gunpowder) return;
        // angled bastions at both ends, and cannons on the wall
        foreach (int s in new[] { -1, 1 })
        {
            float e = s < 0 ? x0 : x1;
            if (s == o && x1 - x0 < w - 1) continue;
            Shape(c, new[] { V(e - s * 8, gy), V(e - s * 5, gy - 14), V(e + s * 0.5f, gy - 14), V(e + s * 6, gy) }, p.Stone.Lighter(0.05f), p.StoneShade);
            c.Line(V(e - s * 5.4f, gy - 14.4f), V(e + s * 0.9f, gy - 14.4f), p.Stone.Lighter(0.35f), 1.5f);
            c.Line(V(e - s * 1.5f, gy - 14), V(e, gy), p.StoneShade.Darker(0.7f).WithAlpha(0.7f), 0.7f);
        }
        float kick = g.CannonKick[fort.Team] * 5;
        float cy = g.CannonY(fort), cx = g.CannonX(fort);
        WallCannon(c, cx + o * kick, cy, -o);
        if (fort.Level >= 2) WallCannon(c, cx + o * (15 + kick * 0.7f), cy, -o);
        if (look < Age.Steam)
        {
            foreach (float lx in new[] { x0 + 3, x1 - 3 }) Lantern(c, lx, gy - p.Wall + 9, lit);
            return;
        }
        // brass pipework, a clock on the tower, a turning gear and gas lamps
        float py = gy - p.Wall * 0.62f;
        Pipe(c, V(x0 + 2, py), V(p.GateX - p.GateHalf - 4, py)); Pipe(c, V(p.GateX + p.GateHalf + 4, py), V(x1 - 2, py));
        float drop = o < 0 ? x0 + 4 : x1 - 4;
        Pipe(c, V(drop, py), V(drop, gy));
        c.Circle(V(drop, py + 6), 2.2f, Vermilion, 1);
        float puff = (g.Time * 0.5f + fort.Team * 0.4f) % 1f;
        if (puff < 0.45f) for (int k = 0; k < 3; k++) c.FillCircle(V((o < 0 ? x1 - 3 : x0 + 3) - o * (puff * 26 + k * 3), py - puff * 6), 1.4f + puff * 6, new Rgba(240, 244, 248, (byte)(150 * (1 - puff / 0.45f))));
        if (p.ClockR > 0) Clock(g, c, V(p.ClockX, gy - p.ClockY), p.ClockR);
        if (p.GateHalf > 0)
        {
            Gear(c, V(p.GateX + o * (p.GateHalf + 7), gy - 7), 5, g.Time * 0.7f); Gear(c, V(p.GateX + o * (p.GateHalf + 13.4f), gy - 4.4f), 3.4f, -g.Time * 1.03f + 0.3f);
            GasLamp(c, p.GateX - o * (p.GateHalf + 5), gy, 19, lit);
        }
    }

    private static void Brazier(Game g, ICanvas c, float x, float gy, float seed)
    {
        c.Line(V(x - 2, gy), V(x, gy - 7), Iron, 1); c.Line(V(x + 2, gy), V(x, gy - 7), Iron, 1);
        c.FillPolygon(new[] { V(x - 3, gy - 10), V(x + 3, gy - 10), V(x + 1.8f, gy - 6.8f), V(x - 1.8f, gy - 6.8f) }, Iron);
        float fl = 1 + 0.25f * MathF.Sin(g.Time * 11 + seed * 2);
        c.FillPolygon(new[] { V(x - 2.4f, gy - 10), V(x + MathF.Sin(g.Time * 7 + seed) * 1.2f, gy - 10 - 6 * fl), V(x + 2.4f, gy - 10) }, new Rgba(250, 130, 40, 235));
        c.FillPolygon(new[] { V(x - 1.2f, gy - 10), V(x, gy - 10 - 3.4f * fl), V(x + 1.2f, gy - 10) }, new Rgba(255, 226, 120, 245));
        HearthGlow(c, V(x, gy - 12), g.Night > 0.4f ? 16 : 8, new Rgba(255, 150, 50, 120));
    }

    private static void WallCannon(ICanvas c, float x, float y, int dir)
    {
        c.FillPolygon(new[] { V(x - dir * 5, y + 3), V(x - dir * 3, y - 1), V(x + dir * 4, y - 1), V(x + dir * 5, y + 3) }, Timber);
        c.Line(V(x - dir * 5, y - 2.6f), V(x + dir * 9, y - 3.8f), Halo.WithAlpha(0.8f), 6);
        c.Line(V(x - dir * 5, y - 2.6f), V(x + dir * 9, y - 3.8f), Iron, 4.2f); c.Line(V(x - dir * 4, y - 3.8f), V(x + dir * 8, y - 5), IronLight, 1);
        c.Line(V(x + dir * 8.4f, y - 1.2f), V(x + dir * 8.8f, y - 6.2f), Iron.Darker(0.7f), 1.6f); c.FillCircle(V(x - dir * 6.4f, y - 2.5f), 1.4f, Iron);
        c.FillCircle(V(x - dir * 2.6f, y + 3), 2, TimberDark); c.FillCircle(V(x + dir * 2.8f, y + 3), 2, TimberDark);
    }

    private static void Lantern(ICanvas c, float x, float y, bool lit)
    {
        c.Line(V(x, y - 4), V(x, y - 2), Iron, 0.8f);
        c.FillRect(x - 1.8f, y - 2, 3.6f, 4.6f, Iron); c.FillRect(x - 1.1f, y - 1.2f, 2.2f, 3, lit ? new Rgba(255, 220, 130, 250) : new Rgba(236, 200, 120, 240));
        c.FillPolygon(new[] { V(x - 2.4f, y - 2), V(x, y - 4.2f), V(x + 2.4f, y - 2) }, Iron);
        if (lit) HearthGlow(c, V(x, y), 11, new Rgba(255, 196, 90, 150));
    }

    private static void LanternPost(ICanvas c, float x, float gy, bool lit)
    {
        c.Line(V(x, gy), V(x, gy - 15), Halo.WithAlpha(0.7f), 2.6f); c.Line(V(x, gy), V(x, gy - 15), TimberDark, 1.3f); c.Line(V(x, gy - 14.4f), V(x + 3.6f, gy - 14.4f), TimberDark, 1);
        Lantern(c, x + 3.4f, gy - 10.4f, lit);
    }

    private static void GasLamp(ICanvas c, float x, float gy, float tall, bool lit)
    {
        c.Line(V(x, gy), V(x, gy - tall), Halo.WithAlpha(0.7f), 2.8f); c.Line(V(x, gy), V(x, gy - tall), Iron, 1.4f); c.FillRect(x - 1.7f, gy - 3, 3.4f, 3, Iron);
        c.Line(V(x - 2.4f, gy - tall + 2), V(x + 2.4f, gy - tall + 2), Iron, 0.8f);
        c.FillPolygon(new[] { V(x - 1.4f, gy - tall), V(x - 2.4f, gy - tall - 5), V(x + 2.4f, gy - tall - 5), V(x + 1.4f, gy - tall) }, lit ? GasLight : new Rgba(206, 226, 222, 235));
        c.FillPolygon(new[] { V(x - 3, gy - tall - 5), V(x, gy - tall - 8), V(x + 3, gy - tall - 5) }, Iron);
        if (lit) HearthGlow(c, V(x, gy - tall - 2.4f), 17, new Rgba(170, 255, 200, 140));
    }

    private static void Pipe(ICanvas c, Vec2 a, Vec2 b)
    {
        if ((b - a).Length < 3) return;
        var u = (b - a).Normalized; var side = new Vec2(-u.Y, u.X);
        c.Line(a, b, Halo.WithAlpha(0.6f), 3.8f); c.Line(a, b, BrassDark, 2.5f); c.Line(a + side * -0.5f, b + side * -0.5f, BrassLight, 0.9f);
        for (float d = 2; d < (b - a).Length; d += 9) c.Line(a + u * d - side * 1.8f, a + u * d + side * 1.8f, BrassDark.Darker(0.75f), 1.3f);
    }

    private static void Gear(ICanvas c, Vec2 at, float r, float turn)
    {
        c.FillCircle(at, r + 0.8f, Halo.WithAlpha(0.6f));
        for (int k = 0; k < 8; k++) { var d = Vec2.Polar(turn + k * MathF.PI / 4, 1); c.Line(at + d * (r * 0.6f), at + d * (r + 0.6f), BrassDark, r * 0.36f); }
        c.FillCircle(at, r * 0.8f, BrassDark); c.FillCircle(at, r * 0.62f, BrassLight.Darker(0.88f)); c.FillCircle(at, r * 0.24f, Iron);
    }

    /// <summary>A tower clock that tells the real time.</summary>
    private static void Clock(Game g, ICanvas c, Vec2 at, float r)
    {
        var now = g.Clock();
        c.FillCircle(at, r + 1.6f, Halo.WithAlpha(0.8f)); c.FillCircle(at, r + 0.9f, BrassDark); c.FillCircle(at, r, g.Night > 0.4f ? new Rgba(255, 240, 190, 252) : new Rgba(250, 246, 232, 252));
        for (int k = 0; k < 12; k += 3) { var d = Vec2.Polar(k * MathF.PI / 6, 1); c.Line(at + d * (r * 0.74f), at + d * (r * 0.94f), Iron, 0.6f); }
        float m = (now.Minute + now.Second / 60f) / 60f * MathF.Tau - MathF.PI / 2, h = (now.Hour % 12 + now.Minute / 60f) / 12f * MathF.Tau - MathF.PI / 2;
        c.Line(at, at + Vec2.Polar(h, r * 0.5f), Iron, 1); c.Line(at, at + Vec2.Polar(m, r * 0.78f), Iron, 0.7f); c.FillCircle(at, 0.6f, Vermilion);
        if (g.Night > 0.4f) HearthGlow(c, at, r * 2.6f, new Rgba(255, 226, 150, 110));
    }

    /// <summary>The bits the later ages add to a house (or, bigger, to a special building). Drawn over the building.</summary>
    private static void DrawBuildingDressing(Game g, ICanvas c, Age look, int culture, float x, int i, bool landmark, int outward)
    {
        if (culture == Game.Northern && !landmark && look > Age.Wood && g.AgesOn)
            for (int k = 0; k < 8; k++) c.FillEllipse(V(x - 10.5f + k * 3, g.Ground - 1.2f), 1.9f, 1.3f + Grain(k + i * 5) * 0.7f, Grain(k * 3 + i) > 0.5f ? FieldLight : FieldMid);   // boulders along the foot of the turf
        if (look < Age.Iron) return;
        float gy = g.Ground; bool lit = g.Night > 0.4f;
        float side = landmark ? 18 : 12.6f;
        if (look == Age.Iron)
        {
            // an iron weathervane on some, a rack of tools or a brazier by others
            if (landmark) { Brazier(g, c, x - side, gy, i); return; }
            if (i % 3 == 0) Brazier(g, c, x + side, gy, i);
            else
            {
                float ax = x + side; c.FillRect(ax - 2.4f, gy - 5, 4.8f, 1.8f, Iron); c.FillRect(ax - 1.1f, gy - 3.4f, 2.2f, 2, Iron); c.FillRect(ax - 2, gy - 1.6f, 4, 1.6f, TimberDark);   // an anvil on a block
            }
            return;
        }
        if (look == Age.Gunpowder)
        {
            if (landmark || i % 2 == 0) LanternPost(c, x + side - 1.6f, gy, lit);
            else
            {
                // powder barrels
                foreach (var (bx, by) in new[] { (-2f, 0f), (2.2f, 0f), (0f, 5f) }) { ShadedBox(c, x + side + bx - 1.9f, gy - by - 5, 3.8f, 5, TimberLight, Timber); c.Line(V(x + side + bx - 1.9f, gy - by - 3.8f), V(x + side + bx + 1.9f, gy - by - 3.8f), Iron, 0.7f); c.Line(V(x + side + bx - 1.9f, gy - by - 1.2f), V(x + side + bx + 1.9f, gy - by - 1.2f), Iron, 0.7f); }
            }
            return;
        }
        // Steam: one brass main running through the village, a riser and a stack on each building, gas lamps between
        float half = landmark ? 19 : Game.HouseSpacing / 2;
        Pipe(c, V(x - half, gy - 1.6f), V(x + half, gy - 1.6f));
        float rx = x + outward * (landmark ? 15 : 8.6f), top = landmark ? 27 : 16;
        Pipe(c, V(rx, gy - 2), V(rx, gy - top));
        c.FillPolygon(new[] { V(rx - 2.6f, gy - top + 0.6f), V(rx - 1.5f, gy - top - 3), V(rx + 1.5f, gy - top - 3), V(rx + 2.6f, gy - top + 0.6f) }, BrassDark);
        for (int k = 0; k < 3; k++)
        {
            float t = (g.Time * 0.45f + k / 3f + i * 0.29f) % 1f;
            c.FillCircle(V(rx + t * 7, gy - top - 4 - t * 20), 1.2f + t * 3.6f, new Rgba(238, 242, 246, (byte)(130 * (1 - t))));
        }
        c.FillCircle(V(rx, gy - top * 0.55f), 2, BrassDark); c.FillCircle(V(rx, gy - top * 0.55f), 1.4f, Plaster); c.Line(V(rx, gy - top * 0.55f), V(rx, gy - top * 0.55f) + Vec2.Polar(-2.2f + MathF.Sin(g.Time * 2 + i) * 0.5f, 1.2f), Vermilion, 0.5f);
        if (landmark || i % 2 == 0) GasLamp(c, x - outward * side, gy, landmark ? 20 : 17, lit);
    }

    /// <summary>Scaffolding and dust while a building changes over to a new age.</summary>
    private static void DrawChangeOver(Game g, ICanvas c, float t, float x, float halfW, float top, float gy)
    {
        float a = MathUtil.Clamp01(MathF.Min(t * 6, (1 - t) * 4));
        var pole = new Rgba(196, 160, 110, (byte)(235 * a));
        for (float px = x - halfW - 2; px <= x + halfW + 2.1f; px += (halfW * 2 + 4) / Math.Max(1, MathF.Round(halfW / 11))) c.Line(V(px, gy), V(px, gy - top), pole, 1.3f);
        for (float y = gy - 9; y > gy - top; y -= 11) c.Line(V(x - halfW - 4, y), V(x + halfW + 4, y), pole, 1.1f);
        float puff = MathF.Sin(t * MathF.PI);
        for (int k = 0; k < (int)(6 + halfW / 3); k++)
        {
            float gr = Grain(k * 7 + (int)x), drift = (g.Time * 0.6f + gr) % 1f;
            c.FillCircle(V(x + (gr * 2 - 1) * (halfW + 4), gy - top * 0.7f * drift), 3 + gr * 4 + drift * 3, new Rgba(214, 196, 166, (byte)(150 * puff * (1 - drift))));
        }
    }

    // ------------------------------------------------------------------ the new age banner

    private static void DrawAgeBanner(Game g, ICanvas c)
    {
        if (g.AgeBanner is not { } b) return;
        float age = g.Time - b.Start, a = MathUtil.Clamp01(Math.Min(age * 3, (AgeBanner.Life - age) * 2));
        if (a <= 0) return;
        float size = g.Width < 700 ? 11 : 14;
        float half = Math.Min(g.Width / 2 - 24, Math.Max(b.Text.Length * size * 0.3f, b.Note.Length * 8 * 0.27f) + 22);
        float y = (g.Height < 150 ? 20 : g.Height < 260 ? 26 : 84) - (1 - MathUtil.EaseOut(age * 2.4f)) * 40, h = size + 20, x = g.Width / 2;
        half *= 0.4f + 0.6f * MathUtil.EaseOut(age * 2);
        var team = Game.TeamColors[b.Team]; Rgba A(Rgba q) => q.WithAlpha(a);
        foreach (int s in new[] { -1, 1 })
        {
            // swallow tails folded behind
            c.FillPolygon(new[] { V(x + s * (half - 8), y + 6), V(x + s * (half + 22), y + 6), V(x + s * (half + 14), y + 6 + h / 2), V(x + s * (half + 22), y + 6 + h), V(x + s * (half - 8), y + 6 + h) }, A(team.Darker(0.62f)));
            c.FillPolygon(new[] { V(x + s * (half - 8), y + h), V(x + s * half, y + h), V(x + s * (half - 8), y + h + 6) }, A(team.Darker(0.4f)));
        }
        var pts = new[] { V(x - half, y), V(x + half, y), V(x + half, y + h), V(x - half, y + h) };
        c.FillPolygonGradient(pts, V(0, y), A(team.Lighter(0.12f)), V(0, y + h), A(team.Darker(0.78f)));
        c.Line(V(x - half, y + 2.4f), V(x + half, y + 2.4f), A(BrassLight), 1.2f); c.Line(V(x - half, y + h - 2.4f), V(x + half, y + h - 2.4f), A(BrassLight), 1.2f);
        if (age < 0.35f) return;
        c.Text(b.Text, V(x, y + 4), size, A(new Rgba(255, 246, 220)), true);
        c.Text(b.Note, V(x, y + size + 7), 7.5f, A(new Rgba(250, 226, 170)), true);
    }

    // ------------------------------------------------------------------ the steam tank

    private static void DrawSteamTank(Game g, ICanvas c, Helper h, Rgba team, float a)
    {
        float gy = g.Ground, x = h.X; int d = h.Dir; float bob = MathF.Sin(h.Phase * 0.5f) * 0.6f;
        Vec2 P(float px, float py) => V(x + px * d, gy - py + (py > 14 ? bob : 0)); Rgba A(Rgba q) => q.WithAlpha(a);
        c.SoftEllipse(V(x, gy + 1), 42, 4, A(new Rgba(0, 0, 0, 90)));
        // boiler and funnel at the back
        c.Line(P(-17, 34), P(-17, 58), A(Halo), 9); c.Line(P(-17, 34), P(-17, 57), A(Iron), 7); c.Line(P(-19, 36), P(-19, 56), A(IronLight), 1.4f); c.Line(P(-22, 58), P(-12, 58), A(BrassDark), 3);
        // hull: riveted iron plates over brass
        Shape(c, new[] { P(-34, 12), P(-36, 26), P(-26, 38), P(12, 38), P(30, 27), P(34, 12) }, A(new Rgba(150, 118, 78)), A(new Rgba(84, 64, 46)));
        c.Line(P(-30, 26), P(29, 26), A(BrassDark), 1.6f);
        for (float px = -30; px <= 28; px += 6.4f) { c.FillCircle(P(px, 23), 0.9f, A(BrassLight)); c.FillCircle(P(px * 0.8f - 4, 35.4f), 0.9f, A(BrassLight)); }
        c.FillPolygon(new[] { P(-12, 35), P(-2, 35), P(-2, 26), P(-7, 28.4f), P(-12, 26) }, A(team)); c.FillCircle(P(-7, 32), 1.6f, A(Plaster));
        Gear(c, P(-23, 31), 4.6f, h.Phase * 0.12f);
        // turret with a hatch, a gunner and the gun
        float kick = h.Kick * 7;
        c.Line(P(12 - kick, 40), P(38 - kick, 41), A(Halo), 8); c.Line(P(12 - kick, 40), P(38 - kick, 41), A(Iron), 6); c.Line(P(14 - kick, 42), P(37 - kick, 43), A(IronLight), 1.4f); c.Line(P(35 - kick, 41), P(39 - kick, 41), A(BrassDark), 8);
        Shape(c, new[] { P(-9, 37), P(-7, 47), P(12, 47), P(17, 37) }, A(new Rgba(166, 130, 84)), A(new Rgba(96, 72, 50)));
        c.Line(P(-9, 46.6f), P(13, 46.6f), A(BrassLight), 1.3f);
        var ink = A(new Rgba(56, 48, 46)); c.Line(P(1, 47), P(1, 53), ink, 3); c.FillCircle(P(1, 56), 3.4f, ink); c.Line(P(-1.4f, 56.4f), P(4.6f, 56.4f), A(BrassLight), 1.5f);   // goggles
        // tracks: big wheels in an iron band
        c.Line(P(-30, 8), P(30, 8), A(Halo), 19); c.Line(P(-30, 8), P(30, 8), A(new Rgba(44, 42, 44)), 16); c.Line(P(-30, 8), P(30, 8), A(new Rgba(92, 78, 60)), 11);
        for (int k = 0; k < 5; k++)
        {
            var w = P(-28 + k * 14, 8); c.FillCircle(w, 6.2f, A(Iron)); c.FillCircle(w, 4.6f, A(BrassDark)); c.FillCircle(w, 1.5f, A(BrassLight));
            for (int q = 0; q < 3; q++) { var sp = Vec2.Polar(h.Phase * d / 6.2f + q * MathF.PI / 3, 4.2f); c.Line(w - sp, w + sp, A(Iron), 0.9f); }
        }
        for (float s = ((h.Phase % 6) + 6) % 6; s < 66; s += 6) { c.Line(P(33 - s, 0.4f), P(31 - s, 0.4f), A(IronLight), 1.8f); c.Line(P(-33 + s, 16), P(-31 + s, 16), A(IronLight), 1.4f); }
        if (h.Kick > 0.6f) { c.Additive(true); c.Glow(P(46, 41), 26, A(new Rgba(255, 190, 90, 220))); c.Additive(false); }
        float jet = (g.Time * 0.9f) % 1f;
        if (jet < 0.4f) c.FillCircle(P(-37 - jet * 20, 18 + jet * 8), 2 + jet * 9, A(new Rgba(240, 244, 248, (byte)(150 * (1 - jet / 0.4f)))));
    }

    // ------------------------------------------------------------------ weapons of the ages

    private static void DrawWeaponAges(ICanvas c, Fighter f, Vec2 hand, Vec2 wd, Vec2 edge, float alpha, float k, float time)
    {
        Rgba S(Rgba x) => x.WithAlpha(alpha);
        void L(Vec2 a, Vec2 b, Rgba col, float w) { c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), (w + 2.4f) * k); c.Line(a, b, S(col), w * k); }
        void Poly(Rgba col, params Vec2[] pts) => c.FillPolygon(pts, S(col));
        var down = edge.Y > 0 ? edge : edge * -1;
        var walnut = new Rgba(112, 66, 36); var brass = new Rgba(224, 182, 82); var steel = new Rgba(120, 124, 134);
        switch (f.Weapon.Shape)
        {
            case WeaponShape.Club:
            {
                // a knobbly branch, thick at the end
                var bark = new Rgba(126, 86, 50);
                L(hand - wd * 5, hand + wd * 10, bark, 2.6f);
                c.FillPolygon(new[] { hand + wd * 7 + edge * 2.8f, hand + wd * 18 + edge * 5.6f, hand + wd * 26 + edge * 4.6f, hand + wd * 29, hand + wd * 26 - edge * 4.6f, hand + wd * 18 - edge * 5.6f, hand + wd * 7 - edge * 2.8f }, Halo.WithAlpha(alpha * 0.7f));
                Poly(bark, hand + wd * 8 + edge * 1.6f, hand + wd * 18 + edge * 4.2f, hand + wd * 25 + edge * 3.6f, hand + wd * 27.6f, hand + wd * 25 - edge * 3.6f, hand + wd * 18 - edge * 4.2f, hand + wd * 8 - edge * 1.6f);
                c.Line(hand + wd * 10 - edge * 0.6f, hand + wd * 24 - edge * 1.8f, S(bark.Lighter(0.3f)), 1.1f * k);
                c.FillCircle(hand + wd * 17 + edge * 3.6f, 1.6f * k, S(bark.Darker(0.7f))); c.FillCircle(hand + wd * 23 - edge * 2.6f, 1.4f * k, S(bark.Darker(0.7f)));
                for (int i = 0; i < 3; i++) c.Line(hand - wd * (3 - i * 2.4f) + edge * 1.8f, hand - wd * (2 - i * 2.4f) - edge * 1.8f, S(new Rgba(214, 190, 140)), 0.9f * k);
                break;
            }
            case WeaponShape.Musket:
            {
                Poly(walnut, hand - wd * 16 + down * 1, hand - wd * 16 + down * 7, hand - wd * 3 + down * 2.6f, hand + wd * 26 + down * 1.4f, hand + wd * 26 - down * 0.6f, hand - wd * 3 - down * 1.2f);
                L(hand + wd * 1 - down * 1.3f, hand + wd * 38 - down * 1.3f, steel, 1.9f);
                c.Line(hand + wd * 8 + down * 1.8f, hand + wd * 34 + down * 1f, S(walnut.Darker(0.7f)), 0.8f * k);             // ramrod
                foreach (float b in new[] { 12f, 24f }) c.Line(hand + wd * b - down * 2.6f, hand + wd * b + down * 1.8f, S(brass), 1.2f * k);
                c.Line(hand + wd * 1 - down * 2, hand - wd * (f.Loaded ? 3 : 0) - down * 5.6f, S(steel.Darker(0.7f)), 1.6f * k);  // the cock
                c.Line(hand + wd * 37 - down * 0.4f, hand + wd * 50 - down * 0.4f, S(new Rgba(206, 212, 222)), 1.2f * k);         // bayonet
                break;
            }
            case WeaponShape.Blunderbuss:
            {
                Poly(walnut, hand - wd * 13 + down * 1, hand - wd * 13 + down * 7, hand - wd * 2 + down * 2.6f, hand + wd * 14 + down * 1.6f, hand + wd * 14 - down * 1, hand - wd * 2 - down * 1.2f);
                c.FillPolygon(new[] { hand + wd * 1 - down * 4, hand + wd * 18 - down * 4.4f, hand + wd * 25 - down * 8, hand + wd * 25 + down * 5, hand + wd * 18 + down * 1.4f, hand + wd * 1 + down * 1 }, Halo.WithAlpha(alpha * 0.7f));
                Poly(brass, hand + wd * 1 - down * 3, hand + wd * 17 - down * 3.4f, hand + wd * 24 - down * 6.8f, hand + wd * 24 + down * 3.8f, hand + wd * 17 + down * 0.4f, hand + wd * 1);
                c.Line(hand + wd * 3 - down * 2.2f, hand + wd * 17 - down * 2.5f, S(brass.Lighter(0.4f)), 0.9f * k);
                c.Line(hand + wd * 24 - down * 6.8f, hand + wd * 24 + down * 3.8f, S(brass.Darker(0.6f)), 1.6f * k);
                c.Line(hand - down * 2, hand - wd * (f.Loaded ? 3 : 0) - down * 5.4f, S(steel.Darker(0.7f)), 1.6f * k);
                break;
            }
            case WeaponShape.Flintlock:
            {
                // one in each hand; the second is drawn a little behind
                foreach (float back in new[] { 1f, 0f })
                {
                    var h = hand - wd * back * 7 + down * back * 3; float a = back > 0 ? 0.75f : 1;
                    Poly(walnut.Darker(a), h - wd * 2 - down * 1, h + wd * 12 - down * 1.4f, h + wd * 12 + down * 0.8f, h + wd * 2 + down * 1.6f, h - wd * 3 + down * 7, h - wd * 6 + down * 6);
                    c.Line(h + wd * 1 - down * 1.6f, h + wd * 17 - down * 1.8f, S(steel.Darker(a)), 1.9f * k);
                    c.Line(h - down * 2, h - wd * (f.Loaded ? 2.6f : 0) - down * 5, S(steel.Darker(0.6f)), 1.4f * k);
                    c.FillCircle(h - wd * 4.6f + down * 6.8f, 1.5f * k, S(brass));
                }
                break;
            }
            case WeaponShape.SteamHammer:
            {
                L(hand - wd * 9, hand + wd * 24, new Rgba(92, 62, 40), 3);
                c.Line(hand + wd * 2 + edge * 2.2f, hand + wd * 22 + edge * 2.2f, S(brass), 1.4f * k);                          // steam line up the haft
                var h = hand + wd * 29;
                c.FillPolygon(new[] { h + edge * 12.6f - wd * 7.4f, h + edge * 12.6f + wd * 7.4f, h - edge * 11 + wd * 6.6f, h - edge * 11 - wd * 6.6f }, Halo.WithAlpha(alpha * 0.7f));
                Poly(Iron.Lighter(0.12f), h + edge * 6 - wd * 5, h + edge * 6 + wd * 5, h - edge * 9 + wd * 5, h - edge * 9 - wd * 5);
                Poly(steel, h + edge * 11 - wd * 6, h + edge * 11 + wd * 6, h + edge * 6 + wd * 5, h + edge * 6 - wd * 5);       // the striking face
                c.Line(h + edge * 1 - wd * 5, h + edge * 1 + wd * 5, S(brass), 1.6f * k); c.Line(h - edge * 6 - wd * 5, h - edge * 6 + wd * 5, S(brass), 1.6f * k);
                c.FillCircle(h - edge * 2.6f, 2.2f * k, S(brass.Darker(0.7f))); c.FillCircle(h - edge * 2.6f, 1.4f * k, S(new Rgba(250, 246, 230)));
                bool blow = f.State is FState.Strike or FState.Windup;
                for (int i = 0; i < (blow ? 4 : 2); i++)
                {
                    float t = (time * (blow ? 2.6f : 0.8f) + i * 0.31f + f.X * 0.01f) % 1f;
                    c.FillCircle(h - edge * (10 + t * 12) + V(0, -t * 9 * k), (1.4f + t * 4) * k, new Rgba(242, 246, 250).WithAlpha(alpha * 0.6f * (1 - t)));
                }
                break;
            }
            case WeaponShape.RivetGun:
            {
                L(hand - wd * 12 + down * 2.4f, hand - wd * 2 + down * 0.5f, walnut, 3.2f);
                L(hand - wd * 3 - down * 0.5f, hand + wd * 15 - down * 0.5f, new Rgba(176, 134, 64), 5);
                c.Line(hand + wd * 1 - down * 2, hand + wd * 14 - down * 2, S(brass.Lighter(0.35f)), 1 * k);
                c.Line(hand + wd * 15 - down * 0.5f, hand + wd * 24 - down * 0.5f, S(Iron), 2.6f * k); c.Line(hand + wd * 22 - down * 0.5f, hand + wd * 24.6f - down * 0.5f, S(steel), 4 * k);
                c.FillEllipse(hand - wd * 1 + down * 7, 6.4f * k, 3.8f * k, S(Iron)); c.FillEllipse(hand - wd * 1.6f + down * 6, 4 * k, 1.4f * k, S(IronLight));   // the little boiler
                c.Line(hand + wd * 4 + down * 6, hand + wd * 9 + down * 1.6f, S(brass), 1.4f * k);
                c.FillCircle(hand + wd * 5 - down * 5, 2.4f * k, S(brass.Darker(0.7f))); c.FillCircle(hand + wd * 5 - down * 5, 1.6f * k, S(new Rgba(250, 246, 230)));
                float t = (time * 0.7f + f.X * 0.013f) % 1f;
                c.FillCircle(hand - wd * 5 + V(-t * 2, -t * 14) * k, (1 + t * 3) * k, new Rgba(242, 246, 250).WithAlpha(alpha * 0.5f * (1 - t)));
                break;
            }
        }
    }
}
