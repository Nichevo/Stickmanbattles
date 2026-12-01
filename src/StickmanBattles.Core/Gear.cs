namespace StickmanBattles.Core;

public enum GearSlot { Hat, Armor, Cape }

public enum GearLook
{
    Headband, Cap, Helmet, Viking, Wizard, TopHat, Pirate, Party, Crown, HornedSkull,
    Leather, Chainmail, Plate, GoldArmor,
    Cape, RoyalCape,
    // v5 armour sets
    GreatHelm, Kabuto, RuneHood, StarVisor,
    KnightPlate, SamuraiDo, VikingMail, RuneRobe, StarSuit,
}

/// <summary>Matching hat and armour from one set give a bonus on top of their armour value.</summary>
public static class GearSets
{
    public const string Knight = "knight", Samurai = "samurai", Viking = "viking", Rune = "rune", Starsteel = "starsteel";
    public static readonly string[] All = { Knight, Samurai, Viking, Rune, Starsteel };

    public static string Describe(string set) => set switch
    {
        Knight => "Knight set: blocks soak 10% more",
        Samurai => "Samurai set: wider parry window",
        Viking => "Viking set: shrugs off the first stagger of every fight",
        Rune => "Rune set: magic hurts 40% less",
        Starsteel => "Starsteel set: bullets and lasers hurt 35% less",
        _ => "",
    };

    /// <summary>Each fighter leans toward one set, so a high-level roster doesn't all dress alike.</summary>
    public static string FavouriteOf(string name)
    {
        int h = 17;
        foreach (char ch in name) h = h * 31 + ch;
        return All[(int)((uint)h % All.Length)];
    }
}

/// <summary>
/// Something a fighter can wear. Armor removes a share of incoming damage; SpeedMul slows heavy gear.
/// UnlockLevel 0 means it can only be awarded (by you, a tournament win or a boss kill).
/// </summary>
public sealed record GearDef(string Id, string Name, GearSlot Slot, GearLook Look, float Armor, float SpeedMul, int UnlockLevel, Rgba Color, string? Set = null)
{
    public bool SciFi => Set == GearSets.Starsteel;
}

