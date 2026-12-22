namespace StickmanBattles.Core;

/// <summary>v6.1: European and Japanese castles and houses, fires, ruins and buildings going up.</summary>
public static partial class Painter
{
    // ------------------------------------------------------------------ palette

    private static readonly Rgba StoneLight = new(184, 180, 170, 240), StoneMid = new(150, 146, 138, 240), StoneDark = new(108, 104, 98, 240);
    private static readonly Rgba Slate = new(72, 82, 102, 245), SlateLight = new(112, 124, 148, 245);
    private static readonly Rgba TimberDark = new(78, 52, 32, 245), Timber = new(120, 82, 48, 240), TimberLight = new(160, 118, 72, 240);
    private static readonly Rgba Plaster = new(240, 234, 220, 245), PlasterShade = new(206, 198, 182, 245);
    private static readonly Rgba Tile = new(66, 72, 84, 245), TileLight = new(104, 112, 126, 245);
    private static readonly Rgba Board = new(44, 40, 42, 245);
    private static readonly Rgba RoofGold = new(222, 184, 70, 250);
    private static readonly Rgba Vermilion = new(214, 64, 40, 245);
    private static readonly Rgba Bamboo = new(190, 176, 108, 240), BambooDark = new(140, 128, 70, 240);

    private static void Outline(ICanvas c, float x0, float y0, float w, float h) => c.FillRect(x0 - 1, y0 - 1, w + 2, h + 1, Halo.WithAlpha(0.8f));

    /// <summary>A box shaded light at the top to darker at the bottom (or across, for round towers).</summary>
    private static void ShadedBox(ICanvas c, float x0, float y0, float w, float h, Rgba top, Rgba bottom, bool across = false)
    {
        Outline(c, x0, y0, w, h);
        var pts = new[] { new Vec2(x0, y0), new Vec2(x0 + w, y0), new Vec2(x0 + w, y0 + h), new Vec2(x0, y0 + h) };
        if (across) c.FillPolygonGradient(pts, new Vec2(x0, 0), bottom, new Vec2(x0 + w * 0.45f, 0), top);
        else c.FillPolygonGradient(pts, new Vec2(0, y0), top, new Vec2(0, y0 + h), bottom);
    }

    /// <summary>A round tower: lit down the middle, darker at the edges.</summary>
    private static void DrumTower(ICanvas c, float cx, float top, float bottom, float half)
    {
        Outline(c, cx - half, top, half * 2, bottom - top);
        var l = new[] { new Vec2(cx - half, top), new Vec2(cx, top), new Vec2(cx, bottom), new Vec2(cx - half, bottom) };
        var r = new[] { new Vec2(cx, top), new Vec2(cx + half, top), new Vec2(cx + half, bottom), new Vec2(cx, bottom) };
        c.FillPolygonGradient(l, new Vec2(cx - half, 0), StoneDark, new Vec2(cx - half * 0.2f, 0), StoneLight);
        c.FillPolygonGradient(r, new Vec2(cx - half * 0.2f, 0), StoneLight, new Vec2(cx + half, 0), StoneDark);
        for (float y = bottom - 8; y > top + 3; y -= 8)
        {
            c.Line(new Vec2(cx - half, y), new Vec2(cx + half, y), StoneDark.WithAlpha(0.6f), 0.6f);
            float off = ((int)(y / 8) & 1) == 0 ? 0 : half * 0.5f;
            c.Line(new Vec2(cx - half * 0.5f + off, y), new Vec2(cx - half * 0.5f + off, y + 8), StoneDark.WithAlpha(0.5f), 0.5f);
        }
    }

    private static void Merlons(ICanvas c, float x0, float x1, float y, float size, Rgba col)
    {
        float step = size * 1.8f;
        int n = Math.Max(2, (int)((x1 - x0 + size * 0.8f) / step));
        float gap = (x1 - x0 - size) / Math.Max(1, n - 1);
        for (int k = 0; k < n; k++)
        {
            float mx = x0 + k * gap;
            c.FillRect(mx - 0.8f, y - size - 0.8f, size + 1.6f, size + 0.8f, Halo.WithAlpha(0.7f));
            c.FillRect(mx, y - size, size, size, col);
        }
    }

    private static void Cone(ICanvas c, float cx, float y, float half, float rise, Rgba col)
    {
        var pts = new[] { new Vec2(cx - half - 1, y + 1), new Vec2(cx, y - rise - 1), new Vec2(cx + half + 1, y + 1) };
        c.FillPolygon(pts, Halo.WithAlpha(0.8f));
        c.FillPolygonGradient(new[] { new Vec2(cx - half, y), new Vec2(cx, y - rise), new Vec2(cx + half, y) }, new Vec2(cx - half, 0), col.Darker(0.7f), new Vec2(cx + half * 0.3f, 0), col.Lighter(0.2f));
        c.Line(new Vec2(cx - half, y), new Vec2(cx + half, y), col.Darker(0.6f), 1);
    }

