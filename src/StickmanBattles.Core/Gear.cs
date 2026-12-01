namespace StickmanBattles.Core;

public enum GearSlot { Hat, Armor, Cape }

public enum GearLook
{
    Headband, Cap, Helmet, Viking, Wizard, TopHat, Pirate, Party, Crown, HornedSkull,
    Leather, Chainmail, Plate, GoldArmor,
    Cape, RoyalCape,
}

/// <summary>
/// Something a fighter can wear. Armor removes a share of incoming damage; SpeedMul slows heavy gear.
/// UnlockLevel 0 means it can only be awarded (by you, a tournament win or a boss kill).
/// </summary>
public sealed record GearDef(string Id, string Name, GearSlot Slot, GearLook Look, float Armor, float SpeedMul, int UnlockLevel, Rgba Color);

public static class GearCatalog
{
    public static readonly List<GearDef> All = new()
    {
        new("headband", "Headband",        GearSlot.Hat,   GearLook.Headband,    0.00f, 1.00f, 2,  new Rgba(200, 40, 40)),
        new("cap",      "Leather cap",     GearSlot.Hat,   GearLook.Cap,         0.02f, 1.00f, 4,  new Rgba(130, 85, 45)),
        new("helmet",   "Iron helmet",     GearSlot.Hat,   GearLook.Helmet,      0.04f, 1.00f, 7,  new Rgba(150, 155, 165)),
        new("viking",   "Viking helmet",   GearSlot.Hat,   GearLook.Viking,      0.05f, 1.00f, 12, new Rgba(150, 155, 165)),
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
            var best = r.Owned.Select(Get).Where(g => g != null && g.Slot == slot)
                .OrderByDescending(g => g!.UnlockLevel == 0 ? 100 : g.UnlockLevel).FirstOrDefault();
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
