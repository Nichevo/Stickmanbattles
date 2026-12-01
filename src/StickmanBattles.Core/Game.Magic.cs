namespace StickmanBattles.Core;

/// <summary>Schools of magic: healers patch up their friends, necromancers raise the fallen as skeletons.</summary>
public sealed partial class Game
{
    public const float SkeletonLife = 15f;

    /// <summary>A healer's turn to cast: mend a hurt ally (or itself), otherwise throw a bolt of light.</summary>
    private bool CastHeal(Fighter f)
    {
        var ally = Fighters.Where(o => o != f && o.Alive && o.Targetable && !Enemies(f, o) && !o.IsBoss
                && o.Hp < o.MaxHp * 0.8f && Math.Abs(o.X - f.X) < 380)
            .OrderBy(o => o.Hp / o.MaxHp).FirstOrDefault();
        if (ally == null && f.Hp < f.MaxHp * 0.55f && _rng.NextDouble() < 0.6) ally = f;
        if (ally == null) return false;
        float amount = f.Attack == AttackKind.Heavy ? 24 : 15;
        ally.Hp = Math.Min(ally.MaxHp, ally.Hp + amount);
        ally.BurnUntil = 0;
        f.Loaded = false;
        f.ReloadLeft = f.Weapon.ReloadTime;
        var at = new Vec2(ally.X, Ground - ally.Y - ally.Height * 0.6f);
        for (int i = 0; i < 14; i++)
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(_rng.Range(-14f, 14f), _rng.Range(-20f, 20f)), Vel = new Vec2(0, _rng.Range(-60f, -25f)),
                Life = 0.8f, MaxLife = 0.8f, Size = _rng.Range(1.5f, 3f), Color = new Rgba(120, 230, 120, 230),
            });
        AddText($"+{amount:0}", at + new Vec2(0, -30), 9, new Rgba(40, 170, 60));
        Emit(SoundKind.Bell, 0.15f, ally.X);
        if (ally != f) { f.Reward(0.3); Say(ally, SayWhen.Greet, f, 0.1f); }
        return true;
    }

    /// <summary>A necromancer's heavy cast raises a skeleton from the ground to fight for it.</summary>
    private bool CastRaise(Fighter f)
    {
        if (f.Attack != AttackKind.Heavy || Animals.Any(a => a.Kind == AnimalKind.Skeleton && a.Owner == f)) return false;
        // Skeletons are for keeping close enemies busy.
        if (!Fighters.Any(o => o.Targetable && Enemies(f, o) && Math.Abs(o.X - f.X) < 220)) return false;
        f.Loaded = false;
        f.ReloadLeft = f.Weapon.ReloadTime * 2.5f;
        RaiseSkeleton(f, f.X + f.Facing * 40, f.FloorY);
        return true;
    }

    private void RaiseSkeleton(Fighter owner, float x, float floorY)
    {
        if (!Settings.Magic) return;
        x = Math.Clamp(x, 20, Width - 20);
        var s = new Animal
        {
            Kind = AnimalKind.Skeleton, Owner = owner, X = x, Y = floorY, FloorY = floorY, Facing = owner.Facing,
            Color = new Rgba(235, 230, 215), Hp = 20, Life = SkeletonLife,
        };
        s.Set(AnimalState.Hurt, 0.6f); // clawing its way out of the ground
        Animals.Add(s);
        for (int i = 0; i < 12; i++)
            Particles.Add(new Particle
            {
                Pos = new Vec2(x + _rng.Range(-12f, 12f), Ground - floorY - 2), Vel = new Vec2(_rng.Range(-30f, 30f), _rng.Range(-90f, -30f)),
                Life = 0.7f, MaxLife = 0.7f, Size = _rng.Range(1.5f, 3f), Color = new Rgba(140, 70, 190, 220), Gravity = true,
            });
        AddText("RISE!", new Vec2(x, Ground - floorY - 50), 10, new Rgba(140, 70, 190));
        Emit(SoundKind.Zap, 0.2f, x);
    }

    /// <summary>A fighter fell near an enemy necromancer: it may come back as a skeleton for a while.</summary>
    private void MaybeRaiseFallen(Fighter loser)
    {
        if (!Settings.Magic || loser.IsBoss) return;
        var necro = Fighters.FirstOrDefault(n => n.Alive && n.Weapon.Special == WeaponSpecial.Necro && Enemies(n, loser) && Math.Abs(n.X - loser.X) < 400);
        if (necro == null || _rng.NextDouble() > 0.6 || Animals.Count(a => a.Kind == AnimalKind.Skeleton && a.Owner == necro) >= 2) return;
        RaiseSkeleton(necro, loser.X, loser.FloorY);
        Announce($"{necro.Shown} raises {loser.Shown}'s bones to fight!", necro.Color, important: false);
    }

    private void Crumble(Animal a)
    {
        a.Gone = true;
        for (int i = 0; i < 10; i++)
            Particles.Add(new Particle
            {
                Pos = new Vec2(a.X + _rng.Range(-8f, 8f), Ground - a.Y - _rng.Range(4f, 30f)), Vel = new Vec2(_rng.Range(-70f, 70f), _rng.Range(-120f, -30f)),
                Life = 0.8f, MaxLife = 0.8f, Size = _rng.Range(1.2f, 2.4f), Color = new Rgba(235, 230, 215, 240), Gravity = true,
            });
        Emit(SoundKind.Block, 0.2f, a.X);
    }
}