    /// <summary>A Japanese roof: a wide eave that sweeps up at the tips, curving in to a short ridge.</summary>
    private static void JRoof(ICanvas c, float cx, float y, float half, float rise, Rgba col, bool fish = false)
    {
        Vec2 P(float fx, float fy) => new(cx + fx, y + fy);
        var pts = new[]
        {
            P(-half - 4, -3.5f), P(-half, 0.5f), P(half, 0.5f), P(half + 4, -3.5f),
            P(half * 0.8f, -rise * 0.28f), P(half * 0.55f, -rise * 0.7f), P(half * 0.32f, -rise),
            P(-half * 0.32f, -rise), P(-half * 0.55f, -rise * 0.7f), P(-half * 0.8f, -rise * 0.28f),
        };
        var halo = pts.Select(p => new Vec2(cx + (p.X - cx) * 1.04f, y + (p.Y - y) * 1.08f - 0.5f)).ToArray();
        c.FillPolygon(halo, Halo.WithAlpha(0.8f));
        c.FillPolygonGradient(pts, P(0, -rise), col.Lighter(0.18f), P(0, 0), col.Darker(0.78f));
        // tile lines and the white-edged eave
        for (float k = -0.6f; k <= 0.61f; k += 0.3f) c.Line(P(half * k * 0.55f, -rise * 0.95f), P(half * k, -0.5f), col.Darker(0.6f).WithAlpha(0.6f), 0.5f);
        c.Line(P(-half - 4, -3.5f), P(-half, 0.5f), col.Lighter(0.5f), 0.8f);
        c.Line(P(-half, 0.5f), P(half, 0.5f), col.Lighter(0.45f), 0.9f);
        c.Line(P(half, 0.5f), P(half + 4, -3.5f), col.Lighter(0.5f), 0.8f);
        c.Line(P(-half * 0.34f, -rise), P(half * 0.34f, -rise), col.Darker(0.5f), 1.4f);
        if (fish)
        {
            // gold roof fish (shachi) curling up at each end of the ridge
            foreach (int s in new[] { -1, 1 })
            {
                var b = P(s * half * 0.32f, -rise);
                c.FillPolygon(new[] { b, b + new Vec2(-s * 1.5f, -3), b + new Vec2(s * 0.5f, -5.5f), b + new Vec2(s * 1.8f, -2) }, RoofGold);
            }
        }
    }

    private static void Nobori(Game g, ICanvas c, float x, float gy, float tall, Rgba team, float seed)
    {
        c.Line(new Vec2(x, gy), new Vec2(x, gy - tall), Halo.WithAlpha(0.8f), 2.4f);
        c.Line(new Vec2(x, gy), new Vec2(x, gy - tall), TimberDark, 1.1f);
        c.Line(new Vec2(x, gy - tall + 1), new Vec2(x + 6, gy - tall + 1), TimberDark, 0.9f);
        float wave = MathF.Sin(g.Time * 3 + seed) * 1.2f;
        var cloth = new[] { new Vec2(x + 0.5f, gy - tall + 1.5f), new Vec2(x + 6, gy - tall + 1.5f), new Vec2(x + 6 + wave, gy - tall * 0.45f), new Vec2(x + 0.5f + wave * 0.6f, gy - tall * 0.45f) };
        c.FillPolygon(cloth, team.WithAlpha(0.95f));
        c.FillCircle(new Vec2(x + 3.3f + wave * 0.4f, gy - tall * 0.8f), 1.7f, Plaster);
        c.Line(new Vec2(x + 0.5f, gy - tall + 1.5f), new Vec2(x + 0.5f + wave * 0.6f, gy - tall * 0.45f), team.Darker(0.6f), 0.6f);
    }

    /// <summary>A small round crest in the team's colour.</summary>
    private static void Mon(ICanvas c, Vec2 at, float r, Rgba team)
    {
        c.FillCircle(at, r + 0.7f, Plaster);
        c.FillCircle(at, r, team);
        c.FillCircle(at, r * 0.35f, Plaster);
    }

    // ------------------------------------------------------------------ European castle

