namespace StickmanBattles.Core;

public enum FAction { Advance, Retreat, Hold, Attack, Kick, Block, Dodge, Heavy, Quick, Leap, Bash }

/// <summary>What a fighter knows about the moment when it picks a move.</summary>
public readonly record struct Situation(
    int Band,            // 0 = I can hit them, 1 = only they can hit me, 2 = near, 3 = far
    int Threat,          // 0 none, 1 melee attack coming, 2 they are open, 3 arrow/bolt coming, 4 they are blocking
    bool Ranged, bool Loaded, bool HasShield, float Aggression,
    bool Outrange,       // my reach is clearly longer than theirs
    bool CanBeatWindup,  // my quick jab would land before their attack does
    bool TargetRanged,
    bool Cornered = false);

/// <summary>Learned action values, saved between sessions.</summary>
public sealed class BrainData
{
    public Dictionary<string, double[]> Q { get; set; } = new();
    public Dictionary<string, int[]> N { get; set; } = new();

    /// <summary>
    /// There's an entry for every pair of loadouts a fighter has ever met, so the table (and the save file) would grow for
    /// as long as you play. Past MaxSituations, the least practised matchups are forgotten; the general lessons always stay.
    /// </summary>
    public void Trim()
    {
        if (Q.Count <= MaxSituations) return;
        foreach (var key in Q.Keys.Where(k => k.Contains('>')).OrderBy(k => N.TryGetValue(k, out var n) ? n.Sum() : 0).Take(Q.Count - MaxSituations * 3 / 4).ToList())
        {
            Q.Remove(key);
            N.Remove(key);
        }
    }

    public const int MaxSituations = 2000;
}

/// <summary>A pending choice that is waiting to see how it turned out.</summary>
public sealed class Decision
{
    public required string GeneralKey;
    public required string MatchupKey;
    public required int Action;
    public required double Prior;
    public float Age;
    public double Reward;
}

/// <summary>
/// Simple learning: a contextual bandit. For each situation (distance band, what the opponent is doing,
/// whether we are cornered) it keeps a value per action, starting from a hand-written instinct (the prior).
/// After each choice, the damage dealt/taken, parries and dodges in the next moment become the reward,
/// and the value moves toward it. There are two tables: a general one, and one per weapon matchup,
/// so a fighter learns things like "parrying works against the warhammer" or "rush the crossbow".
/// </summary>
public sealed class Brain
{
    public const int ActionCount = 11;
    public const float DecisionWindow = 0.9f;

    private readonly BrainData _data;
    private readonly Random _rng;
    public float Temperature { get; set; } = 0.12f;
    public bool Frozen { get; set; }

    public Brain(BrainData data, Random rng) { _data = data; _rng = rng; }

    private int Count(string key, int a) => _data.N.TryGetValue(key, out var n) ? n[a] : 0;

    private double Value(string key, int a, double prior) =>
        Count(key, a) > 0 ? _data.Q[key][a] : prior;

    /// <summary>How far learning may move a value away from instinct. Keeps them fighters, not campers.</summary>
    public const double MaxShift = 0.4;

    public double Estimate(string general, string matchup, int a, double prior)
    {
        double v = Value(general, a, prior);
        int nm = Count(matchup, a);
        if (nm > 0)
        {
            double w = Math.Min(0.7, nm / 10.0);
            v = v * (1 - w) + Value(matchup, a, prior) * w;
        }
        return prior + Math.Clamp(v - prior, -MaxShift, MaxShift);
    }

    public int Choose(string general, string matchup, double[] prior, bool[] valid, double[]? bias = null)
    {
        Span<double> weights = stackalloc double[ActionCount];
        double max = double.MinValue;
        for (int a = 0; a < ActionCount; a++)
            if (valid[a]) max = Math.Max(max, Estimate(general, matchup, a, prior[a]) + (bias?[a] ?? 0));
        double total = 0;
        for (int a = 0; a < ActionCount; a++)
        {
            weights[a] = valid[a] ? Math.Exp((Estimate(general, matchup, a, prior[a]) + (bias?[a] ?? 0) - max) / Temperature) : 0;
            total += weights[a];
        }
        if (total <= 0) return (int)FAction.Hold;
        double pick = _rng.NextDouble() * total;
        for (int a = 0; a < ActionCount; a++)
        {
            pick -= weights[a];
            if (pick <= 0 && valid[a]) return a;
        }
        return (int)FAction.Hold;
    }

    public void Learn(Decision d)
    {
        if (Frozen) return;
        double r = Math.Clamp(d.Reward, -2, 2);
        Update(d.GeneralKey, d.Action, r, d.Prior);
        Update(d.MatchupKey, d.Action, r, d.Prior);
    }

    private void Update(string key, int a, double reward, double prior)
    {
        if (!_data.Q.TryGetValue(key, out var q))
        {
            q = new double[ActionCount];
            _data.Q[key] = q;
            _data.N[key] = new int[ActionCount];
        }
        var n = _data.N[key];
        if (n[a] == 0) q[a] = prior;
        double alpha = Math.Max(0.08, 1.0 / (n[a] + 3));
        q[a] += alpha * (reward - q[a]);
        if (n[a] < int.MaxValue) n[a]++;
    }

