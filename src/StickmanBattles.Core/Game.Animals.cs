namespace StickmanBattles.Core;

public sealed partial class Game
{
    public readonly List<Animal> Animals = new();
    private float _critterTimer = 6;

    public const float DogSpeed = 155f;
    public const float PetChance = 0.25f;

    private static readonly Rgba[] DogColors =
    {
        new(120, 80, 40), new(110, 110, 115), new(40, 40, 40), new(190, 150, 90), new(235, 230, 220),
    };

    // ------------------------------------------------------------------ pets

    private void MaybeBringPet(Fighter f)
    {
        if (!Settings.Companions || f.IsBoss || f.Pet != null || _rng.NextDouble() > PetChance) return;
        GivePet(f);
    }

    /// <summary>Gives a fighter a war dog that fights at its side.</summary>
    public void GivePet(Fighter f)
    {
        if (f.Pet != null || !f.Alive || f.IsBoss) return;
        var dog = new Animal
        {
            Kind = AnimalKind.Dog, Owner = f, X = f.X - f.Facing * 28, Facing = f.Facing, Y = f.FloorY, FloorY = f.FloorY,
            Color = DogColors[_rng.Next(DogColors.Length)], Hp = 30,
        };
        dog.Set(AnimalState.Run);
        Animals.Add(dog);
        f.Pet = dog;
        if (f.State != FState.Entering)
            AddText($"{f.Shown} whistles for a war dog!", new Vec2(f.X, Ground - f.Y - f.Height - 30), 9, f.Color, life: 1.6f);
    }

    private void RemovePet(Fighter f)
    {
        if (f.Pet == null) return;
        Animals.Remove(f.Pet);
        f.Pet = null;
    }

    /// <summary>The owner is down: the dog whimpers and runs off.</summary>
    private void PetOwnerDown(Fighter f)
    {
        var dog = f.Pet;
        if (dog == null) return;
        f.Pet = null;
        Flee(dog, dog.X < Width / 2 ? -1 : 1);
    }

    private void Flee(Animal a, int dir)
    {
        if (a.State is AnimalState.Flee or AnimalState.Fly) return;
        a.Owner = null;
        a.Facing = dir;
        if (a.Kind == AnimalKind.Bird)
        {
            a.Set(AnimalState.Fly);
            a.VX = dir * _rng.Range(160f, 230f);
            a.VY = _rng.Range(140f, 220f);
            a.Airborne = true;
            a.TargetX = dir < 0 ? -80 : Width + 80;
            a.TargetY = Height + 60; // up and away
            return;
        }
        a.Set(AnimalState.Flee);
    }

    // ------------------------------------------------------------------ update

    private void UpdateAnimals(float dt)
    {
        if (Settings.Critters && Tournament == null)
        {
            _critterTimer -= dt;
            if (_critterTimer <= 0)
            {
                _critterTimer = _rng.Range(10f, 28f);
                if (Animals.Count(a => a.Kind != AnimalKind.Dog) < 3) SpawnCritter();
            }
        }

        foreach (var a in Animals.ToArray())
        {
            a.StateTime += dt;
            a.Cooldown -= dt;
            if (a.Kind != AnimalKind.Dog)
            {
                a.Life -= dt;
                if (!Settings.Critters || a.Life <= 0) Flee(a, a.X < Width / 2 ? -1 : 1);
            }
            else if (!Settings.Companions && a.Owner != null)
            {
                a.Owner.Pet = null;
                Flee(a, a.X < Width / 2 ? -1 : 1);
            }

            switch (a.Kind)
            {
                case AnimalKind.Dog: UpdateDog(a, dt); break;
                case AnimalKind.Rabbit: UpdateRabbit(a, dt); break;
                case AnimalKind.Bird: UpdateBird(a, dt); break;
            }
            if (a.X < -100 || a.X > Width + 100 || a.Y > Height + 100) a.Gone = true;
        }
        Animals.RemoveAll(a => a.Gone);
    }

