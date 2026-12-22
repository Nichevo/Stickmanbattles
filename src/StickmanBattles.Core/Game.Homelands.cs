namespace StickmanBattles.Core;

/// <summary>Who a kingdom sends out to help: a war boar, a healer monk, a catapult ship, a raiders' longship or a steam tank.</summary>
public enum HelperKind { Boar, Monk, Ship, Longship, Tank }

/// <summary>Something a special building sends into the fight. It can't be fought, and it goes home by itself.</summary>
public sealed class Helper
{
    public HelperKind Kind;
    public int Team;
    public float X, Home;
    public int Dir = 1;
    public float Age;
    public float Phase;             // how far it has walked or sailed, for legs, oars and waves
    public float Wait;              // seconds until it does its next thing
    public int Left;                // stones to lob, fighters to bowl over
    public bool GoingHome;
    public float Fade = 1;
    public float Healed;
    public Fighter? Patient;
    public readonly HashSet<Fighter> Met = new();
    public bool Healing;
    public float Kick;              // 1 just after the tank fires
}

/// <summary>
/// v6.3: the six homelands. Each side of the arena is a kingdom of one culture with its own castle, village, weapons,
/// clothes and four special buildings; this file holds who they are, how they're picked, and what the newer buildings do.
/// </summary>
public sealed partial class Game
{
    public const int European = 0, Japanese = 1, Highland = 2, Harbour = 3, Northern = 4, Desert = 5;
    public const int CultureCount = 6;

    /// <summary>Short names, also used in the settings file.</summary>
    public static readonly string[] CultureNames = { "European", "Japanese", "Highland", "Harbour", "Northern", "Desert" };
    /// <summary>How a kingdom of each culture is spoken of.</summary>
    public static readonly string[] KingdomNames =
        { "a European kingdom", "a Japanese kingdom", "a Highland clan", "a Harbour town", "a band of Northern Raiders", "a Desert kingdom" };
    private static readonly string[] HouseWords = { "cottage", "townhouse", "croft", "quay house", "turf house", "mud-brick house" };

    /// <summary>The four special buildings of each culture, in the order they're built.</summary>
    private static readonly LandmarkKind[][] CultureLandmarks =
    {
        new[] { LandmarkKind.Forge, LandmarkKind.Stables, LandmarkKind.GreatHall, LandmarkKind.SiegeWorkshop },
        new[] { LandmarkKind.Swordsmith, LandmarkKind.Dojo, LandmarkKind.Shrine, LandmarkKind.FireTower },
        new[] { LandmarkKind.Forge, LandmarkKind.BeastPens, LandmarkKind.GreatHall, LandmarkKind.StandingStones },
        new[] { LandmarkKind.Lighthouse, LandmarkKind.Shipwright, LandmarkKind.Alchemist, LandmarkKind.Cathedral },
        new[] { LandmarkKind.MeadHall, LandmarkKind.RuneStones, LandmarkKind.Smokehouse, LandmarkKind.LongshipDock },
        new[] { LandmarkKind.Bazaar, LandmarkKind.Stables, LandmarkKind.WaterGarden, LandmarkKind.Observatory },
    };

    public static string HouseWord(int culture) => HouseWords[Math.Clamp(culture, 0, CultureCount - 1)];

    /// <summary>Which slot (0 to 3) a special building has in a culture, or -1 if that culture doesn't build it.</summary>
    public static int LandmarkSlot(int culture, LandmarkKind k) => Array.IndexOf(CultureLandmarks[Math.Clamp(culture, 0, CultureCount - 1)], k);

    // ------------------------------------------------------------------ who is from where

    /// <summary>The cultures that may turn up (all of them, unless you've left some out).</summary>
    private List<int> KingdomPool()
    {
        var pool = Enumerable.Range(0, CultureCount).Where(c => !Settings.KingdomsLeftOut.Contains(CultureNames[c])).ToList();
        return pool.Count > 0 ? pool : Enumerable.Range(0, CultureCount).ToList();
    }

    /// <summary>A family's homeland: the same for every generation, so a clan stays a clan.</summary>
    public int HomeCulture(FighterRecord r)
    {
        var pool = KingdomPool();
        int h = 17;
        foreach (char ch in string.IsNullOrWhiteSpace(r.Family) ? r.Name : r.Family) h = h * 31 + ch;
        return pool[(int)((uint)(h ^ (h >> 7)) % pool.Count)];
    }

