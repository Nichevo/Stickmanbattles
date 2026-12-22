namespace StickmanBattles.Core;

/// <summary>
/// Horses. Some fighters ride in; a rider moves faster and hits harder at a gallop, and two riders with
/// polearms joust. A hard hit can knock a rider off: the horse stands about for a bit, and anyone nearby
/// without a horse can hop on.
/// </summary>
public sealed partial class Game
{
    private static readonly Rgba[] HorseColors =
    {
        new(120, 75, 40), new(60, 40, 30), new(225, 220, 210), new(150, 150, 155), new(170, 110, 60), new(35, 35, 38),
    };

    private void MaybeBringHorse(Fighter f)
    {
        if (!Settings.Mounts || f.IsBoss || f.Horse != null || _rng.NextDouble() > 0.15) return;
        f.SwiftHorse = false;
        f.Horse = HorseColors[_rng.Next(HorseColors.Length)];
    }

    /// <summary>Puts a fighter on a horse (from the panel, or a test).</summary>
    public void GiveHorse(Fighter f)
    {
        if (f.IsBoss || f.Horse != null || !f.Alive) return;
        f.SwiftHorse = false;
        f.Horse = HorseColors[_rng.Next(HorseColors.Length)];
        AddText($"{f.Shown} saddles up!", new Vec2(f.X, Ground - f.Y - f.Height - 30), 9, f.Color, life: 1.6f);
    }

    /// <summary>The rider comes off. With bolt the horse gallops away; otherwise it waits around to be ridden.</summary>
    private void Dismount(Fighter f, bool bolt)
    {
        if (f.Horse is not { } col) return;
        f.Horse = null;
        if (f.Jeep)
        {
            f.Jeep = false;
            var j = new Animal { Kind = AnimalKind.Jeep, X = f.X, Y = f.FloorY, FloorY = f.FloorY, Facing = f.Facing, Color = col, Life = 10, VX = f.WalkVX + f.KX * 0.5f };
            j.Set(AnimalState.Idle);
            Animals.Add(j);
            AddText(bolt ? "bailed out!" : "knocked out of the jeep!", new Vec2(f.X, Ground - f.Y - f.Height - 10), 10, new Rgba(110, 125, 70), life: 1.2f);
            return;
        }
        var h = new Animal
        {
            Kind = AnimalKind.Horse, X = f.X, Y = f.FloorY, FloorY = f.FloorY, Facing = f.Facing, Color = col,
            Life = bolt ? 0 : _rng.Range(6f, 10f),
        };
        if (bolt) h.Set(AnimalState.Flee); else h.Set(AnimalState.Idle);
        h.Facing = bolt ? (f.X < Width / 2 ? -1 : 1) : f.Facing;
        Animals.Add(h);
        if (!bolt)
        {
            AddText("unhorsed!", new Vec2(f.X, Ground - f.Y - f.Height - 10), 10, new Rgba(150, 100, 50), life: 1.2f);
            Dust(f.X, Ground - f.FloorY, 1);
        }
    }

    /// <summary>Extra damage for hitting from a galloping horse. Lances (polearms) against another rider: a joust!</summary>
    private float ChargeBonus(Fighter att, Fighter def, Vec2 at)
    {
        if (att.Horse == null || Math.Abs(att.WalkVX + att.KX) < 40 || att.Weapon.Ranged) return 1f;
        if (att.Weapon.Polearm && def.Horse != null)
        {
            AddText("JOUST!", at + new Vec2(0, -46), 12, att.Color, life: 1.1f);
            return 1.4f;
        }
        if (att.Weapon.Polearm) { AddText("charge!", at + new Vec2(0, -44), 9, att.Color); return 1.25f; }
        return 1.12f;
    }

    public const float GallopMul = 2.4f;

