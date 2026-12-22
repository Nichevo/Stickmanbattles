using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static StickmanBattles.Desktop.Native;

namespace StickmanBattles.Desktop;

/// <summary>
/// A borderless window that shows a 32-bit bitmap with per-pixel transparency, never takes focus,
/// stays on top, and lets every mouse click fall through to whatever is underneath.
/// </summary>
internal sealed class LayeredOverlay : IDisposable
{
    private const string ClassName = "StickmanBattlesOverlay";
    private static WndProc? _procKeepAlive; // keep the delegate alive for the lifetime of the window

    public IntPtr Handle { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    private IntPtr _screenDc, _memDc, _dib, _oldBitmap;
    private Bitmap? _bitmap;
    public Graphics Graphics { get; private set; } = null!;
    /// <summary>The DIB's pixels (premultiplied BGRA, top-down), for renderers that draw straight into memory.</summary>
    public IntPtr Bits { get; private set; }

    public LayeredOverlay(WndProc proc, int x, int y, int width, int height)
    {
        _procKeepAlive = proc;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_procKeepAlive),
            hInstance = GetModuleHandle(null),
            lpszClassName = ClassName,
        };
        RegisterClassEx(ref wc);

        Handle = CreateWindowEx(
            WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            ClassName, "Stickman Battles", WS_POPUP, x, y, width, height,
            IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        if (Handle == IntPtr.Zero) throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()})");

        _screenDc = GetDC(IntPtr.Zero);
        _memDc = CreateCompatibleDC(_screenDc);
        Resize(x, y, width, height);
        ShowWindow(Handle, SW_SHOWNOACTIVATE);
    }

    public void Resize(int x, int y, int width, int height)
    {
        X = x; Y = y; Width = Math.Max(1, width); Height = Math.Max(1, height);
        FreeBitmap();

        var bmi = new BITMAPINFOHEADER
        {
            biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = Width,
            biHeight = -Height, // top-down
            biPlanes = 1,
            biBitCount = 32,
        };
        _dib = CreateDIBSection(_memDc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        if (_dib == IntPtr.Zero) throw new InvalidOperationException("CreateDIBSection failed");
        _oldBitmap = SelectObject(_memDc, _dib);
        Bits = bits;

        // GDI+ draws straight into the DIB's memory; premultiplied alpha is what UpdateLayeredWindow wants.
        _bitmap = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, bits);
        Graphics = Graphics.FromImage(_bitmap);
        Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Graphics.CompositingQuality = CompositingQuality.HighSpeed;
    }

    public void BeginFrame() => Graphics.Clear(Color.Transparent);

    public void Present()
    {
        Graphics.Flush(FlushIntention.Sync);
        var dst = new POINT { X = X, Y = Y };
        var size = new SIZE { CX = Width, CY = Height };
        var src = new POINT();
        var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, _screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, ULW_ALPHA);
    }

    /// <summary>Takes the window right off the screen (or puts it back), so a full-screen game has the screen to itself.</summary>
    public void Show(bool on) => ShowWindow(Handle, on ? SW_SHOWNOACTIVATE : SW_HIDE);

    public void KeepOnTop() => SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    private void FreeBitmap()
    {
        Graphics?.Dispose();
        _bitmap?.Dispose();
        _bitmap = null;
        if (_dib != IntPtr.Zero)
        {
            SelectObject(_memDc, _oldBitmap);
            DeleteObject(_dib);
            _dib = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        FreeBitmap();
        if (_memDc != IntPtr.Zero) DeleteDC(_memDc);
        if (_screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, _screenDc);
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
        _memDc = _screenDc = Handle = IntPtr.Zero;
    }
}
