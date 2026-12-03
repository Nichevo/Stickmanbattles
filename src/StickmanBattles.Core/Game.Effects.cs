namespace StickmanBattles.Core;

public sealed partial class Game
{
    private void UpdateEffects(float dt)
    {
        foreach (var p in Particles)
        {
            p.Life -= dt;
            if (p.Gravity) p.Vel = new Vec2(p.Vel.X, p.Vel.Y + 400 * dt);
            p.Pos += p.Vel * dt;
            if (p.Pos.Y > Ground) { p.Pos = new Vec2(p.Pos.X, Ground); p.Vel = new Vec2(p.Vel.X * 0.5f, 0); }
        }
        Particles.RemoveAll(p => p.Life <= 0);
        if (Particles.Count > 900) Particles.RemoveRange(0, Particles.Count - 900);
        foreach (var r in Rings) r.Life -= dt;
        Rings.RemoveAll(r => r.Life <= 0);
        foreach (var t in Texts) { t.Life -= dt; t.Pos = new Vec2(t.Pos.X, t.Pos.Y - 18 * dt); }
        Texts.RemoveAll(t => t.Life <= 0);
        foreach (var s in Stuck) s.Life -= dt;
        Stuck.RemoveAll(s => s.Life <= 0);
    }

    public void AddText(string text, Vec2 pos, float size, Rgba color, float life = 0.9f)
    {
        float x = Math.Clamp(pos.X, 60, Math.Max(60, Width - 60));
        Texts.Add(new FloatingText { Text = text, Pos = new Vec2(x, Math.Max(4 + size, pos.Y)), Size = size, Color = color, Life = life, MaxLife = life });
    }

    private void DamageText(float dmg, Vec2 at)
    {
        if (!Settings.ShowDamageNumbers || dmg < 1) return;
        AddText(((int)MathF.Round(dmg)).ToString(), at + new Vec2(_rng.Range(-6f, 6f), 0), dmg > 20 ? 13 : 10, new Rgba(200, 30, 30));
    }

    private void Sparks(Vec2 at, Rgba color, int count, float speed = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            float life = _rng.Range(0.2f, 0.45f);
            Particles.Add(new Particle
            {
                Pos = at, Vel = Vec2.Polar(_rng.Range(0, MathF.Tau), _rng.Range(60f, 200f) * speed),
                Life = life, MaxLife = life, Size = _rng.Range(1.2f, 2.4f), Color = color, Gravity = true,
            });
        }
    }

    private void Dust(Fighter f) => Dust(f.X, Ground - f.FloorY, f.Size);

    private void Dust(float x, float screenY, float size = 1f)
    {
        for (int i = 0; i < 6; i++)
        {
            float life = _rng.Range(0.25f, 0.5f);
            Particles.Add(new Particle
            {
                Pos = new Vec2(x, screenY - 1), Vel = new Vec2(_rng.Range(-60f, 60f) * size, _rng.Range(-40f, -10f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 3f) * size, Color = new Rgba(140, 130, 120, 160),
            });
        }
    }

    private void ChargeSpark(Fighter f)
    {
        var at = new Vec2(f.X - f.Facing * 10 * f.Size + _rng.Range(-12f, 12f), Ground - f.Y - 70 * f.Size + _rng.Range(-12f, 12f));
        Particles.Add(new Particle
        {
            Pos = at, Vel = new Vec2(0, -30), Life = 0.3f, MaxLife = 0.3f, Size = _rng.Range(1.2f, 2.2f),
            Color = f.Weapon.Shape == WeaponShape.LightningStaff ? new Rgba(150, 200, 255, 230) : new Rgba(255, 200, 40, 220),
        });
    }

    /// <summary>A lick of flame on a burning fighter.</summary>
    private void Flame(Fighter f)
    {
        var at = new Vec2(f.X + _rng.Range(-8f, 8f) * f.Size, Ground - f.Y - _rng.Range(10f, 70f) * f.Size);
        FlameAt(at, 1);
    }

    private void FlameAt(Vec2 at, int count)
    {
        MaybeIgniteAt(at, 0.004f * count);
        for (int i = 0; i < count; i++)
        {
            float life = _rng.Range(0.25f, 0.5f);
            Particles.Add(new Particle
            {
                Pos = at + new Vec2(_rng.Range(-3f, 3f), _rng.Range(-3f, 3f)), Vel = new Vec2(_rng.Range(-15f, 15f), _rng.Range(-70f, -35f)),
                Life = life, MaxLife = life, Size = _rng.Range(2f, 3.5f),
                Color = _rng.Next(3) switch { 0 => new Rgba(255, 210, 60, 230), 1 => new Rgba(250, 130, 20, 220), _ => new Rgba(220, 60, 20, 200) },
            });
        }
    }

    private void Explosion(Vec2 at)
    {
        MaybeIgniteAt(at, 0.35f);
        for (int i = 0; i < 30; i++)
        {
            float life = _rng.Range(0.3f, 0.7f);
            Particles.Add(new Particle
            {
                Pos = at, Vel = Vec2.Polar(_rng.Range(MathF.PI, MathF.Tau), _rng.Range(40f, 260f)),
                Life = life, MaxLife = life, Size = _rng.Range(2.5f, 5f),
                Color = _rng.Next(3) switch { 0 => new Rgba(255, 220, 90, 240), 1 => new Rgba(250, 120, 20, 230), _ => new Rgba(90, 85, 80, 200) },
                Gravity = _rng.Next(2) == 0,
            });
        }
        Emit(SoundKind.Explosion, 0.9f, at.X);
    }

    private void Confetti(Vec2 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float life = _rng.Range(0.8f, 1.6f);
            Particles.Add(new Particle
            {
                Pos = at, Vel = Vec2.Polar(_rng.Range(MathF.PI * 1.1f, MathF.PI * 1.9f), _rng.Range(80f, 260f)),
                Life = life, MaxLife = life, Size = _rng.Range(1.5f, 2.6f),
                Color = Roster[_rng.Next(Roster.Length)].Color, Gravity = true,
            });
        }
    }
}
