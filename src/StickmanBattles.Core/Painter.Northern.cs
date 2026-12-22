namespace StickmanBattles.Core;

/// <summary>v6.3: the Northern Raiders: tarred timber, carved dragon gables, turf roofs, painted shields and longships.</summary>
public static partial class Painter
{
    private static readonly Rgba Tar = new(84, 58, 42, 248), TarLight = new(134, 94, 62, 248), TarDark = new(50, 34, 26, 248);
    private static readonly Rgba Shingle = new(98, 84, 74, 248), Knot = new(226, 176, 84, 248);

    /// <summary>A carved dragon's head curling up and out from the end of a beam.</summary>
    private static void DragonHead(ICanvas c, Vec2 at, int d, float k, Rgba col)
    {
        Vec2 P(float x, float y) => at + V(x * d * k, -y * k);
        void Neck(Rgba q, float w) { c.Line(P(-3, -2), P(1, 1.5f), q, w * k); c.Line(P(1, 1.5f), P(1.6f, 5), q, w * k); c.Line(P(1.6f, 5), P(4.8f, 6.4f), q, w * 0.9f * k); }
        Neck(Halo.WithAlpha(0.7f), 3.6f); Neck(col, 2.3f);
        c.Line(P(4.4f, 5.4f), P(6.6f, 5), col, 1.2f * k);
        c.Line(P(1.6f, 6), P(-0.8f, 8), Knot, 1 * k);
        c.FillCircle(P(3.6f, 6.8f), 0.55f * k, Knot);
    }

    private static void RoundShield(ICanvas c, Vec2 at, float r, Rgba team, bool other)
    {
        c.FillCircle(at, r + 0.8f, TarDark); c.FillCircle(at, r, other ? White1 : team);
        c.FillPolygon(new[] { at, at + Vec2.Polar(0.4f, r), at + Vec2.Polar(1.2f, r), at + Vec2.Polar(1.97f, r) }, other ? team : White1);
        c.FillPolygon(new[] { at, at + Vec2.Polar(3.54f, r), at + Vec2.Polar(4.34f, r), at + Vec2.Polar(5.11f, r) }, other ? team : White1);
        c.FillCircle(at, r * 0.3f, StoneLight);
    }

    /// <summary>Upright logs side by side with sharpened tops.</summary>
    private static void Logs(ICanvas c, float x0, float x1, float bottom, float high, int seed)
    {
        for (float x = x0 + 2.5f; x < x1 - 0.5f; x += 4.8f)
        {
            float sh = high - 3.5f * Grain((int)(x * 2) + seed);
            c.FillPolygon(new[] { V(x - 3.2f, bottom), V(x - 3.2f, bottom - sh + 4), V(x, bottom - sh - 1.4f), V(x + 3.2f, bottom - sh + 4), V(x + 3.2f, bottom) }, Halo.WithAlpha(0.5f));
            c.FillPolygonGradient(new[] { V(x - 2.4f, bottom), V(x - 2.4f, bottom - sh + 4), V(x, bottom - sh), V(x + 2.4f, bottom - sh + 4), V(x + 2.4f, bottom) }, V(x - 2.4f, 0), TarDark, V(x + 1, 0), TarLight);
        }
    }

    private static void RavenBanner(Game g, ICanvas c, float x, float bottom, float tall, Rgba team, int dir)
    {
        Pole(c, x, bottom, bottom - tall);
        float w = MathF.Sin(g.Time * 3.4f + x) * 1.3f, top = bottom - tall + 1;
        c.FillPolygon(new[] { V(x, top), V(x + dir * 13, top + 1 + w), V(x + dir * 9, top + 8 + w), V(x, top + 13) }, team.WithAlpha(0.96f));
        for (int k = 0; k < 4; k++) c.Line(V(x + dir * (3 + k * 3), top + 11.6f - k * 1.6f + w * 0.7f), V(x + dir * (3 + k * 3), top + 14.6f - k * 1.6f + w), Knot, 0.7f);
        var b = V(x + dir * 5, top + 5 + w * 0.5f); var ink = new Rgba(24, 22, 26, 245);
        c.FillEllipse(b, 2.2f, 1.2f, ink); c.FillCircle(b + V(dir * 2, -0.9f), 0.9f, ink);
        c.FillPolygon(new[] { b, b + V(-dir * 2.4f, -3.2f), b + V(dir * 0.8f, -0.6f) }, ink); c.Line(b + V(dir * 2.6f, -0.9f), b + V(dir * 3.7f, -0.6f), Knot, 0.6f);
    }

