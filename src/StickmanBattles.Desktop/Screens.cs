using System.Runtime.InteropServices;
using System.Text;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>Lists the monitors and looks for full-screen apps. The decisions themselves are in ScreenRules.</summary>
internal static class Screens
{
    private delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
    private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public Native.RECT rcMonitor;
        public Native.RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Native.RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);

    private const int DWMWA_CLOAKED = 14, GWL_STYLE = -16;
    private const long WS_CAPTION = 0x00C00000;
    private const int QUNS_PRESENTATION_MODE = 4;

    /// <summary>Parts of Windows itself that can cover the screen: the desktop, Start, Alt+Tab, Task View, snapping hints.</summary>
    private static readonly HashSet<string> ShellClasses = new()
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow",
        "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "TaskSwitcherWnd", "SnapAssistFlyout",
        "TopLevelWindowForOverflowXamlIsland", "Shell_InputSwitchTopLevelWindow",
    };

    /// <summary>Every monitor, in the order Windows gives them. Empty if that fails.</summary>
    public static List<ScreenInfo> All()
    {
        var list = new List<ScreenInfo>();
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, _, _, _) =>
            {
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>(), szDevice = "" };
                if (!GetMonitorInfo(m, ref mi)) return true;
                float dpi = 0;
                try { if (GetDpiForMonitor(m, 0, out uint dx, out _) == 0) dpi = dx / 96f; } catch { /* before Windows 8.1 */ }
                if (dpi <= 0) try { dpi = Native.GetDpiForSystem() / 96f; } catch { dpi = 1; }
                var r = mi.rcMonitor; var w = mi.rcWork;
                list.Add(new ScreenInfo(mi.szDevice, (mi.dwFlags & 1) != 0, r.Left, r.Top, r.Right, r.Bottom, w.Left, w.Top, w.Right, w.Bottom, dpi));
                return true;
            }, IntPtr.Zero);
        }
        catch { }
        return list;
    }

    /// <summary>Is a game, video or slide show filling this monitor (or has Windows been put in presentation mode)?</summary>
    public static bool FullScreenAppOn(ScreenInfo screen, IntPtr self)
    {
        try { if (SHQueryUserNotificationState(out int q) == 0 && q == QUNS_PRESENTATION_MODE) return true; } catch { }
        try
        {
            var windows = new List<ScreenWindow>();
            var sb = new StringBuilder(256);
            EnumWindows((h, _) =>
            {
                if (h == self || !IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out var r)) return true;
                // only windows big enough to matter need a closer look
                if (r.Left > screen.WorkX1 || r.Top > screen.WorkY1 || r.Right < screen.WorkX2 || r.Bottom < screen.WorkY2) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true; // on another virtual desktop
                sb.Clear();
                GetClassName(h, sb, sb.Capacity);
                if (ShellClasses.Contains(sb.ToString())) return true;
                long style = Native.GetWindowLongPtr(h, GWL_STYLE).ToInt64(), ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
                bool overlay = (ex & (Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW)) != 0;
                windows.Add(new ScreenWindow(r.Left, r.Top, r.Right, r.Bottom, IsZoomed(h), (style & WS_CAPTION) == WS_CAPTION, overlay));
                return true;
            }, IntPtr.Zero);
            return ScreenRules.FullScreenAppOn(screen, windows);
        }
        catch { return false; }
    }
}
