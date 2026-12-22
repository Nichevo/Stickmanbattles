namespace StickmanBattles.Core;

/// <summary>Things the player can do to the fighters, and how fighters react to the mouse and keyboard.</summary>
public sealed partial class Game
{
    private float _typingHeat;
    private float _typingCooldown;

    /// <summary>The fighter under a point (screen coordinates inside the arena), if any.</summary>
    public Fighter? FighterAt(Vec2 p)
    {
        Fighter? best = null;
        float bestD = float.MaxValue;
        foreach (var f in Fighters)
        {
            if (f.State is FState.Dead or FState.Entering or FState.Waiting) continue;
            float top = Ground - f.Y - f.Height - 15, bottom = Ground - f.Y + 4;
            if (p.Y < top || p.Y > bottom) continue;
            float d = Math.Abs(p.X - f.X);
            if (d < 24 * f.Size && d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    /// <summary>Dragons, tanks and kraken arms are too big to pick up, and you can't reach a burrowed mole.</summary>
    public static bool CanGrab(Fighter f) => f.State is not (FState.Dead or FState.Entering or FState.Waiting) && !f.Burrowed
        && !(f.IsBoss && f.BossKind is BossKind.Dragon or BossKind.Tank or BossKind.Tentacle);

    /// <summary>Picks a fighter up. False if it can't be.</summary>
    public bool Grab(Fighter f)
    {
        if (!CanGrab(f)) return false;
        foreach (var t in Fighters) if (t.Grabbed == f) t.Grabbed = null;   // snatched from the kraken
        f.ClimbTop = -1; f.Climbing = false; f.Perch = null;
        f.FlushDecisions(Learning);
        f.SetState(FState.Grabbed);
        f.PendingBlock = 0; f.Combo = 0; f.KX = 0; f.HopY = 0;
        f.Airborne = false; f.VY = 0; f.JumpVX = 0;
        AddText(_rng.Next(4) switch { 0 => "hey!", 1 => "put me down!", 2 => "not again...", _ => "whoa!" },
            new Vec2(f.X, Ground - f.Y - f.Height - 25), 9, f.Color);
        Emit(SoundKind.Jump, 0.3f, f.X);
        return true;
    }

    /// <summary>Moves a grabbed fighter so it hangs from the mouse by its head.</summary>
    public void Drag(Fighter f, Vec2 mouse)
    {
        if (f.State != FState.Grabbed) return;
        f.X = Math.Clamp(mouse.X, 12, Width - 12);
        f.Y = Math.Clamp(Ground - mouse.Y - f.Height, 0, Math.Max(0, Ground - f.Height - 8));
        f.FloorY = SupportAt(f.X, f.Y);
    }

    /// <summary>Lets go of a grabbed fighter with the mouse's velocity (screen units per second).</summary>
    public void Throw(Fighter f, Vec2 velocity)
    {
        if (f.State != FState.Grabbed) return;
        f.ThrowVX = Math.Clamp(velocity.X, -1500, 1500);
        f.ThrowVY = Math.Clamp(-velocity.Y, -1500, 1500);
        f.FloorY = SupportAt(f.X, f.Y);
        if (f.Y - f.FloorY < 3 && Math.Abs(f.ThrowVY) < 60 && Math.Abs(f.ThrowVX) < 150)
        {
            f.Y = f.FloorY;
            EnterIdle(f);
            return;
        }
        f.SetState(FState.Thrown);
        f.Airborne = true;
        f.VY = f.ThrowVY;
        f.JumpVX = f.ThrowVX;
        f.FallStartY = f.Y;
        if (Math.Abs(f.ThrowVX) + Math.Abs(f.ThrowVY) > 600) Emit(SoundKind.Throw, 0.5f, f.X);
    }

    /// <summary>The player cheers a fighter on: hits 30% harder and moves faster for a while.</summary>
    public void Cheer(Fighter f)
    {
        if (!f.Alive) return;
        f.InspiredUntil = Time + 8;
        AddText(_rng.Next(3) switch { 0 => $"Go {f.Shown}!", 1 => "You got this!", _ => $"{f.Shown}! {f.Shown}!" },
            new Vec2(f.X, Ground - f.Y - f.Height - 40), 11, new Rgba(230, 160, 0), life: 1.4f);
        Emit(SoundKind.Cheer, 0.5f, f.X);
        Glitter(f, 12);
    }

    private void Glitter(Fighter f, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float life = _rng.Range(0.5f, 1f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(f.X + _rng.Range(-14f, 14f), Ground - f.Y - _rng.Range(0f, f.Height)), Vel = new Vec2(0, _rng.Range(-60f, -20f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 2.8f), Color = new Rgba(255, 200, 40),
            });
        }
    }

    /// <summary>Drops a crate with a random weapon (and maybe shield) from the top of the arena.</summary>
    public void DropWeapon(float x)
    {
        Pickups.Add(new Pickup { Pos = new Vec2(Math.Clamp(x, 20, Width - 20), 0), Loadout = Armory.RandomLoadout(_rng, null, Settings.SciFi, Settings.Enchanted, Settings.Eras) });
    }

    private void UpdatePickups(float dt)
    {
        foreach (var p in Pickups)
        {
            p.Life -= dt;
            float rest = FloorScreenY(p.Pos.X, p.Pos.Y + 7) - 7;
            if (p.Dropped && p.Life < 13.5f) p.Dropped = false;
            if (p.Pos.Y < rest - 0.5f)
            {
                p.VY = p.Chest ? Math.Min(p.VY + 200 * dt, 70) : p.VY + 700 * dt; // chests come down on a parachute
                float prevY = p.Pos.Y;
                float ny = p.Pos.Y + p.VY * dt;
                float landing = FloorScreenY(p.Pos.X, prevY + 7) - 7;
                if (ny >= landing) { ny = landing; Emit(SoundKind.Land, 0.3f, p.Pos.X); p.VY = 0; }
                p.Pos = new Vec2(p.Pos.X, ny);
                continue;
            }
            p.Pos = new Vec2(p.Pos.X, rest);
            float height = Ground - rest - 7;
            foreach (var f in Fighters)
            {
                if (!f.Targetable || f.IsBoss || Math.Abs(f.X - p.Pos.X) > 14 || Math.Abs(f.Y - height) > 20) continue;
                if (f.State is FState.Windup or FState.Strike or FState.Leap) continue;
                if (p.Owner != null && f != p.Owner && Time < p.OwnerOnlyUntil && f.Weapon.Shape != WeaponShape.Fists) continue;
                p.Taken = true;
                if (p.Chest) { OpenChest(f, p); break; }
                if (p.Food) { EatFood(f, p); break; }
                // a weapon without a shield doesn't make you drop the shield you have (unless it takes both hands)
                if (p.Loadout.Shield != null) f.ShieldWear = 0;
                f.Loadout = p.Loadout.Shield != null || p.Loadout.Weapon.TwoHanded ? p.Loadout : p.Loadout with { Shield = f.Shield };
                f.Loaded = true;
                if (p.Owner == f) { f.DroppedWeapon = null; Say(f, "Mine!", 0.5f); }
                AddText($"{f.Shown} grabs the {p.Loadout.Describe}!", new Vec2(f.X, Ground - f.Y - 125), 10, f.Color, life: 1.8f);
                Sparks(new Vec2(p.Pos.X, p.Pos.Y - 3), new Rgba(255, 220, 90), 10);
                Emit(SoundKind.Pickup, 0.5f, f.X);
                break;
            }
        }
        Pickups.RemoveAll(p => p.Taken || p.Life <= 0);
    }

    /// <summary>The mouse moved inside the arena. Fighters flinch away from a fast cursor; birds and rabbits scatter.</summary>
    public void MouseMoved(Vec2 p, float speed)
    {
        if (!Settings.ReactToMouse) return;
        if (speed > 150) ScareAnimals(p.X, 60, p.Y);
        if (speed < 500) return;
        foreach (var f in Fighters)
        {
            if (!f.Free || f.Airborne || f.FlinchCooldown > 0 || f.IsBoss) continue;
            float top = Ground - f.Y - f.Height - 20, bottom = Ground - f.Y;
            if (p.Y < top || p.Y > bottom || Math.Abs(p.X - f.X) > 45 * f.Size) continue;
            // Hop away from the swooping cursor.
            int away = p.X < f.X ? 1 : -1;
            f.FlushDecisions(Learning);
            f.SetState(FState.Dodge, 0.22f);
            f.Rolling = false; f.Ducking = false; f.PendingBlock = 0;
            f.KX = away * 300;
            f.FlinchCooldown = 3;
            AddText(_rng.Next(3) switch { 0 => "!", 1 => "eek!", _ => "watch it!" }, new Vec2(f.X, Ground - f.Y - f.Height - 20), 9, f.Color);
        }
    }

    /// <summary>The player has been typing (keys pressed since the last call). Lots of typing fires the fighters up.</summary>
    public void Typing(int keys)
    {
        if (!Settings.ReactToTyping || keys <= 0) return;
        _typingHeat += keys;
    }

    private void UpdateTyping(float dt)
    {
        _typingHeat = Math.Max(0, _typingHeat - dt * 3);
        _typingCooldown -= dt;
        if (_typingHeat < 30 || _typingCooldown > 0) return;
        var pool = Fighters.Where(f => f.Alive && f.State != FState.Waiting && !f.IsBoss).ToList();
        if (pool.Count == 0) return;
        var f = pool[_rng.Next(pool.Count)];
        f.InspiredUntil = Time + 4;
        string[] lines = { "Clack clack!", "The drums of war!", "Type faster!", "I can hear the keyboard!", "Fight to the rhythm!", "Is that a battle hymn?" };
        AddText(lines[_rng.Next(lines.Length)], new Vec2(f.X, Ground - f.Y - f.Height - 30), 10, f.Color, life: 1.6f);
        Glitter(f, 6);
        _typingHeat = 0;
        _typingCooldown = 15;
    }
}