    private static void DrawFortNorthern(Game g, ICanvas c, Fort fort)
    {
        float gy = g.Ground, w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int o = fort.Team == 0 ? -1 : 1, seed = fort.Team * 11;
        var team = Game.TeamColors[fort.Team];
        bool lit = g.Night > 0.4f;
        if (fort.Level == 1)
        {
            Logs(c, x0, x1, gy, h, seed);
            c.Line(V(x0 + 1, gy - h * 0.55f), V(x1 - 1, gy - h * 0.55f), TarDark, 1.8f);
            for (int k = 0; k < 3; k++) RoundShield(c, V(x0 + 11 + k * (w - 22) / 2, gy - h * 0.55f), 4.4f, team, k % 2 == 1);
            RavenBanner(g, c, fort.X + o * 14, gy - 4, h + 20, team, -o);
            return;
        }
        float wall = fort.Level == 2 ? h - 4 : 26, bank = 9;
        if (fort.Level == 4)
        {
            // the jarl's hall behind the rampart: steep stacked roofs, carved gables and dragon heads at every end
            float kx = fort.X - o * 1, b = gy - 22;
            ShadedBox(c, kx - 21, b - 8, 42, 16, TarLight, Tar);
            for (float x = kx - 20; x < kx + 21; x += 4) c.Line(V(x, b - 8), V(x, b + 8), TarDark, 0.7f);
            LongRoof(c, kx, b - 7, 26, 14, Shingle, 9);
            DragonHead(c, V(kx - 25, b - 8), -1, 1, Tar); DragonHead(c, V(kx + 25, b - 8), 1, 1, Tar);
            ShadedBox(c, kx - 11, b - 28, 22, 8, TarLight, Tar);
            foreach (int s in new[] { -1, 0, 1 }) c.FillRect(kx + s * 6.5f - 1.4f, b - 26.5f, 2.8f, 4, lit ? HearthLight : DarkDoor);
            LongRoof(c, kx, b - 27, 15, 13, Shingle, 7);
            DragonHead(c, V(kx - 14.5f, b - 28), -1, 0.85f, Tar); DragonHead(c, V(kx + 14.5f, b - 28), 1, 0.85f, Tar);
            c.Line(V(kx - 6, b - 40.5f), V(kx + 6, b - 40.5f), Knot, 1);
            Shape(c, new[] { V(kx - 9, b + 6), V(kx - 9, b - 4), V(kx, b - 19), V(kx + 9, b - 4), V(kx + 9, b + 6) }, TarLight, Tar);
            c.Line(V(kx - 11, b - 1), V(kx + 2, b - 22.5f), Knot, 1.6f); c.Line(V(kx + 11, b - 1), V(kx - 2, b - 22.5f), Knot, 1.6f);
            RoundShield(c, V(kx, b - 8), 3.8f, team, false);
            if (lit) HearthGlow(c, V(kx, b - 24), 24, new Rgba(255, 140, 50, 110));
            RavenBanner(g, c, kx, b - 40, 19, team, -o);
            Smoke(g, c, kx + 9, b - 38, 2);
        }
        if (fort.Level >= 3)
        {
            // a timber watchtower on splayed legs
            float tx = x0 + (o < 0 ? 11 : w - 11), top = gy - (fort.Level == 3 ? h - 12 : 52);
            foreach (int s in new[] { -1, 1 }) { c.Line(V(tx + s * 9, gy), V(tx + s * 6, top), Halo.WithAlpha(0.7f), 3.6f); c.Line(V(tx + s * 9, gy), V(tx + s * 6, top), Tar, 2.2f); }
            for (float y = gy - 14; y > top + 8; y -= 12) { c.Line(V(tx - 8, y), V(tx + 7, y - 9), TarDark, 1.1f); c.Line(V(tx + 8, y), V(tx - 7, y - 9), TarDark, 1.1f); }
            ShadedBox(c, tx - 9, top - 1, 18, 7, TarLight, Tar);
            for (float x = tx - 7; x < tx + 9; x += 3.4f) c.Line(V(x, top - 1), V(x, top + 6), TarDark, 0.6f);
            RoundShield(c, V(tx, top + 2.4f), 3, team, true);
            c.Line(V(tx - 7, top - 1), V(tx - 7, top - 8), Tar, 1.4f); c.Line(V(tx + 7, top - 1), V(tx + 7, top - 8), Tar, 1.4f);
            Gable(c, tx, top - 7.5f, 11, 9, Shingle);
            DragonHead(c, V(tx, top - 15), -o, 0.8f, Tar);
            int look = MathF.Sin(g.Time * 0.5f + tx) > 0 ? 1 : -1; var ink = new Rgba(60, 50, 45, 245);
            c.Line(V(tx + look * 2, top - 1), V(tx + look * 2, top - 4), ink, 1.2f); c.FillCircle(V(tx + look * 2, top - 5.4f), 1.6f, ink);
            if (fort.Level == 3) RavenBanner(g, c, fort.X - o * 16, gy - wall + 4, 28, team, -o);
        }
        // a turf bank with the log wall standing on it
        Logs(c, x0 + 1, x1 - 1, gy - bank + 2, wall - bank, seed);
        c.Line(V(x0 + 2, gy - bank - (wall - bank) * 0.55f), V(x1 - 2, gy - bank - (wall - bank) * 0.55f), TarDark, 1.8f);
        if (g.AgesOn && g.LookOf(fort.Team, 0) > Age.Wood)
        {
            // from the Stone Age the bank is faced with boulders
            Shape(c, new[] { V(x0 - 3, gy), V(x0 + 2, gy - bank - 2), V(x1 - 2, gy - bank - 2), V(x1 + 3, gy) }, FieldLight, FieldDark);
            Fieldstone(c, x0 - 2, x1 + 2, gy - bank - 2, gy, seed + 4, 4);
        }
        else Shape(c, new[] { V(x0 - 3, gy), V(x0 + 3, gy - bank), V(x1 - 3, gy - bank), V(x1 + 3, gy) }, Turf, TurfDark);
        for (float x = x0 + 2; x < x1 - 2; x += 5) c.Line(V(x, gy - bank + 1), V(x + 1, gy - bank - 1.6f), Turf.Lighter(0.2f), 0.7f);
        // the gate, with a pair of dragon heads crossed over it
        float gx = fort.X - o * (fort.Level == 2 ? 0 : w / 2 - 18);
        c.FillRect(gx - 7, gy - 19, 14, 19, TarDark);
        for (float x = gx - 5; x <= gx + 5.1f; x += 3.3f) c.Line(V(x, gy - 18), V(x, gy), TarLight, 2.4f);
        c.Line(V(gx - 7, gy - 13), V(gx + 7, gy - 13), StoneDark, 1.2f); c.Line(V(gx - 7, gy - 5), V(gx + 7, gy - 5), StoneDark, 1.2f);
        c.Line(V(gx - 9, gy), V(gx - 9, gy - 21), Tar, 2.6f); c.Line(V(gx + 9, gy), V(gx + 9, gy - 21), Tar, 2.6f);
        ShadedBox(c, gx - 11, gy - 22.5f, 22, 2.6f, TarLight, Tar);
        DragonHead(c, V(gx + 9, gy - 23), 1, 0.9f, Tar); DragonHead(c, V(gx - 9, gy - 23), -1, 0.9f, Tar);
        if (fort.Level == 2) { RoundShield(c, V(x0 + 9, gy - 20), 4, team, false); RoundShield(c, V(x1 - 9, gy - 20), 4, team, true); RavenBanner(g, c, fort.X + o * 17, gy - bank, 46, team, -o); }
        else for (int k = 0; k < 2; k++) RoundShield(c, V(fort.X + o * (4 + k * 12), gy - 17), 3.6f, team, k == 1);
    }

