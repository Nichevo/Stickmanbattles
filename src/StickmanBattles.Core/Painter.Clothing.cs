namespace StickmanBattles.Core;

/// <summary>
/// v6.3: what each homeland wears. The lower half always shows; the shirt gives way to armour, with something of the
/// homeland worn over it (a plaid, a fur mantle, a surcoat); and plain caps and helmets take the homeland's own shape.
/// </summary>
public static partial class Painter
{
    private static readonly Rgba Linen = new(226, 212, 178), Hide = new(104, 72, 46), Fur = new(128, 96, 66), FurLight = new(176, 144, 108), Indigo = new(52, 62, 108), Hakama = new(74, 74, 88), Navy = new(38, 56, 104);

    /// <summary>The body's own frame, for hanging clothes on: down the back, forward, and a few points between.</summary>
    private readonly struct Fit
    {
        public readonly Skeleton S; public readonly Vec2 Down, Fwd; public readonly float K, A;
        public Fit(Skeleton s, int dir, float k, float alpha)
        {
            S = s; K = k; A = alpha;
            var n = (s.Hip - s.Shoulder).Normalized; if (n.Length < 0.5f) n = new Vec2(0, 1);
            Down = n; Fwd = new Vec2(n.Y, -n.X) * dir;
        }
        /// <summary>A point on the body: u from the shoulder (0) to the hip (1), x forward.</summary>
        public Vec2 At(float u, float x) => Vec2.Lerp(S.Shoulder - Down * 1.5f * K, S.Hip, u) + Fwd * (x * K);
        public Rgba C(Rgba q) => q.WithAlpha(A);
    }

    private static void Cloth(ICanvas c, in Fit f, Vec2[] pts, Rgba col, float fold = 0.62f)
    {
        c.FillPolygonGradient(pts, f.At(0.5f, 6), f.C(col.Lighter(0.18f)), f.At(0.5f, -6), f.C(col.Darker(fold)));
        for (int i = 0; i < pts.Length; i++) c.Line(pts[i], pts[(i + 1) % pts.Length], f.C(new Rgba(20, 16, 22, 120)), 0.55f * f.K);
    }

    /// <summary>A skirt, kilt or robe that hangs from the waist and moves with both legs. len 1 is the knee, 2 the ankle.</summary>
    private static Vec2[] Skirt(in Fit f, float len, float waist, float flare)
    {
        var s = f.S; float k = f.K;
        Vec2 Hem(Vec2 knee, Vec2 foot) => len <= 1 ? Vec2.Lerp(s.Hip, knee, len) : Vec2.Lerp(knee, foot, len - 1);
        var a = Hem(s.KneeF, s.FootF); var b = Hem(s.KneeB, s.FootB);
        float Ahead(Vec2 p, in Fit q) => p.X * q.Fwd.X + p.Y * q.Fwd.Y;
        if (Ahead(a, f) < Ahead(b, f)) (a, b) = (b, a);
        var mid = (a + b) * 0.5f + f.Down * 1.6f * k;
        // the front of a robe goes round a raised knee rather than through it
        var front = f.Fwd; var pts = new List<Vec2> { s.Hip - f.Fwd * waist * k - f.Down * 2 * k, s.Hip + f.Fwd * waist * k - f.Down * 2 * k };
        if (len > 1.2f) pts.Add((Ahead(s.KneeF, f) > Ahead(s.KneeB, f) ? s.KneeF : s.KneeB) + front * flare * 0.9f * k);
        pts.Add(a + front * flare * k); pts.Add(mid); pts.Add(b - front * flare * k);
        if (len > 1.2f) pts.Add((Ahead(s.KneeF, f) > Ahead(s.KneeB, f) ? s.KneeB : s.KneeF) - front * flare * 0.8f * k);
        return pts.ToArray();
    }

    private static void Trouser(ICanvas c, in Fit f, Rgba col, float w, bool shin)
    {
        var s = f.S; float k = f.K;
        foreach (bool near in new[] { false, true })
        {
            var knee = near ? s.KneeF : s.KneeB; var foot = near ? s.FootF : s.FootB; var q = near ? col : col.Darker(0.66f);
            c.FillPolygon(Capsule(s.Hip, knee, w * k, w * 0.86f * k), f.C(q)); if (shin) c.FillPolygon(Capsule(knee, foot, w * 0.86f * k, w * 0.62f * k), f.C(q));
        }
    }

