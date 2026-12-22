namespace StickmanBattles.Core;

/// <summary>What a left click does in interact mode.</summary>
public enum HandTool { Grab, Smite, Heal, Food }

/// <summary>The cursor as a god hand: smite with lightning, heal with a touch, or drop a snack.</summary>
public sealed partial class Game
{
    public static string Describe(HandTool t) => t switch
    {
        HandTool.Grab => "Grab and throw (click empty space for a weapon crate)",
        HandTool.Smite => "Smite: lightning where you click",
        HandTool.Heal => "Heal: click a fighter to mend it",
        HandTool.Food => "Food: drop a snack that heals whoever eats it",
        _ => t.ToString(),
    };

    /// <summary>A bolt from the sky where you clicked (screen point inside the arena). It hurts anyone under it.</summary>
    public void Smite(Vec2 at)
    {
        var any = Fighters.FirstOrDefault();
        if (any == null) return;
        if (SmitePlane(at)) return;
        float x = Math.Clamp(at.X, 10, Width - 10);
        float floor = SupportAt(x, Math.Max(0, Ground - at.Y));
        Strikes.Add(new Strike { X = x, FloorY = floor, Timer = 0.35f, BoltTime = 0.3f, Damage = 22, Owner = any, God = true });
        Emit(SoundKind.Zap, 0.3f, x);
    }

    private void SmiteHit(Fighter o, Strike s)
    {
        float dmg = o.IsBoss ? s.Damage * 1.5f : s.Damage;
        o.Hp -= dmg;
        o.KX += (o.X >= s.X ? 1 : -1) * 160;
        if (o.Hp > 0) o.SetState(FState.Stunned, 0.6f);
        DamageText(dmg, new Vec2(o.X, Ground - o.Y - o.Height - 10));
        AddText("SMITTEN!", new Vec2(o.X, Ground - o.Y - o.Height - 30), 11, new Rgba(120, 170, 255), life: 1.2f);
        ImpactRing(new Vec2(o.X, Ground - o.Y - 40), true);
        if (o.Hp <= 0) KnockOutFighter(o, null);
    }

    /// <summary>A healing touch: mends a fighter by a good chunk.</summary>
    public void Bless(Fighter f)
    {
        if (!f.Alive) return;
        float heal = Math.Max(0, Math.Min(f.MaxHp - f.Hp, f.MaxHp * 0.4f));
        f.Hp += heal;
        f.BurnUntil = 0;
        AddText($"+{heal:0}", new Vec2(f.X, Ground - f.Y - f.Height - 25), 11, new Rgba(60, 190, 90), life: 1.2f);
        for (int i = 0; i < 16; i++)
        {
            float life = _rng.Range(0.6f, 1.1f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(f.X + _rng.Range(-14f, 14f), Ground - f.Y - _rng.Range(0f, f.Height)), Vel = new Vec2(0, _rng.Range(-70f, -25f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 2.6f), Color = new Rgba(120, 235, 140),
            });
        }
        Emit(SoundKind.Pickup, 0.4f, f.X);
    }

    /// <summary>Drops a snack from the top of the arena. Hurt fighters go and eat it.</summary>
    public void DropFood(float x)
    {
        if (Pickups.Count(p => p.Food) >= 4) return;
        var any = Armory.Weapons[0];
        Pickups.Add(new Pickup { Pos = new Vec2(Math.Clamp(x, 20, Width - 20), 0), Loadout = new Loadout(any, null), Food = true, Life = 30 });
    }

    private void EatFood(Fighter f, Pickup p)
    {
        float heal = Math.Max(0, Math.Min(f.MaxHp - f.Hp, 30));
        f.Hp += heal;
        f.Stamina = Fighter.MaxStamina;
        AddText(_rng.Next(3) switch { 0 => "nom!", 1 => "yum!", _ => "munch" }, new Vec2(f.X, Ground - f.Y - f.Height - 20), 9, f.Color);
        if (heal >= 1) AddText($"+{heal:0}", new Vec2(f.X, Ground - f.Y - f.Height - 35), 10, new Rgba(60, 190, 90));
        Emit(SoundKind.Pickup, 0.4f, f.X);
    }
}
