namespace StickmanBattles.Core;

public enum LegendKind { Hero, Villain, Beast, SuperHero, SuperVillain }

/// <summary>
/// A legend: a hero or villain from history or myth, a mythic beast, or one of our own superheroes and
/// supervillains. All names and costumes are original. Weapon: an armory weapon name, with tweaks applied in Loadout().
/// </summary>
public sealed record LegendDef(string Key, string Name, string Title, LegendKind Kind, Rgba Color, string Weapon, string? Shield,
    float Size, float Hp, string Hat, string Armor, string Entrance, string Ability)
{
    public bool IsBossKind => Kind is LegendKind.Villain or LegendKind.Beast or LegendKind.SuperVillain;
    public string Full => $"{Name}, {Title}";
}

/// <summary>
/// Legends turn up on the event clock. Villains, beasts and supervillains are bosses that everyone teams up
/// against, and a hero often arrives to help: a showdown. Heroes also drop by for a friendly sparring match.
/// Every legend has a signature move, and the Hall of Legends remembers who beat them.
/// </summary>
public sealed partial class Game
{
    public static readonly List<LegendDef> Legends = new()
    {
        // ---- heroes of history and myth (they help, or visit to spar)
        new("hoplite", "Kallias", "the Bronze Hoplite", LegendKind.Hero, new(190, 140, 60), "Spear", "Round shield", 1.1f, 0, "", "gold",
            "For the city!", "Throws a javelin at anyone who hangs back"),
        new("strongman", "Alkaios", "the Strong", LegendKind.Hero, new(170, 110, 60), "Warhammer", null, 1.25f, 0, "", "",
            "Who wants to wrestle?", "Ground slam that knocks everyone nearby flat"),
        new("swift", "Dromeus", "the Swift", LegendKind.Hero, new(220, 200, 120), "Javelins", null, 1.0f, 0, "", "",
            "Catch me if you can!", "Runs at double speed and strikes twice"),
        new("samurai", "Kenji Ashiro", "the Sword Saint", LegendKind.Hero, new(60, 60, 80), "Katana", null, 1.05f, 0, "kabuto", "do",
            "...", "Dashes straight through you with a single cut"),
        new("jarl", "Hilda Stormborn", "the Jarl", LegendKind.Hero, new(160, 70, 50), "Axe", "Round shield", 1.15f, 0, "viking", "vmail",
            "Skål! Now, fight!", "Goes berserk when hurt"),
        new("musketeer", "Captain Aurelle", "the Musketeer", LegendKind.Hero, new(40, 80, 160), "Rapier", null, 1.0f, 0, "", "",
            "One for all!", "Fences with a rapier and fires a flintlock"),
        new("gunslinger", "Dusty Calloway", "the Gunslinger", LegendKind.Hero, new(150, 100, 60), "Service pistol", null, 1.0f, 0, "", "leather",
            "This arena ain't big enough.", "Quick draw: fans six shots in a blink"),
        // ---- villains of history
        new("pirate", "Captain Blackwake", "Terror of the Seven Desktops", LegendKind.Villain, new(60, 50, 50), "Scimitar", null, 1.35f, 180, "pirate", "leather",
            "Arr! Hand over yer loot!", "Brings a crew, and calls in cannon fire"),
        new("mummy", "King Nebkhet", "the Undying", LegendKind.Villain, new(215, 200, 160), "Necromancer's staff", null, 1.4f, 170, "", "",
            "Who dares wake me?", "Raises skeletons and lays curses"),
        new("highwayman", "Black Jack Mallory", "the Highwayman", LegendKind.Villain, new(50, 50, 60), "Rapier", null, 1.25f, 160, "", "",
            "Stand and deliver!", "Pistol shots and smoke-bomb vanishing tricks"),
        // ---- mythic beasts
        new("cyclops", "Ogygor", "the Cyclops", LegendKind.Beast, new(150, 130, 100), "Warhammer", null, 2.4f, 240, "", "",
            "ROOOAAR!", "Hurls boulders. Hit it in the eye from above"),
        new("hydra", "The Many-Fanged Hydra", "of the Marsh", LegendKind.Beast, new(60, 130, 80), "Dagger", null, 2.0f, 230, "", "",
            "Hssssss!", "Cut a head off and two grow back... unless it's burning"),
        new("minotaur", "Gorehorn", "the Minotaur", LegendKind.Beast, new(110, 70, 45), "Axe", null, 1.7f, 210, "", "",
            "SNORT!", "Charges with its horns down. Dodge, and it hits the wall"),
        new("gorgon", "Sthenna", "the Gorgon", LegendKind.Beast, new(90, 140, 90), "Bow", null, 1.25f, 170, "", "",
            "Look into my eyes...", "Her gaze turns you to stone. Look away!"),
        // ---- our own superheroes
        new("voltwing", "Voltwing", "the Storm Sentinel", LegendKind.SuperHero, new(250, 200, 40), "Lightning staff", null, 1.1f, 0, "", "",
            "Charged up and ready!", "Calls down lightning and swoops in"),
        new("bulwark", "Bulwark", "the Living Wall", LegendKind.SuperHero, new(60, 160, 170), "Mace", "Tower shield", 1.3f, 0, "", "",
            "Behind me, everyone!", "Shield wall: everyone nearby fights harder"),
        new("zipstreak", "Zipstreak", "the Blur", LegendKind.SuperHero, new(220, 50, 50), "Dagger", null, 1.0f, 0, "", "",
            "Already here!", "So fast he hits four times before you blink"),
        // ---- and supervillains
        new("hexwick", "Professor Hexwick", "Master of Mischief", LegendKind.SuperVillain, new(120, 60, 160), "Necromancer's staff", null, 1.3f, 170, "tophat", "",
            "Hee hee! Ribbit time!", "Hex bolts turn you into a frog"),
        new("smog", "The Smog", "Choking Shadow", LegendKind.SuperVillain, new(100, 110, 90), "Whip", null, 1.4f, 180, "", "",
            "Breathe deep...", "Blinding smog clouds; blows pass right through"),
        new("mole", "Mega Mole", "the Undermining", LegendKind.SuperVillain, new(110, 80, 60), "Warhammer", null, 1.6f, 200, "", "",
            "Surprise from below!", "Burrows underground and bursts up under you"),
    };