    /// <summary>
    /// A melee rider doesn't trot up and trade blows: it wheels away to get room, then gallops flat out at
    /// the enemy and strikes as it thunders past, then turns for another pass. Returns true while it's riding.
    /// </summary>
    private bool ChargeStep(Fighter f, Fighter t)
    {
        if (f.Horse == null || f.Weapon.Ranged || f.IsBoss || Math.Abs(t.Y - f.Y) > 30 * f.Size || f.PendingBlock > 0)
        { f.ChargeMode = 0; return false; }
        float dx = t.X - f.X, d = Math.Abs(dx);
        int toward = dx >= 0 ? 1 : -1;
        bool nearWall = f.X < 70 || f.X > Width - 70;
        switch (f.ChargeMode)
        {
            case 0:
                if (d < 150 && !nearWall) { f.ChargeMode = 2; f.ChargeDir = -toward; }       // too close: ride off to make room
                else { f.ChargeMode = 1; f.ChargeDir = toward; StartCharge(f); }
                break;
            case 2:
                if (d > 230 || nearWall && Math.Sign(f.X - Width / 2f) == f.ChargeDir) { f.ChargeMode = 1; f.ChargeDir = toward; StartCharge(f); }
                break;
            case 1:
                // passed them (or hit the edge): turn and go again
                if ((toward != f.ChargeDir && d > 70) || (f.ChargeDir < 0 ? f.X < 30 : f.X > Width - 30))
                {
                    f.ChargeMode = d < 230 ? 2 : 1; f.ChargeDir = f.ChargeMode == 2 ? -toward : toward;
                    if (f.ChargeMode == 1) StartCharge(f);
                }
                break;
        }
        f.Facing = f.ChargeDir;
        float speed = f.ChargeMode == 1 ? GallopMul : 1.6f;
        f.WalkVX = f.ChargeDir * f.WalkSpeed * speed;
        if (f.ChargeMode == 1 && _rng.NextDouble() < 0.25) Dust(f.X - f.ChargeDir * 18 * f.Size, Ground - f.FloorY, 0.6f);
        // strike as we come into reach (keep the horse's momentum through the swing)
        if (f.ChargeMode == 1 && !f.ChargeStruck && toward == f.ChargeDir && d <= f.Reach * 1.15f && f.State == FState.Idle)
        {
            f.ChargeStruck = true;
            StartAttack(f, f.Weapon.Polearm || _rng.NextDouble() < 0.5 ? AttackKind.Quick : AttackKind.Normal, 0.6f);
            f.KX = f.WalkVX;
        }
        return true;
    }

    private void StartCharge(Fighter f)
    {
        f.ChargeStruck = false;
        if (_rng.NextDouble() < 0.35) AddText("CHARGE!", new Vec2(f.X, Ground - f.Y - f.Height - 24), 10, f.Color, life: 1.0f);
        if (_rng.NextDouble() < 0.3) Emit(SoundKind.Jump, 0.3f, f.X);
    }

    private void UpdateHorse(Animal h, float dt)
    {
        h.Phase += dt * (h.State == AnimalState.Flee ? 14 : 3);
        if (h.Y > 0) h.Y = Math.Max(SupportAt(h.X, h.Y), h.Y - 300 * dt);
        if (h.State == AnimalState.Flee)
        {
            h.X += h.Facing * 230 * dt;
            return;
        }
        h.Life -= dt;
        if (h.Life <= 0 || !Settings.Mounts) { h.Set(AnimalState.Flee); h.Facing = h.X < Width / 2 ? -1 : 1; return; }
        // A loose horse: anyone close by without a horse (and not in the middle of something) climbs on.
        if (h.StateTime < 1) return;
        foreach (var f in Fighters)
        {
            if (!f.Alive || f.IsBoss || f.Horse != null || f.Airborne || f.State != FState.Idle) continue;
            if (Math.Abs(f.X - h.X) > 30 || Math.Abs(f.FloorY - h.Y) > 8) continue;
            f.Horse = h.Color;
            h.Gone = true;
            AddText($"{f.Shown} hops on!", new Vec2(f.X, Ground - f.Y - f.Height - 20), 9, f.Color, life: 1.3f);
            return;
        }
    }
}