    /// <summary>Ground movement with gravity and ledges, the same rules fighters follow.</summary>
    private void MoveOnGround(Animal a, float dt, bool clamp)
    {
        a.X += (a.VX + (a.Airborne ? a.JumpVX : 0)) * dt;
        if (clamp) a.X = Math.Clamp(a.X, 8, Width - 8);
        if (a.Airborne)
        {
            float before = a.Y;
            a.VY -= Fighter.Gravity * dt;
            a.Y += a.VY * dt;
            float support = SupportAt(a.X, Math.Max(before, a.Y));
            if (a.VY <= 0 && a.Y <= support) { a.Y = a.FloorY = support; a.Airborne = false; a.VY = 0; a.JumpVX = 0; }
            return;
        }
        float floor = SupportAt(a.X, a.FloorY);
        if (floor < a.FloorY - 1) { a.Airborne = true; a.VY = 0; return; }
        a.FloorY = floor;
        a.Y = floor;
    }

    private void UpdateDog(Animal a, float dt)
    {
        var owner = a.Owner;
        if (a.State == AnimalState.Flee || owner == null || !owner.Alive)
        {
            if (a.State != AnimalState.Flee) Flee(a, a.X < Width / 2 ? -1 : 1);
            a.VX = a.Facing * DogSpeed * 1.2f;
            a.Phase += dt * 14;
            MoveOnGround(a, dt, clamp: false);
            return;
        }

        a.VX = 0;
        if (owner.State == FState.Waiting || owner.State == FState.Grabbed) { MoveOnGround(a, dt, clamp: true); return; }
        bool entering = owner.State == FState.Entering;

        switch (a.State)
        {
            case AnimalState.Hurt:
                if (a.StateTime >= a.StateDur) a.Set(AnimalState.Idle);
                break;
            case AnimalState.Bite:
            {
                // A lunge: leap forward, bite once at the peak.
                var t = a.Owner?.Target;
                a.VX = a.Facing * 190;
                if (!a.BitThisLunge && a.StateTime >= 0.12f && t != null) { a.BitThisLunge = true; TryBite(a, t); }
                if (a.StateTime >= a.StateDur) a.Set(AnimalState.Idle);
                break;
            }
            default:
            {
                Fighter? target = entering ? null : PickDogTarget(a, owner);
                if (target != null)
                {
                    float dx = target.X - a.X;
                    a.Facing = dx >= 0 ? 1 : -1;
                    bool sameLevel = Math.Abs(target.Y - a.Y) < 30;
                    if (!sameLevel && !a.Airborne && Math.Abs(target.FloorY - a.FloorY) > 5 && Math.Abs(dx) < 110)
                        DogJump(a, target.X - a.Facing * 22, target.FloorY);
                    else if (Math.Abs(dx) > 26 * target.Size) { a.VX = a.Facing * DogSpeed; a.State = AnimalState.Run; }
                    else if (a.Cooldown <= 0 && sameLevel)
                    {
                        a.Set(AnimalState.Bite, 0.32f);
                        a.BitThisLunge = false;
                        a.Cooldown = _rng.Range(1.1f, 1.7f);
                        if (!a.Airborne) { a.Airborne = true; a.VY = 170; }
                    }
                    else { a.VX = -a.Facing * 40; a.State = AnimalState.Idle; } // circle back a little
                }
                else
                {
                    // Heel: trot along just behind the owner.
                    float want = owner.X - owner.Facing * 30;
                    if (!a.Airborne && Math.Abs(owner.FloorY - a.FloorY) > 5 && !owner.Airborne && Math.Abs(owner.X - a.X) < 110)
                        DogJump(a, want, owner.FloorY);
                    else if (Math.Abs(want - a.X) > 14)
                    {
                        a.Facing = want > a.X ? 1 : -1;
                        a.VX = a.Facing * Math.Min(DogSpeed, Math.Abs(want - a.X) * 4 + 30);
                        a.State = AnimalState.Run;
                    }
                    else { a.Facing = owner.Facing; a.State = AnimalState.Idle; }
                }
                break;
            }
        }
        a.Phase += Math.Abs(a.VX) * dt * 0.09f;
        MoveOnGround(a, dt, clamp: !entering);
    }

    private Fighter? PickDogTarget(Animal a, Fighter owner)
    {
        // Go for whoever the owner is fighting, if they're close to the owner.
        var t = owner.Target;
        if (t != null && t.Targetable && Enemies(owner, t) && Math.Abs(t.X - owner.X) < 280) return t;
        return null;
    }

