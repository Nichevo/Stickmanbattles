namespace StickmanBattles.Core;

/// <summary>
/// The "smarter" layer on top of the learned instincts: reading an opponent's habits, feints, stamina,
/// high ground, grabbing better weapons, and team play. None of this is learned by the bandit;
/// it nudges choices (bias) or adds movement.
/// </summary>
public sealed partial class Game
{
    // ------------------------------------------------------------------ reading habits

    private const int ReadAttack = 0, ReadBlock = 1, ReadDodge = 2, ReadRetreat = 3, ReadCount = 4;

    /// <summary>Everyone close to f, who is fighting f, notices what f just chose to do.</summary>
    private void Observe(Fighter f, FAction a)
    {
        int cat = a switch
        {
            FAction.Attack or FAction.Heavy or FAction.Quick or FAction.Leap or FAction.Kick or FAction.Bash => ReadAttack,
            FAction.Block => ReadBlock,
            FAction.Dodge => ReadDodge,
            FAction.Retreat => ReadRetreat,
            _ => -1,
        };
        if (cat < 0 || f.IsBoss) return;
        foreach (var o in Fighters)
        {
            if (o.IsBoss || o.Target != f || !o.Alive || Math.Abs(o.X - f.X) > 220) continue;
            if (!o.Record.Reads.TryGetValue(f.Name, out var r) || r.Length != ReadCount + 1)
                o.Record.Reads[f.Name] = r = new[] { 0.35f, 0.25f, 0.1f, 0.1f, 0f };
            for (int i = 0; i < ReadCount; i++) r[i] += 0.04f * ((i == cat ? 1 : 0) - r[i]);
            r[ReadCount] = Math.Min(1000, r[ReadCount] + 1);
        }
    }

    /// <summary>How sure f is about t's habits (0..1): needs some watching, and skill to use it.</summary>
    private (float[]? read, float confidence) ReadOf(Fighter f, Fighter t)
    {
        if (f.IsBoss || !f.Record.Reads.TryGetValue(t.Name, out var r) || r.Length != ReadCount + 1) return (null, 0);
        return (r, Math.Min(1, r[ReadCount] / 40f) * (0.4f + 0.6f * f.Skill));
    }

    /// <summary>Counter what they usually do: turtles get kicked, swingers get parried, runners get chased.</summary>
    private void ReadsBias(Fighter f, Fighter t, double[] bias, int band)
    {
        var (r, conf) = ReadOf(f, t);
        if (r == null || conf <= 0) return;
        double block = (r[ReadBlock] - 0.25) * conf, attack = (r[ReadAttack] - 0.35) * conf;
        double dodge = (r[ReadDodge] - 0.1) * conf, retreat = (r[ReadRetreat] - 0.1) * conf;
        if (block > 0 && band == 0)
        {
            bias[(int)FAction.Kick] += block * 1.6; bias[(int)FAction.Bash] += block * 1.6;
            bias[(int)FAction.Heavy] += block * 0.8; bias[(int)FAction.Quick] -= block * 0.6;
        }
        if (attack > 0)
        {
            bias[(int)FAction.Block] += attack * 1.2;
            if (band <= 1) bias[(int)FAction.Hold] -= attack * 0.5;
        }
        if (dodge > 0) { bias[(int)FAction.Hold] += dodge * 0.8; bias[(int)FAction.Heavy] -= dodge; }
        if (retreat > 0 && !f.Weapon.Ranged) { bias[(int)FAction.Advance] += retreat * 1.4; bias[(int)FAction.Leap] += retreat * 1.2; }
    }

    /// <summary>Chance that a melee attack is really a feint, higher against fighters who block or dodge a lot.</summary>
    private double FeintChance(Fighter f, Fighter t)
    {
        if (f.Weapon.Ranged || f.IsBoss || f.Stamina < 20) return 0;
        var (r, conf) = ReadOf(f, t);
        double baseChance = 0.07 + 0.1 * f.Skill;
        if (r == null) return baseChance;
        return baseChance + conf * (Math.Max(0, r[ReadBlock] - 0.2) * 0.9 + Math.Max(0, r[ReadDodge] - 0.08) * 1.2);
    }

    /// <summary>The feint is pulled back halfway through the windup. If they flinched, punish.</summary>
    private void UpdateFeint(Fighter f, Fighter? t)
    {
        if (!f.Feinting || f.StateTime < f.StateDur * 0.55f) return;
        f.Feinting = false;
        bool bitten = t != null && (t.State is FState.Block or FState.Dodge || t.PendingBlock > 0);
        f.SetState(FState.Recover, 0.06f);
        if (bitten)
        {
            AddText("feint!", new Vec2(f.X, Ground - f.Y - f.Height - 18), 8, new Rgba(120, 120, 130));
            f.Reward(0.15);
            f.DecisionTimer = 0;
        }
    }

    // ------------------------------------------------------------------ stamina

