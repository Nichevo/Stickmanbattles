namespace StickmanBattles.Core;

/// <summary>The five ages a kingdom moves through.</summary>
public enum Age { Wood, Stone, Iron, Gunpowder, Steam }

/// <summary>A new age announced across the top of the arena.</summary>
public sealed class AgeBanner
{
    public required string Text;
    public required string Note;
    public int Team;
    public float Start;
    public const float Life = 6.5f;
}

/// <summary>
/// v6.4: each side of a team battle moves through five ages on its own. Knockouts, quiet spells and special buildings
/// all add to what a kingdom knows; the side that's losing learns too, more slowly. Fighters' weapons, the castle, the
/// village and the walls follow their side's age, and half way through each age the side settles on one of two upgrades.
/// </summary>
public sealed partial class Game
{
    public const int AgeCount = 5;
    public static readonly string[] AgeNames = { "Wood Age", "Stone Age", "Iron Age", "Gunpowder Age", "Steam Age" };
    private static readonly string[] FolkNames = { "The Europeans", "The Japanese", "The Highlanders", "The Harbour Folk", "The Northern Raiders", "The Desert Folk" };
    private static readonly string[] AgeNotes =
    {
        "clubs, spears and bows behind timber walls", "stone walls, longswords and maces", "crossbows, halberds and iron-bound gates",
        "muskets, and cannons on the walls", "steam hammers, rivet guns and a rumbling tank",
    };

    /// <summary>What it takes to leave each age.</summary>
    private static readonly float[] AgeCost = { 110, 170, 230, 290 };

    /// <summary>The two upgrades of each age: attack first, then defence.</summary>
    public static readonly (string Name, string Perk)[][] AgeUpgrades =
    {
        new[] { ("fire-hardened weapons", "the team hits 4% harder"), ("hide armour", "the team takes 4% less damage") },
        new[] { ("scaling ladders", "raiders do 35% more damage to the enemy castle"), ("thicker walls", "the castle takes 30% less damage") },
        new[] { ("sharper steel", "the team hits 5% harder"), ("heavier armour", "the team takes 5% less damage") },
        new[] { ("finer powder", "guns, bows and bombs are ready 20% sooner"), ("a second gun crew", "the wall cannons fire twice as often") },
        new[] { ("a tank works", "the steam tank rolls out more often"), ("boiler plate", "the team takes 5% less damage") },
    };

    public int AgesReached, UpgradesPicked, CannonShots, TanksSent;
    public AgeBanner? AgeBanner { get; private set; }
    /// <summary>When each side entered its age (for the buildings changing over one by one).</summary>
    public readonly float[] AgeSince = { -100, -100 };
    /// <summary>1 just after a wall cannon fires, down to 0 (for the recoil and smoke).</summary>
    public readonly float[] CannonKick = { 0, 0 };
    private readonly float[] _cannonAt = { 0, 0 };

    public bool AgesOn => Settings.TechAges != AgePace.Off && FortsOn;
    private int FirstAge => (int)Settings.FirstAge;
    private int LastAge => Math.Max(FirstAge, (int)Settings.LastAge);

    /// <summary>The age of a side (0 or 1), or of the king's village in 1 vs 1 (-1). With ages off, everyone looks as they always did.</summary>
    public Age AgeOf(int team)
    {
        if (Settings.TechAges == AgePace.Off) return Age.Stone;
        if (team is 0 or 1) return (Age)Math.Clamp(Save.Ages.ElementAtOrDefault(team), FirstAge, LastAge);
        return (Age)Math.Clamp(FirstAge + (CurrentReign is { } r ? r.Survived / 6 : 0), FirstAge, LastAge);
    }

    /// <summary>
    /// The age a building looks like. A new age works its way out from the castle: building number 'order' changes over
    /// a moment after the one before it.
    /// </summary>
    public Age LookOf(int team, int order)
    {
        var age = AgeOf(team);
        if (team is not (0 or 1) || age == Age.Wood || (int)age <= FirstAge) return age;
        return Time - AgeSince[team] < 1.4f + order * 0.45f ? age - 1 : age;
    }

