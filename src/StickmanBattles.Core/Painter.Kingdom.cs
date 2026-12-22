namespace StickmanBattles.Core;

/// <summary>v5.2: the landmarks a winning kingdom builds past its cottages.</summary>
public static partial class Painter
{
    private static void DrawLandmark(Game g, ICanvas c, int team, int i, Rgba color)
    {
        switch (g.CultureOf(team))
        {
            case Game.Japanese: DrawLandmarkJapanese(g, c, team, i, color); return;
            case Game.Highland: DrawLandmarkHighland(g, c, team, i, color); return;
            case Game.Harbour: DrawLandmarkHarbour(g, c, team, i, color); return;
            case Game.Northern: DrawLandmarkNorthern(g, c, team, i, color); return;
            case Game.Desert: DrawLandmarkDesert(g, c, team, i, color); return;
        }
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
            case 0: // forge: stone, open front, anvil and a glowing hearth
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
            case 1: // stables: a long low barn, half doors, a horse looking out, hay
            {
                Box(x - 17, gy - 15, 34, 15, wood);
                for (int k = -3; k <= 3; k++) c.Line(new Vec2(x + k * 5, gy - 15), new Vec2(x + k * 5, gy), woodDark, 0.6f);
                Roof(x - 20, x + 20, gy - 15, 9, roof);
                foreach (int s2 in new[] { -1, 1 })
                {
                    float dx = x + s2 * 8;
                    c.FillRect(dx - 3.5f, gy - 11, 7, 11, new Rgba(40, 28, 20, 245));
                    c.FillRect(dx - 3.5f, gy - 5.5f, 7, 5.5f, woodDark);
                    c.Line(new Vec2(dx - 3.5f, gy - 5.5f), new Vec2(dx + 3.5f, gy), wood, 0.7f);
                }
                // a horse puts its head out of the left stall now and then
                float nod = MathF.Sin(g.Time * 0.9f + x) ;
                if (nod > -0.3f)
                {
                    var neck = new Vec2(x - 8, gy - 6);
                    var head2 = neck + new Vec2(-3 - nod, -4);
                    c.Line(neck, head2, new Rgba(120, 76, 44, 250), 3);
                    c.FillEllipse(head2 + new Vec2(-1.5f, 0.8f), 2.8f, 1.7f, new Rgba(120, 76, 44, 250));
                    c.Line(head2 + new Vec2(0.5f, -1.5f), head2 + new Vec2(1, -3.2f), new Rgba(90, 56, 30, 250), 0.9f);
                }
                // hay bale and a weathervane
                c.FillRect(x + 13, gy - 5, 8, 5, new Rgba(220, 190, 100, 245));
                c.Line(new Vec2(x + 13, gy - 2.5f), new Vec2(x + 21, gy - 2.5f), new Rgba(180, 150, 70, 245), 0.6f);
                c.Line(new Vec2(x, gy - 24), new Vec2(x, gy - 31), woodDark, 0.9f);
                float vane = MathF.Sin(g.Time * 0.6f) * 3;
                c.Line(new Vec2(x - 3 + vane * 0.2f, gy - 30), new Vec2(x + 3 + vane * 0.2f, gy - 30), new Rgba(60, 60, 64, 245), 1.1f);
                break;
            }
            case 2: // great hall: a long timber hall with banners in the kingdom's colours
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
                // the war horn hanging by the door
                c.Line(new Vec2(x + 7, gy - 15), new Vec2(x + 11, gy - 13), new Rgba(230, 215, 180, 250), 2);
                c.FillCircle(new Vec2(x + 11.5f, gy - 13), 1.5f, new Rgba(230, 215, 180, 250));
                break;
            }
            default: // siege workshop: an open shed with a catapult half built and logs stacked outside
            {
                foreach (int px in new[] { -15, -5, 5, 15 }) c.Line(new Vec2(x + px, gy), new Vec2(x + px, gy - 18), woodDark, 1.6f);
                Roof(x - 19, x + 19, gy - 18, 8, roof);
                // the half-built catapult inside
                c.FillRect(x - 11, gy - 6, 20, 3, wood);
                c.Line(new Vec2(x - 3, gy - 6), new Vec2(x + 1, gy - 15), wood, 1.6f);
                c.Line(new Vec2(x + 5, gy - 6), new Vec2(x + 1, gy - 15), wood, 1.6f);
                c.Line(new Vec2(x + 1, gy - 13), new Vec2(x - 10, gy - 16), woodDark, 1.3f);
                c.Circle(new Vec2(x - 8, gy - 3), 3, woodDark, 1);
                c.Circle(new Vec2(x + 6, gy - 3), 3, woodDark, 1);
                // log pile
                for (int k = 0; k < 3; k++) c.FillCircle(new Vec2(x + 19 + k * 3.2f, gy - 2), 1.8f, new Rgba(150, 105, 62, 245));
                for (int k = 0; k < 2; k++) c.FillCircle(new Vec2(x + 20.6f + k * 3.2f, gy - 5), 1.8f, new Rgba(150, 105, 62, 245));
                Flag(new Vec2(x, gy - 38), 10);
                break;
            }
        }
    }

    private static void DrawLandmarkJapanese(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground;
        bool lit = g.Night > 0.4f;
        var wood = new Rgba(140, 95, 55, 240); var woodDark = new Rgba(80, 54, 34, 245);
        switch (i)
        {
            case 0: // swordsmith: a workshop with a glowing forge and blades on a rack
            {
                JTier(g, c, x - 2, gy, 13, 17);
                c.FillRect(x - 12, gy - 11, 12, 11, new Rgba(36, 28, 24, 245));
                float glow = 0.6f + 0.4f * MathF.Sin(g.Time * 9 + x);
                c.Additive(true);
                c.Glow(new Vec2(x - 6, gy - 4), 10, new Rgba(255, 140, 50, (byte)(200 * glow)));
                c.Additive(false);
                c.FillCircle(new Vec2(x - 6, gy - 3.5f), 2.6f, new Rgba(255, 170, 60, (byte)(230 * glow)));
                JRoof(c, x - 2, gy - 17, 16, 6, Tile);
                // smoke vent
                for (int k = 0; k < 3; k++)
                {
                    float t = (g.Time * 0.5f + k / 3f) % 1f;
                    c.FillCircle(new Vec2(x - 2 + t * 5, gy - 24 - t * 22), 1.8f + t * 3.5f, new Rgba(96, 94, 96, (byte)(140 * (1 - t))));
                }
                // the blade rack
                c.FillRect(x + 13, gy - 9, 1.4f, 9, woodDark);
                c.FillRect(x + 20, gy - 9, 1.4f, 9, woodDark);
                for (int k = 0; k < 2; k++)
                {
                    float by = gy - 8 + k * 3.5f;
                    c.Line(new Vec2(x + 12, by + 0.8f), new Vec2(x + 16, by), new Rgba(40, 30, 30, 250), 1.2f);
                    c.Line(new Vec2(x + 16, by), new Vec2(x + 23, by - 0.9f), new Rgba(215, 220, 228, 250), 0.9f);
                }
                if ((g.Time * 1.3f + x) % 2 < 0.25f) for (int k = 0; k < 3; k++) c.FillCircle(new Vec2(x - 3 + k * 2, gy - 6 - k * 2), 0.8f, new Rgba(255, 220, 120, 230));
                break;
            }
            case 1: // dojo: a wide hall on a raised floor, shoji screens, a name board by the door
            {
                c.FillRect(x - 17, gy - 3, 34, 3, woodDark);
                for (int k = -2; k <= 2; k++) c.Line(new Vec2(x + k * 8, gy), new Vec2(x + k * 8, gy - 3), woodDark, 1.2f);
                ShadedBox(c, x - 15, gy - 17, 30, 14, new Rgba(150, 104, 64, 245), new Rgba(112, 76, 46, 245));
                // shoji: pale panels with a fine grid
                var shoji = lit ? new Rgba(255, 220, 150, 250) : new Rgba(238, 232, 214, 250);
                c.FillRect(x - 11, gy - 14, 22, 9, shoji);
                for (float gx2 = x - 11; gx2 <= x + 11.1f; gx2 += 3.66f) c.Line(new Vec2(gx2, gy - 14), new Vec2(gx2, gy - 5), woodDark, 0.5f);
                c.Line(new Vec2(x - 11, gy - 9.5f), new Vec2(x + 11, gy - 9.5f), woodDark, 0.5f);
                if (lit) c.Glow(new Vec2(x, gy - 10), 16, new Rgba(255, 190, 100, 110));
                // two sparring shadows on the screens
                float spar = MathF.Sin(g.Time * 3 + x);
                var sh = new Rgba(80, 60, 44, 150);
                c.Line(new Vec2(x - 4 + spar, gy - 6), new Vec2(x - 4 + spar, gy - 11), sh, 1.2f);
                c.FillCircle(new Vec2(x - 4 + spar, gy - 12.3f), 1.3f, sh);
                c.Line(new Vec2(x - 4 + spar, gy - 10), new Vec2(x - 1 + spar * 2, gy - 12.5f), sh, 0.7f);
                c.Line(new Vec2(x + 4 - spar, gy - 6), new Vec2(x + 4 - spar, gy - 11), sh, 1.2f);
                c.FillCircle(new Vec2(x + 4 - spar, gy - 12.3f), 1.3f, sh);
                c.Line(new Vec2(x + 4 - spar, gy - 10), new Vec2(x + 1 - spar * 2, gy - 12.5f), sh, 0.7f);
                JRoof(c, x, gy - 17, 19, 9, Tile);
                // gable with the team's crest
                c.FillPolygon(new[] { new Vec2(x - 5, gy - 19), new Vec2(x, gy - 25), new Vec2(x + 5, gy - 19) }, Plaster);
                Mon(c, new Vec2(x, gy - 21.3f), 1.5f, color);
                // name board
                c.FillRect(x + 17, gy - 15, 3.5f, 12, new Rgba(214, 184, 130, 250));
                for (int k = 0; k < 3; k++) c.Line(new Vec2(x + 18, gy - 13 + k * 3.5f), new Vec2(x + 19.6f, gy - 12 + k * 3.5f), new Rgba(40, 30, 26, 250), 0.7f);
                break;
            }
            case 2: // shrine: a vermilion torii in front of a small shrine, a stone lantern
            {
                float sx = x + 6;
                c.FillRect(sx - 9, gy - 3, 18, 3, StoneMid);
                ShadedBox(c, sx - 7, gy - 14, 14, 11, new Rgba(170, 120, 70, 245), new Rgba(120, 82, 48, 245));
                c.FillRect(sx - 3, gy - 12, 6, 8, new Rgba(50, 36, 28, 245));
                JRoof(c, sx, gy - 14, 10, 7, new Rgba(96, 82, 62, 245));
                // crossed chigi at the ridge ends, and the rope
                c.Line(new Vec2(sx - 4.5f, gy - 21), new Vec2(sx - 1.5f, gy - 25), woodDark, 0.9f);
                c.Line(new Vec2(sx + 4.5f, gy - 21), new Vec2(sx + 1.5f, gy - 25), woodDark, 0.9f);
                c.Line(new Vec2(sx - 5, gy - 12.5f), new Vec2(sx + 5, gy - 12.5f), new Rgba(230, 210, 150, 250), 1.2f);
                for (int k = -1; k <= 1; k++) c.Line(new Vec2(sx + k * 3, gy - 12.5f), new Vec2(sx + k * 3, gy - 10), Plaster, 0.8f);
                // the torii
                float tx = x - 11;
                foreach (int s2 in new[] { -1, 1 }) { c.Line(new Vec2(tx + s2 * 5, gy), new Vec2(tx + s2 * 4.5f, gy - 20), Halo.WithAlpha(0.8f), 3); c.Line(new Vec2(tx + s2 * 5, gy), new Vec2(tx + s2 * 4.5f, gy - 20), Vermilion, 1.8f); }
                c.FillRect(tx - 6.5f, gy - 16, 13, 1.6f, Vermilion);
                c.FillPolygon(new[] { new Vec2(tx - 9, gy - 21.5f), new Vec2(tx + 9, gy - 21.5f), new Vec2(tx + 7.5f, gy - 19.5f), new Vec2(tx - 7.5f, gy - 19.5f) }, Vermilion);
                c.FillPolygon(new[] { new Vec2(tx - 9.5f, gy - 23.5f), new Vec2(tx, gy - 22.8f), new Vec2(tx + 9.5f, gy - 23.5f), new Vec2(tx + 9, gy - 21.5f), new Vec2(tx - 9, gy - 21.5f) }, new Rgba(36, 30, 30, 250));
                // stone lantern
                float lx = x + 18;
                c.FillRect(lx - 1, gy - 7, 2, 7, StoneMid);
                c.FillRect(lx - 2.5f, gy - 10, 5, 3, StoneLight);
                c.FillPolygon(new[] { new Vec2(lx - 3.5f, gy - 10), new Vec2(lx, gy - 13), new Vec2(lx + 3.5f, gy - 10) }, StoneMid);
                c.FillRect(lx - 1, gy - 9.5f, 2, 2, lit ? new Rgba(255, 200, 110, 250) : new Rgba(60, 56, 54, 240));
                if (lit) c.Glow(new Vec2(lx, gy - 8.5f), 6, new Rgba(255, 180, 90, 140));
                break;
            }
            default: // fire watchtower: a tall ladder tower with a lookout, a little roof and a bell
            {
                c.Line(new Vec2(x - 6, gy), new Vec2(x - 4, gy - 44), Halo.WithAlpha(0.7f), 3.2f);
                c.Line(new Vec2(x + 6, gy), new Vec2(x + 4, gy - 44), Halo.WithAlpha(0.7f), 3.2f);
                c.Line(new Vec2(x - 6, gy), new Vec2(x - 4, gy - 44), woodDark, 1.8f);
                c.Line(new Vec2(x + 6, gy), new Vec2(x + 4, gy - 44), woodDark, 1.8f);
                for (float y = gy - 5; y > gy - 42; y -= 5) { float t = (gy - y) / 44; c.Line(new Vec2(x - 6 + 2 * t, y), new Vec2(x + 6 - 2 * t, y), wood, 0.9f); }
                c.FillRect(x - 7, gy - 46, 14, 2.4f, woodDark);
                c.Line(new Vec2(x - 6, gy - 46), new Vec2(x - 6, gy - 54), woodDark, 1);
                c.Line(new Vec2(x + 6, gy - 46), new Vec2(x + 6, gy - 54), woodDark, 1);
                JRoof(c, x, gy - 54, 8, 5, Tile);
                // the alarm bell swings hard when there's a fire or a raid
                bool alarm = g.Fires.Any(f => f.Team == team && f.Out <= 0) || g.RaidTeam == 1 - team;
                float swing = MathF.Sin(g.Time * (alarm ? 12 : 1.5f)) * (alarm ? 3 : 0.6f);
                c.Line(new Vec2(x, gy - 53), new Vec2(x + swing, gy - 50.5f), woodDark, 0.6f);
                c.FillPolygon(new[] { new Vec2(x + swing - 2, gy - 47.5f), new Vec2(x + swing - 1.4f, gy - 51), new Vec2(x + swing + 1.4f, gy - 51), new Vec2(x + swing + 2, gy - 47.5f) }, new Rgba(176, 140, 64, 250));
                // the lookout
                int look = MathF.Sin(g.Time * 0.5f + x) > 0 ? 1 : -1;
                var hd = new Vec2(x + look * 3.5f, gy - 50);
                c.Line(hd + new Vec2(0, 1.5f), hd + new Vec2(0, 4), new Rgba(60, 50, 45, 240), 1.1f);
                c.FillCircle(hd, 1.6f, new Rgba(60, 50, 45, 240));
                break;
            }
        }
    }
}
