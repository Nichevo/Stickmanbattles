namespace StickmanBattles.Core;

public readonly record struct Vec2(float X, float Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator /(Vec2 a, float s) => new(a.X / s, a.Y / s);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public float Length => MathF.Sqrt(X * X + Y * Y);
    public Vec2 Normalized => Length < 1e-5f ? new Vec2(0, 0) : this * (1f / Length);
    public static Vec2 Polar(float angle, float len) => new(MathF.Cos(angle) * len, MathF.Sin(angle) * len);
    public Vec2 Rotate(float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new(X * c - Y * s, X * s + Y * c);
    }
    public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => a + (b - a) * t;
}

public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    public Rgba WithAlpha(float alphaMul) => this with { A = (byte)Math.Clamp(A * alphaMul, 0, 255) };
    public Rgba Darker(float f) => new((byte)(R * f), (byte)(G * f), (byte)(B * f), A);
    public Rgba Lighter(float f) => new((byte)(R + (255 - R) * f), (byte)(G + (255 - G) * f), (byte)(B + (255 - B) * f), A);
    public static Rgba Mix(Rgba a, Rgba b, float t) => new((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), (byte)(a.A + (b.A - a.A) * t));
    public static readonly Rgba White = new(255, 255, 255);
    public static readonly Rgba Black = new(0, 0, 0);
}

/// <summary>Drawing surface. Coordinates are in world units; the implementation scales them to pixels.</summary>
public interface ICanvas
{
    void Line(Vec2 a, Vec2 b, Rgba color, float width);
    void Circle(Vec2 c, float r, Rgba color, float width);
    void FillCircle(Vec2 c, float r, Rgba color);
    void FillEllipse(Vec2 c, float rx, float ry, Rgba color);
    void FillPolygon(Vec2[] pts, Rgba color);
    void FillRect(float x, float y, float w, float h, Rgba color);
    /// <summary>Draws text with a light halo so it reads on any wallpaper. pos is the top (center if centered) of the text.</summary>
    void Text(string text, Vec2 pos, float size, Rgba color, bool centered);

    // ---- richer drawing for the v5 look. Canvases that can't do these fall back to flat shapes.

    /// <summary>True if the gradient, glow and blend calls below really draw as described.</summary>
    bool Rich => false;
    /// <summary>A polygon shaded with a linear gradient from c0 at p0 to c1 at p1.</summary>
    void FillPolygonGradient(Vec2[] pts, Vec2 p0, Rgba c0, Vec2 p1, Rgba c1) => FillPolygon(pts, Rgba.Mix(c0, c1, 0.5f));
    /// <summary>A ball lit from 'light' (a point near the edge): bright there, dark on the far side.</summary>
    void FillCircleShaded(Vec2 c, float r, Vec2 light, Rgba hi, Rgba mid, Rgba lo) => FillCircle(c, r, mid);
    /// <summary>A soft round glow: color at the centre fading to nothing at radius r.</summary>
    void Glow(Vec2 c, float r, Rgba color) => FillCircle(c, r * 0.45f, color.WithAlpha(0.45f));
    /// <summary>A blurred ellipse (soft shadows).</summary>
    void SoftEllipse(Vec2 c, float rx, float ry, Rgba color) => FillEllipse(c, rx, ry, color);
    /// <summary>Additive blending on or off (light, sparks and fire add up and brighten).</summary>
    void Additive(bool on) { }
    /// <summary>A line whose colour runs from c0 at a to c1 at b.</summary>
    void LineGradient(Vec2 a, Vec2 b, Rgba c0, Rgba c1, float width) => Line(a, b, Rgba.Mix(c0, c1, 0.5f), width);
}

public static class MathUtil
{
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Clamp01(float t) => Math.Clamp(t, 0f, 1f);
    public static float EaseOut(float t) { t = Clamp01(t); return 1 - (1 - t) * (1 - t); }
    public static float EaseIn(float t) { t = Clamp01(t); return t * t; }
    public static float Range(this Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
}

/// <summary>Draws through another canvas, scaled about a point. Used to make animals bigger without redoing their shapes.</summary>
public sealed class ScaledCanvas : ICanvas
{
    private readonly ICanvas _c;
    private readonly Vec2 _o;
    private readonly float _k;
    private readonly Vec2 _shift;
    public ScaledCanvas(ICanvas inner, Vec2 origin, float scale, Vec2 shift = default) { _c = inner; _o = origin; _k = scale; _shift = shift; }
    private Vec2 P(Vec2 p) => _o + (p - _o) * _k + _shift;
    public void Line(Vec2 a, Vec2 b, Rgba color, float width) => _c.Line(P(a), P(b), color, width * _k);
    public void Circle(Vec2 c, float r, Rgba color, float width) => _c.Circle(P(c), r * _k, color, width * _k);
    public void FillCircle(Vec2 c, float r, Rgba color) => _c.FillCircle(P(c), r * _k, color);
    public void FillEllipse(Vec2 c, float rx, float ry, Rgba color) => _c.FillEllipse(P(c), rx * _k, ry * _k, color);
    public void FillPolygon(Vec2[] pts, Rgba color) => _c.FillPolygon(pts.Select(P).ToArray(), color);
    public void FillRect(float x, float y, float w, float h, Rgba color)
    {
        var p = P(new Vec2(x, y));
        _c.FillRect(p.X, p.Y, w * _k, h * _k, color);
    }
    public void Text(string text, Vec2 pos, float size, Rgba color, bool centered) => _c.Text(text, P(pos), size * _k, color, centered);
    public bool Rich => _c.Rich;
    public void FillPolygonGradient(Vec2[] pts, Vec2 p0, Rgba c0, Vec2 p1, Rgba c1) => _c.FillPolygonGradient(pts.Select(P).ToArray(), P(p0), c0, P(p1), c1);
    public void FillCircleShaded(Vec2 c, float r, Vec2 light, Rgba hi, Rgba mid, Rgba lo) => _c.FillCircleShaded(P(c), r * _k, P(light), hi, mid, lo);
    public void Glow(Vec2 c, float r, Rgba color) => _c.Glow(P(c), r * _k, color);
    public void SoftEllipse(Vec2 c, float rx, float ry, Rgba color) => _c.SoftEllipse(P(c), rx * _k, ry * _k, color);
    public void Additive(bool on) => _c.Additive(on);
    public void LineGradient(Vec2 a, Vec2 b, Rgba c0, Rgba c1, float width) => _c.LineGradient(P(a), P(b), c0, c1, width * _k);
}