    private static void DrawHouseNorthern(Game g, ICanvas c, float x, int i, Rgba team, bool lit, float gy)
    {
        // turf nearly down to the ground on the long side; a carved gable on the end
        float w = i % 2 == 0 ? 23 : 21;
        if (i % 2 == 0)
        {
            ShadedBox(c, x - w / 2 + 1, gy - 7, w - 2, 7, TarLight, Tar);
            for (float lx = x - w / 2 + 3; lx < x + w / 2 - 1; lx += 3) c.Line(V(lx, gy - 7), V(lx, gy), TarDark, 0.6f);
            c.FillRect(x - 6, gy - 6.6f, 4.6f, 6.6f, DarkDoor);
            c.FillRect(x + 3, gy - 5.4f, 3.6f, 2.6f, lit ? HearthLight : DarkDoor);
            if (lit) HearthGlow(c, V(x + 5, gy - 4), 8, new Rgba(255, 130, 40, 150));
            Shape(c, new[] { V(x - w / 2 - 2, gy - 4.5f), V(x - w / 2 + 2, gy - 13), V(x, gy - 16.5f), V(x + w / 2 - 2, gy - 13), V(x + w / 2 + 2, gy - 4.5f), V(x + w / 2 - 2, gy - 7), V(x - w / 2 + 2, gy - 7) }, Turf, TurfDark);
            for (int k = 0; k < 7; k++) c.Line(V(x - 9 + k * 3, gy - 14 + MathF.Abs(k - 3) * 0.7f), V(x - 8.4f + k * 3, gy - 16.6f + MathF.Abs(k - 3) * 0.7f), Turf.Lighter(0.25f), 0.7f);
            RoundShield(c, V(x - 9, gy - 3.8f), 2.4f, team, false);
            Smoke(g, c, x + 3, gy - 16, i);
            return;
        }
        Shape(c, new[] { V(x - 8, gy), V(x - 8, gy - 8), V(x, gy - 19), V(x + 8, gy - 8), V(x + 8, gy) }, TarLight, Tar);
        for (int k = -2; k <= 2; k++) c.Line(V(x + k * 3, gy), V(x + k * 3, gy - 18 + MathF.Abs(k) * 4), TarDark, 0.6f);
        c.Line(V(x - 11, gy - 4), V(x + 1, gy - 20.5f), Turf, 3.4f); c.Line(V(x + 11, gy - 4), V(x - 1, gy - 20.5f), Turf, 3.4f);
        c.Line(V(x - 10, gy - 3), V(x + 2, gy - 20.5f), Knot, 0.9f); c.Line(V(x + 10, gy - 3), V(x - 2, gy - 20.5f), Knot, 0.9f);
        DragonHead(c, V(x + 2, gy - 20.5f), 1, 0.62f, Tar); DragonHead(c, V(x - 2, gy - 20.5f), -1, 0.62f, Tar);
        c.FillRect(x - 2.6f, gy - 7.5f, 5.2f, 7.5f, Rgba.Mix(TarDark, team, 0.45f));
        c.FillCircle(V(x, gy - 11.4f), 1.6f, lit ? HearthLight : DarkDoor);
        if (lit) HearthGlow(c, V(x, gy - 11), 8, new Rgba(255, 130, 40, 150));
    }