    /// <summary>The culture of a kingdom: team 0 or 1, or -1 for the king's village in 1 vs 1 (the king's own homeland).</summary>
    public int CultureOf(int team)
    {
        if (team is 0 or 1) return Math.Clamp(Save.Cultures.ElementAtOrDefault(team), 0, CultureCount - 1);
        return CurrentReign is { } r && Save.Fighters.TryGetValue(r.King, out var king) ? HomeCulture(king) : European;
    }

    /// <summary>Whose clothes a fighter wears: its kingdom's in team battles, its own homeland's otherwise, or -1 for plain.</summary>
    public int ClothesOf(Fighter f)
    {
        if (Settings.CultureClothes == ClothesMode.Off || Settings.ClassicLook || f.IsBoss || f.Minion || f.Legend != null || f.Alien != null || IsRobot(f)) return -1;
        if (Mode == GameMode.Teams && Settings.Forts && f.Team is 0 or 1 && Save.Cultures.ElementAtOrDefault(f.Team) >= 0 && Save.Cultures.Length == 2) return CultureOf(f.Team);
        return Settings.CultureClothes == ClothesMode.Everyone ? HomeCulture(f.Record) : -1;
    }

    private string _kingdomKey = "";
    private string KingdomKey() => $"{Settings.RedKingdom}|{Settings.BlueKingdom}|{string.Join(",", Settings.KingdomsLeftOut)}";
    private KingdomChoice ChoiceFor(int team) => team == 0 ? Settings.RedKingdom : Settings.BlueKingdom;

    /// <summary>A culture from the pool for one side, different from the other side's when there's a choice.</summary>
    private int PickCulture(int other)
    {
        var pool = KingdomPool();
        if (pool.Count > 1) pool.Remove(other);
        return pool[_rng.Next(pool.Count)];
    }

    /// <summary>Picks each side's culture when its kingdom is new (a bare fort with no houses), or when the setting names one.</summary>
    private void AssignCultures()
    {
        _kingdomKey = KingdomKey();
        if (Save.Cultures.Length != 2) Save.Cultures = new[] { -1, -1 };
        if (Save.Landmarks.Length == 2) for (int t = 0; t < 2; t++) Save.Landmarks[t] = Math.Min(Save.Landmarks[t], MaxLandmarks);
        bool Fresh(int t) => Save.Cultures[t] is < 0 or >= CultureCount || (Save.FortLevels.ElementAtOrDefault(t) <= 1 && Save.VillageHouses.ElementAtOrDefault(t) == 0 && Save.Landmarks.ElementAtOrDefault(t) == 0);
        bool Open(int t) => ChoiceFor(t) == KingdomChoice.Random && Fresh(t);
        bool open0 = Open(0), open1 = Open(1);
        for (int t = 0; t < 2; t++) if (ChoiceFor(t) != KingdomChoice.Random) Save.Cultures[t] = (int)ChoiceFor(t) - 1;
        if (open0) Save.Cultures[0] = PickCulture(open1 ? -1 : Save.Cultures[1]);
        if (open1) Save.Cultures[1] = PickCulture(Save.Cultures[0]);
    }

    /// <summary>Called when a fort falls back to bare with nothing behind it: the next kingdom there may be different.</summary>
    private void MaybeNewCulture(int team)
    {
        if (team is not (0 or 1) || ChoiceFor(team) != KingdomChoice.Random || Save.Cultures.Length != 2) return;
        if (Save.FortLevels.ElementAtOrDefault(team) > 1 || Save.VillageHouses.ElementAtOrDefault(team) > 0 || Save.Landmarks.ElementAtOrDefault(team) > 0) return;
        int was = Save.Cultures[team];
        Save.Cultures[team] = PickCulture(Save.Cultures[1 - team]);
        if (was != Save.Cultures[team])
            Announce($"The {TeamName(team).ToLowerInvariant()} side starts over as {KingdomNames[Save.Cultures[team]]}.", TeamColors[team], important: false);
    }