    private static float StaminaCost(AttackKind k) => k switch
    {
        AttackKind.Quick => 7, AttackKind.Heavy => 22, AttackKind.Leap => 18, AttackKind.Kick => 8, AttackKind.Bash => 10, _ => 12,
    };

    private void UpdateStamina(Fighter f, float dt)
    {
        float rate = f.State switch
        {
            FState.Idle => Math.Abs(f.WalkVX) > 1 ? 16 : 28,
            FState.Block => 6,
            FState.Victory or FState.Entering => 30,
            _ => 0,
        };
        if (f.InspiredUntil > Time) rate *= 1.3f;
        if (f.IsBoss) rate *= 1.5f;
        f.Stamina = Math.Min(Fighter.MaxStamina, f.Stamina + rate * dt);
    }

    private void StaminaBias(Fighter f, Fighter t, double[] bias, bool ranged)
    {
        if (f.Stamina < 30)
        {
            // Catch your breath.
            double k = (30 - f.Stamina) / 30;
            bias[(int)FAction.Hold] += 0.25 * k;
            if (!ranged) bias[(int)FAction.Retreat] += 0.2 * k;
            bias[(int)FAction.Attack] -= 0.2 * k;
            bias[(int)FAction.Heavy] -= 0.3 * k;
            bias[(int)FAction.Advance] -= 0.2 * k;
        }
        if (t.Stamina < 25 && !t.IsBoss)
        {
            // They're gassed: press them.
            bias[(int)FAction.Advance] += 0.15; bias[(int)FAction.Attack] += 0.15; bias[(int)FAction.Heavy] += 0.15;
            bias[(int)FAction.Kick] += 0.1;
        }
    }

    // ------------------------------------------------------------------ weapons on the ground

    /// <summary>How good a loadout has been, for this fighter and for everyone (0..1, 0.5 = unknown).</summary>
    private float LoadoutValue(Fighter f, Loadout l)
    {
        static float Rate(int w, int lo) => (w + 2f) / (w + lo + 4f);
        var key = l.Weapon.Name;
        float mine = f.Record.WeaponStats.TryGetValue(key, out var m) ? Rate(m[0], m[1]) : 0.5f;
        int gw = 0, gl = 0;
        foreach (var r in Save.Fighters.Values)
            if (r.WeaponStats.TryGetValue(key, out var s)) { gw += s[0]; gl += s[1]; }
        float all = Rate(gw / 4, gl / 4);
        // they'd rather get stuck in than stand off and plink
        return 0.5f * mine + 0.5f * all + (l.Shield != null ? 0.03f : 0) - (l.Weapon.Ranged ? 0.1f : 0);
    }

    /// <summary>Decide whether to break off and go grab a weapon lying nearby.</summary>
    private void ConsiderPickup(Fighter f, Fighter? t)
    {
        if (f.IsBoss || f.Airborne) return;
        if (f.WantPickup is { } w && (w.Taken || w.Life <= 1)) f.WantPickup = null;
        if (f.WantPickup != null || Pickups.Count == 0) return;
        float enemyGap = t == null ? 999 : Math.Abs(t.X - f.X);
        if (enemyGap < 90 && t!.Weapon.Ranged == false) return;
        float mine = LoadoutValue(f, f.Loadout);
        foreach (var p in Pickups)
        {
            if (p.Taken || p.Life < 3) continue;
            float h = Ground - p.Pos.Y - 7;
            if (Math.Abs(h - f.FloorY) > 20 || Math.Abs(p.Pos.X - f.X) > (p.Chest ? 700 : 260)) continue;
            if (p.Chest && p.VY == 0 && p.Pos.Y > 0) { f.WantPickup = p; AddText("treasure!", new Vec2(f.X, Ground - f.Y - f.Height - 18), 8, f.Color); return; }
            if (p.Food) { if (f.Hp < f.MaxHp * 0.75f && p.VY == 0 && Math.Abs(p.Pos.X - f.X) < 400) { f.WantPickup = p; return; } continue; }
            if (p.Chest) continue;
            // Don't run past the enemy to get it.
            if (t != null && Math.Sign(p.Pos.X - f.X) == Math.Sign(t.X - f.X) && Math.Abs(t.X - f.X) < Math.Abs(p.Pos.X - f.X)) continue;
            float gain = LoadoutValue(f, p.Loadout) - mine + MatchupGain(p.Loadout.Weapon, f.Weapon, t);
            bool shiny = Math.Abs(p.Pos.X - f.X) < 80 && _rng.NextDouble() < 0.15;
            if (gain > 0.06 || shiny)
            {
                f.WantPickup = p;
                if (gain > 0.06) AddText("ooh!", new Vec2(f.X, Ground - f.Y - f.Height - 18), 8, f.Color);
                return;
            }
        }
    }

    private void RecordWeaponResult(Fighter f, bool won)
    {
        if (f.IsBoss) return;
        if (!f.Record.WeaponStats.TryGetValue(f.Weapon.Name, out var s)) f.Record.WeaponStats[f.Weapon.Name] = s = new int[2];
        s[won ? 0 : 1]++;
    }

