namespace StickmanBattles.Core;

/// <summary>Four kinds of invader, each with its own look and way of fighting.</summary>
public enum AlienKind
{
    Grey,    // little big-headed greys with ray guns: keep their distance and zap
    Blob,    // squat green gloopers that lob sticky slime
    Squid,   // purple tentacled floaters: long, whippy reach
    Brute,   // big armoured warriors with glowing energy blades
    Bug,     // skittering insectoids: four arms, snapping mandibles, they leap a lot
    Raptor,  // lizard-dinosaurs: fast, leaning, a whipping tail and a nasty bite
    Titan,   // a towering one-eyed giant with a meteor club (at most one per invasion)
    Mite,    // tiny one-eyed critters that arrive in a pack of three
}

/// <summary>A flying saucer and its crew.</summary>
public sealed class Ufo
{
    public float X, Y;            // screen position of the saucer's centre
    public int Phase;             // 0 flying in, 1 beaming down, 2 hovering, 3 leaving
    public float Timer;
    public int ToDrop;            // invaders still to beam down
    public float BeamTime;        // the tractor beam is showing
    public int Dir = 1;
    public float Until;           // game time when they give up and leave
    public bool DugIn;            // v6.1.1: they already stayed on once
    public float NextAbduct;      // v6.1.1: occupying a castle, the next time they go for a building
    public float AbductX = float.NaN; // the building they are flying over to take
}

/// <summary>
/// Alien invasions. A saucer flies in, beams down a mixed crew of invaders, and everybody forgets their own feud
/// and teams up against them. Knock them all out and the saucer flees; hold out long enough and it gives up anyway.
/// </summary>
public sealed partial class Game
{
    public Ufo? Saucer { get; private set; }
    public bool InvasionOn => Saucer != null && Fighters.Any(f => f.Alien != null && f.Alive);

    public static string Describe(AlienKind k) => k switch
    {
        AlienKind.Grey => "Grey zapper",
        AlienKind.Blob => "Glooper",
        AlienKind.Squid => "Squidling",
        AlienKind.Brute => "Star brute",
        AlienKind.Bug => "Skitterbug",
        AlienKind.Raptor => "Sky raptor",
        AlienKind.Titan => "Cyclotitan",
        _ => "Zip mite",
    };

    /// <summary>Kinds that fight with claws, jaws or tentacles: no weapon is drawn in their hands.</summary>
    public static bool NaturalWeapon(AlienKind k) => k is AlienKind.Bug or AlienKind.Raptor or AlienKind.Squid or AlienKind.Mite or AlienKind.Blob;
    private bool _titanDropped;

    /// <summary>Starts an invasion. The crew is a mix of alien kinds, bigger when there are more fighters about.</summary>
    public bool StartInvasion()
    {
        if (!CanSummon || Saucer != null || !Settings.Aliens) return false;
        int crew = Math.Clamp(2 + Fighters.Count(f => f.Alive && !f.IsBoss) / 3, 2, 5);
        int dir = _rng.Next(2) == 0 ? 1 : -1;
        _titanDropped = false;
        Saucer = new Ufo { X = dir > 0 ? -80 : Width + 80, Y = Math.Max(40, Ground - Math.Min(Height - 40, 230)), Dir = dir, ToDrop = crew, Until = Time + 100 };
        AddText("UFO!", new Vec2(Width / 2, Ground - 170), 16, new Rgba(90, 220, 90), life: 2.5f);
        Announce("Something is coming down from the sky... ALIENS! Everyone, together!", new Rgba(60, 190, 60));
        Emit(SoundKind.Boss, 0.8f, Width / 2);
        ScareAnimals(Width / 2, 2000);
        return true;
    }