    /// <summary>0 to 1 while building number 'order' is behind dust and scaffolding, or -1.</summary>
    public float ChangingOver(int team, int order)
    {
        if (team is not (0 or 1) || !AgesOn) return -1;
        float t = (Time - AgeSince[team] - order * 0.45f) / 2.8f;
        return t is >= 0 and <= 1 ? t : -1;
    }

    /// <summary>How far a side is through its age, 0 to 1 (1 in the last one).</summary>
    public float AgeProgress(int team)
    {
        int age = (int)AgeOf(team);
        return age >= LastAge ? 1 : MathUtil.Clamp01(Save.Research.ElementAtOrDefault(team) / AgeCost[age]);
    }

    /// <summary>The upgrade a side settled on in an age: 0 attack, 1 defence, or -1 for none yet.</summary>
    public int UpgradeOf(int team, Age age)
    {
        if (!AgesOn || team is not (0 or 1) || age > AgeOf(team)) return -1;
        return Save.AgePicks.ElementAtOrDefault(team * AgeCount + (int)age) - 1;
    }

    private bool Upgraded(int team, Age age, int pick) => UpgradeOf(team, age) == pick;
    /// <summary>An upgrade works for the side's own fighters, not for bosses or visitors.</summary>
    private int AgeTeam(Fighter f) => f.IsBoss || f.Legend != null || f.Alien != null ? -1 : f.Team;

    private void ResetAges()
    {
        Save.Ages = new[] { FirstAge, FirstAge };
        Save.Research = new float[2];
        Save.AgePicks = new int[2 * AgeCount];
        AgeSince[0] = AgeSince[1] = -100;
    }

    private void MendAges()
    {
        if (Save.Ages is not { Length: 2 } || Save.Research is not { Length: 2 } || Save.AgePicks is not { Length: 2 * AgeCount }) ResetAges();
        for (int t = 0; t < 2; t++)
        {
            Save.Ages[t] = Math.Clamp(Save.Ages[t], FirstAge, LastAge);
            if (!float.IsFinite(Save.Research[t]) || Save.Research[t] < 0) Save.Research[t] = 0;
        }
    }

    // ------------------------------------------------------------------ learning

    private readonly int[] _ageKOs = new int[2];

    private void UpdateAges(float dt)
    {
        if (AgeBanner != null && (Time - AgeBanner.Start > AgeBanner.Life || Time < AgeBanner.Start)) AgeBanner = null;
        for (int t = 0; t < 2; t++) CannonKick[t] = Math.Max(0, CannonKick[t] - dt * 1.6f);
        if (!AgesOn || Forts.Length != 2) { _ageKOs[0] = TeamKOs[0]; _ageKOs[1] = TeamKOs[1]; return; }
        MendAges();
        float pace = Settings.TechAges switch { AgePace.Slow => 0.5f, AgePace.Fast => 2.5f, _ => 1f };
        bool quiet = RaidTeam < 0 && Boss == null && Saucer == null;
        int kos0 = Math.Max(0, TeamKOs[0] - _ageKOs[0]), kos1 = Math.Max(0, TeamKOs[1] - _ageKOs[1]);
        _ageKOs[0] = TeamKOs[0]; _ageKOs[1] = TeamKOs[1];
        for (int t = 0; t < 2; t++)
        {
            int won = t == 0 ? kos0 : kos1, lost = t == 0 ? kos1 : kos0;
            float gain = won * 3 + lost * 1.5f + dt * ((quiet ? 0.1f : 0.03f) + LandmarksOf(t) * 0.025f);
            int behind = Save.Ages[1 - t] - Save.Ages[t];
            if (behind > 0) gain *= 1 + 0.35f * behind;      // word gets around
            Save.Research[t] += gain * pace;
            int age = Save.Ages[t];
            float need = age < LastAge ? AgeCost[age] : AgeCost[^1];
            if (Save.Research[t] >= need * 0.5f && Save.AgePicks[t * AgeCount + age] == 0) PickUpgrade(t, (Age)age);
            if (age < LastAge && Save.Research[t] >= need) EnterNextAge(t);
            else if (age >= LastAge) Save.Research[t] = Math.Min(Save.Research[t], need);
        }
        FireWallCannons(dt);
        SendTanks();
    }