    private static void DrawLandmarkNorthern(Game g, ICanvas c, int team, int i, Rgba color)
    {
        float x = g.LandmarkX(team, i), gy = g.Ground, t = g.Time;
        int d = team == 1 ? -1 : 1;
        bool lit = g.Night > 0.4f;
        switch (i)
        {
            case 0: // mead hall: a high carved gable, light through the door, barrels and a cheering guest
            {
                ShadedBox(c, x - 17, gy - 12, 34, 12, TarLight, Tar);
                for (float lx = x - 15; lx < x + 17; lx += 4) c.Line(V(lx, gy - 12), V(lx, gy), TarDark, 0.7f);
                LongRoof(c, x, gy - 11, 20, 15, Shingle, 6);
                DragonHead(c, V(x - 19, gy - 13), -1, 0.9f, Tar); DragonHead(c, V(x + 19, gy - 13), 1, 0.9f, Tar);
                Shape(c, new[] { V(x - 9, gy), V(x - 9, gy - 13), V(x, gy - 27), V(x + 9, gy - 13), V(x + 9, gy) }, TarLight, Tar);
                c.Line(V(x - 11, gy - 10), V(x + 2, gy - 30), Knot, 1.7f); c.Line(V(x + 11, gy - 10), V(x - 2, gy - 30), Knot, 1.7f);
                c.FillRect(x - 4, gy - 11, 8, 11, new Rgba(255, 178, 84, 240)); HearthGlow(c, V(x, gy - 5), 15, new Rgba(255, 140, 50, (byte)(150 + 30 * MathF.Sin(t * 7))));
                // a guest in the doorway lifting a horn
                var ink = new Rgba(56, 42, 36, 245); float up = MathF.Max(0, MathF.Sin(t * 1.4f)) * 3;
                c.Line(V(x, gy), V(x, gy - 6), ink, 1.5f); c.FillCircle(V(x, gy - 7.6f), 1.7f, ink); c.Line(V(x, gy - 5.4f), V(x + 2.6f, gy - 6 - up), ink, 0.9f); c.Line(V(x + 2.6f, gy - 6 - up), V(x + 4, gy - 8 - up), Knot, 1.3f);
                RoundShield(c, V(x, gy - 17.5f), 3.2f, color, false);
                foreach (float bx in new[] { 13f, 17.4f }) { ShadedBox(c, x + bx - 2, gy - 5.5f, 4, 5.5f, TimberLight, Timber); c.Line(V(x + bx - 2, gy - 4), V(x + bx + 2, gy - 4), StoneDark, 0.6f); c.Line(V(x + bx - 2, gy - 1.6f), V(x + bx + 2, gy - 1.6f), StoneDark, 0.6f); }
                break;
            }
            case 1: // rune stones: painted picture stones, tall and rounded, carved with a coiling serpent
            {
                c.FillEllipse(V(x, gy), 18, 2.4f, TurfDark);
                float pulse = 0.55f + 0.45f * MathF.Sin(t * 1.9f + x);
                (float X, float H, float W)[] stones = { (-12, 20, 9), (12, 18, 8), (0, 31, 12) };
                foreach (var (sx, sh, sw) in stones)
                {
                    float bx = x + sx;
                    Shape(c, new[] { V(bx - sw * 0.42f, gy), V(bx - sw * 0.5f, gy - sh * 0.72f), V(bx - sw * 0.3f, gy - sh * 0.94f), V(bx, gy - sh), V(bx + sw * 0.3f, gy - sh * 0.94f), V(bx + sw * 0.5f, gy - sh * 0.72f), V(bx + sw * 0.42f, gy) }, StoneLight, StoneDark, across: true);
                    var red = new Rgba(190, 60, 44, 235);
                    Vec2 last = default;
                    for (int k = 0; k <= 14; k++)
                    {
                        float a = k / 14f; var p = V(bx + MathF.Sin(a * 11) * sw * 0.27f, gy - sh * (0.12f + a * 0.72f));
                        if (k > 0) c.Line(last, p, red, 1.1f);
                        last = p;
                    }
                    c.FillCircle(last, 1.2f, red);
                    if (sh > 30)
                    {
                        HearthGlow(c, V(bx, gy - sh * 0.5f), 15, new Rgba(120, 255, 190, (byte)(80 * pulse)));
                        for (int k = 0; k < 4; k++) { float ry = gy - 6 - k * 5.4f; foreach (int s in new[] { -1, 1 }) { var a = V(bx + s * 4.6f, ry); var q = new Rgba(150, 255, 210, (byte)(90 + 150 * pulse)); c.Line(a, a + V(0, -3), q, 0.7f); c.Line(a + V(0, -3), a + V(-s * 1.2f, -1.8f), q, 0.6f); } }
                    }
                }
                break;
            }
            case 2: // smokehouse: racks of fish outside a slatted hut leaking smoke
            {
                ShadedBox(c, x - 15, gy - 17, 17, 17, TarLight, Tar);
                for (float y = gy - 15; y < gy; y += 2.6f) c.Line(V(x - 15, y), V(x + 2, y), TarDark, 0.7f);
                c.FillRect(x - 9, gy - 9, 5.4f, 9, DarkDoor); HearthGlow(c, V(x - 6.4f, gy - 2), 8, new Rgba(255, 110, 40, 150));
                Gable(c, x - 6.5f, gy - 16.5f, 11.5f, 11, Shingle);
                for (int k = 0; k < 6; k++) { float p = (t * 0.28f + k / 6f) % 1f; c.FillCircle(V(x - 12 + (k * 5) % 13 + p * 5, gy - 17 - p * 28), 1.4f + p * 4, new Rgba(196, 196, 200, (byte)(130 * (1 - p)))); }
                c.Line(V(x + 6, gy), V(x + 7, gy - 15), Timber, 1.3f); c.Line(V(x + 18, gy), V(x + 17, gy - 15), Timber, 1.3f);
                for (int r = 0; r < 2; r++)
                {
                    float y = gy - 14 + r * 6.5f; c.Line(V(x + 5, y), V(x + 19, y), TimberDark, 0.9f);
                    for (int k = 0; k < 4; k++)
                    {
                        float fx = x + 7.6f + k * 3, sw = MathF.Sin(t * 1.3f + k + r) * 0.3f; var fish = k % 2 == 0 ? new Rgba(206, 140, 84, 250) : new Rgba(170, 176, 184, 250);
                        c.FillEllipse(V(fx + sw, y + 2.8f), 0.95f, 2.2f, fish); c.FillPolygon(new[] { V(fx + sw, y + 4.6f), V(fx + sw - 1, y + 6), V(fx + sw + 1, y + 6) }, fish);
                    }
                }
                break;
            }
            default: // longship dock: a boathouse open to the water with a dragon ship nosing out
            {
                c.FillRect(x - 18, gy - 3.4f, 37, 3.4f, new Rgba(48, 88, 120, 225));
                for (float wx = x - 17; wx < x + 17; wx += 5) c.Line(V(wx, gy - 2.6f + MathF.Sin(t * 2 + wx) * 0.6f), V(wx + 3, gy - 2.6f - MathF.Sin(t * 2 + wx) * 0.6f), new Rgba(190, 220, 236, 220), 0.7f);
                float bob = MathF.Sin(t * 1.5f) * 0.6f;
                foreach (float px in new[] { -17f, -6f, 5f }) c.Line(V(x + px, gy), V(x + px, gy - 22), Tar, 2);
                DrawLongship(g, c, V(x + 3 * d, gy - 2 + bob), d, 0, 0.72f, 1, color, sail: false, crew: 0);
                LongRoof(c, x - 6, gy - 20, 15, 10, Turf, 4);
                DragonHead(c, V(x - 20, gy - 21), -1, 0.8f, Tar); DragonHead(c, V(x + 8, gy - 21), 1, 0.8f, Tar);
                RavenBanner(g, c, x + 16, gy - 2, 32, color, -1);
                break;
            }
        }
    }

