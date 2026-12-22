namespace StickmanBattles.Core;

/// <summary>Draws the game with procedural stickman poses.</summary>
public static partial class Painter
{
    private static readonly Rgba Halo = new(255, 255, 255, 150);
    private static readonly Rgba Steel = new(185, 192, 205);
    private static readonly Rgba DarkSteel = new(80, 85, 98);
    private static readonly Rgba Wood = new(125, 80, 40);
    private static readonly Rgba StringCol = new(235, 235, 225);
    private static readonly Rgba Ink = new(60, 60, 70);
    private static readonly Rgba Gold = new(240, 190, 20);

    public static void Draw(Game g, ICanvas c, bool hud = true)
    {
        if (g.Shake > 0.01f && !g.Settings.ClassicLook)
        {
            float s = g.Shake * 14;
            c = new ScaledCanvas(c, default, 1, new Vec2(MathF.Sin(g.Time * 71) * s, MathF.Cos(g.Time * 53) * s * 0.6f));
        }
        DrawBackdrop(g, c);
        DrawSky(g, c);
        foreach (var p in g.Platforms) if (p.Drawn) DrawPlatform(g, c, p);
        DrawGroundCover(g, c);
        DrawVillages(g, c);
        foreach (var fort in g.Forts) DrawFort(g, c, fort);
        if (g.StartRaidOn) DrawStartTarget(g, c);
        foreach (var h in g.Helpers) if (h.Kind is HelperKind.Ship or HelperKind.Longship) DrawHelper(g, c, h);
        foreach (var e in g.Siege) DrawSiege(g, c, e);
        foreach (var l in g.Ladders) DrawLadder(g, c, l);
        foreach (var b in g.Barricades) DrawBarricade(g, c, b);
        DrawLanternGlow(g, c);
        if (g.Settings.Forts) DrawKingsBanner(g, c);

        foreach (var f in g.Fighters)
        {
            if (f.State == FState.Entering && (f.X < -20 || f.X > g.Width + 20)) continue;
            float a = FighterAlpha(f);
            float x = f.Ragdoll != null ? f.Ragdoll.Center.X : f.X;
            float floor = g.Ground - g.SupportAt(x, f.Ragdoll != null ? g.Ground - f.Ragdoll.Center.Y : f.Y);
            var shadow = g.Mode == GameMode.Teams && g.Tournament == null && !f.IsBoss
                ? (f.Team == 0 ? new Rgba(220, 40, 40, (byte)(110 * a)) : new Rgba(40, 90, 230, (byte)(110 * a)))
                : new Rgba(0, 0, 0, (byte)(60 * a));
            float lift = Math.Max(0, (g.Ground - floor) - (g.Ground - (g.Ground - f.Y))) ;
            float shrink = f.Airborne ? Math.Max(0.4f, 1 - (f.Y - g.SupportAt(f.X, f.Y)) / 200) : 1;
            _ = lift;
            c.FillEllipse(new Vec2(x, floor + 1), (g.Mode == GameMode.Teams ? 15 : 13) * f.Size * shrink, 2.8f * f.Size * shrink, shadow);
        }

        foreach (var s in g.Stuck) DrawStuck(c, s);
        foreach (var pk in g.Pickups) DrawPickup(c, pk);
        foreach (var s in g.Strikes) if (!s.Fired) DrawStrike(g, c, s);
        foreach (var a in g.Animals) DrawAnimal(g, c, a);
        foreach (var h in g.Helpers) if (h.Kind is HelperKind.Boar or HelperKind.Monk or HelperKind.Tank) DrawHelper(g, c, h);
        foreach (var f in g.Fighters) if (!f.Alive) DrawFighter(g, c, f);
        foreach (var f in g.Fighters) if (f.Alive) { DrawFighter(g, c, f); DrawLantern(g, c, f); }
        foreach (var p in g.Projectiles) DrawProjectile(c, p, g.Time);
        if (g.Saucer is { } ufo) DrawSaucer(g, c, ufo);
        foreach (var pl in g.Planes) DrawPlane(g, c, pl);
        if (g.TimeRiftLeft > 0) DrawRift(g, c);
        foreach (var s in g.Strikes) if (s.Fired) DrawStrike(g, c, s);

        bool rich = c.Rich && !g.Settings.ClassicLook;
        foreach (var p in g.Particles)
        {
            float pa = MathUtil.Clamp01(p.Life / p.MaxLife * 1.5f);
            if (rich && p.Color.R + p.Color.G > 400)
            {
                // sparks, embers and flames glow and add up
                c.Additive(true);
                c.Glow(p.Pos, p.Size * 4.5f, p.Color.WithAlpha(pa * 0.45f));
                c.FillCircle(p.Pos, p.Size * 0.8f, p.Color.Lighter(0.5f).WithAlpha(pa));
                c.Additive(false);
            }
            else c.FillCircle(p.Pos, p.Size, p.Color.WithAlpha(pa));
        }
        foreach (var r in g.Rings)
        {
            float t = 1 - r.Life / r.MaxLife;
            if (rich && t < 0.35f)
            {
                c.Additive(true);
                c.Glow(r.Pos, r.Size * 0.9f, new Rgba(255, 240, 200, (byte)(110 * (1 - t / 0.35f))));
                c.Additive(false);
            }
            c.Circle(r.Pos, r.Size * MathUtil.EaseOut(t), r.Color.WithAlpha((1 - t) * 0.8f), 2.5f * (1 - t) + 0.5f);
        }
        DrawWeather(g, c);

        if (hud) foreach (var f in g.Fighters) if (f.Alive && f.State != FState.Waiting) DrawHud(g, c, f);

        foreach (var t in g.Texts)
        {
            float a = MathUtil.Clamp01(t.Life / t.MaxLife * 2f);
            float pop = 1 + 0.4f * MathUtil.Clamp01((t.Life - t.MaxLife + 0.12f) / 0.12f);
            c.Text(t.Text, t.Pos, t.Size * pop, t.Color.WithAlpha(a), true);
        }

        foreach (var sp in g.Speeches) DrawSpeech(g, c, sp, hud);

        if (hud)
        {
            if (g.Tournament != null) DrawBracket(g, c, g.Tournament);
            else DrawScoreboard(g, c);
            DrawCommentary(g, c);
            DrawAgeBanner(g, c);
            DrawReplay(g, c);
            if (g.SuddenDeathOn) c.Text("SUDDEN DEATH", new Vec2(g.Width / 2, 10), 9, new Rgba(200, 30, 30, (byte)(170 + 80 * MathF.Sin(g.Time * 6))), true);
        }
        if (g.Settings.ShowLeaderboard) DrawLeaderboard(g, c);
    }

    private static float FighterAlpha(Fighter f) =>
        f.State == FState.Dead ? MathUtil.Clamp01(1 - (f.DeathTime - 1.6f) / 0.8f) : 1f;

    // ---------------------------------------------------------------- stickman

    /// <summary>Roughly how far a weapon's business end is from the hand (for swing trails).</summary>
    public static float BladeLength(WeaponDef w) => w.Shape switch
    {
        WeaponShape.Dagger => 15, WeaponShape.Sword => 27, WeaponShape.Longsword => 37, WeaponShape.Katana => 32,
        WeaponShape.Rapier => 34, WeaponShape.Scimitar => 28, WeaponShape.Mace => 24, WeaponShape.Axe => 26,
        WeaponShape.Warhammer => 30, WeaponShape.Nunchaku => 18, WeaponShape.Flail => 30, WeaponShape.Whip => 45,
        WeaponShape.Club => 27, WeaponShape.SteamHammer => 34, WeaponShape.PlasmaBlade => 38, WeaponShape.PlasmaStaff => 40,
        _ when w.Polearm => 46,
        _ => Math.Clamp(w.Reach * 0.5f, 14, 46),
    };

    internal struct Pose
    {
        public float Lean;       // torso tilt, radians, + = forward
        public float Crouch;     // 0..1
        public float ArmFront;   // facing-space angle: 0 forward, -pi/2 up, +pi/2 down
        public float WeaponAng;
        public float ArmBack;
        public float Kick;       // 0..1 leg extension
        public float BodyRot;    // whole-body rotation (rolls, falls)
        public bool RotAboutFeet;
        public float Draw;       // bow draw 0..1
        public float Tuck;       // 0..1 knees pulled up (in the air)
        public float Lunge;      // 0..1 front foot driven forward
        public float Bob;        // hip bob, px (breathing, bouncing)
        public float Stance;     // extra foot spread, px
        // v6.2
        public float HeadTilt;   // the head snapping forward (+) or back on the neck, radians
        public float HipShift;   // hips pushed forward (+) or back over the feet, px
        public float FootLift;   // front foot off the ground, px
    }

    /// <summary>Wind-up arm/weapon angles, then where the strike ends, for each swing variant.</summary>
    private static (float WindArm, float WindWpn, float EndArm, float EndWpn) SwingArc(int v) => v switch
    {
        1 => (2.65f, 3.45f, 0.2f, 0.05f + MathF.Tau),           // flat cut: drawn back low, the blade arcs over and level
        2 => (1.5f, 2.5f, -1.25f, -1.7f),                       // rising cut: low behind, up through
        4 => (-2.3f, -2.6f, 0.9f + MathF.Tau, 0.7f + MathF.Tau), // whirlwind: a full overhead windmill
        5 => (-2.5f, -2.9f, 1.25f, 1.5f),                       // finishing blow: high overhead, straight down at the ground
        _ => (-2.3f, -2.6f, 0.9f, 0.7f),                        // overhead chop
    };

    private static Pose ComputePose(Game g, Fighter f)
    {
        var w = f.Weapon;
        float t = f.StateDur > 0 ? MathUtil.Clamp01(f.StateTime / f.StateDur) : 0;
        // Blows connect on the first frame of a strike; show the weapon well into its arc once it has.
        if (f.State == FState.Strike && f.HitLanded && !f.IsKick) t = Math.Max(t, 0.65f);
        var p = new Pose { ArmBack = 0.9f + MathF.Sin(f.WalkPhase) * 0.35f };

        // idle grip
        float idleA, idleW;
        if (w.Magic) { idleA = 0.7f; idleW = -1.3f; }
        else if (w.Thrown) { idleA = 0.9f; idleW = -0.6f; }
        else if (w.Ranged) { idleA = 0.9f; idleW = 0.55f; }
        else if (w.Thrust) { idleA = 0.35f; idleW = -0.15f; }
        else if (w.Shape is WeaponShape.Whip or WeaponShape.Flail or WeaponShape.Nunchaku) { idleA = 0.7f; idleW = -0.5f; }
        else if (w.Polearm) { idleA = 0.5f; idleW = -1.25f; }
        else { idleA = 0.6f; idleW = -1.0f; }
        p.ArmFront = idleA; p.WeaponAng = idleW;
        if (f.Shield != null) p.ArmBack = 0.75f;
        p.Lean = f.State == FState.Idle && Math.Abs(f.WalkVX) > 1 ? 0.12f * Math.Sign(f.WalkVX) * f.Facing : 0.04f;
        var style = g.StyleOf(f);
        bool squaredUp = false;
        // gentle breathing, so nobody stands frozen
        p.Bob = MathF.Sin(g.Time * 2.6f + f.X * 0.05f) * 0.7f;
        if (f.State == FState.Idle && !w.Ranged && !w.Magic && f.Target is { Alive: true } foe && Math.Abs(foe.X - f.X) < 260 && !f.Airborne)
        {
            // squared up to an opponent: each style has its own guard
            float ph = g.Time + f.X * 0.013f;
            switch (style)
            {
                case FightStyle.Duelist:
                    p.Crouch = 0.18f; p.Stance = 3; p.ArmFront = 0.25f; p.WeaponAng = w.Polearm ? -0.5f : -0.75f; p.Lean = 0.06f;
                    break;
                case FightStyle.Brawler:
                    p.Bob = -MathF.Abs(MathF.Sin(ph * 6.5f)) * 2.2f; p.Crouch = 0.22f; p.Stance = 2; p.Lean = 0.14f;
                    p.ArmFront = -0.35f; p.WeaponAng = -1.3f; if (f.Shield == null) p.ArmBack = -0.55f;
                    break;
                case FightStyle.Fencer:
                    p.Crouch = 0.35f; p.Stance = 7; p.Lean = -0.03f; p.ArmFront = 0.05f; p.WeaponAng = w.Polearm ? -0.2f : -0.12f;
                    if (f.Shield == null && !w.TwoHanded) p.ArmBack = -2.2f;
                    break;
                case FightStyle.Berserker:
                    p.Crouch = 0.12f; p.Stance = 4; p.Lean = 0.18f; p.ArmFront = -1.9f; p.WeaponAng = -2.35f;
                    p.Bob = MathF.Sin(ph * 4f) * 1.4f;
                    break;
                case FightStyle.Guardian:
                    p.Crouch = 0.4f; p.Stance = 5; p.Lean = 0.02f; p.ArmFront = 0.55f; p.WeaponAng = -0.45f;
                    if (f.Shield != null) p.ArmBack = 0.05f;
                    break;
                case FightStyle.Acrobat:
                    float hop = MathF.Abs(MathF.Sin(ph * 5f));
                    p.Bob = -hop * 4.5f; p.Crouch = 0.35f * (1 - hop); p.Lean = 0.1f; p.ArmFront = 0.4f; p.WeaponAng = -0.9f;
                    if (f.Shield == null) p.ArmBack = -0.9f;
                    break;
            }
            idleA = p.ArmFront; idleW = p.WeaponAng;
            squaredUp = true;
        }
        bool smooth = g.Settings.SmoothAnimation;
        if (smooth && f.State is FState.Idle or FState.Entering) NaturalStance(g, f, squaredUp, ref p);
        int v = f.SwingVariant;

        // Ranged and thrown weapons are "aimed" during the attack.
        bool shot = w.Ranged && f.Attack is not (AttackKind.Kick or AttackKind.Bash);
        bool kick = f.IsKick && f.State is FState.Windup or FState.Strike or FState.Recover;
        switch (f.State)
        {
            case FState.Windup when kick:
                p.Kick = MathUtil.EaseOut(t) * 0.35f; p.Lean = -0.15f; break;
            case FState.Strike when kick:
                p.Kick = 0.35f + 0.65f * MathUtil.EaseOut(t); p.Lean = -0.3f; break;
            case FState.Recover when kick:
                p.Kick = 1 - MathUtil.EaseOut(t); p.Lean = -0.3f * (1 - t); break;

            // no shield: ram the butt of the gun (or the staff) into them
            case FState.Windup when f.Attack == AttackKind.Bash && f.Shield == null:
                p.ArmFront = MathUtil.Lerp(idleA, 1.2f, MathUtil.EaseOut(t)); p.WeaponAng = MathUtil.Lerp(idleW, 0.2f, MathUtil.EaseOut(t)); p.Lean = -0.15f; break;
            case FState.Strike when f.Attack == AttackKind.Bash && f.Shield == null:
                p.ArmFront = MathUtil.Lerp(1.2f, -0.6f, MathUtil.EaseOut(t)); p.WeaponAng = MathUtil.Lerp(0.2f, -0.9f, MathUtil.EaseOut(t)); p.Lean = 0.35f; p.Lunge = MathUtil.EaseOut(t); break;
            case FState.Recover when f.Attack == AttackKind.Bash && f.Shield == null:
                p.ArmFront = MathUtil.Lerp(-0.6f, idleA, MathUtil.EaseOut(t)); p.WeaponAng = MathUtil.Lerp(-0.9f, idleW, MathUtil.EaseOut(t)); p.Lean = 0.35f * (1 - t); p.Lunge = 1 - t; break;
            case FState.Windup when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(0.75f, 1.7f, MathUtil.EaseOut(t)); p.Lean = -0.1f; break;
            case FState.Strike when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(1.7f, -0.1f, MathUtil.EaseOut(t)); p.Lean = 0.35f; break;
            case FState.Recover when f.Attack == AttackKind.Bash:
                p.ArmBack = MathUtil.Lerp(-0.1f, 0.75f, MathUtil.EaseOut(t)); p.Lean = 0.35f * (1 - t); break;
            case FState.Windup when f.Attack == AttackKind.Leap:
            {
                float e = MathUtil.EaseOut(t);
                p.Crouch = 0.9f * e; p.Lean = 0.2f * e;
                p.ArmFront = MathUtil.Lerp(idleA, -1.6f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.2f, e);
                break;
            }
            case FState.Leap:
                p.Tuck = MathF.Sin(MathF.PI * t); p.Lean = 0.15f;
                p.ArmFront = -2.3f; p.WeaponAng = w.Thrust ? -0.6f : -2.6f; p.ArmBack = -1.2f;
                break;

            // v6.2: melee swings with weight behind them
            case FState.Windup or FState.Strike or FState.Recover when smooth && !shot && w.Shape != WeaponShape.Whip:
                WeightySwing(f, t, idleA, idleW, ref p);
                break;

            case FState.Windup:
            {
                float e = MathUtil.EaseOut(t);
                if (f.Attack == AttackKind.Heavy) { p.Crouch = 0.3f * e; e = Math.Min(1.15f, e * 1.15f); }
                if (shot && w.Special == WeaponSpecial.Lightning) { p.ArmFront = MathUtil.Lerp(idleA, -1.5f, e); p.WeaponAng = MathUtil.Lerp(idleW, -1.45f, e); p.ArmBack = -1.4f * e; }
                else if (shot && w.Thrown) { p.ArmFront = MathUtil.Lerp(idleA, -2.4f, e); p.WeaponAng = MathUtil.Lerp(idleW, -2.8f, e); p.Lean = -0.15f * e; }
                else if (shot) { p.ArmFront = MathUtil.Lerp(idleA, f.AimAngle, e); p.WeaponAng = MathUtil.Lerp(idleW, f.AimAngle, e); p.Draw = e; }
                else if (w.Thrust || v == 3) { p.ArmFront = MathUtil.Lerp(idleA, 1.9f, e); p.WeaponAng = -0.1f; p.Lean = -0.1f * e; p.Crouch = Math.Max(p.Crouch, 0.25f * e); }
                else
                {
                    var (wa, ww, _, _) = SwingArc(v);
                    p.ArmFront = MathUtil.Lerp(idleA, wa, e); p.WeaponAng = MathUtil.Lerp(idleW, ww, e);
                    p.Lean = (v == 1 ? -0.2f : -0.12f) * e;
                    if (v == 2 || v == 4) p.Crouch = Math.Max(p.Crouch, 0.35f * e);
                    if (v == 5) { p.Lean = -0.2f * e; p.Stance = 4; }
                }
                break;
            }
            case FState.Strike:
            {
                float e = MathUtil.EaseIn(t) * 0.4f + MathUtil.EaseOut(t) * 0.6f;
                if (shot && w.Special == WeaponSpecial.Lightning) { p.ArmFront = -1.5f; p.WeaponAng = -1.45f; p.ArmBack = -1.4f; }
                else if (shot && w.Thrown) { p.ArmFront = 0.3f; p.WeaponAng = 0.4f; p.Lean = 0.2f; }
                else if (shot) { p.ArmFront = f.AimAngle - 0.15f; p.WeaponAng = f.AimAngle - 0.2f; }
                else if (w.Thrust || v == 3) { p.ArmFront = MathUtil.Lerp(1.9f, -0.1f, e); p.WeaponAng = 0; p.Lean = 0.3f * e; p.Lunge = e; }
                else if (w.Shape == WeaponShape.Whip) { p.ArmFront = MathUtil.Lerp(-2.3f, 0.1f, e); p.WeaponAng = MathUtil.Lerp(-2.6f, 0f, e); p.Lean = 0.2f * e; }
                else
                {
                    var (wa, ww, sa, sw) = SwingArc(v);
                    p.ArmFront = MathUtil.Lerp(wa, sa, e); p.WeaponAng = MathUtil.Lerp(ww, sw, e);
                    p.Lean = (v == 2 ? 0.05f : 0.28f) * e; p.Lunge = v == 1 ? 0.5f * e : 0.3f * e;
                    if (v == 2) p.Crouch = 0.35f * (1 - e);
                    if (v == 4) p.Crouch = 0.3f;
                    if (v == 5) { p.Crouch = 0.55f * e; p.Lean = 0.45f * e; p.Lunge = 0.6f * e; p.Stance = 5; }
                }
                break;
            }
            case FState.Recover:
            {
                float e = MathUtil.EaseOut(t);
                if (shot && (w.Thrown || w.Magic)) { p.ArmFront = MathUtil.Lerp(0.3f, idleA, e); p.WeaponAng = MathUtil.Lerp(0.4f, idleW, e); }
                else if (shot) { p.ArmFront = MathUtil.Lerp(f.AimAngle, idleA, e); p.WeaponAng = MathUtil.Lerp(f.AimAngle, idleW, e); }
                else if (w.Thrust || v == 3) { p.ArmFront = MathUtil.Lerp(-0.1f, idleA, e); p.WeaponAng = MathUtil.Lerp(0, idleW, e); p.Lean = 0.3f * (1 - e); p.Lunge = 1 - e; }
                else
                {
                    var (_, _, sa, sw) = SwingArc(v);
                    sa = MathF.IEEERemainder(sa, MathF.Tau); sw = MathF.IEEERemainder(sw, MathF.Tau);   // back into -pi..pi after a full turn
                    p.ArmFront = MathUtil.Lerp(sa, idleA, e); p.WeaponAng = MathUtil.Lerp(sw, idleW, e);
                    p.Lean = 0.25f * (1 - e); p.Lunge = (v == 1 ? 0.5f : 0.3f) * (1 - e);
                }
                break;
            }
            case FState.Block:
                p.ArmFront = -0.35f; p.WeaponAng = w.Ranged ? -1.2f : -1.55f; p.Crouch = 0.25f; p.Lean = -0.05f;
                if (f.Shield != null) { p.ArmBack = -0.05f; p.ArmFront = 0.5f; p.WeaponAng = -0.9f; }
                break;
            case FState.Dodge when f.Rolling:
                p.Crouch = 0.7f; p.ArmFront = 0.4f; p.WeaponAng = 0.2f;
                p.BodyRot = f.DodgeDir * f.Facing * MathF.Tau * MathUtil.EaseOut(t);
                break;
            case FState.Dodge when f.Ducking:
                // drop low, weapon up over the head
                p.Crouch = 0.85f * MathF.Min(1, t * 5); p.Lean = 0.3f; p.ArmFront = -1.3f; p.WeaponAng = w.Ranged ? -0.4f : -0.15f;
                break;
            case FState.Dodge:
                // quick hop back: lean away, knees up a little
                p.Lean = -0.25f; p.Crouch = 0.2f; p.Tuck = 0.35f * MathF.Sin(MathF.PI * t);
                p.ArmFront = 0.1f; p.WeaponAng = -0.9f;
                break;
            case FState.Stunned:
                p.ArmFront = -2.0f + MathF.Sin(f.StateTime * 18) * 0.5f; p.WeaponAng = p.ArmFront - 0.4f;
                p.ArmBack = -1.8f + MathF.Cos(f.StateTime * 18) * 0.5f; p.Lean = -0.3f;
                break;
            case FState.Hurt:
                p.Lean = -0.35f * (1 - t); p.ArmFront = 1.0f; p.WeaponAng = 0.6f; p.Crouch = 0.15f;
                break;
            case FState.Victory:
                p.ArmFront = -1.8f; p.WeaponAng = w.Ranged ? -1.4f : -1.6f; p.ArmBack = -1.6f;
                break;
            case FState.Grabbed:
                p.ArmFront = -2.0f + MathF.Sin(f.StateTime * 14) * 0.6f; p.WeaponAng = p.ArmFront - 0.4f;
                p.ArmBack = -1.6f + MathF.Cos(f.StateTime * 14) * 0.6f; p.Tuck = 0.3f + 0.3f * MathF.Sin(f.StateTime * 9);
                break;
            case FState.Thrown:
                p.BodyRot = f.Facing * f.StateTime * 11; p.Tuck = 0.8f; p.ArmFront = -1.5f; p.ArmBack = -1.5f; p.WeaponAng = -1.2f;
                break;
            case FState.Dead:
                p.BodyRot = -f.Facing * MathF.PI / 2 * MathUtil.EaseOut(f.DeathTime * 2.5f);
                p.RotAboutFeet = true; p.ArmFront = 1.6f; p.WeaponAng = 1.8f; p.ArmBack = -2.4f;
                break;
        }
        if (f.Binding && f.State == FState.Block)
        {
            // blades locked: both lean in, weapons crossed high, legs braced, shaking with the strain
            float strain = MathF.Sin(g.Time * 31 + f.X) * 0.05f;
            p.ArmFront = -0.75f + strain; p.WeaponAng = -1.25f + strain; p.Lean = 0.32f + strain; p.Crouch = 0.35f; p.Stance = 6; p.Lunge = 0.35f;
            if (f.Shield == null && !w.TwoHanded) p.ArmBack = -0.5f;   // free hand on the blade's back
        }
        else if (f.KnockedDown && f.State == FState.Stunned)
        {
            // flat on the back, then a scramble back up
            float down = MathUtil.Clamp01(f.StateTime / 0.18f);
            float up = MathUtil.Clamp01((t - 0.62f) / 0.38f);
            p.BodyRot = -f.Facing * MathF.PI / 2 * MathUtil.EaseOut(down) * (1 - MathUtil.EaseOut(up));
            p.RotAboutFeet = true; p.Crouch = 0.5f * up + 0.2f; p.ArmFront = 1.3f - up; p.WeaponAng = 1.4f - 2.2f * up; p.ArmBack = -2.0f + 2.6f * up;
            p.Tuck = 0.25f * (1 - up);
        }
        if (f.Alien == AlienKind.Raptor && f.State != FState.Dead) p.Lean += 0.55f;
        else if (f.Alien == AlienKind.Bug && f.State != FState.Dead) p.Lean += 0.25f;
        if (f.Airborne && f.State is not (FState.Thrown or FState.Leap or FState.Dead or FState.Grabbed))
        {
            p.Tuck = Math.Max(p.Tuck, f.VY > 0 ? 0.55f : 0.3f);
            if (f.State == FState.Idle) { p.ArmBack = -1.0f; p.ArmFront = Math.Min(p.ArmFront, -0.3f); }
        }
        if (f.ClimbTop >= 0 && f.State == FState.Idle)
        {
            // hand over hand up the side of a window
            float c = MathF.Sin(f.Y * 0.09f);
            p.ArmFront = -2.2f + 0.45f * c; p.ArmBack = -2.2f - 0.45f * c; p.WeaponAng = -2.6f;
            p.Tuck = 0.25f + 0.25f * MathF.Abs(c); p.Lean = 0.12f; p.Crouch = 0.2f;
        }
        return p;
    }

