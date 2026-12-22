namespace StickmanBattles.Core;

/// <summary>One kind of event the scheduler can start.</summary>
public sealed record EventKind(string Key, string Name, string Group, float[] PerHour, Func<Game, bool> Start, bool Big = true, Func<Game, bool>? Enabled = null)
{
    /// <summary>Times per hour at a rate (Off, Rare, Normal, Often).</summary>
    public float Rate(EventRate r) => r == EventRate.Off ? 0 : PerHour[(int)r - 1];
}

/// <summary>
/// Events on a clock. Each kind has its own rate in "times per hour"; the scheduler picks random gaps around
/// that rate, and if an event is due while another big one is going, it waits its turn instead of being skipped.
/// So "about 2 an hour" really means about 2 an hour.
/// </summary>
public sealed partial class Game
{
    public static readonly List<EventKind> EventKinds = new()
    {
        new("boss", "Boss fight", "Bosses", new[] { 1.5f, 3f, 6f }, g => g.SummonBoss()),
        new("tournament", "Tournament", "Tournaments", new[] { 0.5f, 1f, 2f }, g => g.QueueTournament()),
        new("giant", "Giant", "World", new[] { 0.75f, 1.5f, 3f }, g => g.SummonGiant()),
        new("dragon", "Dragon", "World", new[] { 0.75f, 1.5f, 3f }, g => g.SummonDragon()),
        new("robot", "Robot boss", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonRobot(), Enabled: g => g.Settings.SciFi),
        new("aliens", "Alien invasion", "World", new[] { 0.5f, 1f, 2f }, g => g.StartInvasion(), Enabled: g => g.Settings.Aliens),
        new("villain", "Villain from history", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonVillain(), Enabled: g => g.Settings.Legends),
        new("beast", "Mythic beast", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonBeast(), Enabled: g => g.Settings.Legends),
        new("supervillain", "Supervillain", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonSuperVillain(), Enabled: g => g.Settings.Legends),
        new("hero", "Hero visit", "World", new[] { 0.75f, 1.5f, 3f }, g => g.VisitHero(), Big: false, Enabled: g => g.Settings.Legends),
        new("timerift", "Time rift", "World", new[] { 0.5f, 1f, 2f }, g => g.OpenTimeRift(), Big: false),
        new("kraken", "Desktop kraken", "World", new[] { 0.4f, 0.75f, 1.5f }, g => g.SummonKraken()),
        new("bosswar", "Boss war", "Bosses", new[] { 0.25f, 0.5f, 1f }, g => g.StartBossWar()),
        new("tank", "Tank", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonTank(), Enabled: g => g.Settings.Eras),
        new("biplane", "Biplane fly-by", "World", new[] { 1f, 2f, 4f }, g => g.SummonPlane(), Big: false, Enabled: g => g.Settings.Eras),
        new("jeep", "Jeep ride", "World", new[] { 1f, 2f, 4f }, g => g.SummonJeep(), Big: false, Enabled: g => g.Settings.Eras && g.Settings.Mounts),
        new("mech", "Mech suit drop", "World", new[] { 0.5f, 1f, 2f }, g => g.SummonMech(), Big: false, Enabled: g => g.Settings.SciFi),
    };

    /// <summary>"about 2 an hour", "about one every 2 hours"... for the settings window.</summary>
    public static string PerHourText(float perHour)
    {
        if (perHour <= 0) return "never";
        if (perHour >= 1) return perHour == 1 ? "about once an hour" : $"about {perHour:0.#} an hour";
        float hours = 1 / perHour;
        if (hours < 2) return $"about once every {MathF.Round(hours * 6) * 10:0} minutes";
        return $"about once every {hours:0.#} hours";
    }

    /// <summary>The rate set for an event kind (its own setting, or the older group setting).</summary>
    public EventRate RateOf(EventKind k)
    {
        if (k.Enabled != null && !k.Enabled(this)) return EventRate.Off;
        if (Settings.EventRates.TryGetValue(k.Key, out var s) && Enum.TryParse<EventRate>(s, out var r)) return r;
        return k.Group switch { "Bosses" => Settings.Bosses, "Tournaments" => Settings.Tournaments, _ => Settings.WorldEvents };
    }

    private readonly Dictionary<string, float> _eventDue = new();
    private readonly Dictionary<string, EventRate> _eventRate = new();   // the rate each time was picked for
    private float _bigEventEnded = -999;
    private bool _wasBig;
    private bool _tournamentQueued;

    /// <summary>Something big is going on (a boss, an invasion, a tournament...), so other big events wait.</summary>
    public bool BigEventOn => Boss != null || Fighters.Any(f => f.IsBoss && f.Alive && !f.Minion) || Saucer != null || Tournament != null || StartRaidOn || _bigChecks.Any(c => c(this));
    private static readonly List<Func<Game, bool>> _bigChecks = new();

    private float NextGap(EventKind k)
    {
        float rate = k.Rate(RateOf(k));
        if (rate <= 0) return float.MaxValue;
        // exponential gaps (random, but averaging the set rate), never shorter than a fifth of the average
        float mean = 3600f / rate;
        return Math.Max(mean * 0.2f, -mean * MathF.Log(1 - (float)_rng.NextDouble() * 0.999f));
    }

    private void UpdateSchedule(float dt)
    {
        bool big = BigEventOn;
        if (_wasBig && !big) _bigEventEnded = Time;
        _wasBig = big;
        if (Fighters.Count(f => f.Alive && !f.IsBoss) < 2) return;
        EventKind? due = null;
        // big events take turns, with a breather between them; the small ones carry on regardless
        bool bigWaits = big || Time - _bigEventEnded < 45;
        foreach (var k in EventKinds)
        {
            if (!_eventDue.TryGetValue(k.Key, out var at) || RateOf(k) == EventRate.Off && at < float.MaxValue)
            {
                _eventDue[k.Key] = at = RateOf(k) == EventRate.Off ? float.MaxValue : Time + 45 + NextGap(k) * 0.5f;
            }
            else if (RateOf(k) != EventRate.Off && _eventRate.GetValueOrDefault(k.Key, RateOf(k)) != RateOf(k)) _eventDue[k.Key] = at = Time + NextGap(k);
            _eventRate[k.Key] = RateOf(k);
            if (k.Big && bigWaits) continue;
            if (Time >= at && (due == null || at < _eventDue[due.Key])) due = k;
        }
        if (due == null) return;
        if (due.Start(this))
        {
            _eventDue[due.Key] = Time + NextGap(due);
            Save.EventCounts[due.Key] = Save.EventCounts.GetValueOrDefault(due.Key) + 1;
            Save.EventLast[due.Key] = DateTime.Now;
        }
        else _eventDue[due.Key] = Time + 10;   // couldn't start right now: try again shortly
    }

    /// <summary>Seconds until the next event of this kind is due (for the settings window), or null if it's off.</summary>
    public float? SecondsUntil(string key) =>
        _eventDue.TryGetValue(key, out var at) && at < float.MaxValue ? Math.Max(0, at - Time) : null;

    /// <summary>Brings an event forward so it happens now (or as soon as it can).</summary>
    public void TriggerSoon(string key) { _eventDue[key] = Time; _bigEventEnded = -999; }

    /// <summary>Tournaments start between fights, so this queues one for the next knockout.</summary>
    private bool QueueTournament()
    {
        if (Tournament != null || Saucer != null || Fighters.Count(f => !f.IsBoss) < 2) return false;
        _tournamentQueued = true;
        return true;
    }

}
