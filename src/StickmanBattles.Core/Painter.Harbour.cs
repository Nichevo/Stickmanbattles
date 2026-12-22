namespace StickmanBattles.Core;

/// <summary>v6.3: the Harbour town: white plaster, pale timber, blue slate, quays, masts and a lighthouse.</summary>
public static partial class Painter
{
    private static readonly Rgba White1 = new(248, 246, 238, 250), White2 = new(206, 212, 220, 250);
    private static readonly Rgba SlateBlue = new(66, 104, 156, 248), Terracotta = new(200, 104, 70, 248);
    private static readonly Rgba Pale = new(206, 178, 134, 245), PaleDark = new(150, 118, 80, 245);
    private static readonly Rgba Lamp = new(255, 236, 160, 250), Glass = new(120, 168, 200, 240);

    /// <summary>A timber quay on piles, with water lapping at it.</summary>
    private static void Quay(Game g, ICanvas c, float x0, float x1, float gy, float high = 6)
    {
        c.FillRect(x0, gy - high * 0.45f, x1 - x0, high * 0.45f, new Rgba(52, 104, 150, 220));
        for (float x = x0 + 1; x < x1; x += 5)
        {
            float wv = MathF.Sin(g.Time * 2 + x * 0.4f) * 0.7f;
            c.Line(V(x, gy - high * 0.38f + wv), V(x + 3, gy - high * 0.38f - wv), new Rgba(190, 226, 244, 220), 0.7f);
        }
        for (float x = x0 + 2; x < x1; x += 7.5f) c.Line(V(x, gy), V(x, gy - high), PaleDark.Darker(0.75f), 1.7f);
        ShadedBox(c, x0 - 1, gy - high - 1.6f, x1 - x0 + 2, 2.4f, Pale, PaleDark);
    }

    private static void ArchWindow(ICanvas c, float x, float y, float w, float h, bool lit)
    {
        var col = lit ? Lamp : new Rgba(58, 84, 112, 245);
        c.FillCircle(V(x, y + w / 2), w / 2 + 0.7f, SlateBlue); c.FillRect(x - w / 2 - 0.7f, y + w / 2, w + 1.4f, h - w / 2 + 0.7f, SlateBlue);
        c.FillCircle(V(x, y + w / 2), w / 2, col); c.FillRect(x - w / 2, y + w / 2, w, h - w / 2, col);
        c.Line(V(x, y), V(x, y + h), White1.WithAlpha(0.8f), 0.5f);
        if (lit) c.Glow(V(x, y + h / 2), 7, new Rgba(255, 230, 150, 110));
    }

    /// <summary>A mast with a cross-yard, stays and a pennant, flying a white sail and star.</summary>
    private static void Mast(Game g, ICanvas c, float x, float bottom, float tall, Rgba team, int dir, bool sail = true)
    {
        Pole(c, x, bottom, bottom - tall, 1.4f);
        c.Line(V(x - 6, bottom), V(x, bottom - tall * 0.8f), new Rgba(90, 80, 70, 170), 0.5f); c.Line(V(x + 6, bottom), V(x, bottom - tall * 0.8f), new Rgba(90, 80, 70, 170), 0.5f);
        Flag(g, c, V(x, bottom - tall + 1), 13, 5, team, dir);
        if (!sail) return;
        float top = bottom - tall + 9, bl = 2 + MathF.Sin(g.Time * 1.3f + x) * 0.8f;
        c.Line(V(x - 6.5f, top), V(x + 6.5f, top), TimberDark, 1.1f);
        Shape(c, new[] { V(x - 6, top + 0.5f), V(x + 6, top + 0.5f), V(x + 5.5f + bl * dir, top + 7), V(x + 5.5f, top + 13), V(x - 5.5f, top + 13), V(x - 5.5f + bl * dir, top + 7) }, White1, White2);
        Star(c, V(x + bl * 0.5f * dir, top + 6.8f), 3.2f, team);
    }

    private static void Star(ICanvas c, Vec2 at, float r, Rgba col)
    {
        var p = new Vec2[10];
        for (int k = 0; k < 10; k++) p[k] = at + Vec2.Polar(-MathF.PI / 2 + k * MathF.PI / 5, k % 2 == 0 ? r : r * 0.42f);
        c.FillPolygon(p, col);
    }