    /// <summary>Where every joint of a fighter is right now (screen coordinates).</summary>
    public static Skeleton ComputeSkeleton(Game g, Fighter f)
    {
        bool smooth = f.Motion.Ready && g.Settings.SmoothAnimation;
        var p = smooth ? f.Motion.Shown : ComputePose(g, f);
        float k = f.Size;
        int dir = f.Facing;
        float gy = g.Ground - f.Y;
        bool riding = f.Horse != null && f.State != FState.Dead;
        if (riding) { gy -= (f.Jeep ? 7 : Fighter.SaddleHeight) * k; p.Crouch = 0.4f; p.Tuck = 0; p.Kick = 0; p.Lunge = 0; p.Stance = 0; p.HipShift = 0; if (f.ChargeMode == 1) p.Lean += 0.35f; }
        Vec2 F(float angle, float len) => new(MathF.Cos(angle) * len * k * dir, MathF.Sin(angle) * len * k);

        var hip = new Vec2(f.X + dir * p.Lunge * 4 * k, gy - (30 - 9 * p.Crouch - 4 * p.Lunge - p.Bob) * k);
        Vec2 stepF = default, stepB = default;
        bool stepped = smooth && !riding;
        if (stepped)
        {
            PlaceLegs(f, f.Motion, p, out float hx, out float hy, out stepF, out stepB);
            hip = new Vec2(f.X + dir * hx * k, gy - hy * k);
            if (f.Motion.Trembling) hip += new Vec2(MathF.Sin(g.Time * 190) * 1.3f * k, 0);   // shuddering at the moment of impact
        }
        var neck = hip + new Vec2(MathF.Sin(p.Lean) * 26 * k * dir, -MathF.Cos(p.Lean) * 26 * k);
        var head = neck + new Vec2(MathF.Sin(p.Lean + p.HeadTilt) * 9 * k * dir, -MathF.Cos(p.Lean + p.HeadTilt) * 9 * k);
        var shoulder = neck + (hip - neck).Normalized * 4 * k;

        // legs: IK toward foot targets on the ground
        bool moving = Math.Abs(f.WalkVX) > 1 && !f.Airborne;
        float swing = moving ? MathF.Sin(f.WalkPhase) : 0;
        float stance = (7 + 4 * p.Crouch + p.Stance) * k;
        float limp = f.LegHurt > 0 && moving ? 0.45f : 1f;   // v6: a hurt leg barely leaves the ground
        var footF = new Vec2(hip.X + dir * (stance + swing * 9 * k * limp + p.Lunge * 11 * k), gy - (moving ? Math.Max(0, MathF.Sin(f.WalkPhase)) * 4 * k * limp : 0));
        var footB = new Vec2(hip.X - dir * ((stance + swing * 9 * k) * 0.9f + p.Lunge * 7 * k), gy - (moving ? Math.Max(0, -MathF.Sin(f.WalkPhase)) * 4 * k : 0));
        if (stepped)
        {
            footF = new Vec2(f.X + dir * stepF.X * k, gy - stepF.Y * k);
            footB = new Vec2(f.X + dir * stepB.X * k, gy - stepB.Y * k);
        }
        if (p.Tuck > 0)
        {
            footF = Vec2.Lerp(footF, hip + new Vec2(dir * 10 * k, 14 * k), p.Tuck);
            footB = Vec2.Lerp(footB, hip + new Vec2(-dir * 6 * k, 16 * k), p.Tuck);
        }
        if (p.Kick > 0) footF = Vec2.Lerp(footF, hip + new Vec2(dir * 29 * k, -2 * k), p.Kick);
        if (riding)
        {
            // legs either side of the saddle, feet in the stirrups
            footF = hip + new Vec2(dir * 7 * k, 17 * k);
            footB = hip + new Vec2(dir * 3 * k, 16 * k);
        }
        var kneeF = Knee(hip, footF, dir, 15 * k);
        var kneeB = Knee(hip, footB, dir, 15 * k);

        var elbowF = shoulder + F(p.ArmFront + 0.35f, 11);
        var handF = elbowF + F(p.ArmFront - 0.35f, 11);
        if (smooth && p.BodyRot == 0 && !f.Weapon.Ranged && !f.Airborne && f.State is FState.Strike or FState.Recover or FState.Hurt or FState.Idle)
            p.WeaponAng = ClearOfGround(p.WeaponAng, (gy - handF.Y) / k, BladeLength(f.Weapon));
        var wdir = new Vec2(MathF.Cos(p.WeaponAng) * dir, MathF.Sin(p.WeaponAng));

        Vec2 elbowB, handB;
        var w = f.Weapon;
        if (w.TwoHanded && f.State != FState.Stunned && f.State != FState.Dead)
        {
            handB = w.Polearm ? handF - wdir * 11 * k
                : w.Magic ? handF - wdir * 9 * k
                : handF + wdir * (w.Ranged ? 9 : 6) * k;
            if (w.Shape == WeaponShape.Bow) handB = handF - wdir * (5 + 10 * p.Draw) * k;
            elbowB = Vec2.Lerp(shoulder, handB, 0.5f) + new Vec2(0, 4 * k);
        }
        else
        {
            elbowB = shoulder + F(p.ArmBack + 0.35f, 11);
            handB = elbowB + F(p.ArmBack - 0.35f, 11);
        }

        var s = new Skeleton
        {
            Head = head, Neck = neck, Shoulder = shoulder, Hip = hip, KneeF = kneeF, FootF = footF, KneeB = kneeB, FootB = footB,
            ElbowF = elbowF, HandF = handF, ElbowB = elbowB, HandB = handB, WeaponDir = wdir, BodyRot = p.BodyRot, Draw = p.Draw,
        };
        if (p.BodyRot != 0)
        {
            // whole-body rotation (rolls and falls)
            var pivot = p.RotAboutFeet ? new Vec2(f.X, gy) : new Vec2(f.X, gy - 22 * k);
            for (int i = 0; i < Skeleton.Count; i++) s[i] = pivot + (s[i] - pivot).Rotate(p.BodyRot);
            s.WeaponDir = wdir.Rotate(p.BodyRot);
        }
        if (smooth && f.Motion.TurnTime < 0.12f)
        {
            // turning round: narrow for a moment as they come about, rather than flipping like a card
            float wide = MathUtil.Lerp(0.2f, 1, EaseInOut(f.Motion.TurnTime / 0.12f));
            for (int i = 0; i < Skeleton.Count; i++) s[i] = new Vec2(f.X + (s[i].X - f.X) * wide, s[i].Y);
            s.WeaponDir = new Vec2(s.WeaponDir.X * wide, s.WeaponDir.Y).Normalized;
        }
        return s;
    }

    // matches Skeleton.Bones: back thigh, back shin, front thigh, front shin, torso, back upper arm, back forearm,
    // front upper arm, front forearm, neck
    private static readonly float[] BoneWidth = { 3.4f, 2.8f, 3.5f, 2.9f, 4.1f, 3.0f, 2.5f, 3.1f, 2.6f, 3.0f };

    // ---------------------------------------------------------------- v5 look: shaded, lit, outlined

    /// <summary>Light comes from above and a little behind the viewer's left, like a desk lamp.</summary>
    private static readonly Vec2 LightDir = new Vec2(-0.45f, -0.89f);

    /// <summary>A tapered capsule (rounded at both ends) from a (radius ra) to b (radius rb).</summary>
    private static Vec2[] Capsule(Vec2 a, Vec2 b, float ra, float rb)
    {
        var d = b - a; float len = d.Length;
        var u = len > 0.01f ? d / len : new Vec2(1, 0);
        var n = new Vec2(-u.Y, u.X);
        const int seg = 5;
        var pts = new Vec2[(seg + 1) * 2];
        int i = 0;
        for (int j = 0; j <= seg; j++) { float t = MathF.PI * j / seg; pts[i++] = b + (n * MathF.Cos(t) + u * MathF.Sin(t)) * rb; }
        for (int j = 0; j <= seg; j++) { float t = MathF.PI * j / seg; pts[i++] = a + (n * -MathF.Cos(t) - u * MathF.Sin(t)) * ra; }
        return pts;
    }

    /// <summary>The v5 body: a dark outline, then each limb shaded across its width with a rim of light on the lit side.</summary>
    private static void DrawBodyV5(Game g, ICanvas c, Fighter f, Skeleton s, float k, float alpha, bool noLegs, bool metal)
    {
        var ink = new Rgba(18, 14, 30, (byte)(150 * alpha));
        var baseCol = f.Color;
        var outlines = new Vec2[Skeleton.Bones.Length][];
        // order: far limbs, torso and near leg, near arm on top
        int[] order = { 0, 1, 5, 6, 4, 9, 2, 3, 7, 8 };
        foreach (int i in order)
        {
            if (noLegs && i < 4) continue;
            var (a, b) = Skeleton.Bones[i];
            float w = BoneWidth[i] * k * 0.62f;
            float taper = i == 4 ? 0.82f : 0.74f;
            outlines[i] = Capsule(s[a], s[b], w + 0.9f * k, w * taper + 0.9f * k);
        }
        foreach (int i in order) if (outlines[i] != null) c.FillPolygon(outlines[i], ink);
        foreach (int i in order)
        {
            if (noLegs && i < 4) continue;
            var (a, b) = Skeleton.Bones[i];
            bool back = i is 0 or 1 or 5 or 6;
            float w = BoneWidth[i] * k * 0.62f;
            float taper = i == 4 ? 0.82f : 0.74f;
            var col = back ? baseCol.Darker(0.62f) : baseCol;
            var shape = Capsule(s[a], s[b], w, w * taper);
            // shade across the limb: lit side brighter
            var d = (s[b] - s[a]); var n = d.Length > 0.01f ? new Vec2(-d.Y, d.X) / d.Length : new Vec2(1, 0);
            if (n.X * LightDir.X + n.Y * LightDir.Y < 0) n = n * -1;   // n now points toward the light
            var mid = (s[a] + s[b]) * 0.5f;
            var hi = metal ? col.Lighter(0.55f) : col.Lighter(back ? 0.12f : 0.32f);
            var lo = col.Darker(back ? 0.7f : 0.6f);
            c.FillPolygonGradient(shape, mid + n * w, hi.WithAlpha(alpha), mid - n * w, lo.WithAlpha(alpha));
            if (!back)
            {
                // rim light along the lit edge
                var rim = new Rgba(255, 236, 200, (byte)((metal ? 170 : 120) * alpha));
                c.Line(s[a] + n * w * 0.55f, s[b] + n * w * taper * 0.55f, rim, Math.Max(0.6f, 0.55f * k));
            }
        }
        // joints: knees and elbows get a little round cap so the limbs read as one piece
        var joint = baseCol.Lighter(0.1f).WithAlpha(alpha);
        if (!noLegs) c.FillCircle(s[Skeleton.Bones[2].Item2], BoneWidth[3] * k * 0.5f, joint);
        c.FillCircle(s[Skeleton.Bones[7].Item2], BoneWidth[8] * k * 0.5f, joint);
        c.FillCircle(s.HandF, 2.0f * k, baseCol.Lighter(0.15f).WithAlpha(alpha));
        c.FillCircle(s.HandB, 1.8f * k, baseCol.Darker(0.6f).WithAlpha(alpha));
    }

    /// <summary>A shaded head with a crisp outline and a highlight.</summary>
    private static void DrawHeadV5(ICanvas c, Fighter f, Vec2 head, float k, float alpha)
    {
        float r = 7.2f * k;
        c.FillCircle(head, r + 1.0f * k, new Rgba(18, 14, 30, (byte)(150 * alpha)));
        var col = f.Color;
        c.FillCircleShaded(head, r, head + LightDir * r * 0.55f, col.Lighter(0.55f).WithAlpha(alpha), col.WithAlpha(alpha), col.Darker(0.55f).WithAlpha(alpha));
        c.FillCircle(head + LightDir * r * 0.5f, 1.5f * k, new Rgba(255, 255, 255, (byte)(150 * alpha)));
    }

    /// <summary>The fading swoosh behind a swinging weapon.</summary>
    private static void DrawTrail(ICanvas c, Fighter f, Rgba col, float alpha, float k)
    {
        var tr = f.Trail;
        if (tr.Count < 2 || f.State == FState.Dead) return;
        var tint = new Rgba((byte)((255 + col.R) / 2), (byte)((255 + col.G) / 2), (byte)((255 + col.B) / 2));
        if (c.Rich)
        {
            // v5: a glowing swoosh that adds light where it passes
            c.Additive(true);
            for (int i = 1; i < tr.Count; i++)
            {
                float a = (float)i / (tr.Count - 1);
                if ((tr[i] - tr[i - 1]).Length > 120 * k) continue;
                c.Line(tr[i - 1], tr[i], tint.WithAlpha(alpha * a * 0.35f), (3f + 9f * a) * k);
                c.Line(tr[i - 1], tr[i], new Rgba(255, 255, 255, (byte)(150 * alpha * a)), (1f + 2.2f * a) * k);
            }
            c.Additive(false);
            return;
        }
        for (int i = 1; i < tr.Count; i++)
        {
            float a = (float)i / (tr.Count - 1);
            if ((tr[i] - tr[i - 1]).Length > 120 * k) continue;   // fighter teleported (respawn, throw)
            c.Line(tr[i - 1], tr[i], tint.WithAlpha(alpha * a * 0.55f), (1.5f + 5f * a) * k);
            c.Line(tr[i - 1], tr[i], new Rgba(255, 255, 255, (byte)(170 * alpha * a)), (0.8f + 1.6f * a) * k);
        }
    }

    /// <summary>Robot look: a boxy head with a glowing visor and an antenna, and bolts at the joints.</summary>
    private static void DrawRobotBits(ICanvas c, Fighter f, Skeleton s, Vec2 up, Vec2 fwd, float k, float alpha, Rgba col)
    {
        var metal = Steel.WithAlpha(alpha);
        foreach (var j in new[] { s.KneeF, s.KneeB, s.ElbowF, s.ElbowB, s.Shoulder, s.Hip })
        {
            c.FillCircle(j, 2.3f * k, DarkSteel.WithAlpha(alpha));
            c.FillCircle(j, 1.2f * k, metal);
        }
        var h = s.Head;
        // antenna
        c.Line(h + up * 6 * k, h + up * 11 * k - fwd * 2 * k, DarkSteel.WithAlpha(alpha), 1.3f * k);
        bool blink = f.Alive && ((int)(f.StateTime * 2 + f.X) % 4 == 0);
        c.FillCircle(h + up * 11 * k - fwd * 2 * k, 1.8f * k, blink ? new Rgba(255, 80, 60, (byte)(255 * alpha)) : col);
        // boxy head
        Vec2 P(float fx, float uy) => h + fwd * fx * k + up * uy * k;
        c.FillPolygon(new[] { P(-7.5f, 7), P(7.5f, 7), P(8, -6.5f), P(-7f, -7) }, Halo.WithAlpha(alpha));
        c.FillPolygon(new[] { P(-6.5f, 6), P(6.5f, 6), P(7, -5.5f), P(-6, -6) }, col);
        c.FillPolygon(new[] { P(-6.5f, 6), P(6.5f, 6), P(6.5f, 4), P(-6.5f, 4) }, new Rgba(255, 255, 255, (byte)(60 * alpha)));
        // visor
        var visor = f.State == FState.Dead ? new Rgba(90, 90, 90, (byte)(200 * alpha))
            : f.IsBoss ? new Rgba(255, 70, 50, (byte)(255 * alpha)) : new Rgba(120, 240, 255, (byte)(255 * alpha));
        c.Line(P(0, 1.2f), P(6.6f, 1.2f), DarkSteel.WithAlpha(alpha), 3.6f * k);
        c.Line(P(0.8f, 1.2f), P(6f, 1.2f), visor, 1.8f * k);
        // grille
        c.Line(P(2.5f, -3.2f), P(6f, -3.2f), DarkSteel.WithAlpha(alpha * 0.8f), 0.9f * k);
    }

    // ---------------------------------------------------------------- aliens

    /// <summary>Alien parts that sit behind the body: tails, abdomens, tentacles, blob bodies.</summary>
    private static void DrawAlienBehind(Game g, ICanvas c, Fighter f, Skeleton s, AlienKind kind, Vec2 up, Vec2 fwd, float k, float alpha, Rgba col)
    {
        var halo = Halo.WithAlpha(alpha);
        var dark = col.Darker(0.7f).WithAlpha(alpha);
        int d = f.Facing;
        float t = g.Time + f.X * 0.01f;
        switch (kind)
        {
            case AlienKind.Raptor:
            {
                // a long tail that sways for balance
                var p0 = s.Hip; var pts = new List<Vec2> { p0 };
                for (int i = 1; i <= 5; i++)
                    pts.Add(p0 + new Vec2(-d * i * 7 * k, (i * 1.2f + MathF.Sin(t * 5 + i * 0.8f) * i * 0.8f) * k));
                for (int i = 1; i < pts.Count; i++) c.Line(pts[i - 1], pts[i], halo, (7.5f - i) * k);
                for (int i = 1; i < pts.Count; i++) c.Line(pts[i - 1], pts[i], col, (5.5f - i * 0.9f) * k);
                break;
            }
            case AlienKind.Bug:
            {
                // a segmented abdomen behind the hips, and a second pair of arms
                var ab = s.Hip + new Vec2(-d * 9 * k, 2 * k);
                c.FillEllipse(ab, 10 * k, 6.5f * k, halo);
                c.FillEllipse(ab, 8.6f * k, 5.2f * k, dark);
                for (int i = -1; i <= 1; i++) c.Line(ab + new Vec2(i * 3.5f * k, -4.5f * k), ab + new Vec2(i * 3.5f * k, 4.5f * k), col.Darker(0.5f).WithAlpha(alpha), 0.9f * k);
                var mid = Vec2.Lerp(s.Shoulder, s.Hip, 0.35f);
                float wave = MathF.Sin(t * 14) * 0.4f;
                var e1 = mid + new Vec2(d * (6 + wave * 4) * k, 5 * k); var h1 = e1 + new Vec2(d * 5 * k, -4 * k);
                c.Line(mid, e1, dark, 2 * k); c.Line(e1, h1, dark, 1.8f * k);
                break;
            }
            case AlienKind.Squid:
            {
                // tentacles instead of legs, always curling
                bool moving = Math.Abs(f.WalkVX) > 1;
                for (int j = 0; j < 4; j++)
                {
                    var p = s.Hip; float ox = (j - 1.5f) * 3.5f * k;
                    for (int i = 1; i <= 5; i++)
                    {
                        float sway = MathF.Sin(t * (moving ? 9 : 4) + j * 1.7f + i * 0.9f) * i * 0.9f;
                        var q = s.Hip + new Vec2(ox * (1 + i * 0.25f) + sway * k, i * 6.2f * k);
                        if (q.Y > g.Ground - f.Y) q = new Vec2(q.X + (j - 1.5f) * 2 * k, g.Ground - f.Y);
                        c.Line(p, q, halo, (5.2f - i * 0.6f) * k);
                        c.Line(p, q, j % 2 == 0 ? col : dark, (3.4f - i * 0.5f) * k);
                        p = q;
                    }
                }
                break;
            }
            case AlienKind.Blob:
            {
                // a wobbling jelly body (the arms poke out of it)
                float wob = MathF.Sin(t * 6) * 1.5f;
                var center = new Vec2(f.X, g.Ground - f.Y - (18 + wob * 0.4f) * k);
                c.FillEllipse(center, (17 + wob) * k, (18 - wob) * k, halo);
                c.FillEllipse(center, (15.5f + wob) * k, (16.5f - wob) * k, col.WithAlpha(alpha * 0.92f));
                c.FillEllipse(center + new Vec2(-5 * k, -7 * k), 4 * k, 3 * k, new Rgba(255, 255, 255, (byte)(70 * alpha)));
                // bits floating inside
                c.FillCircle(center + new Vec2(4 * k, 4 * k), 1.6f * k, col.Darker(0.6f).WithAlpha(alpha * 0.7f));
                c.FillCircle(center + new Vec2(-3 * k, 7 * k), 1.1f * k, col.Darker(0.6f).WithAlpha(alpha * 0.7f));
                break;
            }
        }
    }