    private static void DrawFortEuropean(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int outward = fort.Team == 0 ? -1 : 1;
        var team = Game.TeamColors[fort.Team];
        if (fort.Level == 1)
        {
            // A palisade of sharpened stakes with a little gate and a pennant.
            for (float x = x0 + 3; x <= x1 - 3; x += 5.5f)
            {
                float sh = h - ((int)(x * 7) % 5);
                c.FillRect(x - 2.9f, gy - sh + 3, 5.8f, sh - 3, Halo.WithAlpha(0.6f));
                c.FillPolygonGradient(new[] { new Vec2(x - 2.4f, gy - sh + 4), new Vec2(x, gy - sh - 1), new Vec2(x + 2.4f, gy - sh + 4), new Vec2(x + 2.4f, gy), new Vec2(x - 2.4f, gy) },
                    new Vec2(x - 2.4f, 0), TimberLight, new Vec2(x + 2.4f, 0), Timber);
            }
            c.FillRect(x0 + 2, gy - h * 0.62f, w - 4, 2.4f, TimberDark);
            c.FillRect(x0 + 2, gy - h * 0.25f, w - 4, 2.4f, TimberDark);
            c.FillRect(fort.X - 5, gy - 14, 10, 14, new Rgba(52, 36, 24, 245));
            c.Line(new Vec2(fort.X, gy - 14), new Vec2(fort.X, gy), Timber, 0.8f);
            c.Line(new Vec2(fort.X, gy - h), new Vec2(fort.X, gy - h - 20), TimberDark, 1.3f);
            Flag(g, c, new Vec2(fort.X, gy - h - 20), 15, 8, team, -outward);
            return;
        }
        float wallH = fort.Level == 2 ? h : 32;
        float keepW = 26, keepH = h, keepX = fort.X - outward * 2;
        if (fort.Level == 4)
        {
            // the keep, standing behind the curtain wall
            ShadedBox(c, keepX - keepW / 2, gy - keepH + 6, keepW, keepH - 6, StoneLight, StoneMid);
            Merlons(c, keepX - keepW / 2, keepX + keepW / 2, gy - keepH + 6, 4, StoneLight);
            for (int k = -1; k <= 1; k += 2) c.FillRect(keepX + k * 6 - 1.5f, gy - keepH + 15, 3, 6, new Rgba(40, 40, 50, 230));
            // a long banner hanging down the keep
            float sway = MathF.Sin(g.Time * 1.6f + fort.Team) * 0.8f;
            var bt = new Vec2(keepX, gy - keepH + 24);
            c.FillPolygon(new[] { bt + new Vec2(-5, 0), bt + new Vec2(5, 0), bt + new Vec2(5 + sway, 22), bt + new Vec2(sway, 18), bt + new Vec2(-5 + sway, 22) }, team.WithAlpha(0.96f));
            c.Line(bt + new Vec2(-6, 0), bt + new Vec2(6, 0), RoofGold, 1.2f);
            c.Line(bt + new Vec2(-2.5f + sway * 0.4f, 9), bt + new Vec2(sway * 0.5f, 5), RoofGold, 1);
            c.Line(bt + new Vec2(sway * 0.5f, 5), bt + new Vec2(2.5f + sway * 0.4f, 9), RoofGold, 1);
            c.Line(new Vec2(keepX, gy - keepH + 2), new Vec2(keepX, gy - keepH - 18), TimberDark, 1.3f);
            Flag(g, c, new Vec2(keepX, gy - keepH - 18), 16, 9, team, -outward);
        }
        // the curtain wall
        ShadedBox(c, x0, gy - wallH, w, wallH, StoneLight, StoneMid);
        Merlons(c, x0, x1, gy - wallH, 4.5f, StoneLight);
        c.Line(new Vec2(x0, gy - wallH + 1), new Vec2(x1, gy - wallH + 1), StoneDark, 0.9f);
        for (int row = 1; row * 7 < wallH - 2; row++)
        {
            float y = gy - row * 7;
            c.Line(new Vec2(x0, y), new Vec2(x1, y), StoneDark.WithAlpha(0.55f), 0.55f);
            for (float x = x0 + (row % 2) * 6; x < x1; x += 12) c.Line(new Vec2(x, y), new Vec2(x, y + 7), StoneDark.WithAlpha(0.45f), 0.5f);
        }
        // arched gate with the portcullis half up
        float gx = fort.Level == 4 ? fort.X + outward * 2 : fort.X - outward * w * 0.12f;
        c.FillRect(gx - 7, gy - 16, 14, 16, new Rgba(28, 24, 22, 245));
        c.FillCircle(new Vec2(gx, gy - 16), 7, new Rgba(28, 24, 22, 245));
        for (float x = gx - 5; x <= gx + 5.1f; x += 2.5f) c.Line(new Vec2(x, gy - 21), new Vec2(x, gy - 7), new Rgba(90, 92, 100, 245), 0.8f);
        for (float y = gy - 19; y < gy - 7; y += 3) c.Line(new Vec2(gx - 6, y), new Vec2(gx + 6, y), new Rgba(90, 92, 100, 245), 0.7f);
        for (float x = gx - 5; x <= gx + 5.1f; x += 2.5f) c.FillPolygon(new[] { new Vec2(x - 0.7f, gy - 7), new Vec2(x + 0.7f, gy - 7), new Vec2(x, gy - 5) }, new Rgba(90, 92, 100, 245));
        c.Line(new Vec2(gx - 8, gy - 16), new Vec2(gx - 8, gy), StoneDark, 1.2f);
        c.Line(new Vec2(gx + 8, gy - 16), new Vec2(gx + 8, gy), StoneDark, 1.2f);
        if (fort.Level == 2)
        {
            c.Line(new Vec2(fort.X + outward * w * 0.3f, gy - wallH - 4), new Vec2(fort.X + outward * w * 0.3f, gy - wallH - 24), TimberDark, 1.3f);
            Flag(g, c, new Vec2(fort.X + outward * w * 0.3f, gy - wallH - 24), 15, 9, team, -outward);
            return;
        }
        // round towers with slate cones
        void Tower(float tx, float top, float half, bool flag)
        {
            DrumTower(c, tx, top, gy, half);
            c.FillRect(tx - half - 1.5f, top - 2, half * 2 + 3, 3, StoneMid);
            for (float y = top + 10; y < gy - 16; y += 14) c.FillRect(tx - 1, y, 2, 5.5f, new Rgba(36, 36, 44, 235));
            Cone(c, tx, top - 2, half + 2.5f, half * 1.9f, Slate);
            if (g.Night > 0.4f) c.Glow(new Vec2(tx, top + 12), 6, new Rgba(255, 190, 90, 150));
            if (!flag) return;
            c.Line(new Vec2(tx, top - 2 - half * 1.9f), new Vec2(tx, top - 2 - half * 1.9f - 12), TimberDark, 1.2f);
            Flag(g, c, new Vec2(tx, top - 2 - half * 1.9f - 12), 14, 8, team, -outward);
        }
        float edge = fort.X + outward * (w / 2 - 9);
        Tower(edge, gy - (fort.Level == 3 ? h - 18 : h - 22), 9, true);
        if (fort.Level == 4) Tower(fort.X - outward * (w / 2 - 7), gy - h * 0.55f, 7, false);
    }