    public string FortWord(int team, int level) => (CultureOf(team), level) switch
    {
        (Japanese, 1) => "a bamboo fence", (Japanese, 2) => "a plaster wall", (Japanese, 3) => "a turret", (Japanese, _) => "a castle keep",
        (Highland, 1) => "a drystone wall", (Highland, 2) => "a ring wall", (Highland, 3) => "a round tower", (Highland, _) => "a clan keep",
        (Harbour, 1) => "a driftwood fence", (Harbour, 2) => "a sea wall", (Harbour, 3) => "a bell turret", (Harbour, _) => "a sea castle",
        (Northern, 1) => "a stockade", (Northern, 2) => "a rampart", (Northern, 3) => "a timber watchtower", (Northern, _) => "a jarl's hall",
        (Desert, 1) => "a mud-brick wall", (Desert, 2) => "a sandstone wall", (Desert, 3) => "a desert tower", (Desert, _) => "a domed palace",
        (_, 1) => "a palisade", (_, 2) => "a stone wall", (_, 3) => "a tower", _ => "a castle",
    };

    // ------------------------------------------------------------------ culture weapons

    private static readonly string[][] CultureWeapons =
    {
        new[] { "Longsword", "Axe", "Warhammer", "Mace", "Sword", "Flail", "Crossbow", "Halberd" },
        new[] { "Katana", "Spear", "Glaive", "Bow", "Bo staff", "Nunchaku", "Katana", "Spear" },
        new[] { "Axe", "Warhammer", "Longsword", "Mace", "Dagger", "Axe", "Longsword", "Spear" },
        new[] { "Spear", "Rapier", "Trident", "Crossbow", "Scimitar", "Rapier", "Trident", "Whip" },
        new[] { "Axe", "Spear", "Sword", "Axe", "Throwing axes", "Spear", "Flail", "Mace" },
        new[] { "Scimitar", "Spear", "Scimitar", "Glaive", "Bow", "Dagger", "Scimitar", "Spear" },
    };
    private static readonly float[] CultureShieldChance = { 0.6f, 0.15f, 0.65f, 0.4f, 0.8f, 0.5f };
    private static readonly string[]?[] CultureShields =
    {
        null, null, new[] { "Round shield", "Buckler" }, new[] { "Kite shield", "Buckler" }, new[] { "Round shield" }, new[] { "Buckler", "Round shield" },
    };

    /// <summary>About half the time, a teams-mode fighter comes back with one of its kingdom's own weapons.</summary>
    private void MaybeCultureLoadout(Fighter f)
    {
        if (!Settings.CultureWeapons || Forts.Length != 2 || f.Team is not (0 or 1) || f.IsBoss || f.Legend != null || _rng.NextDouble() > 0.5) return;
        int culture = CultureOf(f.Team);
        var arms = CultureArms(culture, f.Team);
        if (arms.Count == 0) return;
        var w = arms[_rng.Next(arms.Count)];
        if (w.Ranged && _rng.NextDouble() > 0.5) return;
        ShieldDef? s = null;
        if (!w.TwoHanded && _rng.NextDouble() < CultureShieldChance[culture])
        {
            var own = CultureShields[culture];
            var from = Armory.Shields.Where(x => (own != null ? own.Contains(x.Name) : x.Shape != ShieldShape.Riot) && (!AgesOn || InAge(x, AgeOf(f.Team)))).ToList();
            if (from.Count == 0) from.Add(Armory.Shields[0]);
            s = from[_rng.Next(from.Count)];
        }
        f.Loadout = new Loadout(w, s);
    }

    // ------------------------------------------------------------------ what the newer buildings do

    public readonly List<Helper> Helpers = new();
    public int BoarsSent, MonksSent, ShipsSent, LongshipsSent, RuneShields, PotionsDrunk, PrizeWeapons, FireBombs;
    private readonly Dictionary<(int Team, HelperKind Kind), float> _helperAt = new();

    /// <summary>A bazaar sends some fighters back in with a gilded weapon that bites harder.</summary>
    private void MaybePrizeWeapon(Fighter f)
    {
        f.Prize = null;
        if (!Has(f, LandmarkKind.Bazaar) || _rng.NextDouble() > 0.35) return;
        f.Prize = f.Weapon;
        PrizeWeapons++;
    }

    /// <summary>Rune stones turn aside magic and missiles; standing stones can swallow a killing blow, once a life.</summary>
    private float HomelandGuard(Fighter att, Fighter def, bool isProjectile, float dmg, Vec2 at)
    {
        if (dmg <= 0 || def.IsBoss || def.Legend != null) return dmg;
        if ((isProjectile || att.Weapon.Magic || att.Weapon.Enchanted) && Has(def, LandmarkKind.RuneStones)) dmg *= 0.75f;
        if (dmg >= def.Hp && !def.RuneShieldUsed && Has(def, LandmarkKind.StandingStones))
        {
            def.RuneShieldUsed = true;
            if (_rng.NextDouble() < 0.35)
            {
                RuneShields++;
                Sparks(at, new Rgba(130, 220, 255), 20, 1.2f);
                ImpactRing(at, true);
                AddText("RUNE SHIELD!", new Vec2(def.X, Ground - def.Y - def.Height - 16), 12, new Rgba(60, 160, 220), life: 1.4f);
                Emit(SoundKind.Block, 0.6f, def.X);
                return 0;
            }
        }
        return dmg;
    }