public static class GearCatalog
{
    public static readonly List<GearDef> All = new()
    {
        new("headband", "Headband",        GearSlot.Hat,   GearLook.Headband,    0.00f, 1.00f, 2,  new Rgba(200, 40, 40)),
        new("cap",      "Leather cap",     GearSlot.Hat,   GearLook.Cap,         0.02f, 1.00f, 4,  new Rgba(130, 85, 45)),
        new("helmet",   "Iron helmet",     GearSlot.Hat,   GearLook.Helmet,      0.04f, 1.00f, 7,  new Rgba(150, 155, 165)),
        new("viking",   "Viking helmet",   GearSlot.Hat,   GearLook.Viking,      0.05f, 1.00f, 12, new Rgba(150, 155, 165), GearSets.Viking),
        new("wizard",   "Wizard hat",      GearSlot.Hat,   GearLook.Wizard,      0.00f, 1.00f, 0,  new Rgba(70, 50, 170)),
        new("tophat",   "Top hat",         GearSlot.Hat,   GearLook.TopHat,      0.00f, 1.00f, 0,  new Rgba(30, 30, 30)),
        new("pirate",   "Pirate hat",      GearSlot.Hat,   GearLook.Pirate,      0.00f, 1.00f, 0,  new Rgba(30, 30, 30)),
        new("party",    "Party hat",       GearSlot.Hat,   GearLook.Party,       0.00f, 1.00f, 0,  new Rgba(240, 90, 180)),
        new("crown",    "Champion's crown", GearSlot.Hat,  GearLook.Crown,       0.03f, 1.00f, 0,  new Rgba(240, 190, 20)),
        new("skull",    "Horned skull",    GearSlot.Hat,   GearLook.HornedSkull, 0.06f, 1.00f, 0,  new Rgba(235, 230, 210)),
        new("leather",  "Leather vest",    GearSlot.Armor, GearLook.Leather,     0.05f, 1.00f, 5,  new Rgba(130, 85, 45)),
        new("chain",    "Chainmail",       GearSlot.Armor, GearLook.Chainmail,   0.08f, 0.97f, 9,  new Rgba(150, 155, 165)),
        new("plate",    "Plate armor",     GearSlot.Armor, GearLook.Plate,       0.12f, 0.93f, 15, new Rgba(175, 180, 192)),
        new("gold",     "Golden armor",    GearSlot.Armor, GearLook.GoldArmor,   0.10f, 0.97f, 0,  new Rgba(230, 180, 30)),
        new("cape",     "Cape",            GearSlot.Cape,  GearLook.Cape,        0.00f, 1.00f, 3,  new Rgba(0, 0, 0)), // uses the fighter's color
        new("royal",    "Royal cape",      GearSlot.Cape,  GearLook.RoyalCape,   0.00f, 1.00f, 20, new Rgba(120, 20, 140)),
        // v5 sets: wear both pieces for the set bonus
        new("greathelm", "Great helm",     GearSlot.Hat,   GearLook.GreatHelm,   0.05f, 1.00f, 10, new Rgba(170, 175, 185), GearSets.Knight),
        new("knight",   "Knight's plate",  GearSlot.Armor, GearLook.KnightPlate, 0.12f, 0.93f, 14, new Rgba(170, 175, 185), GearSets.Knight),
        new("vmail",    "Viking mail",     GearSlot.Armor, GearLook.VikingMail,  0.08f, 0.98f, 13, new Rgba(140, 145, 150), GearSets.Viking),
        new("kabuto",   "Kabuto",          GearSlot.Hat,   GearLook.Kabuto,      0.04f, 1.00f, 17, new Rgba(40, 40, 50), GearSets.Samurai),
        new("do",       "Samurai armour",  GearSlot.Armor, GearLook.SamuraiDo,   0.09f, 1.00f, 18, new Rgba(150, 30, 35), GearSets.Samurai),
        new("runehood", "Rune hood",       GearSlot.Hat,   GearLook.RuneHood,    0.02f, 1.00f, 22, new Rgba(35, 45, 90), GearSets.Rune),
        new("runerobe", "Rune robe",       GearSlot.Armor, GearLook.RuneRobe,    0.05f, 1.00f, 24, new Rgba(35, 45, 90), GearSets.Rune),
        new("starhelm", "Starsteel helm",  GearSlot.Hat,   GearLook.StarVisor,   0.05f, 1.00f, 26, new Rgba(215, 220, 230), GearSets.Starsteel),
        new("starsuit", "Starsteel suit",  GearSlot.Armor, GearLook.StarSuit,    0.10f, 0.98f, 28, new Rgba(215, 220, 230), GearSets.Starsteel),
    };

    public static GearDef? Get(string? id) => string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(g => g.Id == id);

    /// <summary>Gives the fighter every item it has unlocked by level, and wears the best of each slot (unless you've dressed it yourself).</summary>
    public static List<string> UnlockForLevel(FighterRecord r)
    {
        var fresh = new List<string>();
        foreach (var g in All)
            if (g.UnlockLevel > 0 && r.Level >= g.UnlockLevel && !r.Owned.Contains(g.Id)) { r.Owned.Add(g.Id); fresh.Add(g.Id); }
        if (r.AutoGear) EquipBest(r);
        return fresh;
    }

    public static void EquipBest(FighterRecord r)
    {
        foreach (GearSlot slot in Enum.GetValues<GearSlot>())
        {
            // Prizes first, then the fighter's favourite set, then the newest unlock.
            string fav = GearSets.FavouriteOf(r.Name);
            var best = r.Owned.Select(Get).Where(g => g != null && g.Slot == slot)
                .OrderByDescending(g => (g!.UnlockLevel == 0 ? 100 : g.UnlockLevel) + (g.Set == fav ? 40 : 0)).FirstOrDefault();
            if (best != null) r.SetSlot(slot, best.Id);
        }
    }

    public static void Award(FighterRecord r, string id, bool wear = true)
    {
        var g = Get(id);
        if (g == null) return;
        if (!r.Owned.Contains(id)) r.Owned.Add(id);
        if (wear) r.SetSlot(g.Slot, id);
    }
}