    // ------------------------------------------------------------------ Japanese castle

    private static void Ishigaki(ICanvas c, float cx, float gy, float half, float hgt)
    {
        var pts = new[] { new Vec2(cx - half - 2, gy), new Vec2(cx - half + 3, gy - hgt), new Vec2(cx + half - 3, gy - hgt), new Vec2(cx + half + 2, gy) };
        c.FillPolygon(pts.Select(p => p + new Vec2(MathF.Sign(p.X - cx) * 1, -0.5f)).ToArray(), Halo.WithAlpha(0.8f));
        c.FillPolygonGradient(pts, new Vec2(0, gy - hgt), StoneLight, new Vec2(0, gy), StoneDark);
        for (int row = 1; row * 4.5f < hgt; row++)
        {
            float y = gy - row * 4.5f, t = row * 4.5f / hgt;
            float l = cx - half - 2 + 5 * t, r = cx + half + 2 - 5 * t;
            c.Line(new Vec2(l, y), new Vec2(r, y), StoneDark.WithAlpha(0.6f), 0.5f);
            for (float x = l + (row % 2) * 3 + 2; x < r - 1; x += 6.5f) c.Line(new Vec2(x, y), new Vec2(x + 0.6f, y + 4.5f), StoneDark.WithAlpha(0.5f), 0.45f);
        }
    }

    /// <summary>One storey of a keep or turret: white plaster over dark boards, a window or two.</summary>
    private static void JTier(Game g, ICanvas c, float cx, float bottom, float half, float hgt, bool boards = true)
    {
        ShadedBox(c, cx - half, bottom - hgt, half * 2, hgt, Plaster, PlasterShade);
        if (boards)
        {
            c.FillRect(cx - half, bottom - hgt * 0.42f, half * 2, hgt * 0.42f, Board);
            for (float x = cx - half + 2; x < cx + half; x += 2.5f) c.Line(new Vec2(x, bottom - hgt * 0.42f), new Vec2(x, bottom), new Rgba(70, 64, 62, 220), 0.4f);
        }
        var win = g.Night > 0.4f ? new Rgba(255, 205, 110, 250) : new Rgba(56, 52, 54, 240);
        int n = half > 12 ? 3 : half > 7 ? 2 : 1;
        for (int k = 0; k < n; k++)
        {
            float wx = cx + (n == 1 ? 0 : (k - (n - 1) / 2f) * half * 0.8f);
            c.FillRect(wx - 1.6f, bottom - hgt * 0.85f, 3.2f, hgt * 0.32f, win);
            c.Line(new Vec2(wx, bottom - hgt * 0.85f), new Vec2(wx, bottom - hgt * 0.53f), Plaster.WithAlpha(0.7f), 0.4f);
        }
        if (g.Night > 0.4f) c.Glow(new Vec2(cx, bottom - hgt * 0.7f), half, new Rgba(255, 190, 90, 90));
    }