    /// <summary>Instinct before any learning. Values are roughly "expected reward".</summary>
    public static double[] Prior(Situation s)
    {
        var p = new double[ActionCount];
        Array.Fill(p, -0.1);
        void Set(FAction a, double v) => p[(int)a] = v;
        int band = s.Band, threat = s.Threat;

        if (s.Ranged)
        {
            // Archers keep their distance: back off from anyone close, shoot from range.
            switch (band)
            {
                case 0: Set(FAction.Retreat, .55); Set(FAction.Kick, .4); Set(FAction.Bash, .4); Set(FAction.Dodge, .1); Set(FAction.Quick, .25); Set(FAction.Attack, .05); Set(FAction.Heavy, -.4); Set(FAction.Block, .1); Set(FAction.Hold, -.3); break;
                case 1: Set(FAction.Retreat, .6); Set(FAction.Quick, .35); Set(FAction.Attack, .2); Set(FAction.Dodge, .05); Set(FAction.Kick, -.1); Set(FAction.Heavy, -.3); Set(FAction.Hold, -.3); break;
                case 2: Set(FAction.Attack, s.Loaded ? .55 : -.1); Set(FAction.Heavy, .3); Set(FAction.Quick, 0); Set(FAction.Retreat, s.Loaded ? .35 : .6); Set(FAction.Hold, 0); Set(FAction.Advance, -.4); break;
                default: Set(FAction.Heavy, .5); Set(FAction.Attack, .45); Set(FAction.Advance, .1); Set(FAction.Hold, .2); Set(FAction.Quick, -.2); Set(FAction.Retreat, .05); break;
            }
            if (s.Cornered && band <= 1)
            {
                // Backed against the wall: fight your way out rather than run into it.
                Set(FAction.Kick, .5); Set(FAction.Bash, .5); Set(FAction.Quick, .45); Set(FAction.Dodge, .25);
            }
            if (threat == 1) { Set(FAction.Block, .4); Set(FAction.Dodge, .3); Set(FAction.Retreat, s.Cornered ? -.3 : .45); if (band == 0) { Set(FAction.Kick, .3); Set(FAction.Bash, .35); } }
            if (threat == 3) { Set(FAction.Dodge, .45); Set(FAction.Block, .3 + (s.HasShield ? .25 : 0)); }
            if (threat == 2 && s.Loaded) { Set(FAction.Heavy, .7); Set(FAction.Attack, .6); }
            if (threat == 2 && !s.Loaded && band <= 1) { Set(FAction.Retreat, .6); }
            if (threat == 4 && band == 0) { Set(FAction.Kick, .55); Set(FAction.Bash, .6); }
        }
        else
        {
            switch (band)
            {
                case 0:
                    Set(FAction.Attack, .4); Set(FAction.Quick, .4); Set(FAction.Heavy, .2); Set(FAction.Kick, .2);
                    Set(FAction.Bash, .3); Set(FAction.Block, .15); Set(FAction.Hold, 0); Set(FAction.Retreat, .05); Set(FAction.Advance, -.2);
                    break;
                case 1: Set(FAction.Advance, .45); Set(FAction.Block, .2); Set(FAction.Dodge, .1); Set(FAction.Retreat, .05); Set(FAction.Hold, 0); Set(FAction.Leap, .3); break;
                case 2: Set(FAction.Advance, .45); Set(FAction.Hold, .2); Set(FAction.Block, .05); Set(FAction.Retreat, 0); Set(FAction.Leap, s.TargetRanged ? .3 : .25); break;
                default: Set(FAction.Advance, .6); Set(FAction.Hold, .1); Set(FAction.Leap, 0); break;
            }
            // Footsies: with the longer weapon, poke from outside their range.
            if (band == 0 && s.Outrange) { Set(FAction.Retreat, .3); Set(FAction.Attack, .5); }
            if (threat == 1)
            {
                Set(FAction.Block, .45 + (s.HasShield ? .1 : 0)); Set(FAction.Dodge, .3);
                Set(FAction.Attack, band == 0 ? .15 : -.2); Set(FAction.Heavy, -.4); Set(FAction.Retreat, .2); Set(FAction.Kick, .1);
                Set(FAction.Quick, s.CanBeatWindup ? .55 : -.1); Set(FAction.Leap, -.3);
                Set(FAction.Advance, -.3); Set(FAction.Hold, -.4); Set(FAction.Bash, -.2);
            }
            if (threat == 2)
            {
                if (band == 0) { Set(FAction.Heavy, .8); Set(FAction.Attack, .7); Set(FAction.Quick, .5); }
                else { Set(FAction.Advance, .65); Set(FAction.Leap, .5); }
            }
            if (threat == 3)
            {
                Set(FAction.Dodge, .4); Set(FAction.Block, .35 + (s.HasShield ? .25 : 0)); Set(FAction.Advance, .15); Set(FAction.Hold, -.3);
                Set(FAction.Leap, .3);
            }
            if (threat == 4 && band == 0)
            {
                // They are turtling: break the guard.
                Set(FAction.Kick, .55); Set(FAction.Bash, .6); Set(FAction.Heavy, .4); Set(FAction.Attack, -.1); Set(FAction.Quick, -.1);
            }
        }

        if (s.Cornered) p[(int)FAction.Dodge] -= 0.15; // rolling out of a corner is a last resort

        double ag = s.Aggression;
        p[(int)FAction.Advance] += ag * 0.15;
        p[(int)FAction.Attack] += ag * 0.15;
        p[(int)FAction.Heavy] += ag * 0.1;
        p[(int)FAction.Leap] += ag * 0.1;
        p[(int)FAction.Retreat] -= ag * 0.1;
        p[(int)FAction.Block] -= ag * 0.05;
        return p;
    }
}
