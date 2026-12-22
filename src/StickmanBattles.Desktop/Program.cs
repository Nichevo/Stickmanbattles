using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using StickmanBattles.Core;
using static StickmanBattles.Desktop.Native;

namespace StickmanBattles.Desktop;

internal static class Program
{
    private const int CmdScreenBase = 400;
    private const uint TrayMessage = WM_APP + 1;
    private const int HotkeyPause = 1, HotkeyQuit = 2, HotkeyHide = 3, HotkeyInteract = 4, HotkeyMute = 5, HotkeyLeaderboard = 6, HotkeyPanel = 7, HotkeyHand = 8;
    private const int CmdPause = 1, CmdHide = 2, CmdAddFighter = 3, CmdPanel = 4, CmdMute = 5, CmdLeaderboard = 6, CmdQuit = 7,
        CmdInteract = 8, CmdDropWeapon = 9, CmdBoss = 10, CmdTournament = 11, CmdSizeBase = 100, CmdModeBase = 200, CmdHandBase = 300;

    private static readonly (string Label, float Scale)[] Sizes =
    {
        ("Small", 0.75f), ("Normal", 1f), ("Large", 1.5f), ("Huge", 2f), ("Giant", 3f),
    };
    private static readonly (string Label, GameMode Mode)[] Modes =
    {
        ("1 vs 1 (king of the hill)", GameMode.Duel), ("Teams", GameMode.Teams), ("Free for all", GameMode.FreeForAll),
    };

    private static LayeredOverlay _overlay = null!;
    private static Game _game = null!;
    private static GdiCanvas _canvas = null!;
    // The v5 renderer. If SkiaSharp can't load (or the compatibility setting is on) we draw with GDI+ as before.
    private static StickmanBattles.Render.SkiaCanvas? _skia;
    private static SkiaSharp.SKSurface? _surface;
    private static ICanvas Canvas => _skia != null && _surface != null ? _skia : _canvas;
    private static Settings _settings = null!;
    private static SaveData _save = null!;
    private static SoundMixer? _sound;
    private static string _dataDir = "", _savePath = "", _settingsPath = "";
    private static bool _running = true, _paused, _hidden, _saveRequested, _interactive, _firstRun;
    private static bool _away;         // off the screen because something else is full-screen
    private static bool _stayAnyway;   // Ctrl+Alt+H brought them back while it still is
    private static bool Halted => _paused || (_away && _settings.FullScreenApps == FullScreenMode.PauseAndHide);
    private static float _dpiScale = 1f, _uiScale = 1f;
    private static IntPtr _trayIcon;
    private static int _renames;
    private static uint _taskbarCreated;   // sent to every window when Explorer (re)starts

    // Work posted from the settings window, run on the game thread.
    private static readonly ConcurrentQueue<Action> _commands = new();
    private static volatile PanelSnapshot? _snapshot;

    // dragging
    private static Fighter? _held;
    private static readonly Queue<(double t, Vec2 p)> _dragTrail = new();
    private static readonly Stopwatch _clock = Stopwatch.StartNew();

    // mouse and keyboard reactions
    private static Vec2 _lastMouse;
    private static double _lastMouseTime;
    private static readonly bool[] _keyDown = new bool[256];

