using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>ICanvas on top of GDI+, scaling world units to pixels.</summary>
internal sealed class GdiCanvas : ICanvas, IDisposable
{
    private readonly Dictionary<(int, float), Pen> _pens = new();
    private readonly Dictionary<int, SolidBrush> _brushes = new();
    private readonly FontFamily _family;
    private readonly StringFormat _center = new() { Alignment = StringAlignment.Center };
    private readonly StringFormat _left = new() { Alignment = StringAlignment.Near };
    private Pen? _haloPen;

    public Graphics G { get; set; } = null!;
    public float Scale { get; set; } = 1f;

    public GdiCanvas()
    {
        _family = new FontFamily(GenericFontFamilies.SansSerif);
        try { _family = new FontFamily("Segoe UI"); } catch { }
    }

    private static int Argb(Rgba c) => (c.A << 24) | (c.R << 16) | (c.G << 8) | c.B;
    private PointF P(Vec2 v) => new(v.X * Scale, v.Y * Scale);

    private Pen Pen(Rgba c, float width)
    {
        var key = (Argb(c), width);
        if (!_pens.TryGetValue(key, out var pen))
        {
            if (_pens.Count > 2000) { foreach (var p in _pens.Values) p.Dispose(); _pens.Clear(); }
            pen = new Pen(Color.FromArgb(key.Item1), width * Scale)
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round,
            };
            _pens[key] = pen;
        }
        return pen;
    }

    private SolidBrush Brush(Rgba c)
    {
        int key = Argb(c);
        if (!_brushes.TryGetValue(key, out var b))
        {
            if (_brushes.Count > 2000) { foreach (var x in _brushes.Values) x.Dispose(); _brushes.Clear(); }
            b = new SolidBrush(Color.FromArgb(key));
            _brushes[key] = b;
        }
        return b;
    }

    public void Line(Vec2 a, Vec2 b, Rgba color, float width)
    {
        if (color.A == 0) return;
        G.DrawLine(Pen(color, width), P(a), P(b));
    }

    public void Circle(Vec2 c, float r, Rgba color, float width)
    {
        if (color.A == 0) return;
        G.DrawEllipse(Pen(color, width), (c.X - r) * Scale, (c.Y - r) * Scale, 2 * r * Scale, 2 * r * Scale);
    }

    public void FillCircle(Vec2 c, float r, Rgba color) => FillEllipse(c, r, r, color);

    public void FillEllipse(Vec2 c, float rx, float ry, Rgba color)
    {
        if (color.A == 0) return;
        G.FillEllipse(Brush(color), (c.X - rx) * Scale, (c.Y - ry) * Scale, 2 * rx * Scale, 2 * ry * Scale);
    }

    public void FillPolygon(Vec2[] pts, Rgba color)
    {
        if (color.A == 0) return;
        G.FillPolygon(Brush(color), pts.Select(P).ToArray());
    }

    public void FillRect(float x, float y, float w, float h, Rgba color)
    {
        if (color.A == 0 || w <= 0 || h <= 0) return;
        G.FillRectangle(Brush(color), x * Scale, y * Scale, w * Scale, h * Scale);
    }

    public void Text(string text, Vec2 pos, float size, Rgba color, bool centered)
    {
        if (color.A == 0) return;
        using var path = new GraphicsPath();
        path.AddString(text, _family, (int)FontStyle.Bold, size * Scale, P(pos), centered ? _center : _left);
        _haloPen ??= new Pen(Color.FromArgb(200, 255, 255, 255), 3f) { LineJoin = LineJoin.Round };
        _haloPen.Width = 2.6f * Scale;
        _haloPen.Color = Color.FromArgb(color.A * 200 / 255, 255, 255, 255);
        G.DrawPath(_haloPen, path);
        G.FillPath(Brush(color), path);
    }

    /// <summary>Call after changing Scale: cached pens hold pixel widths.</summary>
    public void ClearCache()
    {
        foreach (var p in _pens.Values) p.Dispose();
        _pens.Clear();
    }

    public void Dispose()
    {
        foreach (var p in _pens.Values) p.Dispose();
        foreach (var b in _brushes.Values) b.Dispose();
        _haloPen?.Dispose();
        _center.Dispose(); _left.Dispose();
    }
}
