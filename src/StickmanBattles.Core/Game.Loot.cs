namespace StickmanBattles.Core;

/// <summary>Treasure chests that float down from the top of the screen. Everyone races for them.</summary>
public sealed partial class Game
{
    private float _chestTimer = 70;

    /// <summary>Drops a treasure chest on a parachute somewhere across the arena.</summary>
    public bool DropChest(float x = float.NaN)
    {
        if (Tournament != null || Pickups.Count(p => p.Chest) >= 2) return false;
        if (float.IsNaN(x)) x = _rng.Range(Width * 0.15f, Width * 0.85f);
        Pickups.Add(new Pickup { Pos = new Vec2(x, -20), Loadout = Armory.RandomLoadout(_rng, null, Settings.SciFi, Settings.Enchanted, Settings.Eras), Chest = true, Life = 45 });
        Announce("A treasure chest is floating down!", new Rgba(200, 150, 20));
        return true;
    }

    private void UpdateLoot(float dt)
    {
        if (Settings.LootChests && Tournament == null)
        {
            _chestTimer -= dt;
            if (_chestTimer <= 0)
            {
                _chestTimer = _rng.Range(60f, 120f);
                DropChest();
            }
        }
        foreach (var f in Fighters)
            if (f.Alive && f.Weapon.Name.StartsWith("Golden") && _rng.NextDouble() < dt * 5)
                Sparks(new Vec2(f.X + f.Facing * 16 * f.Size, Ground - f.Y - 48 * f.Size), new Rgba(255, 215, 80), 1, 0.4f);
    }

    /// <summary>A gold-plated copy of a weapon: hits a third harder. It's lost when the fighter is knocked out.</summary>
    private static WeaponDef Golden(WeaponDef w) => w with { Name = "Golden " + w.Name.ToLowerInvariant(), Damage = w.Damage * 1.3f };

    private void OpenChest(Fighter f, Pickup p)
    {
        Challenge("chest", f);
        string prize;
        double roll = _rng.NextDouble();
        var locked = GearCatalog.All.Where(g => !f.Record.Owned.Contains(g.Id)).ToList();
        if (roll < 0.35)
        {
            var w = Armory.RandomLoadout(_rng, null, Settings.SciFi, Settings.Enchanted, Settings.Eras).Weapon;
            f.Loadout = new Loadout(Golden(w), w.TwoHanded ? null : f.Shield);
            f.Loaded = true;
            prize = f.Weapon.Name.ToLowerInvariant();
        }
        else if (roll < 0.55 && locked.Count > 0)
        {
            var g = locked[_rng.Next(locked.Count)];
            GearCatalog.Award(f.Record, g.Id, wear: f.Record.AutoGear);
            prize = g.Name.ToLowerInvariant();
        }
        else if (roll < 0.7)
        {
            f.Hp = f.MaxHp;
            f.Stamina = Fighter.MaxStamina;
            f.InspiredUntil = Time + 10;
            prize = "a healing potion";
        }
        else if (roll < 0.85 && Settings.SciFi && Settings.Companions && !HasDrone(f) && _rng.NextDouble() < 0.3)
        {
            GiveDrone(f);
            prize = "a helper drone";
        }
        else if (roll < 0.85 || !Settings.Companions || f.Pet != null)
        {
            GainXp(f, 40);
            prize = "a bag of gold (40 XP)";
        }
        else
        {
            GivePet(f);
            prize = "a war dog";
        }
        Confetti(new Vec2(p.Pos.X, p.Pos.Y - 10), 25);
        Emit(SoundKind.Pickup, 0.6f, f.X);
        AddText($"{f.Shown} found {prize}!", new Vec2(f.X, Ground - f.Y - 125), 10, f.Color, life: 2.2f);
        Announce($"{f.Shown} opens the chest: {prize}!", f.Color);
        Say(f, SayWhen.Win, null, 0.5f);
    }
}