    [STAThread]
    private static int Main()
    {
        using var mutex = new Mutex(true, "StickmanBattles.SingleInstance", out bool first);
        if (!first) return 0;

        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { /* older Windows: manifest covers it */ }

        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StickmanBattles");
        Directory.CreateDirectory(_dataDir);
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        _firstRun = !File.Exists(_settingsPath);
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
            _settings.Save(_settingsPath);
        }
        return 0;
    }

    private static void Run()
    {
        ReadDpi();

        var (x, y, w, h) = ArenaRect();
        _overlay = new LayeredOverlay(WndProc, x, y, w, h);
        _canvas = new GdiCanvas { Scale = _uiScale };
        SetupRenderer();
        try { _sound = new SoundMixer(() => _settings.SoundOn && !_away ? Math.Clamp(_settings.Volume, 0, 1) : 0); } catch { _sound = null; }
        ControlPanel.Renamed = () => _renames++;
        NewGame();

        RegisterHotKey(_overlay.Handle, HotkeyPause, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'P');
        RegisterHotKey(_overlay.Handle, HotkeyQuit, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'Q');
        RegisterHotKey(_overlay.Handle, HotkeyHide, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'H');
        RegisterHotKey(_overlay.Handle, HotkeyInteract, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'I');
        RegisterHotKey(_overlay.Handle, HotkeyMute, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'M');
        RegisterHotKey(_overlay.Handle, HotkeyLeaderboard, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'L');
        RegisterHotKey(_overlay.Handle, HotkeyPanel, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'S');
        RegisterHotKey(_overlay.Handle, HotkeyHand, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 'G');
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        AddTrayIcon();
        _snapshot = Snapshots.Build(_game, _settings, _save, _paused, !_settings.SoundOn, _renames);
        if (_firstRun) OpenPanel();

        timeBeginPeriod(1);
        try
        {
            double last = _clock.Elapsed.TotalSeconds, acc = 0, lastTopmost = 0, lastSave = last, lastSnapshot = 0, lastTerrain = 0, lastDraw = 0, lastFullScreen = 0;
            const double step = 1.0 / 60.0;

            while (_running)
            {
                while (PeekMessage(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    if (msg.message == WM_QUIT) { _running = false; break; }
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
                if (!_running) break;
                while (_commands.TryDequeue(out var cmd))
                {
                    try { cmd(); } catch { /* a bad click in the settings window shouldn't end the fight */ }
                }

                double now = _clock.Elapsed.TotalSeconds;
                double frame = Math.Min(0.1, now - last);
                last = now;
                if (now - _lastTaskbarPoll > 10)
                {
                    _lastTaskbarPoll = now;
                    PollTaskbar();
                }

                if (now - lastFullScreen > 1) { WatchForFullScreen(); lastFullScreen = now; }

                if (!Halted)
                {
                    float speed = Math.Clamp(_settings.GameSpeed, 0.1f, 5f);
                    acc += frame * speed;
                    int steps = 0;
                    while (acc >= step && steps++ < 8) { StepGame((float)step); acc -= step; }
                    if (acc > step) acc = 0;
                }
                if (!_hidden && !_away && !_interactive) ReactToInput(now);

                double drawEvery = 1.0 / Math.Clamp(_settings.Fps, 10, 60);
                if (!_away && now - lastDraw >= drawEvery - 0.002)
                {
                    lastDraw = now;
                    Render();
                }

                if (!_away && now - lastTopmost > 2) { _overlay.KeepOnTop(); FollowWorkArea(); lastTopmost = now; }
                if (!_away && now - lastTerrain > 0.5) { UpdateWindowTerrain(); lastTerrain = now; }
                if (now - lastSnapshot > 0.5)
                {
                    try { _snapshot = Snapshots.Build(_game, _settings, _save, _paused, !_settings.SoundOn, _renames); } catch { }
                    lastSnapshot = now;
                }
                if (_saveRequested && now - lastSave > 10) { TrySave(); _saveRequested = false; lastSave = now; }

                if (_away && Halted) { Thread.Sleep(50); continue; }   // leave the whole computer to the game
                double spare = step - (_clock.Elapsed.TotalSeconds - now);
                Thread.Sleep(spare > 0.002 ? (int)(spare * 1000) : 1);
            }
        }
        finally
        {
            timeEndPeriod(1);
            ControlPanel.Shutdown();
            RemoveTrayIcon();
            _sound?.Dispose();
            _canvas.Dispose();
            _surface?.Dispose(); _skia?.Dispose();
            _overlay.Dispose();
        }
    }

    private static double _lastTrouble = -999;

    /// <summary>One tick. If something goes wrong in the fight, note it and start a fresh one instead of closing the app.</summary>
    private static void StepGame(float dt)
    {
        try { _game.Update(dt); }
        catch (Exception ex)
        {
            double now = _clock.Elapsed.TotalSeconds;
            if (now - _lastTrouble < 60) throw;   // it keeps happening: give up and say so
            _lastTrouble = now;
            try { File.WriteAllText(Path.Combine(_dataDir, "crash.txt"), ex.ToString()); } catch { }
            TrySave();
            NewGame();
        }
    }

    private static void Render()
    {
        if (_settings.CompatRenderer != (_skia == null)) SetupRenderer();
        var cv = Canvas;
        if (_surface != null) _surface.Canvas.Clear(SkiaSharp.SKColors.Transparent); else _overlay.BeginFrame();
        if (!_hidden)
        {
            _canvas.G = _overlay.Graphics;
            if (_interactive)
            {
                // Almost invisible backing so the arena catches the mouse while interact mode is on.
                cv.FillRect(0, 0, _game.Width, _game.Height, new Rgba(0, 0, 0, 2));
                string tool = _settings.Hand switch
                {
                    HandTool.Smite => "SMITE: click to call down lightning",
                    HandTool.Heal => "HEAL: click a fighter to mend it",
                    HandTool.Food => "FOOD: click to drop a snack",
                    _ => "drag a fighter to throw it · click empty space to drop a weapon",
                };
                cv.Text($"Interact mode: {tool} · right-click to cheer one on · Ctrl+Alt+G changes the hand · Ctrl+Alt+I to stop",
                    new Vec2(_game.Width / 2, 6), 8.5f, new Rgba(200, 120, 0), true);
            }
            Painter.Draw(_game, cv, _settings.ShowHud);
            if (_paused) cv.Text("paused  (Ctrl+Alt+P)", new Vec2(_game.Width / 2, _interactive ? 20 : 6), 9, new Rgba(60, 60, 70), true);
        }
        _surface?.Canvas.Flush();
        _overlay.Present();
    }

    /// <summary>(Re)creates the Skia surface over the overlay's bitmap, or falls back to GDI+.</summary>
    private static void SetupRenderer()
    {
        _surface?.Dispose(); _surface = null;
        if (_settings.CompatRenderer) { _skia?.Dispose(); _skia = null; return; }
        try
        {
            _skia ??= new StickmanBattles.Render.SkiaCanvas();
            _skia.Scale = _uiScale;
            var info = new SkiaSharp.SKImageInfo(_overlay.Width, _overlay.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);
            _surface = SkiaSharp.SKSurface.Create(info, _overlay.Bits, _overlay.Width * 4);
            if (_surface == null) throw new InvalidOperationException("no surface");
            _skia.C = _surface.Canvas;
        }
        catch (Exception e)
        {
            // SkiaSharp missing or broken on this PC: carry on with the old renderer.
            System.Diagnostics.Debug.WriteLine("Skia unavailable: " + e.Message);
            try { _skia?.Dispose(); } catch { }
            _skia = null; _surface = null;
            _settings.CompatRenderer = true;
        }
    }

    private static void NewGame()
    {
        _game = new Game(_overlay.Width / _uiScale, _overlay.Height / _uiScale, _settings, _save, Environment.TickCount);
        _game.KnockOut += () => _saveRequested = true;
        _game.Sound += (kind, vol, pan) => _sound?.Play(kind, vol, pan);
        _held = null;
        UpdateWindowTerrain();
    }

    /// <summary>
    /// Where the fighters live. The strip sits on top of the taskbar across the chosen screen;
    /// the half and whole-screen arenas cover more of the work area (and let fighters climb on windows).
    /// </summary>
    private static (int x, int y, int w, int h) ArenaRect()
    {
        var wa = new RECT();
        if (CurrentScreen() is { } s) wa = new RECT { Left = s.WorkX1, Top = s.WorkY1, Right = s.WorkX2, Bottom = s.WorkY2 };
        else SystemParametersInfo(SPI_GETWORKAREA, 0, ref wa, 0);
        int workH = wa.Bottom - wa.Top;
        int h = _settings.Arena switch
        {
            ArenaSize.FullScreen => workH,
            ArenaSize.Half => workH / 2,
            _ => Math.Min((int)(Math.Clamp(_settings.StripHeight, 120, 1000) * _uiScale), (int)(workH * 0.8)),
        };
        return (wa.Left, wa.Bottom - h, wa.Right - wa.Left, h);
    }

    /// <summary>The taskbar was moved, resized or set to hide itself: that changes the work area without a display change.</summary>
    private static void FollowWorkArea()
    {
        var (x, y, w, h) = ArenaRect();
        if (w < 100 || h < 60) return;   // mid-change, or no screen right now
        bool dpiChanged = CurrentScreen() is { } s && Math.Abs(s.Dpi - _dpiScale) > 0.01f;
        if (dpiChanged || x != _overlay.X || y != _overlay.Y || w != _overlay.Width || h != _overlay.Height) { try { ApplyLayout(); } catch { } }
    }

    /// <summary>The monitor picked in the settings (the main one if it's unplugged), or null if Windows won't say.</summary>
    private static ScreenInfo? CurrentScreen() => ScreenRules.Pick(Screens.All(), _settings.Monitor);

    private static void ReadDpi()
    {
        if (CurrentScreen() is { } s) _dpiScale = s.Dpi;
        else try { _dpiScale = GetDpiForSystem() / 96f; } catch { }
        _uiScale = _dpiScale * Math.Clamp(_settings.Scale, 0.4f, 4f);
    }

    /// <summary>Once a second: get out of the way of full-screen games, videos and slide shows, and come back afterwards.</summary>
    private static void WatchForFullScreen()
    {
        bool full = _settings.FullScreenApps != FullScreenMode.Ignore && CurrentScreen() is { } s && Screens.FullScreenAppOn(s, _overlay.Handle);
        if (!full) _stayAnyway = false;
        SetAway(full && !_stayAnyway);
    }

    private static void SetAway(bool away)
    {
        if (away == _away) return;
        _away = away;
        if (away && _interactive) SetInteractive(false);   // also puts down anyone being held
        _overlay.Show(!away);
        if (!away) { _overlay.KeepOnTop(); FollowWorkArea(); }
    }

    /// <summary>Ctrl+Alt+H. While they're away for a full-screen app it brings them back over it instead.</summary>
    private static void ToggleHidden()
    {
        if (_away) { _stayAnyway = true; _hidden = false; SetAway(false); }
        else _hidden = !_hidden;
    }

    private static void ApplyLayout()
    {
        ReadDpi();
        var (x, y, w, h) = ArenaRect();
        _overlay.Resize(x, y, w, h);
        _canvas.Scale = _uiScale;
        _canvas.ClearCache();
        SetupRenderer();
        _game.Resize(w / _uiScale, h / _uiScale);
        UpdateWindowTerrain();
    }

    /// <summary>Settings changed in the settings window (game thread).</summary>
    private static double _lastTaskbarPoll = -100;

    /// <summary>Where the Start button is (for the Start button raid) and the battery state, every 10 seconds.</summary>
    private static void PollTaskbar()
    {
        try
        {
            var (ax, _, aw, _) = ArenaRect();
            if (Taskbar.StartButtonScreenX(_dpiScale, ax, ax + aw) is { } sx)
                _game.StartButtonX = Math.Clamp((sx - ax) / _uiScale, 20, _game.Width - 20);
            var (charging, percent, hasBattery) = Taskbar.Power();
            _game.PowerChanged(charging, percent, hasBattery);
        }
        catch { }
    }

    private static void SetHand(HandTool t)
    {
        var s = _settings.Clone();
        s.Hand = t;
        ApplySettings(s);
    }

    private static void ApplySettings(Settings ns)
    {
        var old = _settings;
        _settings = ns;
        ns.Save(_settingsPath);
        bool layout = old.Arena != ns.Arena || old.Monitor != ns.Monitor || old.StripHeight != ns.StripHeight || Math.Abs(old.Scale - ns.Scale) > 0.001f;
        bool fresh = old.Mode != ns.Mode || (ns.Mode == GameMode.FreeForAll && old.Fighters != ns.Fighters)
            || (ns.Mode == GameMode.Teams && old.TeamSize != ns.TeamSize);
        if (fresh) { TrySave(); NewGame(); }
        else _game.ApplySettings(ns);
        if (layout) { ApplyLayout(); _lastTaskbarPoll = -100; }
        if (old.FullScreenApps != ns.FullScreenApps || old.Monitor != ns.Monitor) WatchForFullScreen();
    }

    private static void UpdateWindowTerrain()
    {
        if (_game == null) return;
        if (_settings.Terrain is not (TerrainMode.Windows or TerrainMode.Both)) { _game.SetWindowPlatforms(Array.Empty<Platform>()); return; }
        try
        {
            var windows = WindowTerrain.VisibleWindows(new[] { _overlay.Handle });
            _game.SetWindowPlatforms(WindowTerrain.Ledges(windows, _overlay.X, _overlay.Y, _overlay.Width, _overlay.Height, _uiScale, _game.Ground));
        }
        catch { }
    }

    private static void ReactToInput(double now)
    {
        if (_settings.ReactToMouse && GetCursorPos(out var pt))
        {
            var p = new Vec2((pt.X - _overlay.X) / _uiScale, (pt.Y - _overlay.Y) / _uiScale);
            double dt = Math.Max(0.001, now - _lastMouseTime);
            float speed = (p - _lastMouse).Length / (float)dt;
            if (p.X >= 0 && p.Y >= 0 && p.X <= _game.Width && p.Y <= _game.Height && now - _lastMouseTime < 0.2) _game.MouseMoved(p, speed);
            _lastMouse = p;
            _lastMouseTime = now;
        }
        if (_settings.ReactToTyping)
        {
            // Count key presses only (letters, digits, space, punctuation). Which keys is never kept.
            int presses = 0;
            for (int vk = 0x20; vk <= 0xDE; vk++)
            {
                if (vk is > 0x20 and < 0x30 || vk is > 0x5A and < 0xBA) continue;
                bool down = (GetAsyncKeyState(vk) & 0x8000) != 0;
                if (down && !_keyDown[vk]) presses++;
                _keyDown[vk] = down;
            }
            if (presses > 0) _game.Typing(presses);
        }
    }

    private static void SetInteractive(bool on)
    {
        _interactive = on;
        long ex = GetWindowLongPtr(_overlay.Handle, GWL_EXSTYLE).ToInt64();
        ex = on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
        SetWindowLongPtr(_overlay.Handle, GWL_EXSTYLE, new IntPtr(ex));
        if (!on && _held != null) { _game.Throw(_held, new Vec2(0, 0)); _held = null; ReleaseCapture(); }
    }

    private static void ToggleMute()
    {
        _settings.SoundOn = !_settings.SoundOn;
        _settings.Save(_settingsPath);
        _game.AddText(_settings.SoundOn ? "sound on" : "sound off", new Vec2(_game.Width / 2, 20), 10, new Rgba(90, 90, 100), 1.2f);
    }

    private static void ToggleLeaderboard()
    {
        _settings.ShowLeaderboard = !_settings.ShowLeaderboard;
        _settings.Save(_settingsPath);
    }

    private static void OpenPanel() => ControlPanel.Open(new PanelHost
    {
        Post = a => _commands.Enqueue(() => a(_game)),
        Snapshot = () => _snapshot,
        ApplySettings = s => _commands.Enqueue(() => ApplySettings(s)),
        TogglePause = () => _commands.Enqueue(() => _paused = !_paused),
        Quit = () => _commands.Enqueue(() => _running = false),
        OpenFolder = () => { try { Process.Start(new ProcessStartInfo { FileName = _dataDir, UseShellExecute = true }); } catch { } },
        ResetAll = () => _commands.Enqueue(ResetAll),
        TestSound = () => _commands.Enqueue(() => _sound?.Play(SoundKind.Bell, 1, 0)),
    });

    private static void ResetAll()
    {
        _save.ForgetEverything();
        TrySave();
        NewGame();
        _renames++;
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
            case WM_LBUTTONDOWN when _settings.Hand == HandTool.Smite:
                _game.Smite(p);
                break;
            case WM_LBUTTONDOWN when _settings.Hand == HandTool.Heal:
                if (_game.FighterAt(p) is { } hf) _game.Bless(hf);
                break;
            case WM_LBUTTONDOWN when _settings.Hand == HandTool.Food:
                _game.DropFood(p.X);
                break;
            case WM_LBUTTONDOWN:
                var f = _game.FighterAt(p);
                if (f != null)
                {
                    if (!_game.Grab(f)) break;   // too big, or not really there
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
                var thrown = _held;
                _held = null;
                ReleaseCapture();
                _game.Throw(thrown, vel);
                break;

            case WM_RBUTTONUP:
                var c = _game.FighterAt(p);
                if (c != null) _game.Cheer(c);
                break;
        }
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == _taskbarCreated && msg != 0)
        {
            // Explorer restarted and took every tray icon with it: put ours back.
            RemoveTrayIcon();
            AddTrayIcon();
            return IntPtr.Zero;
        }
        switch (msg)
        {
            case WM_HOTKEY:
                switch ((int)wParam)
                {
                    case HotkeyPause: _paused = !_paused; break;
                    case HotkeyQuit: _running = false; break;
                    case HotkeyHide: ToggleHidden(); break;
                    case HotkeyInteract: SetInteractive(!_interactive); break;
                    case HotkeyMute: ToggleMute(); break;
                    case HotkeyLeaderboard: ToggleLeaderboard(); break;
                    case HotkeyPanel: OpenPanel(); break;
                    case HotkeyHand: SetHand((HandTool)(((int)_settings.Hand + 1) % 4)); if (!_interactive) SetInteractive(true); break;
                }
                return IntPtr.Zero;

            case WM_LBUTTONDOWN:
            case WM_LBUTTONUP:
            case WM_MOUSEMOVE:
            case WM_RBUTTONUP:
                if (hWnd == _overlay.Handle) { OnMouse(msg, lParam); return IntPtr.Zero; }
                break;

            case WM_CAPTURECHANGED:
                if (_held != null) { var h = _held; _held = null; _game.Throw(h, new Vec2(0, 0)); }
                return IntPtr.Zero;

            case TrayMessage:
                uint ev = (uint)(lParam.ToInt64() & 0xFFFF);
                if (ev == WM_LBUTTONUP) OpenPanel();
                else if (ev == WM_RBUTTONUP) ShowTrayMenu();
                return IntPtr.Zero;

            case WM_DISPLAYCHANGE:
                if (!_away) { try { ApplyLayout(); } catch { } }   // a game changing the resolution: fit in again when it's gone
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
        szTip = "Stickman Battles (click for settings, right-click for options)",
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
            AppendMenu(modeMenu, MF_STRING | (_settings.Mode == Modes[i].Mode ? MF_CHECKED : 0), (UIntPtr)(uint)(CmdModeBase + i),
                Modes[i].Mode == GameMode.Teams ? $"Teams ({_settings.TeamSize} vs {_settings.TeamSize})" : Modes[i].Label);

        AppendMenu(menu, MF_STRING, (UIntPtr)CmdPanel, "Settings, fighters, betting and kings...\tCtrl+Alt+S");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_STRING | (_interactive ? MF_CHECKED : 0), (UIntPtr)CmdInteract, "Interact (grab, throw, cheer)\tCtrl+Alt+I");
        var handMenu = CreatePopupMenu();
        foreach (var t in Enum.GetValues<HandTool>())
            AppendMenu(handMenu, MF_STRING | (_settings.Hand == t ? MF_CHECKED : 0), (UIntPtr)(uint)(CmdHandBase + (int)t), Game.Describe(t));
        AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)handMenu.ToInt64(), "God hand (what a click does)\tCtrl+Alt+G");
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdDropWeapon, "Drop a weapon crate");
        AppendMenu(menu, MF_STRING | (_game.Boss != null || _game.Tournament != null ? MF_GRAYED : 0), (UIntPtr)CmdBoss, "Summon a boss");
        AppendMenu(menu, MF_STRING | (_game.Tournament != null ? MF_GRAYED : 0), (UIntPtr)CmdTournament, "Start a tournament");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)sizeMenu.ToInt64(), "Size");
        AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)modeMenu.ToInt64(), "Mode");
        var screens = Screens.All();
        if (screens.Count > 1)
        {
            var screenMenu = CreatePopupMenu();
            var current = ScreenRules.Pick(screens, _settings.Monitor);
            for (int i = 0; i < screens.Count; i++)
                AppendMenu(screenMenu, MF_STRING | (screens[i] == current ? MF_CHECKED : 0), (UIntPtr)(uint)(CmdScreenBase + i), ScreenRules.Describe(screens, screens[i]));
            AppendMenu(menu, MF_POPUP, (UIntPtr)(ulong)screenMenu.ToInt64(), "Screen");
        }
        AppendMenu(menu, MF_STRING | (_game.Mode != GameMode.FreeForAll || _game.Fighters.Count >= Game.Roster.Length ? MF_GRAYED : 0), (UIntPtr)CmdAddFighter, "Add a fighter (free for all)");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_STRING | (!_settings.SoundOn ? MF_CHECKED : 0), (UIntPtr)CmdMute, "Mute\tCtrl+Alt+M");
        AppendMenu(menu, MF_STRING | (_settings.ShowLeaderboard ? MF_CHECKED : 0), (UIntPtr)CmdLeaderboard, "Leaderboard\tCtrl+Alt+L");
        AppendMenu(menu, MF_STRING | (_paused ? MF_CHECKED : 0), (UIntPtr)CmdPause, "Pause\tCtrl+Alt+P");
        AppendMenu(menu, MF_STRING | (_hidden ? MF_CHECKED : 0), (UIntPtr)CmdHide, _away ? "Show over the full-screen app\tCtrl+Alt+H" : "Hide\tCtrl+Alt+H");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenu(menu, MF_STRING, (UIntPtr)CmdQuit, "Quit\tCtrl+Alt+Q");

        GetCursorPos(out var pt);
        SetForegroundWindow(_overlay.Handle); // required so the menu closes when you click elsewhere
        int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, pt.X, pt.Y, 0, _overlay.Handle, IntPtr.Zero);
        DestroyMenu(menu); // also destroys the submenus

        if (cmd >= CmdSizeBase && cmd < CmdSizeBase + Sizes.Length)
        {
            var s = _settings.Clone();
            s.Scale = Sizes[cmd - CmdSizeBase].Scale;
            ApplySettings(s);
            return;
        }
        if (cmd >= CmdScreenBase && cmd < CmdScreenBase + screens.Count)
        {
            var s = _settings.Clone();
            var picked = screens[cmd - CmdScreenBase];
            s.Monitor = picked.Primary ? "" : picked.Name;
            ApplySettings(s);
            return;
        }
        if (cmd >= CmdHandBase && cmd < CmdHandBase + 4)
        {
            SetHand((HandTool)(cmd - CmdHandBase));
            if (!_interactive) SetInteractive(true);
            return;
        }
        if (cmd >= CmdModeBase && cmd < CmdModeBase + Modes.Length)
        {
            var s = _settings.Clone();
            s.Mode = Modes[cmd - CmdModeBase].Mode;
            ApplySettings(s);
            return;
        }

        switch (cmd)
        {
            case CmdPanel: OpenPanel(); break;
            case CmdInteract: SetInteractive(!_interactive); break;
            case CmdDropWeapon: _game.DropWeapon(_game.Width * (0.2f + 0.6f * Random.Shared.NextSingle())); break;
            case CmdBoss: _game.SummonBoss(); break;
            case CmdTournament: _game.StartTournament(); break;
            case CmdPause: _paused = !_paused; break;
            case CmdHide: ToggleHidden(); break;
            case CmdMute: ToggleMute(); break;
            case CmdLeaderboard: ToggleLeaderboard(); break;
            case CmdAddFighter: _game.AddFighter(); break;
            case CmdQuit: _running = false; break;
        }
    }

    private static void TrySave()
    {
        try { _save?.Save(_savePath); } catch { /* not worth crashing over */ }
    }
}