    /// <summary>Moves a side on an age (also the "next age" button in the settings). False if it's already in the last one.</summary>
    public bool EnterNextAge(int team)
    {
        if (!AgesOn || Forts.Length != 2 || team is not (0 or 1)) return false;
        MendAges();
        int age = Save.Ages[team];
        if (age >= LastAge) return false;
        if (Save.AgePicks[team * AgeCount + age] == 0) PickUpgrade(team, (Age)age);
        Save.Ages[team] = ++age;
        Save.Research[team] = 0;
        AgeSince[team] = Time;
        AgesReached++;
        _cannonAt[team] = Time + 4;
        AgeBanner = new AgeBanner { Text = $"{FolkNames[CultureOf(team)]} enter the {AgeNames[age]}", Note = AgeNotes[age], Team = team, Start = Time };
        Emit(SoundKind.Fanfare, 0.6f, Forts[team].X);
        Announce($"{FolkNames[CultureOf(team)]} enter the {AgeNames[age]}: {AgeNotes[age]}.", TeamColors[team]);
        Confetti(new Vec2(Forts[team].X, Ground - Forts[team].Height - 10), 24);
        for (int i = 0; i < 8; i++) Dust(Forts[team].X + _rng.Range(-Forts[team].Width / 2, Forts[team].Width / 2), Ground, 1.2f);
        foreach (var f in Fighters.Where(f => f.Team == team && f.Alive && !f.IsBoss)) f.InspiredUntil = Math.Max(f.InspiredUntil, Time + 3);
        return true;
    }

    /// <summary>
    /// Half way through an age a side settles on one of its two upgrades. You can name attack or defence in the settings;
    /// left to themselves, a side with an experienced leader picks what it needs, and a greener one just picks.
    /// </summary>
    private void PickUpgrade(int team, Age age)
    {
        var wish = team == 0 ? Settings.RedUpgrades : Settings.BlueUpgrades;
        int pick;
        if (wish != UpgradeChoice.Leader) pick = wish == UpgradeChoice.Attack ? 0 : 1;
        else
        {
            var leader = Fighters.Where(f => f.Team == team && !f.IsBoss && f.Legend == null).OrderByDescending(f => f.Level).FirstOrDefault();
            bool wise = leader != null && _rng.NextDouble() < 0.35 + leader.Skill * 0.6;
            pick = wise ? (TeamKOs[team] >= TeamKOs[1 - team] ? 0 : 1) : _rng.Next(2);
        }
        Save.AgePicks[team * AgeCount + (int)age] = pick + 1;
        UpgradesPicked++;
        var (name, perk) = AgeUpgrades[(int)age][pick];
        AddText($"{TeamName(team)}: {name}!", new Vec2(Forts[team].X + (team == 0 ? 70 : -70), Ground - Forts[team].Height - 26), 10, TeamColors[team], life: 2.4f);
        Announce($"The {TeamName(team).ToLowerInvariant()} side chooses {name}: {perk}.", TeamColors[team], important: false);
        Emit(SoundKind.LevelUp, 0.35f, Forts[team].X);
    }

    // ------------------------------------------------------------------ what the upgrades do

    private float AgeMul(Fighter att, Fighter def)
    {
        if (!AgesOn) return 1;
        float m = 1;
        int a = AgeTeam(att), d = AgeTeam(def);
        if (Upgraded(a, Age.Wood, 0)) m *= 1.04f;
        if (Upgraded(a, Age.Iron, 0)) m *= 1.05f;
        if (Upgraded(d, Age.Wood, 1)) m *= 0.96f;
        if (Upgraded(d, Age.Iron, 1)) m *= 0.95f;
        if (Upgraded(d, Age.Steam, 1)) m *= 0.95f;
        return m;
    }

    private float AgeSiegeMul(int raiders, int home)
    {
        if (!AgesOn) return 1;
        float m = 1 - 0.07f * (int)AgeOf(home);          // later walls are tougher
        if (Upgraded(raiders, Age.Stone, 0)) m *= 1.35f;
        if (Upgraded(home, Age.Stone, 1)) m *= 0.7f;
        return m * (1 + 0.07f * (int)AgeOf(raiders));    // and so are the people knocking on them
    }

    private float ReloadSpeed(Fighter f) => AgesOn && Upgraded(AgeTeam(f), Age.Gunpowder, 0) && !f.Weapon.Magic ? 1.25f : 1f;

