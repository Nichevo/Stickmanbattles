namespace StickmanBattles.Core;

/// <summary>
/// A new challenge each day (picked from the date, so it's the same all day). Any fighter can complete it,
/// and you get 50 betting points when they do.
/// </summary>
public sealed partial class Game
{
    private float _challengeCheck;
    public const int ChallengeReward = 50;

    /// <summary>"Today: 3 knockouts with a katana (1/3)", or null when challenges are off.</summary>
    public string? ChallengeText
    {
        get
        {
            if (!Settings.DailyChallenges || Save.ChallengeKind == "") return null;
            string what = Save.ChallengeKind switch
            {
                "weapon" => $"{Save.ChallengeGoal} knockouts with a {Save.ChallengeArg.ToLowerInvariant()}",
                "ranged" => $"{Save.ChallengeGoal} knockouts with ranged weapons or magic",
                "parry" => $"{Save.ChallengeGoal} parries",
                "streak" => $"a fighter wins {Save.ChallengeGoal} in a row",
                "boss" => "bring down a boss, giant, dragon or robot",
                "chest" => $"open {Save.ChallengeGoal} treasure chests",
                "joust" => $"{Save.ChallengeGoal} knockouts from horseback",
                "underdog" => $"{Save.ChallengeGoal} upsets (beat someone 3+ levels higher)",
                "plunge" => $"{Save.ChallengeGoal} plunge attacks from a ledge",
                "sack" => "sack an enemy fort",
                _ => Save.ChallengeKind,
            };
            return Save.ChallengeDone ? $"Today's challenge done: {what}!" : $"Today: {what} ({Save.ChallengeProgress}/{Save.ChallengeGoal})";
        }
    }

    private void UpdateChallenge(float dt)
    {
        _challengeCheck -= dt;
        if (_challengeCheck > 0 || !Settings.DailyChallenges) return;
        _challengeCheck = 5;
        string day = Clock().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (Save.ChallengeDay == day && Save.ChallengeKind != "") return;
        NewChallenge(day);
    }

    private void NewChallenge(string day)
    {
        // (string.GetHashCode is different every time the program runs, so the date's digits are the seed)
        var rng = new Random(int.Parse(day.Replace("-", ""), System.Globalization.CultureInfo.InvariantCulture) ^ 0x5bd1e995);
        var options = new List<(string Kind, string Arg, int Goal)>
        {
            ("parry", "", 12), ("streak", "", 4), ("ranged", "", 5), ("underdog", "", 2),
        };
        if (Platforms.Count > 1) options.Add(("plunge", "", 3));   // needs something to jump off
        var melee = Armory.Weapons.Where(w => !w.Ranged && SetAllowed(w)).ToList();
        // with ages on, only a weapon that's around for most of them, so it can turn up today
        if (AgesOn) melee = melee.Where(w => { var (from, to) = AgesOf(w); return Math.Min((int)to, LastAge) - Math.Max((int)from, FirstAge) >= Math.Min(3, LastAge - FirstAge); }).ToList();
        options.Add(("weapon", melee[rng.Next(melee.Count)].Name, 3));
        options.Add(("weapon", melee[rng.Next(melee.Count)].Name, 3));
        if (Settings.Bosses != EventRate.Off || Settings.WorldEvents != EventRate.Off) options.Add(("boss", "", 1));
        if (Settings.LootChests) options.Add(("chest", "", 3));
        if (Settings.Mounts) options.Add(("joust", "", 2));
        if (Settings.Forts && Mode == GameMode.Teams) options.Add(("sack", "", 1));
        var pick = options[rng.Next(options.Count)];
        Save.ChallengeDay = day;
        Save.ChallengeKind = pick.Kind;
        Save.ChallengeArg = pick.Arg;
        Save.ChallengeGoal = pick.Goal;
        Save.ChallengeProgress = 0;
        Save.ChallengeDone = false;
        if (Time > 1) Announce($"A new day, a new challenge. {ChallengeText}", new Rgba(30, 130, 60), important: false);
    }

    /// <summary>Something happened that might count toward today's challenge.</summary>
    private void Challenge(string what, Fighter? f, Fighter? other = null)
    {
        if (!Settings.DailyChallenges || Save.ChallengeDone || Save.ChallengeKind == "" || f == null || f.IsBoss) return;
        bool counts = (Save.ChallengeKind, what) switch
        {
            ("weapon", "ko") => f.Weapon.Name == Save.ChallengeArg || f.Weapon.Name == "Golden " + Save.ChallengeArg.ToLowerInvariant(),
            ("ranged", "ko") => f.Weapon.Ranged,
            ("joust", "ko") => f.Horse != null,
            ("underdog", "ko") => other != null && other.Level - f.Level >= 3,
            ("parry", "parry") => true,
            ("boss", "boss") => true,
            ("chest", "chest") => true,
            ("plunge", "plunge") => true,
            ("sack", "sack") => true,
            _ => false,
        };
        if (Save.ChallengeKind == "streak" && what == "ko")
        {
            Save.ChallengeProgress = Math.Max(Save.ChallengeProgress, Math.Min(f.Streak, Save.ChallengeGoal));
            counts = false;
            if (Save.ChallengeProgress >= Save.ChallengeGoal) Complete(f);
            return;
        }
        if (!counts) return;
        Save.ChallengeProgress++;
        if (Save.ChallengeProgress >= Save.ChallengeGoal) Complete(f);
    }

    private void Complete(Fighter f)
    {
        Save.ChallengeDone = true;
        Save.ChallengesCompleted++;
        Save.Points += ChallengeReward;
        Save.BestPoints = Math.Max(Save.BestPoints, Save.Points);
        AddText($"CHALLENGE COMPLETE! +{ChallengeReward} pts", new Vec2(Width / 2, Ground - 170), 14, new Rgba(30, 150, 60), life: 3f);
        Announce($"{f.Shown} completes today's challenge! You earn {ChallengeReward} points.", new Rgba(30, 150, 60));
        Confetti(new Vec2(f.X, Ground - f.Y - 70), 40);
        Emit(SoundKind.Cheer, 0.6f, f.X);
    }
}