    /// <summary>A mead hall toasts every knockout.</summary>
    private void HomelandKO(Fighter winner)
    {
        if (!winner.Alive || !Has(winner, LandmarkKind.MeadHall)) return;
        winner.Hp = Math.Min(winner.MaxHp, winner.Hp + 12);
        winner.InspiredUntil = Math.Max(winner.InspiredUntil, Time + 3);
        AddText("skol!", new Vec2(winner.X, Ground - winner.Y - winner.Height - 20), 10, new Rgba(220, 160, 40), life: 1.2f);
    }

    /// <summary>A raid begins: a longship rows alongside the raiders, and a lighthouse catches them in its beam.</summary>
    private void HomelandRaid(int raiders)
    {
        if (HasLandmark(raiders, LandmarkKind.LongshipDock))
        {
            LongshipsSent++;
            float x = LandmarkX(raiders, LandmarkSlot(CultureOf(raiders), LandmarkKind.LongshipDock));
            Helpers.Add(new Helper { Kind = HelperKind.Longship, Team = raiders, X = x, Home = x, Dir = raiders == 1 ? -1 : 1 });
            foreach (var f in Fighters.Where(f => f.Raiding && f.Alive)) f.InspiredUntil = Math.Max(f.InspiredUntil, Time + 5);
        }
        int home = 1 - raiders;
        if (!HasLandmark(home, LandmarkKind.Lighthouse)) return;
        foreach (var f in Fighters.Where(f => f.Raiding && f.Alive)) f.BlindUntil = Math.Max(f.BlindUntil, Time + 4);
        foreach (var f in Fighters.Where(f => f.Alive && f.Team == home && !f.IsBoss)) f.InspiredUntil = Math.Max(f.InspiredUntil, Time + 3);
        BellsRung++;
        float lx = LandmarkX(home, LandmarkSlot(CultureOf(home), LandmarkKind.Lighthouse));
        Emit(SoundKind.Bell, 0.5f, lx);
        AddText("raiders sighted!", new Vec2(lx, Ground - 90), 10, TeamColors[home], life: 2f);
    }

    private void UpdateHomelands(float dt)
    {
        foreach (var f in Fighters)
        {
            if (!f.Alive || f.IsBoss || f.State == FState.Waiting) continue;
            if (f.State == FState.Idle && Time - f.LastCombatTime > 3 && f.Hp < f.MaxHp && Has(f, LandmarkKind.Smokehouse)) f.Hp = Math.Min(f.MaxHp, f.Hp + 2.5f * dt);
            if (Has(f, LandmarkKind.WaterGarden) && f.State is FState.Idle or FState.Block) f.Stamina = Math.Min(Fighter.MaxStamina, f.Stamina + 9 * dt);
            if (!f.PotionUsed && f.Hp < f.MaxHp * 0.4f && f.State == FState.Idle && Has(f, LandmarkKind.Alchemist) && _rng.NextDouble() < dt * 0.8)
            {
                f.PotionUsed = true;
                PotionsDrunk++;
                f.Hp = Math.Min(f.MaxHp, f.Hp + f.MaxHp * 0.2f);
                Sparks(new Vec2(f.X, Ground - f.Y - f.Height * 0.7f), new Rgba(120, 230, 160), 10, 0.8f);
                AddText("gulps a potion", new Vec2(f.X, Ground - f.Y - f.Height - 16), 10, new Rgba(50, 160, 90), life: 1.4f);
            }
        }
        // alchemists' raiders carry a fire bomb for the village behind the walls
        if (RaidTeam is 0 or 1 && !_bombThrown && Settings.Fire != FireMode.Off && HasLandmark(RaidTeam, LandmarkKind.Alchemist) && Forts.Length == 2
            && Fighters.FirstOrDefault(f => f.Raiding && f.Alive && Math.Abs(f.X - Forts[1 - RaidTeam].X) < 190) is { } thrower)
        {
            _bombThrown = true;
            if (_rng.NextDouble() < 0.6 && IgniteNewest(1 - RaidTeam, raid: false))
            {
                FireBombs++;
                AddText("hurls a fire bomb!", new Vec2(thrower.X, Ground - thrower.Y - thrower.Height - 16), 10, new Rgba(230, 110, 30), life: 1.6f);
                Emit(SoundKind.Throw, 0.5f, thrower.X);
            }
        }
        if (RaidTeam < 0) _bombThrown = false;
        SendHelpers();
        foreach (var h in Helpers) UpdateHelper(h, dt);
        Helpers.RemoveAll(h => h.Fade <= 0 || h.X < -140 || h.X > Width + 140);
    }
    private bool _bombThrown;