    private void DogJump(Animal a, float landX, float landHeight)
    {
        float rise = Math.Max(25, landHeight - a.FloorY + 25);
        a.VY = MathF.Sqrt(2 * Fighter.Gravity * rise);
        float dh = landHeight - a.FloorY;
        float disc = a.VY * a.VY - 2 * Fighter.Gravity * dh;
        float tFlight = (a.VY + MathF.Sqrt(Math.Max(0, disc))) / Fighter.Gravity;
        a.Airborne = true;
        a.Facing = landX >= a.X ? 1 : -1;
        a.JumpVX = (landX - a.X) / Math.Max(0.2f, tFlight);
    }

    private void TryBite(Animal dog, Fighter t)
    {
        var owner = dog.Owner;
        if (owner == null || !t.Targetable || !Enemies(owner, t)) return;
        if (Math.Abs(t.X - dog.X) > 30 * t.Size || Math.Abs(t.Y - dog.Y) > 35) return;
        var at = new Vec2(t.X - dog.Facing * 6, Ground - t.Y - 25 * t.Size);
        if (t.State == FState.Dodge && t.Rolling) return;
        bool facing = t.Facing == -dog.Facing;
        if (t.State == FState.Block && facing)
        {
            if (t.StateTime <= BaseParryWindow + (t.Shield?.ParryBonus ?? 0))
            {
                // Swatted away.
                HurtAnimal(dog, 0, -dog.Facing * 220, by: t);
                AddText("swat!", at + new Vec2(0, -20), 9, new Rgba(240, 190, 20));
                return;
            }
            AddText("block", at + new Vec2(0, -20), 8, new Rgba(110, 110, 130));
            Emit(SoundKind.Block, 0.3f, t.X);
            return;
        }
        float dmg = _rng.Range(3.5f, 5.5f) * (1 - t.ArmorValue);
        if (SuddenDeathOn) dmg *= 1.6f;
        t.Hp -= dmg;
        t.KX += dog.Facing * 50;
        t.LastHitBy = owner;
        t.LastCombatTime = owner.LastCombatTime = Time;
        if (t.State is FState.Idle or FState.Recover && !t.IsBoss) t.SetState(FState.Hurt, 0.15f);
        Sparks(at, t.Color, 5);
        DamageText(dmg, at + new Vec2(0, -25));
        Emit(SoundKind.Hit, 0.3f, t.X);
        if (t.Hp <= 0) KnockOutFighter(t, owner);
    }

    private void HurtAnimal(Animal a, float dmg, float kb, Fighter? by)
    {
        if (a.State is AnimalState.Flee or AnimalState.Fly) return;
        if (a.Kind != AnimalKind.Dog) { Flee(a, kb >= 0 ? 1 : -1); return; }
        a.Hp -= dmg;
        a.X += kb * 0.06f;
        a.Set(AnimalState.Hurt, 0.35f);
        if (!a.Airborne) { a.Airborne = true; a.VY = 120; }
        if (dmg > 0) Sparks(new Vec2(a.X, Ground - a.Y - 14), a.Color, 5);
        if (a.Hp <= 0)
        {
            // Dogs never die here: they yelp and run home.
            AddText("yelp!", new Vec2(a.X, Ground - a.Y - 35), 9, new Rgba(120, 120, 120));
            if (a.Owner != null) a.Owner.Pet = null;
            Flee(a, kb >= 0 ? 1 : -1);
        }
    }

    private bool IsHostileDog(Animal a, Fighter f) =>
        a.Kind == AnimalKind.Dog && a.Owner != null && a.State != AnimalState.Flee && Enemies(f, a.Owner);

    private void MeleeHitAnimals(Fighter f, AttackSpec spec)
    {
        foreach (var a in Animals.ToArray())
        {
            if (!IsHostileDog(a, f)) continue;
            float dx = a.X - f.X;
            if (Math.Abs(dx) > 10 && Math.Sign(dx) != f.Facing) continue;
            if (Math.Abs(dx) > spec.Reach + 12 || Math.Abs(a.Y - f.Y) > 30 * f.Size) continue;
            if (a.State == AnimalState.Hurt && a.StateTime < 0.2f) continue; // one hit per swing
            HurtAnimal(a, spec.Damage * f.DamageMul, f.Facing * spec.Knockback, f);
            f.HitLanded = true;
        }
    }