    private static void DrawFortHarbour(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1;
        var team = Game.TeamColors[fort.Team];
        bool lit = g.Night > 0.4f;
        if (fort.Level == 1)
        {
            // driftwood planks of every length roped to a rail, on the quay
            for (float x = x0 + 3; x < x1 - 1; x += 5)
            {
                float sh = h - 8 * Grain((int)x * 3), tone = Grain((int)x);
                c.FillRect(x - 3.1f, gy - sh - 2.4f, 6.2f, sh - 4, Halo.WithAlpha(0.45f));
                c.FillPolygonGradient(new[] { V(x - 2.3f, gy - 5), V(x - 2.3f, gy - sh), V(x + 2.3f, gy - sh - 1.5f), V(x + 2.3f, gy - 5) }, V(x - 2.3f, 0), PaleDark, V(x + 1, 0), Rgba.Mix(Pale, White1, tone * 0.6f));
            }
            c.Line(V(x0 + 1, gy - 17), V(x1 - 1, gy - 16), PaleDark.Darker(0.7f), 1.6f);
            for (float x = x0 + 5.5f; x < x1 - 2; x += 10) c.Circle(V(x, gy - 16.5f), 1.8f, new Rgba(226, 208, 160, 250), 0.9f);
            c.FillCircle(V(fort.X + o * 12, gy - 12), 3.6f, White1); c.FillCircle(V(fort.X + o * 12, gy - 12), 1.6f, PaleDark);   // a lifebuoy
            for (int k = 0; k < 4; k++) c.Line(V(fort.X + o * 12, gy - 12) + Vec2.Polar(k * 1.57f + 0.4f, 1.8f), V(fort.X + o * 12, gy - 12) + Vec2.Polar(k * 1.57f + 0.4f, 3.6f), team, 1.3f);
            Quay(g, c, x0, x1, gy);
            Mast(g, c, fort.X, gy - 6, h + 20, team, -o);
            return;
        }
        float wall = fort.Level == 2 ? h - 3 : 27;
        if (fort.Level == 4)
        {
            // a tall square tower on the quay with a balcony and a blue pyramid roof
            float kx = fort.X + o * 6, half = 14, top = gy - h + 18;
            ShadedBox(c, kx - half, top, half * 2, gy - top, White1, White2, across: true);
            for (float y = top + 7; y < gy - wall; y += 6) { c.FillRect(kx - half, y, 3, 3, Pale); c.FillRect(kx + half - 3, y + 3, 3, 3, Pale); }   // quoins
            ArchWindow(c, kx - 6, top + 5, 4.6f, 8, lit); ArchWindow(c, kx + 6, top + 5, 4.6f, 8, lit);
            ShadedBox(c, kx - half - 3, top + 17, half * 2 + 6, 2, Pale, PaleDark);
            for (float x = kx - half - 2; x <= kx + half + 2.1f; x += 2.6f) c.Line(V(x, top + 17), V(x, top + 13.5f), SlateBlue, 0.7f);
            c.Line(V(kx - half - 3, top + 13.5f), V(kx + half + 3, top + 13.5f), SlateBlue, 0.9f);
            Star(c, V(kx, top + 25), 4.4f, team);
            Gable(c, kx, top, half + 3, 17, SlateBlue);
            Pole(c, kx, top - 16, top - 30); Flag(g, c, V(kx, top - 30), 15, 8, team, -o);
        }
        // the sea wall: white plaster with a blue coping and ship's rails
        ShadedBox(c, x0, gy - wall, w, wall - 5, White1, White2);
        ShadedBox(c, x0 - 1, gy - wall - 2.5f, w + 2, 3, SlateBlue.Lighter(0.2f), SlateBlue.Darker(0.8f));
        for (float x = x0 + 4; x < x1; x += 9) { c.FillRect(x - 2, gy - wall - 6, 4, 4, White1); c.FillRect(x - 2, gy - wall - 6.6f, 4, 1, SlateBlue); }
        for (float x = x0 + 9; x < x1 - 6; x += 13) { c.FillCircle(V(x, gy - wall + 8), 2.3f, Pale); c.FillCircle(V(x, gy - wall + 8), 1.6f, lit ? Lamp : new Rgba(58, 84, 112, 245)); }
        // the water gate
        float gx = fort.X - o * (fort.Level == 2 ? 6 : fort.Level == 3 ? w / 2 - 16 : 13);
        c.FillCircle(V(gx, gy - 16), 8.4f, Pale); c.FillRect(gx - 8.4f, gy - 16, 16.8f, 12, Pale);
        c.FillCircle(V(gx, gy - 16), 6.8f, new Rgba(38, 56, 78, 250)); c.FillRect(gx - 6.8f, gy - 16, 13.6f, 12, new Rgba(38, 56, 78, 250));
        for (float x = gx - 4.5f; x <= gx + 4.6f; x += 3) c.Line(V(x, gy - 21), V(x, gy - 9), new Rgba(160, 172, 184, 240), 0.8f);
        c.Line(V(gx - 6.5f, gy - 15), V(gx + 6.5f, gy - 15), new Rgba(160, 172, 184, 240), 0.8f);
        if (fort.Level >= 3)
        {
            // a bell turret at one end
            float tx = fort.Level == 3 ? x0 + (o < 0 ? 11 : w - 11) : x0 + (o < 0 ? w - 9 : 9), half = fort.Level == 3 ? 9 : 7, top = gy - (fort.Level == 3 ? h - 14 : 44);
            ShadedBox(c, tx - half, top, half * 2, gy - top - 5, White1, White2, across: true);
            ArchWindow(c, tx, top + 14, 4, 7, lit);
            c.FillRect(tx - half + 2.5f, top + 1, half * 2 - 5, 9, new Rgba(48, 66, 90, 245));
            float sw = MathF.Sin(g.Time * 1.4f) * 1.1f;
            c.FillPolygon(new[] { V(tx + sw - 2.6f, top + 8.4f), V(tx + sw * 0.6f - 1.7f, top + 3), V(tx + sw * 0.6f + 1.7f, top + 3), V(tx + sw + 2.6f, top + 8.4f) }, RoofGold);
            Gable(c, tx, top, half + 2.5f, half * 1.3f, SlateBlue);
            if (fort.Level == 3) { Pole(c, tx, top - half * 1.3f, top - half * 1.3f - 13); Flag(g, c, V(tx, top - half * 1.3f - 13), 13, 7, team, -o); }
        }
        Quay(g, c, x0 - 1, x1 + 1, gy);
        if (fort.Level == 2) Mast(g, c, fort.X + o * 14, gy - wall, 32, team, -o);
        if (fort.Level == 3) Mast(g, c, fort.X - o * 1, gy - wall, 30, team, -o);
    }