    private static void Boots(ICanvas c, in Fit f, Rgba col, float up = 0.45f)
    {
        var s = f.S; float k = f.K;
        foreach (bool near in new[] { false, true })
        {
            var knee = near ? s.KneeF : s.KneeB; var foot = near ? s.FootF : s.FootB; var q = near ? col : col.Darker(0.7f);
            var top = Vec2.Lerp(foot, knee, up);
            c.FillPolygon(Capsule(top, foot, 2.5f * k, 2.2f * k), f.C(q)); c.FillPolygon(Capsule(foot, foot + f.Fwd * 3.4f * k, 2 * k, 1.5f * k), f.C(q));
        }
    }

    private static void Sleeve(ICanvas c, in Fit f, Rgba col, bool near, float len = 1, float wide = 2.9f)
    {
        var s = f.S; var elbow = near ? s.ElbowF : s.ElbowB; var hand = near ? s.HandF : s.HandB; var q = near ? col : col.Darker(0.66f);
        c.FillPolygon(Capsule(s.Shoulder, elbow, 3 * f.K, wide * f.K), f.C(q));
        if (len > 1) c.FillPolygon(Capsule(elbow, Vec2.Lerp(elbow, hand, len - 1), wide * f.K, wide * 1.2f * f.K), f.C(q.Lighter(near ? 0.06f : 0)));
    }

    private static Vec2[] Shirt(in Fit f, float w = 5.3f) => new[] { f.At(0, -w), f.At(-0.02f, w), f.At(0.5f, w * 0.95f), f.At(1.02f, w * 0.86f), f.At(1.02f, -w * 0.86f), f.At(0.5f, -w * 0.95f) };

    // ------------------------------------------------------------------ behind the body: cloaks, plaids and scarves

    private static void DrawClothesBehind(Game g, ICanvas c, Fighter fi, Skeleton s, int culture, float k, float alpha)
    {
        if (fi.CapeGear != null) return;
        var f = new Fit(s, fi.Facing, k, alpha);
        float speed = Math.Min(1, (Math.Abs(fi.WalkVX) + Math.Abs(fi.KX) * 0.5f + (fi.Airborne ? 120 : 0)) / 170f), fl = MathF.Sin(g.Time * (4 + 5 * speed) + fi.X * 0.05f) * (1 + 2.4f * speed);
        switch (culture)
        {
            case Game.Highland:   // the tail of the plaid down the back
            {
                var p = new[] { f.At(0, -2), f.At(0.1f, -5.5f), f.At(0.75f, -9 - 9 * speed) + V(0, fl * k), f.At(1.35f, -8 - 15 * speed) + V(0, fl * 1.5f * k), f.At(1.25f, -3 - 7 * speed), f.At(0.6f, -2) };
                Cloth(c, f, p, Tartan(fi), 0.6f);
                c.Line(Vec2.Lerp(p[1], p[0], 0.4f), Vec2.Lerp(p[3], p[4], 0.5f), f.C(fi.Color.Lighter(0.35f)), 1 * k); c.Line(Vec2.Lerp(p[2], p[5], 0.1f), Vec2.Lerp(p[2], p[5], 0.9f), f.C(new Rgba(236, 220, 150)), 0.7f * k);
                break;
            }
            case Game.Northern:   // a heavy fur cloak
            {
                var p = new[] { f.At(-0.05f, 1), f.At(-0.02f, -6), f.At(0.6f, -9.5f - 5 * speed), f.At(1.55f, -10 - 11 * speed) + V(0, fl * 0.6f * k), f.At(1.6f, -3 - 6 * speed) + V(0, fl * 0.4f * k), f.At(0.7f, -1) };
                Cloth(c, f, p, Hide, 0.6f);
                for (int i = 0; i <= 6; i++) c.FillCircle(Vec2.Lerp(p[3], p[4], i / 6f), 1.9f * k, f.C(i % 2 == 0 ? Fur : FurLight));
                break;
            }
            case Game.Desert:   // the loose back of the robe, and the end of the turban
            {
                var p = new[] { f.At(0.05f, 0), f.At(0.05f, -5), f.At(0.8f, -8 - 9 * speed) + V(0, fl * k), f.At(1.5f, -8 - 15 * speed) + V(0, fl * 1.6f * k), f.At(1.5f, -2 - 6 * speed), f.At(0.8f, 0) };
                Cloth(c, f, p, new Rgba(238, 226, 200), 0.72f);
                break;
            }
            case Game.Harbour:   // the ends of the sash flick out at the hip
                foreach (int i in new[] { 0, 1 }) c.Line(f.At(0.95f, -3.5f), f.At(1.25f + i * 0.2f, -8 - i * 1.5f - 6 * speed) + V(0, fl * (1 + i) * k), f.C(fi.Color.Lighter(0.3f)), 2 * k);
                break;
            case Game.Japanese:
                foreach (int i in new[] { 0, 1 }) c.Line(f.At(0.9f, -4), f.At(1.15f + i * 0.22f, -7 - 5 * speed) + V(0, fl * k), f.C(fi.Color.Lighter(0.2f)), 1.8f * k);
                break;
        }
    }