    private static void DrawFortJapanese(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int outward = fort.Team == 0 ? -1 : 1;
        var team = Game.TeamColors[fort.Team];
        if (fort.Level == 1)
        {
            // A bamboo fence lashed with rope, and a pair of tall nobori banners.
            for (float x = x0 + 2.5f; x <= x1 - 2; x += 4)
            {
                float sh = h - ((int)(x * 5) % 4);
                c.FillRect(x - 2.4f, gy - sh - 1, 4.8f, sh + 1, Halo.WithAlpha(0.55f));
                c.FillPolygonGradient(new[] { new Vec2(x - 1.8f, gy - sh), new Vec2(x + 1.8f, gy - sh), new Vec2(x + 1.8f, gy), new Vec2(x - 1.8f, gy) },
                    new Vec2(x - 1.8f, 0), Bamboo.Lighter(0.2f), new Vec2(x + 1.8f, 0), BambooDark);
                c.FillEllipse(new Vec2(x, gy - sh), 1.8f, 0.8f, BambooDark);
                for (float y = gy - 7; y > gy - sh + 2; y -= 8) c.Line(new Vec2(x - 1.8f, y), new Vec2(x + 1.8f, y), BambooDark, 0.6f);
            }
            foreach (float f in new[] { 0.3f, 0.7f })
            {
                c.Line(new Vec2(x0 + 1, gy - h * f), new Vec2(x1 - 1, gy - h * f), new Rgba(70, 56, 40, 240), 1.6f);
                for (float x = x0 + 4.5f; x < x1 - 2; x += 8) c.Line(new Vec2(x - 0.8f, gy - h * f - 1.5f), new Vec2(x + 0.8f, gy - h * f + 1.5f), new Rgba(70, 56, 40, 240), 0.8f);
            }
            Nobori(g, c, fort.X - 9, gy - 2, h + 22, team, fort.Team);
            Nobori(g, c, fort.X + 9, gy - 2, h + 18, team, fort.Team + 2);
            return;
        }
        float wallH = fort.Level == 2 ? h : 30;
        if (fort.Level == 4)
        {
            // The tenshu: a stone base and three storeys, each with its sweeping roof, gold fish on top.
            float kx = fort.X + outward * 6;
            Ishigaki(c, kx, gy, 19, 17);
            float b = gy - 17;
            JTier(g, c, kx, b + 0.5f, 15, 16);
            JRoof(c, kx, b - 16, 19, 6, Tile);
            // a little triangular gable on the first roof, with the team's crest
            c.FillPolygon(new[] { new Vec2(kx - 6, b - 17), new Vec2(kx, b - 24), new Vec2(kx + 6, b - 17) }, Plaster);
            c.Line(new Vec2(kx - 7, b - 16.5f), new Vec2(kx, b - 24.5f), Tile, 1.1f);
            c.Line(new Vec2(kx, b - 24.5f), new Vec2(kx + 7, b - 16.5f), Tile, 1.1f);
            Mon(c, new Vec2(kx, b - 19.5f), 1.6f, team);
            b -= 20;
            JTier(g, c, kx, b + 0.5f, 11, 13);
            JRoof(c, kx, b - 13, 15, 5.5f, Tile);
            b -= 17;
            JTier(g, c, kx, b + 0.5f, 7.5f, 11, boards: false);
            JRoof(c, kx, b - 11, 11, 7, Tile, fish: true);
            // the wall and gate on the inner side
            float wx0 = outward < 0 ? kx + 18 : x0, wx1 = outward < 0 ? x1 : kx - 18;
            JWall(g, c, wx0, wx1, gy, 30);
            float gx = (wx0 + wx1) / 2;
            JGate(c, gx, gy, team);
            Nobori(g, c, outward < 0 ? x1 - 3 : x0 + 3, gy, 48, team, fort.Team + 4);
            return;
        }
        // stone base with a white plaster wall and a tiled cap
        JWall(g, c, x0, x1, gy, wallH);
        JGate(c, fort.X - outward * w * 0.14f, gy, team);
        if (fort.Level == 2)
        {
            Nobori(g, c, fort.X + outward * w * 0.3f, gy - wallH + 2, 30, team, fort.Team);
            return;
        }
        // a two-storey turret (yagura) at the outer corner
        float tx = fort.X + outward * (w / 2 - 12);
        Ishigaki(c, tx, gy, 12, 16);
        JTier(g, c, tx, gy - 15.5f, 10, 14);
        JRoof(c, tx, gy - 30, 14, 5.5f, Tile);
        JTier(g, c, tx, gy - 33.5f, 6.5f, 10, boards: false);
        JRoof(c, tx, gy - 44, 10, 6.5f, Tile, fish: true);
        Mon(c, new Vec2(tx, gy - 38.5f), 1.6f, team);
        Nobori(g, c, fort.X - outward * (w / 2 - 4), gy, 44, team, fort.Team + 2);
    }

    private static void JWall(Game g, ICanvas c, float x0, float x1, float gy, float wallH)
    {
        float baseH = Math.Min(12, wallH * 0.35f);
        float cx = (x0 + x1) / 2, half = (x1 - x0) / 2;
        Ishigaki(c, cx, gy, half - 1, baseH);
        ShadedBox(c, x0 + 3, gy - wallH + 3, x1 - x0 - 6, wallH - baseH - 2.5f, Plaster, PlasterShade);
        c.FillRect(x0 + 3, gy - baseH - 5, x1 - x0 - 6, 4.5f, Board);
        // loopholes: little triangles and squares
        for (float x = x0 + 8; x < x1 - 6; x += 9)
        {
            if (((int)(x / 9) & 1) == 0) c.FillPolygon(new[] { new Vec2(x - 1.5f, gy - baseH - 8), new Vec2(x + 1.5f, gy - baseH - 8), new Vec2(x, gy - baseH - 11) }, Board);
            else c.FillRect(x - 1.2f, gy - baseH - 11, 2.4f, 2.4f, Board);
        }
        // the tiled cap along the top
        float y = gy - wallH + 3;
        c.FillRect(x0 + 1, y - 3.5f, x1 - x0 - 2, 3.5f, Halo.WithAlpha(0.7f));
        c.FillPolygon(new[] { new Vec2(x0 + 1, y + 0.5f), new Vec2(x0 + 3, y - 3), new Vec2(x1 - 3, y - 3), new Vec2(x1 - 1, y + 0.5f) }, Tile);
        c.Line(new Vec2(x0 + 1, y + 0.5f), new Vec2(x1 - 1, y + 0.5f), TileLight, 0.7f);
    }

    private static void JGate(ICanvas c, float gx, float gy, Rgba team)
    {
        c.FillRect(gx - 6.5f, gy - 14, 13, 14, new Rgba(54, 40, 30, 245));
        c.Line(new Vec2(gx, gy - 14), new Vec2(gx, gy), new Rgba(30, 22, 18, 245), 0.8f);
        for (int k = -1; k <= 1; k += 2) for (float y = gy - 11; y < gy - 1; y += 4) c.FillCircle(new Vec2(gx + k * 3.3f, y), 0.55f, RoofGold);
        c.FillRect(gx - 8, gy - 15.5f, 16, 2, TimberDark);
        JRoof(c, gx, gy - 15.5f, 9, 4, Tile);
        Mon(c, new Vec2(gx, gy - 17.8f), 1.2f, team);
    }