    /// <summary>Alien heads (and front details) in place of the round stickman head.</summary>
    private static void DrawAlienFront(Game g, ICanvas c, Fighter f, Skeleton s, AlienKind kind, Vec2 up, Vec2 fwd, float k, float alpha, Rgba col)
    {
        var h = s.Head;
        var halo = Halo.WithAlpha(alpha);
        var dark = col.Darker(0.65f).WithAlpha(alpha);
        bool dead = f.State == FState.Dead;
        Vec2 P(float fx, float uy) => h + fwd * fx * k + up * uy * k;
        var black = new Rgba(15, 15, 20, (byte)(240 * alpha));
        float t = g.Time + f.X * 0.01f;
        void Eye(Vec2 at, float r, Rgba iris)
        {
            if (dead) { c.Line(at - new Vec2(r, r), at + new Vec2(r, r), black, 1); c.Line(at - new Vec2(r, -r), at + new Vec2(r, -r), black, 1); return; }
            c.FillCircle(at, r * 1.25f, new Rgba(255, 255, 255, (byte)(240 * alpha)));
            c.FillCircle(at + fwd * r * 0.3f, r * 0.7f, iris);
        }
        switch (kind)
        {
            case AlienKind.Grey:
                c.FillEllipse(P(1, 3), 10.5f * k, 11.5f * k, halo);
                c.FillEllipse(P(1, 3), 9 * k, 10 * k, col.WithAlpha(alpha));
                c.FillEllipse(P(-1, 8), 4 * k, 2.5f * k, new Rgba(255, 255, 255, (byte)(60 * alpha)));
                // big black almond eyes
                c.FillPolygon(new[] { P(1.5f, 2), P(6.5f, 4.5f), P(8, 1.5f), P(4, -0.5f) }, black);
                c.FillCircle(P(6, 3), 0.8f * k, new Rgba(255, 255, 255, (byte)(200 * alpha)));
                break;
            case AlienKind.Blob:
                // two eyes on stalks
                for (int i = 0; i < 2; i++)
                {
                    var stalk = P(i * 4 - 1, 0); var eye = P(i * 5 + MathF.Sin(t * 3 + i) * 1.5f, 9 + i * 2);
                    c.Line(stalk, eye, halo, 3.2f * k); c.Line(stalk, eye, col, 1.6f * k);
                    Eye(eye, 2.2f * k, black);
                }
                c.FillCircle(h, 5 * k, col);
                break;
            case AlienKind.Squid:
                c.FillEllipse(P(-1, 4), 9.5f * k, 10 * k, halo);
                c.FillEllipse(P(-1, 4), 8 * k, 8.8f * k, col);
                for (int i = 0; i < 3; i++) c.FillCircle(P(-5 + i * 3, 9 - i), 1.1f * k, dark);  // spots
                Eye(P(4.5f, 2), 2.4f * k, new Rgba(240, 200, 40, (byte)(255 * alpha)));
                // little face tentacles
                for (int i = 0; i < 3; i++)
                    c.Line(P(3 + i * 1.5f, -3), P(4 + i * 1.5f + MathF.Sin(t * 7 + i) * 1.2f, -8), col, 1.2f * k);
                break;
            case AlienKind.Brute:
                c.FillCircle(h, 8.6f * k, halo);
                c.FillCircle(h, 7.2f * k, col);
                // a crested helmet with a glowing slit
                c.FillPolygon(new[] { P(-7, 1), P(-6, 7), P(0, 9), P(6, 7), P(7.5f, 1) }, new Rgba(70, 75, 90, (byte)(245 * alpha)));
                c.FillPolygon(new[] { P(-4, 8), P(-7, 15), P(0, 9) }, new Rgba(200, 60, 60, (byte)(240 * alpha)));
                c.Line(P(1, 1.5f), P(7.5f, 1.5f), dead ? black : new Rgba(255, 220, 60, (byte)(255 * alpha)), 2 * k);
                foreach (var j in new[] { s.Shoulder, s.ElbowF, s.KneeF })
                    c.FillCircle(j, 2.6f * k, new Rgba(70, 75, 90, (byte)(235 * alpha)));
                break;
            case AlienKind.Bug:
                c.FillEllipse(h, 7.5f * k, 6.5f * k, halo);
                c.FillEllipse(h, 6.2f * k, 5.2f * k, col);
                // compound eye, antennae, mandibles that snap when it attacks
                Eye(P(3.5f, 1.5f), 2.6f * k, new Rgba(200, 30, 30, (byte)(230 * alpha)));
                c.Line(P(1, 4), P(6, 13 + MathF.Sin(t * 8) * 1.5f), dark, 1.1f * k);
                c.Line(P(-1, 4), P(2, 14 + MathF.Cos(t * 8) * 1.5f), dark, 1.1f * k);
                float snap = f.State is FState.Strike or FState.Windup ? 0.2f + 0.8f * MathF.Abs(MathF.Sin(f.StateTime * 20)) : 0.3f;
                c.Line(P(5, -2), P(9.5f, -2 + 3 * snap), dark, 1.6f * k);
                c.Line(P(5, -3.5f), P(9.5f, -3.5f - 3 * snap), dark, 1.6f * k);
                break;
            case AlienKind.Raptor:
            {
                // long snout with teeth and a crest
                float open = f.State is FState.Strike ? 1 : f.State == FState.Windup ? 0.6f : 0.1f;
                c.FillCircle(h, 7.4f * k, halo);
                c.FillCircle(h, 6 * k, col);
                c.FillPolygon(new[] { P(2, 3.5f), P(14, 1.5f), P(14, -0.5f), P(2, -1) }, halo);
                c.FillPolygon(new[] { P(2, 3), P(13.5f, 1), P(13.5f, 0), P(2, -0.5f) }, col);
                c.FillPolygon(new[] { P(2, -1.5f), P(12.5f, -1 - 4 * open), P(12, -2.5f - 4 * open), P(2, -4) }, col);
                for (int i = 0; i < 4; i++) c.Line(P(5 + i * 2.2f, -0.3f), P(5.5f + i * 2.2f, -1.4f), new Rgba(255, 255, 240, (byte)(255 * alpha)), 0.8f * k);
                Eye(P(1.5f, 3), 1.6f * k, new Rgba(240, 180, 20, (byte)(255 * alpha)));
                for (int i = 0; i < 3; i++) c.FillPolygon(new[] { P(-4 + i * 2.5f, 5), P(-5.5f + i * 2.5f, 9.5f - i), P(-2 + i * 2.5f, 5.5f) }, new Rgba(220, 90, 40, (byte)(240 * alpha)));
                break;
            }
            case AlienKind.Titan:
                c.FillCircle(h, 8.6f * k, halo);
                c.FillCircle(h, 7.2f * k, col);
                Eye(P(2, 1.5f), 3.2f * k, new Rgba(220, 40, 120, (byte)(255 * alpha)));   // one huge eye
                c.Line(P(-1, 5.5f), P(5, 5), dark, 1.2f * k);                               // a heavy brow
                c.FillPolygon(new[] { P(-3, 6), P(-1, 11), P(1, 6.5f) }, new Rgba(230, 220, 200, (byte)(240 * alpha)));
                foreach (var sp in new[] { s.Shoulder, s.ElbowB })
                    c.FillPolygon(new[] { sp + up * 4 * k - fwd * 2 * k, sp + up * 9 * k, sp + up * 4 * k + fwd * 2 * k }, new Rgba(230, 220, 200, (byte)(240 * alpha)));
                break;
            default: // Mite: one huge eye on a tiny round body
                c.FillCircle(h, 9 * k, halo);
                c.FillCircle(h, 7.8f * k, col);
                Eye(P(2, 0.5f), 4 * k, black);
                c.Line(P(-2, 7), P(-4, 12), dark, 1.4f * k);
                c.FillCircle(P(-4, 12), 1.5f * k, new Rgba(255, 240, 120, (byte)(255 * alpha)));
                break;
        }
    }

    /// <summary>A squidling lashes out with a long tentacle instead of holding a weapon.</summary>
    private static void DrawTentacleLash(ICanvas c, Fighter f, Skeleton s, float k, float alpha, Rgba col, float time)
    {
        var dir = s.WeaponDir.Normalized;
        var n = new Vec2(-dir.Y, dir.X);
        float len = f.State is FState.Strike ? 1f : f.State == FState.Recover ? 0.7f : 0.35f;
        var p = s.HandF;
        for (int i = 1; i <= 8; i++)
        {
            var q = s.HandF + dir * (i * 7f * len * k) + n * (MathF.Sin(time * 10 + i * 0.9f) * i * 0.5f * k);
            c.Line(p, q, Halo.WithAlpha(alpha), (4.4f - i * 0.35f) * k);
            c.Line(p, q, col.WithAlpha(alpha), (2.8f - i * 0.25f) * k);
            p = q;
        }
        c.FillCircle(p, 1.4f * k, col.Darker(0.7f).WithAlpha(alpha));
    }

    /// <summary>The flying saucer, its lights, and its tractor beam.</summary>
    public static void DrawSaucer(Game g, ICanvas c, Ufo u)
    {
        var at = new Vec2(u.X, u.Y + MathF.Sin(g.Time * 2) * 3);
        if (u.BeamTime > 0)
        {
            float a = MathUtil.Clamp01(u.BeamTime * 1.5f);
            float bottom = g.Ground;
            c.FillPolygon(new[] { at + new Vec2(-9, 6), at + new Vec2(9, 6), new Vec2(at.X + 34, bottom), new Vec2(at.X - 34, bottom) },
                new Rgba(160, 255, 150, (byte)(70 * a)));
            c.FillPolygon(new[] { at + new Vec2(-4, 6), at + new Vec2(4, 6), new Vec2(at.X + 14, bottom), new Vec2(at.X - 14, bottom) },
                new Rgba(220, 255, 210, (byte)(60 * a)));
        }
        c.FillEllipse(at + new Vec2(0, -7), 15, 11, Halo);
        c.FillEllipse(at + new Vec2(0, -7), 13.5f, 9.5f, new Rgba(160, 230, 255, 200));     // glass dome
        c.FillEllipse(at + new Vec2(-4, -10), 4, 2.5f, new Rgba(255, 255, 255, 140));
        c.FillCircle(at + new Vec2(1, -6), 3.5f, new Rgba(110, 200, 90, 230));               // the pilot
        c.FillCircle(at + new Vec2(2.4f, -7), 1.1f, new Rgba(15, 15, 20));
        c.FillEllipse(at, 37, 9.5f, Halo);
        c.FillEllipse(at, 35, 8, new Rgba(150, 160, 175));
        c.FillEllipse(at + new Vec2(0, -2), 31, 3.5f, new Rgba(190, 200, 210));
        for (int i = 0; i < 7; i++)
        {
            float ph = (g.Time * 3 + i) % 7;
            bool on = ph < 1;
            c.FillCircle(at + new Vec2(-27 + i * 9, 3), 2, on ? new Rgba(255, 240, 120) : new Rgba(255, 120, 80, 200));
        }
    }

    public static void DrawFighter(Game g, ICanvas c, Fighter f)
    {
        float alpha = FighterAlpha(f);
        if (alpha <= 0) return;
        if (f.IsBoss && f.BossKind == BossKind.Dragon) { DrawDragon(g, c, f, alpha); return; }
        if (f.IsBoss && f.BossKind == BossKind.Tank) { DrawTank(g, c, f, alpha); return; }
        if (f.IsBoss && f.BossKind == BossKind.Tentacle) { DrawTentacle(g, c, f, alpha); return; }
        if (f.FrogUntil > g.Time && f.Alive) { DrawFrog(g, c, f, alpha); return; }
        if (f.Burrowed) { DrawMound(g, c, f, alpha); return; }
        if (f.Legend?.Key == "hydra") { DrawHydra(g, c, f, alpha); return; }
        var s = f.State == FState.Dead && f.Ragdoll != null ? f.Ragdoll.Pose() : ComputeSkeleton(g, f);
        float k = f.Size;
        int dir = f.Facing;
        var col = f.Color.WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha);

        // local frame of the head: up and forward, so hats tilt with the body
        var up = (s.Head - s.Neck).Normalized;
        if (up.Length < 0.5f) up = new Vec2(0, -1);
        var fwd = new Vec2(-up.Y, up.X) * dir;

        if (f.Horse is { } horseCol && f.State != FState.Dead && !f.Jeep)
            DrawHorse(c, new Vec2(f.X, g.Ground - f.Y), dir, horseCol, Math.Abs(f.WalkVX) > 1 && !f.Airborne ? f.WalkPhase * 1.4f : -1, k, alpha, f.Color, f.Airborne);
        if (f.CapeGear is { } cape) DrawCape(g, c, f, s, cape, fwd, alpha);
        int clothes = g.ClothesOf(f);
        if (clothes >= 0) DrawClothesBehind(g, c, f, s, clothes, k, alpha);
        if (f.Legend != null) DrawLegendBehind(g, c, f, s, up, fwd, k, alpha);

        // soft contact shadow under the feet (shrinks as they leave the ground)
        if (f.State != FState.Dead || f.Ragdoll == null)
        {
            float lift = MathUtil.Clamp01((f.Y - f.FloorY) / 120f);
            if (c.Rich && !g.Settings.ClassicLook)
                c.SoftEllipse(new Vec2(f.X, g.Ground - f.FloorY + 1), (15 - 7 * lift) * k, (3.2f - 1.4f * lift) * k, new Rgba(0, 0, 0, (byte)(95 * alpha * (1 - lift * 0.7f))));
            else c.FillEllipse(new Vec2(f.X, g.Ground - f.FloorY + 1), (13 - 6 * lift) * k, (2.6f - 1.2f * lift) * k, new Rgba(0, 0, 0, (byte)(60 * alpha * (1 - lift * 0.7f))));
        }
        DrawTrail(c, f, col, alpha, k);
        var alien = f.Alien;
        if (alien != null) DrawAlienBehind(g, c, f, s, alien.Value, up, fwd, k, alpha, col);
        bool noLegs = alien is AlienKind.Squid or AlienKind.Blob;

        // Limbs taper (thicker near the body) and the far arm and leg are a shade darker, for a bit of depth.
        var far = f.Color.Darker(0.72f).WithAlpha(alpha);
        bool v5 = c.Rich && !g.Settings.ClassicLook;
        if (v5) DrawBodyV5(g, c, f, s, k, alpha, noLegs, alien != null || g.IsRobot(f));
        else
        {
        for (int i = 0; i < Skeleton.Bones.Length; i++)
        {
            var (a, b) = Skeleton.Bones[i];
            if (noLegs && i < 4) continue;
            c.Line(s[a], s[b], halo, (BoneWidth[i] + 3f) * k);
        }
        c.FillCircle(s.Head, 8.6f * k, halo);
        for (int i = 0; i < Skeleton.Bones.Length; i++)
        {
            var (a, b) = Skeleton.Bones[i];
            if (noLegs && i < 4) continue;
            bool back = i is 0 or 1 or 5 or 6;
            c.Line(s[a], s[b], back ? far : col, BoneWidth[i] * k);
        }
        // little rounded hands and feet
        c.FillCircle(s.HandF, 2.1f * k, col);
        c.FillCircle(s.HandB, 1.9f * k, far);
        if (!noLegs) { c.FillCircle(s.FootF, 1.9f * k, col); c.FillCircle(s.FootB, 1.8f * k, far); }
        c.FillCircle(s.Neck, 2f * k, col);
        c.FillCircle(s.Hip, 2.1f * k, col);
        }
        if (f.Jeep && f.Horse is { } jeepCol && f.State != FState.Dead) DrawJeep(c, new Vec2(f.X, g.Ground - f.Y), dir, jeepCol, f.WalkPhase * 2, k, alpha, true);
        if (f.MechHp > 0 && f.State != FState.Dead) DrawMechFrame(g, c, f, s, k, alpha);
        bool robot = g.IsRobot(f) || alien != null;
        if (alien != null) DrawAlienFront(g, c, f, s, alien.Value, up, fwd, k, alpha, col);
        else if (robot) DrawRobotBits(c, f, s, up, fwd, k, alpha, col);
        else if (v5) DrawHeadV5(c, f, s.Head, k, alpha);
        else
        {
            c.FillCircle(s.Head, 7 * k, col);
            // a soft highlight on the head
            c.FillCircle(s.Head - fwd * 1.6f * k + up * 2.2f * k, 2.4f * k, new Rgba(255, 255, 255, (byte)(55 * alpha)));
        }
        if (f.ArmorGear is { } armor) DrawArmor(c, s, armor, fwd, k, alpha, f);
        if (clothes >= 0) DrawClothes(c, f, s, clothes, k, alpha);
        // eye, so you can tell which way they face
        if (robot) { }
        else if (f.State != FState.Dead) c.FillCircle(s.Head + fwd * 3 * k + up * k, 1.3f * k, new Rgba(255, 255, 255, (byte)(230 * alpha)));
        else
        {
            // X eyes
            var e = s.Head + fwd * 3 * k + up * k;
            var dx = (fwd + up) * 1.3f * k; var dy = (fwd - up) * 1.3f * k;
            var ink = new Rgba(255, 255, 255, (byte)(230 * alpha));
            c.Line(e - dx, e + dx, ink, 1); c.Line(e - dy, e + dy, ink, 1);
        }
        if (clothes >= 0 && PlainHat(f.HatGear)) DrawClothesHat(g, c, f, s.Head, up, fwd, clothes, k, alpha);
        else if (f.HatGear is { } hat) DrawHat(c, s.Head, up, fwd, hat, k, alpha, f.Color);
        if (f.Legend != null) DrawLegendFront(g, c, f, s, up, fwd, k, alpha);
        if (f.Stone && f.FrozenUntil > g.Time) DrawStoneOver(c, s, k, alpha);
        if (f.IsBoss && f.HatGear == null && !robot && f.Legend == null && !f.Minion) DrawHat(c, s.Head, up, fwd, GearCatalog.Get("skull")!, k, alpha, f.Color);

