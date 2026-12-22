namespace StickmanBattles.Core;

/// <summary>What to do while a game, video or slide show fills the screen the fighters are on.</summary>
public enum FullScreenMode { PauseAndHide, HideOnly, Ignore }

/// <summary>A top-level window, in screen pixels (X2 and Y2 are just past the right and bottom edges).</summary>
public readonly record struct ScreenWindow(int X1, int Y1, int X2, int Y2, bool Maximized, bool HasTitleBar, bool Overlay);

/// <summary>A monitor: its Windows name, its whole area, and the part the taskbar leaves free.</summary>
public sealed record ScreenInfo(string Name, bool Primary, int X1, int Y1, int X2, int Y2, int WorkX1, int WorkY1, int WorkX2, int WorkY2, float Dpi)
{
    public int Width => X2 - X1;
    public int Height => Y2 - Y1;
}

/// <summary>v6.2: which monitor to use, and whether something is full-screen on it. Kept apart from Windows so it can be tested.</summary>
public static class ScreenRules
{
    /// <summary>Is a full-screen app showing on this monitor? Windows are given front to back.</summary>
    public static bool FullScreenAppOn(ScreenInfo screen, IEnumerable<ScreenWindow> windows)
    {
        // With an auto-hiding taskbar the free area is the whole monitor, so an ordinary maximised window fills it too.
        bool workIsAll = screen.WorkX1 <= screen.X1 && screen.WorkY1 <= screen.Y1 + 2 && screen.WorkX2 >= screen.X2 && screen.WorkY2 >= screen.Y2 - 2;
        foreach (var w in windows)
        {
            if (w.Overlay) continue;   // see-through helpers (game overlays, screen recorders) often cover the whole screen
            bool all = w.X1 <= screen.X1 && w.Y1 <= screen.Y1 && w.X2 >= screen.X2 && w.Y2 >= screen.Y2;
            if (all && !(w.Maximized && w.HasTitleBar && workIsAll)) return true;
            // a maximised window in front of it covers whatever is behind
            bool work = w.X1 <= screen.WorkX1 && w.Y1 <= screen.WorkY1 && w.X2 >= screen.WorkX2 && w.Y2 >= screen.WorkY2;
            if (all || work) return false;
        }
        return false;
    }

    /// <summary>The chosen monitor, or the main one if it isn't plugged in (or none was chosen).</summary>
    public static ScreenInfo? Pick(IReadOnlyList<ScreenInfo> screens, string? name) =>
        (string.IsNullOrEmpty(name) ? null : screens.FirstOrDefault(s => s.Name == name)) ?? screens.FirstOrDefault(s => s.Primary) ?? screens.FirstOrDefault();

    /// <summary>"Screen 2: 1920 x 1080, left of the main one".</summary>
    public static string Describe(IReadOnlyList<ScreenInfo> screens, ScreenInfo s)
    {
        int n = 1; while (n <= screens.Count && screens[n - 1] != s) n++;
        string text = $"Screen {n}: {s.Width} x {s.Height}";
        if (s.Primary) return text + ", the main one";
        if (screens.FirstOrDefault(o => o.Primary) is not { } main) return text;
        return text + (s.X2 <= main.X1 ? ", left of the main one" : s.X1 >= main.X2 ? ", right of the main one"
            : s.Y2 <= main.Y1 ? ", above the main one" : s.Y1 >= main.Y2 ? ", below the main one" : "");
    }
}