    public static LegendDef? LegendByKey(string key) => Legends.FirstOrDefault(l => l.Key == key);

    private Loadout LegendLoadout(LegendDef d)
    {
        var w = Armory.Weapons.First(x => x.Name == d.Weapon);
        w = d.Key switch
        {
            "strongman" => w with { Name = "Great club", Damage = 22, Windup = 0.38f },
            "cyclops" => w with { Name = "Tree trunk", Damage = 24, Reach = 70, Windup = 0.6f, Recovery = 0.6f },
            "mole" => w with { Name = "Drill claws", Damage = 18, Windup = 0.36f },
            "gunslinger" => w with { Name = "Twin revolvers", Mag = 12, MagReload = 2.4f, Burst = 2, BurstGap = 0.12f, Damage = 9 },
            "hydra" => w with { Name = "Fangs", Damage = 12, Reach = 70 },
            "voltwing" => w with { Name = "Storm gauntlets", ReloadTime = 1.6f },
            "hexwick" => w with { Name = "Hex wand", Special = WeaponSpecial.None },
            "smog" => w with { Name = "Smog tendril", Damage = 10 },
            "mummy" => w with { Name = "Staff of the dead" },
            _ => w,
        };
        var s = d.Shield == null ? null : Armory.Shields.First(x => x.Name == d.Shield);
        if (d.Key == "bulwark") s = s! with { Name = "Energy shield", ParryBonus = 0.06f, SpeedMul = 0.95f };
        return new Loadout(w, s);
    }

    private LegendRecord HallEntry(LegendDef d)
    {
        if (!Save.Legends.TryGetValue(d.Key, out var r)) Save.Legends[d.Key] = r = new LegendRecord();
        return r;
    }

    // ------------------------------------------------------------------ arrivals

    private Fighter LegendBoss(LegendDef d)
    {
        var f = NewBoss(d.Name, d.Color, LegendLoadout(d), d.Key == "cyclops" ? BossKind.Giant : BossKind.Brute, d.Size, d.Hp + 70 * Fighters.Count(o => o.Alive));
        f.Record.DisplayName = d.Name;
        f.Record.Hat = d.Hat; f.Record.Armor = d.Armor;
        f.Legend = d;
        SetupLegend(f);
        f.X = _rng.Next(2) == 0 ? -60 : Width + 60;
        f.Facing = f.X < 0 ? 1 : -1;
        f.SetState(FState.Entering);
        Fighters.Add(f);
        var h = HallEntry(d); h.Seen++; h.LastSeen = DateTime.Now;
        return f;
    }

