namespace StickmanBattles.Core;

public readonly record struct Vec2(float X, float Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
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
    public ScaledCanvas(ICanvas inner, Vec2 origin, float scale) { _c = inner; _o = origin; _k = scale; }
    private Vec2 P(Vec2 p) => _o + (p - _o) * _k;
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
}
