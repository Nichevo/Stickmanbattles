using System.Drawing;
using System.Windows.Forms;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>
/// The settings and stats window. It runs on its own thread; everything it changes is posted to the game thread,
/// and it reads a snapshot of the game twice a second.
/// </summary>
internal sealed partial class ControlPanel : Form
{
    // ------------------------------------------------------------------ opening from the game thread

    private static ControlPanel? _instance;
    private static readonly object Gate = new();
    private static bool _starting;

    public static void Open(PanelHost host)
    {
        lock (Gate)
        {
            if (_instance != null)
            {
                var p = _instance;
                try { p.BeginInvoke(() => { p.Show(); if (p.WindowState == FormWindowState.Minimized) p.WindowState = FormWindowState.Normal; p.Activate(); }); } catch { }
                return;
            }
            if (_starting) return;
            _starting = true;
        }
        var t = new Thread(() =>
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var panel = new ControlPanel(host);
            lock (Gate) { _instance = panel; _starting = false; }
            Application.Run(panel);
            lock (Gate) _instance = null;
        }) { IsBackground = true, Name = "Settings window" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    public static void Shutdown()
    {
        ControlPanel? p;
        lock (Gate) p = _instance;
        if (p == null) return;
        try { p.BeginInvoke(() => { p._closing = true; p.Close(); }); } catch { }
    }

    // ------------------------------------------------------------------ window

    private readonly PanelHost _host;
    private Settings _s;
    private bool _closing, _loading;
    private DateTime _lastLocalChange;
    private int _listVersion = -1;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };
    private readonly Font _bold;
    private readonly List<Action> _sync = new();   // sets each control to match _s
    private string? _shownFighter;

    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.DimGray, Padding = new Padding(0, 4, 0, 4) };
    private readonly Button _pause = new() { AutoSize = true };
    private readonly Label _soundState = new() { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };

    // fighters tab
    private readonly ListView _fighterList = new() { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, Height = 190, Dock = DockStyle.Top };
    private readonly TextBox _rename = new() { Width = 140, MaxLength = 16 };
    private readonly Label _fighterInfo = new() { AutoSize = true, MaximumSize = new Size(560, 0) };
    private readonly ComboBox _hat = Dropdown(), _armor = Dropdown(), _cape = Dropdown(), _trait = Dropdown(), _style = Dropdown();
    private readonly CheckBox _autoGear = new() { Text = "Dress automatically in the best gear it has unlocked", AutoSize = true };
    private readonly CheckBox _robot = new() { Text = "Robot body (needs the sci-fi set switched on)", AutoSize = true };
    private string? _selectedFighter;

    // betting tab
    private readonly Label _points = new() { AutoSize = true };
    private readonly ListBox _choices = new() { Width = 360, Height = 110 };
    private readonly NumericUpDown _amount = new() { Minimum = 1, Maximum = 100000, Value = 10, Width = 80 };
    private readonly Label _betMessage = new() { AutoSize = true, ForeColor = Color.DarkGreen };
    private readonly ListView _betHistory = new() { View = View.Details, FullRowSelect = true, Height = 180, Width = 560 };

    // kings tab
    private readonly Label _kingNow = new() { AutoSize = true };
    private readonly ListView _hall = new() { View = View.Details, FullRowSelect = true, Height = 150, Width = 560 };
    private readonly ListView _history = new() { View = View.Details, FullRowSelect = true, Height = 200, Width = 560 };
    private readonly Label _records = new() { AutoSize = true, MaximumSize = new Size(560, 0) };

    private ControlPanel(PanelHost host)
    {
        _host = host;
        _s = host.Snapshot()?.Settings.Clone() ?? new Settings();
        _bold = new Font(Font, FontStyle.Bold);
        Text = "Stickman Battles";
        Font = new Font("Segoe UI", 9f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 640);
        MinimumSize = new Size(560, 480);
        ShowInTaskbar = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(GameTab());
        tabs.TabPages.Add(DisplayTab());
        tabs.TabPages.Add(EventsTab());
        tabs.TabPages.Add(SoundTab());
        tabs.TabPages.Add(FightersTab());
        tabs.TabPages.Add(WeaponsTab());
        tabs.TabPages.Add(FamilyTab());
        tabs.TabPages.Add(LegendsTab());
        tabs.TabPages.Add(BettingTab());
        tabs.TabPages.Add(KingsTab());

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6), WrapContents = true };
        footer.Controls.Add(new Label
        {
            AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(700, 0),
            Text = "Hotkeys: Ctrl+Alt+S this window · M mute · I interact (grab, throw, cheer) · L leaderboard · P pause · H hide · Q quit",
        });
        footer.Controls.Add(Btn("Open data folder", () => _host.OpenFolder()));
        footer.Controls.Add(Btn("Forget everything...", () =>
        {
            if (MessageBox.Show(this, "Forget all learned tactics, scores, levels, gear, kings and bets?\nThis can't be undone.",
                    "Stickman Battles", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                _host.ResetAll();
        }));
        footer.Controls.Add(Btn("Quit Stickman Battles", () => _host.Quit()));
        footer.Controls.Add(Btn("Close", Hide));

        Controls.Add(tabs);
        Controls.Add(footer);

        _timer.Tick += (_, _) => RefreshFrom(_host.Snapshot());
        _timer.Start();
        Load += (_, _) => RefreshFrom(_host.Snapshot());
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Closing just hides the window; the game keeps running in the tray.
        if (!_closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
        _timer.Stop();
        base.OnFormClosing(e);
    }

    // ------------------------------------------------------------------ helpers

    private static ComboBox Dropdown() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };

    private static Button Btn(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, Margin = new Padding(3) };
        b.Click += (_, _) => click();
        return b;
    }

    private static FlowLayoutPanel Page() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10),
    };

    private static FlowLayoutPanel Row(params Control[] cs)
    {
        var r = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        r.Controls.AddRange(cs);
        return r;
    }

    private static Label Lbl(string text, int width = 0) => width > 0
        ? new Label { Text = text, Width = width, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 4, 0, 0) }
        : new Label { Text = text, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };

    private Label Heading(string text) => new() { Text = text, AutoSize = true, Font = _bold, Margin = new Padding(0, 10, 0, 2) };

    private static Label Note(string text) => new() { Text = text, AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(580, 0) };

    /// <summary>Change one setting and send the whole set to the game.</summary>
    private void Change(Action<Settings> edit)
    {
        if (_loading) return;
        _lastLocalChange = DateTime.UtcNow;
        edit(_s);
        _host.ApplySettings(_s.Clone());
    }

    private Control Check(string text, Func<Settings, bool> get, Action<Settings, bool> set)
    {
        var c = new CheckBox { Text = text, AutoSize = true, Checked = get(_s) };
        c.CheckedChanged += (_, _) => Change(s => set(s, c.Checked));
        _sync.Add(() => c.Checked = get(_s));
        return c;
    }

    private Control Choice<T>(string label, (string Text, T Value)[] options, Func<Settings, T> get, Action<Settings, T> set)
    {
        var combo = Dropdown();
        foreach (var o in options) combo.Items.Add(o.Text);
        int Current() => Math.Max(0, Array.FindIndex(options, o => EqualityComparer<T>.Default.Equals(o.Value, get(_s))));
        combo.SelectedIndex = Current();
        _sync.Add(() => { if (!combo.DroppedDown) combo.SelectedIndex = Current(); });
        combo.SelectedIndexChanged += (_, _) => Change(s => set(s, options[combo.SelectedIndex].Value));
        return Row(Lbl(label, 150), combo);
    }

    private Control Slider(string label, int min, int max, Func<Settings, int> get, Action<Settings, int> set, Func<int, string> show)
    {
        var bar = new TrackBar { Minimum = min, Maximum = max, Value = Math.Clamp(get(_s), min, max), Width = 230, TickStyle = TickStyle.None, AutoSize = false, Height = 28 };
        var value = Lbl(show(bar.Value));
        bar.ValueChanged += (_, _) => { value.Text = show(bar.Value); Change(s => set(s, bar.Value)); };
        _sync.Add(() => bar.Value = Math.Clamp(get(_s), min, max));
        return Row(Lbl(label, 150), bar, value);
    }

    private static readonly (string, EventRate)[] Rates =
        { ("Off", EventRate.Off), ("Rare", EventRate.Rare), ("Now and then", EventRate.Normal), ("Often", EventRate.Often) };

    // ------------------------------------------------------------------ tabs

    /// <summary>The monitors plugged in when the window was opened (plus the chosen one, if it isn't).</summary>
    private (string, string)[] ScreenChoices()
    {
        var all = Screens.All();
        var list = new List<(string, string)> { ("The main screen", "") };
        list.AddRange(all.Where(m => !m.Primary).Select(m => (ScreenRules.Describe(all, m), m.Name)));
        if (_s.Monitor != "" && all.All(m => m.Name != _s.Monitor)) list.Add(("Another screen (not plugged in, so using the main one)", _s.Monitor));
        return list.ToArray();
    }

    private TabPage GameTab()
    {
        var p = Page();
        p.Controls.Add(_status);
        p.Controls.Add(Heading("Fight"));
        p.Controls.Add(Choice("Mode", new[] { ("1 vs 1, king of the hill", GameMode.Duel), ("Teams", GameMode.Teams), ("Free for all", GameMode.FreeForAll) },
            s => s.Mode, (s, v) => s.Mode = v));
        p.Controls.Add(Slider("Team size", 2, 5, s => s.TeamSize, (s, v) => s.TeamSize = v, v => $"{v} vs {v}"));
        p.Controls.Add(Slider("Free-for-all fighters", 3, 10, s => s.Fighters, (s, v) => s.Fighters = v, v => v.ToString()));
        p.Controls.Add(Slider("Game speed", 3, 30, s => (int)MathF.Round(s.GameSpeed * 10), (s, v) => s.GameSpeed = v / 10f, v => $"{v / 10f:0.0}x"));
        p.Controls.Add(Check("Fighters learn from their fights", s => s.Learning, (s, v) => s.Learning = v));
        p.Controls.Add(Check("Level bonuses (a little more health and damage as they level up)", s => s.LevelBonuses, (s, v) => s.LevelBonuses = v));
        p.Controls.Add(Check("Fall damage", s => s.FallDamage, (s, v) => s.FallDamage = v));
        p.Controls.Add(Check("Sudden death when a fight drags on", s => s.SuddenDeath, (s, v) => s.SuddenDeath = v));

        p.Controls.Add(Heading("Arena"));
        p.Controls.Add(Choice("Arena", new[] { ("Strip above the taskbar", ArenaSize.Strip), ("Bottom half of the screen", ArenaSize.Half), ("Whole screen", ArenaSize.FullScreen) },
            s => s.Arena, (s, v) => s.Arena = v));
        p.Controls.Add(Choice("Screen", ScreenChoices(), s => s.Monitor, (s, v) => s.Monitor = v));
        p.Controls.Add(Choice("When something else is full-screen", new[]
        {
            ("Hide and pause", FullScreenMode.PauseAndHide), ("Hide, but keep fighting", FullScreenMode.HideOnly), ("Stay on top of it", FullScreenMode.Ignore),
        }, s => s.FullScreenApps, (s, v) => s.FullScreenApps = v));
        p.Controls.Add(Note("Games, videos and slide shows on the fighters' screen. Ctrl+Alt+H brings the fighters back while one is showing."));
        p.Controls.Add(Slider("Strip height", 120, 600, s => s.StripHeight, (s, v) => s.StripHeight = v, v => $"{v} px"));
        p.Controls.Add(Slider("Fighter size", 5, 30, s => (int)MathF.Round(s.Scale * 10), (s, v) => s.Scale = v / 10f, v => $"{v / 10f:0.0}x"));
        p.Controls.Add(Choice("Terrain", new[]
        {
            ("Flat ground", TerrainMode.None), ("Random ledges", TerrainMode.Generated), ("Tops of open windows", TerrainMode.Windows), ("Ledges and windows", TerrainMode.Both),
        }, s => s.Terrain, (s, v) => s.Terrain = v));
        p.Controls.Add(Note("Ledges need room to climb, so they appear with the half or whole screen arena (or a tall strip)."));

        p.Controls.Add(Heading("Events and extras"));
        p.Controls.Add(Choice("God hand", Enum.GetValues<HandTool>().Select(t => (Game.Describe(t), t)).ToArray(), s => s.Hand, (s, v) => s.Hand = v));
        p.Controls.Add(Note("Each event (bosses, legends, tanks, the kraken...) has its own rate on the Events tab, shown in times per hour."));
        p.Controls.Add(Check("Magic: healers heal their friends, necromancers raise skeletons", s => s.Magic, (s, v) => s.Magic = v));
        p.Controls.Add(Check("Taskbar events: now and then they raid the Start button, and they perk up when you plug in your charger", s => s.TaskbarEvents, (s, v) => s.TaskbarEvents = v));
        p.Controls.Add(Check("Daily challenge (worth 50 points; shown under the leaderboard)", s => s.DailyChallenges, (s, v) => s.DailyChallenges = v));
        p.Controls.Add(Check("Tiny kingdoms: winning teams build a village behind their castle (and the king's village grows in 1 vs 1)", s => s.Villages, (s, v) => s.Villages = v));
        p.Controls.Add(Check("Alien invasions: a flying saucer drops off greys, gloopers, squidlings, star brutes, bugs, raptors, a cyclotitan or a pack of mites", s => s.Aliens, (s, v) => s.Aliens = v));
        p.Controls.Add(Check("Horses: some fighters ride in, and lances joust", s => s.Mounts, (s, v) => s.Mounts = v));
        p.Controls.Add(Check("Dynasties: old fighters retire and their heirs (Rex II, Rex III...) inherit gear, grudges and know-how", s => s.Dynasties, (s, v) => s.Dynasties = v));
        p.Controls.Add(Check("Enchanted weapons: frost blades, vine whips, storm hammers, sun spears, shadow daggers, meteor staffs", s => s.Enchanted, (s, v) => s.Enchanted = v));
        p.Controls.Add(Check("Weapons from other eras: trench clubs, rifles, SMGs, flamethrowers, bazookas, plus tanks, biplanes and jeeps", s => s.Eras, (s, v) => s.Eras = v));
        p.Controls.Add(Check("Powder and steam weapons: muskets, blunderbusses, flintlock pistols, steam hammers and rivet guns", s => s.Powder, (s, v) => s.Powder = v));
        p.Controls.Add(Check("Legends: heroes, villains and beasts from history and myth, and superheroes and supervillains", s => s.Legends, (s, v) => s.Legends = v));
        p.Controls.Add(Check("Sci-fi set: plasma blades, laser guns, robot fighters, a robot boss and helper drones", s => s.SciFi, (s, v) => s.SciFi = v));
        p.Controls.Add(Check("Slow-motion knockouts", s => s.SlowMotion, (s, v) => s.SlowMotion = v));
        p.Controls.Add(Check("Ragdoll knockouts", s => s.Ragdolls, (s, v) => s.Ragdolls = v));
        p.Controls.Add(Check("War dogs (fighters sometimes bring one)", s => s.Companions, (s, v) => s.Companions = v));
        p.Controls.Add(Check("Birds and the odd cat wander through", s => s.Critters, (s, v) => s.Critters = v));
        p.Controls.Add(Check("Lots of critters (the old, busier amount)", s => s.LotsOfCritters, (s, v) => s.LotsOfCritters = v));
        p.Controls.Add(Check("Injuries: hard blows can hurt a leg or an arm", s => s.Injuries, (s, v) => s.Injuries = v));
        p.Controls.Add(Check("Team fights pair off into one-on-one duels", s => s.PairOff, (s, v) => s.PairOff = v));
        p.Controls.Add(Check("Treasure chests float down now and then", s => s.LootChests, (s, v) => s.LootChests = v));
        p.Controls.Add(Heading("Fighting styles"));
        p.Controls.Add(Check("Each fighter has a fighting style (duelist, brawler, fencer, berserker, guardian, acrobat) with its own stance and swings", s => s.FightingStyles, (s, v) => s.FightingStyles = v));
        p.Controls.Add(Heading("Personality"));
        p.Controls.Add(Check("Fighters have personalities (reckless, cowardly, show-off...) that change how they fight", s => s.Personalities, (s, v) => s.Personalities = v));
        p.Controls.Add(Check("Speech bubbles: taunts, celebrations and grudges", s => s.Taunts, (s, v) => s.Taunts = v));
        p.Controls.Add(Heading("Factions"));
        p.Controls.Add(Check("Team forts and raids (teams mode), and the king's banner (1 vs 1)", s => s.Forts, (s, v) => s.Forts = v));
        p.Controls.Add(Check("Raiders roll out catapults, ballistas and battering rams", s => s.SiegeWeapons, (s, v) => s.SiegeWeapons = v));
        p.Controls.Add(Choice("Fire", new[]
        {
            ("Off (raiders still burn buildings)", FireMode.Off), ("Light: fires are often put out", FireMode.Light), ("Harsh: fires spread and burn fast", FireMode.Harsh),
        }, s => s.Fire, (s, v) => s.Fire = v));
        p.Controls.Add(Check("Keep the kingdoms between sessions (off: they start from a bare fort each time, so you see them grow)", s => s.KingdomsCarryOver, (s, v) => s.KingdomsCarryOver = v));
        p.Controls.Add(Heading("Kingdoms"));
        var kingdoms = new[]
        {
            ("Random", KingdomChoice.Random), ("European", KingdomChoice.European), ("Japanese", KingdomChoice.Japanese), ("Highland clan", KingdomChoice.Highland),
            ("Harbour town", KingdomChoice.Harbour), ("Northern Raiders", KingdomChoice.Northern), ("Desert kingdom", KingdomChoice.Desert),
        };
        p.Controls.Add(Choice("Red's kingdom", kingdoms, s => s.RedKingdom, (s, v) => s.RedKingdom = v));
        p.Controls.Add(Choice("Blue's kingdom", kingdoms, s => s.BlueKingdom, (s, v) => s.BlueKingdom = v));
        p.Controls.Add(Note("Random gives the two sides different kingdoms, picked when a side starts from a bare fort. Naming one changes that side at once."));
        for (int k = 0; k < Game.CultureCount; k++)
        {
            string name = Game.CultureNames[k];
            p.Controls.Add(Check($"{kingdoms[k + 1].Item1} can turn up at random", s => !s.KingdomsLeftOut.Contains(name),
                (s, v) => s.KingdomsLeftOut = v ? s.KingdomsLeftOut.Where(n => n != name).ToList() : s.KingdomsLeftOut.Append(name).Distinct().ToList()));
        }
        p.Controls.Add(Check("Each kingdom's fighters favour its own weapons (katanas, axes, rapiers, scimitars and so on)", s => s.CultureWeapons, (s, v) => s.CultureWeapons = v));
        p.Controls.Add(Choice("Clothes", new[]
        {
            ("Everyone dresses like their homeland", ClothesMode.Everyone), ("Only in team battles", ClothesMode.TeamBattles), ("Off", ClothesMode.Off),
        }, s => s.CultureClothes, (s, v) => s.CultureClothes = v));
        p.Controls.Add(Heading("Ages (team battles)"));
        p.Controls.Add(Choice("Pace", new[]
        {
            ("Off: any weapon, castles as before", AgePace.Off), ("Slow", AgePace.Slow), ("Normal", AgePace.Normal), ("Fast", AgePace.Fast),
        }, s => s.TechAges, (s, v) => s.TechAges = v));
        var ages = Enum.GetValues<Age>().Select(a => (Game.AgeNames[(int)a], a)).ToArray();
        p.Controls.Add(Choice("Start in", ages, s => s.FirstAge, (s, v) => { s.FirstAge = v; if (s.LastAge < v) s.LastAge = v; }));
        p.Controls.Add(Choice("Stop at", ages, s => s.LastAge, (s, v) => { s.LastAge = v; if (s.FirstAge > v) s.FirstAge = v; }));
        var picks = new[] { ("Their leader decides", UpgradeChoice.Leader), ("Always attack", UpgradeChoice.Attack), ("Always defence", UpgradeChoice.Defence) };
        p.Controls.Add(Choice("Red's upgrades", picks, s => s.RedUpgrades, (s, v) => s.RedUpgrades = v));
        p.Controls.Add(Choice("Blue's upgrades", picks, s => s.BlueUpgrades, (s, v) => s.BlueUpgrades = v));
        p.Controls.Add(Note("Each side learns from knockouts, quiet spells and special buildings, and moves from Wood to Stone, Iron, Gunpowder and Steam on its own. "
            + "Weapons, castles and villages follow. Half way through each age a side picks one of two upgrades."));
        p.Controls.Add(Row(
            Btn("Red: next age", () => _host.Post(g => g.EnterNextAge(0))),
            Btn("Blue: next age", () => _host.Post(g => g.EnterNextAge(1)))));
        p.Controls.Add(Check("Bombs blast holes in ledges; teams build barricades and fighters build ladders", s => s.Building, (s, v) => s.Building = v));
        p.Controls.Add(Heading("Do it now"));
        p.Controls.Add(Row(
            Btn("Start a raid", () => _host.Post(g => g.StartRaid())),
            Btn("Set a village on fire", () => _host.Post(g => g.SetVillageAlight(new Random().Next(2)))),
            Btn("Aliens seize a castle (during an invasion)", () => _host.Post(g => g.AliensSeizeCastle())),
            Btn("Drop a treasure chest", () => _host.Post(g => g.DropChest())),
            Btn("Summon a boss now", () => _host.Post(g => g.SummonBoss())),
            Btn("Summon a giant", () => _host.Post(g => g.SummonGiant())),
            Btn("Summon a dragon", () => _host.Post(g => g.SummonDragon())),
            Btn("Summon a robot", () => _host.Post(g => g.SummonRobot())),
            Btn("Raid the Start button", () => _host.Post(g => g.StartStartRaid())),
            Btn("Alien invasion!", () => _host.Post(g => g.StartInvasion())),
            Btn("Every kind of alien", () => _host.Post(g => g.InvadeWith(Enum.GetValues<AlienKind>()))),
            Btn("Start a tournament", () => _host.Post(g => g.StartTournament())),
            Btn("End tournament", () => _host.Post(g => g.EndTournament()))));
        p.Controls.Add(Row(
            Btn("Drop a weapon crate", () => _host.Post(g => g.DropWeapon(g.Width * (0.2f + 0.6f * Random.Shared.NextSingle())))),
            Btn("Add a fighter", () => _host.Post(g => g.AddFighter())),
            Btn("New ledges", () => _host.Post(g => g.RegenerateTerrain())),
            _pause));
        _pause.Click += (_, _) => _host.TogglePause();
        return new TabPage("Game") { Controls = { p } };
    }

    private TabPage DisplayTab()
    {
        var p = Page();
        p.Controls.Add(Heading("Weather and time of day"));
        p.Controls.Add(Choice("Weather", new[]
        {
            ("Follow the seasons", WeatherSetting.Seasons), ("Always clear", WeatherSetting.Clear), ("Rain", WeatherSetting.Rain),
            ("Thunderstorms", WeatherSetting.Storm), ("Snow", WeatherSetting.Snow), ("No weather or seasons at all", WeatherSetting.Off),
        }, s => s.Weather, (s, v) => s.Weather = v));
        p.Controls.Add(Choice("Hemisphere", new[] { ("Guess from my time zone", Hemisphere.Auto), ("Northern", Hemisphere.North), ("Southern", Hemisphere.South) },
            s => s.Hemisphere, (s, v) => s.Hemisphere = v));
        p.Controls.Add(Check("Night falls on your PC's clock (stars, and the fighters light lanterns)", s => s.DayNight, (s, v) => s.DayNight = v));
        p.Controls.Add(Check("Seasonal touches: snow settling, autumn leaves, spring flowers, summer fireflies", s => s.SeasonalTouches, (s, v) => s.SeasonalTouches = v));
        p.Controls.Add(Note("Rain puts fires out faster and snow slows everyone down a little."));
        p.Controls.Add(Heading("Look"));
        p.Controls.Add(Check("v5 look: shaded, lit fighters, metal sheen and soft shadows (untick for the classic flat look)", s => !s.ClassicLook, (s, v) => s.ClassicLook = !v));
        p.Controls.Add(Check("Smooth fight animation: planted feet, weighty swings and hits that knock them the right way", s => s.SmoothAnimation, (s, v) => s.SmoothAnimation = v));
        p.Controls.Add(Choice("Backdrop", new[]
        {
            ("None, see-through", Backdrop.None), ("Changes with the action", Backdrop.Auto), ("Colosseum", Backdrop.Colosseum),
            ("Castle walls", Backdrop.Castle), ("Trenches", Backdrop.Trench), ("Moon base", Backdrop.MoonBase),
        }, s => s.Backdrop, (s, v) => s.Backdrop = v));
        p.Controls.Add(Check("Screen shake on big hits, crashes and slams", s => s.ScreenShake, (s, v) => s.ScreenShake = v));
        p.Controls.Add(Check("Skill stars over each fighter's name", s => s.ShowStars, (s, v) => s.ShowStars = v));
        p.Controls.Add(Check("Instant replay of the best knockout, in slow motion in the corner", s => s.InstantReplay, (s, v) => s.InstantReplay = v));
        p.Controls.Add(Check("Compatibility renderer (older and flatter, try it if the game looks wrong or won't draw)", s => s.CompatRenderer, (s, v) => s.CompatRenderer = v));
        p.Controls.Add(Heading("On screen"));
        p.Controls.Add(Check("Announcer box that calls the action", s => s.Commentator, (s, v) => s.Commentator = v));
        p.Controls.Add(Check("Names, health bars and the score line", s => s.ShowHud, (s, v) => s.ShowHud = v));
        p.Controls.Add(Check("Damage numbers", s => s.ShowDamageNumbers, (s, v) => s.ShowDamageNumbers = v));
        p.Controls.Add(Check("Leaderboard (Ctrl+Alt+L)", s => s.ShowLeaderboard, (s, v) => s.ShowLeaderboard = v));
        p.Controls.Add(Choice("Leaderboard corner", new[] { ("Top right", Corner.TopRight), ("Top left", Corner.TopLeft) },
            s => s.LeaderboardCorner, (s, v) => s.LeaderboardCorner = v));
        p.Controls.Add(Check("Show the current king and longest reign on the leaderboard", s => s.ShowReignsOnLeaderboard, (s, v) => s.ShowReignsOnLeaderboard = v));
        p.Controls.Add(Slider("Frames per second", 15, 60, s => s.Fps, (s, v) => s.Fps = v, v => v.ToString()));
        p.Controls.Add(Note("Lower frame rates use less CPU, which helps with the whole-screen arena."));
        p.Controls.Add(Heading("Reactions"));
        p.Controls.Add(Check("Fighters flinch from a fast mouse; birds and rabbits scatter", s => s.ReactToMouse, (s, v) => s.ReactToMouse = v));
        p.Controls.Add(Check("Lots of typing fires the fighters up", s => s.ReactToTyping, (s, v) => s.ReactToTyping = v));
        p.Controls.Add(Note("Typing is only counted (how many keys, never which ones), and nothing leaves your computer."));
        return new TabPage("Display") { Controls = { p } };
    }

    private TabPage SoundTab()
    {
        var p = Page();
        p.Controls.Add(Heading("Sound"));
        p.Controls.Add(Check("Sound on", s => s.SoundOn, (s, v) => s.SoundOn = v));
        p.Controls.Add(Slider("Volume", 0, 100, s => (int)MathF.Round(s.Volume * 100), (s, v) => s.Volume = v / 100f, v => $"{v}%"));
        p.Controls.Add(_soundState);
        p.Controls.Add(Row(Btn("Play a test sound", () => _host.TestSound())));
        p.Controls.Add(Note("Ctrl+Alt+M mutes or unmutes at any time. Sounds are made by the app itself and kept quiet."));
        return new TabPage("Sound") { Controls = { p } };
    }

    private TabPage FightersTab()
    {
        var p = Page();
        _fighterList.Dock = DockStyle.None;
        _fighterList.Width = 680;
        foreach (var (h, w) in new[] { ("Fighter", 90), ("Lv", 36), ("Wins", 48), ("Losses", 52), ("Parries", 56), ("Best streak", 74), ("Rival", 70), ("Personality", 80), ("Style", 72), ("Holding", 120) })
            _fighterList.Columns.Add(h, w);
        _fighterList.SelectedIndexChanged += (_, _) =>
        {
            if (_fighterList.SelectedItems.Count == 0) return;
            _selectedFighter = (string)_fighterList.SelectedItems[0].Tag!;
            ShowFighter(_host.Snapshot());
        };
        p.Controls.Add(_fighterList);
        p.Controls.Add(_fighterInfo);
        p.Controls.Add(Row(Lbl("Name", 60), _rename, Btn("Rename", () =>
        {
            var id = _selectedFighter; var name = _rename.Text.Trim();
            if (id == null || name.Length == 0) return;
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) r.DisplayName = name; Renamed?.Invoke(); });
        })));
        p.Controls.Add(Row(Lbl("Personality", 60), _trait));
        foreach (var t in Game.AllTraits) _trait.Items.Add(Game.Describe(t));
        _trait.Width = 300;
        _trait.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _selectedFighter == null || _trait.SelectedIndex < 0) return;
            var id = _selectedFighter; var trait = Game.AllTraits[_trait.SelectedIndex].ToString();
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) { r.Trait = trait; Renamed?.Invoke(); } });
        };
        p.Controls.Add(Row(Lbl("Style", 60), _style));
        foreach (var st in Game.AllStyles) _style.Items.Add(Game.Describe(st));
        _style.Width = 300;
        _style.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _selectedFighter == null || _style.SelectedIndex < 0) return;
            var id = _selectedFighter; var style = Game.AllStyles[_style.SelectedIndex].ToString();
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) { r.Style = style; Renamed?.Invoke(); } });
        };
        p.Controls.Add(Heading("Gear (pick anything to award it)"));
        p.Controls.Add(Row(Lbl("Hat", 60), _hat));
        p.Controls.Add(Row(Lbl("Armour", 60), _armor));
        p.Controls.Add(Row(Lbl("Cape", 60), _cape));
        p.Controls.Add(_autoGear);
        foreach (var (combo, slot) in new[] { (_hat, GearSlot.Hat), (_armor, GearSlot.Armor), (_cape, GearSlot.Cape) })
        {
            var options = GearCatalog.All.Where(g => g.Slot == slot).ToList();
            combo.Items.Add("(none)");
            foreach (var g in options)
                combo.Items.Add(g.UnlockLevel > 0 ? $"{g.Name} (unlocks at level {g.UnlockLevel})" : $"{g.Name} (award only)");
            var c = combo; var sl = slot;
            c.SelectedIndexChanged += (_, _) =>
            {
                if (_loading || _selectedFighter == null || c.SelectedIndex < 0) return;
                var id = _selectedFighter;
                string gear = c.SelectedIndex == 0 ? "" : options[c.SelectedIndex - 1].Id;
                _host.Post(g =>
                {
                    if (!g.Save.Fighters.TryGetValue(id, out var r)) return;
                    r.AutoGear = false; // you're dressing it now
                    if (gear == "") r.SetSlot(sl, "");
                    else GearCatalog.Award(r, gear);
                    Renamed?.Invoke();
                });
                _loading = true; _autoGear.Checked = false; _loading = false;
            };
        }
        p.Controls.Add(_robot);
        _robot.CheckedChanged += (_, _) =>
        {
            if (_loading || _selectedFighter == null) return;
            var id = _selectedFighter; bool on = _robot.Checked;
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) { r.Robot = on; Renamed?.Invoke(); } });
        };
        _autoGear.CheckedChanged += (_, _) =>
        {
            if (_loading || _selectedFighter == null) return;
            var id = _selectedFighter; bool on = _autoGear.Checked;
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) { r.AutoGear = on; if (on) GearCatalog.EquipBest(r); Renamed?.Invoke(); } });
        };
        p.Controls.Add(Heading("Do something nice"));
        p.Controls.Add(Row(
            Btn("Cheer them on", () => WithFighter((g, f) => g.Cheer(f))),
            Btn("Give them a war dog", () => WithFighter((g, f) => g.GivePet(f))),
            Btn("Retire (heir takes over)", () => WithFighter((g, f) => g.Retire(f))),
            Btn("Give them a horse", () => WithFighter((g, f) => g.GiveHorse(f))),
            Btn("Give them a drone", () => WithFighter((g, f) => { if (g.Settings.SciFi) g.GiveDrone(f); })),
            Btn("Forget what it learned", () =>
            {
                var id = _selectedFighter;
                if (id == null) return;
                if (MessageBox.Show(this, "Forget this fighter's learned tactics and what it knows about its opponents?", "Stickman Battles",
                        MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) { r.Brain = new BrainData(); r.Reads.Clear(); } });
            })));
        return new TabPage("Fighters") { Controls = { p } };
    }

    /// <summary>Raised on the game thread after a rename or gear change, so the lists refresh.</summary>
    public static Action? Renamed;

    private void WithFighter(Action<Game, Fighter> act)
    {
        var id = _selectedFighter;
        if (id == null) return;
        _host.Post(g => { var f = g.Fighters.FirstOrDefault(x => x.Name == id && x.Alive); if (f != null) act(g, f); });
    }

    private TabPage BettingTab()
    {
        var p = Page();
        p.Controls.Add(_points);
        p.Controls.Add(Note("Bet on who scores the next knockout. Bets open when a new fight starts. Odds depend on records, levels and health."));
        p.Controls.Add(_choices);
        p.Controls.Add(Row(Lbl("Points", 50), _amount, Btn("Place bet", () =>
        {
            if (_choices.SelectedIndex < 0) { _betMessage.Text = "Pick who you think will win."; return; }
            var snap = _host.Snapshot();
            if (snap == null || _choices.SelectedIndex >= snap.Choices.Length) return;
            var pick = snap.Choices[_choices.SelectedIndex].Id;
            int amount = (int)_amount.Value;
            _host.Post(g =>
            {
                var msg = g.PlaceBet(pick, amount);
                try { BeginInvoke(() => _betMessage.Text = msg); } catch { }
            });
        })));
        p.Controls.Add(_betMessage);
        p.Controls.Add(Heading("Your bets"));
        foreach (var (h, w) in new[] { ("When", 120), ("On", 150), ("Points", 60), ("Odds", 50), ("Result", 120) }) _betHistory.Columns.Add(h, w);
        p.Controls.Add(_betHistory);
        return new TabPage("Betting") { Controls = { p } };
    }

    private TabPage KingsTab()
    {
        var p = Page();
        p.Controls.Add(_kingNow);
        p.Controls.Add(Note("In 1 vs 1 mode the winner stays on as king of the hill. A reign counts the challengers the king beat before losing."));
        p.Controls.Add(Heading("Hall of fame (longest reigns)"));
        foreach (var (h, w) in new[] { ("#", 30), ("King", 100), ("Beaten", 60), ("Weapon", 150), ("When", 130) }) _hall.Columns.Add(h, w);
        p.Controls.Add(_hall);
        p.Controls.Add(Heading("Every king, newest first"));
        foreach (var (h, w) in new[] { ("King", 90), ("Beaten", 56), ("Weapon", 130), ("Crowned", 110), ("Dethroned by", 100) }) _history.Columns.Add(h, w);
        p.Controls.Add(_history);
        p.Controls.Add(Heading("Records"));
        p.Controls.Add(_records);
        return new TabPage("Kings") { Controls = { p } };
    }

    // ------------------------------------------------------------------ refresh

    private void RefreshFrom(PanelSnapshot? snap)
    {
        if (snap == null || !Visible) return;
        _status.Text = snap.Status;
        _pause.Text = snap.Paused ? "Resume" : "Pause";
        _soundState.Text = snap.Muted || !snap.Settings.SoundOn ? "Sound is off." : $"Sound is on at {snap.Settings.Volume * 100:0}%.";
        _points.Text = $"You have {snap.Points} points (best ever {snap.BestPoints})." + (snap.OpenBet != null ? $"   Riding: {snap.OpenBet}" : snap.BetsOpen ? "   Bets are open!" : "   Bets are closed until the next fight.");
        // Pick up changes made elsewhere (tray menu, hotkeys) so the next change here doesn't undo them, and show them.
        if ((DateTime.UtcNow - _lastLocalChange).TotalSeconds > 1.5)
        {
            _s = snap.Settings.Clone();
            _loading = true;
            foreach (var sync in _sync) sync();
            _loading = false;
        }

        RefreshV5(snap);

        var choiceText = snap.Choices.Select(c => $"{c.Name}  pays {c.Odds:0.0}x").ToArray();
        if (!_choices.Items.Cast<string>().SequenceEqual(choiceText))
        {
            int sel = _choices.SelectedIndex;
            _choices.Items.Clear();
            _choices.Items.AddRange(choiceText);
            if (sel >= 0 && sel < _choices.Items.Count) _choices.SelectedIndex = sel;
        }

        if (snap.ListVersion == _listVersion) { if (_selectedFighter != null) ShowFighterInfo(snap); return; }
        _listVersion = snap.ListVersion;

        _fighterList.BeginUpdate();
        _fighterList.Items.Clear();
        foreach (var f in snap.Fighters.OrderByDescending(f => f.Wins))
        {
            var it = new ListViewItem(new[] { f.Shown, f.Level.ToString(), f.Wins.ToString(), f.Losses.ToString(), f.Parries.ToString(), f.BestStreak.ToString(), f.Rival ?? "", f.Trait, f.Style, f.NowHolding ?? "(resting)" })
            {
                Tag = f.Id, ForeColor = Color.FromArgb(f.Color.R, f.Color.G, f.Color.B), Selected = f.Id == _selectedFighter,
            };
            _fighterList.Items.Add(it);
        }
        _fighterList.EndUpdate();
        ShowFighter(snap);

        _betHistory.BeginUpdate();
        _betHistory.Items.Clear();
        foreach (var b in snap.Bets.Reverse().Take(100))
            _betHistory.Items.Add(new ListViewItem(new[]
            {
                b.When.ToString("g"), b.PickName, b.Amount.ToString(), $"{b.Odds:0.0}x",
                !b.Settled ? "riding..." : b.Payout > 0 ? $"won {b.Payout}" : $"lost {b.Amount}",
            }));
        _betHistory.EndUpdate();

        var cur = snap.Reigns.LastOrDefault(r => r.Ended == null);
        _kingNow.Text = cur != null ? $"King of the hill: {cur.KingName}, {cur.Survived} challengers beaten so far ({cur.Weapon})." : "No king yet.";
        _hall.BeginUpdate();
        _hall.Items.Clear();
        int rank = 1;
        foreach (var r in snap.Reigns.OrderByDescending(r => r.Survived).ThenBy(r => r.Started).Take(10))
            _hall.Items.Add(new ListViewItem(new[] { (rank++).ToString(), r.KingName + (r.Ended == null ? " (reigning)" : ""), r.Survived.ToString(), r.Weapon, r.Started.ToString("g") }));
        _hall.EndUpdate();
        _history.BeginUpdate();
        _history.Items.Clear();
        foreach (var r in snap.Reigns.Reverse().Take(200))
            _history.Items.Add(new ListViewItem(new[] { r.KingName, r.Survived.ToString(), r.Weapon, r.Started.ToString("g"), r.Ended == null ? "(still king)" : r.EndedBy }));
        _history.EndUpdate();

        string Top(Func<FighterRow, int> by, string what)
        {
            var f = snap.Fighters.OrderByDescending(by).FirstOrDefault();
            return f == null || by(f) == 0 ? "" : $"{what}: {f.Shown} ({by(f)})\n";
        }
        _records.Text = $"Fights: {snap.Rounds}   Tournaments: {snap.TournamentsHeld}   Bosses slain: {snap.BossesSlain}\n"
            + Top(f => f.Wins, "Most wins") + Top(f => f.BestStreak, "Longest winning streak") + Top(f => f.Tournaments, "Most tournament wins")
            + Top(f => f.BossKills, "Most bosses slain") + Top(f => f.Parries, "Most parries") + Top(f => f.Level, "Highest level");
    }

    private void ShowFighter(PanelSnapshot? snap)
    {
        if (snap == null) return;
        var f = snap.Fighters.FirstOrDefault(x => x.Id == _selectedFighter);
        if (f == null) { _fighterInfo.Text = "Pick a fighter above to rename it, dress it, or give it a dog."; return; }
        _loading = true;
        // This runs after every knockout: don't wipe a name you're half way through typing, or a list you have open.
        if (_shownFighter != f.Id || !_rename.Focused) _rename.Text = f.Shown;
        _shownFighter = f.Id;
        void Pick(ComboBox c, GearSlot slot, string id)
        {
            if (c.DroppedDown) return;
            var options = GearCatalog.All.Where(g => g.Slot == slot).ToList();
            c.SelectedIndex = id == "" ? 0 : options.FindIndex(g => g.Id == id) + 1;
        }
        Pick(_hat, GearSlot.Hat, f.Hat);
        Pick(_armor, GearSlot.Armor, f.Armor);
        Pick(_cape, GearSlot.Cape, f.Cape);
        _autoGear.Checked = f.AutoGear;
        _robot.Checked = f.Robot;
        if (!_trait.DroppedDown) _trait.SelectedIndex = Math.Max(0, Array.FindIndex(Game.AllTraits, t => t.ToString() == f.Trait));
        if (!_style.DroppedDown) _style.SelectedIndex = Math.Max(0, Array.FindIndex(Game.AllStyles, t => t.ToString() == f.Style));
        _loading = false;
        ShowFighterInfo(snap);
    }

    private void ShowFighterInfo(PanelSnapshot snap)
    {
        var f = snap.Fighters.FirstOrDefault(x => x.Id == _selectedFighter);
        if (f == null) return;
        string owned = string.Join(", ", f.Owned.Select(GearCatalog.Get).Where(g => g != null).Select(g => g!.Name));
        _fighterInfo.Text = $"{f.Shown} (the {f.Id.ToLowerInvariant()} fighter) · level {f.Level}, {f.Xp}/{f.XpForNext} XP · "
            + $"{f.Wins} wins, {f.Losses} losses, {f.Parries} parries, {f.Dodges} dodges · tournaments won {f.Tournaments}, bosses slain {f.BossKills}\n"
            + $"Best weapon so far: {f.BestWeapon} · has studied {f.Habits} opponents' habits"
            + (f.Rival != null ? $" · rival: {f.Rival}" : "") + "\n"
            + $"Owns: {(owned.Length > 0 ? owned : "nothing yet")}"
            + (f.Ancestors.Length > 0 ? $"\nFamily ({f.FamilyWins + f.Wins} wins over {f.Generation} generations): " + string.Join(" · ", f.Ancestors) : "");
    }
}