    private void UpdateInvasion(float dt)
    {
        var u = Saucer;
        if (u == null) return;
        u.Timer -= dt;
        u.BeamTime -= dt;
        float hoverX = Width * (u.Dir > 0 ? 0.4f : 0.6f);
        switch (u.Phase)
        {
            case 0:
                u.X += u.Dir * 260 * dt;
                if (u.Dir > 0 ? u.X >= hoverX : u.X <= hoverX) { u.Phase = 1; u.Timer = 0.6f; }
                break;
            case 1:
                if (u.Timer > 0) break;
                if (u.ToDrop <= 0) { u.Phase = 2; break; }
                BeamDown(u);
                u.ToDrop--;
                u.Timer = 1.1f;
                u.X += _rng.Range(-60f, 60f);
                u.X = Math.Clamp(u.X, 80, Width - 80);
                break;
            case 2:
                u.X += MathF.Sin(Time * 0.7f) * 30 * dt;
                if (!Fighters.Any(f => f.Alien != null && f.Alive)) Retreat(u, beaten: true);
                else if (Time > u.Until) Retreat(u, beaten: false);
                break;
            case 3:
                u.Y -= 160 * dt;
                u.X += u.Dir * 200 * dt;
                if (u.Y < -80 || u.X < -120 || u.X > Width + 120) Saucer = null;
                break;
            case 4:
                UpdateOccupation(u, dt);
                break;
        }
    }

    private void BeamDown(Ufo u)
    {
        var kind = (AlienKind)_rng.Next(8);
        if (kind == AlienKind.Titan && (_titanDropped || Height < 200)) kind = AlienKind.Raptor;
        if (kind == AlienKind.Titan) _titanDropped = true;
        if (kind == AlienKind.Mite) { for (int i = 0; i < 3; i++) DropAlien(u, kind, (i - 1) * 22); }
        else DropAlien(u, kind, 0);
        u.BeamTime = 0.9f;
        Emit(SoundKind.Zap, 0.4f, u.X);
    }

