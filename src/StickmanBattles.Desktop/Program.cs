using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using StickmanBattles.Core;
using static StickmanBattles.Desktop.Native;

namespace StickmanBattles.Desktop;

internal static class Program
{
    private const uint TrayMessage = WM_APP + 1;
    private const int HotkeyPause = 1, HotkeyQuit = 2, HotkeyHide = 3, HotkeyInteract = 4;
    private const int CmdPause = 1, CmdHide = 2, CmdAddFighter = 3, CmdLearning = 4, CmdReset = 5, CmdOpenFolder = 6, CmdQuit = 7,
        CmdInteract = 8, CmdDropWeapon = 9, CmdSizeBase = 100, CmdModeBase = 200;

    private static readonly (string Label, float Scale)[] Sizes =
    {
        ("Small", 0.75f), ("Normal", 1f), ("Large", 1.5f), ("Huge", 2f), ("Giant", 3f),
    };
    private static readonly (string Label, GameMode Mode)[] Modes =
    {
        ("1 vs 1 (king of the hill)", GameMode.Duel), ("2 vs 2 (teams)", GameMode.Teams), ("Free for all", GameMode.FreeForAll),
    };

    private static LayeredOverlay _overlay = null!;
    private static Game _game = null!;
    private static GdiCanvas _canvas = null!;
    private static Settings _settings = null!;
    private static SaveData _save = null!;
    private static string _dataDir = "", _savePath = "", _settingsPath = "";
    private static bool _running = true, _paused, _hidden, _saveRequested, _interactive;
    private static float _dpiScale = 1f, _uiScale = 1f;
    private static IntPtr _trayIcon;

    // dragging
    private static Fighter? _held;
    private static readonly Queue<(double t, Vec2 p)> _dragTrail = new();
    private static readonly Stopwatch _clock = Stopwatch.StartNew();