    // ------------------------------------------------------------------ houses

    private static void DrawHouseEuropean(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        float w = i % 2 == 0 ? 19 : 16, h = i % 3 == 1 ? 16 : 13;
        var roof = Rgba.Mix(new Rgba(176, 82, 52, 240), team, 0.22f);
        float chx = x + (i % 2 == 0 ? w * 0.25f : -w * 0.25f);
        c.FillRect(chx - 2, gy - h - 12, 4, 9, StoneMid);
        ShadedBox(c, x - w / 2, gy - h, w, h, Plaster, PlasterShade);
        // the timber frame
        var t = TimberDark;
        c.Line(new Vec2(x - w / 2, gy - h), new Vec2(x - w / 2, gy), t, 1.2f);
        c.Line(new Vec2(x + w / 2, gy - h), new Vec2(x + w / 2, gy), t, 1.2f);
        c.Line(new Vec2(x - w / 2, gy - h * 0.5f), new Vec2(x + w / 2, gy - h * 0.5f), t, 1);
        c.Line(new Vec2(x - w / 2, gy - h + 0.5f), new Vec2(x + w / 2, gy - h + 0.5f), t, 1);
        c.Line(new Vec2(x - w / 2, gy - h * 0.5f), new Vec2(x - w / 2 + w * 0.3f, gy - h + 0.5f), t, 0.8f);
        c.Line(new Vec2(x + w / 2, gy - h * 0.5f), new Vec2(x + w / 2 - w * 0.3f, gy - h + 0.5f), t, 0.8f);
        c.Line(new Vec2(x, gy - h), new Vec2(x, gy - h * 0.5f), t, 0.8f);
        // steep roof
        var rp = new[] { new Vec2(x - w / 2 - 3, gy - h + 1), new Vec2(x, gy - h - 12), new Vec2(x + w / 2 + 3, gy - h + 1) };
        c.FillPolygon(new[] { rp[0] + new Vec2(-1, 1), rp[1] + new Vec2(0, -1.5f), rp[2] + new Vec2(1, 1) }, Halo.WithAlpha(0.8f));
        c.FillPolygonGradient(rp, new Vec2(x - w / 2, 0), roof.Darker(0.75f), new Vec2(x + w / 4, 0), roof.Lighter(0.15f));
        for (int k = 1; k <= 3; k++)
        {
            float f = k / 4f;
            c.Line(Vec2.Lerp(rp[1], rp[0], f), Vec2.Lerp(rp[1], rp[2], f), roof.Darker(0.7f).WithAlpha(0.6f), 0.5f);
        }
        // door and window
        c.FillRect(x - 2.6f, gy - 7, 5.2f, 7, new Rgba(96, 62, 36, 245));
        var win = lit ? new Rgba(255, 210, 110, 250) : new Rgba(150, 190, 215, 235);
        float wx = x + (i % 2 == 0 ? 5 : -5);
        c.FillRect(wx - 2, gy - h * 0.5f + 1.5f, 4, 3.6f, win);
        c.Line(new Vec2(wx, gy - h * 0.5f + 1.5f), new Vec2(wx, gy - h * 0.5f + 5.1f), t, 0.5f);
        if (lit) c.Glow(new Vec2(wx, gy - h * 0.5f + 3), 7, new Rgba(255, 200, 90, 120));
        for (int k = 0; k < 3; k++)
        {
            float tt = (g.Time * 0.4f + k / 3f + i * 0.37f) % 1f;
            var puff = new Vec2(chx + MathF.Sin(tt * 5 + i) * 3 + tt * 6, gy - h - 13 - tt * 24);
            c.FillCircle(puff, 1.4f + tt * 3, new Rgba(200, 200, 205, (byte)(110 * (1 - tt))));
        }
    }

    private static void DrawHouseJapanese(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        float w = i % 2 == 0 ? 21 : 18, h = i % 3 == 1 ? 14 : 12;
        ShadedBox(c, x - w / 2, gy - h, w, h, Plaster, PlasterShade);
        // dark slatted lower front (koshi lattice)
        float lowH = h * 0.62f;
        c.FillRect(x - w / 2, gy - lowH, w, lowH, new Rgba(70, 50, 36, 245));
        for (float sx = x - w / 2 + 1.2f; sx < x + w / 2; sx += 1.6f) c.Line(new Vec2(sx, gy - lowH), new Vec2(sx, gy), new Rgba(120, 88, 60, 230), 0.45f);
        // a slatted upper window
        float uw = w * 0.45f;
        c.FillRect(x - uw / 2, gy - h + 1.5f, uw, 2.6f, Board);
        for (float sx = x - uw / 2 + 1; sx < x + uw / 2; sx += 1.5f) c.Line(new Vec2(sx, gy - h + 1.5f), new Vec2(sx, gy - h + 4.1f), PlasterShade, 0.4f);
        // doorway with a noren curtain in the team's colour
        float dx = x + (i % 2 == 0 ? -w * 0.22f : w * 0.22f);
        c.FillRect(dx - 3, gy - 8, 6, 8, new Rgba(30, 24, 20, 245));
        float sway = MathF.Sin(g.Time * 1.8f + i) * 0.4f;
        c.FillPolygon(new[] { new Vec2(dx - 3.4f, gy - 8), new Vec2(dx + 3.4f, gy - 8), new Vec2(dx + 3.4f + sway, gy - 4.2f), new Vec2(dx - 3.4f + sway, gy - 4.2f) }, team.WithAlpha(0.95f));
        c.Line(new Vec2(dx, gy - 7.5f), new Vec2(dx + sway, gy - 4.2f), team.Darker(0.55f), 0.6f);
        // roof
        JRoof(c, x, gy - h, w / 2 + 1.5f, 6, Tile);
        // a paper lantern by the door
        float lx = dx + (i % 2 == 0 ? 5 : -5);
        c.Line(new Vec2(lx, gy - h + 1), new Vec2(lx, gy - h + 2.5f), Board, 0.5f);
        c.FillEllipse(new Vec2(lx, gy - h + 4.5f), 1.7f, 2.3f, lit ? new Rgba(255, 200, 120, 250) : new Rgba(230, 90, 60, 240));
        if (lit) c.Glow(new Vec2(lx, gy - h + 4.5f), 8, new Rgba(255, 170, 80, 140));
    }