    private Fighter LegendGuest(LegendDef d, bool ally)
    {
        var best = Save.Fighters.Values.OrderByDescending(r => r.Wins + r.Losses).FirstOrDefault();
        var data = new BrainData();
        if (best != null)
            foreach (var kv in best.Brain.Q) { data.Q[kv.Key] = (double[])kv.Value.Clone(); if (best.Brain.N.TryGetValue(kv.Key, out var n)) data.N[kv.Key] = (int[])n.Clone(); }
        var rec = new FighterRecord { Name = "legend-" + d.Key, DisplayName = d.Name, Wins = 60, Losses = 20, Hat = d.Hat, Armor = d.Armor, Style = "" };
        var f = new Fighter(rec.Name, d.Color, rec, new Brain(data, new Random(_rng.Next())), LegendLoadout(d))
        {
            Size = d.Size, Ally = ally, Team = -2, LevelBonuses = false, Legend = d,
        };
        f.Hp = f.MaxHp;
        f.LastCombatTime = Time;
        f.LegendLeaveAt = Time + (ally ? 999 : _rng.Range(60f, 90f));
        SetupLegend(f);
        f.X = _rng.Next(2) == 0 ? -40 : Width + 40;
        f.Facing = f.X < 0 ? 1 : -1;
        f.SetState(FState.Entering);
        Fighters.Add(f);
        var h = HallEntry(d); h.Seen++; h.LastSeen = DateTime.Now;
        return f;
    }

    private void SetupLegend(Fighter f)
    {
        var d = f.Legend!;
        f.LegendTimer = _rng.Range(3f, 5f);
        f.SpeedBoost = d.Key switch { "swift" => 1.6f, "zipstreak" => 2.0f, "voltwing" => 1.3f, "hydra" => 0.35f, "minotaur" => 1.1f, _ => 1f };
        if (d.Key == "hydra") f.Heads = 3;
    }

    private bool LegendsOn => Settings.Legends && Tournament == null;

    private void ShowdownBanner(LegendDef villain, LegendDef? hero)
    {
        AddText(hero == null ? $"{villain.Name.ToUpperInvariant()}!" : "SHOWDOWN!", new Vec2(Width / 2, Ground - 170), 18, villain.Color.Darker(0.8f), life: 2.6f);
        if (hero != null) AddText($"{hero.Name}  vs  {villain.Name}", new Vec2(Width / 2, Ground - 145), 12, hero.Color.Darker(0.8f), life: 2.6f);
        Emit(SoundKind.Boss, 0.9f, Width / 2);
        ScareAnimals(Width / 2, 600);
    }

    /// <summary>A villain from history, often with a hero hot on their heels.</summary>
    public bool SummonVillain() => SummonLegendBoss(LegendKind.Villain, LegendKind.Hero, 0.5);
    public bool SummonBeast() => SummonLegendBoss(LegendKind.Beast, LegendKind.Hero, 0.35);
    public bool SummonSuperVillain() => SummonLegendBoss(LegendKind.SuperVillain, LegendKind.SuperHero, 0.65);

    public bool SummonLegend(string key)
    {
        var d = LegendByKey(key);
        if (d == null) return false;
        if (!d.IsBossKind) return VisitHero(d);
        return SummonLegendBoss(d.Kind, d.Kind == LegendKind.SuperVillain ? LegendKind.SuperHero : LegendKind.Hero, 0.5, d);
    }

