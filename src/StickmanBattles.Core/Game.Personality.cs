namespace StickmanBattles.Core;

/// <summary>What kind of fighter someone is. Changes how they fight a little, and what they say.</summary>
public enum Trait { Brave, Reckless, Cowardly, Showoff, Cautious, Vengeful, Cheerful, Grumpy }

public enum SayWhen { Greet, Rival, Win, Revenge, Hurt, Crowned, KnockedDown }

public sealed class Speech
{
    public Fighter Who = null!;
    public string Text = "";
    public float Age, Life;
}

public sealed partial class Game
{
    public List<Speech> Speeches { get; } = new();
    private float _lastSpeech = -10;

    public static readonly Trait[] AllTraits = Enum.GetValues<Trait>();

    public static string Describe(Trait t) => t switch
    {
        Trait.Brave => "Brave: steady and fair",
        Trait.Reckless => "Reckless: all attack, little guard",
        Trait.Cowardly => "Cowardly: backs off when hurt",
        Trait.Showoff => "Show-off: flashy leaps and big swings",
        Trait.Cautious => "Cautious: blocks a lot, quick jabs",
        Trait.Vengeful => "Vengeful: holds grudges quickly",
        Trait.Cheerful => "Cheerful: a good sport",
        Trait.Grumpy => "Grumpy: kicks and shoves",
        _ => t.ToString(),
    };

    private static Trait TraitOf(FighterRecord r) => Enum.TryParse<Trait>(r.Trait, out var t) ? t : Trait.Brave;
    public Trait TraitOf(Fighter f) => f.IsBoss ? Trait.Grumpy : TraitOf(f.Record);

    private void EnsureTrait(FighterRecord rec)
    {
        if (!Enum.TryParse<Trait>(rec.Trait, out _)) rec.Trait = AllTraits[_rng.Next(AllTraits.Length)].ToString();
    }

    /// <summary>Small nudges to the fighter's choices from its personality. Not learned.</summary>
    private void TraitBias(Fighter f, Fighter t, double[] bias, bool ranged)
    {
        if (!Settings.Personalities || f.IsBoss) return;
        void Add(FAction a, double v) => bias[(int)a] += v;
        switch (TraitOf(f))
        {
            case Trait.Reckless:
                Add(FAction.Attack, 0.12); Add(FAction.Heavy, 0.12); Add(FAction.Leap, 0.1);
                Add(FAction.Block, -0.15); if (!ranged) Add(FAction.Retreat, -0.15);
                break;
            case Trait.Cowardly:
                if (f.Hp < f.MaxHp * 0.4f) { Add(FAction.Retreat, 0.3); Add(FAction.Dodge, 0.08); Add(FAction.Block, 0.1); Add(FAction.Attack, -0.08); }
                else if (t.Hp < t.MaxHp * 0.35f) { Add(FAction.Attack, 0.15); Add(FAction.Advance, 0.1); } // brave when it's safe
                break;
            case Trait.Showoff:
                Add(FAction.Leap, 0.15); Add(FAction.Heavy, 0.1); Add(FAction.Block, -0.05);
                break;
            case Trait.Cautious:
                Add(FAction.Block, 0.12); Add(FAction.Quick, 0.1); Add(FAction.Heavy, -0.08); Add(FAction.Leap, -0.08);
                break;
            case Trait.Grumpy:
                Add(FAction.Kick, 0.12); Add(FAction.Bash, 0.12);
                break;
            case Trait.Vengeful:
                if (f.Record.Rival == t.Name) { Add(FAction.Attack, 0.15); Add(FAction.Heavy, 0.15); Add(FAction.Advance, 0.1); }
                break;
        }
    }

    private static readonly Dictionary<SayWhen, string[]> CommonLines = new()
    {
        [SayWhen.Greet] = new[] { "Come on then!", "You're mine!", "Bring it!", "Have at you!", "En garde!", "Let's dance.", "Nice {weapon}. Mine's better." },
        [SayWhen.Rival] = new[] { "You again!", "This time you fall, {them}!", "I remember you, {them}.", "Round {n}, {them}." },
        [SayWhen.Win] = new[] { "Yes!", "Next!", "Who's next?", "Victory!", "Ha!" },
        [SayWhen.Revenge] = new[] { "That's for last time!", "Payback!", "Told you, {them}!" },
        [SayWhen.Hurt] = new[] { "Ow!", "Oof.", "Lucky hit!" },
        [SayWhen.Crowned] = new[] { "Bow to me!", "The hill is mine!", "Kneel!" },
        [SayWhen.KnockedDown] = new[] { "Ugh...", "Next time...", "Argh!" },
    };