    /// <summary>Thatch and timber go up like a torch; brick, slate and fire buckets don't.</summary>
    private float AgeFireRisk(int team) => !AgesOn ? 1 : AgeOf(team) switch { Age.Wood => 1.25f, Age.Stone => 0.85f, Age.Iron => 0.7f, Age.Gunpowder => 0.6f, _ => 0.5f };

    // ------------------------------------------------------------------ weapons of each age

    /// <summary>The first and last age a weapon is handed out in. Magic never goes out of fashion.</summary>
    public static (Age From, Age To) AgesOf(WeaponDef w) => w.Shape switch
    {
        WeaponShape.Club => (Age.Wood, Age.Wood),
        WeaponShape.Bow or WeaponShape.Javelin or WeaponShape.ThrowingAxe => (Age.Wood, Age.Iron),
        WeaponShape.Sling => (Age.Wood, Age.Stone),
        WeaponShape.Spear or WeaponShape.Axe or WeaponShape.Nunchaku => (Age.Wood, Age.Gunpowder),
        WeaponShape.Dagger or WeaponShape.BoStaff or WeaponShape.Whip => (Age.Wood, Age.Steam),
        WeaponShape.Mace or WeaponShape.Longsword or WeaponShape.Flail or WeaponShape.Trident => (Age.Stone, Age.Gunpowder),
        WeaponShape.Sword or WeaponShape.Katana or WeaponShape.Scimitar => (Age.Stone, Age.Steam),
        WeaponShape.Crossbow or WeaponShape.Halberd => (Age.Iron, Age.Gunpowder),
        WeaponShape.Glaive or WeaponShape.Rapier or WeaponShape.Warhammer => (Age.Iron, Age.Steam),
        WeaponShape.Bomb or WeaponShape.Musket or WeaponShape.Blunderbuss or WeaponShape.Flintlock => (Age.Gunpowder, Age.Steam),
        WeaponShape.SteamHammer or WeaponShape.RivetGun => (Age.Steam, Age.Steam),
        _ when w.Magic || w.Enchanted => (Age.Wood, Age.Steam),
        _ => (Age.Steam, Age.Steam),                     // the eras pack and the sci-fi set
    };

    public static bool InAge(WeaponDef w, Age age) { var (from, to) = AgesOf(w); return age >= from && age <= to; }
    public static bool InAge(ShieldDef s, Age age) => s.Shape switch
    {
        ShieldShape.Kite => age >= Age.Stone, ShieldShape.Tower => age is Age.Iron or Age.Gunpowder, ShieldShape.Riot => age == Age.Steam, _ => true,
    };

    /// <summary>The sets switched off in the settings.</summary>
    private bool SetAllowed(WeaponDef w) => (Settings.SciFi || !w.SciFi) && (Settings.Enchanted || !w.Enchanted) && (Settings.Eras || !w.Era) && (Settings.Powder || !w.Powder);

    /// <summary>
    /// A weapon for a fighter of a team: one of its side's age in a team battle, anything otherwise. For a crate or a chest
    /// (no team) it's from whichever side is further on.
    /// </summary>
    private Loadout RandomLoadout(Loadout? previous = null, int team = -1, float rangedWeight = Armory.RangedWeight)
    {
        if (!AgesOn || Forts.Length != 2) return Armory.RandomLoadout(_rng, previous, SetAllowed, s => Settings.Eras || s.Shape != ShieldShape.Riot, rangedWeight);
        var age = team is 0 or 1 ? AgeOf(team) : (Age)Math.Max((int)AgeOf(0), (int)AgeOf(1));
        // the Steam Age's inventors now and then turn out something well ahead of its time
        bool ahead = _rng.NextDouble() < 0.25;
        return Armory.RandomLoadout(_rng, previous,
            w => SetAllowed(w) && InAge(w, age) && (ahead || !(w.SciFi || w.Era && w.Shape is not (WeaponShape.BoltRifle or WeaponShape.TrenchClub or WeaponShape.StickGrenade))),
            s => InAge(s, age) && (Settings.Eras || s.Shape != ShieldShape.Riot), rangedWeight);
    }