    private static Rgba Tartan(Fighter f) => (f.Name.Length % 3) switch { 0 => new Rgba(44, 92, 70), 1 => new Rgba(48, 62, 110), _ => new Rgba(128, 44, 48) };

    // ------------------------------------------------------------------ on the body

    private static void DrawClothes(ICanvas c, Fighter fi, Skeleton s, int culture, float k, float alpha)
    {
        var f = new Fit(s, fi.Facing, k, alpha);
        bool armour = fi.ArmorGear != null;
        var own = fi.Color;
        var trim = own.Lighter(0.35f);
        void Belt(Rgba q, float w, float u = 0.93f) => c.Line(f.At(u, -4.7f), f.At(u, 4.7f), f.C(q), w * k);
        switch (culture)
        {
            case Game.European:   // linen tunic with a coloured band, hose and turned boots
            {
                Boots(c, f, Hide, 0.5f);
                var sk = Skirt(f, 0.72f, 4.8f, 3.2f); Cloth(c, f, sk, armour ? own.Darker(0.8f) : Linen, 0.7f); c.Line(sk[^1], sk[^2], f.C(trim), 1.3f * k); c.Line(sk[^2], sk[^3], f.C(trim), 1.3f * k);
                if (!armour)
                {
                    Sleeve(c, f, Linen, false); Cloth(c, f, Shirt(f), Linen, 0.7f);
                    c.Line(f.At(0.02f, 1.6f), f.At(0.9f, 1.6f), f.C(trim), 2 * k); c.Line(f.At(0.34f, -2.6f), f.At(0.34f, 5), f.C(trim), 2 * k);
                    Sleeve(c, f, Linen, true);
                }
                Belt(Hide, 1.9f); c.FillCircle(f.At(0.93f, 2.6f), 1.2f * k, f.C(RoofGold));
                break;
            }
            case Game.Japanese:   // kimono crossed at the neck over wide pleated hakama
            {
                foreach (bool near in new[] { false, true })
                {
                    var knee = near ? s.KneeF : s.KneeB; var foot = Vec2.Lerp(knee, near ? s.FootF : s.FootB, 0.78f); var q = near ? Hakama : Hakama.Darker(0.68f);
                    c.FillPolygonGradient(Capsule(s.Hip, knee, 3.6f * k, 3.9f * k), knee + f.Fwd * 4 * k, f.C(q.Lighter(0.15f)), knee - f.Fwd * 4 * k, f.C(q.Darker(0.7f)));
                    var u = (foot - knee).Normalized; var sd = V(-u.Y, u.X);
                    c.FillPolygon(new[] { knee - sd * 3.9f * k, knee + sd * 3.9f * k, foot + sd * 5.4f * k, foot - sd * 5.4f * k }, f.C(q));
                    for (int i = -1; i <= 1; i++) c.Line(knee + sd * i * 1.9f * k, foot + sd * i * 3 * k, f.C(q.Darker(0.6f)), 0.6f * k);
                    c.FillCircle(near ? s.FootF : s.FootB, 2.1f * k, f.C(White1));
                }
                if (!armour)
                {
                    Sleeve(c, f, Indigo, false, 1.45f, 3.6f); Cloth(c, f, Shirt(f), Indigo);
                    c.Line(f.At(-0.02f, -1.5f), f.At(0.62f, 3.4f), f.C(White1), 1.5f * k); c.Line(f.At(-0.02f, 4.4f), f.At(0.34f, 1), f.C(White1), 1.5f * k);
                    c.FillCircle(f.At(0.28f, -2.6f), 1.5f * k, f.C(White1)); c.FillCircle(f.At(0.28f, -2.6f), 0.9f * k, f.C(own));
                    Sleeve(c, f, Indigo, true, 1.45f, 3.6f);
                }
                Belt(trim, 3.2f, 0.88f); Belt(own.Darker(0.6f), 0.7f, 0.88f);
                break;
            }
            case Game.Highland:   // kilt, sporran, checked hose, and the plaid over one shoulder
            {
                var tar = Tartan(fi);
                foreach (bool near in new[] { false, true })
                {
                    var knee = near ? s.KneeF : s.KneeB; var foot = near ? s.FootF : s.FootB; var sock = near ? Linen : Linen.Darker(0.68f);
                    c.FillPolygon(Capsule(Vec2.Lerp(foot, knee, 0.68f), foot, 2.5f * k, 2 * k), f.C(sock)); c.Line(Vec2.Lerp(foot, knee, 0.66f) - f.Fwd * 2.3f * k, Vec2.Lerp(foot, knee, 0.66f) + f.Fwd * 2.3f * k, f.C(tar.Lighter(0.1f)), 1.6f * k);
                    c.FillPolygon(Capsule(foot, foot + f.Fwd * 3.2f * k, 2 * k, 1.4f * k), f.C(near ? Hide : Hide.Darker(0.7f)));
                }
                if (!armour) { Sleeve(c, f, Linen, false, 1.3f); Cloth(c, f, Shirt(f), Linen, 0.7f); Sleeve(c, f, Linen, true, 1.3f, 3.2f); }
                var ki = Skirt(f, 0.95f, 5, 3.8f); Cloth(c, f, ki, tar);
                var wB = ki[0]; var wF = ki[1]; var hF = ki[2]; var hB = ki[^1];
                for (int i = 1; i < 6; i++) c.Line(Vec2.Lerp(wB, wF, i / 6f), Vec2.Lerp(hB, hF, i / 6f) + f.Down * MathF.Sin(i / 6f * MathF.PI) * 1.2f * k, f.C(i % 2 == 0 ? trim : tar.Darker(0.55f)), (i % 2 == 0 ? 0.8f : 0.7f) * k);
                foreach (float u in new[] { 0.38f, 0.74f }) c.Line(Vec2.Lerp(wB, hB, u), Vec2.Lerp(wF, hF, u), f.C(u < 0.5f ? new Rgba(236, 220, 150) : trim), 0.8f * k);
                c.FillCircle(f.At(1.18f, 2.2f), 2.2f * k, f.C(Fur)); c.FillCircle(f.At(1.12f, 2.2f), 0.8f * k, f.C(StoneLight));
                Belt(Hide, 1.9f, 0.97f);
                var pl = new[] { f.At(-0.08f, -4.6f), f.At(-0.08f, 0.8f), f.At(0.95f, 5), f.At(0.98f, 0.5f), f.At(0.5f, -2.4f) };
                Cloth(c, f, pl, tar); c.Line(f.At(-0.04f, -1.8f), f.At(0.92f, 3.2f), f.C(trim), 0.9f * k); c.Line(f.At(0.3f, -3), f.At(0.42f, 2.6f), f.C(new Rgba(236, 220, 150)), 0.7f * k);
                c.FillCircle(f.At(0.02f, -1.6f), 1.5f * k, f.C(StoneLight)); c.FillCircle(f.At(0.02f, -1.6f), 0.7f * k, f.C(new Rgba(150, 80, 190)));
                break;
            }
            case Game.Harbour:   // striped jersey, canvas breeches, sash and sea boots
            {
                Trouser(c, f, new Rgba(222, 206, 172), 3.4f, false); Boots(c, f, new Rgba(64, 50, 44), 0.82f);
                if (!armour)
                {
                    Sleeve(c, f, White1, false, 1.25f); Cloth(c, f, Shirt(f), White1, 0.78f);
                    for (float u = 0.12f; u < 0.86f; u += 0.19f) c.Line(f.At(u, -4.9f), f.At(u, 4.9f), f.C(Navy), 1.4f * k);
                    Sleeve(c, f, White1, true, 1.25f);
                    for (int i = 1; i <= 3; i++) { var p = Vec2.Lerp(s.Shoulder, s.ElbowF, i / 4f + 0.08f); var u = (s.ElbowF - s.Shoulder).Normalized; var sd = V(-u.Y, u.X) * 2.8f * k; c.Line(p - sd, p + sd, f.C(Navy), 1.2f * k); }
                }
                // a neckerchief, and the sash
                c.FillPolygon(new[] { f.At(-0.1f, -3.6f), f.At(-0.1f, 4), f.At(0.22f, 2.6f), f.At(0.05f, 0) }, f.C(trim));
                Belt(trim, 3.6f, 0.95f); Belt(own.Darker(0.65f), 0.7f, 0.98f); c.FillCircle(f.At(0.95f, -3.2f), 1.9f * k, f.C(trim.Darker(0.85f)));
                break;
            }
            case Game.Northern:   // wool tunic with knotwork trim, wound leggings, a fur mantle
            {
                Trouser(c, f, new Rgba(112, 100, 88), 3, true);
                foreach (bool near in new[] { false, true })
                {
                    var knee = near ? s.KneeF : s.KneeB; var foot = near ? s.FootF : s.FootB;
                    for (int i = 0; i < 4; i++) { var p = Vec2.Lerp(knee, foot, 0.2f + i * 0.2f); c.Line(p - f.Fwd * 2.4f * k - f.Down * 0.8f * k, p + f.Fwd * 2.4f * k + f.Down * 0.8f * k, f.C(near ? Linen : Linen.Darker(0.6f)), 0.9f * k); }
                    c.FillPolygon(Capsule(foot, foot + f.Fwd * 3.2f * k, 2.2f * k, 1.6f * k), f.C(near ? Hide : Hide.Darker(0.7f)));
                }
                var wool = Rgba.Mix(new Rgba(120, 70, 50), own, 0.18f);
                var sk = Skirt(f, 0.8f, 5, 3.4f); Cloth(c, f, sk, wool);
                for (int i = 2; i < sk.Length - 1; i++) { c.Line(sk[i], sk[i + 1], f.C(Knot), 1.5f * k); }
                if (!armour) { Sleeve(c, f, wool, false, 1.4f); Cloth(c, f, Shirt(f), wool); c.Line(f.At(0.1f, 2), f.At(0.5f, 2), f.C(Knot), 1.6f * k); Sleeve(c, f, wool, true, 1.4f); var cf = Vec2.Lerp(s.ElbowF, s.HandF, 0.4f); c.FillCircle(cf, 2.3f * k, f.C(Knot)); }
                Belt(Hide, 2.2f); c.FillCircle(f.At(0.93f, 2.4f), 1.4f * k, f.C(Knot));
                for (int i = 0; i < 7; i++) { float x = -6 + i * 2; c.FillCircle(f.At(-0.03f + MathF.Abs(x) * 0.012f, x), 2.7f * k, f.C(i % 2 == 0 ? Fur : FurLight)); }
                for (int i = 0; i < 5; i++) c.Line(f.At(0.08f, -5 + i * 2.5f), f.At(0.2f, -5.4f + i * 2.6f), f.C(FurLight), 0.9f * k);
                break;
            }
            default:   // desert: a long pale robe under an open coat, a broad sash
            {
                Boots(c, f, new Rgba(150, 96, 58), 0.3f);
                var robe = new Rgba(244, 234, 210);
                var sk = Skirt(f, 1.55f, 4.8f, 3.6f); Cloth(c, f, sk, robe, 0.74f);
                c.Line(s.Hip + f.Fwd * 1.5f * k, sk[^3], f.C(new Rgba(150, 120, 84, 170)), 0.8f * k);
                for (int i = sk.Length - 4; i < sk.Length - 2; i++) c.Line(sk[i], sk[i + 1], f.C(Glaze), 1.2f * k);
                if (!armour)
                {
                    Sleeve(c, f, robe, false, 1.5f, 3.6f); Cloth(c, f, Shirt(f), robe, 0.74f);
                    c.FillPolygon(new[] { f.At(-0.03f, -5.2f), f.At(-0.03f, 0.5f), f.At(0.55f, -0.6f), f.At(1.25f, -1.2f), f.At(1.3f, -5.6f) }, f.C(GlazeDark)); c.Line(f.At(-0.03f, 0.5f), f.At(1.25f, -1.2f), f.C(RoofGold), 0.9f * k);
                    Sleeve(c, f, robe, true, 1.5f, 3.7f);
                }
                Belt(trim, 3.8f, 0.92f); Belt(own.Darker(0.62f), 0.8f, 0.96f); c.Line(f.At(0.95f, 2.4f), f.At(1.5f, 3.4f), f.C(trim), 2 * k);
                break;
            }
        }
    }