    private static readonly Dictionary<(Trait, SayWhen), string[]> TraitLines = new()
    {
        [(Trait.Reckless, SayWhen.Greet)] = new[] { "CHAAARGE!", "No guard, no fear!", "RAAAH!" },
        [(Trait.Reckless, SayWhen.Win)] = new[] { "WHO'S NEXT?!", "MORE!", "Is that all?!" },
        [(Trait.Reckless, SayWhen.Hurt)] = new[] { "Is that all?", "Just a scratch!", "Ha! Again!" },
        [(Trait.Cowardly, SayWhen.Greet)] = new[] { "Uh oh...", "Can we talk about this?", "Please be gentle.", "I have a family!" },
        [(Trait.Cowardly, SayWhen.Hurt)] = new[] { "Help!", "Not the face!", "Mercy!", "Mummy!" },
        [(Trait.Cowardly, SayWhen.Win)] = new[] { "I... I won?", "Did that count?", "Phew!" },
        [(Trait.Showoff, SayWhen.Greet)] = new[] { "Watch this!", "Take notes.", "Ready for your lesson?", "Try to keep up." },
        [(Trait.Showoff, SayWhen.Win)] = new[] { "Too easy!", "Did you see that?", "Flawless.", "*bows*", "Am I good or what?" },
        [(Trait.Cautious, SayWhen.Greet)] = new[] { "Steady...", "Careful now.", "Let's see what you've got." },
        [(Trait.Cautious, SayWhen.Win)] = new[] { "As planned.", "Patience pays.", "Slow and steady." },
        [(Trait.Vengeful, SayWhen.Rival)] = new[] { "I've waited for this, {them}.", "You'll pay, {them}!", "I never forget." },
        [(Trait.Vengeful, SayWhen.Win)] = new[] { "Remember that.", "And stay down." },
        [(Trait.Cheerful, SayWhen.Greet)] = new[] { "Good luck!", "May the best one win!", "Fun times!", "Hi! *swing*" },
        [(Trait.Cheerful, SayWhen.Win)] = new[] { "Good fight!", "Well fought, {them}!", "That was fun!", "GG!" },
        [(Trait.Cheerful, SayWhen.KnockedDown)] = new[] { "Good one!", "Fair enough!" },
        [(Trait.Grumpy, SayWhen.Greet)] = new[] { "Ugh. You.", "Get off my lawn.", "Not today.", "Hmph." },
        [(Trait.Grumpy, SayWhen.Win)] = new[] { "Hmph.", "Waste of time.", "Stay down." },
        [(Trait.Grumpy, SayWhen.Hurt)] = new[] { "Rude!", "Grr.", "That's it!" },
    };

    /// <summary>A speech bubble, if taunts are on and the fighter isn't talking too much.</summary>
    private void Say(Fighter f, SayWhen when, Fighter? other = null, float chance = 1)
    {
        if (!Settings.Taunts || f.IsBoss && when != SayWhen.Greet) return;
        if (f.SayCooldown > 0 || Time - _lastSpeech < 0.7f || Speeches.Count >= 3) return;
        var trait = TraitOf(f);
        float talk = trait is Trait.Showoff or Trait.Cheerful or Trait.Reckless ? 1.3f : trait == Trait.Cautious ? 0.7f : 1f;
        if (_rng.NextDouble() > chance * talk) return;
        string[] lines = Settings.Personalities && TraitLines.TryGetValue((trait, when), out var tl) && _rng.NextDouble() < 0.75
            ? tl : CommonLines[when];
        if (f.IsBoss) lines = new[] { "PUNY STICKS!", "I AM THE STORM!", "COME, ALL OF YOU!" };
        string text = lines[_rng.Next(lines.Length)]
            .Replace("{them}", other?.Shown ?? "you")
            .Replace("{weapon}", other?.Weapon.Name.ToLowerInvariant() ?? "stick")
            .Replace("{n}", other == null ? "2" : (f.Record.KilledBy.GetValueOrDefault(other.Name) + f.Record.Kills.GetValueOrDefault(other.Name) + 1).ToString());
        Speeches.RemoveAll(s => s.Who == f);
        Speeches.Add(new Speech { Who = f, Text = text, Life = 1.6f + text.Length * 0.04f });
        f.SayCooldown = _rng.Range(7f, 13f);
        _lastSpeech = Time;
    }

    /// <summary>A one-off line (not from the personality tables), with the usual limits.</summary>
    private void Say(Fighter f, string text, float chance = 1)
    {
        if (!Settings.Taunts || f.IsBoss || f.SayCooldown > 0 || Time - _lastSpeech < 0.7f || Speeches.Count >= 3) return;
        if (_rng.NextDouble() > chance) return;
        Speeches.RemoveAll(s => s.Who == f);
        Speeches.Add(new Speech { Who = f, Text = text, Life = 1.6f + text.Length * 0.04f });
        f.SayCooldown = _rng.Range(7f, 13f);
        _lastSpeech = Time;
    }

    private void UpdateSpeech(float dt)
    {
        foreach (var s in Speeches) s.Age += dt;
        Speeches.RemoveAll(s => s.Age >= s.Life || !Fighters.Contains(s.Who) || s.Who.State == FState.Waiting);
    }

    /// <summary>Called when a fighter picks a target, so it can say hello (or something ruder).</summary>
    private void OnNewTarget(Fighter f, Fighter t)
    {
        if (Math.Abs(t.X - f.X) > 380) return;
        if (f.Record.Rival == t.Name) Say(f, SayWhen.Rival, t, 0.8f);
        else Say(f, SayWhen.Greet, t, 0.35f);
    }

    private void OnWin(Fighter winner, Fighter loser, bool revenge)
    {
        if (revenge) { winner.SayCooldown = 0; Say(winner, SayWhen.Revenge, loser); }
        else Say(winner, SayWhen.Win, loser, 0.6f);
        if (TraitOf(loser) == Trait.Cheerful || _rng.NextDouble() < 0.15) { loser.SayCooldown = 0; Say(loser, SayWhen.KnockedDown, winner, 0.5f); }
        // Show-offs milk the moment.
        if (Settings.Personalities && TraitOf(winner) == Trait.Showoff && winner.State == FState.Victory) winner.StateDur = 2.1f;
    }

    private void OnHurt(Fighter f, Fighter? by)
    {
        if (!f.SaidHurt && f.Hp < f.MaxHp * 0.35f && f.Alive)
        {
            f.SaidHurt = true;
            Say(f, SayWhen.Hurt, by, TraitOf(f) == Trait.Cowardly ? 1f : 0.35f);
        }
    }
}