    /// <summary>When a battle starts, anyone holding something from the wrong age swaps it.</summary>
    private void MatchWeaponsToAge()
    {
        if (!AgesOn || Forts.Length != 2) return;
        foreach (var f in Fighters)
        {
            if (f.IsBoss || f.Legend != null || f.Alien != null || f.Team is not (0 or 1) || f.State != FState.Entering && f.State != FState.Idle || InAge(f.Weapon, AgeOf(f.Team))) continue;
            f.Loadout = RandomLoadout(f.Loadout, f.Team);
            f.Loaded = true;
        }
    }

    private static readonly string[] CultureGuns = { "Musket", "Flintlock pistols", "Blunderbuss", "Musket", "Blunderbuss", "Musket" };

    /// <summary>A kingdom's own weapons, less the ones from another age, plus its own kind of gun once there is powder.</summary>
    private List<WeaponDef> CultureArms(int culture, int team)
    {
        var names = CultureWeapons[culture].AsEnumerable();
        bool ages = AgesOn && Forts.Length == 2;
        if (ages && AgeOf(team) >= Age.Gunpowder && Settings.Powder) names = names.Append(CultureGuns[culture]).Append(CultureGuns[culture]);
        if (ages && AgeOf(team) == Age.Wood) names = names.Append("Club");
        return names.Select(n => Armory.Weapons.FirstOrDefault(w => w.Name == n)).Where(w => w != null && (!ages || InAge(w, AgeOf(team)))).Select(w => w!).ToList();
    }

    // ------------------------------------------------------------------ cannons on the walls, and the steam tank

    /// <summary>How high up the wall the guns stand.</summary>
    public float CannonY(Fort fort) => Ground - (fort.Level == 1 ? 18 : fort.Level == 2 ? 36 : 30);
    public float CannonX(Fort fort) => fort.X + (fort.Team == 0 ? 1 : -1) * (fort.Width / 2 - (fort.Level == 4 && CultureOf(fort.Team) != Japanese ? 21 : 6));

    /// <summary>From the Gunpowder Age a castle's guns open up on raiders and on monsters that come too close.</summary>
    private void FireWallCannons(float dt)
    {
        for (int t = 0; t < 2; t++)
        {
            if (AgeOf(t) < Age.Gunpowder || Time < _cannonAt[t] || OccupiedTeam == t) continue;
            var fort = Forts[t];
            var from = new Vec2(CannonX(fort) + (t == 0 ? 10 : -10), CannonY(fort) - 3);
            var foe = Fighters.Where(o => o.Targetable && o.Team != t && (o.Raiding || o.IsBoss) && (t == 0 ? o.X - from.X : from.X - o.X) is > 40 and < 420)
                .OrderBy(o => Math.Abs(o.X - from.X)).FirstOrDefault();
            var gunner = Fighters.FirstOrDefault(f => f.Team == t && !f.IsBoss && f.Legend == null);
            if (foe == null || gunner == null || !Enemies(gunner, foe)) { _cannonAt[t] = Time + 0.4f; continue; }
            _cannonAt[t] = Time + _rng.Range(4.5f, 6.5f) * (Upgraded(t, Age.Gunpowder, 1) ? 0.5f : 1f);
            CannonBall(gunner, from, foe, 13, 230);
            CannonShots++;
            CannonKick[t] = 1;
        }
    }

    private void CannonBall(Fighter gunner, Vec2 from, Fighter foe, float damage, float knock)
    {
        var aim = new Vec2(foe.X + foe.WalkVX * 0.3f + _rng.Range(-16f, 16f), Ground - foe.Y - 34 * foe.Size);
        const float grav = 260;
        float time = Math.Clamp(Math.Abs(aim.X - from.X) / 520, 0.12f, 0.9f);
        Projectiles.Add(new Projectile
        {
            Owner = gunner, Pos = from, Vel = new Vec2((aim.X - from.X) / time, (aim.Y - from.Y) / time - 0.5f * grav * time),
            Gravity = grav, Damage = damage, Knockback = knock, Kind = WeaponShape.Sling, Boulder = true, CannonBall = true,
        });
        PowderSmoke(from, Math.Sign(aim.X - from.X), 9);
        Emit(SoundKind.Explosion, 0.3f, from.X);
    }

