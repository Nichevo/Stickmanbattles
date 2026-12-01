namespace StickmanBattles.Core;

/// <summary>Legends: costumes and the odd body (hydra, smog, mole mound, frogs, stone).</summary>
public static partial class Painter
{
    private static readonly Rgba Bronze = new(200, 140, 60);

    private static void DrawLegendBehind(Game g, ICanvas c, Fighter f, Skeleton s, Vec2 up, Vec2 fwd, float k, float alpha)
    {
        switch (f.Legend!.Key)
        {
            case "voltwing":
            {
                float flap = MathF.Sin(g.Time * 7 + f.X * 0.01f) * 0.25f;
                var root = s.Neck + (s.Hip - s.Neck) * 0.25f - fwd * 2 * k;
                foreach (float sgn in new[] { 1f, 0.75f })
                {
                    var tip = root - fwd * 30 * k * sgn + up * (16 + flap * 20) * k;
                    var low = root - fwd * 20 * k * sgn - up * 6 * k;
                    var wing = new[] { root, tip, root - fwd * 24 * k * sgn + up * 4 * k, low };
                    if (c.Rich) { c.Additive(true); c.Glow(Vec2.Lerp(root, tip, 0.5f), 22 * k, new Rgba(255, 220, 80, (byte)(70 * alpha))); c.Additive(false); }
                    c.FillPolygon(wing, new Rgba(255, 225, 90, (byte)(150 * alpha)));
                    c.Line(root, tip, new Rgba(255, 250, 200, (byte)(220 * alpha)), 1.2f * k);
                }
                break;
            }
            case "smog":
            {
                for (int i = 0; i < 9; i++)
                {
                    float t = g.Time * 0.8f + i * 1.7f;
                    var p = Vec2.Lerp(s.Neck, s.Hip, (i % 5) / 4f) + new Vec2(MathF.Sin(t) * 9, MathF.Cos(t * 1.3f) * 6) * k;
                    c.FillCircle(p, (9 + (i % 3) * 2) * k, new Rgba(95, 105, 85, (byte)(110 * alpha)));
                }
                break;
            }
            case "mummy":
            {
                // nemes headdress hanging behind the head
                var h = s.Head;
                c.FillPolygon(new[] { h + up * 6 * k - fwd * 6 * k, h + up * 6 * k + fwd * 5 * k, h - up * 14 * k - fwd * 2 * k, h - up * 14 * k - fwd * 11 * k },
                    new Rgba(230, 190, 60, (byte)(255 * alpha)));
                for (int i = 0; i < 4; i++)
                    c.Line(h + up * (3 - i * 4) * k - fwd * 7 * k, h + up * (3 - i * 4) * k + fwd * 3 * k, new Rgba(40, 70, 160, (byte)(230 * alpha)), 1.2f * k);
                break;
            }
            case "zipstreak":
                for (int i = 1; i <= 3; i++)
                    c.Line(s.Neck - fwd * (8 + i * 9) * k + up * (i - 2) * 6 * k, s.Neck - fwd * (20 + i * 14) * k + up * (i - 2) * 6 * k, new Rgba(255, 220, 220, (byte)(160 * alpha)), 1.4f * k);
                break;
        }
    }