    /// <summary>The fighters a kingdom's helpers work for, and the ones they work against.</summary>
    private List<Fighter> Folk(int team) => Fighters.Where(f => f.Alive && f.State != FState.Waiting && PerkTeam(f) == team).ToList();
    private bool FoeOf(int team, Fighter o) => o.Targetable && Fighters.FirstOrDefault(f => PerkTeam(f) == team) is { } one && Enemies(one, o);

    private void SendHelpers()
    {
        if (Tournament != null) return;
        for (int team = -1; team <= 1; team++)
        {
            Due(LandmarkKind.BeastPens, HelperKind.Boar, 45, 80);
            Due(LandmarkKind.Cathedral, HelperKind.Monk, 22, 38);
            Due(LandmarkKind.Shipwright, HelperKind.Ship, 55, 90);

            void Due(LandmarkKind building, HelperKind kind, float lo, float hi)
            {
                if (!HasLandmark(team, building)) { _helperAt.Remove((team, kind)); return; }
                if (!_helperAt.TryGetValue((team, kind), out float at)) { _helperAt[(team, kind)] = Time + _rng.Range(lo * 0.4f, hi * 0.6f); return; }
                if (Time < at) return;
                var folk = Folk(team);
                var patient = kind == HelperKind.Monk ? folk.Where(f => f.Hp < f.MaxHp * 0.6f && f.FloorY < 10 && f.State != FState.Entering).OrderBy(f => f.Hp / f.MaxHp).FirstOrDefault() : null;
                bool wanted = kind == HelperKind.Monk ? patient != null : folk.Any(f => Time - f.LastCombatTime < 4);
                if (!wanted) { _helperAt[(team, kind)] = Time + 3; return; }
                _helperAt[(team, kind)] = Time + _rng.Range(lo, hi);
                float x = LandmarkX(team, LandmarkSlot(CultureOf(team), building));
                int dir = team == 1 ? -1 : 1;
                Helpers.Add(new Helper
                {
                    Kind = kind, Team = team, Home = x, Dir = dir, Patient = patient, Wait = 0.4f, X = x,
                    Left = kind == HelperKind.Boar ? 3 : 2,
                });
                switch (kind)
                {
                    case HelperKind.Boar: BoarsSent++; AddText("a war boar charges!", new Vec2(x, Ground - 40), 10, HelperColor(team), life: 1.8f); Emit(SoundKind.Land, 0.4f, x); break;
                    case HelperKind.Monk: MonksSent++; break;
                    case HelperKind.Ship: ShipsSent++; AddText("a catapult ship!", new Vec2(x, Ground - 90), 10, HelperColor(team), life: 1.8f); Emit(SoundKind.Bell, 0.35f, x); break;
                }
            }
        }
    }

    private Rgba HelperColor(int team) => team is 0 or 1 ? TeamColors[team] : new Rgba(150, 110, 40);

