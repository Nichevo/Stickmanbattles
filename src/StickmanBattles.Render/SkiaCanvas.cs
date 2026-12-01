using SkiaSharp;
using StickmanBattles.Core;

namespace StickmanBattles.Render;

/// <summary>
/// ICanvas on SkiaSharp: antialiased, with real gradients, glows, soft shadows and additive light.
/// Much faster than GDI+ for this kind of drawing. Coordinates are world units, scaled to pixels.
/// </summary>
public sealed class SkiaCanvas : ICanvas, IDisposable
{
    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    private readonly SKPaint _text = new() { IsAntialias = true };
    private readonly SKPaint _halo = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round };
    private readonly SKPath _path = new();
    private readonly Dictionary<float, SKMaskFilter> _blurs = new();
    private SKBlendMode _blend = SKBlendMode.SrcOver;

    public SKCanvas C { get; set; } = null!;
    public float Scale { get; set; } = 1f;
    public bool Rich => true;

    public SkiaCanvas()
    {
        var face = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;
        _text.Typeface = face; _halo.Typeface = face;
    }

    private static SKColor Col(Rgba c) => new(c.R, c.G, c.B, c.A);
    private SKPoint P(Vec2 v) => new(v.X * Scale, v.Y * Scale);

    private SKPaint Fill(Rgba c) { _fill.Shader = null; _fill.MaskFilter = null; _fill.Color = Col(c); _fill.BlendMode = _blend; return _fill; }

    public void Line(Vec2 a, Vec2 b, Rgba color, float width)
    {
        if (color.A == 0) return;
        _stroke.Shader = null; _stroke.Color = Col(color); _stroke.StrokeWidth = Math.Max(0.5f, width * Scale); _stroke.BlendMode = _blend;
        C.DrawLine(P(a), P(b), _stroke);
    }

    public void LineGradient(Vec2 a, Vec2 b, Rgba c0, Rgba c1, float width)
    {
        if (c0.A == 0 && c1.A == 0) return;
        using var sh = SKShader.CreateLinearGradient(P(a), P(b), new[] { Col(c0), Col(c1) }, SKShaderTileMode.Clamp);
        _stroke.Shader = sh; _stroke.StrokeWidth = Math.Max(0.5f, width * Scale); _stroke.BlendMode = _blend;
        C.DrawLine(P(a), P(b), _stroke);
        _stroke.Shader = null;
    }

    public void Circle(Vec2 c, float r, Rgba color, float width)
    {
        if (color.A == 0) return;
        _stroke.Shader = null; _stroke.Color = Col(color); _stroke.StrokeWidth = Math.Max(0.5f, width * Scale); _stroke.BlendMode = _blend;
        C.DrawCircle(P(c), r * Scale, _stroke);
    }

    public void FillCircle(Vec2 c, float r, Rgba color) { if (color.A != 0) C.DrawCircle(P(c), r * Scale, Fill(color)); }

    public void FillEllipse(Vec2 c, float rx, float ry, Rgba color)
    {
        if (color.A == 0) return;
        var p = P(c);
        C.DrawOval(p.X, p.Y, rx * Scale, ry * Scale, Fill(color));
    }

    private SKPath Poly(Vec2[] pts)
    {
        _path.Reset();
        if (pts.Length == 0) return _path;
        _path.MoveTo(P(pts[0]));
        for (int i = 1; i < pts.Length; i++) _path.LineTo(P(pts[i]));
        _path.Close();
        return _path;
    }

    public void FillPolygon(Vec2[] pts, Rgba color) { if (color.A != 0 && pts.Length > 2) C.DrawPath(Poly(pts), Fill(color)); }

    public void FillPolygonGradient(Vec2[] pts, Vec2 p0, Rgba c0, Vec2 p1, Rgba c1)
    {
        if (pts.Length < 3) return;
        using var sh = SKShader.CreateLinearGradient(P(p0), P(p1), new[] { Col(c0), Col(c1) }, SKShaderTileMode.Clamp);
        var f = Fill(c0); f.Shader = sh; f.Color = SKColors.White;
        C.DrawPath(Poly(pts), f);
        f.Shader = null;
    }

    public void FillRect(float x, float y, float w, float h, Rgba color)
    {
        if (color.A != 0) C.DrawRect(x * Scale, y * Scale, w * Scale, h * Scale, Fill(color));
    }

    public void FillCircleShaded(Vec2 c, float r, Vec2 light, Rgba hi, Rgba mid, Rgba lo)
    {
        var pc = P(c);
        using var sh = SKShader.CreateTwoPointConicalGradient(P(light), 0, pc, r * Scale * 1.05f,
            new[] { Col(hi), Col(mid), Col(lo) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
        var f = Fill(mid); f.Shader = sh; f.Color = SKColors.White;
        C.DrawCircle(pc, r * Scale, f);
        f.Shader = null;
    }

    public void Glow(Vec2 c, float r, Rgba color)
    {
        if (color.A == 0 || r <= 0) return;
        var pc = P(c);
        using var sh = SKShader.CreateRadialGradient(pc, r * Scale, new[] { Col(color), Col(color.WithAlpha(0.35f)), Col(color with { A = 0 }) }, new[] { 0f, 0.4f, 1f }, SKShaderTileMode.Clamp);
        var f = Fill(color); f.Shader = sh; f.Color = SKColors.White;
        C.DrawCircle(pc, r * Scale, f);
        f.Shader = null;
    }

    public void SoftEllipse(Vec2 c, float rx, float ry, Rgba color)
    {
        if (color.A == 0) return;
        float sigma = MathF.Round(Math.Max(1, ry * Scale * 0.6f), 1);
        if (!_blurs.TryGetValue(sigma, out var mf)) { mf = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma); if (_blurs.Count < 64) _blurs[sigma] = mf; }
        var f = Fill(color); f.MaskFilter = mf;
        var p = P(c);
        C.DrawOval(p.X, p.Y, rx * Scale, ry * Scale, f);
        f.MaskFilter = null;
        if (!_blurs.ContainsValue(mf)) mf.Dispose();
    }

    public void Additive(bool on) => _blend = on ? SKBlendMode.Plus : SKBlendMode.SrcOver;

    public void Text(string text, Vec2 pos, float size, Rgba color, bool centered)
    {
        if (string.IsNullOrEmpty(text) || color.A == 0) return;
        float px = Math.Max(6, size * Scale);
        _text.TextSize = px; _halo.TextSize = px;
        _text.Color = Col(color);
        _text.TextAlign = _halo.TextAlign = centered ? SKTextAlign.Center : SKTextAlign.Left;
        var p = P(pos);
        float y = p.Y + px * 0.9f;
        // a soft dark halo for light text, a light one for dark text, so it reads on any wallpaper
        bool dark = color.R * 0.3 + color.G * 0.59 + color.B * 0.11 < 110;
        _halo.Color = dark ? new SKColor(255, 255, 255, (byte)(color.A * 0.8f)) : new SKColor(0, 0, 0, (byte)(color.A * 0.55f));
        _halo.StrokeWidth = Math.Max(2, px * 0.22f);
        C.DrawText(text, p.X, y, _halo);
        C.DrawText(text, p.X, y, _text);
    }

    public void Dispose()
    {
        _fill.Dispose(); _stroke.Dispose(); _text.Dispose(); _halo.Dispose(); _path.Dispose();
        foreach (var b in _blurs.Values) b.Dispose();
    }
}
