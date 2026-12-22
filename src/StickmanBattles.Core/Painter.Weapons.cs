namespace StickmanBattles.Core;

/// <summary>v5 weapons: the enchanted set and the eras pack (WW1, WW2, modern). Guns look the part but stay cartoony.</summary>
public static partial class Painter
{
    private static readonly Rgba Gunmetal = new(58, 60, 66);
    private static readonly Rgba Polymer = new(38, 40, 44);
    private static readonly Rgba Olive = new(92, 100, 60);
    private static readonly Rgba Brass = new(200, 160, 60);

    private static void DrawWeaponV5(ICanvas c, Fighter f, Vec2 hand, Vec2 wd, Vec2 edge, float alpha, float k, float time, float t, float baseAng)
    {
        Rgba S(Rgba x) => x.WithAlpha(alpha);
        void L(Vec2 a, Vec2 b, Rgba col, float w) { c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), (w + 2.4f) * k); c.Line(a, b, S(col), w * k); }
        var down = edge.Y > 0 ? edge : edge * -1;
        float glowK = c.Rich ? 1 : 0;

        switch (f.Weapon.Shape)
        {
            case WeaponShape.FrostBlade:
            {
                c.Line(hand - wd * 4, hand + wd * 2, S(new Rgba(60, 80, 110)), 3 * k);
                c.Line(hand + wd * 3 + edge * 5, hand + wd * 3 - edge * 5, S(new Rgba(150, 200, 240)), 2.2f * k);
                var tip = hand + wd * 31;
                var blade = new[] { hand + wd * 4 + edge * 2.4f, tip, hand + wd * 4 - edge * 2.4f, hand + wd * 14 - edge * 3.4f };
                c.FillPolygon(new[] { hand + wd * 3 + edge * 4f, tip + wd * 2, hand + wd * 3 - edge * 4f }, Halo.WithAlpha(alpha * 0.7f));
                c.FillPolygon(blade, S(new Rgba(175, 225, 255)));
                c.Line(hand + wd * 5, tip - wd * 3, S(new Rgba(240, 250, 255)), 1 * k);
                if (glowK > 0) c.Glow(hand + wd * 18, 18 * k, new Rgba(140, 210, 255, (byte)(70 * alpha)));
                break;
            }
            case WeaponShape.StormHammer:
            {
                L(hand - wd * 8, hand + wd * 30, new Rgba(70, 60, 55), 3f);
                var h = hand + wd * 31;
                var head = new[] { h + edge * 9 - wd * 5, h + edge * 9 + wd * 5, h - edge * 9 + wd * 5, h - edge * 9 - wd * 5 };
                c.FillPolygon(head, S(new Rgba(95, 105, 130)));
                c.Line(h + edge * 9 - wd * 5, h + edge * 9 + wd * 5, S(new Rgba(150, 160, 185)), 1.6f * k);
                float crackle = MathF.Sin(time * 23 + f.X) > 0.3f ? 1 : 0.4f;
                c.FillCircle(h, 2.6f * k, new Rgba(160, 210, 255).WithAlpha(alpha * crackle));
                if (glowK > 0) c.Glow(h, 16 * k, new Rgba(120, 180, 255, (byte)(90 * alpha * crackle)));
                if (crackle > 0.5f) c.Line(h + edge * 9, h + edge * 13 + wd * 3, S(new Rgba(200, 230, 255)), 1 * k);
                break;
            }
            case WeaponShape.VineWhip:
            {
                L(hand - wd * 3, hand + wd * 9, new Rgba(90, 60, 30), 2.6f);
                float ext = f.State switch
                {
                    FState.Strike => MathUtil.EaseOut(t),
                    FState.Recover when !f.IsKick && f.Attack != AttackKind.Bash => 1 - MathUtil.EaseOut(t),
                    _ => 0,
                };
                float length = MathUtil.Lerp(28, 104, ext) * k;
                int n = 10;
                var pt = hand + wd * 9;
                float droop = 1 - ext;
                var vine = new Rgba(60, 130, 45);
                for (int i = 0; i < n; i++)
                {
                    float u = (i + 1f) / n;
                    float ang = MathUtil.Lerp(baseAng, MathF.PI / 2 + f.Facing * -0.4f, droop * u) + MathF.Sin(time * 5 + i) * 0.15f * droop;
                    var next = pt + Vec2.Polar(ang, length / n);
                    c.Line(pt, next, Halo.WithAlpha(alpha * 0.6f), (3.6f - 1.6f * u) * k);
                    c.Line(pt, next, S(vine), (2.2f - 1f * u) * k);
                    if (i % 3 == 1) c.FillEllipse(next + Vec2.Polar(ang + 1.2f, 2.5f * k), 2.6f * k, 1.4f * k, S(new Rgba(100, 180, 70)));
                    pt = next;
                }
                break;
            }
            case WeaponShape.SunSpear:
                if (f.Loaded)
                {
                    L(hand - wd * 18, hand + wd * 22, new Rgba(220, 180, 80), 1.9f);
                    var tip = hand + wd * 22;
                    c.FillPolygon(new[] { tip + edge * 2.6f, tip + wd * 9, tip - edge * 2.6f }, S(new Rgba(255, 220, 90)));
                    if (glowK > 0) { c.Additive(true); c.Glow(tip + wd * 4, 14 * k, new Rgba(255, 210, 90, (byte)(150 * alpha))); c.Additive(false); }
                    else c.FillCircle(tip + wd * 4, 5 * k, new Rgba(255, 230, 120, (byte)(80 * alpha)));
                }
                break;
            case WeaponShape.ShadowDaggers:
            {
                var dark = new Rgba(45, 30, 65);
                L(hand - wd * 3, hand + wd * 17, dark, 2.6f);
                c.Line(hand + wd * 5, hand + wd * 17, S(new Rgba(170, 110, 230)), 0.9f * k);
                c.Line(hand + wd * 2 + edge * 3, hand + wd * 2 - edge * 3, S(DarkSteel), 2 * k);
                if (glowK > 0) c.Glow(hand + wd * 10, 13 * k, new Rgba(120, 60, 180, (byte)(80 * alpha)));
                break;
            }
            case WeaponShape.MeteorStaff:
            {
                L(hand - wd * 14, hand + wd * 28, new Rgba(80, 50, 35), 2.8f);
                c.Line(hand + wd * 26 + edge * 4, hand + wd * 30, S(new Rgba(80, 50, 35)), 1.6f * k);
                c.Line(hand + wd * 26 - edge * 4, hand + wd * 30, S(new Rgba(80, 50, 35)), 1.6f * k);
                float charge = f.Loaded ? 1 : 0.35f + 0.65f * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime));
                var rock = hand + wd * 36 + new Vec2(0, MathF.Sin(time * 3 + f.X) * 1.5f);
                if (glowK > 0) { c.Additive(true); c.Glow(rock, 16 * k * charge, new Rgba(255, 120, 30, (byte)(160 * alpha))); c.Additive(false); }
                c.FillCircle(rock, (6 + MathF.Sin(time * 9) * 1f) * k * charge, new Rgba(255, 130, 30).WithAlpha(alpha * 0.35f));
                c.FillCircle(rock, 4.2f * k, S(new Rgba(95, 65, 50)));
                c.FillCircle(rock + new Vec2(-1, -1) * k, 1.6f * k, S(new Rgba(255, 170, 60)));
                break;
            }

            // -------------------------------------------------- eras pack
            case WeaponShape.BoltRifle:
            {
                var wood = new Rgba(120, 72, 36);
                c.FillPolygon(new[] { hand - wd * 14 + down * 1, hand - wd * 14 + down * 6, hand - wd * 2 + down * 2.5f, hand + wd * 16 + down * 1.5f, hand + wd * 16 - down * 1, hand - wd * 2 - down * 1 },
                    S(wood));
                L(hand + wd * 2 - down * 1.2f, hand + wd * 32 - down * 1.2f, Gunmetal, 1.9f);       // barrel
                c.Line(hand + wd * 2 - down * 2.5f, hand + wd * 1 - down * 5, S(Gunmetal), 1.4f * k);  // bolt handle
                c.FillCircle(hand + wd * 1 - down * 5, 1.2f * k, S(Gunmetal));
                c.Line(hand + wd * 28 - down * 1.5f, hand + wd * 28 - down * 3.5f, S(Gunmetal), 1 * k); // front sight
                break;
            }
            case WeaponShape.TrenchClub:
            {
                L(hand - wd * 4, hand + wd * 22, new Rgba(110, 75, 40), 3f);
                c.Line(hand + wd * 12, hand + wd * 24, S(new Rgba(110, 75, 40)), 4.6f * k);
                for (int i = 0; i < 4; i++)
                {
                    var p = hand + wd * (14 + i * 3);
                    c.FillCircle(p + edge * 2.6f, 1.1f * k, S(DarkSteel));
                    c.FillCircle(p - edge * 2.6f, 1.1f * k, S(DarkSteel));
                }
                break;
            }
            case WeaponShape.StickGrenade:
                if (f.Loaded) DrawStickGrenade(c, hand - wd * 2, wd, edge, alpha, k);
                break;
            case WeaponShape.DrumSmg:
            {
                var wood = new Rgba(120, 72, 36);
                L(hand - wd * 12 + down * 2, hand - wd * 2 + down * 0.5f, wood, 3.2f);           // stock
                L(hand - wd * 3, hand + wd * 14, Gunmetal, 3.4f);                               // receiver
                c.Line(hand + wd * 14, hand + wd * 20, S(Gunmetal), 1.8f * k);                  // barrel
                c.Line(hand + wd * 10 + down * 2, hand + wd * 13 + down * 5, S(wood), 2.4f * k); // front grip
                c.FillCircle(hand + wd * 5 + down * 5, 4.4f * k, Halo.WithAlpha(alpha * 0.6f));
                c.FillCircle(hand + wd * 5 + down * 5, 3.6f * k, S(Gunmetal.Lighter(0.1f)));    // drum
                c.FillCircle(hand + wd * 5 + down * 5, 1.2f * k, S(Gunmetal));
                break;
            }
            case WeaponShape.Flamethrower:
            {
                L(hand - wd * 6, hand + wd * 22, Olive, 3f);
                c.Line(hand + wd * 22, hand + wd * 26, S(Gunmetal), 2.4f * k);
                c.FillEllipse(hand + wd * 2 + down * 6, 6 * k, 3.4f * k, S(new Rgba(150, 40, 30)));   // fuel tank
                c.Line(hand + wd * 2 + down * 6, hand - wd * 4 + down * 2, S(Polymer), 1.2f * k);       // hose
                // pilot flame
                float fl = 0.7f + 0.3f * MathF.Sin(time * 31 + f.X);
                c.FillCircle(hand + wd * 28, 2.2f * k * fl, new Rgba(120, 170, 255).WithAlpha(alpha * 0.8f));
                c.FillCircle(hand + wd * 29, 1.2f * k, new Rgba(255, 220, 140).WithAlpha(alpha));
                break;
            }
            case WeaponShape.Bazooka:
            {
                var a = hand - wd * 22 - down * 4;
                var b = hand + wd * 20 - down * 4;
                c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), 8.4f * k);
                if (c.Rich) c.LineGradient(a, b, S(Olive.Darker(0.85f)), S(Olive.Lighter(0.15f)), 6.4f * k);
                else c.Line(a, b, S(Olive), 6.4f * k);
                c.Line(a, a - wd * 2, S(Gunmetal), 7.4f * k);
                c.Line(b, b + wd * 2, S(Gunmetal), 7.4f * k);
                c.Line(hand, hand - down * 3, S(Gunmetal), 2 * k);                                // grip
                c.Line(hand + wd * 6 - down * 7, hand + wd * 10 - down * 9, S(Gunmetal), 1.4f * k); // sight
                if (f.Loaded) c.FillPolygon(new[] { b + wd * 2 + edge * 2.4f, b + wd * 7, b + wd * 2 - edge * 2.4f }, S(Olive.Darker(0.7f)));
                break;
            }
            case WeaponShape.ModernRifle:
            {
                L(hand - wd * 13 + down * 1.5f, hand - wd * 2, Polymer, 3.4f);                    // stock
                L(hand - wd * 3 - down * 0.5f, hand + wd * 16 - down * 0.5f, Polymer, 3.6f);       // receiver
                c.Line(hand + wd * 16, hand + wd * 26, S(Gunmetal), 1.6f * k);                    // barrel
                c.Line(hand + wd * 4 + down * 1.5f, hand + wd * 6 + down * 7, S(Polymer), 2.8f * k); // magazine
                c.Line(hand + wd * 1 - down * 4, hand + wd * 9 - down * 4, S(Polymer), 2.4f * k);  // optic
                c.FillCircle(hand + wd * 9 - down * 4, 1 * k, new Rgba(220, 60, 50).WithAlpha(alpha)); // red dot
                break;
            }
            case WeaponShape.Baton:
            {
                L(hand - wd * 6, hand + wd * 24, Polymer, 2.8f);
                c.Line(hand + wd * 2, hand + wd * 2 + down * 5 + wd * 2, S(Polymer), 2.4f * k); // side handle
                break;
            }
            case WeaponShape.ServicePistol:
            {
                L(hand, hand + down * 6 - wd * 1.5f, Polymer, 2.6f);
                L(hand - wd * 2 - down * 1.5f, hand + wd * 11 - down * 1.5f, Gunmetal, 3.2f);
                c.Line(hand + wd * 10 - down * 3, hand + wd * 10 - down * 3.8f, S(Gunmetal), 0.8f * k);
                break;
            }
            default: DrawWeaponAges(c, f, hand, wd, edge, alpha, k, time); break;
        }
        // Frozen solid: an icy sheen over the weapon hand.
        if (f.FrozenUntil > 0 && f.State == FState.Stunned) c.FillCircle(hand, 4 * k, new Rgba(190, 230, 255, (byte)(120 * alpha)));
    }

    private static void DrawStickGrenade(ICanvas c, Vec2 hand, Vec2 wd, Vec2 edge, float alpha, float k)
    {
        c.Line(hand - wd * 2, hand + wd * 12, Halo.WithAlpha(alpha * 0.8f), 4.2f * k);
        c.Line(hand - wd * 2, hand + wd * 12, new Rgba(150, 110, 60).WithAlpha(alpha), 2.2f * k);
        var head = hand + wd * 15;
        c.FillPolygon(new[] { head - wd * 3 + edge * 4, head + wd * 4 + edge * 4, head + wd * 4 - edge * 4, head - wd * 3 - edge * 4 }, Olive.Darker(0.8f).WithAlpha(alpha));
    }

    /// <summary>Era rounds, flame gouts, rockets, grenades and sun spears in flight. Returns false if it's not one of ours.</summary>
    private static bool DrawProjectileV5(ICanvas c, Projectile p, float time)
    {
        var d = p.Vel.Normalized;
        switch (p.Kind)
        {
            case WeaponShape.Musket or WeaponShape.Blunderbuss or WeaponShape.Flintlock:
            {
                // a lead ball with a short smoky trail
                float r = p.Kind == WeaponShape.Blunderbuss ? 1.5f : 2.2f;
                c.Line(p.Pos - d * 22, p.Pos, new Rgba(225, 222, 214, 110), 2.4f);
                c.FillCircle(p.Pos, r + 0.8f, Halo); c.FillCircle(p.Pos, r, new Rgba(70, 72, 80));
                return true;
            }
            case WeaponShape.RivetGun:
                c.Line(p.Pos - d * 14, p.Pos, new Rgba(255, 170, 80, 150), 1.8f);
                c.Line(p.Pos - d * 4, p.Pos, Brass, 2.2f); c.FillCircle(p.Pos, 1.7f, new Rgba(255, 220, 150));
                return true;
            case WeaponShape.BoltRifle or WeaponShape.DrumSmg or WeaponShape.ModernRifle or WeaponShape.ServicePistol:
            {
                float len = p.Kind == WeaponShape.BoltRifle ? 34 : p.Kind == WeaponShape.ServicePistol ? 16 : 24;
                if (c.Rich) c.LineGradient(p.Pos - d * len, p.Pos, new Rgba(255, 220, 140, 0), new Rgba(255, 230, 160, 220), 2.2f);
                else c.Line(p.Pos - d * len, p.Pos, new Rgba(255, 225, 150, 150), 1.8f);
                c.FillCircle(p.Pos, 1.4f, new Rgba(255, 250, 220));
                return true;
            }
            case WeaponShape.Flamethrower:
            {
                float age = 1 - MathUtil.Clamp01(p.Life / 0.42f);
                float r = 4 + age * 12;
                var col = age < 0.3f ? new Rgba(255, 230, 140) : age < 0.65f ? new Rgba(255, 150, 40) : new Rgba(200, 70, 30);
                byte a = (byte)(230 * (1 - age * 0.7f));
                if (c.Rich)
                {
                    c.Additive(true);
                    c.Glow(p.Pos, r * 1.8f, col.WithAlpha(a / 400f));
                    c.Additive(false);
                }
                c.FillCircle(p.Pos, r, col.WithAlpha(a / 255f * 0.75f));
                c.FillCircle(p.Pos + new Vec2(MathF.Sin(time * 40 + p.Pos.X) * 2, -r * 0.3f), r * 0.55f, new Rgba(255, 240, 170, (byte)(a * 0.7f)));
                return true;
            }
            case WeaponShape.Bazooka:
            {
                var n = new Vec2(-d.Y, d.X);
                var tail = p.Pos - d * 14;
                float fl = 0.7f + 0.3f * MathF.Sin(time * 50);
                if (c.Rich) { c.Additive(true); c.Glow(tail - d * 4, 12 * fl, new Rgba(255, 170, 60, 170)); c.Additive(false); }
                c.FillPolygon(new[] { tail - d * 2 + n * 2, tail - d * (10 * fl + 4), tail - d * 2 - n * 2 }, new Rgba(255, 190, 70, 230));
                c.Line(tail, p.Pos, Halo, 6.4f);
                c.Line(tail, p.Pos, Olive.Darker(0.75f), 4.4f);
                c.FillPolygon(new[] { p.Pos + n * 2.2f, p.Pos + d * 6, p.Pos - n * 2.2f }, Olive.Darker(0.6f));
                c.Line(tail + n * 4, tail - n * 4, Gunmetal, 1.4f);
                return true;
            }
            case WeaponShape.StickGrenade:
            {
                var wd = Vec2.Polar(p.Spin, 1);
                DrawStickGrenade(c, p.Pos - wd * 8, wd, new Vec2(-wd.Y, wd.X), 1, 1);
                return true;
            }
            case WeaponShape.SunSpear:
                DrawArrow(c, p.Pos, MathF.Atan2(p.Vel.Y, p.Vel.X), WeaponShape.Javelin, 1f);
                if (c.Rich) { c.Additive(true); c.Glow(p.Pos, 16, new Rgba(255, 210, 90, 170)); c.Additive(false); }
                else c.FillCircle(p.Pos, 5, new Rgba(255, 230, 120, 110));
                return true;
        }
        return false;
    }
}
