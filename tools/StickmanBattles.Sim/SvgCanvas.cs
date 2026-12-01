using System.Globalization;
using System.Text;
using StickmanBattles.Core;

sealed class SvgCanvas(float scale) : ICanvas
{
    private readonly StringBuilder _sb = new();
    private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string C(Rgba c) => $"rgb({c.R},{c.G},{c.B})\" fill-opacity=\"{N(c.A / 255f)}\" stroke-opacity=\"{N(c.A / 255f)}";
    private string P(Vec2 v) => $"{N(v.X * scale)},{N(v.Y * scale)}";

    public void Line(Vec2 a, Vec2 b, Rgba c, float w) =>
        _sb.Append($"<line x1=\"{N(a.X * scale)}\" y1=\"{N(a.Y * scale)}\" x2=\"{N(b.X * scale)}\" y2=\"{N(b.Y * scale)}\" stroke=\"{C(c)}\" stroke-width=\"{N(w * scale)}\" stroke-linecap=\"round\"/>\n");
    public void Circle(Vec2 c, float r, Rgba col, float w) =>
        _sb.Append($"<circle cx=\"{N(c.X * scale)}\" cy=\"{N(c.Y * scale)}\" r=\"{N(r * scale)}\" fill=\"none\" stroke=\"{C(col)}\" stroke-width=\"{N(w * scale)}\"/>\n");
    public void FillCircle(Vec2 c, float r, Rgba col) =>
        _sb.Append($"<circle cx=\"{N(c.X * scale)}\" cy=\"{N(c.Y * scale)}\" r=\"{N(r * scale)}\" fill=\"{C(col)}\"/>\n");
    public void FillEllipse(Vec2 c, float rx, float ry, Rgba col) =>
        _sb.Append($"<ellipse cx=\"{N(c.X * scale)}\" cy=\"{N(c.Y * scale)}\" rx=\"{N(rx * scale)}\" ry=\"{N(ry * scale)}\" fill=\"{C(col)}\"/>\n");
    public void FillPolygon(Vec2[] pts, Rgba col) =>
        _sb.Append($"<polygon points=\"{string.Join(" ", pts.Select(P))}\" fill=\"{C(col)}\"/>\n");
    public void FillRect(float x, float y, float w, float h, Rgba col) =>
        _sb.Append($"<rect x=\"{N(x * scale)}\" y=\"{N(y * scale)}\" width=\"{N(w * scale)}\" height=\"{N(h * scale)}\" fill=\"{C(col)}\"/>\n");
    public void Text(string text, Vec2 pos, float size, Rgba col, bool centered)
    {
        string anchor = centered ? "middle" : "start";
        string t = System.Security.SecurityElement.Escape(text);
        string common = $"x=\"{N(pos.X * scale)}\" y=\"{N((pos.Y + size) * scale)}\" font-family=\"Segoe UI, Arial, sans-serif\" font-weight=\"bold\" font-size=\"{N(size * scale)}\" text-anchor=\"{anchor}\"";
        _sb.Append($"<text {common} fill=\"none\" stroke=\"white\" stroke-opacity=\"{N(col.A / 255f * 0.8f)}\" stroke-width=\"{N(2.5f * scale)}\" stroke-linejoin=\"round\">{t}</text>\n");
        _sb.Append($"<text {common} fill=\"{C(col)}\">{t}</text>\n");
    }
    public string Finish(float w, float h) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(w * scale)}\" height=\"{N(h * scale)}\">\n{_sb}</svg>";
}