    /// <summary>A longship from the side: clinker hull, a row of shields, oars that pull, and a striped sail.</summary>
    private static void DrawLongship(Game g, ICanvas c, Vec2 at, int d, float phase, float k, float alpha, Rgba team, bool sail, int crew)
    {
        Vec2 P(float x, float y) => at + V(x * d * k, -y * k);
        Rgba A(Rgba q) => q.WithAlpha(alpha);
        if (sail)
        {
            c.Line(P(0, 4), P(0, 44), A(TarDark), 1.8f * k); c.Line(P(-15, 41), P(15, 41), A(TarDark), 1.5f * k);
            float bl = 4 + MathF.Sin(g.Time * 2) * 1.2f;
            for (int s = 0; s < 6; s++)
            {
                float a0 = -14 + s * 4.67f, a1 = a0 + 4.67f, u0 = bl * (1 - a0 * a0 / 220), u1 = bl * (1 - a1 * a1 / 220);
                c.FillPolygonGradient(new[] { P(a0, 40), P(a1, 40), P(a1 + u1, 28), P(a1, 16), P(a0, 16), P(a0 + u0, 28) }, P(0, 40), A(s % 2 == 0 ? team : White1), P(0, 16), A((s % 2 == 0 ? team : White2).Darker(0.8f)));
            }
        }
        for (int m = 0; m < crew; m++) { var q = P(-14 + m * 7, 10); c.Line(q, q + V(MathF.Sin(phase * 0.12f) * d * k, -5 * k), A(new Rgba(66, 52, 44)), 1.6f * k); c.FillCircle(q + V(MathF.Sin(phase * 0.12f) * 1.4f * d * k, -7 * k), 1.9f * k, A(new Rgba(66, 52, 44))); }
        var hull = new[] { P(-27, 17), P(-23, 8), P(-15, 3), P(-4, 0.5f), P(8, 0.5f), P(18, 3), P(25, 9), P(28, 18), P(23.5f, 11.5f), P(14, 8), P(-13, 8), P(-22, 11.5f) };
        Shape(c, hull, A(TarLight), A(TarDark));
        c.Line(P(-18, 5.4f), P(20, 5.4f), A(TarDark), 0.6f * k); c.Line(P(-12, 2.8f), P(14, 2.8f), A(TarDark), 0.6f * k);
        for (int s = 0; s < 6; s++) if (alpha > 0.5f) RoundShield(c, P(-13 + s * 5.2f, 8), 2.5f * k, team, s % 2 == 1);
        DragonHead(c, P(28, 18), d, 1.2f * k, A(Tar));
        c.Line(P(-27, 17), P(-29, 21), A(Tar), 2 * k); c.Line(P(-29, 21), P(-26.4f, 23), A(Tar), 1.4f * k);
        if (phase > 0) for (int s = 0; s < 5; s++) { float sw = MathF.Sin(phase * 0.12f + s * 0.12f) * 4.5f; c.Line(P(-11 + s * 5.4f, 6), P(-13 + s * 5.4f + sw, -2.4f), A(Pale), 0.9f * k); }
        // foam at the waterline
        for (int s = 0; s < 9; s++) { float fx = -24 + s * 6 + (phase * 0.5f % 6); c.Line(P(fx, -1 + MathF.Sin(g.Time * 4 + s)), P(fx + 4, -1 - MathF.Sin(g.Time * 4 + s)), new Rgba(210, 236, 248, 220).WithAlpha(alpha), 1.3f * k); }
    }
}