    // ------------------------------------------------------------------ fire, ruins, rising

    /// <summary>Flames over a burning building, smoke, the building blackening, and (if it can be saved) a bucket chain.</summary>
    private static void DrawBuildingFire(Game g, ICanvas c, BuildingFire f, int outward)
    {
        float gy = g.Ground;
        float heat = MathUtil.Clamp01(f.Burn / 3) * (f.Out > 0 ? MathUtil.Clamp01(f.Out / 1.2f) : 1);
        float halfW = f.Landmark ? 16 : 11, top = f.Landmark ? 34 : 24;
        float done = MathUtil.Clamp01(f.Burn / Math.Max(1, f.Needed));
        // scorch the building
        c.FillRect(f.X - halfW, gy - top, halfW * 2, top, new Rgba(30, 20, 14, (byte)(150 * done)));
        // smoke column
        for (int k = 0; k < 8; k++)
        {
            float t = (g.Time * 0.45f + k / 8f) % 1f;
            var p = new Vec2(f.X + MathF.Sin(t * 4 + k) * 4 + t * 14 * -outward, gy - top - 4 - t * 70);
            c.FillCircle(p, 3 + t * 11, new Rgba(56, 52, 50, (byte)(150 * (1 - t) * heat)));
        }
        c.Additive(true);
        c.Glow(new Vec2(f.X, gy - top * 0.5f), 34 + 6 * MathF.Sin(g.Time * 9), new Rgba(255, 130, 40, (byte)(170 * heat)));
        for (int k = 0; k < 6; k++)
        {
            float px = f.X + (k - 2.5f) * halfW * 0.36f;
            float fl = (0.65f + 0.35f * MathF.Sin(g.Time * 13 + k * 2.1f)) * heat;
            float baseY = gy - top * (0.25f + 0.6f * (1 - MathF.Abs(k - 2.5f) / 3f));
            float hgt = (f.Landmark ? 20 : 14) * fl, bw = 3.4f;
            float lean = MathF.Sin(g.Time * 5 + k) * 2;
            c.FillPolygon(new[] { new Vec2(px - bw, baseY), new Vec2(px - bw * 0.4f + lean * 0.5f, baseY - hgt * 0.6f), new Vec2(px + lean, baseY - hgt), new Vec2(px + bw * 0.5f + lean * 0.5f, baseY - hgt * 0.55f), new Vec2(px + bw, baseY) },
                new Rgba(240, 110, 30, (byte)(210 * heat)));
            c.FillPolygon(new[] { new Vec2(px - bw * 0.5f, baseY), new Vec2(px + lean * 0.6f, baseY - hgt * 0.6f), new Vec2(px + bw * 0.5f, baseY) }, new Rgba(255, 225, 110, (byte)(230 * heat)));
        }
        c.Additive(false);
        if (f.Raid || f.Out > 0) return;
        // the bucket chain: villagers stand on the far side and pass buckets along, the first one throws
        int away = outward == -1 ? 1 : -1;
        var ink = new Rgba(70, 60, 54, 235);
        for (int j = 0; j < 3; j++)
        {
            float vx = f.X + away * (halfW + 7 + j * 8);
            float swing = MathF.Sin(g.Time * 6 + j * 2.1f);
            var hip = new Vec2(vx, gy - 6);
            c.Line(hip, new Vec2(vx - 2, gy), ink, 1.2f);
            c.Line(hip, new Vec2(vx + 2, gy), ink, 1.2f);
            c.Line(hip, hip + new Vec2(0, -6.5f), ink, 1.2f);
            var hand = hip + new Vec2(-away * 3.5f * swing, -6 + MathF.Abs(swing) * -1.5f);
            c.Line(hip + new Vec2(0, -5.5f), hand, ink, 1);
            c.FillCircle(hip + new Vec2(0, -9), 2.2f, ink);
            if (swing > 0.2f) c.FillRect(hand.X - 1.4f, hand.Y, 2.8f, 2.6f, new Rgba(120, 130, 145, 245));
        }
        // a splash of water at the fire
        float sp = (g.Time * 1.6f) % 1f;
        if (sp < 0.35f)
            for (int k = 0; k < 5; k++)
                c.FillCircle(new Vec2(f.X + away * (halfW + 2 - sp * 18 - k * 1.5f), gy - 10 - k * 2.5f + sp * 10), 1, new Rgba(120, 180, 240, 220));
    }

