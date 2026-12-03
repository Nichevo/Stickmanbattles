namespace StickmanBattles.Core;

public sealed partial class Game
{
    public readonly List<Animal> Animals = new();
    private float _critterTimer = 6;

    public const float DogSpeed = 175f;
    public const float PetChance = 0.4f;
    public const float DogHp = 45f;

    private static readonly Rgba[] DogColors =
    {
        new(120, 80, 40), new(110, 110, 115), new(40, 40, 40), new(190, 150, 90), new(235, 230, 220),
    };

    // ------------------------------------------------------------------ pets

    private void MaybeBringPet(Fighter f)
    {
        MaybeBringDrone(f);
        MaybeBringHorse(f);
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
            Color = DogColors[_rng.Next(DogColors.Length)], Hp = DogHp,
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
        Leave(dog, dog.X < Width / 2 ? -1 : 1);
    }

    private void Leave(Animal a, int dir)
    {
        if (a.State == AnimalState.Flee || (a.State == AnimalState.Fly && a.TargetY > Height)) return;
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

    /// <summary>A scared critter moves somewhere quieter; after a few scares (or near the end of its visit) it leaves.</summary>
    private void Scatter(Animal a, int dir)
    {
        if (a.Kind is AnimalKind.Drone or AnimalKind.Horse or AnimalKind.Jeep or AnimalKind.MechSuit) return;
        if (a.Fights) { Leave(a, dir); return; }
        if (a.State == AnimalState.Flee || a.Panic > 0) return;
        if (a.Kind == AnimalKind.Bird && a.State == AnimalState.Fly && a.TargetY > Height) return; // already leaving
        int maxScares = a.Kind == AnimalKind.Cat ? 7 : 4;
        if (a.Life < 4 || a.Scares >= maxScares) { Leave(a, dir); return; }
        a.Scares++;
        a.Panic = 1.3f;
        switch (a.Kind)
        {
            case AnimalKind.Bird:
            {
                var spot = QuietSpot(a.X, dir, true);
                if (spot == null) { Leave(a, dir); return; }
                a.Set(AnimalState.Fly);
                a.Airborne = true;
                a.Y += 4;
                (a.TargetX, a.TargetY) = spot.Value;
                break;
            }
            case AnimalKind.Rabbit:
            {
                float tx = a.X + dir * _rng.Range(170f, 300f);
                if (tx < 25 || tx > Width - 25) { Leave(a, dir); return; }
                a.TargetX = tx;
                a.Facing = dir;
                a.Set(AnimalState.Run);
                break;
            }
            case AnimalKind.Cat:
                PickCatSpot(a, dir);
                a.Panic = 1.6f;
                break;
        }
    }

    /// <summary>A place on the ground or a ledge with no fighters close by.</summary>
    private (float X, float Y)? QuietSpot(float fromX, int dir, bool ledges)
    {
        var spots = Platforms.Where(p => p.Height < Height - 40 && (ledges || !p.Drawn)).ToList();
        for (int i = 0; i < 12; i++)
        {
            var p = spots[_rng.Next(spots.Count)];
            float x = p.Drawn ? _rng.Range(p.Left + 8, p.Right - 8) : _rng.Range(Width * 0.06f, Width * 0.94f);
            if (i < 6 && dir != 0 && Math.Sign(x - fromX) != dir) continue;
            if (i < 11 && FighterNear(x, p.Height, 160)) continue;
            return (x, p.Height);
        }
        return null;
    }

    // ------------------------------------------------------------------ update

    private void UpdateAnimals(float dt)
    {
        if (Settings.Critters && Tournament == null)
        {
            _critterTimer -= dt;
            if (_critterTimer <= 0)
            {
                // v5: fewer critters, and only now and then
                // v6: fewer again, unless they asked for lots
                bool lots = Settings.LotsOfCritters;
                _critterTimer = lots ? _rng.Range(25f, 60f) : _rng.Range(60f, 150f);
                if (Animals.Count(a => a.Kind is AnimalKind.Bird or AnimalKind.Cat or AnimalKind.Rabbit) < (lots ? 4 : 2)) SpawnCritter();
            }
        }

        foreach (var a in Animals.ToArray())
        {
            a.StateTime += dt;
            a.Cooldown -= dt;
            a.Panic -= dt;
            if (a.Kind == AnimalKind.Drone) { UpdateDrone(a, dt); continue; }
            if (a.Kind == AnimalKind.Jeep) { UpdateJeep(a, dt); continue; }
            if (a.Kind == AnimalKind.MechSuit) { UpdateMechSuit(a, dt); continue; }
            if (a.Kind == AnimalKind.Horse) { UpdateHorse(a, dt); if (a.X < -100 || a.X > Width + 100) a.Gone = true; continue; }
            if (a.Kind == AnimalKind.Skeleton)
            {
                a.Life -= dt;
                if (a.Life <= 0 || a.Owner == null || !a.Owner.Alive) { Crumble(a); continue; }
            }
            else if (!a.Fights)
            {
                a.Life -= dt;
                if (!Settings.Critters || a.Life <= 0) Leave(a, a.X < Width / 2 ? -1 : 1);
            }
            else if (!Settings.Companions && a.Owner != null)
            {
                a.Owner.Pet = null;
                Leave(a, a.X < Width / 2 ? -1 : 1);
            }

            switch (a.Kind)
            {
                case AnimalKind.Dog or AnimalKind.Skeleton: UpdateDog(a, dt); break;
                case AnimalKind.Rabbit: UpdateRabbit(a, dt); break;
                case AnimalKind.Bird: UpdateBird(a, dt); break;
                case AnimalKind.Cat: UpdateCat(a, dt); break;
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
            if (a.State != AnimalState.Flee) Leave(a, a.X < Width / 2 ? -1 : 1);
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
                var t = a.Prey;
                a.VX = a.Facing * 210;
                if (!a.BitThisLunge && a.StateTime >= 0.12f && t != null) { a.BitThisLunge = true; TryBite(a, t); }
                if (a.StateTime >= a.StateDur) a.Set(AnimalState.Idle);
                break;
            }
            default:
            {
                Fighter? target = entering ? null : PickDogTarget(a, owner);
                if (target != a.Prey && target != null && _rng.NextDouble() < 0.5)
                    AddText(a.Kind == AnimalKind.Skeleton ? "rattle" : target.Target == owner ? "GRR!" : "grr", new Vec2(a.X, Ground - a.Y - 34), 8, new Rgba(110, 80, 50));
                a.Prey = target;
                if (target != null)
                {
                    float dx = target.X - a.X;
                    a.Facing = dx >= 0 ? 1 : -1;
                    bool sameLevel = Math.Abs(target.Y - a.Y) < 30;
                    if (!sameLevel && !a.Airborne && Math.Abs(target.FloorY - a.FloorY) > 5 && Math.Abs(dx) < 110)
                        DogJump(a, target.X - a.Facing * 22, target.FloorY);
                    else if (Math.Abs(dx) > 26 * target.Size) { a.VX = a.Facing * DogSpeed * (a.Kind == AnimalKind.Skeleton ? 0.7f : 1f); a.State = AnimalState.Run; }
                    else if (a.Cooldown <= 0 && sameLevel)
                    {
                        a.Set(AnimalState.Bite, 0.32f);
                        a.BitThisLunge = false;
                        a.Cooldown = _rng.Range(0.75f, 1.15f);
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
        // First protect the owner: go for whoever is swinging at it.
        Fighter? best = null;
        float bestD = float.MaxValue;
        foreach (var o in Fighters)
        {
            if (!o.Targetable || !Enemies(owner, o) || Math.Abs(o.X - owner.X) > 220) continue;
            float d = Math.Abs(o.X - a.X);
            if (o.Target == owner && o.State is FState.Windup or FState.Strike or FState.Leap) d -= 400; // attacking my human!
            else if (o == owner.Target) d -= 150;
            if (a.Prey == o) d -= 60; // stick with it
            if (d < bestD) { bestD = d; best = o; }
        }
        if (best != null) return best;
        // Then whoever the owner is fighting, if they're not too far off.
        var t = owner.Target;
        return t != null && t.Targetable && Enemies(owner, t) && Math.Abs(t.X - owner.X) < 350 ? t : null;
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
        bool bones = dog.Kind == AnimalKind.Skeleton;
        float dmg = _rng.Range(6f, 9f) * (bones ? 0.7f : 1f) * (1 - t.ArmorValue);
        if (SuddenDeathOn) dmg *= 1.6f;
        t.Hp -= dmg;
        t.KX += dog.Facing * 60;
        t.LastHitBy = owner;
        t.LastCombatTime = owner.LastCombatTime = Time;
        owner.Reward(0.05);
        // A bite can break up an attack or knock someone off their feet.
        if (t.State is FState.Windup && !t.IsBoss)
        {
            t.SetState(FState.Hurt, 0.3f);
            t.Feinting = false;
            AddText("interrupted!", at + new Vec2(0, -38), 8, new Rgba(150, 100, 50));
        }
        else if (!bones && _rng.NextDouble() < (t.IsBoss ? 0.08 : 0.3) && !t.Airborne && t.State is not (FState.Leap or FState.Dodge))
        {
            t.SetState(FState.Stunned, 0.65f);
            t.PendingBlock = 0;
            AddText("tripped!", at + new Vec2(0, -38), 9, new Rgba(150, 100, 50));
        }
        else if (t.State is FState.Idle or FState.Recover && !t.IsBoss) t.SetState(FState.Hurt, 0.2f);
        Sparks(at, t.Color, 5);
        DamageText(dmg, at + new Vec2(0, -25));
        Emit(SoundKind.Hit, 0.3f, t.X);
        if (t.Hp <= 0) KnockOutFighter(t, owner);
    }

    private void HurtAnimal(Animal a, float dmg, float kb, Fighter? by)
    {
        if (a.State is AnimalState.Flee or AnimalState.Fly) return;
        if (!a.Fights) { Scatter(a, kb >= 0 ? 1 : -1); return; }
        a.Hp -= dmg;
        a.X += kb * 0.06f;
        a.Set(AnimalState.Hurt, 0.35f);
        if (!a.Airborne) { a.Airborne = true; a.VY = 120; }
        if (dmg > 0) Sparks(new Vec2(a.X, Ground - a.Y - 14), a.Color, 5);
        if (a.Hp <= 0 && a.Kind == AnimalKind.Skeleton) { Crumble(a); return; }
        if (a.Hp <= 0)
        {
            // Dogs never die here: they yelp and run home.
            AddText("yelp!", new Vec2(a.X, Ground - a.Y - 35), 9, new Rgba(120, 120, 120));
            if (a.Owner != null) a.Owner.Pet = null;
            Leave(a, kb >= 0 ? 1 : -1);
        }
    }

    private bool IsHostileDog(Animal a, Fighter f) =>
        a.Fights && a.Owner != null && a.State != AnimalState.Flee && Enemies(f, a.Owner);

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
            if (!a.Fights)
            {
                if (Math.Abs(p.Pos.X - sx) < 45 && Math.Abs(p.Pos.Y - sy) < 45) Scatter(a, p.Vel.X >= 0 ? 1 : -1);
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
            if (a.Fights || a.Kind is AnimalKind.Drone or AnimalKind.Horse or AnimalKind.Jeep or AnimalKind.MechSuit) continue;
            if (Math.Abs(a.X - x) > radius) continue;
            if (!float.IsNaN(screenY) && Math.Abs(Ground - a.Y - 8 - screenY) > radius) continue;
            Scatter(a, a.X >= x ? 1 : -1);
        }
    }

    // ------------------------------------------------------------------ critters

    private void SpawnCritter()
    {
        bool left = _rng.Next(2) == 0;
        double roll = _rng.NextDouble();
        int cats = Animals.Count(a => a.Kind == AnimalKind.Cat);
        if (roll < 0.65 || cats >= 1)
        {
            // A bird, or a little flock, flies in and lands on a ledge or the ground.
            var spot = QuietSpot(left ? 0 : Width, 0, true) ?? (Width / 2f, 0f);
            var plat = Platforms[PlatformIndex(spot.X, spot.Y)];
            int n = Settings.LotsOfCritters ? (_rng.NextDouble() < 0.6 ? _rng.Next(2, 5) : 1) : _rng.NextDouble() < 0.3 ? 2 : 1;
            var color = _rng.Next(4) switch { 0 => new Rgba(70, 70, 80), 1 => new Rgba(150, 90, 50), 2 => new Rgba(60, 90, 160), _ => new Rgba(200, 60, 50) };
            for (int k = 0; k < n; k++)
            {
                float lx = spot.X + (k - (n - 1) / 2f) * _rng.Range(12f, 20f);
                lx = plat.Drawn ? Math.Clamp(lx, plat.Left + 6, plat.Right - 6) : Math.Clamp(lx, 10, Width - 10);
                var b = new Animal
                {
                    Kind = AnimalKind.Bird, X = (left ? -20 : Width + 20) + (left ? -k : k) * 18, Y = Math.Min(Height - 30, spot.Y + _rng.Range(60f, 140f)),
                    Facing = left ? 1 : -1, TargetX = lx, TargetY = spot.Y, Airborne = true, Life = Settings.LotsOfCritters ? _rng.Range(40f, 80f) : _rng.Range(25f, 50f),
                    Color = color, Phase = k * 1.7f,
                };
                b.Set(AnimalState.Fly);
                Animals.Add(b);
            }
        }
        else if (false)   // v5: no more rabbits
        {
            var r = new Animal
            {
                Kind = AnimalKind.Rabbit, X = left ? -15 : Width + 15, Facing = left ? 1 : -1,
                TargetX = _rng.Range(Width * 0.1f, Width * 0.9f), Life = _rng.Range(40f, 70f),
                Color = _rng.Next(3) switch { 0 => new Rgba(160, 140, 120), 1 => new Rgba(120, 100, 80), _ => new Rgba(225, 222, 215) },
            };
            r.Set(AnimalState.Run);
            Animals.Add(r);
        }
        else
        {
            var cat = new Animal
            {
                Kind = AnimalKind.Cat, X = left ? -15 : Width + 15, Facing = left ? 1 : -1, Life = Settings.LotsOfCritters ? _rng.Range(60f, 110f) : _rng.Range(40f, 70f),
                Color = _rng.Next(4) switch { 0 => new Rgba(225, 140, 50), 1 => new Rgba(120, 120, 128), 2 => new Rgba(45, 45, 50), _ => new Rgba(235, 232, 225) },
            };
            PickCatSpot(cat, left ? 1 : -1);
            Animals.Add(cat);
        }
    }

    private void PickCatSpot(Animal a, int dir)
    {
        // Cats like a ledge they can jump up to; otherwise a quiet bit of floor.
        var ledges = Platforms.Where(p => p.Drawn && p.Height <= a.FloorY + 190 && p.Height < Height - 40 && p.Width > 40).ToList();
        for (int i = 0; i < 12; i++)
        {
            float x, h = 0;
            if (ledges.Count > 0 && _rng.NextDouble() < 0.55)
            {
                var p = ledges[_rng.Next(ledges.Count)];
                x = _rng.Range(p.Left + 15, p.Right - 15);
                h = p.Height;
            }
            else x = dir == 0 ? _rng.Range(Width * 0.08f, Width * 0.92f) : a.X + dir * _rng.Range(160f, 340f);
            x = Math.Clamp(x, 20, Width - 20);
            if (i < 6 && dir != 0 && Math.Sign(x - a.X) != dir) continue;
            if (i < 11 && FighterNear(x, h, 150)) continue;
            a.TargetX = x;
            a.TargetY = h;
            a.Set(AnimalState.Run);
            return;
        }
        a.TargetX = a.X; a.TargetY = a.FloorY;
        a.Set(AnimalState.Idle, 3);
    }

    private void UpdateCat(Animal a, float dt)
    {
        if (a.State == AnimalState.Flee)
        {
            a.VX = a.Facing * 200;
            a.Phase += dt * 14;
            MoveOnGround(a, dt, false);
            return;
        }
        if (a.Panic <= 0 && !a.Airborne && FighterNear(a.X, a.Y, 90))
        {
            var near = Fighters.Where(f => f.Alive).OrderBy(f => Math.Abs(f.X - a.X)).FirstOrDefault();
            Scatter(a, near == null ? (a.X < Width / 2 ? 1 : -1) : (a.X >= near.X ? 1 : -1));
        }
        if (a.Airborne) { a.VX = 0; MoveOnGround(a, dt, true); return; }
        if (a.State == AnimalState.Run)
        {
            float dx = a.TargetX - a.X;
            bool sameLevel = Math.Abs(a.TargetY - a.FloorY) < 3;
            if (Math.Abs(dx) < 6 || a.StateTime > 14)
            {
                a.VX = 0;
                a.Set(AnimalState.Idle, _rng.Range(6f, 15f));
                return;
            }
            if (!sameLevel && a.TargetY > a.FloorY && Math.Abs(dx) < 110 && a.TargetY - a.FloorY < 200)
            {
                a.VX = 0;
                DogJump(a, a.TargetX, a.TargetY);
                return;
            }
            a.Facing = dx >= 0 ? 1 : -1;
            bool fast = a.Panic > 0;
            a.VX = a.Facing * (fast ? 210 : 60);
            a.Phase += dt * (fast ? 14 : 6);
            MoveOnGround(a, dt, true);
            return;
        }
        // Sitting. A bird on the ground nearby? Stalk it... and pounce.
        var bird = Animals.FirstOrDefault(b => b.Kind == AnimalKind.Bird && !b.Airborne && b.State != AnimalState.Fly && Math.Abs(b.X - a.X) < 170 && Math.Abs(b.Y - a.FloorY) < 3);
        if (bird != null && a.Panic <= 0)
        {
            float dx = bird.X - a.X;
            a.Facing = dx >= 0 ? 1 : -1;
            if (Math.Abs(dx) < 45)
            {
                DogJump(a, bird.X, bird.Y);
                Scatter(bird, a.Facing);
                if (_rng.NextDouble() < 0.5) AddText("pounce!", new Vec2(a.X, Ground - a.Y - 26), 8, a.Color.Darker(0.7f), life: 0.9f);
                a.Set(AnimalState.Idle, _rng.Range(5f, 10f));
                return;
            }
            a.VX = a.Facing * 28;   // creeping low
            a.Phase += dt * 3;
            a.Panic = 0;
            MoveOnGround(a, dt, true);
            a.Cooldown = 0.2f;
            return;
        }
        a.VX = 0;
        MoveOnGround(a, dt, true);
        if (a.StateTime >= a.StateDur) PickCatSpot(a, 0);
    }

    private bool FighterNear(float x, float y, float radius) =>
        Fighters.Any(f => f.State is not (FState.Waiting or FState.Dead) && Math.Abs(f.X - x) < radius && Math.Abs(f.Y - y) < 60)
        || Animals.Any(d => d.Fights && d.State != AnimalState.Flee && Math.Abs(d.X - x) < radius * 0.8f && Math.Abs(d.Y - y) < 40);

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
        if (a.Panic <= 0 && FighterNear(a.X, a.Y, 65))
        {
            var near = Fighters.Where(f => f.Alive).OrderBy(f => Math.Abs(f.X - a.X)).FirstOrDefault();
            int dir = near == null ? (a.X < Width / 2 ? -1 : 1) : (a.X >= near.X ? 1 : -1);
            Scatter(a, dir);
            return;
        }
        float dx = a.TargetX - a.X;
        if (a.State == AnimalState.Run)
        {
            if (Math.Abs(dx) < 6) { a.Set(AnimalState.Idle, _rng.Range(1.5f, 4f)); a.Y = a.FloorY; return; }
            a.Facing = dx >= 0 ? 1 : -1;
            a.Phase += dt * (a.Panic > 0 ? 12 : 8);
            a.Y = a.FloorY + Math.Abs(MathF.Sin(a.Phase)) * 9;
            a.X += a.Facing * (a.Panic > 0 ? 190 : 85) * dt;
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
            var v = to * (Math.Min(a.Panic > 0 ? 230f : 150f, d * 3 + 40) / d);
            a.Facing = v.X >= 0 ? 1 : -1;
            a.X += v.X * dt;
            a.Y += v.Y * dt;
            if (a.Panic <= 0 && FighterNear(a.TargetX, a.TargetY, 60)) Scatter(a, a.Facing);
            return;
        }
        // Standing: peck, hop, look around.
        float support = SupportAt(a.X, a.FloorY);
        if (support < a.FloorY - 1) { Scatter(a, a.Facing); return; } // its ledge went away
        if (a.Panic <= 0 && FighterNear(a.X, a.Y, 55)) { Scatter(a, a.X < Width / 2 ? -1 : 1); return; }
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
