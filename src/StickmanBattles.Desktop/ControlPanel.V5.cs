using System.Drawing;
using System.Windows.Forms;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>v5 tabs: events with times per hour, the family tree and matchmaker, and the Hall of Legends.</summary>
internal sealed partial class ControlPanel
{
    // ------------------------------------------------------------------ events

    private readonly List<(EventKind Kind, ComboBox Combo, Label State)> _eventRows = new();

    private static readonly Dictionary<string, string> EventNeeds = new()
    {
        ["robot"] = "the sci-fi set", ["mech"] = "the sci-fi set", ["aliens"] = "alien invasions",
        ["villain"] = "Legends", ["beast"] = "Legends", ["supervillain"] = "Legends", ["hero"] = "Legends",
        ["tank"] = "weapons from other eras", ["biplane"] = "weapons from other eras", ["jeep"] = "weapons from other eras and horses",
    };

    private EventRate RateFor(EventKind k) =>
        _s.EventRates.TryGetValue(k.Key, out var s) && Enum.TryParse<EventRate>(s, out var r) ? r
        : k.Group switch { "Bosses" => _s.Bosses, "Tournaments" => _s.Tournaments, _ => _s.WorldEvents };

    private TabPage EventsTab()
    {
        var p = Page();
        p.Controls.Add(Heading("How often things happen"));
        p.Controls.Add(Note("Each event has its own rate, shown as roughly how often it turns up while the game is running. "
            + "Big events (bosses, legends, giants, invasions, the kraken...) take turns with a short breather between them, "
            + "so if you set lots of them to Often they'll come a little less often than listed. \"Now\" starts one straight away."));
        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Margin = new Padding(0, 6, 0, 0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        string? lastGroup = null;
        foreach (var k in Game.EventKinds)
        {
            string group = k.Group == "World" ? (k.Big ? "World events" : "Visits and drop-ins") : k.Group;
            if (group != lastGroup)
            {
                var h = Heading(group);
                grid.Controls.Add(h);
                grid.SetColumnSpan(h, 4);
                lastGroup = group;
            }
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
            combo.Items.Add("Off");
            combo.Items.Add($"Rare: {Game.PerHourText(k.PerHour[0])}");
            combo.Items.Add($"Now and then: {Game.PerHourText(k.PerHour[1])}");
            combo.Items.Add($"Often: {Game.PerHourText(k.PerHour[2])}");
            combo.SelectedIndex = (int)RateFor(k);
            var kind = k;
            combo.SelectedIndexChanged += (_, _) => Change(s => s.EventRates[kind.Key] = ((EventRate)combo.SelectedIndex).ToString());
            var state = new Label { AutoSize = true, ForeColor = Color.DimGray, Padding = new Padding(0, 5, 0, 0), MaximumSize = new Size(240, 0) };
            var now = Btn("Now", () => _host.Post(g =>
            {
                if (!kind.Start(g)) return;
                g.Save.EventCounts[kind.Key] = g.Save.EventCounts.GetValueOrDefault(kind.Key) + 1;
                g.Save.EventLast[kind.Key] = DateTime.Now;
            }));
            grid.Controls.Add(Lbl(k.Name, 150));
            grid.Controls.Add(combo);
            grid.Controls.Add(state);
            grid.Controls.Add(now);
            _eventRows.Add((k, combo, state));
        }
        p.Controls.Add(grid);
        p.Controls.Add(Heading("Smaller things"));
        p.Controls.Add(Note("Treasure chests float down about once every 1½ minutes (switch them off on the Game tab). "
            + "Birds and the odd cat wander through every half a minute or so, and a fighter brings a war dog in about one fight in eight."));
        return new TabPage("Events") { Controls = { p } };
    }

    private void RefreshEvents(PanelSnapshot snap)
    {
        bool sync = (DateTime.UtcNow - _lastLocalChange).TotalSeconds > 1.5;
        foreach (var (k, combo, state) in _eventRows)
        {
            if (sync && combo.SelectedIndex != (int)RateFor(k)) { _loading = true; combo.SelectedIndex = (int)RateFor(k); _loading = false; }
            var row = snap.Events.FirstOrDefault(e => e.Key == k.Key);
            if (row == null) continue;
            string text;
            if (!row.Allowed) text = $"Switched off: needs {EventNeeds.GetValueOrDefault(k.Key, "another setting")} on";
            else if (RateFor(k) == EventRate.Off) text = "Off";
            else if (row.Next is not { } next) text = "Starting up...";
            else if (next < 1) text = "Due now, waiting its turn";
            else text = next < 90 ? $"Next in about {next:0} seconds" : $"Next in about {next / 60:0} minutes";
            if (row.Count > 0)
                text += $" · seen {row.Count} {(row.Count == 1 ? "time" : "times")}" + (row.Last is { } l ? $", last {Ago(l)}" : "");
            if (state.Text != text) state.Text = text;
        }
    }

    private static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return "just now";
        if (d.TotalMinutes < 90) return $"{d.TotalMinutes:0} min ago";
        if (d.TotalHours < 36) return $"{d.TotalHours:0} hours ago";
        return t.ToString("d MMM");
    }