    /// <summary>The white cloud black powder leaves hanging.</summary>
    private void PowderSmoke(Vec2 at, int dir, int puffs)
    {
        for (int i = 0; i < puffs; i++)
        {
            float life = _rng.Range(0.5f, 1.3f);
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(dir * _rng.Range(0f, 12f), _rng.Range(-3f, 3f)), Vel = new Vec2(dir * _rng.Range(8f, 60f), _rng.Range(-26f, -4f)),
                Life = life, MaxLife = life, Size = _rng.Range(2.5f, 5.5f), Color = new Rgba(200, 199, 196, 150),
            });
        }
        for (int i = 0; i < 4; i++)
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(dir * _rng.Range(0f, 8f), _rng.Range(-2f, 2f)), Vel = new Vec2(dir * 70, 0), Life = 0.08f, MaxLife = 0.08f, Size = _rng.Range(3f, 5f), Color = new Rgba(255, 214, 110, 250),
            });
    }

    /// <summary>Once in a while a Steam Age side sends its tank out for a few shots.</summary>
    private void SendTanks()
    {
        for (int t = 0; t < 2; t++)
        {
            var key = (t, HelperKind.Tank);
            if (AgeOf(t) != Age.Steam || OccupiedTeam == t) { _helperAt.Remove(key); continue; }
            float wait = Upgraded(t, Age.Steam, 0) ? 0.6f : 1f;
            if (!_helperAt.TryGetValue(key, out float at)) { _helperAt[key] = Time + _rng.Range(35f, 80f) * wait; continue; }
            if (Time < at) continue;
            if (!Fighters.Any(f => f.Team == t && f.Alive && Time - f.LastCombatTime < 4)) { _helperAt[key] = Time + 3; continue; }
            _helperAt[key] = Time + _rng.Range(110f, 170f) * wait;
            int dir = t == 0 ? 1 : -1;
            float x = Forts[t].X + dir * (Forts[t].Width / 2);
            Helpers.Add(new Helper { Kind = HelperKind.Tank, Team = t, X = x, Home = x, Dir = dir, Left = 3, Wait = 1.2f });
            TanksSent++;
            AddText("the steam tank rolls out!", new Vec2(x, Ground - 84), 11, TeamColors[t], life: 2f);
            Announce($"{FolkNames[CultureOf(t)]} send out their steam tank!", TeamColors[t]);
            Emit(SoundKind.Boss, 0.35f, x);
        }
    }

    private void UpdateSteamTank(Helper h, float dt)
    {
        int home = h.Team == 1 ? 1 : -1;
        if (_rng.NextDouble() < dt * 7)
        {
            float life = _rng.Range(0.7f, 1.4f);
            Particles.Add(new Particle { Pos = new Vec2(h.X - h.Dir * 17, Ground - 58), Vel = new Vec2(-h.Dir * _rng.Range(4f, 18f), -34), Life = life, MaxLife = life, Size = _rng.Range(3f, 6f), Color = new Rgba(120, 118, 120, 150) });
        }
        if (h.GoingHome)
        {
            h.X += home * 48 * dt; h.Phase -= 48 * dt;
            if (home * (h.X - h.Home) > 0) h.Fade -= dt * 1.4f;
            return;
        }
        float stop = h.Team == 1 ? Width * 0.7f : Width * 0.3f;
        bool there = h.Dir > 0 ? h.X >= stop : h.X <= stop;
        if (!there && h.Age < 12) { h.X += h.Dir * 42 * dt; h.Phase += 42 * dt; }
        h.Wait -= dt;
        if (h.Wait > 0 || !there && h.Age < 4) return;
        if (h.Left <= 0) { h.GoingHome = true; return; }
        var crew = Fighters.FirstOrDefault(f => f.Team == h.Team && !f.IsBoss && f.Legend == null);
        var foe = crew == null ? null : Fighters.Where(o => o.Targetable && Enemies(crew, o) && (o.X - h.X) * h.Dir > 50).OrderBy(o => Math.Abs(o.X - h.X)).FirstOrDefault();
        if (foe == null || crew == null) { if (h.Age > 18) h.GoingHome = true; return; }
        h.Left--; h.Wait = 2.3f; h.Kick = 1;
        CannonBall(crew, new Vec2(h.X + h.Dir * 37, Ground - 39), foe, 14, 240);
    }
}