    private bool ProjectileHitsAnimal(Projectile p)
    {
        bool hit = false;
        foreach (var a in Animals.ToArray())
        {
            float sx = a.X, sy = Ground - a.Y - 12;
            if (a.Kind != AnimalKind.Dog)
            {
                if (Math.Abs(p.Pos.X - sx) < 45 && Math.Abs(p.Pos.Y - sy) < 45) Flee(a, p.Vel.X >= 0 ? 1 : -1);
                continue;
            }
            if (hit || !IsHostileDog(a, p.Owner)) continue;
            if (Math.Abs(p.Pos.X - sx) < 14 && Math.Abs(p.Pos.Y - sy) < 13)
            {
                if (p.Special == WeaponSpecial.Explode) { Explode(p); return true; }
                HurtAnimal(a, p.Damage, Math.Sign(p.Vel.X) * p.Knockback, p.Owner);
                hit = true;
            }
        }
        return hit;
    }

    private void ExplodeOnAnimals(Projectile p)
    {
        foreach (var a in Animals.ToArray())
        {
            if (!IsHostileDog(a, p.Owner)) continue;
            float d = (new Vec2(a.X, Ground - a.Y - 12) - p.Pos).Length;
            if (d < ExplosionRadius) HurtAnimal(a, p.Damage * 0.8f, (a.X >= p.Pos.X ? 1 : -1) * p.Knockback, p.Owner);
        }
    }

    private void StrikeAnimals(Strike s)
    {
        foreach (var a in Animals.ToArray())
            if (IsHostileDog(a, s.Owner) && Math.Abs(a.X - s.X) < 26 && a.Y >= s.FloorY - 5)
                HurtAnimal(a, s.Damage, a.X >= s.X ? 150 : -150, s.Owner);
    }

    /// <summary>Birds and rabbits near a point run or fly away.</summary>
    private void ScareAnimals(float x, float radius, float screenY = float.NaN)
    {
        foreach (var a in Animals)
        {
            if (a.Kind == AnimalKind.Dog) continue;
            if (Math.Abs(a.X - x) > radius) continue;
            if (!float.IsNaN(screenY) && Math.Abs(Ground - a.Y - 8 - screenY) > radius) continue;
            Flee(a, a.X >= x ? 1 : -1);
        }
    }

    // ------------------------------------------------------------------ critters

    private void SpawnCritter()
    {
        bool left = _rng.Next(2) == 0;
        if (_rng.NextDouble() < 0.55)
        {
            // A bird flies in and lands on a ledge or the ground.
            var spots = Platforms.Where(p => p.Height < Height - 40).ToList();
            var spot = spots[_rng.Next(spots.Count)];
            float lx = spot.Drawn ? _rng.Range(spot.Left + 8, spot.Right - 8) : _rng.Range(Width * 0.1f, Width * 0.9f);
            var b = new Animal
            {
                Kind = AnimalKind.Bird, X = left ? -20 : Width + 20, Y = Math.Min(Height - 30, spot.Height + _rng.Range(60f, 140f)),
                Facing = left ? 1 : -1, TargetX = lx, TargetY = spot.Height, Airborne = true, Life = _rng.Range(25f, 50f),
                Color = _rng.Next(3) switch { 0 => new Rgba(70, 70, 80), 1 => new Rgba(150, 90, 50), _ => new Rgba(60, 90, 160) },
            };
            b.Set(AnimalState.Fly);
            Animals.Add(b);
        }
        else
        {
            var r = new Animal
            {
                Kind = AnimalKind.Rabbit, X = left ? -15 : Width + 15, Facing = left ? 1 : -1,
                TargetX = _rng.Range(Width * 0.15f, Width * 0.85f), Life = _rng.Range(25f, 45f),
                Color = _rng.Next(2) == 0 ? new Rgba(160, 140, 120) : new Rgba(225, 222, 215),
            };
            r.Set(AnimalState.Run);
            Animals.Add(r);
        }
    }