        if (f.InspiredUntil > g.Time && f.Alive)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 8);
            c.FillEllipse(new Vec2(f.X, g.Ground - f.FloorY), (16 + 3 * pulse) * k, 4 * k, new Rgba(255, 200, 40, (byte)(120 * alpha)));
        }
        if (alien is not { } ak || !Game.NaturalWeapon(ak)) DrawWeapon(c, f, s.HandF, s.WeaponDir, s.Draw, alpha, k, g.Time);
        else if (ak == AlienKind.Squid) DrawTentacleLash(c, f, s, k, alpha, col, g.Time);
        if (f.Prize != null && f.Prize == f.Weapon && f.Alive)
        {
            // v6.3: a gilded weapon from the bazaar catches the light along its length
            var gd = s.WeaponDir.Normalized; float glen = f.Weapon.Ranged ? 14 * k : BladeLength(f.Weapon) * k, run = (g.Time * 0.7f + f.X * 0.01f) % 1f;
            c.Line(s.HandF + gd * glen * 0.25f, s.HandF + gd * glen * 0.92f, new Rgba(255, 206, 70, (byte)(150 * alpha)), 1.6f * k);
            HearthGlow(c, s.HandF + gd * glen * run, 6 * k, new Rgba(255, 220, 110, (byte)(170 * alpha)));
        }
        if (f.WeaponWear > 0.35f && f.WearOn == f.Weapon && !f.Weapon.Ranged && f.Alive)
        {
            // v6: nicks and cracks along the blade as it wears
            var wd = s.WeaponDir.Normalized;
            var wn = new Vec2(-wd.Y, wd.X);
            float len = BladeLength(f.Weapon) * k;
            var crack = new Rgba(25, 20, 15, (byte)(210 * alpha));
            int n = f.WeaponWear > 0.75f ? 3 : f.WeaponWear > 0.55f ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                var p0 = s.HandF + wd * (len * (0.45f + i * 0.17f));
                c.Line(p0 - wn * 1.6f * k, p0 + wd * 1.5f * k, crack, 0.9f * k);
                c.Line(p0 + wd * 1.5f * k, p0 + wn * 1.6f * k + wd * 0.5f * k, crack, 0.8f * k);
            }
        }
        if (f.Alive && (f.LegHurt > 0 || f.ArmHurt > 0))
        {
            // v6: bandages on a hurt leg or arm
            var band = new Rgba(245, 243, 235, (byte)(240 * alpha));
            var edge = new Rgba(170, 60, 50, (byte)(160 * alpha));
            if (f.LegHurt > 0) { var m = (s.KneeF + s.FootF) * 0.5f; c.FillCircle(m, 2.6f * k, edge); c.FillCircle(m, 2.2f * k, band); }
            if (f.ArmHurt > 0) { var m = (s.ElbowF + s.HandF) * 0.5f; c.FillCircle(m, 2.4f * k, edge); c.FillCircle(m, 2.0f * k, band); }
        }
        if (f.State == FState.Windup && f.Attack == AttackKind.Heavy)
        {
            // charging glow
            float pulse = 0.5f + 0.5f * MathF.Sin(f.StateTime * 30);
            c.FillCircle(s.HandF, (6 + 4 * pulse) * k, new Rgba(255, 200, 40, (byte)(90 * alpha)));
        }
        if (f.Shield != null)
        {
            DrawShield(c, f.Shield, s.HandB, dir, f.Color, alpha, k, f.IsBoss || f.Legend != null || f.Record.Generation < 2 ? null : Game.CrestOf(f.Record, f.Color));
            if (f.ShieldWear > 0.3f)
            {
                // cracks spreading from the middle as it takes a beating
                var crack = new Rgba(30, 20, 15, (byte)(200 * alpha));
                var mid = s.HandB + new Vec2(dir * 3 * k, 0);
                int n = f.ShieldWear > 0.75f ? 4 : f.ShieldWear > 0.5f ? 3 : 2;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 1.9f + 0.6f;
                    var p1 = mid + new Vec2(MathF.Cos(a), MathF.Sin(a)) * 3.5f * k;
                    var p2 = p1 + new Vec2(MathF.Cos(a + 0.5f), MathF.Sin(a + 0.5f)) * 3.5f * k;
                    c.Line(mid, p1, crack, 0.8f * k); c.Line(p1, p2, crack, 0.7f * k);
                }
            }
        }
    }

    private static Vec2 Knee(Vec2 hip, Vec2 foot, int dir, float seg)
    {
        var d = foot - hip;
        float len = Math.Min(d.Length, seg * 2 - 0.01f);
        var n = d.Normalized;
        var mid = hip + n * (len / 2);
        float h = MathF.Sqrt(Math.Max(0, seg * seg - len * len / 4));
        var perp = new Vec2(-n.Y, n.X);
        if (perp.X * dir < 0) perp = perp * -1; // knees bend forward
        return mid + perp * h;
    }

    // ---------------------------------------------------------------- gear

    private static void DrawHat(ICanvas c, Vec2 head, Vec2 up, Vec2 fwd, GearDef g, float k, float alpha, Rgba owner)
    {
        Vec2 P(float x, float y) => head + fwd * (x * k) + up * (y * k);
        var col = g.Color.WithAlpha(alpha);
        var dark = g.Color.Darker(0.7f).WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha * 0.9f);
        Vec2[] Dome(float r, float y0, int n = 7)
        {
            var pts = new Vec2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = MathF.PI * i / n;
                pts[i] = P(MathF.Cos(a) * r, y0 + MathF.Sin(a) * r);
            }
            return pts;
        }
        if (DrawHatV5(c, g, k, alpha, owner, P, Dome)) return;
        switch (g.Look)
        {
            case GearLook.Headband:
                c.Line(P(-7, 3), P(7, 3), col, 2.6f * k);
                c.Line(P(-7, 3), P(-13, 0), col, 1.6f * k);
                c.Line(P(-7, 3), P(-12, -3), col, 1.6f * k);
                break;
            case GearLook.Cap:
                c.FillPolygon(Dome(7.6f, 2), halo);
                c.FillPolygon(Dome(7, 2.5f), col);
                c.Line(P(3, 2.6f), P(12, 2), dark, 2.2f * k);
                break;
            case GearLook.Helmet:
            case GearLook.Viking:
                c.FillPolygon(Dome(8.4f, 0.5f), halo);
                c.FillPolygon(Dome(7.8f, 1), col);
                c.Line(P(-7.8f, 1), P(7.8f, 1), dark, 1.6f * k);
                if (g.Look == GearLook.Helmet) c.Line(P(5.5f, 1), P(6, -4), dark, 1.6f * k);
                else
                {
                    var horn = new Rgba(240, 235, 215).WithAlpha(alpha);
                    c.FillPolygon(new[] { P(5, 5), P(8, 6), P(13, 13), P(9, 8) }, horn);
                    c.FillPolygon(new[] { P(-5, 5), P(-8, 6), P(-13, 13), P(-9, 8) }, horn);
                }
                break;
            case GearLook.Wizard:
                c.FillPolygon(new[] { P(-10, 3), P(10, 3), P(-4, 22) }, halo);
                c.FillPolygon(new[] { P(-9, 3.5f), P(9, 3.5f), P(-4, 21) }, col);
                c.FillCircle(P(1, 9), 1.4f * k, Gold.WithAlpha(alpha));
                break;
            case GearLook.TopHat:
                c.Line(P(-9, 4), P(9, 4), halo, 4 * k);
                c.FillPolygon(new[] { P(-5.5f, 4), P(5.5f, 4), P(5.5f, 17), P(-5.5f, 17) }, col);
                c.Line(P(-9, 4), P(9, 4), col, 2.2f * k);
                c.Line(P(-5.5f, 6.5f), P(5.5f, 6.5f), new Rgba(180, 30, 30).WithAlpha(alpha), 1.8f * k);
                break;
            case GearLook.Pirate:
                c.FillPolygon(new[] { P(-11, 3), P(11, 3), P(6, 10), P(0, 12), P(-6, 10) }, col);
                c.FillCircle(P(0, 7), 1.6f * k, new Rgba(240, 240, 240).WithAlpha(alpha));
                break;
            case GearLook.Party:
                c.FillPolygon(new[] { P(-6, 4), P(6, 4), P(0, 18) }, col);
                c.Line(P(-3, 9), P(3, 9), new Rgba(250, 230, 80).WithAlpha(alpha), 1.4f * k);
                c.FillCircle(P(0, 18.5f), 1.8f * k, new Rgba(250, 230, 80).WithAlpha(alpha));
                break;
            case GearLook.Crown:
                c.FillPolygon(new[] { P(-6.5f, 4), P(-7, 11), P(-3.5f, 7.5f), P(0, 12), P(3.5f, 7.5f), P(7, 11), P(6.5f, 4) }, col);
                c.FillCircle(P(0, 6), 1.2f * k, new Rgba(200, 30, 40).WithAlpha(alpha));
                break;
            case GearLook.HornedSkull:
            {
                var bone = col;
                c.FillPolygon(Dome(8.2f, 0), bone);
                c.FillCircle(P(3.5f, 2), 1.5f * k, new Rgba(30, 30, 30).WithAlpha(alpha));
                c.FillPolygon(new[] { P(4, 6), P(7, 6), P(11, 14), P(7, 11) }, bone);
                c.FillPolygon(new[] { P(-4, 6), P(-7, 6), P(-11, 14), P(-7, 11) }, bone);
                break;
            }
        }
    }

    private static void DrawArmor(ICanvas c, Skeleton s, GearDef g, Vec2 fwd, float k, float alpha, Fighter? f = null)
    {
        var along = (s.Hip - s.Shoulder);
        var n = along.Normalized;
        var side = new Vec2(-n.Y, n.X);
        float w0 = 5.2f * k, w1 = 4.4f * k;
        var top = s.Shoulder - n * 1.5f * k;
        var bottom = s.Hip - n * 2 * k;
        var body = new[] { top + side * w0, top - side * w0, bottom - side * w1, bottom + side * w1 };
        var col = g.Color.WithAlpha(alpha);
        if (g.Look == GearLook.RuneRobe)
        {
            // a robe hangs down past the hips
            var hem = s.Hip + n * 9 * k;
            body = new[] { top + side * w0, top - side * w0, hem - side * w1 * 1.5f, hem + side * w1 * 1.5f };
        }
        bool metal = g.Look is GearLook.Plate or GearLook.GoldArmor or GearLook.KnightPlate or GearLook.Chainmail or GearLook.VikingMail or GearLook.StarSuit;
        if (metal && c.Rich)
        {
            // v5 sheen: light catches the front edge
            var mid = Vec2.Lerp(top, bottom, 0.5f);
            c.FillPolygonGradient(body, mid + fwd * w0, g.Color.Lighter(0.45f).WithAlpha(alpha), mid - fwd * w0, g.Color.Darker(0.7f).WithAlpha(alpha));
        }
        else c.FillPolygon(body, col);
        if (DrawArmorV5(c, s, g, fwd, k, alpha, f, top, bottom, side, w0, w1, n)) return;
        switch (g.Look)
        {
            case GearLook.Leather:
                c.Line(Vec2.Lerp(top, bottom, 0.6f) + side * w1, Vec2.Lerp(top, bottom, 0.6f) - side * w1, g.Color.Darker(0.6f).WithAlpha(alpha), 1.4f * k);
                break;
            case GearLook.Chainmail:
                for (int i = 1; i < 5; i++)
                {
                    var m = Vec2.Lerp(top, bottom, i / 5f);
                    c.Line(m + side * w1 * 0.8f, m - side * w1 * 0.8f, g.Color.Darker(0.7f).WithAlpha(alpha * 0.8f), 0.8f * k);
                }
                break;
            case GearLook.Plate:
            case GearLook.GoldArmor:
                c.Line(top + fwd * 2 * k + n * 2 * k, Vec2.Lerp(top, bottom, 0.7f) + fwd * 2 * k, new Rgba(255, 255, 255, (byte)(170 * alpha)), 1.2f * k);
                c.Line(Vec2.Lerp(top, bottom, 0.8f) + side * w1, Vec2.Lerp(top, bottom, 0.8f) - side * w1, g.Color.Darker(0.65f).WithAlpha(alpha), 1.2f * k);
                break;
        }
    }

    private static void DrawCape(Game g, ICanvas c, Fighter f, Skeleton s, GearDef cape, Vec2 fwd, float alpha)
    {
        float k = f.Size;
        float speed = Math.Abs(f.WalkVX) + Math.Abs(f.KX) * 0.5f + (f.Airborne ? 120 : 0);
        float flutter = MathF.Sin(g.Time * 9 + f.X * 0.05f) * (2 + speed * 0.02f) * k;
        var back = fwd * -1;
        var down = (s.Hip - s.Neck).Normalized;
        float spread = (10 + Math.Min(18, speed * 0.12f)) * k;
        var a = s.Neck + back * 1.5f * k;
        var b = s.Neck + fwd * 1.5f * k;
        var tip1 = s.Hip + down * 8 * k + back * spread + new Vec2(0, flutter);
        var tip2 = s.Hip + down * 6 * k + back * (spread * 0.4f) + new Vec2(0, -flutter * 0.5f);
        var col = cape.Look == GearLook.RoyalCape ? cape.Color : f.Color.Darker(0.7f);
        c.FillPolygon(new[] { b, a, tip1, tip2 }, col.WithAlpha(alpha * 0.95f));
        if (cape.Look == GearLook.RoyalCape) c.Line(tip1, tip2, Gold.WithAlpha(alpha), 1.6f * k);
        else if (f.Record.AccentColor is { } acc) { c.Line(tip1, tip2, acc.WithAlpha(alpha), 2f * k); c.Line(a, tip1, acc.WithAlpha(alpha * 0.8f), 1f * k); }
    }

    // ---------------------------------------------------------------- weapons

    private static void DrawWeapon(ICanvas c, Fighter f, Vec2 hand, Vec2 unit, float draw, float alpha, float k, float time)
    {
        var wd = unit.Normalized * k;
        var edge = new Vec2(-wd.Y, wd.X);
        if (edge.X * f.Facing < 0 && wd.Y < 0) edge = edge * -1;
        Rgba S(Rgba x) => x.WithAlpha(alpha);
        void L(Vec2 a, Vec2 b, Rgba col, float w) { c.Line(a, b, Halo.WithAlpha(alpha * 0.8f), (w + 2.4f) * k); c.Line(a, b, S(col), w * k); }
        float t = f.StateDur > 0 ? MathUtil.Clamp01(f.StateTime / f.StateDur) : 0;
        float baseAng = MathF.Atan2(unit.Y, unit.X);

        switch (f.Weapon.Shape)
        {
            case WeaponShape.Dagger:
                L(hand - wd * 3, hand + wd * 15, Steel, 2.4f);
                c.Line(hand + wd * 2 + edge * 3, hand + wd * 2 - edge * 3, S(DarkSteel), 2 * k);
                break;
            case WeaponShape.Sword:
                L(hand - wd * 4, hand + wd * 27, Steel, 3f);
                c.Line(hand - wd * 4, hand + wd * 2, S(Wood), 3 * k);
                c.Line(hand + wd * 3 + edge * 5, hand + wd * 3 - edge * 5, S(DarkSteel), 2.2f * k);
                break;
            case WeaponShape.Longsword:
                L(hand - wd * 8, hand + wd * 37, Steel, 3.4f);
                c.Line(hand - wd * 8, hand + wd * 2, S(Wood), 3.4f * k);
                c.Line(hand + wd * 3 + edge * 6, hand + wd * 3 - edge * 6, S(DarkSteel), 2.4f * k);
                break;
            case WeaponShape.Mace:
            {
                L(hand - wd * 4, hand + wd * 20, Wood, 2.6f);
                var h = hand + wd * 22;
                for (int i = 0; i < 6; i++) c.Line(h, h + Vec2.Polar(i * MathF.PI / 3 + 0.3f, 7.5f * k), S(DarkSteel), 1.8f * k);
                c.FillCircle(h, 5.5f * k, S(DarkSteel));
                break;
            }
            case WeaponShape.Axe:
            {
                L(hand - wd * 4, hand + wd * 26, Wood, 2.6f);
                var h = hand + wd * 24;
                c.FillPolygon(new[] { h - wd * 6, h + edge * 9 - wd * 9, h + edge * 10 + wd * 4, h + wd * 2 }, S(Steel));
                break;
            }
            case WeaponShape.Warhammer:
            {
                L(hand - wd * 8, hand + wd * 32, Wood, 3f);
                var h = hand + wd * 32;
                c.FillPolygon(new[] { h + edge * 8 - wd * 4, h + edge * 8 + wd * 4, h - edge * 5 + wd * 2, h - edge * 5 - wd * 2 }, S(DarkSteel));
                break;
            }
            case WeaponShape.Spear:
            {
                L(hand - wd * 16, hand + wd * 42, Wood, 2.4f);
                var tip = hand + wd * 42;
                c.FillPolygon(new[] { tip + edge * 3, tip + wd * 11, tip - edge * 3 }, S(Steel));
                break;
            }
            case WeaponShape.Crossbow:
            {
                var front = hand + wd * 14;
                L(hand - wd * 6, front, Wood, 3.4f);
                var l1 = front + edge * 10 - wd * 4;
                var l2 = front - edge * 10 - wd * 4;
                c.Line(front, l1, S(DarkSteel), 2.2f * k);
                c.Line(front, l2, S(DarkSteel), 2.2f * k);
                var nock = f.Loaded ? hand + wd * 2 : front - wd * 2;
                c.Line(l1, nock, S(StringCol), 1);
                c.Line(l2, nock, S(StringCol), 1);
                if (f.Loaded) c.Line(nock, front + wd * 7, S(DarkSteel), 1.8f * k);
                break;
            }
            case WeaponShape.Bow:
            {
                var top = hand + edge * 15 - wd * 3;
                var bot = hand - edge * 15 - wd * 3;
                var um = hand + edge * 8 + wd * 2;
                var lm = hand - edge * 8 + wd * 2;
                L(top, um, Wood, 2.4f); L(um, hand, Wood, 2.4f); L(hand, lm, Wood, 2.4f); L(lm, bot, Wood, 2.4f);
                var nock = hand - wd * (3 + 11 * draw);
                c.Line(top, nock, S(StringCol), 1);
                c.Line(bot, nock, S(StringCol), 1);
                if (f.Loaded) c.Line(nock, nock + wd * 24, S(Wood), 1.6f * k);
                break;
            }
            case WeaponShape.Whip:
            {
                L(hand - wd * 3, hand + wd * 9, Wood, 2.6f);
                // How far the lash is stretched out: limp at rest, snapping straight on the strike.
                float ext = f.State switch
                {
                    FState.Strike => MathUtil.EaseOut(t),
                    FState.Recover when !f.IsKick && f.Attack != AttackKind.Bash => 1 - MathUtil.EaseOut(t),
                    _ => 0,
                };
                float length = MathUtil.Lerp(30, 100, ext) * k;
                int n = 9;
                var pt = hand + wd * 9;
                float droop = 1 - ext;
                var lash = new Rgba(80, 50, 25);
                for (int i = 0; i < n; i++)
                {
                    float u = (i + 1f) / n;
                    float ang = MathUtil.Lerp(baseAng, MathF.PI / 2 + f.Facing * -0.4f, droop * u) + MathF.Sin(time * 5 + i) * 0.15f * droop;
                    var next = pt + Vec2.Polar(ang, length / n);
                    c.Line(pt, next, Halo.WithAlpha(alpha * 0.6f), (3.4f - 1.6f * u) * k);
                    c.Line(pt, next, S(lash), (1.8f - 0.9f * u) * k);
                    pt = next;
                }
                break;
            }
            case WeaponShape.Flail:
            {
                L(hand - wd * 3, hand + wd * 14, Wood, 2.6f);
                var pivot = hand + wd * 14;
                float ballAng = f.State switch
                {
                    FState.Windup when f.Attack is AttackKind.Normal or AttackKind.Heavy or AttackKind.Quick or AttackKind.Leap => time * 16 * f.Facing,
                    FState.Strike => baseAng,
                    FState.Recover => MathUtil.Lerp(baseAng, MathF.PI / 2, MathUtil.EaseOut(t)),
                    _ => MathF.PI / 2 + MathF.Sin(time * 3 + f.X * 0.01f) * 0.35f,
                };
                var ball = pivot + Vec2.Polar(ballAng, 14 * k);
                for (int i = 1; i <= 3; i++) c.FillCircle(Vec2.Lerp(pivot, ball, i / 4f), 1.2f * k, S(DarkSteel));
                for (int i = 0; i < 6; i++) c.Line(ball, ball + Vec2.Polar(i * MathF.PI / 3 + time, 7 * k), S(DarkSteel), 1.6f * k);
                c.FillCircle(ball, 5 * k, S(DarkSteel));
                break;
            }
            case WeaponShape.ThrowingAxe:
                if (f.Loaded) DrawHandAxe(c, hand, wd, edge, alpha, k);
                break;
            case WeaponShape.Katana:
            {
                var wrap = new Rgba(40, 40, 55);
                L(hand - wd * 9, hand + wd * 2, wrap, 2.8f);
                var mid = hand + wd * 19 + edge * 1.5f;
                var tip = hand + wd * 37 + edge * 3.5f;
                L(hand + wd * 2, mid, Steel, 2.5f);
                L(mid, tip, Steel, 2.1f);
                c.FillEllipse(hand + wd * 2, 2.6f * k, 2.6f * k, S(Gold.Darker(0.8f)));
                break;
            }
            case WeaponShape.Rapier:
            {
                L(hand + wd * 2, hand + wd * 46, Steel, 1.4f);
                c.Line(hand - wd * 4, hand + wd * 1, S(Wood), 2.4f * k);
                c.FillCircle(hand + wd * 2, 3.2f * k, S(Gold.Darker(0.85f)));
                c.Line(hand + wd * 2 + edge * 3.5f, hand - wd * 4 + edge * 2, S(Gold.Darker(0.85f)), 1 * k);
                c.Line(hand + wd * 3 + edge * 5, hand + wd * 3 - edge * 5, S(DarkSteel), 1.4f * k);
                break;
            }
            case WeaponShape.Scimitar:
            {
                c.Line(hand - wd * 4, hand + wd * 2, S(Wood), 3 * k);
                var blade = new[] { hand + wd * 2 + edge * 1.5f, hand + wd * 16 + edge * 4.5f, hand + wd * 29 + edge * 7.5f, hand + wd * 21 + edge * 0.5f, hand + wd * 2 - edge * 1.8f };
                c.FillPolygon(blade.Select(v => v + (v - hand) * 0.05f).ToArray(), S(Halo));
                c.FillPolygon(blade, S(Steel));
                c.Line(hand + wd * 2 + edge * 5, hand + wd * 2 - edge * 5, S(Gold.Darker(0.8f)), 2 * k);
                break;
            }
            case WeaponShape.Halberd:
            {
                L(hand - wd * 20, hand + wd * 46, Wood, 2.5f);
                var h = hand + wd * 38;
                c.FillPolygon(new[] { h - wd * 4 + edge * 2, h - wd * 7 + edge * 12, h + wd * 6 + edge * 11, h + wd * 4 + edge * 2 }, S(Steel));
                c.FillPolygon(new[] { h - wd * 2 - edge * 2, h - edge * 8, h + wd * 2 - edge * 2 }, S(DarkSteel));
                c.FillPolygon(new[] { h + wd * 7 + edge * 2, h + wd * 18, h + wd * 7 - edge * 2 }, S(Steel));
                break;
            }
            case WeaponShape.Glaive:
            {
                L(hand - wd * 18, hand + wd * 36, Wood, 2.5f);
                var h = hand + wd * 34;
                c.FillPolygon(new[] { h + edge * 2.5f, h + wd * 10 + edge * 5, h + wd * 21 + edge * 4, h + wd * 13 - edge * 2, h - edge * 2 }, S(Steel));
                c.Line(h - edge * 3, h + edge * 3, S(DarkSteel), 2 * k);
                break;
            }
            case WeaponShape.Trident:
            {
                L(hand - wd * 16, hand + wd * 38, Wood, 2.4f);
                var h = hand + wd * 38;
                L(h + edge * 6, h - edge * 6, Steel, 1.8f);
                foreach (float side in new[] { -6f, 0f, 6f })
                {
                    float len = side == 0 ? 14 : 10;
                    var root = h + edge * side;
                    L(root, root + wd * len, Steel, 1.6f);
                    c.FillPolygon(new[] { root + wd * (len - 2) + edge * 1.8f, root + wd * (len + 3), root + wd * (len - 2) - edge * 1.8f }, S(Steel));
                }
                break;
            }
            case WeaponShape.PlasmaBlade:
                L(hand - wd * 5, hand + wd * 5, DarkSteel, 3f);
                c.Line(hand + wd * 4 + edge * 3, hand + wd * 4 - edge * 3, S(Steel), 2 * k);
                Plasma(c, hand + wd * 6, hand + wd * 38, f.BossKind == BossKind.Robot && f.IsBoss ? new Rgba(230, 40, 40) : f.Color, alpha, k, time);
                break;
            case WeaponShape.PlasmaStaff:
                L(hand - wd * 12, hand + wd * 12, DarkSteel, 3f);
                c.Line(hand - wd * 3, hand + wd * 3, S(Steel), 3.4f * k);
                Plasma(c, hand + wd * 13, hand + wd * 40, f.Color, alpha, k, time);
                Plasma(c, hand - wd * 13, hand - wd * 40, f.Color, alpha, k, time + 1.3f);
                break;
            case WeaponShape.LaserPistol:
            {
                var down = edge.Y > 0 ? edge : edge * -1;
                L(hand, hand + down * 6 - wd * 1.5f, DarkSteel, 2.6f);
                L(hand - wd * 2 - down * 1.5f, hand + wd * 12 - down * 1.5f, Steel, 3.4f);
                c.FillCircle(hand + wd * 12 - down * 1.5f, 1.8f * k, Glow(f.Color, alpha, f.Loaded ? 1 : 0.35f));
                break;
            }
            case WeaponShape.LaserRifle:
            {
                var down = edge.Y > 0 ? edge : edge * -1;
                L(hand - wd * 12 + down * 2, hand + wd * 26, Steel, 3.6f);
                L(hand - wd * 12 + down * 2, hand - wd * 12 + down * 6, DarkSteel, 3.2f);   // stock
                c.Line(hand + wd * 2 - down * 3.5f, hand + wd * 10 - down * 3.5f, S(DarkSteel), 2.2f * k);   // scope
                c.Line(hand + wd * 14, hand + wd * 24, Glow(f.Color, alpha, f.Loaded ? 0.9f : 0.3f), 1.4f * k);   // charge strip
                c.FillCircle(hand + wd * 26, 2.2f * k, Glow(f.Color, alpha, f.Loaded ? 1 : 0.35f));
                break;
            }
            case WeaponShape.BoStaff:
            {
                L(hand - wd * 32, hand + wd * 40, Wood.Darker(0.9f), 2.6f);
                c.Line(hand + wd * 36, hand + wd * 40, S(DarkSteel), 2.8f * k);
                c.Line(hand - wd * 32, hand - wd * 28, S(DarkSteel), 2.8f * k);
                break;
            }
            case WeaponShape.Nunchaku:
            {
                var dark = new Rgba(70, 45, 25);
                L(hand - wd * 2, hand + wd * 13, dark, 2.8f);
                var pivot = hand + wd * 13;
                float ang = f.State switch
                {
                    FState.Windup when f.Attack is AttackKind.Normal or AttackKind.Heavy or AttackKind.Quick or AttackKind.Leap => time * 22 * f.Facing,
                    FState.Strike => baseAng,
                    FState.Recover => MathUtil.Lerp(baseAng, MathF.PI / 2, MathUtil.EaseOut(t)),
                    _ => MathF.PI / 2 + MathF.Sin(time * 3 + f.X * 0.01f) * 0.3f,
                };
                var a0 = pivot + Vec2.Polar(ang, 4 * k);
                c.Line(pivot, a0, S(DarkSteel), 1 * k);
                L(a0, a0 + Vec2.Polar(ang, 14 * k), dark, 2.8f);
                break;
            }
            case WeaponShape.Javelin:
                if (f.Loaded)
                {
                    L(hand - wd * 18, hand + wd * 22, Wood, 1.8f);
                    c.FillPolygon(new[] { hand + wd * 22 + edge * 2.2f, hand + wd * 30, hand + wd * 22 - edge * 2.2f }, S(Steel));
                }
                break;
            case WeaponShape.Sling:
            {
                // Spun round overhead while winding up; otherwise it dangles.
                var pouch = f.State == FState.Windup && f.Attack is not (AttackKind.Kick or AttackKind.Bash)
                    ? hand + Vec2.Polar(time * 20 * f.Facing, 15 * k)
                    : hand + new Vec2(f.Facing * 2, 14) * k;
                var cord = new Rgba(110, 80, 50);
                c.Line(hand, pouch, S(cord), 1 * k);
                c.FillCircle(pouch, 2.6f * k, S(cord));
                if (f.Loaded) c.FillCircle(pouch, 1.8f * k, S(new Rgba(130, 130, 130)));
                break;
            }
            case WeaponShape.Bomb:
                if (f.Loaded) DrawBomb(c, hand + wd * 4, alpha, k, time, false);
                break;
            case WeaponShape.HealStaff:
            case WeaponShape.NecroStaff:
            {
                bool heal = f.Weapon.Shape == WeaponShape.HealStaff;
                L(hand - wd * 14, hand + wd * 30, heal ? new Rgba(235, 225, 200) : new Rgba(50, 40, 60), 2.6f);
                var top = hand + wd * 34;
                float charge = f.Loaded ? 1 : 0.35f + 0.65f * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime));
                float pulse = 0.5f + 0.5f * MathF.Sin(time * 5 + f.X);
                if (heal)
                {
                    c.FillCircle(top, (7 + 2 * pulse) * k * charge, new Rgba(255, 240, 150).WithAlpha(alpha * 0.3f * charge));
                    c.Line(top + wd * -4, top + wd * 4, S(Gold), 1.8f * k);
                    c.Line(top + edge * -3, top + edge * 3, S(Gold), 1.8f * k);
                }
                else
                {
                    // A little skull on top, with glowing eyes.
                    c.FillCircle(top, (7 + 2 * pulse) * k * charge, new Rgba(150, 70, 200).WithAlpha(alpha * 0.3f * charge));
                    c.FillCircle(top, 4 * k, S(new Rgba(235, 230, 215)));
                    c.FillCircle(top + new Vec2(-1.4f, -0.5f) * k, 0.9f * k, S(new Rgba(170, 60, 230)));
                    c.FillCircle(top + new Vec2(1.4f, -0.5f) * k, 0.9f * k, S(new Rgba(170, 60, 230)));
                }
                break;
            }
            case WeaponShape.FireStaff:
            case WeaponShape.LightningStaff:
            {
                bool fire = f.Weapon.Shape == WeaponShape.FireStaff;
                L(hand - wd * 14, hand + wd * 30, fire ? Wood : new Rgba(70, 75, 95), 2.6f);
                var top = hand + wd * 33;
                float flicker = 0.5f + 0.5f * MathF.Sin(time * 17 + f.X);
                float charge = f.Loaded ? 1 : 0.35f + 0.65f * (1 - MathUtil.Clamp01(f.ReloadLeft / f.Weapon.ReloadTime));
                if (!fire)
                {
                    c.Line(hand + wd * 29, top + wd * 4 + edge * 5, S(Steel), 1.4f * k);
                    c.Line(hand + wd * 29, top + wd * 4 - edge * 5, S(Steel), 1.4f * k);
                }
                var glow = fire ? new Rgba(255, 140, 30) : new Rgba(120, 180, 255);
                var core = fire ? new Rgba(255, 225, 100) : new Rgba(230, 245, 255);
                c.FillCircle(top, (6 + 2 * flicker) * k * charge, glow.WithAlpha(alpha * 0.35f * charge));
                c.FillCircle(top, 3.2f * k, core.WithAlpha(alpha * (0.4f + 0.6f * charge)));
                break;
            }
            default:
                DrawWeaponV5(c, f, hand, wd, edge, alpha, k, time, t, baseAng);
                break;
        }
    }

    private static void DrawHandAxe(ICanvas c, Vec2 hand, Vec2 wd, Vec2 edge, float alpha, float k)
    {
        c.Line(hand - wd * 3, hand + wd * 14, Halo.WithAlpha(alpha * 0.8f), 4.4f * k);
        c.Line(hand - wd * 3, hand + wd * 14, Wood.WithAlpha(alpha), 2.2f * k);
        var h = hand + wd * 12;
        c.FillPolygon(new[] { h - wd * 3, h + edge * 6 - wd * 5, h + edge * 7 + wd * 3, h + wd * 2 }, Steel.WithAlpha(alpha));
    }

    private static void DrawBomb(ICanvas c, Vec2 at, float alpha, float k, float time, bool flashing)
    {
        c.FillCircle(at, 7 * k, Halo.WithAlpha(alpha * 0.8f));
        c.FillCircle(at, 5.6f * k, (flashing ? new Rgba(200, 40, 30) : new Rgba(35, 35, 42)).WithAlpha(alpha));
        c.FillCircle(at + new Vec2(-1.8f, -1.8f) * k, 1.4f * k, new Rgba(255, 255, 255, (byte)(140 * alpha)));
        var fuse = at + new Vec2(2.5f, -6.5f) * k;
        c.Line(at + new Vec2(1.5f, -5) * k, fuse, new Rgba(150, 120, 80).WithAlpha(alpha), 1.2f * k);
        float sp = 0.5f + 0.5f * MathF.Sin(time * 40);
        c.FillCircle(fuse, (1.5f + sp) * k, new Rgba(255, 200, 60, (byte)(220 * alpha)));
    }

    private static void DrawShield(ICanvas c, ShieldDef s, Vec2 hand, int dir, Rgba owner, float alpha, float k, Crest? crest = null)
    {
        DrawShieldBase(c, s, hand, dir, owner, alpha, k);
        if (crest is { } cr && s.Shape != ShieldShape.Riot)
        {
            float r = s.Shape switch { ShieldShape.Buckler => 4.5f, ShieldShape.Round => 7, ShieldShape.Kite => 6, _ => 6.5f } * k;
            DrawCrest(c, hand + new Vec2(dir * 3 * k, s.Shape == ShieldShape.Kite ? -1 * k : 0), r, cr, alpha, small: true);
        }
    }

    private static void DrawShieldBase(ICanvas c, ShieldDef s, Vec2 hand, int dir, Rgba owner, float alpha, float k)
    {
        var center = hand + new Vec2(dir * 3 * k, 0);
        var face = owner.Darker(0.75f).WithAlpha(alpha);
        var rim = new Rgba(200, 200, 210).WithAlpha(alpha);
        switch (s.Shape)
        {
            case ShieldShape.Buckler:
                c.FillCircle(center, 7.5f * k, rim); c.FillCircle(center, 6 * k, face); c.FillCircle(center, 1.8f * k, rim);
                break;
            case ShieldShape.Round:
                c.FillCircle(center, 11 * k, rim); c.FillCircle(center, 9.5f * k, face); c.FillCircle(center, 2.2f * k, rim);
                break;
            case ShieldShape.Kite:
            {
                Vec2[] Shape(float m) => new[]
                {
                    center + new Vec2(-7 * m, -10 * m), center + new Vec2(7 * m, -10 * m),
                    center + new Vec2(7 * m, 1 * m), center + new Vec2(0, 14 * m), center + new Vec2(-7 * m, 1 * m),
                };
                c.FillPolygon(Shape(1.15f * k), rim); c.FillPolygon(Shape(k), face);
                break;
            }
            case ShieldShape.Tower:
                c.FillRect(center.X - 8 * k, center.Y - 20 * k, 16 * k, 38 * k, rim);
                c.FillRect(center.X - 6.5f * k, center.Y - 18.5f * k, 13 * k, 35 * k, face);
                break;
            case ShieldShape.Riot:
                c.FillRect(center.X - 8.5f * k, center.Y - 22 * k, 17 * k, 42 * k, new Rgba(40, 45, 55).WithAlpha(alpha));
                c.FillRect(center.X - 7 * k, center.Y - 20.5f * k, 14 * k, 39 * k, new Rgba(170, 200, 220, (byte)(120 * alpha)));
                c.FillRect(center.X - 7 * k, center.Y - 12 * k, 14 * k, 3 * k, new Rgba(240, 240, 245, (byte)(200 * alpha)));
                break;
        }
    }

    /// <summary>A bright version of a fighter's colour, for plasma and lasers.</summary>
    private static Rgba Glow(Rgba col, float alpha, float strength = 1f) =>
        new((byte)((col.R + 2 * 255) / 3), (byte)((col.G + 2 * 255) / 3), (byte)((col.B + 2 * 255) / 3), (byte)(255 * alpha * strength));

    /// <summary>A humming energy blade: a soft glow, the colour, and a white-hot core.</summary>
    private static void Plasma(ICanvas c, Vec2 a, Vec2 b, Rgba col, float alpha, float k, float time)
    {
        float hum = 0.85f + 0.15f * MathF.Sin(time * 37);
        var bright = new Rgba((byte)Math.Min(255, col.R + 60), (byte)Math.Min(255, col.G + 60), (byte)Math.Min(255, col.B + 60));
        if (c.Rich)
        {
            c.Additive(true);
            c.Glow((a + b) * 0.5f, ((b - a).Length * 0.6f + 8) , bright.WithAlpha(alpha * 0.35f * hum));
            c.Line(a, b, bright.WithAlpha(alpha * 0.35f * hum), 12f * k);
            c.Additive(false);
        }
        c.Line(a, b, bright.WithAlpha(alpha * 0.28f * hum), 8.5f * k);
        c.Line(a, b, bright.WithAlpha(alpha * 0.9f), 4f * k);
        c.Line(a, b, new Rgba(255, 255, 255, (byte)(255 * alpha)), 1.7f * k);
        c.FillCircle(b, 2f * k, new Rgba(255, 255, 255, (byte)(255 * alpha)));
    }

    // ---------------------------------------------------------------- projectiles, strikes, terrain

    public static void DrawProjectile(ICanvas c, Projectile p, float time)
    {
        if (DrawProjectileV5(c, p, time)) return;
        switch (p.Kind)
        {
            case WeaponShape.ThrowingAxe:
            {
                var wd = Vec2.Polar(p.Spin, 1);
                var edge = new Vec2(-wd.Y, wd.X);
                DrawHandAxe(c, p.Pos - wd * 6, wd, edge, 1, 1);
                break;
            }
            case WeaponShape.Bomb:
                DrawBomb(c, p.Pos, 1, 1, time, p.Fuse >= 0 && p.Fuse < 0.3f && MathF.Sin(time * 50) > 0);
                break;
            case WeaponShape.HealStaff:
                c.FillCircle(p.Pos, 7, new Rgba(255, 245, 170, 110));
                c.FillCircle(p.Pos, 3.5f, new Rgba(255, 255, 230, 245));
                break;
            case WeaponShape.NecroStaff:
            {
                var back = p.Vel.Normalized * -1;
                c.FillCircle(p.Pos + back * 7, 3, new Rgba(90, 30, 120, 140));
                c.FillCircle(p.Pos, 6.5f, new Rgba(150, 70, 200, 120));
                c.FillCircle(p.Pos, 3.5f, new Rgba(210, 160, 255, 240));
                break;
            }
            case WeaponShape.Sling when p.CannonBall:
                c.Line(p.Pos - p.Vel.Normalized * 20, p.Pos, new Rgba(214, 212, 206, 120), 5);
                c.FillCircle(p.Pos, 5.6f, Halo); c.FillCircle(p.Pos, 4.4f, new Rgba(48, 50, 58)); c.FillCircle(p.Pos + new Vec2(-1.4f, -1.4f), 1.3f, new Rgba(130, 134, 146));
                break;
            case WeaponShape.Sling when p.Boulder:
                c.FillCircle(p.Pos, 8, Halo);
                c.FillCircle(p.Pos, 6.5f, new Rgba(120, 115, 105));
                c.FillCircle(p.Pos + new Vec2(-2, -2), 2, new Rgba(150, 145, 135));
                break;
            case WeaponShape.Sling when p.Owner.Alien == AlienKind.Blob:
                c.FillCircle(p.Pos, 6, new Rgba(120, 230, 90, 110));
                c.FillCircle(p.Pos, 4, new Rgba(90, 200, 70, 240));
                c.FillCircle(p.Pos + new Vec2(-1.5f, -1.5f), 1.3f, new Rgba(230, 255, 220, 220));
                break;
            case WeaponShape.Sling:
                c.FillCircle(p.Pos, 3.6f, Halo);
                c.FillCircle(p.Pos, 2.6f, new Rgba(120, 120, 125));
                break;
            case WeaponShape.LaserPistol or WeaponShape.LaserRifle:
            {
                var d = p.Vel.Normalized;
                float len = p.Kind == WeaponShape.LaserRifle ? 30 : 18;
                var col = p.Owner.Color;
                var bright = new Rgba((byte)Math.Min(255, col.R + 70), (byte)Math.Min(255, col.G + 70), (byte)Math.Min(255, col.B + 70));
                c.Line(p.Pos - d * len, p.Pos, bright.WithAlpha(0.3f), 7);
                c.Line(p.Pos - d * len, p.Pos, bright, 3.2f);
                c.Line(p.Pos - d * (len - 3), p.Pos, Rgba.White, 1.4f);
                break;
            }
            case WeaponShape.FireStaff:
            {
                var back = p.Vel.Normalized * -1;
                c.FillCircle(p.Pos + back * 10, 2.5f, new Rgba(220, 60, 20, 150));
                c.FillCircle(p.Pos + back * 5, 4, new Rgba(250, 130, 20, 190));
                c.FillCircle(p.Pos, 6.5f, new Rgba(255, 150, 30, 120));
                c.FillCircle(p.Pos, 4, new Rgba(255, 225, 110, 240));
                break;
            }
            default:
                DrawArrow(c, p.Pos, MathF.Atan2(p.Vel.Y, p.Vel.X), p.Kind, 1f);
                break;
        }
    }

    public static void DrawArrow(ICanvas c, Vec2 pos, float angle, WeaponShape kind, float alpha)
    {
        var d = Vec2.Polar(angle, 1);
        float len = kind == WeaponShape.Bow ? 22 : kind is WeaponShape.Javelin or WeaponShape.SunSpear ? 36 : 13;
        c.Line(pos - d * len, pos, Halo.WithAlpha(alpha * 0.8f), 3.6f);
        c.Line(pos - d * len, pos, (kind is WeaponShape.Bow or WeaponShape.Javelin ? Wood : kind == WeaponShape.SunSpear ? new Rgba(220, 180, 80) : DarkSteel).WithAlpha(alpha), 1.6f);
        var n = new Vec2(-d.Y, d.X);
        c.FillPolygon(new[] { pos + d * 6, pos + n * 3 - d * 1, pos - n * 3 - d * 1 }, DarkSteel.WithAlpha(alpha));
        if (kind is WeaponShape.Javelin or WeaponShape.SunSpear) return;
        // fletching sweeps backward from the shaft
        c.Line(pos - d * (len - 5), pos - d * (len + 1) + n * 3f, new Rgba(220, 60, 60, (byte)(255 * alpha)), 1.4f);
        c.Line(pos - d * (len - 5), pos - d * (len + 1) - n * 3f, new Rgba(220, 60, 60, (byte)(255 * alpha)), 1.4f);
    }

    private static void DrawStuck(ICanvas c, StuckProjectile s)
    {
        float a = MathUtil.Clamp01(s.Life);
        var d = Vec2.Polar(s.Angle, 1);
        if (s.Kind == WeaponShape.ThrowingAxe)
        {
            // Blade buried in the floor, handle sticking up.
            var wd = new Vec2(-d.X * 0.4f, -1).Normalized;
            DrawHandAxe(c, s.Pos - wd * 10, wd, new Vec2(-wd.Y, wd.X), a, 1);
            return;
        }
        // Draw it half buried: the tip sits below ground level, so shift it back.
        DrawArrow(c, s.Pos + d * 3, s.Angle, s.Kind, a);
    }

    private static void DrawStrike(Game g, ICanvas c, Strike s)
    {
        var floor = new Vec2(s.X, g.Ground - s.FloorY);
        float top = Math.Max(2, floor.Y - 320);
        if (s.Meteor) { DrawMeteor(g, c, s, floor); return; }
        if (!s.Fired)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 25);
            c.FillEllipse(floor, 15, 3.2f, new Rgba(120, 180, 255, (byte)(70 + 90 * pulse)));
            c.FillEllipse(new Vec2(s.X, top + 6), 24, 7, new Rgba(80, 85, 105, 110));
            c.FillEllipse(new Vec2(s.X + 10, top + 3), 16, 6, new Rgba(80, 85, 105, 90));
            return;
        }
        float a = MathUtil.Clamp01(s.BoltTime / 0.28f);
        var pts = new List<Vec2>();
        int n = 9;
        for (int i = 0; i <= n; i++)
        {
            float y = MathUtil.Lerp(top, floor.Y, i / (float)n);
            float jitter = i == 0 || i == n ? 0 : MathF.Sin(i * 12.9f + s.X * 0.37f + g.Time * 30) * 9;
            pts.Add(new Vec2(s.X + jitter, y));
        }
        for (int i = 0; i < n; i++) c.Line(pts[i], pts[i + 1], new Rgba(150, 200, 255, (byte)(130 * a)), 8);
        for (int i = 0; i < n; i++) c.Line(pts[i], pts[i + 1], new Rgba(255, 255, 255, (byte)(255 * a)), 2.6f);
        c.FillEllipse(floor, 24, 5, new Rgba(200, 225, 255, (byte)(160 * a)));
    }

    private static void DrawMeteor(Game g, ICanvas c, Strike s, Vec2 floor)
    {
        if (s.Fired)
        {
            float a = MathUtil.Clamp01(s.BoltTime / 0.5f);
            c.FillEllipse(floor, 34 * (1.4f - a * 0.4f), 6, new Rgba(60, 40, 30, (byte)(150 * a))); // crater
            if (c.Rich) c.Glow(floor + new Vec2(0, -10), 60 * (1.3f - a * 0.3f), new Rgba(255, 140, 40, (byte)(170 * a)));
            return;
        }
        float k = MathUtil.Clamp01(1 - s.Timer / 0.9f);
        float pulse = 0.5f + 0.5f * MathF.Sin(g.Time * 20);
        c.FillEllipse(floor, 22, 4, new Rgba(255, 120, 40, (byte)(60 + 80 * pulse))); // target glow
        var start = new Vec2(floor.X - 180, Math.Max(-40, floor.Y - 520));
        var pos = start + (floor - start) * (k * k);
        var dir = (floor - start) / Math.Max(1, (floor - start).Length);
        for (int i = 6; i >= 1; i--)
        {
            var tp = pos - dir * (i * 9);
            c.FillCircle(tp, 9 - i * 0.9f, new Rgba(255, (byte)(200 - i * 20), 60, (byte)(200 - i * 28)));
        }
        if (c.Rich) c.Glow(pos, 30, new Rgba(255, 150, 50, 160));
        c.FillCircle(pos, 9, new Rgba(90, 60, 45));
        c.FillCircle(pos + new Vec2(-2, -2), 4, new Rgba(140, 100, 70));
    }

    private static void DrawPlatform(Game g, ICanvas c, Platform p)
    {
        float y = g.Ground - p.Height;
        c.FillRect(p.Left - 1.5f, y - 1.5f, p.Width + 3, 9, new Rgba(255, 255, 255, 150));
        c.FillRect(p.Left, y, p.Width, 6, new Rgba(125, 98, 70, 225));
        c.Line(new Vec2(p.Left, y + 0.6f), new Vec2(p.Right, y + 0.6f), new Rgba(170, 140, 100, 240), 1.4f);
        // little brackets underneath
        for (float x = p.Left + 12; x < p.Right - 6; x += 46)
            c.Line(new Vec2(x, y + 6), new Vec2(x + 5, y + 12), new Rgba(110, 85, 60, 180), 1.6f);
        // Splintered ends where a bomb blew a hole in it.
        var splinter = new Rgba(150, 118, 85, 235);
        if (p.Label == "cutL") c.FillPolygon(new[] { new Vec2(p.Left, y), new Vec2(p.Left - 6, y + 1), new Vec2(p.Left - 2, y + 3), new Vec2(p.Left - 7, y + 5), new Vec2(p.Left, y + 6) }, splinter);
        if (p.Label == "cutR") c.FillPolygon(new[] { new Vec2(p.Right, y), new Vec2(p.Right + 6, y + 1), new Vec2(p.Right + 2, y + 3), new Vec2(p.Right + 7, y + 5), new Vec2(p.Right, y + 6) }, splinter);
    }

    private static void DrawPickup(ICanvas c, Pickup p)
    {
        float a = MathUtil.Clamp01(p.Life / 2f);
        if (p.Chest) { DrawChest(c, p, a); return; }
        if (p.Food)
        {
            // a roast drumstick
            var at = p.Pos;
            c.Line(at + new Vec2(1, 1), at + new Vec2(9, -3), Halo.WithAlpha(a), 4.4f);
            c.Line(at + new Vec2(1, 1), at + new Vec2(9, -3), new Rgba(245, 240, 225).WithAlpha(a), 2.4f);
            c.FillCircle(at + new Vec2(9.5f, -4), 1.8f, new Rgba(245, 240, 225).WithAlpha(a));
            c.FillCircle(at + new Vec2(10, -2.5f), 1.8f, new Rgba(245, 240, 225).WithAlpha(a));
            c.FillEllipse(at + new Vec2(-3, 2), 7.5f, 5.8f, Halo.WithAlpha(a));
            c.FillEllipse(at + new Vec2(-3, 2), 6.5f, 4.8f, new Rgba(170, 95, 40).WithAlpha(a));
            c.FillEllipse(at + new Vec2(-5, 0), 2.6f, 1.4f, new Rgba(215, 150, 80).WithAlpha(a));
            return;
        }
        var wood = new Rgba(150, 100, 50).WithAlpha(a);
        var dark = new Rgba(90, 60, 30).WithAlpha(a);
        c.FillRect(p.Pos.X - 9, p.Pos.Y - 7, 18, 14, new Rgba(255, 255, 255, (byte)(150 * a)));
        c.FillRect(p.Pos.X - 8, p.Pos.Y - 6, 16, 12, wood);
        c.Line(p.Pos + new Vec2(-8, -6), p.Pos + new Vec2(8, 6), dark, 1.5f);
        c.Line(p.Pos + new Vec2(-8, 6), p.Pos + new Vec2(8, -6), dark, 1.5f);
        c.Text(p.Loadout.Describe, p.Pos + new Vec2(0, -20), 7.5f, new Rgba(90, 60, 30).WithAlpha(a), true);
    }

    private static void DrawChest(ICanvas c, Pickup p, float a)
    {
        var pos = p.Pos;
        var wood = new Rgba(140, 85, 35).WithAlpha(a);
        var dark = new Rgba(80, 50, 20).WithAlpha(a);
        var gold = new Rgba(240, 190, 30).WithAlpha(a);
        if (p.VY > 0)
        {
            // Parachute: a striped canopy with strings to the corners.
            var top = pos + new Vec2(0, -46);
            for (int i = 0; i < 4; i++)
            {
                float x0 = -24 + i * 12;
                var col = i % 2 == 0 ? new Rgba(230, 70, 60, 230) : new Rgba(250, 245, 235, 230);
                c.FillPolygon(new[] { top + new Vec2(x0, 6), top + new Vec2(x0 + 2, -4 - (i is 1 or 2 ? 4 : 0)), top + new Vec2(x0 + 12, -4 - (i is 1 or 2 ? 4 : 0)), top + new Vec2(x0 + 12, 6) }, col);
            }
            foreach (float sx in new[] { -24f, -8f, 8f, 24f })
                c.Line(top + new Vec2(sx, 6), pos + new Vec2(sx * 0.4f, -9), new Rgba(90, 90, 90, 200), 0.8f);
        }
        c.FillRect(pos.X - 12, pos.Y - 10, 24, 18, new Rgba(255, 255, 255, (byte)(150 * a)));
        c.FillRect(pos.X - 11, pos.Y - 4, 22, 11, wood);
        c.FillEllipse(pos + new Vec2(0, -5), 11, 5, wood.Darker(1.1f));
        c.FillRect(pos.X - 11, pos.Y - 5, 22, 2, dark);
        c.FillRect(pos.X - 8, pos.Y - 9, 2.5f, 16, gold);
        c.FillRect(pos.X + 5.5f, pos.Y - 9, 2.5f, 16, gold);
        c.FillRect(pos.X - 2, pos.Y - 4, 4, 4, gold);
        if (p.VY == 0 && (int)(p.Life * 3) % 3 == 0) c.FillCircle(pos + new Vec2(7, -10), 1.6f, new Rgba(255, 250, 200, (byte)(230 * a)));
        c.Text("treasure", pos + new Vec2(0, -24), 7.5f, gold.Darker(0.7f), true);
    }

    private static void DrawCommentary(Game g, ICanvas c)
    {
        if (g.Commentary.Count == 0 || g.Height < 150 || g.AgeBanner != null && g.Height < 260) return;   // a new age has the top to itself
        const float size = 8.5f;
        float w = Math.Min(g.Width - 40, g.Commentary.Max(l => l.Text.Length) * size * 0.55f + 30);
        float lineH = size + 5;
        float h = g.Commentary.Count * lineH + 8;
        float x = g.Width / 2 - w / 2, y = 24;
        float fade = MathUtil.Clamp01((Game.CommentLife - g.Commentary[^1].Age) * 2);
        c.FillRect(x, y, w, h, new Rgba(255, 255, 255, (byte)(165 * fade)));
        c.FillRect(x, y, 3, h, new Rgba(200, 140, 0, (byte)(220 * fade)));
        for (int i = 0; i < g.Commentary.Count; i++)
        {
            var l = g.Commentary[i];
            float la = MathUtil.Clamp01((Game.CommentLife - l.Age) * 1.5f) * MathUtil.Clamp01(l.Age * 6);
            c.Text(l.Text, new Vec2(x + 10, y + 4 + i * lineH), size, l.Color.Darker(0.85f).WithAlpha(la), false);
        }
    }

    // ---------------------------------------------------------------- weather, seasons and night

    private static void DrawSky(Game g, ICanvas c)
    {
        if (g.Night < 0.3f || g.Height < 260) return;
        float a = (g.Night - 0.3f) / 0.7f;
        // A few twinkling stars and the moon, high in the arena.
        var rng = new Random(7);
        int stars = (int)(g.Width / 60);
        for (int i = 0; i < stars; i++)
        {
            float x = rng.NextSingle() * g.Width, y = 8 + rng.NextSingle() * Math.Min(160, g.Height * 0.3f);
            float tw = 0.5f + 0.5f * MathF.Sin(g.Time * (1 + rng.NextSingle() * 2) + i);
            c.FillCircle(new Vec2(x, y), 1.1f + tw * 0.5f, new Rgba(255, 250, 210, (byte)(170 * a * (0.5f + 0.5f * tw))));
        }
        var moon = new Vec2(g.Width * 0.3f, 34);
        c.FillCircle(moon, 17, new Rgba(255, 250, 220, (byte)(40 * a)));
        c.FillCircle(moon, 12, new Rgba(250, 245, 215, (byte)(230 * a)));
        c.FillCircle(moon + new Vec2(-3, -2), 2.2f, new Rgba(220, 215, 190, (byte)(200 * a)));
        c.FillCircle(moon + new Vec2(4, 3), 1.6f, new Rgba(220, 215, 190, (byte)(200 * a)));
    }

    private static void DrawGroundCover(Game g, ICanvas c)
    {
        if (g.SnowDepth > 0.2f)
        {
            float d = g.SnowDepth;
            var snow = new Rgba(250, 252, 255, 235);
            foreach (var p in g.Platforms)
            {
                float y = g.Ground - p.Height;
                if (!p.Drawn) { c.FillRect(0, y - d + 1, g.Width, d, snow); continue; }
                c.FillRect(p.Left - 1, y - d * 0.8f, p.Width + 2, d * 0.8f, snow);
                c.FillCircle(new Vec2(p.Left, y - d * 0.4f), d * 0.45f, snow);
                c.FillCircle(new Vec2(p.Right, y - d * 0.4f), d * 0.45f, snow);
            }
            foreach (var fort in g.Forts)
                c.FillRect(fort.X - fort.Width / 2, g.Ground - (fort.Level == 1 ? fort.Height : 40) - 6 - d * 0.6f, fort.Width, d * 0.6f, snow);
        }
        if (g.Season == Season.Spring && g.Settings.SeasonalTouches && g.Settings.Weather != WeatherSetting.Off)
        {
            // Little flowers along the ground.
            var rng = new Random(11);
            for (float x = 20 + rng.NextSingle() * 40; x < g.Width - 10; x += 50 + rng.NextSingle() * 70)
            {
                var col = rng.Next(4) switch { 0 => new Rgba(240, 90, 120), 1 => new Rgba(250, 210, 60), 2 => new Rgba(170, 110, 230), _ => new Rgba(255, 255, 255) };
                var top = new Vec2(x + MathF.Sin(g.Time * 1.5f + x) * 0.8f, g.Ground - 8);
                c.Line(new Vec2(x, g.Ground), top, new Rgba(70, 150, 60), 1.2f);
                for (int k = 0; k < 4; k++) c.FillCircle(top + Vec2.Polar(k * MathF.PI / 2, 1.8f), 1.5f, col);
                c.FillCircle(top, 1.1f, new Rgba(250, 230, 120));
            }
        }
    }

    private static Vec2 LanternPos(Game g, Fighter f) => new(f.X - f.Facing * 9 * f.Size, g.Ground - f.Y - 30 * f.Size);

    private static bool HasLantern(Game g, Fighter f) =>
        g.Night > 0.15f && f.Alive && f.Ragdoll == null && f.State is not (FState.Waiting or FState.Dead) && !f.IsBoss;

    private static void DrawLanternGlow(Game g, ICanvas c)
    {
        if (g.Night <= 0.15f) return;
        float a = g.Night;
        float flick = 1 + 0.06f * MathF.Sin(g.Time * 13);
        foreach (var f in g.Fighters)
        {
            if (!HasLantern(g, f)) continue;
            var p = LanternPos(g, f);
            if (c.Rich) { c.Additive(true); c.Glow(p, 80 * flick, new Rgba(255, 190, 90, (byte)(70 * a))); c.Additive(false); continue; }
            c.FillCircle(p, 46 * flick, new Rgba(255, 200, 90, (byte)(16 * a)));
            c.FillCircle(p, 30 * flick, new Rgba(255, 200, 90, (byte)(20 * a)));
            c.FillCircle(p, 16 * flick, new Rgba(255, 210, 110, (byte)(30 * a)));
        }
        // a torch stuck in the ground at each end of the wall, until the Iron Age puts braziers by the gate
        foreach (var fort in g.Forts)
        {
            if (g.LookOf(fort.Team, 0) >= Age.Iron) continue;
            foreach (int side in new[] { -1, 1 })
            {
                var t = new Vec2(fort.X + side * (fort.Width / 2 - 3), g.Ground - 24);
                if (c.Rich) HearthGlow(c, t, 34 * flick, new Rgba(255, 170, 60, (byte)(90 * a)));
                else c.FillCircle(t, 18 * flick, new Rgba(255, 170, 60, (byte)(22 * a)));
                c.Line(new Vec2(t.X, g.Ground), t, new Rgba(90, 60, 35), 2);
                c.FillCircle(t + new Vec2(0, -2), 3.2f * flick, new Rgba(255, 150, 40, (byte)(230 * a)));
                c.FillCircle(t + new Vec2(0, -3), 1.8f, new Rgba(255, 240, 150, (byte)(240 * a)));
            }
        }
    }

    private static void DrawLantern(Game g, ICanvas c, Fighter f)
    {
        if (!HasLantern(g, f)) return;
        var p = LanternPos(g, f);
        float sway = MathF.Sin(g.Time * 3 + f.X * 0.02f) * 1.5f;
        var hook = p + new Vec2(f.Facing * 3, -6 * f.Size);
        var body = p + new Vec2(sway, 0);
        float s = f.Size;
        c.Line(hook, body + new Vec2(0, -4 * s), Ink, 1);
        c.FillRect(body.X - 3 * s, body.Y - 4 * s, 6 * s, 8 * s, new Rgba(60, 55, 50));
        c.FillRect(body.X - 2 * s, body.Y - 3 * s, 4 * s, 6 * s, new Rgba(255, 215, 110, (byte)(255 * Math.Min(1, g.Night * 1.5f))));
    }

    private static void DrawWeather(Game g, ICanvas c)
    {
        foreach (var d in g.Drops)
        {
            switch (d.Kind)
            {
                case 0:
                    c.Line(d.Pos, d.Pos - d.Vel * 0.018f, new Rgba(120, 150, 200, 150), 1.1f);
                    break;
                case 1:
                    c.FillCircle(d.Pos, 2.3f, new Rgba(150, 170, 200, 110));
                    c.FillCircle(d.Pos, 1.7f, new Rgba(255, 255, 255, 240));
                    break;
                case 2:
                {
                    float ang = MathF.Sin(d.Phase * 3) * 1.2f;
                    var dir = Vec2.Polar(ang, 3.5f);
                    c.FillPolygon(new[] { d.Pos - dir, d.Pos + Vec2.Polar(ang + 1.57f, 1.8f), d.Pos + dir, d.Pos + Vec2.Polar(ang - 1.57f, 1.8f) }, d.Color.WithAlpha(MathUtil.Clamp01(d.Life)));
                    break;
                }
                default:
                {
                    float on = MathF.Max(0, MathF.Sin(d.Phase * 2.3f));
                    if (on > 0.1f)
                    {
                        c.FillCircle(d.Pos, 4, new Rgba(220, 255, 120, (byte)(50 * on * g.Night)));
                        c.FillCircle(d.Pos, 1.4f, new Rgba(240, 255, 160, (byte)(230 * on * g.Night)));
                    }
                    break;
                }
            }
        }
        if (g.BoltTime < 0.35f)
        {
            // Distant lightning: a jagged bolt from the top of the arena.
            var rng = new Random((int)(g.BoltX * 10));
            float a = 1 - g.BoltTime / 0.35f;
            var p = new Vec2(g.BoltX, 0);
            float bottom = g.Ground - 10;
            while (p.Y < bottom)
            {
                var n = new Vec2(p.X + (rng.NextSingle() - 0.5f) * 30, Math.Min(bottom, p.Y + 20 + rng.NextSingle() * 25));
                c.Line(p, n, new Rgba(200, 220, 255, (byte)(90 * a)), 6);
                c.Line(p, n, new Rgba(255, 255, 255, (byte)(240 * a)), 2);
                p = n;
            }
        }
    }

    // ---------------------------------------------------------------- forts

    private static void Flag(Game g, ICanvas c, Vec2 top, float len, float h, Rgba col, int dir)
    {
        var pts = new Vec2[7];
        for (int i = 0; i < 4; i++)
        {
            float k = i / 3f;
            float wave = MathF.Sin(g.Time * 5 - k * 3 + top.X * 0.05f) * 2.2f * k;
            pts[i] = top + new Vec2(dir * len * k, wave);
            pts[6 - i] = top + new Vec2(dir * len * k, h + wave);
        }
        // Swallowtail notch.
        pts[4] = top + new Vec2(dir * len * 0.82f, h * 0.5f + MathF.Sin(g.Time * 5 - 2.4f) * 2);
        var shape = new[] { pts[0], pts[1], pts[2], pts[3], pts[4], pts[3] + new Vec2(0, h), pts[5], pts[6] };
        c.FillPolygon(shape, col);
    }

    private static void DrawFort(Game g, ICanvas c, Fort fort)
    {
        float baseY = g.Ground;
        float w = fort.Width, h = fort.Height, x0 = fort.X - w / 2, x1 = fort.X + w / 2;
        int outward = fort.Team == 0 ? -1 : 1; // towers stand on the screen-edge side
        var team = Game.TeamColors[fort.Team];
        var wood = new Rgba(125, 85, 50, 235);
        var woodDark = new Rgba(90, 60, 35, 235);
        var stone = new Rgba(150, 148, 140, 235);
        var stoneDark = new Rgba(110, 108, 100, 235);
        int culture = g.CultureOf(fort.Team);
        var look = g.LookOf(fort.Team, 0);
        DrawFortBehind(g, c, fort, look);
        if (look == Age.Wood && fort.Level > 1 && culture != Game.Northern) DrawFortWood(g, c, fort, culture);   // the Northern hall is timber already
        else switch (culture)
        {
            case Game.Japanese: DrawFortJapanese(g, c, fort); break;
            case Game.Highland: DrawFortHighland(g, c, fort); break;
            case Game.Harbour: DrawFortHarbour(g, c, fort); break;
            case Game.Northern: DrawFortNorthern(g, c, fort); break;
            case Game.Desert: DrawFortDesert(g, c, fort); break;
            default: DrawFortEuropean(g, c, fort); break;
        }
        DrawFortDressing(g, c, fort, look);
        if (g.ChangingOver(fort.Team, 0) is >= 0 and var change) DrawChangeOver(g, c, change, fort.X, w / 2, h + 8, baseY);
        if (g.OccupiedTeam == fort.Team)
        {
            // an alien force field over the captured castle, and their flag on top
            float pulse = 0.75f + 0.25f * MathF.Sin(g.Time * 3);
            c.Additive(true);
            c.Glow(new Vec2(fort.X, baseY - h * 0.5f), w * 0.9f, new Rgba(90, 255, 120, (byte)(90 * pulse)));
            c.Additive(false);
            var dome = new List<Vec2>();
            for (int k = 0; k <= 16; k++) { float ang = MathF.PI + MathF.PI * k / 16; dome.Add(new Vec2(fort.X + MathF.Cos(ang) * (w / 2 + 8), baseY + MathF.Sin(ang) * (h + 16))); }
            c.FillPolygon(dome.ToArray(), new Rgba(120, 255, 140, (byte)(38 * pulse)));
            for (int k = 0; k < 16; k++) c.Line(dome[k], dome[k + 1], new Rgba(150, 255, 160, (byte)(170 * pulse)), 1.2f);
            float fy = baseY - h - 16;
            c.Line(new Vec2(fort.X, fy), new Vec2(fort.X, fy - 22), new Rgba(170, 180, 195), 1.4f);
            var fl = new Vec2(fort.X, fy - 22);
            float wave = MathF.Sin(g.Time * 4) * 1.5f;
            c.FillPolygon(new[] { fl, fl + new Vec2(15, 1 + wave), fl + new Vec2(15, 9 + wave), fl + new Vec2(0, 10) }, new Rgba(70, 200, 80, 240));
            c.FillEllipse(fl + new Vec2(7.5f, 5 + wave * 0.5f), 3.5f, 2.4f, new Rgba(235, 255, 235));
            c.FillCircle(fl + new Vec2(8, 5 + wave * 0.5f), 1.3f, new Rgba(20, 30, 20));
        }
        if (fort.Flash > 0) c.FillRect(x0, baseY - h, w, h, new Rgba(255, 255, 255, 90));
        if (fort.Hp < fort.MaxHp - 0.5f)
        {
            float bw = w * 0.8f, by = baseY - h - 40;
            c.FillRect(fort.X - bw / 2, by, bw, 4, new Rgba(40, 40, 40, 160));
            c.FillRect(fort.X - bw / 2, by, bw * Math.Clamp(fort.Hp / fort.MaxHp, 0, 1), 4, team);
        }
        if (g.RaidTeam == 1 - fort.Team && (int)(g.Time * 3) % 2 == 0)
            c.Text("under attack!", new Vec2(fort.X - outward * 10, baseY - h - 54), 8, team, true);
    }

    private static void DrawLadder(Game g, ICanvas c, Ladder l)
    {
        float a = MathUtil.Clamp01(l.Life / 3);
        float bottom = g.Ground - l.Bottom, top = g.Ground - l.Top;
        float built = MathUtil.Lerp(bottom, top - 6, l.Build);
        var wood = new Rgba(140, 100, 55).WithAlpha(a);
        c.Line(new Vec2(l.X - 6, bottom), new Vec2(l.X - 6, built), Halo.WithAlpha(a), 4.4f);
        c.Line(new Vec2(l.X + 6, bottom), new Vec2(l.X + 6, built), Halo.WithAlpha(a), 4.4f);
        c.Line(new Vec2(l.X - 6, bottom), new Vec2(l.X - 6, built), wood, 2.4f);
        c.Line(new Vec2(l.X + 6, bottom), new Vec2(l.X + 6, built), wood, 2.4f);
        for (float y = bottom - 8; y > built; y -= 12) c.Line(new Vec2(l.X - 6, y), new Vec2(l.X + 6, y), wood, 1.8f);
    }

    private static void DrawBarricade(Game g, ICanvas c, Barricade b)
    {
        if (b.Build <= 0) return;
        float gy = g.Ground;
        float h = Barricade.Height * b.Build;
        var wood = new Rgba(135, 92, 50, 235);
        var dark = new Rgba(90, 60, 32, 235);
        // Crossed stakes and planks.
        c.FillRect(b.X - 9, gy - h, 18, h, Halo.WithAlpha(0.6f));
        for (int i = -1; i <= 1; i++) c.FillRect(b.X + i * 6 - 2.5f, gy - h, 5, h, wood);
        if (b.Build >= 1)
        {
            c.Line(new Vec2(b.X - 14, gy), new Vec2(b.X + 10, gy - h - 4), dark, 2.4f);
            c.Line(new Vec2(b.X + 14, gy), new Vec2(b.X - 10, gy - h - 4), dark, 2.4f);
            c.FillRect(b.X - 9, gy - h * 0.55f, 18, 3, dark);
        }
        if (b.Flash > 0) c.FillRect(b.X - 9, gy - h, 18, h, new Rgba(255, 255, 255, 90));
        if (b.Standing && b.Hp < Barricade.MaxHp - 1) c.FillRect(b.X - 10, gy - h - 10, 20 * b.Hp / Barricade.MaxHp, 3, Game.TeamColors[b.Team]);
    }

    private static void DrawSiege(Game g, ICanvas c, SiegeEngine e)
    {
        float a = MathUtil.Clamp01(e.Fade);
        int d = e.Facing;
        float gy = g.Ground;
        var wood = new Rgba(130, 90, 50).WithAlpha(a);
        var dark = new Rgba(85, 58, 32).WithAlpha(a);
        var iron = new Rgba(80, 85, 95).WithAlpha(a);
        var team = Game.TeamColors[e.Team].WithAlpha(a);
        void Wheel(float x)
        {
            var hub = new Vec2(x, gy - 7);
            c.FillCircle(hub, 7.5f, Halo.WithAlpha(a));
            c.FillCircle(hub, 6.5f, dark);
            c.FillCircle(hub, 4.5f, wood);
            for (int i = 0; i < 3; i++) c.Line(hub - Vec2.Polar(e.Wheel + i * 1.05f, 5), hub + Vec2.Polar(e.Wheel + i * 1.05f, 5), dark, 1.2f);
        }
        if (e.Dead)
        {
            // Broken planks.
            for (int i = -2; i <= 2; i++) c.Line(new Vec2(e.X + i * 9, gy - 2), new Vec2(e.X + i * 9 + 7, gy - 8 - (i & 1) * 4), wood, 3);
            return;
        }
        switch (e.Kind)
        {
            case SiegeKind.Catapult:
            {
                c.FillRect(e.X - 24, gy - 16, 48, 6, wood);
                c.Line(new Vec2(e.X - d * 4, gy - 16), new Vec2(e.X + d * 4, gy - 34), wood, 4);
                c.Line(new Vec2(e.X + d * 12, gy - 16), new Vec2(e.X + d * 4, gy - 34), wood, 4);
                // The throwing arm: cocked back, then whipping forward on a shot.
                float ang = MathUtil.Lerp(-0.25f, -1.75f, e.Swing > 0.7f ? (e.Swing - 0.7f) / 0.3f : 0);
                var pivot = new Vec2(e.X + d * 4, gy - 30);
                var end = pivot + new Vec2(-d * MathF.Cos(ang) * 30, MathF.Sin(ang) * 30);
                c.Line(pivot, end, dark, 3.2f);
                c.FillEllipse(end, 6, 3, dark);
                if (e.Cooldown > 0.5f && e.Swing < 0.3f) c.FillCircle(end + new Vec2(0, -3), 4, new Rgba(120, 115, 105).WithAlpha(a));
                Wheel(e.X - 16); Wheel(e.X + 16);
                break;
            }
            case SiegeKind.Ballista:
            {
                c.FillRect(e.X - 22, gy - 14, 44, 5, wood);
                c.Line(new Vec2(e.X, gy - 14), new Vec2(e.X, gy - 24), wood, 4);
                var front = new Vec2(e.X + d * 20, gy - 26);
                var back = new Vec2(e.X - d * 16, gy - 26);
                c.Line(back, front, dark, 4);
                var l1 = front + new Vec2(-d * 6, -14); var l2 = front + new Vec2(-d * 6, 14);
                c.Line(front, l1, iron, 2.4f); c.Line(front, l2, iron, 2.4f);
                var nock = e.Swing > 0.6f ? front + new Vec2(-d * 4, 0) : back + new Vec2(d * 4, 0);
                c.Line(l1, nock, StringCol.WithAlpha(a), 1); c.Line(l2, nock, StringCol.WithAlpha(a), 1);
                if (e.Swing < 0.3f) c.Line(nock, front + new Vec2(d * 10, 0), Wood.WithAlpha(a), 2);
                Wheel(e.X - 14); Wheel(e.X + 14);
                break;
            }
            default:
            {
                // A covered ram: a little roofed shed with a swinging log underneath.
                float swing = MathF.Sin(e.Swing * MathF.PI) * 10;
                c.FillPolygon(new[] { new Vec2(e.X - 30, gy - 30), new Vec2(e.X, gy - 46), new Vec2(e.X + 30, gy - 30) }, team.Darker(0.8f));
                c.Line(new Vec2(e.X - 26, gy - 30), new Vec2(e.X - 26, gy - 10), wood, 3);
                c.Line(new Vec2(e.X + 26, gy - 30), new Vec2(e.X + 26, gy - 10), wood, 3);
                var log0 = new Vec2(e.X - d * 28 + d * swing, gy - 19);
                var log1 = new Vec2(e.X + d * 38 + d * swing, gy - 19);
                c.Line(log0, log1, Halo.WithAlpha(a), 9);
                c.Line(log0, log1, dark, 7);
                c.FillCircle(log1, 4.5f, iron);
                Wheel(e.X - 18); Wheel(e.X + 18);
                break;
            }
        }
        if (e.Flash > 0) c.FillRect(e.X - e.HalfWidth, gy - 40, e.HalfWidth * 2, 40, new Rgba(255, 255, 255, 90));
        if (e.Hp < 70) c.FillRect(e.X - 15, gy - 54, 30 * Math.Clamp(e.Hp / 70, 0, 1), 3, team);
    }

    /// <summary>A banner on a pole at the screen edge in the king's colours, with the reign so far.</summary>
    private static void DrawVillages(Game g, ICanvas c)
    {
        if (!g.Settings.Villages) return;
        if (g.Forts.Length == 2) { DrawVillage(g, c, 0, Game.TeamColors[0]); DrawVillage(g, c, 1, Game.TeamColors[1]); }
        else if (g.Mode == GameMode.Duel && g.Tournament == null && g.Settings.Forts && g.CurrentReign is { } r) DrawVillage(g, c, -1, ColorOf(r.King));
    }

    /// <summary>A row of little cottages (roofs in the owner's colour), smoke from the chimneys, lit windows at night,
    /// and a villager pottering between them.</summary>
    private static void DrawVillage(Game g, ICanvas c, int team, Rgba color)
    {
        foreach (var r in g.Ruins) if (r.Team == team) DrawRuin(g, c, r);
        int n = g.HousesOf(team);
        if (n == 0) return;
        int culture = g.CultureOf(team);
        float gy = g.Ground;
        bool lit = g.Night > 0.4f;
        Rising? RisingAt(bool landmark, int i) => g.RisingBuildings.FirstOrDefault(r => r.Team == team && r.Landmark == landmark && r.Index == i);
        void Frame(float x, float halfW, float top)
        {
            // just the timber frame, before the walls go up
            var t = TimberLight;
            c.FillRect(x - halfW, gy - 2, halfW * 2, 2, StoneMid);
            for (float fx = x - halfW; fx <= x + halfW + 0.1f; fx += halfW) c.Line(new Vec2(fx, gy), new Vec2(fx, gy - top * 0.6f), t, 1.4f);
            c.Line(new Vec2(x - halfW, gy - top * 0.6f), new Vec2(x + halfW, gy - top * 0.6f), t, 1.2f);
            c.Line(new Vec2(x - halfW, gy), new Vec2(x, gy - top * 0.6f), t, 0.8f);
        }
        for (int j = 0; j < g.LandmarksOf(team); j++)
        {
            var r = RisingAt(true, j);
            var (hw, top) = BuildingSize(true, culture, j);
            if (r != null && g.Time - r.Start < Rising.Time * 0.4f) Frame(g.LandmarkX(team, j), hw, top);
            else
            {
                var look = g.LookOf(team, n + 1 + j);
                DrawLandmark(g, look == Age.Wood && culture != Game.Northern ? new TimberCanvas(c) : c, team, j, color);
                DrawBuildingDressing(g, c, look, culture, g.LandmarkX(team, j), j, true, team == 1 ? 1 : -1);
                if (g.ChangingOver(team, n + 1 + j) is >= 0 and var change) DrawChangeOver(g, c, change, g.LandmarkX(team, j), hw, top + 4, gy);
            }
            if (r != null) DrawScaffold(g, c, r, hw, top);
        }
        for (int i = 0; i < n; i++)
        {
            float x = g.VillageHouseX(team, i);
            var r = RisingAt(false, i);
            if (r != null && g.Time - r.Start < Rising.Time * 0.4f) Frame(x, 9, 24);
            else if (g.LookOf(team, i + 1) == Age.Wood) DrawHouseWood(g, c, culture, x, i, color, lit, gy);
            else switch (culture)
            {
                case Game.Japanese: DrawHouseJapanese(g, c, x, i, color, lit, gy); break;
                case Game.Highland: DrawHouseHighland(g, c, x, i, color, lit, gy); break;
                case Game.Harbour: DrawHouseHarbour(g, c, x, i, color, lit, gy); break;
                case Game.Northern: DrawHouseNorthern(g, c, x, i, color, lit, gy); break;
                case Game.Desert: DrawHouseDesert(g, c, x, i, color, lit, gy); break;
                default: DrawHouseEuropean(g, c, x, i, color, lit, gy); break;
            }
            if (r == null) DrawBuildingDressing(g, c, g.LookOf(team, i + 1), culture, x, i, false, team == 1 ? 1 : -1);
            if (r == null && g.ChangingOver(team, i + 1) is >= 0 and var changing) DrawChangeOver(g, c, changing, x, 10, 28, gy);
            if (r != null) DrawScaffold(g, c, r, 9, 24);
        }
        int outward = team == 0 ? -1 : 1;
        foreach (var f in g.Fires) if (f.Team == team) DrawBuildingFire(g, c, f, outward);
        if (n >= 2)
        {
            // a villager strolls between the first and last cottage
            float a = g.VillageHouseX(team, 0), b = g.VillageHouseX(team, n - 1);
            float s = (MathF.Sin(g.Time * 0.25f + team * 2) + 1) / 2;
            float vx = a + (b - a) * s;
            int d = MathF.Cos(g.Time * 0.25f + team * 2) * (b - a) >= 0 ? 1 : -1;
            float step = MathF.Sin(g.Time * 7) * 2.5f;
            var hip = new Vec2(vx, gy - 7);
            var ink = new Rgba(80, 70, 60, 230);
            c.Line(hip, new Vec2(vx + step, gy), ink, 1.3f);
            c.Line(hip, new Vec2(vx - step, gy), ink, 1.3f);
            c.Line(hip, hip + new Vec2(0, -7), ink, 1.3f);
            c.Line(hip + new Vec2(0, -6), hip + new Vec2(d * 3, -2), ink, 1.1f);
            c.FillCircle(hip + new Vec2(0, -9.5f), 2.4f, ink);
            DrawVillagerExtras(c, hip, d, culture, color);
        }
    }

    /// <summary>The Start button "target" during a Start button raid: a big round button on a post, wobbling as it's hit.</summary>
    private static void DrawStartTarget(Game g, ICanvas c)
    {
        float shake = g.StartButtonShake * MathF.Sin(g.Time * 60) * 3;
        float x = g.StartButtonX + shake, gy = g.Ground;
        c.Line(new Vec2(x, gy), new Vec2(x, gy - 26), Halo, 5);
        c.Line(new Vec2(x, gy), new Vec2(x, gy - 26), new Rgba(110, 75, 45), 3);
        var center = new Vec2(x, gy - 38);
        c.FillCircle(center, 15, Halo);
        c.FillCircle(center, 13.5f, new Rgba(40, 120, 220));
        c.FillCircle(center - new Vec2(3, 4), 5, new Rgba(255, 255, 255, 70));
        c.Text("Start", center + new Vec2(0, -4), 7.5f, Rgba.White, true);
        float left = MathUtil.Clamp01(1 - g.StartButtonHits / (float)Game.StartButtonHp);
        c.FillRect(x - 16, gy - 60, 32, 3, new Rgba(0, 0, 0, 60));
        c.FillRect(x - 16, gy - 60, 32 * left, 3, new Rgba(240, 160, 30));
    }

    private static void DrawKingsBanner(Game g, ICanvas c)
    {
        if (g.Mode != GameMode.Duel || g.Tournament != null) return;
        var reign = g.CurrentReign;
        if (reign == null) return;
        var color = ColorOf(reign.King);
        float x = 10, baseY = g.Ground;
        float top = Math.Max(26, baseY - 120);
        c.Line(new Vec2(x, baseY), new Vec2(x, top), new Rgba(90, 60, 35, 230), 2.2f);
        c.FillCircle(new Vec2(x, top), 2.6f, new Rgba(230, 190, 40));
        float bw = 46, bh = 30;
        var pts = new List<Vec2>();
        for (int i = 0; i <= 4; i++)
        {
            float k = i / 4f;
            pts.Add(new Vec2(x + 1 + bw * k, top + 4 + MathF.Sin(g.Time * 4 - k * 3) * 2 * k));
        }
        float tailY = top + 4 + bh;
        var bottom = new List<Vec2>();
        for (int i = 4; i >= 0; i--)
        {
            float k = i / 4f;
            bottom.Add(new Vec2(x + 1 + bw * k, tailY + MathF.Sin(g.Time * 4 - k * 3) * 2 * k));
        }
        var notch = new Vec2(x + 1 + bw * 0.8f, top + 4 + bh * 0.5f + MathF.Sin(g.Time * 4 - 2.4f) * 2);
        var shape = pts.Concat(new[] { notch }).Concat(bottom).ToArray();
        c.FillPolygon(shape, color.WithAlpha(0.92f));
        // A little crown.
        var cr = new Vec2(x + 18, top + 13);
        var gold = new Rgba(245, 200, 50);
        c.FillPolygon(new[] { cr + new Vec2(-7, 4), cr + new Vec2(-7, -3), cr + new Vec2(-3.5f, 0), cr + new Vec2(0, -5), cr + new Vec2(3.5f, 0), cr + new Vec2(7, -3), cr + new Vec2(7, 4) }, gold);
        c.Text($"{reign.KingName} x{reign.Survived}", new Vec2(x + 4, top + bh + 10), 8, color, false);
    }

    // ---------------------------------------------------------------- dragon

    private static void DrawDragon(Game g, ICanvas c, Fighter f, float alpha)
    {
        float s = f.Size * 0.6f;
        int d = f.Facing;
        var col = f.Color.WithAlpha(alpha);
        var dark = f.Color.Darker(0.65f).WithAlpha(alpha);
        var belly = new Rgba((byte)Math.Min(255, f.Color.R + 80), (byte)Math.Min(255, f.Color.G + 70), (byte)Math.Min(255, f.Color.B + 40)).WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha);
        bool dead = f.State == FState.Dead;
        var b0 = new Vec2(f.X, g.Ground - f.Y);
        var bc = b0 + new Vec2(0, -45 * s);
        float flap = dead ? -0.6f : MathF.Sin(f.WalkPhase * 1.6f);
        Vec2 P(float x, float y) => bc + new Vec2(d * x * s, y * s);

        Vec2[] Wing(float spread, float lift)
        {
            var root = P(-2, -8);
            float up = (40 + 32 * flap) * lift;
            return new[] { root, P(-14 * spread, -up), P(-34 * spread, -up * 0.8f), P(-26 * spread, -6), P(-12 * spread, -2) };
        }
        // Far wing behind the body.
        c.FillPolygon(Wing(0.8f, 0.85f), dark.WithAlpha(0.85f));

        // Tail, swaying.
        float sw = MathF.Sin(g.Time * 3) * 5;
        var t0 = P(-28, 2); var t1 = P(-52, 8 + sw); var t2 = P(-76, 2 - sw); var tip = P(-88, -4 - sw);
        foreach (var (p0, p1, w) in new[] { (t0, t1, 9f), (t1, t2, 6.5f), (t2, tip, 4f) }) c.Line(p0, p1, halo, (w + 3) * s);
        foreach (var (p0, p1, w) in new[] { (t0, t1, 9f), (t1, t2, 6.5f), (t2, tip, 4f) }) c.Line(p0, p1, col, w * s);
        c.FillPolygon(new[] { tip + new Vec2(0, -5 * s), tip + new Vec2(-d * 9 * s, 0), tip + new Vec2(0, 5 * s) }, dark);

        // Legs tucked up while flying, claws down when swooping low.
        foreach (float lx in new[] { -14f, 12f })
        {
            var hip = P(lx, 8);
            var foot = hip + new Vec2(-d * 6 * s, (f.Y < 60 ? 18 : 12) * s);
            c.Line(hip, foot, halo, 6 * s); c.Line(hip, foot, dark, 4 * s);
        }

        // Body.
        c.FillEllipse(bc, 36 * s, 17 * s, halo);
        c.FillEllipse(bc, 34 * s, 15 * s, col);
        c.FillEllipse(bc + new Vec2(d * 2 * s, 6 * s), 24 * s, 7 * s, belly);
        for (int i = -2; i <= 2; i++) c.FillPolygon(new[] { P(i * 11 - 4, -13), P(i * 11, -21), P(i * 11 + 4, -13) }, dark);

        // Neck and head.
        var n0 = P(26, -6); var n1 = P(40, -12); var hc = P(52, -12);
        c.Line(n0, n1, halo, 13 * s); c.Line(n1, hc, halo, 11 * s);
        c.Line(n0, n1, col, 10 * s); c.Line(n1, hc, col, 8.5f * s);
        c.FillEllipse(hc, 13 * s, 8 * s, halo);
        c.FillEllipse(hc, 11.5f * s, 6.5f * s, col);
        c.FillPolygon(new[] { hc + new Vec2(d * 6 * s, -4 * s), hc + new Vec2(d * 17 * s, -1 * s), hc + new Vec2(d * 16 * s, 3 * s), hc + new Vec2(d * 5 * s, 5 * s) }, col);
        c.Line(hc + new Vec2(-d * 4 * s, -5 * s), hc + new Vec2(-d * 14 * s, -14 * s), new Rgba(235, 225, 190).WithAlpha(alpha), 2.4f * s);
        c.Line(hc + new Vec2(-d * 1 * s, -6 * s), hc + new Vec2(-d * 8 * s, -16 * s), new Rgba(235, 225, 190).WithAlpha(alpha), 2.2f * s);
        if (dead) { c.Line(hc + new Vec2(d * 1 * s, -4 * s), hc + new Vec2(d * 5 * s, 0), Ink, 1.2f); c.Line(hc + new Vec2(d * 5 * s, -4 * s), hc + new Vec2(d * 1 * s, 0), Ink, 1.2f); }
        else c.FillCircle(hc + new Vec2(d * 3 * s, -2 * s), 1.8f * s, new Rgba(255, 210, 40).WithAlpha(alpha));

        // Near wing in front.
        c.FillPolygon(Wing(1f, 1f).Select(v => v + new Vec2(0, 1)).ToArray(), halo.WithAlpha(0.6f));
        c.FillPolygon(Wing(1f, 1f), col.Darker(0.85f));
        var wn = Wing(1f, 1f);
        c.Line(wn[0], wn[1], dark, 2 * s); c.Line(wn[1], wn[2], dark, 1.6f * s);
        c.Line(wn[1], wn[3], dark, 1 * s); c.Line(wn[1], wn[4], dark, 1 * s);

        if (f.Breathing)
        {
            var m = g.DragonMouth(f);
            float fl = 0.8f + 0.2f * MathF.Sin(g.Time * 30);
            c.FillCircle(m, 9 * fl, new Rgba(255, 140, 30, 140));
            c.FillCircle(m, 5 * fl, new Rgba(255, 230, 120, 230));
        }
        if (f.State == FState.Hurt) c.FillEllipse(bc, 34 * s, 15 * s, new Rgba(255, 255, 255, 90));
    }

    // ---------------------------------------------------------------- speech

    private static void DrawSpeech(Game g, ICanvas c, Speech sp, bool hud)
    {
        var f = sp.Who;
        float fx = f.Ragdoll != null ? f.Ragdoll.Center.X : f.X;
        float headY = f.Ragdoll != null ? f.Ragdoll.Center.Y - 30 : g.Ground - f.Y - f.Height;
        float a = MathUtil.Clamp01(Math.Min(sp.Age * 8, (sp.Life - sp.Age) * 3));
        const float size = 8.5f;
        float w = sp.Text.Length * size * 0.52f + 12, h = size + 9;
        float bottom = headY - (hud && f.Alive ? 40 : 12);
        float top = Math.Max(4, bottom - h);
        bottom = top + h;
        float cx = Math.Clamp(fx + f.Facing * 18, w / 2 + 4, g.Width - w / 2 - 4);
        var edge = new Rgba(60, 60, 60, (byte)(200 * a));
        var fill = new Rgba(255, 255, 255, (byte)(235 * a));
        float r = h / 2;
        // Outline, then the white pill and its tail.
        c.FillRect(cx - w / 2 + r, top - 1, w - 2 * r, h + 2, edge);
        c.FillCircle(new Vec2(cx - w / 2 + r, top + r), r + 1, edge);
        c.FillCircle(new Vec2(cx + w / 2 - r, top + r), r + 1, edge);
        var tail = new[] { new Vec2(cx - 5, bottom - 1), new Vec2(cx + 5, bottom - 1), new Vec2(Math.Clamp(fx, cx - 12, cx + 12), bottom + 7) };
        c.FillPolygon(new[] { tail[0] + new Vec2(-1, 0), tail[1] + new Vec2(1, 0), tail[2] + new Vec2(0, 1.5f) }, edge);
        c.FillRect(cx - w / 2 + r, top, w - 2 * r, h, fill);
        c.FillCircle(new Vec2(cx - w / 2 + r, top + r), r, fill);
        c.FillCircle(new Vec2(cx + w / 2 - r, top + r), r, fill);
        c.FillPolygon(tail, fill);
        c.Text(sp.Text, new Vec2(cx, top + 3.5f), size, f.Color.Darker(0.8f).WithAlpha(a), true);
    }

    // ---------------------------------------------------------------- animals

    /// <summary>A little hover drone: a disc body, a glowing eye, and two buzzing rotors.</summary>
    private static void DrawDrone(Game g, ICanvas c, Animal a)
    {
        var p = new Vec2(a.X, g.Ground - a.Y);
        int d = a.Facing;
        var tint = a.Owner?.Color ?? new Rgba(150, 160, 175);
        float blur = 0.5f + 0.5f * MathF.Sin(g.Time * 60 + a.X);
        foreach (int side in new[] { -1, 1 })
        {
            var arm = p + new Vec2(side * 10, -4);
            c.Line(p + new Vec2(side * 4, -1), arm, Halo, 3.4f);
            c.Line(p + new Vec2(side * 4, -1), arm, DarkSteel, 1.6f);
            c.FillEllipse(arm + new Vec2(0, -1.5f), 6 + blur, 1.4f, new Rgba(200, 210, 220, 150));
        }
        c.FillEllipse(p, 8.5f, 5.5f, Halo);
        c.FillEllipse(p, 7, 4.2f, new Rgba(150, 160, 175));
        c.FillEllipse(p + new Vec2(0, -1.5f), 6, 1.6f, tint);
        c.FillCircle(p + new Vec2(d * 3.5f, 1), 1.8f, new Rgba(120, 240, 255));
        if (a.Cooldown > 1.8f) c.FillCircle(p + new Vec2(d * 3.5f, 1), 4, new Rgba(120, 240, 255, 90));   // just fired
        // a faint downdraft
        c.Line(p + new Vec2(-3, 6), p + new Vec2(-4, 12), new Rgba(255, 255, 255, 50), 1);
        c.Line(p + new Vec2(3, 6), p + new Vec2(4, 12), new Rgba(255, 255, 255, 50), 1);
    }

    /// <summary>A stick horse to match the stickmen. phase &lt; 0 means standing still; saddle is the rider's colour.</summary>
    public static void DrawHorse(ICanvas c, Vec2 foot, int d, Rgba col, float phase, float k, float alpha, Rgba? saddle, bool airborne = false)
    {
        var body = col.WithAlpha(alpha);
        var dark = col.Darker(0.75f).WithAlpha(alpha);
        var halo = Halo.WithAlpha(alpha);
        Vec2 P(float x, float y) => foot + new Vec2(x * 1.15f * d * k, -y * 1.35f * k);
        var hipB = P(-13, 22); var shoulder = P(12, 23);
        // legs: a gallop when moving, tucked when jumping
        void Leg(Vec2 top, float ph, bool far)
        {
            float sw = phase < 0 ? 0 : MathF.Sin(ph);
            float lift = phase < 0 ? 0 : Math.Max(0, MathF.Cos(ph)) * 5;
            if (airborne) { sw = 0.6f; lift = 8; }
            var knee = top + new Vec2((sw * 6) * d * k, 13 * k);
            var hoof = new Vec2(top.X + sw * 9 * d * k, foot.Y - lift * k);
            var colr = far ? dark : body;
            c.Line(top, knee, halo, 5.2f * k); c.Line(knee, hoof, halo, 4.6f * k);
            c.Line(top, knee, colr, 3.2f * k); c.Line(knee, hoof, colr, 2.6f * k);
        }
        Leg(hipB, phase, true); Leg(shoulder, phase + 1.6f, true);
        // tail
        float tw = phase < 0 ? 0 : MathF.Sin(phase * 0.5f) * 2;
        c.Line(P(-17, 24), P(-24, 14 + tw), halo, 4.6f * k);
        c.Line(P(-17, 24), P(-24, 14 + tw), dark, 2.8f * k);
        // body, neck and head
        c.FillEllipse(P(0, 24), 22.5f * k, 10.4f * k, halo);
        c.FillEllipse(P(0, 24), 21 * k, 9 * k, body);
        c.Line(P(13, 27), P(19, 38), halo, 7.4f * k);
        c.Line(P(13, 27), P(19, 38), body, 5.2f * k);
        c.Line(P(18, 39), P(27, 33), halo, 6.6f * k);
        c.Line(P(18, 39), P(27, 33), body, 4.6f * k);
        c.Line(P(15, 32), P(18, 41), dark, 1.8f * k);              // mane
        c.FillCircle(P(17, 41), 1.6f * k, body);                   // ear
        c.FillCircle(P(21.5f, 37), 0.9f * k, new Rgba(20, 20, 20, (byte)(230 * alpha)));   // eye
        Leg(hipB + new Vec2(2 * d * k, 0), phase + 3.1f, false); Leg(shoulder + new Vec2(-2 * d * k, 0), phase + 4.7f, false);
        if (saddle is { } sc)
        {
            c.FillEllipse(P(-1, 30), 7 * k, 2.6f * k, sc.Darker(0.8f).WithAlpha(alpha));
            c.Line(P(-1, 29), P(-1, 18), new Rgba(90, 60, 30, (byte)(220 * alpha)), 1 * k);   // girth strap
        }
    }

    private static void DrawAnimal(Game g, ICanvas c, Animal a)
    {
        if (a.Kind == AnimalKind.Drone) { DrawDrone(g, c, a); return; }
        if (a.Kind == AnimalKind.Jeep) { DrawJeep(c, new Vec2(a.X, g.Ground - a.Y), a.Facing, a.Color, a.Phase, 1, 1, false); return; }
        if (a.Kind == AnimalKind.MechSuit) { DrawMechPod(g, c, a); return; }
        if (a.Kind == AnimalKind.Horse) { DrawHorse(c, new Vec2(a.X, g.Ground - a.Y), a.Facing, a.Color, a.State == AnimalState.Flee ? a.Phase : -1, 1f, 1f, null); return; }
        var foot = new Vec2(a.X, g.Ground - a.Y);
        int d = a.Facing;
        var halo = Halo;
        float k = a.Kind switch
        {
            AnimalKind.Dog => 1.3f * (a.Owner?.Size ?? 1f),
            AnimalKind.Bird => 1.5f,
            AnimalKind.Rabbit => 1.4f,
            AnimalKind.Skeleton => 1f,
            _ => 1.35f,
        };
        c = new ScaledCanvas(c, foot, k);
        bool richA = c.Rich && !g.Settings.ClassicLook;
        if (richA && !a.Airborne && a.Kind is AnimalKind.Dog or AnimalKind.Cat or AnimalKind.Skeleton)
            c.SoftEllipse(foot + new Vec2(0, 1), 11, 2.2f, new Rgba(0, 0, 0, 70));
        switch (a.Kind)
        {
            case AnimalKind.Skeleton:
            {
                // A small rattling skeleton with a rusty sword. It climbs out of the ground when raised.
                var bone = new Rgba(235, 230, 215, (byte)(255 * MathUtil.Clamp01(a.Life)));
                float rise = a.State == AnimalState.Hurt && a.Life > Game.SkeletonLife - 0.7f ? MathUtil.Clamp01((Game.SkeletonLife - a.Life) / 0.6f) : 1;
                var basePt = foot + new Vec2(0, (1 - rise) * 40);
                float ph = a.Phase;
                bool moving = Math.Abs(a.VX) > 5;
                var hip = basePt + new Vec2(0, -20);
                var neck = hip + new Vec2(d * 2, -16);
                var head = neck + new Vec2(d * 1, -6);
                var fA = basePt + new Vec2((moving ? MathF.Sin(ph) * 6 : 4) * d, 0);
                var fB = basePt + new Vec2((moving ? -MathF.Sin(ph) * 6 : -4) * d, 0);
                bool slash = a.State == AnimalState.Bite;
                var hand = neck + new Vec2(d * (slash ? 13 : 6), slash ? 2 : 6);
                foreach (var (p0, p1) in new[] { (hip, fA), (hip, fB), (hip, neck), (neck, hand) }) c.Line(p0, p1, halo, 3.4f);
                foreach (var (p0, p1) in new[] { (hip, fA), (hip, fB), (hip, neck), (neck, hand) }) c.Line(p0, p1, bone, 1.4f);
                for (int r = 1; r <= 3; r++) c.Line(Vec2.Lerp(hip, neck, r / 4f) + new Vec2(-3, 0), Vec2.Lerp(hip, neck, r / 4f) + new Vec2(3, 0), bone, 1);
                c.FillCircle(head, 4.6f, halo);
                c.FillCircle(head, 3.6f, bone);
                c.FillCircle(head + new Vec2(d * 1.2f, -0.5f), 0.9f, new Rgba(170, 60, 230));
                var tip = hand + new Vec2(d * (slash ? 16 : 6), slash ? -2 : -14);
                c.Line(hand, tip, new Rgba(140, 110, 90), 1.8f);
                if (a.Owner != null) c.Line(hip + new Vec2(-3, 0), hip + new Vec2(3, 0), a.Owner.Color, 2);
                break;
            }
            case AnimalKind.Cat:
            {
                var col = a.Color;
                var dark = col.Darker(0.7f);
                bool moving = a.State == AnimalState.Run || a.State == AnimalState.Flee || a.Airborne;
                if (!moving)
                {
                    // Sitting, tail curled round, now and then a slow blink.
                    var body = foot + new Vec2(-d * 2, -8);
                    var head = foot + new Vec2(d * 2.5f, -17);
                    float sway = MathF.Sin(g.Time * 1.7f + a.X) * 2;
                    var t0 = foot + new Vec2(-d * 6, -2); var t1 = foot + new Vec2(-d * 13, -1); var t2 = foot + new Vec2(-d * (14 + sway * 0.3f), -7 + sway);
                    c.FillEllipse(body, 6.5f, 8.5f, halo); c.FillCircle(head, 6, halo);
                    c.Line(t0, t1, halo, 4); c.Line(t1, t2, halo, 4);
                    if (richA) c.FillCircleShaded(body, 6f, body + new Vec2(-2, -4), col.Lighter(0.3f), col, col.Darker(0.7f));
                    else c.FillEllipse(body, 5, 7, col);
                    c.Line(t0, t1, col, 2.4f); c.Line(t1, t2, col, 2.4f);
                    c.Line(foot + new Vec2(d * 1, -3), foot + new Vec2(d * 2.5f, 0), dark, 1.8f);
                    c.FillCircle(head, 4.5f, col);
                    c.FillPolygon(new[] { head + new Vec2(-3.8f, -2), head + new Vec2(-3, -7.5f), head + new Vec2(-0.6f, -3.8f) }, col);
                    c.FillPolygon(new[] { head + new Vec2(3.8f, -2), head + new Vec2(3, -7.5f), head + new Vec2(0.6f, -3.8f) }, col);
                    bool blink = (g.Time + a.X * 0.01f) % 4f < 0.18f;
                    var eye = new Rgba(30, 30, 30);
                    if (blink) { c.Line(head + new Vec2(d * 0.4f - 1.6f, -0.6f), head + new Vec2(d * 0.4f - 0.2f, -0.6f), eye, 0.7f); c.Line(head + new Vec2(d * 0.4f + 1.2f, -0.6f), head + new Vec2(d * 0.4f + 2.6f, -0.6f), eye, 0.7f); }
                    else { c.FillCircle(head + new Vec2(d * 0.4f - 0.9f, -0.6f), 0.8f, eye); c.FillCircle(head + new Vec2(d * 0.4f + 1.9f, -0.6f), 0.8f, eye); }
                }
                else
                {
                    float ph = a.Phase;
                    var back = foot + new Vec2(-d * 8, -10);
                    var front = foot + new Vec2(d * 7, -10.5f);
                    var head = front + new Vec2(d * 4.5f, -4.5f);
                    Vec2 Leg(Vec2 hip, float phase) => a.Airborne
                        ? hip + new Vec2(d * (hip == front ? 5 : -5), 8)
                        : hip + new Vec2(MathF.Sin(phase) * 5 * d, 10 - Math.Max(0, MathF.Cos(phase)) * 2.5f);
                    var legs = new[] { (back, Leg(back, ph)), (back, Leg(back, ph + 2.6f)), (front, Leg(front, ph + 1.3f)), (front, Leg(front, ph + 3.9f)) };
                    var tm = back + new Vec2(-d * 5, -6); var tt = back + new Vec2(-d * (3 + MathF.Sin(ph * 0.5f)), -13);
                    foreach (var (p0, p1) in legs) c.Line(p0, p1, halo, 3.8f);
                    c.Line(back, front, halo, 6.5f); c.Line(back, tm, halo, 3.8f); c.Line(tm, tt, halo, 3.8f);
                    c.FillCircle(head, 5.8f, halo);
                    foreach (var (p0, p1) in legs) c.Line(p0, p1, dark, 1.9f);
                    c.Line(back, front, col, 4.6f);
                    c.Line(back, tm, col, 2.2f); c.Line(tm, tt, col, 2.2f);
                    c.FillCircle(head, 4.3f, col);
                    c.FillPolygon(new[] { head + new Vec2(-d * 2.5f, -2.5f), head + new Vec2(-d * 2.5f, -7.5f), head + new Vec2(-d * 0.2f, -4) }, col);
                    c.FillPolygon(new[] { head + new Vec2(d * 1, -3.5f), head + new Vec2(d * 2.5f, -7.5f), head + new Vec2(d * 3.5f, -2.5f) }, col);
                    c.FillCircle(head + new Vec2(d * 2, -0.5f), 0.8f, new Rgba(30, 30, 30));
                }
                break;
            }
            case AnimalKind.Dog:
            {
                var col = a.Color;
                bool run = Math.Abs(a.VX) > 5 || a.Airborne;
                float ph = a.Phase;
                bool bite = a.State == AnimalState.Bite;
                var back = foot + new Vec2(-d * 10, -15);
                var front = foot + new Vec2(d * 9, -16 - (bite ? 1 : 0));
                if (a.State == AnimalState.Hurt) { back += new Vec2(0, 2); }
                var neck = front + new Vec2(d * 3, -4);
                var head = neck + new Vec2(d * 5, bite ? 1 : -3);
                Vec2 Leg(Vec2 hip, float phase) => run
                    ? hip + new Vec2(MathF.Sin(phase) * 6 * d, 14 - Math.Max(0, MathF.Cos(phase)) * 3)
                    : hip + new Vec2(0, 15);
                var legs = new[] { (back, Leg(back, ph)), (back, Leg(back, ph + 2.6f)), (front, Leg(front, ph + 1.3f)), (front, Leg(front, ph + 3.9f)) };
                var tailTip = back + new Vec2(-d * 7, -6 + MathF.Sin(g.Time * (run ? 18 : 8)) * 2);
                foreach (var (p0, p1) in legs) c.Line(p0, p1, halo, 4.4f);
                c.Line(back, front, halo, 6.5f); c.Line(front, neck, halo, 5);
                c.Line(back, tailTip, halo, 3.6f);
                c.FillCircle(head, 6.2f, halo);
                foreach (var (p0, p1) in legs) c.Line(p0, p1, col.Darker(0.85f), 2.2f);
                c.Line(back, front, col, 4.6f);
                if (richA) c.Line(back + new Vec2(d * 1, -1.5f), front + new Vec2(-d * 1, -1.5f), col.Lighter(0.35f).WithAlpha(0.8f), 1.4f);
                c.Line(front, neck, col, 3.4f);
                c.Line(back, tailTip, col, 1.8f);
                if (richA) c.FillCircleShaded(head, 4.6f, head + new Vec2(-1.5f, -2.5f), col.Lighter(0.35f), col, col.Darker(0.7f));
                else c.FillCircle(head, 4.6f, col);
                if (!run && !bite && a.State != AnimalState.Hurt)
                {
                    // panting, tongue out
                    float pant = MathF.Abs(MathF.Sin(g.Time * 9 + a.X));
                    c.FillEllipse(head + new Vec2(d * 6, 4 + pant), 1.4f, 2.2f + pant, new Rgba(230, 90, 110));
                }
                c.FillPolygon(new[] { head + new Vec2(d * 2, -1), head + new Vec2(d * 9, bite ? 1 : 0.5f), head + new Vec2(d * 8, 3.5f), head + new Vec2(d * 2, 3) }, col);
                c.FillPolygon(new[] { head + new Vec2(-d * 1, -3), head + new Vec2(-d * 4, -8), head + new Vec2(-d * 4, -2) }, col.Darker(0.7f));
                c.FillCircle(head + new Vec2(d * 1.5f, -1), 0.9f, new Rgba(20, 20, 20));
                c.FillCircle(head + new Vec2(d * 8.8f, 0.8f), 1.1f, new Rgba(20, 20, 20));
                if (bite && a.StateTime < 0.25f) c.Line(head + new Vec2(d * 3, 3), head + new Vec2(d * 8, 4.5f), new Rgba(250, 250, 250), 1);
                if (a.Owner != null) c.Line(neck + new Vec2(-d * 1, -2), neck + new Vec2(d * 1, 2.5f), a.Owner.Color, 2.2f); // collar
                break;
            }
            case AnimalKind.Rabbit:
            {
                var col = a.Color;
                var body = foot + new Vec2(0, -6);
                var head = body + new Vec2(d * 6, -4);
                float earWobble = MathF.Sin(g.Time * 3 + a.X) * 0.5f;
                c.FillEllipse(body, 8.5f, 6.5f, halo);
                c.FillCircle(head, 5, halo);
                c.FillEllipse(body, 7, 5, col);
                c.FillCircle(head, 3.8f, col);
                c.Line(head + new Vec2(-d * 1, -2), head + new Vec2(-d * (3 + earWobble), -11), col, 2.2f);
                c.Line(head + new Vec2(d * 0.5f, -2), head + new Vec2(d * (0.5f + earWobble), -11), col.Darker(0.9f), 2.2f);
                c.FillCircle(body + new Vec2(-d * 7, -1), 2.4f, new Rgba(250, 250, 250));
                c.FillCircle(head + new Vec2(d * 1.6f, -0.8f), 0.9f, new Rgba(20, 20, 20));
                break;
            }
            case AnimalKind.Bird:
            {
                var col = a.Color;
                bool flying = a.State == AnimalState.Fly;
                var body = foot + new Vec2(0, flying ? 0 : -5);
                float peck = !flying && MathF.Sin(a.Phase * 2) > 0.6f ? 1 : 0;
                var head = body + new Vec2(d * 4, -3 + peck * 3);
                c.FillEllipse(body, 5.5f, 3.8f, halo);
                c.FillEllipse(body, 4.2f, 2.8f, col);
                c.FillCircle(head, 2.3f, col);
                c.FillPolygon(new[] { head + new Vec2(d * 1.5f, -0.6f), head + new Vec2(d * 4.5f, 0.3f), head + new Vec2(d * 1.5f, 1) }, new Rgba(240, 170, 40));
                if (flying)
                {
                    float flap = MathF.Sin(a.Phase);
                    c.Line(body, body + new Vec2(-d * 4, -6 * flap - 1), col.Darker(0.8f), 1.8f);
                    c.Line(body, body + new Vec2(d * 1, -7 * flap - 1), col.Darker(0.8f), 1.8f);
                }
                else
                {
                    c.Line(body + new Vec2(-1, 2), foot + new Vec2(-1.5f, 0), new Rgba(200, 140, 40), 0.9f);
                    c.Line(body + new Vec2(1, 2), foot + new Vec2(1.5f, 0), new Rgba(200, 140, 40), 0.9f);
                    c.Line(body + new Vec2(-d * 3, 0), body + new Vec2(-d * 7, -1.5f), col.Darker(0.8f), 1.6f);
                }
                break;
            }
        }
    }

    // ---------------------------------------------------------------- HUD

    private static void DrawHud(Game g, ICanvas c, Fighter f)
    {
        float top = g.Ground - f.Y - f.Height - 32;
        // Stack labels when fighters stand close together so they don't overlap.
        int idx = g.Fighters.IndexOf(f), stacked = 0;
        for (int i = 0; i < idx && stacked < 3; i++)
        {
            var o = g.Fighters[i];
            if (o.Alive && Math.Abs(o.X - f.X) < 80 && Math.Abs(o.Y - f.Y) < 60) { top -= 30; stacked++; }
        }
        top = Math.Max(10, top);
        float x = Math.Clamp(f.X, 30, g.Width - 30);
        bool king = g.Mode == GameMode.Duel && g.Tournament == null && g.CurrentReign?.King == f.Name;
        string label = f.Alien != null || f.Minion ? f.Shown : f.Legend != null ? (f.IsBoss ? $"{f.Shown} {f.Legend.Title}" : $"{f.Shown} {f.Legend.Title}") : f.IsBoss ? $"BOSS {f.Shown}" : f.Streak >= 2 ? $"{f.Shown} Lv{f.Level}  x{f.Streak}" : $"{f.Shown} Lv{f.Level}";
        c.Text(label, new Vec2(x, top), 9.5f, f.Color, true);
        int stars = Game.Stars(f);
        if (stars > 0 && g.Settings.ShowStars)
        {
            float sx = x - (stars - 1) * 4.5f;
            for (int i = 0; i < stars; i++) DrawStar(c, new Vec2(sx + i * 9, top - 8), 3.4f, Gold);
        }
        var wc = Game.ClassOf(f.Weapon);
        c.Text(f.Loadout.Describe, new Vec2(x, top + 11), 7.5f, f.Weapon.Shape == WeaponShape.Fists ? new Rgba(70, 70, 80) : Game.ClassColor(wc).Darker(0.85f), true);
        if (f.Target is { Alive: true } foe && Game.Beats(wc, Game.ClassOf(foe.Weapon)) && Math.Abs(foe.X - f.X) < 400)
        {
            // a little "edge" chevron after the weapon name
            float ex = x + f.Loadout.Describe.Length * 2.2f + 7, ey = top + 12;
            var col = Game.ClassColor(wc);
            c.Line(new Vec2(ex - 3, ey + 2), new Vec2(ex, ey - 2), col, 1.6f);
            c.Line(new Vec2(ex, ey - 2), new Vec2(ex + 3, ey + 2), col, 1.6f);
        }
        if (king)
        {
            var b = new Vec2(x, top - 7);
            c.FillPolygon(new[] { b + new Vec2(-7, 0), b + new Vec2(-7, -7), b + new Vec2(-3.5f, -3.5f), b + new Vec2(0, -9), b + new Vec2(3.5f, -3.5f), b + new Vec2(7, -7), b + new Vec2(7, 0) }, Gold);
        }
        float bw = f.IsBoss ? 70 : 36, by = top + 22;
        c.FillRect(x - bw / 2 - 1, by - 1, bw + 2, 6, new Rgba(255, 255, 255, 170));
        c.FillRect(x - bw / 2, by, bw, 4, new Rgba(60, 60, 60, 200));
        float frac = MathUtil.Clamp01(f.Hp / f.MaxHp);
        var hpCol = frac > 0.5f ? new Rgba(60, 190, 70) : frac > 0.25f ? new Rgba(230, 180, 30) : new Rgba(220, 50, 40);
        if (f.OnFire(g.Time)) hpCol = new Rgba(250, 120, 20);
        c.FillRect(x - bw / 2, by, bw * frac, 4, hpCol);
        if (f.Stamina < Fighter.MaxStamina - 1 && !f.IsBoss)
            c.FillRect(x - bw / 2, by + 7, bw * MathUtil.Clamp01(f.Stamina / Fighter.MaxStamina), 1.5f,
                f.Exhausted ? new Rgba(220, 120, 30, 220) : new Rgba(200, 190, 40, 200));
        if (f.Weapon.Ranged && !f.Loaded)
            c.FillRect(x - bw / 2, by + 5, bw * (1 - MathUtil.Clamp01(f.ReloadLeft / (f.AmmoFor == f.Weapon && f.Ammo <= 0 ? f.Weapon.MagReload : f.Weapon.ReloadTime))), 1.5f, new Rgba(90, 90, 200, 200));
        if (f.MechHp > 0) c.FillRect(x - bw / 2, by - 3, bw * MathUtil.Clamp01(f.MechHp / f.MechMax), 2, new Rgba(60, 180, 240, 230));
    }

    private static void DrawStar(ICanvas c, Vec2 at, float r, Rgba col)
    {
        var pts = new Vec2[10];
        for (int i = 0; i < 10; i++) pts[i] = at + Vec2.Polar(-MathF.PI / 2 + i * MathF.PI / 5, i % 2 == 0 ? r : r * 0.45f);
        c.FillPolygon(pts, col);
    }

    private static void DrawScoreboard(Game g, ICanvas c)
    {
        string text;
        if (g.Mode == GameMode.Teams) text = g.AgesOn && g.Forts.Length == 2
            ? $"Red team {g.TeamKOs[0]} ({Game.AgeNames[(int)g.AgeOf(0)]})   Blue team {g.TeamKOs[1]} ({Game.AgeNames[(int)g.AgeOf(1)]})"
            : $"Red team {g.TeamKOs[0]}   Blue team {g.TeamKOs[1]}";
        else if (g.Mode == GameMode.Duel && g.CurrentReign is { } r) text = $"King of the hill: {r.KingName} ({r.Survived} beaten)";
        else text = string.Join("   ", g.Fighters.Where(f => !f.IsBoss && f.Legend == null).Select(f => $"{f.Shown} {f.Record.Wins}"));
        var bet = g.OpenBet;
        if (bet != null) text += $"     Bet: {bet.Amount} on {bet.PickName}";
        float x = g.Settings.ShowLeaderboard && g.Settings.LeaderboardCorner == Corner.TopLeft ? g.Width / 2 - 100 : 8;
        c.Text(text, new Vec2(x, 6), 8.5f, new Rgba(60, 60, 70, 220), false);
    }

    private static void DrawBracket(Game g, ICanvas c, Tournament t)
    {
        var ink = new Rgba(60, 60, 70, 230);
        if (g.Height < 260)
        {
            // Not enough room for the whole bracket: one line.
            var (a, b) = t.Pairing(t.Round, t.Match);
            string s = t.Champion != null
                ? $"Tournament champion: {Shown(g, t.Champion)}"
                : $"Tournament {t.RoundName(t.Round)} ({t.Match + 1}/{t.MatchesIn(t.Round)}): {Shown(g, a)} vs {Shown(g, b)}";
            c.Text(s, new Vec2(8, 6), 8.5f, ink, false);
            return;
        }
        float colW = 74, rowH = 11;
        int rounds = t.RoundCount;
        float width = colW * (rounds + 1);
        float x0 = g.Width / 2 - width / 2, y0 = 8;
        float height = rowH * t.Seeds.Count;
        c.FillRect(x0 - 6, y0 - 4, width + 12, height + 18, new Rgba(255, 255, 255, 170));
        c.Text("TOURNAMENT", new Vec2(g.Width / 2, y0 + 2), 8, new Rgba(200, 140, 0), true);
        y0 += 10;
        for (int r = 0; r <= rounds; r++)
        {
            var list = r < rounds ? t.Entrants(r) : new[] { t.Champion };
            float span = height / list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var id = list[i];
                float y = y0 + span * i + span / 2;
                bool current = r == t.Round && i / 2 == t.Match && t.Champion == null;
                bool lost = r < rounds && id != null && t.Results[r][i / 2] != null && t.Results[r][i / 2] != id;
                var col = id == null ? new Rgba(170, 170, 170) : ColorOf(id);
                if (lost) col = col.WithAlpha(0.35f);
                string name = id == null ? "?" : Shown(g, id);
                if (current) c.FillRect(x0 + colW * r - 2, y - 5, colW - 6, 10, new Rgba(255, 220, 90, 120));
                c.Text(name, new Vec2(x0 + colW * r, y + 3), r == rounds ? 9 : 7.5f, col, false);
            }
        }
    }

    private static string Shown(Game g, string? id) =>
        id == null ? "?" : g.Save.Fighters.TryGetValue(id, out var r) ? r.Shown : id;

    private static Rgba ColorOf(string id)
    {
        foreach (var r in Game.Roster) if (r.Name == id) return r.Color;
        return Ink;
    }

    private static void DrawLeaderboard(Game g, ICanvas c)
    {
        var rows = g.Save.Fighters.Values.OrderByDescending(r => r.Wins).ThenByDescending(r => r.Level).ToList();
        if (g.Height < 240)
        {
            // Short strip: a single line, so it doesn't sit on top of the fighters.
            var parts = rows.Take(5).Select((r, i) => $"{i + 1}. {r.Shown} {r.Wins}").ToList();
            if (g.Settings.ShowReignsOnLeaderboard && g.Save.Reigns.Count > 0)
            {
                var top = g.Save.Reigns.OrderByDescending(r => r.Survived).First();
                parts.Add($"best reign {top.KingName} {top.Survived}");
            }
            parts.Add($"{g.Save.Points} pts");
            if (g.ChallengeText is { } chl) parts.Add(chl);
            string line = string.Join("   ", parts);
            float lx = g.Settings.LeaderboardCorner == Corner.TopLeft ? 8 : Math.Max(8, g.Width - line.Length * 5.2f - 8);
            float ly = g.Settings.ShowHud && g.Settings.LeaderboardCorner == Corner.TopLeft ? 18 : 6;
            c.Text(line, new Vec2(lx, ly), 8, new Rgba(60, 60, 70, 220), false);
            return;
        }
        bool reigns = g.Settings.ShowReignsOnLeaderboard && g.Save.Reigns.Count > 0;
        float rowH = 10.5f;
        int maxRows = (int)Math.Max(2, Math.Min(8, (g.Height - 30) / rowH - (reigns ? 3 : 1)));
        rows = rows.Take(maxRows).ToList();
        float w = 190;
        var extra = new List<(string Text, Rgba Color)>();
        if (reigns)
        {
            var best = g.Save.Reigns.OrderByDescending(r => r.Survived).First();
            if (g.CurrentReign is { } cur) extra.Add(($"King now: {cur.KingName} ({cur.Survived})", ColorOf(cur.King)));
            extra.Add(($"Longest reign: {best.KingName} ({best.Survived})", ColorOf(best.King)));
        }
        float h = 16 + rowH * (rows.Count + extra.Count) + 4;
        float x0 = g.Settings.LeaderboardCorner == Corner.TopLeft ? 6 : g.Width - w - 6;
        float y0 = g.Settings.ShowHud ? 18 : 6;
        c.FillRect(x0, y0, w, h, new Rgba(255, 255, 255, 185));
        c.Text("LEADERBOARD", new Vec2(x0 + 6, y0 + 10), 8, new Rgba(90, 90, 100), false);
        c.Text($"{g.Save.Points} pts", new Vec2(x0 + w - 44, y0 + 10), 8, new Rgba(30, 130, 60), false);
        float y = y0 + 10 + rowH;
        int rank = 1;
        foreach (var r in rows)
        {
            var col = ColorOf(r.Name);
            c.Text($"{rank}. {r.Shown}", new Vec2(x0 + 6, y), 8, col, false);
            c.Text($"Lv{r.Level}  {r.Wins}-{r.Losses}  best x{r.BestStreak}", new Vec2(x0 + 80, y), 7.5f, Ink, false);
            y += rowH;
            rank++;
        }
        foreach (var (text, color) in extra) { c.Text(text, new Vec2(x0 + 6, y), 7.5f, color, false); y += rowH; }
        if (g.ChallengeText is { } ch)
        {
            // wrap onto a second line if it's long
            var lines = new List<string> { "" };
            foreach (var word in ch.Split(' '))
            {
                if (lines[^1].Length + word.Length + 1 > 44 && lines.Count < 3) lines.Add("");
                lines[^1] = lines[^1].Length == 0 ? word : lines[^1] + " " + word;
            }
            c.FillRect(x0, y0 + h, w, rowH * lines.Count + 6, new Rgba(235, 250, 235, 185));
            for (int i = 0; i < lines.Count; i++)
                c.Text(lines[i], new Vec2(x0 + 6, y0 + h + 3 + i * rowH), 7, new Rgba(30, 120, 50), false);
        }
    }
}