    private bool SummonLegendBoss(LegendKind kind, LegendKind helper, double helpChance, LegendDef? pick = null)
    {
        if (!CanSummon || !LegendsOn) return false;
        var pool = Legends.Where(l => l.Kind == kind).ToList();
        var d = pick ?? pool[_rng.Next(pool.Count)];
        if (d.Key == "cyclops" && Height < 200) return false;
        var boss = LegendBoss(d);
        Boss = boss;
        _bossSince = Time;
        if (d.Key == "pirate")
            for (int i = 0; i < 2; i++)
            {
                var crew = NewBoss(i == 0 ? "Bosun Gristle" : "Deckhand Pip", new Rgba(90, 70, 60), new Loadout(Armory.Weapons.First(w => w.Name == "Scimitar") with { Damage = 9 }, null), BossKind.Brute, 0.95f, 45);
                crew.Record.Hat = "headband";
                crew.Minion = true;
                crew.X = boss.X + (boss.X < 0 ? -40 - 30 * i : 40 + 30 * i);
                crew.Facing = boss.Facing;
                crew.SetState(FState.Entering);
                Fighters.Add(crew);
            }
        LegendDef? hero = null;
        if (_rng.NextDouble() < helpChance && !Fighters.Any(f => f.Legend != null && !f.IsBoss))
        {
            var heroes = Legends.Where(l => l.Kind == helper).ToList();
            hero = heroes[_rng.Next(heroes.Count)];
            var h = LegendGuest(hero, ally: true);
            h.X = boss.X < Width / 2 ? Width + 40 : -40;   // from the other side
            h.Facing = h.X < 0 ? 1 : -1;
        }
        ShowdownBanner(d, hero);
        Announce(hero == null ? $"{d.Full} is here! \"{d.Entrance}\" Everyone, together!"
            : $"{d.Full} is here, and {hero.Full} has come to help! \"{hero.Entrance}\"", d.Color.Darker(0.8f));
        return true;
    }

    /// <summary>A hero drops in for a friendly sparring match with everyone, then heads off.</summary>
    public bool VisitHero(LegendDef? pick = null)
    {
        if (!LegendsOn || Boss != null || Fighters.Any(f => f.Legend != null)) return false;
        var pool = Legends.Where(l => l.Kind is LegendKind.Hero or LegendKind.SuperHero).ToList();
        var d = pick ?? pool[_rng.Next(pool.Count)];
        LegendGuest(d, ally: false);
        AddText($"{d.Name.ToUpperInvariant()} DROPS IN!", new Vec2(Width / 2, Ground - 160), 14, d.Color.Darker(0.8f), life: 2.4f);
        Announce($"{d.Full} drops in for a friendly spar. \"{d.Entrance}\" ({d.Ability}.)", d.Color.Darker(0.8f));
        return true;
    }

    private bool VisitHeroEvent() => VisitHero();

    // ------------------------------------------------------------------ bookkeeping

    private void LegendKO(Fighter loser, Fighter? winner)
    {
        if (winner?.Legend is { } wl) HallEntry(wl).KOs++;
        if (loser.Legend is not { } d) return;
        var h = HallEntry(d);
        h.Beaten++;
        if (winner != null) h.LastBeatenBy = winner.Shown;
        if (d.IsBossKind)
        {
            Announce(winner != null ? $"{winner.Shown} has beaten {d.Full}! Into the Hall of Legends!" : $"{d.Full} is beaten!", d.Color.Darker(0.8f));
            foreach (var f in Fighters) if (f.Ally && f.Alive) { Say(f, "Well fought, friends!", 0.8f); f.LegendLeaveAt = Time + 4; }
            foreach (var m in Fighters.Where(m => m.Minion && m.Alive).ToArray()) { AddText("retreat!", new Vec2(m.X, Ground - m.Y - 90), 9, m.Color); m.LegendLeaveAt = 1; }
        }
        else if (winner != null) Say(winner, $"I beat {d.Name}!", 0.8f);
    }

    /// <summary>Heroes leave when their time is up (or the villain is beaten); a beaten crew runs for it.</summary>
    private void UpdateLegendVisits()
    {
        foreach (var f in Fighters.ToArray())
        {
            if (f.Minion && f.Alive && (f.LegendLeaveAt > 0 || Boss == null))
            {
                f.Facing = f.X < Width / 2 ? -1 : 1;
                f.KX = f.Facing * 160;
                if (f.X < -30 || f.X > Width + 30) Fighters.Remove(f);
                continue;
            }
            if (f.Legend == null || f.IsBoss || !f.Alive) continue;
            if (f.Ally && Boss == null && f.LegendLeaveAt > Time + 6) f.LegendLeaveAt = Time + 4;
            if (Time < f.LegendLeaveAt || f.State is not (FState.Idle or FState.Victory or FState.Block)) continue;
            AddText($"{f.Shown} waves goodbye!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 10, f.Color, life: 1.8f);
            Sparks(new Vec2(f.X, Ground - f.Y - 40), f.Color, 16);
            Fighters.Remove(f);
        }
    }
}
