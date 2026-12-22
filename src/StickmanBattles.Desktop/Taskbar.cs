using Microsoft.Win32;
using System.Runtime.InteropServices;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>Finds the Start button and reads the battery, for the taskbar events. Every call is best-effort.</summary>
internal static class Taskbar
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Native.RECT rect);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    /// <summary>The Start button's centre in screen pixels, or null if there's no taskbar along the bottom of that screen.</summary>
    public static int? StartButtonScreenX(float dpi, int screenLeft, int screenRight)
    {
        try
        {
            var tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero || !GetWindowRect(tray, out var tr)) return null;
            if (tr.Left < screenLeft || tr.Left >= screenRight)
            {
                // the main taskbar is on another screen: look for this screen's own one
                var second = IntPtr.Zero;
                do
                {
                    second = FindWindowEx(IntPtr.Zero, second, "Shell_SecondaryTrayWnd", null);
                    if (second == IntPtr.Zero || !GetWindowRect(second, out tr)) return null;
                } while (tr.Left < screenLeft || tr.Left >= screenRight);
                tray = second;
            }
            if (tr.Right - tr.Left < tr.Bottom - tr.Top) return null; // taskbar on the side
            var start = FindWindowEx(tray, IntPtr.Zero, "Start", null);
            if (start != IntPtr.Zero && GetWindowRect(start, out var sr) && sr.Right > sr.Left)
                return (sr.Left + sr.Right) / 2;
            // Windows 11 doesn't expose it: left-aligned taskbar, or the centred icons (Start is just left of them).
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            bool left = key?.GetValue("TaskbarAl") is int al && al == 0;
            return left ? tr.Left + (int)(24 * dpi) : (tr.Left + tr.Right) / 2 - (int)(150 * dpi);
        }
        catch { return null; }
    }

    /// <summary>Charging?, percent, and whether there is a battery at all.</summary>
    public static (bool Charging, int Percent, bool HasBattery) Power()
    {
        try
        {
            if (!GetSystemPowerStatus(out var s)) return (true, 100, false);
            bool none = (s.BatteryFlag & 128) != 0 || s.BatteryFlag == 255;
            return (s.ACLineStatus == 1, s.BatteryLifePercent > 100 ? 100 : s.BatteryLifePercent, !none);
        }
        catch { return (true, 100, false); }
    }
}