    /// <summary>Whether this hat is a plain one that a homeland makes its own way (sets, prizes and party hats stay as they are).</summary>
    private static bool PlainHat(GearDef? hat) => hat == null || hat.Look is GearLook.Headband or GearLook.Cap or GearLook.Helmet;

    private static void DrawClothesHat(Game g, ICanvas c, Fighter fi, Vec2 head, Vec2 up, Vec2 fwd, int culture, float k, float alpha)
    {
        Vec2 P(float x, float y) => head + fwd * (x * k) + up * (y * k);
        Rgba A(Rgba q) => q.WithAlpha(alpha);
        bool steel = fi.HatGear?.Look == GearLook.Helmet;
        var own = fi.Color.Lighter(0.35f); var halo = Halo.WithAlpha(alpha * 0.8f);
        Vec2[] Dome(float r, float from, float tall)
        {
            var p = new Vec2[13];
            for (int i = 0; i <= 12; i++) { float a = i / 12f * MathF.PI; p[i] = P(MathF.Cos(a) * r, from + MathF.Sin(a) * tall); }
            return p;
        }
        void Bowl(float r, float from, float tall, Rgba q) { c.FillPolygon(Dome(r + 0.9f, from - 0.6f, tall + 1), halo); c.FillPolygonGradient(Dome(r, from, tall), P(5, 8), A(q.Lighter(0.35f)), P(-6, 0), A(q.Darker(0.62f))); }
        switch (culture)
        {
            case Game.European:
                if (steel) { Bowl(7.8f, 2, 7.6f, Steel); c.Line(P(-12, 1), P(12, 1.6f), A(DarkSteel), 2 * k); c.Line(P(-11, 1.7f), P(11, 2.3f), A(Steel.Lighter(0.4f)), 0.8f * k); }
                else
                {
                    // a hood with a rolled edge, its tail hanging back
                    c.FillPolygon(new[] { P(4.6f, 7), P(0, 10), P(-6, 8.6f), P(-11, 3), P(-14, -5), P(-9.4f, -1), P(-7, -7.6f), P(-1.6f, -8), P(-1.6f, -2), P(2.6f, 4) }, A(own.Darker(0.72f)));
                    c.Line(P(4.6f, 6.8f), P(-1.4f, -7.4f), A(own), 1.8f * k);
                }
                break;
            case Game.Japanese:
                if (steel) { c.FillPolygon(new[] { P(-11.6f, 1.4f), P(-1, 11), P(1, 11), P(11.6f, 1.4f), P(0, 3) }, A(new Rgba(34, 32, 38))); c.Line(P(-11.6f, 1.4f), P(11.6f, 1.4f), A(RoofGold), 0.9f * k); c.FillCircle(P(1.6f, 5.6f), 1.9f * k, A(RoofGold)); }
                else
                {
                    // a woven straw hat tied under the chin
                    var straw = new Rgba(214, 184, 118);
                    c.FillPolygon(new[] { P(-13.4f, 1), P(0, 11.6f), P(13.4f, 1), P(0, 2.6f) }, halo);
                    c.FillPolygonGradient(new[] { P(-12.4f, 1.8f), P(0, 10.8f), P(12.4f, 1.8f), P(0, 3) }, P(4, 9), A(straw.Lighter(0.3f)), P(-8, 1), A(straw.Darker(0.62f)));
                    for (int i = -2; i <= 2; i++) c.Line(P(0, 10.6f), P(i * 4.8f, 2.4f), A(straw.Darker(0.62f)), 0.5f * k);
                    c.Line(P(-3, 2), P(1.5f, -7), A(own), 0.9f * k);
                }
                break;
            case Game.Highland:
                if (steel) { Bowl(7.8f, 1.2f, 7.6f, Steel); c.Line(P(-9.6f, 1), P(9.6f, 1.2f), A(DarkSteel), 1.8f * k); }
                else { c.FillEllipse(P(-1.4f, 6), 9.4f * k, 4.2f * k, halo); c.FillEllipse(P(-1.4f, 6), 8.6f * k, 3.4f * k, A(new Rgba(44, 66, 122))); c.Line(P(-6.6f, 3.4f), P(6.8f, 3.4f), A(own), 2.2f * k); c.FillCircle(P(-1.4f, 9.6f), 1.8f * k, A(new Rgba(206, 60, 56))); }
                // an eagle feather
                c.Line(P(-3.6f, 4), P(-8, 15), A(new Rgba(240, 236, 224)), 1.8f * k); c.Line(P(-6.6f, 11.6f), P(-8, 15), A(new Rgba(70, 50, 40)), 1.8f * k);
                // braids
                if (fi.Name.Length % 2 == 0) for (int i = 0; i < 4; i++) c.FillCircle(P(-6.6f - i * 0.3f, -2 - i * 2.3f), 1.4f * k, A(new Rgba(176, 84, 40).Darker(i % 2 == 0 ? 1 : 0.8f)));
                break;
            case Game.Harbour:
                if (steel) { Bowl(7.2f, 1.6f, 8.4f, Steel); c.FillPolygon(new[] { P(-12.6f, 3.6f), P(-4, 0.6f), P(4, 0.6f), P(12.6f, 3.6f), P(4, 2.8f), P(-4, 2.8f) }, A(DarkSteel)); c.Line(P(0, 10), P(-6, 5), A(Steel.Lighter(0.4f)), 1 * k); }
                else
                {
                    // a broad cocked hat with a gold edge and a feather in the side's colour
                    var felt = new Rgba(38, 42, 60);
                    c.FillPolygon(new[] { P(-13, 6.4f), P(-6, 2.4f), P(6, 2.4f), P(13, 5.4f), P(6.4f, 8.6f), P(3, 11), P(-3.6f, 11), P(-6.4f, 8.6f) }, halo);
                    c.FillPolygon(new[] { P(-12, 6.2f), P(-6, 3), P(6, 3), P(12, 5.4f), P(6, 8), P(3, 10.2f), P(-3.6f, 10.2f), P(-6, 8) }, A(felt));
                    c.Line(P(-12, 6.2f), P(-6, 3), A(RoofGold), 1.1f * k); c.Line(P(-6, 3), P(6, 3), A(RoofGold), 1.1f * k); c.Line(P(6, 3), P(12, 5.4f), A(RoofGold), 1.1f * k);
                    c.Line(P(-3, 6), P(-9, 12), A(own), 2.4f * k); c.Line(P(-9, 12), P(-13.6f, 11.4f), A(own.Lighter(0.3f)), 1.9f * k);
                }
                break;
            case Game.Northern:
                if (steel)
                {
                    // a spectacle helm with a mail curtain
                    Bowl(7.9f, 1, 8.2f, Steel); c.Line(P(-8, 1), P(8, 1), A(Knot), 1.5f * k); c.Line(P(0, 9.4f), P(2, 1), A(Knot), 1.3f * k);
                    c.Circle(P(4, -0.6f), 2 * k, A(DarkSteel), 1.1f * k); c.Line(P(7.4f, 1), P(7.8f, -3.6f), A(DarkSteel), 1.5f * k);
                    c.FillPolygon(new[] { P(-8, 1), P(-2, 1), P(-3, -7), P(-9.4f, -6.4f) }, A(DarkSteel.WithAlpha(0.85f)));
                }
                else { Bowl(7.6f, 2, 7.4f, Hide); for (int i = 0; i < 7; i++) c.FillCircle(P(-7.6f + i * 2.5f, 2), 2 * k, A(i % 2 == 0 ? FurLight : Fur)); c.FillCircle(P(-7, -2), 2.2f * k, A(Fur)); }
                // a plaited beard
                if (fi.Name.Length % 3 != 0) { var hair = (fi.Name.Length % 2 == 0 ? new Rgba(206, 146, 70) : new Rgba(150, 72, 36)); c.FillPolygon(new[] { P(0.5f, -3.6f), P(7.2f, -2.6f), P(6, -8.4f), P(4, -12.4f), P(1.6f, -8) }, A(hair)); c.Line(P(2.6f, -9.6f), P(5.6f, -9.4f), A(Knot), 1.1f * k); }
                break;
            default:
                if (steel)
                {
                    c.FillPolygon(new[] { P(-8.6f, 0.6f), P(-6.6f, 7), P(0, 11), P(0.6f, 16.6f), P(1.4f, 11), P(6.8f, 7), P(8.6f, 0.6f) }, halo);
                    c.FillPolygonGradient(new[] { P(-8, 1), P(-6, 6.8f), P(0, 10.2f), P(0.6f, 15.6f), P(1.4f, 10.2f), P(6.2f, 6.8f), P(8, 1) }, P(5, 8), A(Steel.Lighter(0.45f)), P(-6, 1), A(Steel.Darker(0.6f)));
                    c.Line(P(-8, 1), P(8, 1), A(RoofGold), 1.5f * k); c.FillPolygon(new[] { P(-8, 0.6f), P(-1, 0.6f), P(-3, -8), P(-9.6f, -7) }, A(DarkSteel.WithAlpha(0.85f)));
                }
                else
                {
                    // a wound turban, a jewel at the front and a tail down the back
                    var cloth = new Rgba(246, 238, 220);
                    c.Line(P(-6, 4), P(-10.6f, -3), A(cloth.Darker(0.8f)), 3.2f * k); c.Line(P(-10.6f, -3), P(-11.6f + MathF.Sin(g.Time * 5 + fi.X * 0.05f), -10), A(cloth.Darker(0.75f)), 2.6f * k);
                    c.FillEllipse(P(-0.4f, 6), 9.6f * k, 6 * k, halo); c.FillEllipse(P(-0.4f, 6), 8.7f * k, 5.2f * k, A(cloth.Darker(0.86f)));
                    c.Line(P(-7.6f, 4), P(5, 9), A(cloth), 2.6f * k); c.Line(P(-6.6f, 7.4f), P(6.8f, 5), A(cloth.Darker(0.93f)), 2.6f * k); c.Line(P(-7, 2.6f), P(7.4f, 2.8f), A(own), 1.8f * k);
                    c.FillCircle(P(5.4f, 6), 1.5f * k, A(RoofGold)); c.FillCircle(P(5.4f, 6), 0.8f * k, A(new Rgba(210, 40, 60)));
                }
                break;
        }
    }