    [STAThread]
    private static int Main()
    {
        using var mutex = new Mutex(true, "StickmanBattles.SingleInstance", out bool first);
        if (!first) return 0;

        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { /* older Windows: manifest covers it */ }

        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StickmanBattles");
        Directory.CreateDirectory(_dataDir);
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        _settings = Settings.LoadOrCreate(_settingsPath);
        _savePath = Path.Combine(_dataDir, "save.json");
        _save = SaveData.Load(_savePath);

        try
        {
            Run();
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(_dataDir, "crash.txt"), ex.ToString());
            MessageBox(IntPtr.Zero, $"Stickman Battles crashed:\n\n{ex.Message}\n\nDetails saved to {_dataDir}\\crash.txt", "Stickman Battles", 0x10);
            return 1;
        }
        finally
        {
            TrySave();
        }
        return 0;
    }

    private static void Run()
    {
        try { _dpiScale = GetDpiForSystem() / 96f; } catch { }
        _uiScale = _dpiScale * Math.Clamp(_settings.Scale, 0.4f, 4f);

        var (x, y, w, h) = StripRect();
        _overlay = new LayeredOverlay(WndProc, x, y, w, h);
        _canvas = new GdiCanvas { Scale = _uiScale };
        NewGame();

        RegisterHotKey(_overlay.Handle, HotkeyPause, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'P');
        RegisterHotKey(_overlay.Handle, HotkeyQuit, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'Q');
        RegisterHotKey(_overlay.Handle, HotkeyHide, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'H');
        RegisterHotKey(_overlay.Handle, HotkeyInteract, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'I');
        AddTrayIcon();

        timeBeginPeriod(1);
        try
        {
            double last = _clock.Elapsed.TotalSeconds, acc = 0, lastTopmost = 0, lastSave = last;
            const double step = 1.0 / 60.0;
            float speed = Math.Clamp(_settings.GameSpeed, 0.1f, 5f);

            while (_running)
            {
                while (PeekMessage(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    if (msg.message == WM_QUIT) { _running = false; break; }
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
                if (!_running) break;

                double now = _clock.Elapsed.TotalSeconds;
                double frame = Math.Min(0.1, now - last);
                last = now;

                if (!_paused)
                {
                    acc += frame * speed;
                    while (acc >= step) { _game.Update((float)step); acc -= step; }
                }

                _overlay.BeginFrame();
                if (!_hidden)
                {
                    _canvas.G = _overlay.Graphics;
                    if (_interactive)
                    {
                        // Almost invisible backing so the strip catches the mouse while interact mode is on.
                        _canvas.FillRect(0, 0, _game.Width, _game.Height, new Rgba(0, 0, 0, 2));
                        _canvas.Text("Interact mode: drag a fighter to throw it · right-click to cheer one on · click empty space to drop a weapon · Ctrl+Alt+I to stop",
                            new Vec2(_game.Width / 2, 6), 8.5f, new Rgba(200, 120, 0), true);
                    }
                    Painter.Draw(_game, _canvas, _settings.ShowHud);
                    if (_paused) _canvas.Text("paused  (Ctrl+Alt+P)", new Vec2(_game.Width / 2, _interactive ? 20 : 6), 9, new Rgba(60, 60, 70), true);
                }
                _overlay.Present();

                if (now - lastTopmost > 2) { _overlay.KeepOnTop(); lastTopmost = now; }
                if (_saveRequested && now - lastSave > 10) { TrySave(); _saveRequested = false; lastSave = now; }

                double spare = step - (_clock.Elapsed.TotalSeconds - now);
                Thread.Sleep(spare > 0.002 ? (int)(spare * 1000) : 1);
            }
        }
        finally
        {
            timeEndPeriod(1);
            RemoveTrayIcon();
            _canvas.Dispose();
            _overlay.Dispose();
        }
    }

    private static void NewGame()
    {
        bool learning = _game?.Learning ?? _settings.Learning;
        _game = new Game(_overlay.Width / _uiScale, _overlay.Height / _uiScale, _settings.Mode, _settings.Fighters, _save, Environment.TickCount);
        _game.Learning = learning;
        _game.KnockOut += () => _saveRequested = true;
        _held = null;
    }

    /// <summary>The battle strip: full width of the primary screen, sitting on top of the taskbar. Taller for bigger fighters.</summary>
    private static (int x, int y, int w, int h) StripRect()
    {
        var wa = new RECT();
        SystemParametersInfo(SPI_GETWORKAREA, 0, ref wa, 0);
        int h = (int)(Math.Clamp(_settings.StripHeight, 120, 1000) * _uiScale);
        h = Math.Min(h, (int)((wa.Bottom - wa.Top) * 0.8));
        return (wa.Left, wa.Bottom - h, wa.Right - wa.Left, h);
    }

    private static void ApplyLayout()
    {
        try { _dpiScale = GetDpiForSystem() / 96f; } catch { }
        _uiScale = _dpiScale * Math.Clamp(_settings.Scale, 0.4f, 4f);
        var (x, y, w, h) = StripRect();
        _overlay.Resize(x, y, w, h);
        _canvas.Scale = _uiScale;
        _canvas.ClearCache();
        _game.Resize(w / _uiScale, h / _uiScale);
    }

    private static void SetInteractive(bool on)
    {
        _interactive = on;
        long ex = GetWindowLongPtr(_overlay.Handle, GWL_EXSTYLE).ToInt64();
        ex = on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
        SetWindowLongPtr(_overlay.Handle, GWL_EXSTYLE, new IntPtr(ex));
        if (!on && _held != null) { _game.Throw(_held, new Vec2(0, 0)); _held = null; ReleaseCapture(); }
    }

    private static Vec2 MouseWorld(IntPtr lParam)
    {
        long l = lParam.ToInt64();
        short x = (short)(l & 0xFFFF), y = (short)((l >> 16) & 0xFFFF);
        return new Vec2(x / _uiScale, y / _uiScale);
    }

    private static void OnMouse(uint msg, IntPtr lParam)
    {
        if (!_interactive) return;
        var p = MouseWorld(lParam);
        double now = _clock.Elapsed.TotalSeconds;
        switch (msg)
        {
            case WM_LBUTTONDOWN:
                var f = _game.FighterAt(p);
                if (f != null)
                {
                    _game.Grab(f);
                    _held = f;
                    _dragTrail.Clear();
                    _dragTrail.Enqueue((now, p));
                    SetCapture(_overlay.Handle);
                }
                else _game.DropWeapon(p.X);
                break;

            case WM_MOUSEMOVE:
                if (_held == null) break;
                _game.Drag(_held, p);
                _dragTrail.Enqueue((now, p));
                while (_dragTrail.Count > 2 && now - _dragTrail.Peek().t > 0.1) _dragTrail.Dequeue();
                break;

            case WM_LBUTTONUP:
                if (_held == null) break;
                var vel = new Vec2(0, 0);
                if (_dragTrail.Count >= 2)
                {
                    var (t0, p0) = _dragTrail.Peek();
                    double dt = Math.Max(0.016, now - t0);
                    vel = (p - p0) * (float)(1 / dt);
                }
                _game.Throw(_held, vel);
                _held = null;
                ReleaseCapture();
                break;

            case WM_RBUTTONUP:
                var c = _game.FighterAt(p);
                if (c != null) _game.Cheer(c);
                break;
        }
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_HOTKEY:
                switch ((int)wParam)
                {
                    case HotkeyPause: _paused = !_paused; break;
                    case HotkeyQuit: _running = false; break;
                    case HotkeyHide: _hidden = !_hidden; break;
                    case HotkeyInteract: SetInteractive(!_interactive); break;
                }
                return IntPtr.Zero;

            case WM_LBUTTONDOWN:
            case WM_LBUTTONUP:
            case WM_MOUSEMOVE:
            case WM_RBUTTONUP:
                if (hWnd == _overlay.Handle) { OnMouse(msg, lParam); return IntPtr.Zero; }
                break;

            case WM_CAPTURECHANGED:
                if (_held != null) { _game.Throw(_held, new Vec2(0, 0)); _held = null; }
                return IntPtr.Zero;

            case TrayMessage:
                uint ev = (uint)(lParam.ToInt64() & 0xFFFF);
                if (ev is WM_RBUTTONUP or WM_LBUTTONUP) ShowTrayMenu();
                return IntPtr.Zero;

            case WM_DISPLAYCHANGE:
                try { ApplyLayout(); } catch { }
                return IntPtr.Zero;

            case WM_CLOSE:
            case WM_DESTROY:
                _running = false;
                return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    // ------------------------------------------------------------------ tray icon

    private static void AddTrayIcon()
    {
        _trayIcon = MakeIcon();
        var data = TrayData();
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        Shell_NotifyIcon(NIM_ADD, ref data);
    }

    private static NOTIFYICONDATA TrayData() => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _overlay.Handle,
        uID = 1,
        uCallbackMessage = TrayMessage,
        hIcon = _trayIcon,
        szTip = "Stickman Battles (right-click for options)",
        szInfo = "",
        szInfoTitle = "",
    };

    private static void RemoveTrayIcon()
    {
        var data = TrayData();
        Shell_NotifyIcon(NIM_DELETE, ref data);
        if (_trayIcon != IntPtr.Zero) DestroyIcon(_trayIcon);
    }

    private static IntPtr MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var red = new Pen(Color.FromArgb(215, 40, 40), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var steel = new Pen(Color.FromArgb(120, 130, 150), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var redBrush = new SolidBrush(Color.FromArgb(215, 40, 40));
            g.FillEllipse(redBrush, 11, 1, 9, 9);
            g.DrawLine(red, 15, 10, 15, 20);
            g.DrawLine(red, 15, 20, 9, 30);
            g.DrawLine(red, 15, 20, 21, 30);
            g.DrawLine(red, 15, 13, 9, 18);
            g.DrawLine(red, 15, 13, 22, 11);
            g.DrawLine(steel, 22, 11, 30, 2);
        }
        return bmp.GetHicon();
    }

    private static void ShowTrayMenu()
    {
        var menu = CreatePopupMenu();
        var sizeMenu = CreatePopupMenu();
        for (int i = 0; i < Sizes.Length; i++)
            AppendMenu(sizeMenu, MF_STRING | (Math.Abs(_settings.Scale - Sizes[i].Scale) < 0.01f ? MF_CHECKED : 0), (UIntPtr)(uint)(CmdSizeBase + i), Sizes[i].Label);
        var modeMenu = CreatePopupMenu();
        for (int i = 0; i < Modes.Length; i++)
            AppendMenu(modeMenu, MF_STRING | (_settings.Mode == Modes[i].Mode ? MF_CHECKED : 0), (UIntPtr)(uint)(CmdModeBase + i), Modes[i].Label);

        AppendMenu(menu, MF_STRING | (_interactive ? MF_CHECKED : 0), (UIntPtr)CmdInteract, "Interact (grab, throw, cheer)\tCtrl+Alt+I");
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdDropWeapon, "Drop a weapon crate");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)sizeMenu.ToInt64(), "Size");
        AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)modeMenu.ToInt64(), "Mode");
        AppendMenu(menu, MF_STRING | (_game.Mode != GameMode.FreeForAll || _game.Fighters.Count >= Game.Roster.Length ? MF_GRAYED : 0), (UIntPtr)CmdAddFighter, "Add a fighter (free for all)");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_STRING | (_paused ? MF_CHECKED : 0), (UIntPtr)CmdPause, "Pause\tCtrl+Alt+P");
        AppendMenu(menu, MF_STRING | (_hidden ? MF_CHECKED : 0), (UIntPtr)CmdHide, "Hide\tCtrl+Alt+H");
        AppendMenu(menu, MF_STRING | (_game.Learning ? MF_CHECKED : 0), (UIntPtr)CmdLearning, "Fighters learn");
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdReset, "Forget everything (reset learning and scores)");
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdOpenFolder, "Open settings folder");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdQuit, "Quit\tCtrl+Alt+Q");

        GetCursorPos(out var pt);
        SetForegroundWindow(_overlay.Handle); // required so the menu closes when you click elsewhere
        int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, pt.X, pt.Y, 0, _overlay.Handle, IntPtr.Zero);
        DestroyMenu(menu); // also destroys the submenus

        if (cmd >= CmdSizeBase && cmd < CmdSizeBase + Sizes.Length)
        {
            _settings.Scale = Sizes[cmd - CmdSizeBase].Scale;
            _settings.Save(_settingsPath);
            ApplyLayout();
            return;
        }
        if (cmd >= CmdModeBase && cmd < CmdModeBase + Modes.Length)
        {
            _settings.Mode = Modes[cmd - CmdModeBase].Mode;
            _settings.Save(_settingsPath);
            TrySave();
            NewGame();
            return;
        }

        switch (cmd)
        {
            case CmdInteract: SetInteractive(!_interactive); break;
            case CmdDropWeapon: _game.DropWeapon(_game.Width * (0.2f + 0.6f * Random.Shared.NextSingle())); break;
            case CmdPause: _paused = !_paused; break;
            case CmdHide: _hidden = !_hidden; break;
            case CmdAddFighter: _game.AddFighter(); break;
            case CmdLearning:
                _game.Learning = !_game.Learning;
                _settings.Learning = _game.Learning;
                _settings.Save(_settingsPath);
                break;
            case CmdReset:
                if (MessageBox(IntPtr.Zero, "Forget all learned tactics and scores?", "Stickman Battles", 0x4 | 0x20) == 6)
                {
                    foreach (var rec in _save.Fighters.Values)
                    {
                        rec.Brain.Q.Clear(); rec.Brain.N.Clear();
                        rec.Wins = rec.Losses = rec.Parries = rec.Dodges = rec.BestStreak = 0;
                    }
                    foreach (var f in _game.Fighters) f.Streak = 0;
                    _save.Rounds = 0;
                    TrySave();
                }
                break;
            case CmdOpenFolder:
                try { Process.Start(new ProcessStartInfo { FileName = _dataDir, UseShellExecute = true }); } catch { }
                break;
            case CmdQuit: _running = false; break;
        }
    }

    private static void TrySave()
    {
        try { _save?.Save(_savePath); } catch { /* not worth crashing over */ }
    }
}
