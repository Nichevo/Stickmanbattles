namespace StickmanBattles.Core;

/// <summary>
/// A one-way platform: fighters can jump up through it and stand on top.
/// Height is measured up from the arena floor; Left/Right in world units.
/// </summary>
public sealed record Platform(float Left, float Right, float Height, bool Drawn, string Label = "")
{
    public bool Covers(float x, float margin = 0) => x >= Left - margin && x <= Right + margin;
    public float Width => Right - Left;
    public float Center => (Left + Right) / 2;
}

/// <summary>
/// Finds a route between platforms. Each hop is either a jump up (limited height) or a drop down.
/// Ground is platform 0 and spans the whole arena.
/// </summary>
public static class Navigator
{
    public const float MaxJumpUp = 230f;
    public const float MaxGap = 170f;

    public static bool CanHop(Platform from, Platform to)
    {
        float gap = Math.Max(0, Math.Max(to.Left - from.Right, from.Left - to.Right));
        if (gap > MaxGap) return false;
        float dh = to.Height - from.Height;
        if (dh <= MaxJumpUp) return true;
        // Too high to jump, but the side of a window can be climbed.
        return ClimbX(from, to, from.Center) is not null;
    }

    /// <summary>Where to climb the side of window ledge 'to' from 'from' (nearest to x), or null.</summary>
    public static float? ClimbX(Platform from, Platform to, float x)
    {
        if (to.Label != "window" || to.Height <= from.Height) return null;
        float? best = null;
        foreach (float c in new[] { to.Left - 9, to.Right + 9 })
        {
            if (!from.Covers(c, -4)) continue;
            if (best == null || Math.Abs(c - x) < Math.Abs(best.Value - x)) best = c;
        }
        return best;
    }

    /// <summary>Index of the next platform to go to on the way from 'from' to 'to', or -1 if unreachable.</summary>
    public static int NextHop(IReadOnlyList<Platform> ps, int from, int to)
    {
        if (from == to) return to;
        var prev = new int[ps.Count];
        Array.Fill(prev, -2);
        var q = new Queue<int>();
        q.Enqueue(from);
        prev[from] = -1;
        while (q.Count > 0)
        {
            int c = q.Dequeue();
            if (c == to) break;
            for (int n = 0; n < ps.Count; n++)
            {
                if (prev[n] != -2 || !CanHop(ps[c], ps[n])) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (prev[to] == -2) return -1;
        int step = to;
        while (prev[step] != from) step = prev[step];
        return step;
    }

    /// <summary>Random ledges for "generated" terrain.</summary>
    public static List<Platform> Generate(Random rng, float width, float height)
    {
        var list = new List<Platform>();
        // Ledges sit above a fighter's head (so nobody stands half inside one) and leave headroom on top.
        float maxH = Math.Min(height - 130, 420);
        if (maxH < 110) return list;
        int count = (int)Math.Clamp(width / 320, 2, 7);
        for (int i = 0; i < count * 3 && list.Count < count; i++)
        {
            float w = rng.Range(90f, 220f);
            float x = rng.Range(40f, Math.Max(41f, width - w - 40));
            // Low ledges first, higher ones only when there's room above.
            float h = rng.Range(105f, Math.Min(maxH, 105f + 120f * (1 + list.Count / 2)));
            var p = new Platform(x, x + w, h, Drawn: true);
            // Keep ledges apart so there is room to stand under and between them.
            if (list.Any(o => o.Right + 40 > p.Left && p.Right + 40 > o.Left && Math.Abs(o.Height - p.Height) < 75)) continue;
            list.Add(p);
        }
        return list;
    }
}
