using System.Runtime.InteropServices;
using System.Text;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>
/// Turns the tops of open windows into ledges. Only the parts of each top edge that aren't covered
/// by a window in front of it count, so fighters never stand on something you can't see.
/// </summary>
internal static class WindowTerrain
{
    private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Native.RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out Native.RECT rect, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);

    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
    private const uint GW_OWNER = 4;

    private static readonly HashSet<string> IgnoredClasses = new()
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow",
    };

    /// <summary>Visible window rectangles (screen pixels), front to back.</summary>
    public static List<Native.RECT> VisibleWindows(IEnumerable<IntPtr> ignore)
    {
        var skip = ignore.ToHashSet();
        var list = new List<Native.RECT>();
        var sb = new StringBuilder(256);
        EnumWindows((h, _) =>
        {
            if (skip.Contains(h) || !IsWindowVisible(h) || IsIconic(h)) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true; // on another virtual desktop
            sb.Clear();
            GetClassName(h, sb, sb.Capacity);
            if (IgnoredClasses.Contains(sb.ToString())) return true;
            sb.Clear();
            if (GetWindowText(h, sb, sb.Capacity) == 0) return true; // untitled helper windows
            if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, Marshal.SizeOf<Native.RECT>()) != 0 && !GetWindowRect(h, out r)) return true;
            if (r.Right - r.Left < 60 || r.Bottom - r.Top < 40) return true;
            list.Add(r);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>
    /// Ledges in world units for an arena that covers screen rectangle (ax, ay, aw, ah) drawn at the given scale.
    /// groundY is the world y of the arena floor.
    /// </summary>
    public static List<Platform> Ledges(List<Native.RECT> windows, int ax, int ay, int aw, int ah, float scale, float groundY)
    {
        var result = new List<Platform>();
        for (int i = 0; i < windows.Count; i++)
        {
            var w = windows[i];
            int top = w.Top;
            if (top <= ay + 4 || top >= ay + ah - 20) continue; // the top edge must be inside the arena
            // Visible pieces of the top edge: start with the whole edge, cut away windows in front of it.
            var pieces = new List<(int L, int R)> { (Math.Max(w.Left, ax), Math.Min(w.Right, ax + aw)) };
            for (int j = 0; j < i && pieces.Count > 0; j++)
            {
                var o = windows[j];
                if (o.Top > top - 2 || o.Bottom < top) continue; // doesn't cover this edge (or sits just on it)
                var next = new List<(int L, int R)>();
                foreach (var (l, r) in pieces)
                {
                    if (o.Right <= l || o.Left >= r) { next.Add((l, r)); continue; }
                    if (o.Left > l) next.Add((l, o.Left));
                    if (o.Right < r) next.Add((o.Right, r));
                }
                pieces = next;
            }
            foreach (var (l, r) in pieces)
            {
                if (r - l < 50) continue;
                float left = (l - ax) / scale, right = (r - ax) / scale;
                float height = groundY - (top - ay) / scale;
                result.Add(new Platform(left + 2, right - 2, height, Drawn: false, "window"));
            }
        }
        return result;
    }
}