    private static void DrawHouseHarbour(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        // narrow and tall, each a different colour wash, with a balcony and window boxes
        float w = i % 2 == 0 ? 15 : 17, h = i % 3 == 0 ? 22 : i % 3 == 1 ? 19 : 24;
        var wash = (i % 4) switch { 0 => White1, 1 => new Rgba(248, 226, 170, 250), 2 => new Rgba(190, 220, 236, 250), _ => new Rgba(246, 206, 190, 250) };
        var roof = i % 2 == 0 ? SlateBlue : Terracotta;
        ShadedBox(c, x - w / 2, gy - h, w, h - 2, wash, wash.Darker(0.84f));
        c.FillRect(x - w / 2 - 1, gy - 2.4f, w + 2, 2.4f, FieldMid);
        var pane = lit ? Lamp : Glass;
        foreach (int s in new[] { -1, 1 })
        {
            float wx = x + s * w * 0.24f;
            c.FillRect(wx - 2.3f, gy - h + 3, 4.6f, 5.4f, White1); c.FillRect(wx - 1.7f, gy - h + 3.6f, 3.4f, 4.2f, pane);
            c.Line(V(wx, gy - h + 3.6f), V(wx, gy - h + 7.8f), White1, 0.5f);
            if (lit) c.Glow(V(wx, gy - h + 6), 6, new Rgba(255, 230, 150, 110));
        }
        // the balcony with flowers, in the side's colours
        float by = gy - h + 11;
        c.FillRect(x - w / 2 - 1.5f, by, w + 3, 1.4f, PaleDark);
        for (float bx = x - w / 2; bx <= x + w / 2 + 0.1f; bx += 2.5f) c.Line(V(bx, by), V(bx, by - 2.6f), White1, 0.5f);
        for (int k = 0; k < 6; k++) c.FillCircle(V(x - w / 2 + 1 + k * (w - 2) / 5f, by - 2.4f + (k & 1) * 0.7f), 1, k % 2 == 0 ? team.Lighter(0.25f) : new Rgba(96, 150, 84, 245));
        float dx = x + (i % 2 == 0 ? -2.6f : 2.6f);
        c.FillRect(dx - 2.3f, gy - 9.4f, 4.6f, 8, Rgba.Mix(SlateBlue, team, 0.5f)); c.FillCircle(V(dx + 1.3f, gy - 5.4f), 0.4f, RoofGold);
        float wx2 = x - (dx - x) * 1.6f;
        c.FillRect(wx2 - 1.7f, gy - 8.6f, 3.4f, 3.6f, pane);
        if (i % 2 == 0) Gable(c, x, gy - h, w / 2 + 2.2f, 9, roof); else LongRoof(c, x, gy - h, w / 2 + 2.2f, 6.5f, roof, 3);
        // a net drying, or a barrel
        if (i % 3 == 1) { c.FillRect(x + w / 2 + 1, gy - 5, 4, 5, Timber); c.Line(V(x + w / 2 + 1, gy - 3.4f), V(x + w / 2 + 5, gy - 3.4f), StoneDark, 0.6f); }
        else if (i % 3 == 2) for (int k = 0; k < 4; k++) { c.Line(V(x + w / 2, gy - 10 + k * 2.4f), V(x + w / 2 + 6, gy - 3 + k), new Rgba(120, 130, 120, 180), 0.4f); c.Line(V(x + w / 2 + k * 1.6f, gy - 10 + k * 2), V(x + w / 2 + k * 1.4f, gy), new Rgba(120, 130, 120, 180), 0.4f); }
    }

