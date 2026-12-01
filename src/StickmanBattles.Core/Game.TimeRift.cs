namespace StickmanBattles.Core;

/// <summary>
/// The time rift: a portal tears open and two eras pour through for a round. Half the fighters are re-armed
/// from one era and half from the other: knights against WW1 soldiers, cavemen against robots...
/// </summary>
public sealed partial class Game
{
    /// <summary>The era a time rift has pulled in ("ancient", "medieval", "ww1", "ww2", "modern", "future"), or null.</summary>
    public string? TimeRiftEra { get; private set; }
    public string? TimeRiftEra2 { get; private set; }
    public float TimeRiftLeft { get; private set; }
    public Vec2 RiftAt { get; private set; }

    public static readonly Dictionary<string, (string Name, string[] Weapons)> Eras = new()
    {
        ["caveman"] = ("Stone Age", new[] { "Mace", "Sling", "Spear" }),
        ["ancient"] = ("Ancient Greece", new[] { "Spear", "Javelins", "Sword" }),
        ["medieval"] = ("Knights", new[] { "Longsword", "Crossbow", "Mace", "Halberd" }),
        ["ww1"] = ("WW1", new[] { "Bolt-action rifle", "Trench club", "Stick grenades" }),
        ["ww2"] = ("WW2", new[] { "Drum SMG", "Bazooka", "Flamethrower" }),
        ["modern"] = ("Today", new[] { "Modern rifle", "Baton", "Service pistol" }),
        ["future"] = ("The Future", new[] { "Plasma blade", "Laser rifle", "Laser pistol" }),
    };

    private static readonly (string, string)[] RiftPairs =
    {
        ("medieval", "ww1"), ("caveman", "future"), ("ancient", "ww2"), ("medieval", "future"), ("caveman", "modern"), ("ancient", "medieval"),
    };

    public bool OpenTimeRift()
    {
        if (TimeRiftLeft > 0 || Tournament != null || Boss != null) return false;
        var pairs = RiftPairs.Where(p => (Settings.Eras || (p.Item1 is not ("ww1" or "ww2" or "modern") && p.Item2 is not ("ww1" or "ww2" or "modern")))
                                      && (Settings.SciFi || (p.Item1 != "future" && p.Item2 != "future"))).ToList();
        if (pairs.Count == 0) return false;
        var (a, b) = pairs[_rng.Next(pairs.Count)];
        TimeRiftEra = a; TimeRiftEra2 = b;
        TimeRiftLeft = 60;
        RiftAt = new Vec2(Width / 2, Ground - Math.Min(Height - 60, 180));
        int i = 0;
        foreach (var f in Fighters.Where(f => !f.IsBoss && f.Legend == null).OrderBy(f => f.X))
        {
            var era = Eras[i++ % 2 == 0 ? a : b];
            var w = Armory.Weapons.FirstOrDefault(x => x.Name == era.Weapons[_rng.Next(era.Weapons.Length)]);
            if (w == null) continue;
            var shield = !w.TwoHanded && !w.Ranged && _rng.NextDouble() < 0.4 ? Armory.Shields[_rng.Next(Armory.Shields.Count)] : null;
            if (shield?.Shape == ShieldShape.Riot && i % 2 == 1 && a != "modern") shield = null;
            f.Loadout = new Loadout(w, shield);
            f.Loaded = true;
            Sparks(new Vec2(f.X, Ground - f.Y - 45), new Rgba(170, 120, 255), 10);
        }
        AddText("TIME RIFT!", RiftAt + new Vec2(0, -50), 18, new Rgba(140, 80, 230), life: 2.6f);
        AddText($"{Eras[a].Name}  vs  {Eras[b].Name}", RiftAt + new Vec2(0, -28), 12, new Rgba(140, 80, 230), life: 2.6f);
        Announce($"A rift in time! {Eras[a].Name} meets {Eras[b].Name} for one round.", new Rgba(140, 80, 230));
        Emit(SoundKind.Zap, 0.9f, Width / 2);
        return true;
    }

    private void UpdateTimeRift(float dt)
    {
        if (TimeRiftLeft <= 0) return;
        TimeRiftLeft -= dt;
        if (_rng.NextDouble() < dt * 25)
        {
            float life = _rng.Range(0.5f, 1f);
            Particles.Add(new Particle
            {
                Pos = RiftAt + Vec2.Polar(_rng.Range(0, MathF.Tau), _rng.Range(30f, 46f)), Vel = Vec2.Polar(_rng.Range(0, MathF.Tau), 30),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 3f), Color = new Rgba(200, 160, 255, 220),
            });
        }
        if (TimeRiftLeft <= 0)
        {
            Announce("The rift closes. Back to the present!", new Rgba(140, 80, 230));
            TimeRiftEra = TimeRiftEra2 = null;
        }
    }
}