    private static void DrawLegendFront(Game g, ICanvas c, Fighter f, Skeleton s, Vec2 up, Vec2 fwd, float k, float alpha)
    {
        var h = s.Head;
        Vec2 P(float x, float y) => h + fwd * (x * k) + up * (y * k);
        Rgba A(Rgba x) => x.WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha * 0.9f);
        switch (f.Legend!.Key)
        {
            case "hoplite":
            {
                var dome = new[] { P(-8, -6), P(-8.5f, 3), P(-5, 8), P(2, 9), P(7.5f, 5), P(8.5f, 0), P(8.5f, -7), P(4.5f, -7), P(3.5f, -1), P(2, -1), P(2, -7) };
                c.FillPolygon(dome, A(Bronze));
                c.Line(P(2, -1), P(8.5f, -1), A(Bronze.Darker(0.6f)), 0.8f * k);
                // red crest sweeping front to back
                for (int i = 0; i <= 8; i++)
                {
                    float u = i / 8f;
                    var p = P(MathUtil.Lerp(5, -10, u), 9 + MathF.Sin(u * MathF.PI) * 6);
                    c.FillCircle(p, 2.3f * k, A(new Rgba(190, 40, 35)));
                }
                break;
            }
            case "strongman":
                c.FillPolygon(new[] { P(-9, -9), P(-9, 5), P(-3, 10), P(5, 9), P(8, 5), P(3, 3), P(-3, 2) }, A(new Rgba(200, 155, 70)));
                c.FillCircle(P(-3, 9.5f), 2.2f * k, A(new Rgba(170, 120, 50)));
                c.FillCircle(P(3, 9.5f), 2.2f * k, A(new Rgba(170, 120, 50)));
                c.Line(s.Neck, s.Neck + fwd * 5 * k - up * 6 * k, A(new Rgba(200, 155, 70)), 2.4f * k);
                break;
            case "swift":
                for (int i = 0; i < 7; i++)
                {
                    float ang = MathF.PI * (0.1f + i * 0.13f);
                    var p = P(MathF.Cos(ang) * 7.5f, MathF.Sin(ang) * 3.5f + 3);
                    c.FillEllipse(p, 2.4f * k, 1.2f * k, A(new Rgba(60, 150, 60)));
                }
                foreach (var foot in new[] { s.FootF, s.FootB })
                    c.FillPolygon(new[] { foot - fwd * 2 * k, foot - fwd * 9 * k + up * 6 * k, foot - fwd * 5 * k + up * 1 * k }, A(new Rgba(250, 250, 240)));
                break;
            case "jarl":
                c.Line(P(-6, -2), P(-7, -14), A(new Rgba(230, 190, 80)), 1.8f * k);
                c.Line(P(-3, -4), P(-3.5f, -13), A(new Rgba(230, 190, 80)), 1.6f * k);
                break;
            case "musketeer":
                c.FillEllipse(P(0, 5.5f), 13 * k, 2.6f * k, halo);
                c.FillEllipse(P(0, 5.5f), 12 * k, 2 * k, A(new Rgba(40, 40, 60)));
                c.FillPolygon(new[] { P(-6, 5), P(6, 5), P(5, 11), P(-5, 11) }, A(new Rgba(40, 40, 60)));
                c.Line(P(-3, 9), P(-14, 16), A(new Rgba(240, 240, 250)), 2.2f * k);   // plume
                c.Line(P(-3, 9), P(-12, 18), A(new Rgba(200, 40, 40)), 1.2f * k);
                break;
            case "gunslinger":
                c.FillEllipse(P(0, 5), 13 * k, 2.4f * k, halo);
                c.FillPolygon(new[] { P(-12, 6.5f), P(-8, 4.5f), P(8, 4.5f), P(12, 6.5f), P(10, 4), P(-10, 4) }, A(new Rgba(140, 95, 50)));
                c.FillPolygon(new[] { P(-6, 5), P(6, 5), P(5, 12), P(0, 10.5f), P(-5, 12) }, A(new Rgba(140, 95, 50)));
                c.Line(P(-6, 6.5f), P(6, 6.5f), A(new Rgba(60, 40, 25)), 1.2f * k);
                c.FillPolygon(new[] { s.Neck + fwd * 3 * k, s.Neck - fwd * 3 * k, s.Neck + fwd * 1 * k - up * 5 * k }, A(new Rgba(190, 40, 40)));
                break;
            case "pirate":
                c.Line(P(1, 3), P(7.5f, -1), A(new Rgba(20, 20, 20)), 0.8f * k);
                c.FillCircle(P(4, 1.2f), 1.8f * k, A(new Rgba(20, 20, 20)));
                c.FillPolygon(new[] { P(1, -2), P(7.5f, -3), P(5, -10), P(0, -8) }, A(new Rgba(30, 25, 25)));   // beard
                break;
            case "mummy":
            {
                var wrap = new Rgba(235, 225, 195, (byte)(220 * alpha));
                for (int i = 0; i < Skeleton.Bones.Length; i++)
                {
                    var (a, b) = Skeleton.Bones[i];
                    for (float u = 0.2f; u < 1; u += 0.3f)
                    {
                        var m = Vec2.Lerp(s[a], s[b], u);
                        var dirb = (s[b] - s[a]).Normalized;
                        var n = new Vec2(-dirb.Y, dirb.X);
                        c.Line(m + n * 2.6f * k - dirb * 1.2f * k, m - n * 2.6f * k + dirb * 1.2f * k, wrap, 1 * k);
                    }
                }
                c.Line(P(-7, 2), P(7, 0), wrap, 1.4f * k);
                c.Line(P(-7, -2), P(7, -3), wrap, 1.4f * k);
                c.FillCircle(P(3.5f, 1), 1.2f * k, A(new Rgba(80, 220, 120)));
                break;
            }
            case "highwayman":
                c.Line(P(-1, 1.4f), P(8, 1.4f), A(new Rgba(20, 20, 25)), 2.6f * k);
                c.FillPolygon(new[] { P(-11, 5), P(0, 13), P(11, 5), P(0, 7) }, A(new Rgba(35, 30, 35)));
                c.Line(P(-11, 5), P(11, 5), A(new Rgba(200, 170, 80)), 0.8f * k);
                break;
            case "cyclops":
                c.FillCircle(P(2.5f, 1.5f), 4.2f * k, A(new Rgba(250, 250, 240)));
                c.FillCircle(P(4, 1.5f), 2 * k, A(new Rgba(60, 120, 60)));
                c.FillCircle(P(4.5f, 1.5f), 1 * k, A(new Rgba(15, 15, 15)));
                c.Line(P(-1, 6.5f), P(6, 6), A(new Rgba(80, 60, 40)), 1.4f * k);   // brow
                c.Line(P(-4, 7), P(-1, 12), A(new Rgba(230, 220, 190)), 1.8f * k); // little horn
                c.FillPolygon(new[] { s.Hip + new Vec2(-7, -2) * k, s.Hip + new Vec2(7, -2) * k, s.Hip + new Vec2(5, 8) * k, s.Hip + new Vec2(-5, 8) * k }, A(new Rgba(120, 85, 50)));
                break;
            case "minotaur":
            {
                var bull = new Rgba(100, 62, 38);
                c.FillPolygon(new[] { P(-6, 5), P(4, 6), P(13, 1), P(13, -5), P(5, -6), P(-5, -4) }, A(bull));
                c.FillEllipse(P(11.5f, -2), 3 * k, 3.4f * k, A(new Rgba(150, 100, 80)));
                c.FillCircle(P(12, -4.6f), 1.6f * k, A(Gold));
                c.FillCircle(P(4, 2.4f), 1.2f * k, A(new Rgba(200, 40, 30)));
                var horn = A(new Rgba(240, 230, 205));
                c.FillPolygon(new[] { P(-1, 5), P(2, 6), P(3, 14), P(-4, 13) }, horn);
                c.FillPolygon(new[] { P(-3, 5), P(-6, 4), P(-11, 11), P(-7, 9) }, horn);
                break;
            }
            case "gorgon":
            {
                for (int i = 0; i < 7; i++)
                {
                    float baseAng = MathF.PI * (0.05f + i * 0.15f);
                    var start = P(MathF.Cos(baseAng) * 6, MathF.Sin(baseAng) * 6);
                    var pt = start;
                    float a0 = baseAng + MathF.PI * 0.0f;
                    for (int j = 1; j <= 4; j++)
                    {
                        float wig = MathF.Sin(g.Time * 6 + i + j) * 0.6f;
                        var nxt = pt + (fwd * MathF.Cos(a0 + wig) + up * MathF.Sin(a0 + wig)) * 3.2f * k;
                        c.Line(pt, nxt, A(new Rgba(70, 150, 60)), (2.2f - j * 0.3f) * k);
                        pt = nxt;
                    }
                    c.FillCircle(pt, 1.4f * k, A(new Rgba(60, 130, 50)));
                }
                bool gazing = f.LegendTimer2 > 0;
                var eye = gazing ? new Rgba(255, 240, 90) : new Rgba(230, 200, 60);
                if (gazing && c.Rich) { c.Additive(true); c.Glow(P(4, 1), 14 * k, new Rgba(255, 230, 80, (byte)(180 * alpha))); c.Additive(false); }
                c.FillCircle(P(4, 1), 1.5f * k, A(eye));
                break;
            }
            case "voltwing":
                c.Line(P(0, 1.5f), P(8, 1.5f), A(new Rgba(30, 50, 120)), 3 * k);
                c.Line(P(2, 1.5f), P(7.5f, 1.5f), A(new Rgba(150, 230, 255)), 1.2f * k);
                c.FillPolygon(new[] { s.Neck + fwd * 1 * k, Vec2.Lerp(s.Neck, s.Hip, 0.35f) + fwd * 4 * k, Vec2.Lerp(s.Neck, s.Hip, 0.3f), Vec2.Lerp(s.Neck, s.Hip, 0.55f) + fwd * 2 * k }, A(new Rgba(40, 60, 140)));
                break;
            case "bulwark":
                c.FillPolygon(new[] { P(-8, -3), P(-8, 4), P(-3, 9), P(4, 9), P(8.5f, 4), P(8.5f, -1), P(2, -1), P(2, -6), P(-4, -6) }, A(new Rgba(70, 90, 110)));
                c.Line(P(-5, 8), P(-5, 13), A(new Rgba(90, 220, 230)), 2 * k);
                c.Line(P(2, 1.5f), P(8.5f, 1.5f), A(new Rgba(90, 220, 230)), 1.4f * k);
                foreach (var sh in new[] { s.Shoulder })
                {
                    c.FillCircle(sh, 4.6f * k, halo);
                    c.FillCircle(sh, 3.8f * k, A(new Rgba(70, 90, 110)));
                }
                break;
            case "zipstreak":
                c.Line(P(0, 1.6f), P(8.2f, 1.6f), A(new Rgba(250, 250, 250)), 2.6f * k);
                c.FillCircle(P(5.5f, 1.6f), 1.1f * k, A(new Rgba(60, 60, 70)));
                c.FillPolygon(new[] { Vec2.Lerp(s.Neck, s.Hip, 0.2f) + fwd * 1 * k, Vec2.Lerp(s.Neck, s.Hip, 0.45f) - fwd * 2 * k, Vec2.Lerp(s.Neck, s.Hip, 0.5f) + fwd * 2 * k, Vec2.Lerp(s.Neck, s.Hip, 0.75f) }, A(new Rgba(255, 230, 60)));
                break;
            case "hexwick":
                c.FillCircle(P(4.5f, 1.5f), 2 * k, new Rgba(220, 240, 255, (byte)(150 * alpha)));
                c.Line(P(4.5f, -0.5f), P(4, -5), A(new Rgba(200, 180, 60)), 0.6f * k);
                c.Line(P(4, -2.5f), P(9, -1.5f), A(new Rgba(60, 40, 30)), 1.4f * k);
                c.Line(P(4, -2.5f), P(-0.5f, -1.5f), A(new Rgba(60, 40, 30)), 1.4f * k);
                if (((int)(g.Time * 4) & 1) == 0) c.FillCircle(s.HandF + new Vec2(MathF.Sin(g.Time * 9) * 6, -6) * k, 1.4f * k, A(new Rgba(200, 120, 255)));
                break;
            case "smog":
                c.FillCircle(P(2.5f, 1.5f), 1.4f * k, A(new Rgba(255, 70, 50)));
                c.FillCircle(P(5.5f, 1.5f), 1.4f * k, A(new Rgba(255, 70, 50)));
                break;
            case "mole":
                c.FillEllipse(P(8, -1), 4 * k, 2.6f * k, A(new Rgba(150, 110, 90)));
                c.FillCircle(P(11.5f, -1), 1.5f * k, A(new Rgba(230, 120, 140)));
                c.Line(P(-7, 4), P(8, 4), A(new Rgba(60, 50, 40)), 1.6f * k);
                c.FillCircle(P(2, 3.5f), 2.4f * k, A(new Rgba(255, 200, 80)));
                c.FillCircle(P(6, 3.5f), 2.4f * k, A(new Rgba(255, 200, 80)));
                foreach (var hand in new[] { s.HandF, s.HandB })
                    for (int i = -1; i <= 1; i++) c.Line(hand, hand + new Vec2(f.Facing * 4, i * 2.2f) * k, A(new Rgba(230, 225, 210)), 1 * k);
                break;
        }
    }

    private static void DrawStoneOver(ICanvas c, Skeleton s, float k, float alpha)
    {
        var stone = new Rgba(150, 148, 140, (byte)(220 * alpha));
        for (int i = 0; i < Skeleton.Bones.Length; i++)
        {
            var (a, b) = Skeleton.Bones[i];
            c.Line(s[a], s[b], stone, 4.2f * k);
        }
        c.FillCircle(s.Head, 7.5f * k, stone);
        c.Line(s.Head + new Vec2(-3, -2) * k, s.Head + new Vec2(2, 3) * k, new Rgba(90, 90, 85, (byte)(200 * alpha)), 0.8f * k);
    }

    private static void DrawFrog(Game g, ICanvas c, Fighter f, float alpha)
    {
        var foot = new Vec2(f.X, g.Ground - f.Y);
        int d = f.Facing;
        float k = 1.3f;
        var col = new Rgba(90, 170, 70, (byte)(255 * alpha));
        c.FillEllipse(foot + new Vec2(0, 1), 10, 2, new Rgba(0, 0, 0, (byte)(50 * alpha)));
        c.FillEllipse(foot + new Vec2(0, -6 * k), 10 * k, 6.5f * k, Halo.WithAlpha(alpha));
        c.FillEllipse(foot + new Vec2(0, -6 * k), 9 * k, 5.6f * k, col);
        c.FillCircle(foot + new Vec2(d * 4, -11) * k, 2.6f * k, col);
        c.FillCircle(foot + new Vec2(d * 4.5f, -11.5f) * k, 1.4f * k, new Rgba(255, 255, 255, (byte)(255 * alpha)));
        c.FillCircle(foot + new Vec2(d * 5, -11.5f) * k, 0.7f * k, new Rgba(0, 0, 0, (byte)(255 * alpha)));
        c.Line(foot + new Vec2(-d * 6, -3) * k, foot + new Vec2(-d * 10, 0) * k, col, 2 * k);
        c.Line(foot + new Vec2(d * 6, -3) * k, foot + new Vec2(d * 9, 0) * k, col, 2 * k);
        // a tiny version of their colour as a hat, so you know who it is
        c.FillCircle(foot + new Vec2(-d * 1, -12) * k, 2.2f * k, f.Color.WithAlpha(alpha));
        c.Text(f.Shown, foot + new Vec2(0, -30), 8, f.Color, true);
    }

    private static void DrawMound(Game g, ICanvas c, Fighter f, float alpha)
    {
        var foot = new Vec2(f.X, g.Ground - f.FloorY);
        float wob = MathF.Sin(g.Time * 20) * 1.5f;
        c.FillEllipse(foot + new Vec2(0, -3), 20 + wob, 7, new Rgba(120, 90, 60, (byte)(230 * alpha)));
        c.FillEllipse(foot + new Vec2(-4, -6), 10, 4, new Rgba(150, 115, 80, (byte)(230 * alpha)));
        for (int i = 0; i < 3; i++) c.FillCircle(foot + new Vec2(MathF.Sin(g.Time * 7 + i * 2) * 14, -8 - i * 2), 1.6f, new Rgba(110, 85, 55, (byte)(220 * alpha)));
    }

    private static void DrawHydra(Game g, ICanvas c, Fighter f, float alpha)
    {
        var foot = new Vec2(f.X, g.Ground - f.Y);
        int d = f.Facing;
        float k = f.Size;
        var col = f.Color;
        bool dead = f.State == FState.Dead;
        float sink = dead ? Math.Min(1, f.DeathTime * 0.8f) * 20 : 0;
        Rgba A(Rgba x) => x.WithAlpha(alpha);
        var body = foot + new Vec2(0, -18 * k + sink);
        bool rich = c.Rich && !g.Settings.ClassicLook;
        if (rich) c.SoftEllipse(foot + new Vec2(0, 1), 30 * k, 4 * k, new Rgba(0, 0, 0, (byte)(90 * alpha)));
        // tail and legs
        c.Line(body - new Vec2(d * 18 * k, 0), body - new Vec2(d * 38 * k, -12 * k + MathF.Sin(g.Time * 2) * 4), A(col.Darker(0.8f)), 7 * k);
        for (int i = 0; i < 2; i++)
        {
            float x = (i == 0 ? 10 : -12) * k * d;
            float step = MathF.Sin(f.WalkPhase + i * MathF.PI) * 3 * k;
            c.Line(body + new Vec2(x, 4 * k), foot + new Vec2(x + step, 0), A(col.Darker(0.7f)), 5 * k);
        }
        // body
        if (rich) c.FillCircleShaded(body, 20 * k, body + new Vec2(-8, -12) * k, A(col.Lighter(0.3f)), A(col), A(col.Darker(0.6f)));
        else c.FillEllipse(body, 22 * k, 15 * k, A(col));
        c.FillEllipse(body + new Vec2(0, 7 * k), 15 * k, 6 * k, A(new Rgba(210, 200, 140)));
        // necks and heads, fanned out
        int n = Math.Max(1, f.Heads);
        for (int i = 0; i < n; i++)
        {
            float u = n == 1 ? 0.5f : i / (float)(n - 1);
            float ang = -MathF.PI / 2 + d * MathUtil.Lerp(-0.9f, 0.9f, u);
            float sway = MathF.Sin(g.Time * 2.4f + i * 1.3f) * 0.18f;
            var basePt = body + new Vec2(d * 6 * k, -10 * k);
            var mid = basePt + Vec2.Polar(ang + sway, 22 * k);
            var head = mid + Vec2.Polar(ang - sway * 2 + d * 0.3f, 16 * k);
            if (dead) head = Vec2.Lerp(head, foot + new Vec2((u - 0.5f) * 60 * k, -4), Math.Min(1, f.DeathTime));
            c.Line(basePt, mid, A(col.Darker(0.85f)), 5.5f * k);
            c.Line(mid, head, A(col.Darker(0.85f)), 4.5f * k);
            int hd = head.X >= body.X ? 1 : -1;
            c.FillEllipse(head, 6.5f * k, 4.2f * k, A(col));
            c.FillPolygon(new[] { head + new Vec2(hd * 4, -2) * k, head + new Vec2(hd * 11, 0) * k, head + new Vec2(hd * 4, 3) * k }, A(col.Darker(0.85f)));
            c.FillCircle(head + new Vec2(hd * 2, -2) * k, 1.2f * k, A(dead ? new Rgba(60, 60, 60) : new Rgba(255, 220, 50)));
            if (((int)(g.Time * 3) + i) % 5 == 0 && !dead)
                c.Line(head + new Vec2(hd * 10, 0) * k, head + new Vec2(hd * 14, 1) * k, A(new Rgba(200, 40, 60)), 1 * k);
        }
    }
}