    private bool FighterNear(float x, float y, float radius) =>
        Fighters.Any(f => f.State is not (FState.Waiting or FState.Dead) && Math.Abs(f.X - x) < radius && Math.Abs(f.Y - y) < 60)
        || Animals.Any(d => d.Kind == AnimalKind.Dog && d.State != AnimalState.Flee && Math.Abs(d.X - x) < radius * 0.8f && Math.Abs(d.Y - y) < 40);

    private void UpdateRabbit(Animal a, float dt)
    {
        if (a.State == AnimalState.Flee)
        {
            a.VX = a.Facing * 170;
            a.Phase += dt * 9;
            a.Y = a.FloorY + Math.Abs(MathF.Sin(a.Phase)) * 12;
            a.X += a.VX * dt;
            return;
        }
        if (FighterNear(a.X, a.Y, 95))
        {
            var near = Fighters.Where(f => f.Alive).OrderBy(f => Math.Abs(f.X - a.X)).FirstOrDefault();
            int dir = near == null ? (a.X < Width / 2 ? -1 : 1) : (a.X >= near.X ? 1 : -1);
            Flee(a, dir);
            return;
        }
        float dx = a.TargetX - a.X;
        if (a.State == AnimalState.Run)
        {
            if (Math.Abs(dx) < 6) { a.Set(AnimalState.Idle, _rng.Range(1.5f, 4f)); a.Y = a.FloorY; return; }
            a.Facing = dx >= 0 ? 1 : -1;
            a.Phase += dt * 8;
            a.Y = a.FloorY + Math.Abs(MathF.Sin(a.Phase)) * 9;
            a.X += a.Facing * 85 * dt;
            return;
        }
        // Sitting, nibbling. Every so often, hop somewhere else.
        a.Y = a.FloorY;
        if (a.StateTime >= a.StateDur)
        {
            a.TargetX = Math.Clamp(a.X + _rng.Range(-120f, 120f), 20, Width - 20);
            a.Set(AnimalState.Run);
        }
    }

    private void UpdateBird(Animal a, float dt)
    {
        a.Phase += dt * (a.State == AnimalState.Fly ? 22 : 3);
        if (a.State == AnimalState.Fly)
        {
            if (a.Owner == null && a.TargetY > Height)
            {
                // Fleeing: flap up and away.
                a.VY = Math.Min(a.VY + 80 * dt, 260);
                a.X += a.VX * dt;
                a.Y += a.VY * dt;
                return;
            }
            // Gliding in to land.
            var to = new Vec2(a.TargetX - a.X, a.TargetY - a.Y);
            float d = to.Length;
            if (d < 4)
            {
                a.X = a.TargetX; a.Y = a.FloorY = a.TargetY; a.Airborne = false;
                a.Set(AnimalState.Idle, _rng.Range(2f, 5f));
                return;
            }
            var v = to * (Math.Min(150f, d * 3 + 40) / d);
            a.Facing = v.X >= 0 ? 1 : -1;
            a.X += v.X * dt;
            a.Y += v.Y * dt;
            if (FighterNear(a.TargetX, a.TargetY, 90)) Flee(a, a.Facing);
            return;
        }
        // Standing: peck, hop, look around.
        float support = SupportAt(a.X, a.FloorY);
        if (support < a.FloorY - 1) { Flee(a, a.Facing); return; } // its ledge went away
        if (FighterNear(a.X, a.Y, 80)) { Flee(a, a.X < Width / 2 ? -1 : 1); return; }
        if (a.StateTime >= a.StateDur)
        {
            a.Set(AnimalState.Idle, _rng.Range(1.5f, 4.5f));
            if (_rng.Next(3) == 0) a.Facing = -a.Facing;
            var plat = Platforms[PlatformIndex(a.X, a.FloorY)];
            float nx = Math.Clamp(a.X + a.Facing * _rng.Range(4f, 14f), Math.Max(6, plat.Left + 4), Math.Min(Width - 6, plat.Right - 4));
            a.X = nx;
        }
        a.Y = a.FloorY;
    }
}