    private void DropAlien(Ufo u, AlienKind kind, float offset)
    {
        var (name, color, size, hp, weapon) = kind switch
        {
            AlienKind.Grey => ("Grey zapper", new Rgba(170, 185, 190), 0.8f, 45f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.LaserPistol) with { Name = "Ray gun", Damage = 8 }),
            AlienKind.Blob => ("Glooper", new Rgba(90, 200, 70), 0.95f, 65f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Bomb) with { Name = "Slime glob", Damage = 9, Special = WeaponSpecial.None, Shape = WeaponShape.Sling, ReloadTime = 1.6f }),
            AlienKind.Squid => ("Squidling", new Rgba(170, 80, 200), 0.95f, 55f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Whip) with { Name = "Tentacles", Damage = 9 }),
            AlienKind.Brute => ("Star brute", new Rgba(60, 150, 140), 1.35f, 110f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.PlasmaBlade) with { Name = "Star blade", Damage = 17, Windup = 0.34f }),
            AlienKind.Bug => ("Skitterbug", new Rgba(150, 120, 40), 0.85f, 50f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Dagger) with { Name = "Mandibles", Damage = 9, SpeedMul = 1.4f }),
            AlienKind.Raptor => ("Sky raptor", new Rgba(70, 140, 90), 1.05f, 75f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Dagger) with { Name = "Jaws", Damage = 13, Reach = 50, SpeedMul = 1.5f, Knockback = 120 }),
            AlienKind.Titan => ("Cyclotitan", new Rgba(120, 90, 150), 2.2f, 220f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Mace) with { Name = "Meteor club", Damage = 24, Windup = 0.65f, Recovery = 0.6f, Knockback = 320 }),
            _ => ("Zip mite", new Rgba(230, 120, 60), 0.5f, 20f,
                Armory.Weapons.First(w => w.Shape == WeaponShape.Dagger) with { Name = "Nibble", Damage = 4, SpeedMul = 1.6f }),
        };
        float x = Math.Clamp(u.X + offset, 30, Width - 30);
        var f = NewBoss(name, color, new Loadout(weapon, null), BossKind.Alien, size, hp);
        f.Alien = kind;
        f.X = x;
        f.FloorY = SupportAt(x, Math.Max(0, Ground - u.Y - 20));
        f.Y = f.FloorY;
        f.Facing = x < Width / 2 ? 1 : -1;
        f.SetState(FState.Idle);
        Fighters.Add(f);
        Sparks(new Vec2(x, Ground - f.Y - 30), new Rgba(150, 255, 150), 14);
        if (offset <= 0) AddText(name + (kind == AlienKind.Mite ? "s!" : "!"), new Vec2(x, Ground - f.Y - f.Height - 30), 10, color, life: 1.5f);
        if (kind == AlienKind.Titan) Announce("A CYCLOTITAN! That's a big one!", color);
    }

    /// <summary>Starts an invasion with a chosen crew (for the panel's line-up button and tests).</summary>
    public void InvadeWith(IEnumerable<AlienKind> crew)
    {
        if (!StartInvasion()) return;
        var u = Saucer!;
        u.X = Width / 2; u.Phase = 2; u.ToDrop = 0;
        var list = crew.ToList();
        for (int i = 0; i < list.Count; i++)
        {
            u.X = Width * (0.15f + 0.7f * i / Math.Max(1, list.Count - 1));
            if (list[i] == AlienKind.Mite) for (int m = 0; m < 3; m++) DropAlien(u, list[i], (m - 1) * 22);
            else DropAlien(u, list[i], 0);
        }
        u.X = Width / 2;
    }

    private void Retreat(Ufo u, bool beaten)
    {
        if (!beaten && !u.DugIn && MaybeTakeOver(u)) return;
        u.Phase = 3;
        u.BeamTime = beaten ? 0 : 1;
        if (beaten)
        {
            AddText("The invaders flee!", new Vec2(Width / 2, Ground - 160), 14, new Rgba(60, 190, 60), life: 2.5f);
            Announce("The invasion is beaten back! Earth is safe (for now).", new Rgba(60, 190, 60));
            Confetti(new Vec2(Width / 2, Ground - 100), 50);
            Save.Points += 10;
            foreach (var f in Fighters.Where(o => o.Alive && !o.IsBoss)) { GainXp(f, 25); if (f.State == FState.Idle) f.SetState(FState.Victory, 1.3f); }
        }
        else
        {
            // whoever's left gets beamed back up
            foreach (var a in Fighters.Where(o => o.Alien != null).ToList()) Fighters.Remove(a);
            Announce("The aliens beam back up and fly off. They'll be back...", new Rgba(60, 190, 60));
        }
    }

    // ------------------------------------------------------------------ v6.1.1: the aliens take over

    /// <summary>The castle the aliens hold (0 or 1), or -1.</summary>
    public int OccupiedTeam { get; private set; } = -1;
    private float _occupiedUntil;
    public int Takeovers, Liberations, Abductions;

    /// <summary>Invaders who outlast the defenders sometimes don't leave: in teams mode they seize the nearer castle,
    /// elsewhere they dig in for another round.</summary>
    /// <summary>For the panel and the test bench: the current invasion seizes a castle now.</summary>
    public bool AliensSeizeCastle() => Saucer is { Phase: 1 or 2 } u && !u.DugIn && FortsOn && Forts.Length == 2 && MaybeTakeOver(u, force: true);

    private bool MaybeTakeOver(Ufo u, bool force = false)
    {
        u.DugIn = true;
        if (!force && _rng.NextDouble() > 0.6) return false;
        if (FortsOn && Forts.Length == 2)
        {
            int team = Math.Abs(u.X - Forts[0].X) < Math.Abs(u.X - Forts[1].X) ? 0 : 1;
            OccupiedTeam = team;
            _occupiedUntil = Time + 180;
            u.Phase = 4;
            u.NextAbduct = Time + 25;
            Takeovers++;
            EndRaid(null);
            var green = new Rgba(60, 190, 60);
            AddText($"ALIENS SEIZE THE {TeamName(team).ToUpperInvariant()} CASTLE!", new Vec2(Width / 2, Ground - 170), 15, green, life: 3f);
            Announce($"The aliens have taken over the {TeamName(team).ToLowerInvariant()} castle! Knock them all out to win it back.", green);
            Emit(SoundKind.Boss, 0.8f, Forts[team].X);
            return true;
        }
        u.Until = Time + 80;
        AddText("The aliens dig in!", new Vec2(Width / 2, Ground - 160), 14, new Rgba(60, 190, 60), life: 2.5f);
        Announce("The aliens aren't leaving. They dig in for another round!", new Rgba(60, 190, 60));
        return true;
    }

    private void UpdateOccupation(Ufo u, float dt)
    {
        if (OccupiedTeam < 0 || Forts.Length != 2)
        {
            // forts switched off under them: whoever's left goes home with the saucer
            OccupiedTeam = -1;
            u.Phase = 3; u.BeamTime = 1;
            foreach (var a in Fighters.Where(o => o.Alien != null).ToList()) Fighters.Remove(a);
            return;
        }
        var fort = Forts[OccupiedTeam];
        // the saucer parks above the castle
        float tx = float.IsNaN(u.AbductX) ? fort.X : u.AbductX, ty = Math.Max(30, Ground - fort.Height - 70);
        u.X += (tx - u.X) * Math.Min(1, dt * 1.5f);
        u.Y += (ty - u.Y) * Math.Min(1, dt * 1.5f);
        fort.Progress = 0;
        if (!Fighters.Any(f => f.Alien != null && f.Alive))
        {
            int team = OccupiedTeam;
            OccupiedTeam = -1;
            Liberations++;
            u.Phase = 3; u.BeamTime = 0;
            AddText($"{TeamName(team)} team wins back its castle!", new Vec2(Width / 2, Ground - 170), 15, TeamColors[team], life: 3f);
            Announce($"The {TeamName(team).ToLowerInvariant()} team takes back its castle and the saucer flees!", TeamColors[team]);
            Confetti(new Vec2(fort.X, Ground - fort.Height - 20), 60);
            Save.Points += 15;
            foreach (var f in Fighters.Where(o => o.Alive && !o.IsBoss)) { GainXp(f, f.Team == team ? 40 : 20); if (f.State == FState.Idle) f.SetState(FState.Victory, 1.3f); }
            return;
        }
        if (Time > u.NextAbduct && float.IsNaN(u.AbductX))
        {
            int team = OccupiedTeam, lm = LandmarksOf(team), houses = HousesOf(team);
            if (lm > 0 || houses > 0) u.AbductX = lm > 0 ? LandmarkX(team, lm - 1) : VillageHouseX(team, houses - 1);
            u.NextAbduct = Time + _rng.Range(30f, 45f);
        }
        if (!float.IsNaN(u.AbductX) && Math.Abs(u.X - u.AbductX) < 8)
        {
            AbductNewest(OccupiedTeam, u);
            u.AbductX = float.NaN;
        }
        if (Time > _occupiedUntil)
        {
            OccupiedTeam = -1;
            u.Phase = 3; u.BeamTime = 1;
            foreach (var a in Fighters.Where(o => o.Alien != null).ToList()) Fighters.Remove(a);
            Announce($"The aliens have taken what they wanted. They beam up and fly off...", new Rgba(60, 190, 60));
        }
    }

    /// <summary>The occupying saucer beams a building up into the sky.</summary>
    private void AbductNewest(int team, Ufo u)
    {
        EnsureVillageArray();
        int lm = LandmarksOf(team), houses = HousesOf(team);
        bool landmark = lm > 0;
        int i = landmark ? lm - 1 : houses - 1;
        if (i < 0) return;
        if (landmark) Save.Landmarks[team] = Math.Max(0, Save.Landmarks[team] - 1);
        else Save.VillageHouses[team] = Math.Max(0, Save.VillageHouses[team] - 1);
        float x = landmark ? LandmarkX(team, i) : VillageHouseX(team, i);
        _fires.RemoveAll(b => b.Team == team);
        Abductions++;
        Sparks(new Vec2(x, Ground - 20), new Rgba(150, 255, 150), 20, 1.4f);
        u.BeamTime = 1.4f;
        Emit(SoundKind.Zap, 0.6f, x);
        string what = landmark ? $"the {LandmarkName(CultureOf(team), i)[2..].TrimStart()}" : $"a {(CultureOf(team) == Japanese ? "townhouse" : "cottage")}";
        AddText($"The saucer beams up {what}!", new Vec2(x, Ground - 80), 11, new Rgba(60, 190, 60), life: 2.4f);
        Announce($"The aliens beam {what} up into their saucer!", new Rgba(60, 190, 60), important: false);
    }

    /// <summary>An invader is knocked out. Smaller reward than a boss, but a reward.</summary>
    private void AlienDown(Fighter alien, Fighter? by)
    {
        Sparks(new Vec2(alien.X, Ground - alien.Y - 30), new Rgba(150, 255, 150), 12);
        if (by == null || by.IsBoss) return;
        by.Record.BossKills++;
        GainXp(by, 30);
        Challenge("boss", by);
        Announce($"{by.Shown} sends a {alien.Shown.ToLowerInvariant()} packing!", by.Color, important: false);
    }
}