    // ------------------------------------------------------------------ weapons and counters

    private TabPage WeaponsTab()
    {
        var p = Page();
        p.Controls.Add(Heading("Which weapon beats which"));
        p.Controls.Add(Note("Melee weapons come in three kinds, and each has the edge on one other kind. A hit with the edge does extra damage "
            + "and pops up \"counter!\". Over a fighter's head the weapon name is coloured by its kind, with a little ^ when it has the edge on whoever it's facing."));
        foreach (var (a, b) in new[] { (WeaponClass.Heavy, WeaponClass.Blade), (WeaponClass.Reach, WeaponClass.Heavy), (WeaponClass.Blade, WeaponClass.Reach) })
        {
            var col = Game.ClassColor(a);
            p.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, 3, 0, 0), ForeColor = Color.FromArgb(col.R, col.G, col.B),
                Text = $"{char.ToUpper(Game.ClassName(a)[0])}{Game.ClassName(a)[1..]}s beat {Game.ClassName(b)}s: {Game.WhyBeats(a)}.",
            });
        }
        p.Controls.Add(Note("Also: long weapons are best against riders, heavy weapons crack shields until they shatter, and a heavy blow can snap a light blade or staff. "
            + "Shields are the answer to arrows and bullets."));
        var list = new ListView { View = View.Details, FullRowSelect = true, Height = 300, Width = 740 };
        foreach (var (h, w) in new[] { ("Weapon", 150), ("Kind", 110), ("Beats", 120), ("Weak against", 120), ("Notes and ages", 220) }) list.Columns.Add(h, w);
        WeaponClass[] melee = { WeaponClass.Blade, WeaponClass.Heavy, WeaponClass.Reach };
        foreach (var w in Armory.Weapons.OrderBy(w => Game.ClassOf(w)).ThenBy(w => w.Name))
        {
            var c = Game.ClassOf(w);
            string beats = melee.Where(o => Game.Beats(c, o)).Select(Game.ClassName).FirstOrDefault() ?? "";
            string weak = melee.Where(o => Game.Beats(o, c)).Select(Game.ClassName).FirstOrDefault() ?? (c is WeaponClass.Ranged or WeaponClass.Magic ? "shields, and getting rushed" : "");
            var notes = new List<string>();
            if (c == WeaponClass.Heavy) notes.Add("splits shields");
            if (c == WeaponClass.Reach) notes.Add("unhorses riders");
            if (Game.Fragile(w)) notes.Add("can snap");
            var (from, to) = Game.AgesOf(w);
            notes.Add(from == Age.Wood && to == Age.Steam ? "every age" : from == to ? $"{from}" : $"{from} to {to}");
            if (w.Special != WeaponSpecial.None) notes.Add(w.Special.ToString().ToLowerInvariant());
            var col = Game.ClassColor(c);
            list.Items.Add(new ListViewItem(new[] { w.Name, Game.ClassName(c), beats, weak, string.Join(", ", notes) }) { ForeColor = Color.FromArgb(col.R, col.G, col.B) });
        }
        p.Controls.Add(list);
        p.Controls.Add(Heading("Kingdom landmarks"));
        p.Controls.Add(Note("In teams mode, a team whose fort is a castle builds houses, and then landmarks, faster when it's ahead. "
            + "In 1 vs 1 the king's village grows with every challenger beaten. Each of the six kingdoms has its own four landmarks. "
            + "Raiders torch the newest building first, and explosions or fire magic nearby can set it alight."));
        for (int cul = 0; cul < Game.CultureCount; cul++)
        {
            p.Controls.Add(new Label { AutoSize = true, Text = $"{char.ToUpper(Game.KingdomNames[cul][0])}{Game.KingdomNames[cul][1..]}", Font = _bold, Margin = new Padding(0, 6, 0, 0) });
            for (int i = 0; i < Game.MaxLandmarks; i++)
            {
                string name = Game.LandmarkPlain(cul, i);
                p.Controls.Add(new Label { AutoSize = true, Text = $"{i + 1}. {char.ToUpper(name[0])}{name[1..]}: {Game.LandmarkPerk(cul, i)}", Margin = new Padding(0, 2, 0, 0) });
            }
        }
        p.Controls.Add(Heading("Upgrades in each age"));
        for (int a = 0; a < Game.AgeCount; a++)
        {
            var (attack, defence) = (Game.AgeUpgrades[a][0], Game.AgeUpgrades[a][1]);
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(680, 0), Text = $"{Game.AgeNames[a]}: {attack.Name} ({attack.Perk}), or {defence.Name} ({defence.Perk}).", Margin = new Padding(0, 3, 0, 0) });
        }
        return new TabPage("Weapons") { Controls = { p } };
    }

    // ------------------------------------------------------------------ family

    private readonly ListBox _families = new() { Width = 170, Height = 360 };
    private readonly PictureBox _crest = new() { Width = 110, Height = 120, SizeMode = PictureBoxSizeMode.Normal };
    private readonly Label _familyInfo = new() { AutoSize = true, MaximumSize = new Size(420, 0) };
    private readonly ComboBox _match = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly ListView _tree = new() { View = View.Details, FullRowSelect = true, Height = 170, Width = 560 };
    private string[] _familyIds = Array.Empty<string>();
    private string? _familySel, _familyShown;

    private TabPage FamilyTab()
    {
        var p = Page();
        p.Controls.Add(Note("When a fighter retires, its heir is the child of two fighters and inherits a blend of both: strength, toughness, speed, reach and reflexes, "
            + "plus gifts and flaws that can skip a generation. Each family's crest gets grander as the generations pass."));
        var right = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        right.Controls.Add(Row(_crest, _familyInfo));
        right.Controls.Add(Heading("Matchmaker"));
        right.Controls.Add(Note("Pick who this fighter's next heir will be with. Leave it to them and they'll pick an admired rival or a strong fighter."));
        right.Controls.Add(Row(Lbl("Next heir with", 100), _match));
        p.Controls.Add(Row(_families, right));
        p.Controls.Add(Heading("Family tree, oldest first"));
        foreach (var (h, w) in new[] { ("Name", 110), ("Parents", 170), ("Level", 45), ("Wins", 45), ("Losses", 50), ("Gifts and flaws", 160) }) _tree.Columns.Add(h, w);
        p.Controls.Add(_tree);
        _families.SelectedIndexChanged += (_, _) =>
        {
            if (_families.SelectedIndex < 0 || _families.SelectedIndex >= _familyIds.Length) return;
            _familySel = _familyIds[_families.SelectedIndex];
            _familyShown = null;
            RefreshFamily(_host.Snapshot());
        };
        _match.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _familySel == null || _match.SelectedIndex < 0) return;
            var id = _familySel;
            string pick = _match.SelectedIndex == 0 ? "" : (string)((ComboItem)_match.SelectedItem!).Id;
            _host.Post(g => { if (g.Save.Fighters.TryGetValue(id, out var r)) r.Match = pick; });
        };
        return new TabPage("Family") { Controls = { p } };
    }

    private sealed record ComboItem(string Id, string Text) { public override string ToString() => Text; }

    private void RefreshFamily(PanelSnapshot? snap)
    {
        if (snap == null) return;
        var ids = snap.Fighters.Select(f => f.Id).ToArray();
        var names = snap.Fighters.Select(f => f.Generation > 1 ? $"{f.Shown}  (gen {f.Generation})" : f.Shown).ToArray();
        if (!_families.Items.Cast<string>().SequenceEqual(names))
        {
            _families.Items.Clear();
            _families.Items.AddRange(names);
            _familyIds = ids;
            int i = Array.IndexOf(ids, _familySel);
            if (i >= 0) _families.SelectedIndex = i;
        }
        var f = snap.Fighters.FirstOrDefault(x => x.Id == _familySel);
        if (f == null) { _familyInfo.Text = "Pick a fighter to see its family."; return; }
        string key = $"{f.Shown}|{f.Generation}|{f.Wins}|{f.Losses}|{f.Match}|{f.Tree.Length}|{snap.Fighters.Length}";
        if (key == _familyShown) return;
        _familyShown = key;

        var bmp = new Bitmap(_crest.Width, _crest.Height);
        using (var gfx = Graphics.FromImage(bmp))
        {
            gfx.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var c = new GdiCanvas { G = gfx, Scale = 1f };
            Painter.DrawCrest(c, new Vec2(_crest.Width / 2f, _crest.Height / 2f + 2), 40, f.Crest);
        }
        var old = _crest.Image; _crest.Image = bmp; old?.Dispose();

        string Pct(string name, float v) => $"{name} {(v - 1) * 100:+0;-0;0}%";
        var gn = f.Genes;
        string gifts = gn.Gifts.Count == 0 ? "none yet" : string.Join(", ", gn.Gifts.Select(x => $"{x} ({Game.GiftText(x)})"));
        string flaws = gn.Flaws.Count == 0 ? "none" : string.Join(", ", gn.Flaws.Select(x => $"{x} ({Game.GiftText(x)})"));
        _familyInfo.Text = $"{f.Shown}" + (f.Lineage.Length > 0 ? $", {f.Lineage}" : ", founder of the family") + "\n"
            + $"Generation {f.Generation} · family wins {f.FamilyWins + f.Wins}\n"
            + string.Join(" · ", Pct("Strength", gn.Strength), Pct("Toughness", gn.Toughness), Pct("Speed", gn.Speed), Pct("Reach", gn.Reach), Pct("Reflexes", gn.Reflex)) + "\n"
            + $"Gifts: {gifts}\nFlaws: {flaws}";

        _loading = true;
        _match.Items.Clear();
        _match.Items.Add(new ComboItem("", "(let them choose)"));
        foreach (var o in snap.Fighters.Where(o => o.Id != f.Id)) _match.Items.Add(new ComboItem(o.Id, o.Shown));
        int m = _match.Items.Cast<ComboItem>().ToList().FindIndex(x => x.Id == f.Match);
        _match.SelectedIndex = Math.Max(0, m);
        _loading = false;

        _tree.BeginUpdate();
        _tree.Items.Clear();
        foreach (var e in f.Tree)
            _tree.Items.Add(new ListViewItem(new[]
            {
                e.Name, string.IsNullOrEmpty(e.ParentA) ? "(founder)" : $"{e.ParentA} and {e.ParentB}", e.Level.ToString(), e.Wins.ToString(), e.Losses.ToString(),
                string.Join(", ", e.Gifts.Concat(e.Flaws.Select(x => x + " (flaw)"))),
            }));
        _tree.Items.Add(new ListViewItem(new[] { f.Shown + " (now)", f.Lineage.Length > 0 ? f.Lineage : "(founder)", f.Level.ToString(), f.Wins.ToString(), f.Losses.ToString(),
            string.Join(", ", gn.Gifts.Concat(gn.Flaws.Select(x => x + " (flaw)"))) }) { Font = _bold });
        _tree.EndUpdate();
    }

    // ------------------------------------------------------------------ hall of legends

    private readonly ListView _legends = new() { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, Height = 330, Width = 700 };
    private readonly Label _legendInfo = new() { AutoSize = true, MaximumSize = new Size(680, 0) };
    private string _legendsShown = "";

    private TabPage LegendsTab()
    {
        var p = Page();
        p.Controls.Add(Heading("Hall of Legends"));
        p.Controls.Add(Note("Heroes, villains and beasts from history and myth, and superheroes and supervillains (all our own). "
            + "Villains and beasts come to fight; heroes drop in to help or spar. Here's everyone who has turned up, and who beat them."));
        foreach (var (h, w) in new[] { ("Legend", 210), ("Kind", 80), ("Seen", 45), ("Beaten", 50), ("Their KOs", 65), ("Last beaten by", 110), ("Last seen", 110) })
            _legends.Columns.Add(h, w);
        _legends.SelectedIndexChanged += (_, _) => ShowLegend(_host.Snapshot());
        p.Controls.Add(_legends);
        p.Controls.Add(_legendInfo);
        p.Controls.Add(Row(Btn("Summon this legend now", () =>
        {
            if (_legends.SelectedItems.Count == 0) return;
            var key = (string)_legends.SelectedItems[0].Tag!;
            _host.Post(g => g.SummonLegend(key));
        })));
        return new TabPage("Legends") { Controls = { p } };
    }

    private void ShowLegend(PanelSnapshot? snap)
    {
        if (snap == null || _legends.SelectedItems.Count == 0) { _legendInfo.Text = "Pick a legend to see what they do."; return; }
        var l = snap.Legends.FirstOrDefault(x => x.Key == (string)_legends.SelectedItems[0].Tag!);
        if (l == null) return;
        _legendInfo.Text = $"{l.Name}, {l.Title} ({l.Kind.ToLowerInvariant()}): {l.Ability}."
            + (l.Seen == 0 ? " Hasn't turned up yet." : $" Seen {l.Seen} times, beaten {l.Beaten}, knocked out {l.KOs} fighters.");
    }

    private void RefreshLegends(PanelSnapshot snap)
    {
        string key = string.Join(";", snap.Legends.Select(l => $"{l.Seen},{l.Beaten},{l.KOs},{l.LastBeatenBy}"));
        if (key == _legendsShown) return;
        _legendsShown = key;
        string? sel = _legends.SelectedItems.Count > 0 ? (string)_legends.SelectedItems[0].Tag! : null;
        _legends.BeginUpdate();
        _legends.Items.Clear();
        foreach (var l in snap.Legends.OrderByDescending(l => l.Seen).ThenBy(l => l.Kind).ThenBy(l => l.Name))
            _legends.Items.Add(new ListViewItem(new[]
            {
                $"{l.Name}, {l.Title}", l.Kind, l.Seen == 0 ? "-" : l.Seen.ToString(), l.Beaten.ToString(), l.KOs.ToString(),
                l.LastBeatenBy, l.LastSeen is { } t ? Ago(t) : "not yet",
            }) { Tag = l.Key, Selected = l.Key == sel, ForeColor = l.Seen == 0 ? Color.Gray : Color.Black });
        _legends.EndUpdate();
        ShowLegend(snap);
    }

    private void RefreshV5(PanelSnapshot snap)
    {
        RefreshEvents(snap);
        RefreshFamily(snap);
        RefreshLegends(snap);
    }
}