    private void UpdateHelper(Helper h, float dt)
    {
        h.Age += dt;
        if (Tournament != null || h.Age > 40 || (h.Team is 0 or 1 && Forts.Length != 2)) h.Fade -= dt * 2;
        switch (h.Kind)
        {
            case HelperKind.Boar:
            {
                float speed = 250 * dt;
                h.X += h.Dir * speed; h.Phase += speed;
                if (_rng.NextDouble() < dt * 9) Dust(h.X - h.Dir * 12, Ground, 0.4f);
                if (h.Left <= 0) break;
                foreach (var o in Fighters)
                {
                    if (h.Met.Contains(o) || Math.Abs(o.X - h.X) > 20 || o.Y > 26 || o.IsBoss || !FoeOf(h.Team, o)) continue;
                    h.Met.Add(o);
                    if (o.State == FState.Dodge || o.Airborne || o.MechHp > 0) continue;
                    h.Left--;
                    if (o.Horse != null) { Dismount(o, bolt: false); break; }
                    o.Hp = Math.Max(1, o.Hp - 7);
                    o.KX += h.Dir * 220;
                    o.PendingBlock = 0;
                    o.SetState(FState.Stunned, 1.0f);
                    o.KnockedDown = true;
                    Dust(o.X, Ground, 1);
                    AddText("bowled over!", new Vec2(o.X, Ground - 75 * o.Size), 10, new Rgba(150, 90, 40));
                    Emit(SoundKind.Kick, 0.6f, o.X);
                    break;
                }
                break;
            }
            case HelperKind.Monk:
            {
                h.Healing = false;
                var p = h.Patient;
                if (p == null || !p.Alive || p.Hp >= p.MaxHp * 0.95f || h.Healed >= 28 || h.Age > 16 || p.FloorY > 10 || PerkTeam(p) != h.Team) h.GoingHome = true;
                float goal = h.GoingHome ? h.Home : p!.X - Math.Sign(p.X - h.X) * 20;
                float gap = goal - h.X;
                if (Math.Abs(gap) > 4)
                {
                    float step = Math.Min(Math.Abs(gap), 95 * dt);
                    h.Dir = Math.Sign(gap); h.X += h.Dir * step; h.Phase += step;
                    if (h.GoingHome || Math.Abs(p!.X - h.X) > 45) break;
                }
                if (h.GoingHome) { h.Fade -= dt * 2; break; }
                h.Healing = true;
                h.Dir = p!.X >= h.X ? 1 : -1;
                float heal = Math.Min(p.MaxHp - p.Hp, 7 * dt);
                p.Hp += heal; h.Healed += heal;
                if (_rng.NextDouble() < dt * 10) Sparks(new Vec2(p.X, Ground - p.Y - p.Height * 0.5f), new Rgba(255, 235, 140), 1, 0.5f);
                break;
            }
            case HelperKind.Ship:
            {
                float stop = h.Team == 1 ? Width * 0.74f : Width * 0.26f;
                bool there = h.Dir > 0 ? h.X >= stop : h.X <= stop;
                if (h.GoingHome)
                {
                    float back = h.Team == 1 ? 1 : -1;
                    h.X += back * 60 * dt; h.Phase += 60 * dt;
                    if (back * (h.X - h.Home) > 0) h.Fade -= dt * 1.2f;
                    break;
                }
                if (!there && h.Age < 14) { h.X += h.Dir * 70 * dt; h.Phase += 70 * dt; break; }
                h.Wait -= dt;
                if (h.Wait > 0) break;
                if (h.Left <= 0) { h.GoingHome = true; break; }
                var foe = Fighters.Where(o => FoeOf(h.Team, o) && Math.Abs(o.X - h.X) > 60).OrderBy(o => Math.Abs(o.X - h.X)).FirstOrDefault();
                var crew = Fighters.FirstOrDefault(f => PerkTeam(f) == h.Team);
                if (foe == null || crew == null) { h.GoingHome = true; break; }
                h.Left--; h.Wait = 2.4f;
                var from = new Vec2(h.X + h.Dir * 4, Ground - 34);
                var aim = new Vec2(foe.X + foe.WalkVX * 0.5f + _rng.Range(-22f, 22f), Ground - foe.Y - 30);
                const float time = 1.25f, grav = 420;
                Projectiles.Add(new Projectile
                {
                    Owner = crew, Pos = from, Vel = new Vec2((aim.X - from.X) / time, (aim.Y - from.Y) / time - 0.5f * grav * time),
                    Gravity = grav, Damage = 14, Knockback = 200, Kind = WeaponShape.Sling, Boulder = true,
                });
                Emit(SoundKind.Throw, 0.5f, h.X);
                break;
            }
            case HelperKind.Tank:
                h.Kick = Math.Max(0, h.Kick - dt * 1.8f);
                UpdateSteamTank(h, dt);
                break;
            default:   // the longship rows with the raiders until they're over the far side
                h.X += h.Dir * 125 * dt; h.Phase += 125 * dt;
                if (RaidTeam != h.Team || (h.Dir > 0 ? h.X > Width * 0.66f : h.X < Width * 0.34f)) h.Fade -= dt * 0.8f;
                break;
        }
    }
}