    /// <summary>What villagers wear on their heads and carry, a hip's worth of detail.</summary>
    private static void DrawVillagerExtras(ICanvas c, Vec2 hip, int d, int culture, Rgba team)
    {
        void Smock(Rgba q) => c.FillPolygon(new[] { hip + V(-1.8f, -7), hip + V(1.8f, -7), hip + V(3, 2.4f), hip + V(-3, 2.4f) }, q);
        var hand = hip + V(d * 3, -2); var basket = new Rgba(150, 110, 60, 230);
        switch (culture)
        {
            case Game.Japanese: c.FillPolygon(new[] { hip + V(-4.5f, -10), hip + V(0, -14), hip + V(4.5f, -10) }, new Rgba(200, 170, 100, 240)); c.Line(hand, hand + V(0, 6), basket, 1); break;
            case Game.Highland: Smock(new Rgba(60, 94, 74, 245)); c.FillEllipse(hip + V(0, -11.6f), 3, 1.3f, new Rgba(44, 66, 122, 245)); c.FillRect(hip.X - d * 4.6f - 1.8f, hip.Y - 7, 3.6f, 5, basket); for (int k = 0; k < 3; k++) c.FillCircle(hip + V(-d * 4.6f - 1 + k, -7.4f), 0.9f, new Rgba(74, 54, 40, 245)); break;
            case Game.Harbour: Smock(White1); c.Line(hip + V(-2.4f, -4), hip + V(2.4f, -4), Navy, 1); c.Line(hip + V(-2.6f, -1), hip + V(2.6f, -1), Navy, 1); c.Line(hip + V(-4.4f, -11), hip + V(4.4f, -11), new Rgba(38, 42, 60, 245), 1.5f); c.FillCircle(hip + V(0, -12), 1.9f, new Rgba(38, 42, 60, 245)); for (int k = 0; k < 3; k++) { c.Line(hand + V(-2 + k * 2, 0), hand + V(-1.6f + k * 1.6f, 6), new Rgba(120, 130, 120, 210), 0.5f); c.Line(hand + V(-2, k * 2), hand + V(2, k * 2 + 0.6f), new Rgba(120, 130, 120, 210), 0.5f); } break;
            case Game.Northern: Smock(new Rgba(120, 78, 56, 245)); c.FillCircle(hip + V(-1.4f, -7), 1.5f, Fur); c.FillCircle(hip + V(1.4f, -7), 1.5f, FurLight); c.Line(hand + V(-d * 5, -1), hand + V(d * 3, -2), new Rgba(130, 90, 54, 245), 1.7f); break;
            case Game.Desert: Smock(new Rgba(244, 234, 210, 245)); c.Line(hip + V(-2.4f, -2), hip + V(2.4f, -2), team, 1.2f); c.FillEllipse(hip + V(0, -11.3f), 2.8f, 1.7f, White1); c.FillEllipse(hip + V(0, -14.6f), 1.7f, 2, new Rgba(178, 96, 62, 245)); break;
            default: Smock(Linen); c.Line(hand, hand + V(0, 6), basket, 1); break;
        }
    }
}