    private static void DrawLandmarkHarbour(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground, t = g.Time;
        int d = team == 1 ? -1 : 1;
        bool lit = g.Night > 0.4f;
        switch (i)
        {
            case 0: // lighthouse: banded in the side's colour, its lamp turning, the beam sweeping at night or when raiders come
            {
                c.FillPolygon(new[] { V(x - 15, gy), V(x - 11, gy - 5), V(x - 4, gy - 7), V(x + 7, gy - 6), V(x + 13, gy - 4), V(x + 16, gy) }, FieldMid);
                Fieldstone(c, x - 14, x + 15, gy - 5, gy, 13);
                float top = gy - 56;
                Shape(c, new[] { V(x - 8, gy - 5), V(x - 5, top), V(x + 5, top), V(x + 8, gy - 5) }, White1, White2, across: true);
                for (int k = 0; k < 3; k++)
                {
                    float y0 = gy - 14 - k * 15, y1 = y0 - 7, a0 = 8 - 3 * (gy - 5 - y0) / 51, a1 = 8 - 3 * (gy - 5 - y1) / 51;
                    c.FillPolygonGradient(new[] { V(x - a0, y0), V(x - a1, y1), V(x + a1, y1), V(x + a0, y0) }, V(x - 8, 0), color.Darker(0.7f), V(x + 2, 0), color.Lighter(0.15f));
                }
                c.FillRect(x - 2, gy - 12, 4, 7, DarkDoor); c.FillRect(x - 1, gy - 27, 2, 3.4f, lit ? Lamp : DarkDoor);
                c.FillRect(x - 7, top - 1.6f, 14, 2, SlateBlue);
                for (float rx = x - 6.5f; rx <= x + 6.6f; rx += 2.6f) c.Line(V(rx, top - 1.6f), V(rx, top - 4.4f), SlateBlue, 0.6f);
                bool alarm = g.RaidTeam >= 0 && g.RaidTeam == 1 - team;
                c.FillRect(x - 3.6f, top - 9, 7.2f, 7.5f, lit || alarm ? Lamp : Glass);
                c.Line(V(x, top - 9), V(x, top - 1.6f), SlateBlue, 0.6f);
                Gable(c, x, top - 9, 5.4f, 6, SlateBlue); c.FillCircle(V(x, top - 15.6f), 0.9f, RoofGold);
                if (lit || alarm)
                {
                    float a = MathF.Sin(t * (alarm ? 0.9f : 0.5f)); var lampAt = V(x, top - 5.5f);
                    float reach = 150 * a, spread = 7 + 11 * MathF.Abs(a);
                    c.Additive(true);
                    c.Glow(lampAt, 16, new Rgba(255, 240, 180, 190));
                    c.FillPolygonGradient(new[] { lampAt, lampAt + V(reach, 10 - spread), lampAt + V(reach, 14 + spread) }, lampAt, new Rgba(255, 240, 180, 110), lampAt + V(reach == 0 ? 1 : reach, 0), new Rgba(255, 240, 180, 0));
                    c.Additive(false);
                }
                break;
            }
            case 1: // shipwright's yard: a half-built hull on the slip, a crane and a pile of planks
            {
                Quay(g, c, x - 18, x + 18, gy, 4);
                float wy = gy - 5.6f;
                for (int k = -2; k <= 2; k++) c.Line(V(x + k * 6 - 3, wy), V(x + k * 6 - 1, wy - 4), TimberDark, 1.2f);
                Shape(c, new[] { V(x - 15, wy - 13), V(x - 10, wy - 5), V(x - 4, wy - 3), V(x + 8, wy - 3.4f), V(x + 13, wy - 8), V(x + 15, wy - 15), V(x + 11, wy - 12), V(x - 9, wy - 11.5f) }, Pale, PaleDark);
                for (int k = 0; k < 3; k++) c.Line(V(x - 12 + k, wy - 10 + k * 2.2f), V(x + 13 - k * 1.6f, wy - 10 + k * 2), PaleDark.Darker(0.7f), 0.5f);
                for (int k = 0; k < 4; k++) { float rx = x + 0 + k * 3.2f; c.Line(V(rx, wy - 11), V(rx + 0.6f, wy - 16 - k * 0.6f), Pale, 1.1f); }   // bare ribs
                Pole(c, x - 4, wy - 11, wy - 36, 1.3f);
                float sway = MathF.Sin(t * 0.8f) * 1.5f;
                c.Line(V(x + 17, gy - 4), V(x + 17, gy - 34), TimberDark, 1.8f); c.Line(V(x + 18, gy - 34), V(x + 4, gy - 31), TimberDark, 1.6f); c.Line(V(x + 17, gy - 24), V(x + 9, gy - 32), TimberDark, 1);
                c.Line(V(x + 5, gy - 31), V(x + 5 + sway, gy - 24), new Rgba(90, 80, 70, 230), 0.5f); c.FillRect(x + sway, gy - 24, 10, 1.6f, Pale);
                float hit = MathF.Sin(t * 9) > 0 ? 1 : 0; var ink = new Rgba(70, 60, 54, 240);
                c.Line(V(x - 8, wy - 12), V(x - 8, wy - 18), ink, 1.2f); c.FillCircle(V(x - 8, wy - 20), 1.9f, ink); c.Line(V(x - 8, wy - 17), V(x - 11, wy - 15 - hit * 3), ink, 1);
                Flag(g, c, V(x - 4, wy - 36), 11, 6, color, d);
                break;
            }
            case 2: // alchemist: a crooked shop, coloured bottles in the window, a green bubbling chimney
            {
                ShadedBox(c, x - 12, gy - 16, 23, 16, new Rgba(214, 204, 226, 250), new Rgba(170, 156, 190, 250));
                Shape(c, new[] { V(x - 14, gy - 16), V(x - 12, gy - 26), V(x + 13, gy - 27), V(x + 13, gy - 16) }, White1, White2);
                foreach (float lx in new[] { -13f, -5f, 4f, 12f }) c.Line(V(x + lx, gy - 16), V(x + lx + (lx < 0 ? 1 : 0), gy - 26), TimberDark, 0.9f);
                c.Line(V(x - 14, gy - 16), V(x + 13, gy - 16), TimberDark, 1.3f);
                c.FillRect(x - 10, gy - 12.5f, 10, 7, lit ? new Rgba(200, 255, 190, 250) : new Rgba(66, 82, 86, 245));
                Rgba[] potions = { new(230, 70, 90), new(80, 200, 120), new(90, 150, 240), new(240, 190, 60) };
                for (int k = 0; k < 4; k++) { float px = x - 8.6f + k * 2.4f; c.FillCircle(V(px, gy - 7), 1.05f, potions[k]); c.Line(V(px, gy - 8), V(px, gy - 9.6f), potions[k].Lighter(0.4f), 0.7f); }
                c.FillRect(x + 3, gy - 10, 5.4f, 10, new Rgba(92, 62, 110, 250));
                if (lit) c.Glow(V(x - 5, gy - 9), 14, new Rgba(140, 255, 150, 100));
                Shape(c, new[] { V(x - 16, gy - 25), V(x - 3, gy - 41), V(x + 1, gy - 38), V(x + 15, gy - 26) }, new Rgba(120, 88, 150, 250), new Rgba(72, 50, 96, 250));
                c.FillRect(x + 6, gy - 41, 4, 10, FieldMid);
                for (int k = 0; k < 4; k++) { float p = (t * 0.5f + k / 4f) % 1f; c.FillCircle(V(x + 8 + MathF.Sin(p * 7 + k) * 3, gy - 42 - p * 20), 1.2f + p * 2.2f, new Rgba(130, 220, 130, (byte)(170 * (1 - p)))); }
                // the sign: a hanging flask
                float sw = MathF.Sin(t * 1.6f) * 0.8f;
                c.Line(V(x + 12, gy - 20), V(x + 18, gy - 20), TimberDark, 0.9f); c.Line(V(x + 16, gy - 20), V(x + 16 + sw, gy - 17), TimberDark, 0.5f);
                c.FillCircle(V(x + 16 + sw, gy - 14.6f), 2.4f, new Rgba(90, 210, 130, 245)); c.FillRect(x + 15.4f + sw, gy - 18, 1.3f, 2, White1);
                break;
            }
            default: // cathedral: twin white spires and a round window
            {
                ShadedBox(c, x - 11, gy - 28, 22, 28, White1, White2);
                Gable(c, x, gy - 28, 13, 12, SlateBlue);
                foreach (int s in new[] { -1, 1 })
                {
                    ShadedBox(c, x + s * 13.5f - 3.6f, gy - 36, 7.2f, 36, White1, White2, across: true);
                    Gable(c, x + s * 13.5f, gy - 36, 5, 15, SlateBlue); c.FillCircle(V(x + s * 13.5f, gy - 51.5f), 0.9f, RoofGold);
                    ArchWindow(c, x + s * 13.5f, gy - 31, 2.8f, 7, lit); ArchWindow(c, x + s * 13.5f, gy - 16, 2.8f, 7, lit);
                }
                var rose = V(x, gy - 24);
                c.FillCircle(rose, 5.6f, Pale); c.FillCircle(rose, 4.7f, lit ? Lamp : new Rgba(70, 100, 150, 250));
                Rgba[] glass = { new(230, 80, 80, 220), new(90, 180, 240, 220), new(250, 210, 90, 220) };
                for (int k = 0; k < 6; k++) c.FillCircle(rose + Vec2.Polar(k * MathF.PI / 3, 2.8f), 1.15f, glass[k % 3]);
                c.FillCircle(rose, 1.1f, White1);
                if (lit) c.Glow(rose, 16, new Rgba(255, 220, 150, 120));
                c.FillCircle(V(x, gy - 9.6f), 4.4f, Pale); c.FillRect(x - 4.4f, gy - 9.6f, 8.8f, 9.6f, Pale);
                c.FillCircle(V(x, gy - 9.6f), 3.3f, DarkDoor); c.FillRect(x - 3.3f, gy - 9.6f, 6.6f, 9.6f, DarkDoor);
                for (int s = -1; s <= 1; s += 2) c.FillPolygon(new[] { V(x + s * 8 - 1.6f, gy - 17), V(x + s * 8 + 1.6f, gy - 17), V(x + s * 8 + 1.6f, gy - 7), V(x + s * 8, gy - 9), V(x + s * 8 - 1.6f, gy - 7) }, color.WithAlpha(0.95f));
                break;
            }
        }
    }
}