    private static void DrawRuin(Game g, ICanvas c, Ruin r)
    {
        float gy = g.Ground;
        float a = MathUtil.Clamp01((r.Until - g.Time) / 5f);
        float s = r.Landmark ? 1.35f : 1f;
        var ash = new Rgba(52, 46, 42, (byte)(235 * a));
        var charred = new Rgba(38, 30, 26, (byte)(240 * a));
        c.FillRect(r.X - 11 * s, gy - 3, 22 * s, 3, ash);
        c.FillPolygon(new[] { new Vec2(r.X - 10 * s, gy), new Vec2(r.X - 10 * s, gy - 12 * s), new Vec2(r.X - 8 * s, gy - 10 * s), new Vec2(r.X - 7.5f * s, gy - 15 * s), new Vec2(r.X - 5.5f * s, gy - 11 * s), new Vec2(r.X - 5.5f * s, gy) }, charred);
        c.FillPolygon(new[] { new Vec2(r.X + 6 * s, gy), new Vec2(r.X + 6 * s, gy - 9 * s), new Vec2(r.X + 8 * s, gy - 11 * s), new Vec2(r.X + 9 * s, gy - 8 * s), new Vec2(r.X + 9 * s, gy) }, charred);
        c.Line(new Vec2(r.X - 7 * s, gy - 2), new Vec2(r.X + 8 * s, gy - 8 * s), charred, 2.4f);
        if (r.Culture == 1)
            for (int k = 0; k < 4; k++) c.FillRect(r.X - 4 * s + k * 3 * s, gy - 4 - (k & 1) * 1.5f, 2.6f * s, 1.4f, new Rgba(80, 86, 98, (byte)(230 * a)));
        // embers for a while, then a wisp of smoke
        float age = g.Time - r.Born;
        if (age < 12) for (int k = 0; k < 3; k++)
            {
                float fl = 0.5f + 0.5f * MathF.Sin(g.Time * 7 + k * 2);
                c.FillCircle(new Vec2(r.X - 5 * s + k * 5 * s, gy - 2), 1.1f, new Rgba(255, 120, 40, (byte)(200 * fl * (1 - age / 12))));
            }
        for (int k = 0; k < 3; k++)
        {
            float t = (g.Time * 0.3f + k / 3f) % 1f;
            c.FillCircle(new Vec2(r.X + MathF.Sin(t * 4 + k) * 3 + t * 6, gy - 10 - t * 34), 1.5f + t * 4, new Rgba(110, 108, 106, (byte)(90 * (1 - t) * a)));
        }
    }

    /// <summary>Scaffolding and a builder hammering away while a new building goes up.</summary>
    private static void DrawScaffold(Game g, ICanvas c, Rising r, float halfW, float top)
    {
        float p = (g.Time - r.Start) / Rising.Time;
        float a = MathUtil.Clamp01((1 - p) * 4);
        float gy = g.Ground;
        var pole = new Rgba(196, 160, 110, (byte)(235 * a));
        float l = r.X - halfW - 3, rt = r.X + halfW + 3;
        c.Line(new Vec2(l, gy), new Vec2(l, gy - top), pole, 1.3f);
        c.Line(new Vec2(rt, gy), new Vec2(rt, gy - top), pole, 1.3f);
        for (float y = gy - 8; y > gy - top; y -= 9) c.Line(new Vec2(l - 1, y), new Vec2(rt + 1, y), pole, 1.1f);
        c.Line(new Vec2(l, gy), new Vec2(rt, gy - top * 0.6f), pole.WithAlpha(0.7f), 0.8f);
        // the builder up top
        float by = gy - top + 1, bx = r.X + MathF.Sin(g.Time * 0.8f) * halfW * 0.6f;
        var ink = new Rgba(70, 60, 54, (byte)(235 * a));
        c.Line(new Vec2(bx, by), new Vec2(bx - 1.5f, by + 5), ink, 1.1f);
        c.Line(new Vec2(bx, by), new Vec2(bx + 1.5f, by + 5), ink, 1.1f);
        c.Line(new Vec2(bx, by), new Vec2(bx, by - 6), ink, 1.1f);
        c.FillCircle(new Vec2(bx, by - 8.5f), 2, ink);
        float hammer = MathF.Sin(g.Time * 10) > 0 ? -1 : 1;
        var hand = new Vec2(bx + 3.5f, by - 4 + hammer * 2.5f);
        c.Line(new Vec2(bx, by - 5), hand, ink, 1);
        c.Line(hand, hand + new Vec2(0, -2.5f), new Rgba(90, 90, 96, (byte)(235 * a)), 1.6f);
    }

    /// <summary>How big a building is, for its scaffolding and fire.</summary>
    private static (float HalfW, float Top) BuildingSize(bool landmark, int culture, int i) =>
        !landmark ? (11, 24) : (culture, i) switch { (1, 3) or (0, 2) => (14, 56), (Game.Harbour, 0) => (12, 64), (Game.Harbour, 3) => (17, 54), (Game.Desert, 3) => (13, 50), _ => (17, 40) };
}