    private void DropLoadout(Fighter loser)
    {
        if (loser.Alien is { } ak && NaturalWeapon(ak)) return;   // you can't pick up jaws
        if (loser.IsBoss && loser.BossKind is BossKind.Dragon or BossKind.Tank or BossKind.Tentacle || loser.Legend?.Key == "hydra") return;
        if (loser.Weapon.Shape == WeaponShape.Fists) return;
        if (!loser.IsBoss && _rng.NextDouble() > 0.35) return;
        Pickups.Add(new Pickup
        {
            Pos = new Vec2(Math.Clamp(loser.X, 20, Width - 20), Ground - loser.FloorY - 7), Loadout = loser.Loadout, Life = 14, Dropped = true,
        });
    }

    // ------------------------------------------------------------------ terrain tactics

    /// <summary>A ranged fighter with time to spare climbs to a higher ledge to shoot from.</summary>
    private bool TryTakeHighGround(Fighter f, Fighter t)
    {
        if (Platforms.Count <= 1 || f.LeapCooldown > 0 || f.Airborne) return false;
        if (Math.Abs(t.X - f.X) < 220 && Math.Abs(t.Y - f.Y) < 30) return false;
        var cur = Platforms[PlatformIndex(f.X, f.FloorY)];
        Platform? best = null;
        float bestScore = 0;
        foreach (var p in Platforms)
        {
            if (p.Height <= cur.Height + 40 || !Navigator.CanHop(cur, p)) continue;
            if (p.Covers(t.X, 60)) continue; // not onto their head
            float walk = Math.Abs(Math.Clamp(f.X, p.Left, p.Right) - f.X);
            if (walk > 200) continue;
            float score = p.Height - walk * 0.5f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        if (best == null) return false;
        if (GoUp(f, cur, best)) f.LeapCooldown = 3f;
        return true;
    }

    // ------------------------------------------------------------------ team play

    /// <summary>Extra weight when picking a target in team fights: gang up on one enemy, protect a hurt ally.</summary>
    private float TeamTargetBonus(Fighter f, Fighter o)
    {
        if (Mode != GameMode.Teams || Tournament != null || f.IsBoss || o.IsBoss) return 0;
        float bonus = (o.MaxHp - o.Hp) * 0.4f; // finish off the weak one
        int focus = 0;
        foreach (var ally in Fighters)
        {
            if (ally == f || !ally.Alive || Enemies(ally, f)) continue;
            if (ally.Target == o && focus++ < 2) bonus += 70; // focus fire, but don't send the whole team after one enemy
            if (o.Target == ally && ally.Hp < ally.MaxHp * 0.35f) bonus += 60; // peel for a hurt ally
        }
        return bonus;
    }

    /// <summary>
    /// If an ally is already fighting this enemy from my side, jump over the enemy and hit it from behind
    /// (blows from behind can't be blocked).
    /// </summary>
    private bool TryFlank(Fighter f, Fighter t)
    {
        if (Mode != GameMode.Teams || Tournament != null || f.FlankCooldown > 0 || f.Weapon.Ranged || f.Airborne || t.Airborne) return false;
        float d = Math.Abs(t.X - f.X);
        if (d > 150 || d < 20 || Math.Abs(t.Y - f.Y) > 20) return false;
        int mySide = Math.Sign(f.X - t.X);
        var ally = Fighters.FirstOrDefault(a => a != f && a.Alive && !Enemies(a, f) && a.Target == t
            && Math.Sign(a.X - t.X) == mySide && Math.Abs(a.X - t.X) < d && Math.Abs(a.Y - t.Y) < 20);
        if (ally == null) return false;
        // Nobody already on the far side?
        if (Fighters.Any(a => a != f && a.Alive && !Enemies(a, f) && Math.Sign(a.X - t.X) == -mySide && Math.Abs(a.X - t.X) < 80)) return false;
        float landX = t.X - mySide * 42 * t.Size;
        if (landX < 20 || landX > Width - 20 || Math.Abs(SupportAt(landX, t.FloorY) - t.FloorY) > 3) return false;
        f.FlankCooldown = _rng.Range(5f, 8f);
        if (_rng.NextDouble() > 0.6) return false;
        Jump(f, landX, t.FloorY);
        f.VY = Math.Max(f.VY, MathF.Sqrt(2 * Fighter.Gravity * (95 * t.Size))); // high enough to clear their head
        float dh = 0, disc = f.VY * f.VY - 2 * Fighter.Gravity * dh;
        float tFlight = (f.VY + MathF.Sqrt(Math.Max(0, disc))) / Fighter.Gravity;
        f.JumpVX = (landX - f.X) / tFlight;
        AddText("flank!", new Vec2(f.X, Ground - f.Y - f.Height - 18), 8, f.Color);
        return true;
    }
}
