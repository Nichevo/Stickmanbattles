namespace StickmanBattles.Core;

/// <summary>Drawing for the crazy ideas: tentacles, the time rift portal, instant replays and clan crests.</summary>
public static partial class Painter
{
    private static void DrawTentacle(Game g, ICanvas c, Fighter t, float alpha)
    {
        var baseP = new Vec2(t.X, g.Ground + 6);
        var tip = g.TentacleTip(t);
        bool dead = t.State == FState.Dead;
        if (dead) { alpha *= MathUtil.Clamp01(1 - t.DeathTime / 1.5f); tip = Vec2.Lerp(tip, baseP, MathUtil.Clamp01(t.DeathTime)); }
        if (alpha <= 0) return;
        var col = t.State is FState.Hurt && t.StateTime < 0.08f ? new Rgba(240, 200, 210) : t.Color;
        var under = new Rgba(235, 170, 170);
        int n = 14;
        var ctrl = baseP + new Vec2((tip.X - baseP.X) * 0.1f + MathF.Sin(t.WalkPhase * 2) * 18, (tip.Y - baseP.Y) * 0.55f);
        var pts = new Vec2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float u = i / (float)n;
            var a = Vec2.Lerp(baseP, ctrl, u); var b = Vec2.Lerp(ctrl, tip, u);
            pts[i] = Vec2.Lerp(a, b, u) + new Vec2(MathF.Sin(t.WalkPhase * 3 + u * 6) * 4 * u, 0);
        }
        bool rich = c.Rich && !g.Settings.ClassicLook;
        for (int i = 0; i < n; i++)
        {
            float w = MathUtil.Lerp(26, 6, i / (float)n) * t.Size / 1.6f;
            c.Line(pts[i], pts[i + 1], Halo.WithAlpha(alpha * 0.7f), w + 3);
        }
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float w = MathUtil.Lerp(26, 6, u) * t.Size / 1.6f;
            if (rich) c.LineGradient(pts[i], pts[i + 1], col.Darker(0.85f).WithAlpha(alpha), col.Lighter(0.1f).WithAlpha(alpha), w);
            else c.Line(pts[i], pts[i + 1], col.WithAlpha(alpha), w);
            // suckers along the inside edge
            if (i % 2 == 1 && i < n - 1)
            {
                var d = (pts[i + 1] - pts[i]).Normalized;
                var side = new Vec2(-d.Y, d.X) * (t.Facing > 0 ? 1 : -1);
                c.FillCircle(pts[i] + side * w * 0.38f, w * 0.16f + 1, under.WithAlpha(alpha));
            }
        }
        c.FillCircle(tip, 3.4f * t.Size / 1.6f, col.WithAlpha(alpha));
        // the water/taskbar edge it rises from
        c.FillEllipse(baseP + new Vec2(0, -4), 26, 5, new Rgba(60, 90, 140, (byte)(150 * alpha)));
        if (t.State == FState.Windup && !dead)
            c.FillEllipse(new Vec2(t.SlamX, g.Ground - 1), 24, 4, new Rgba(220, 60, 60, (byte)(90 + 80 * MathF.Abs(MathF.Sin(g.Time * 20)))));
    }

    private static void DrawRift(Game g, ICanvas c)
    {
        var at = g.RiftAt;
        float open = MathUtil.Clamp01(Math.Min(60 - g.TimeRiftLeft, g.TimeRiftLeft) / 1.2f);
        float r = 36 * open;
        if (r < 1) return;
        bool rich = c.Rich && !g.Settings.ClassicLook;
        if (rich) { c.Additive(true); c.Glow(at, r * 2.2f, new Rgba(160, 90, 255, 120)); c.Additive(false); }
        c.FillEllipse(at, r * 0.75f, r, new Rgba(40, 10, 70, 200));
        for (int i = 0; i < 4; i++)
        {
            float a = g.Time * (2 + i) + i * 1.3f;
            var pts = new List<Vec2>();
            for (int j = 0; j <= 16; j++)
            {
                float u = j / 16f;
                float rr = r * (0.25f + 0.7f * u);
                pts.Add(at + new Vec2(MathF.Cos(a + u * 5) * rr * 0.75f, MathF.Sin(a + u * 5) * rr));
            }
            for (int j = 0; j < pts.Count - 1; j++) c.Line(pts[j], pts[j + 1], new Rgba(200, 160, 255, (byte)(200 - i * 30)), 1.6f);
        }
        if (g.TimeRiftEra is { } a1 && g.TimeRiftEra2 is { } a2)
            c.Text($"{Game.Eras[a1].Name} vs {Game.Eras[a2].Name}  {Math.Max(0, (int)g.TimeRiftLeft)}s", at + new Vec2(0, r + 12), 8, new Rgba(140, 80, 230), true);
    }

    /// <summary>Picture-in-picture: the knockout again, slowly, zoomed on where it happened.</summary>
    public static void DrawReplay(Game g, ICanvas c)
    {
        if (g.Replay is not { } r || r.Frames.Count < 2) return;
        float w = Math.Min(300, g.Width * 0.3f), h = w * 0.55f;
        float x0 = 14, y0 = Math.Max(30, g.Ground - g.Height + 40);   // top-left, clear of the announcements and leaderboard
        float elapsed = (g.Time - r.Started) * Game.ReplaySpeed;
        float t0 = r.Frames[0].T;
        var frame = r.Frames.LastOrDefault(f => f.T - t0 <= elapsed) ?? r.Frames[0];
        float fade = MathUtil.Clamp01(Math.Min(g.Time - r.Started, Game.ReplayLength / Game.ReplaySpeed + 0.6f - (g.Time - r.Started)) * 3);
        byte A(float a) => (byte)(255 * a * fade);
        c.FillRect(x0 - 3, y0 - 3, w + 6, h + 22, new Rgba(255, 255, 255, A(0.85f)));
        c.FillRect(x0, y0, w, h, new Rgba(25, 28, 38, A(0.9f)));
        // zoom in on the knockout, more as it plays
        float zoom = 1.15f + 0.45f * MathUtil.Clamp01(elapsed / Game.ReplayLength);
        var center = new Vec2(x0 + w / 2, y0 + h * 0.62f);
        Vec2 M(Vec2 p) => center + (p - r.Focus) * zoom * (w / 300f);
        c.Line(new Vec2(x0, M(new Vec2(0, g.Ground)).Y), new Vec2(x0 + w, M(new Vec2(0, g.Ground)).Y), new Rgba(120, 120, 130, A(0.8f)), 1.2f);
        foreach (var (pts, col, size, hit) in frame.Bodies)
        {
            var head = M(pts[0]);
            if (head.X < x0 - 40 || head.X > x0 + w + 40) continue;
            for (int i = 0; i < Skeleton.Bones.Length; i++)
            {
                var (a, b) = Skeleton.Bones[i];
                var pa = M(pts[a]); var pb = M(pts[b]);
                bool Out(Vec2 p) => p.Y > y0 + h || p.Y < y0 || p.X < x0 || p.X > x0 + w;
                if (Out(pa) || Out(pb)) continue;
                c.Line(pa, pb, (hit ? new Rgba(255, 255, 255) : col).WithAlpha(fade), 2.4f * zoom * size);
            }
            if (head.Y > y0 + 5 && head.Y < y0 + h && head.X > x0 + 5 && head.X < x0 + w - 5) c.FillCircle(head, 4.5f * zoom * size, col.WithAlpha(fade));
        }
        c.FillCircle(new Vec2(x0 + 10, y0 + 10), 3.5f, new Rgba(230, 40, 40, A((g.Time * 2 % 1) < 0.6f ? 1 : 0.2f)));
        c.Text(r.Caption, new Vec2(x0 + w / 2, y0 + h + 9), 8.5f, new Rgba(40, 40, 50, A(1)), true);
    }

    /// <summary>A heraldic shield: a division, a charge, and more trimmings each generation.</summary>
    public static void DrawCrest(ICanvas c, Vec2 at, float r, Crest cr, float alpha = 1, bool small = false)
    {
        Vec2 P(float x, float y) => at + new Vec2(x * r, y * r);
        var shield = new[] { P(-0.8f, -0.9f), P(0.8f, -0.9f), P(0.8f, 0.1f), P(0.45f, 0.65f), P(0, 0.95f), P(-0.45f, 0.65f), P(-0.8f, 0.1f) };
        var main = cr.Main.WithAlpha(alpha); var second = cr.Second.WithAlpha(alpha);
        if (cr.Generation >= 3) c.FillPolygon(shield.Select(p => at + (p - at) * 1.18f).ToArray(), Gold.WithAlpha(alpha));
        c.FillPolygon(shield, main);
        switch (cr.Division)
        {
            case CrestDivision.PerPale: c.FillPolygon(new[] { P(0, -0.9f), P(0.8f, -0.9f), P(0.8f, 0.1f), P(0.45f, 0.65f), P(0, 0.95f) }, second); break;
            case CrestDivision.PerFess: c.FillPolygon(new[] { P(-0.8f, 0), P(0.8f, 0), P(0.8f, 0.1f), P(0.45f, 0.65f), P(0, 0.95f), P(-0.45f, 0.65f), P(-0.8f, 0.1f) }, second); break;
            case CrestDivision.PerBend: c.FillPolygon(new[] { P(-0.8f, -0.9f), P(-0.4f, -0.9f), P(0.8f, 0.3f), P(0.45f, 0.65f) }, second); break;
            case CrestDivision.Quarterly:
                c.FillPolygon(new[] { P(0, -0.9f), P(0.8f, -0.9f), P(0.8f, 0), P(0, 0) }, second);
                c.FillPolygon(new[] { P(-0.8f, 0), P(0, 0), P(0, 0.95f), P(-0.45f, 0.65f), P(-0.8f, 0.1f) }, second);
                break;
        }
        var ink = cr.Division == CrestDivision.Plain ? second : new Rgba(250, 250, 250).WithAlpha(alpha);
        float s = r * 0.32f;
        var m = P(0, -0.05f);
        switch (cr.Charge)
        {
            case CrestCharge.Star:
            {
                var pts = new Vec2[10];
                for (int i = 0; i < 10; i++) pts[i] = m + Vec2.Polar(-MathF.PI / 2 + i * MathF.PI / 5, i % 2 == 0 ? s : s * 0.45f);
                c.FillPolygon(pts, ink);
                break;
            }
            case CrestCharge.Cross: c.Line(m + new Vec2(0, -s), m + new Vec2(0, s), ink, s * 0.45f); c.Line(m + new Vec2(-s, 0), m + new Vec2(s, 0), ink, s * 0.45f); break;
            case CrestCharge.Chevron: c.Line(m + new Vec2(-s, s * 0.5f), m + new Vec2(0, -s * 0.5f), ink, s * 0.4f); c.Line(m + new Vec2(0, -s * 0.5f), m + new Vec2(s, s * 0.5f), ink, s * 0.4f); break;
            case CrestCharge.Roundel: c.FillCircle(m, s * 0.75f, ink); break;
            case CrestCharge.Crown: c.FillPolygon(new[] { m + new Vec2(-s, s * 0.5f), m + new Vec2(-s, -s * 0.5f), m + new Vec2(-s * 0.5f, 0), m + new Vec2(0, -s * 0.7f), m + new Vec2(s * 0.5f, 0), m + new Vec2(s, -s * 0.5f), m + new Vec2(s, s * 0.5f) }, ink); break;
            case CrestCharge.Sword: c.Line(m + new Vec2(0, -s * 1.1f), m + new Vec2(0, s * 1.1f), ink, s * 0.25f); c.Line(m + new Vec2(-s * 0.5f, s * 0.45f), m + new Vec2(s * 0.5f, s * 0.45f), ink, s * 0.25f); break;
        }
        if (small) return;
        if (cr.Generation >= 5)
        {
            // a coronet on top
            c.FillPolygon(new[] { P(-0.5f, -0.95f), P(-0.55f, -1.3f), P(-0.25f, -1.1f), P(0, -1.4f), P(0.25f, -1.1f), P(0.55f, -1.3f), P(0.5f, -0.95f) }, Gold.WithAlpha(alpha));
        }
        if (cr.Generation >= 8)
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                    c.FillEllipse(P(side * (1.05f - i * 0.02f), 0.6f - i * 0.35f), r * 0.14f, r * 0.08f, new Rgba(70, 150, 60).WithAlpha(alpha));
    }
}
