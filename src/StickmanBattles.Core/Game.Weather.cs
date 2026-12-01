namespace StickmanBattles.Core;

public enum WeatherKind { Clear, Rain, Storm, Snow }
/// <summary>What the player picked: follow the seasons, or force one kind of weather.</summary>
public enum WeatherSetting { Seasons, Off, Clear, Rain, Storm, Snow }
public enum Season { Spring, Summer, Autumn, Winter }

public struct WeatherDrop
{
    public Vec2 Pos, Vel;
    public byte Kind;      // 0 rain, 1 snow, 2 leaf, 3 firefly
    public float Life, Phase;
    public Rgba Color;
}

public sealed partial class Game
{
    /// <summary>The real clock. The desktop app uses the PC's local time; the test bench can fake it.</summary>
    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    public WeatherKind Weather { get; private set; }
    public Season Season { get; private set; }
    /// <summary>0 in daylight, 1 in the middle of the night.</summary>
    public float Night { get; private set; }
    /// <summary>How hard it is raining or snowing right now (eases in and out).</summary>
    public float WeatherAmount { get; private set; }
    public float SnowDepth { get; private set; }
    public List<WeatherDrop> Drops { get; } = new();
    public float BoltX { get; private set; }
    public float BoltTime { get; private set; } = 99;

    private WeatherKind _wantWeather;
    private float _weatherCheck, _thunderTimer = 10;

    public string WeatherDescription
    {
        get
        {
            string w = Weather switch
            {
                WeatherKind.Rain => "rain", WeatherKind.Storm => "thunderstorm", WeatherKind.Snow => "snow", _ => "clear skies",
            };
            string time = Night > 0.6f ? "night" : Night > 0.05f ? (Clock().Hour < 12 ? "dawn" : "dusk") : "day";
            return $"{Season.ToString().ToLowerInvariant()}, {w}, {time}";
        }
    }

    public static Season SeasonOf(DateTime d, bool south = false) => ((d.Month + (south ? 6 : 0) - 1) % 12 + 1) switch
    {
        12 or 1 or 2 => Season.Winter, 3 or 4 or 5 => Season.Spring, 6 or 7 or 8 => Season.Summer, _ => Season.Autumn,
    };

    /// <summary>Southern hemisphere? From the setting, or guessed from the PC's time zone.</summary>
    public bool South => Settings.Hemisphere switch
    {
        Hemisphere.South => true,
        Hemisphere.North => false,
        _ => GuessSouth(),
    };

    private static bool? _southGuess;
    public static bool GuessSouth()
    {
        if (_southGuess is { } s) return s;
        string id = "";
        try { id = TimeZoneInfo.Local.Id + " " + TimeZoneInfo.Local.StandardName; } catch { }
        string[] south = { "New Zealand", "Auckland", "Chatham", "Australia", "AUS ", "Tasmania", "South Africa", "Johannesburg", "Argentina",
            "Buenos_Aires", "E. South America", "Sao_Paulo", "Pacific SA", "Santiago", "Paraguay", "Montevideo", "Fiji", "Tonga", "Samoa", "Mauritius", "Namibia" };
        _southGuess = south.Any(x => id.Contains(x, StringComparison.OrdinalIgnoreCase));
        return _southGuess.Value;
    }

    /// <summary>Night falls between about 7 and 9:30 in the evening and lifts between 5 and 7 in the morning.</summary>
    public static float NightAt(DateTime d)
    {
        float h = d.Hour + d.Minute / 60f;
        if (h < 5 || h >= 21.5f) return 1;
        if (h < 7) return 1 - (h - 5) / 2;
        if (h >= 19) return (h - 19) / 2.5f;
        return 0;
    }

    /// <summary>The weather follows the season: a new roll every 20 minutes of real time, the same all day for a given slot.</summary>
    private WeatherKind SeasonalWeather(DateTime d)
    {
        int slot = d.Hour * 3 + d.Minute / 20;
        var r = new Random(d.Year * 10000 + d.DayOfYear * 100 + slot);
        double x = r.NextDouble();
        return SeasonOf(d, South) switch
        {
            Season.Winter => x < 0.4 ? WeatherKind.Snow : x < 0.5 ? WeatherKind.Rain : WeatherKind.Clear,
            Season.Spring => x < 0.3 ? WeatherKind.Rain : x < 0.38 ? WeatherKind.Storm : WeatherKind.Clear,
            Season.Summer => x < 0.12 ? WeatherKind.Storm : x < 0.2 ? WeatherKind.Rain : WeatherKind.Clear,
            _ => x < 0.3 ? WeatherKind.Rain : x < 0.36 ? WeatherKind.Storm : WeatherKind.Clear,
        };
    }

    private void UpdateWeather(float dt)
    {
        _weatherCheck -= dt;
        if (_weatherCheck <= 0)
        {
            _weatherCheck = 5;
            var now = Clock();
            Season = SeasonOf(now, South);
            float wasNight = Night;
            Night = Settings.DayNight ? NightAt(now) : 0;
            if (Time > 5 && wasNight < 0.5f && Night >= 0.5f) Announce("Night falls. Light the lanterns!", new Rgba(90, 90, 140));
            if (Time > 5 && wasNight >= 0.5f && Night < 0.5f) Announce("Dawn breaks over the battlefield.", new Rgba(200, 140, 40));
            _wantWeather = Settings.Weather switch
            {
                WeatherSetting.Off or WeatherSetting.Clear => WeatherKind.Clear,
                WeatherSetting.Rain => WeatherKind.Rain,
                WeatherSetting.Storm => WeatherKind.Storm,
                WeatherSetting.Snow => WeatherKind.Snow,
                _ => SeasonalWeather(now),
            };
        }
        // Ease out of the old weather before easing into the new.
        if (_wantWeather != Weather)
        {
            WeatherAmount = Math.Max(0, WeatherAmount - dt * 0.1f);
            if (WeatherAmount <= 0 || Weather == WeatherKind.Clear)
            {
                Weather = _wantWeather;
                if (Time > 5) Announce(Weather switch
                {
                    WeatherKind.Rain => "It's starting to rain.", WeatherKind.Storm => "Thunder in the distance... a storm is coming.",
                    WeatherKind.Snow => "Snow is falling.", _ => "The skies clear.",
                }, new Rgba(90, 110, 140));
            }
        }
        else if (Weather != WeatherKind.Clear) WeatherAmount = Math.Min(1, WeatherAmount + dt * 0.08f);
        else WeatherAmount = 0;

        float area = Width / 1600f;
        float amt = WeatherAmount;
        switch (Weather)
        {
            case WeatherKind.Rain or WeatherKind.Storm:
                SpawnDrops(dt * (Weather == WeatherKind.Storm ? 260 : 160) * area * amt, 0);
                break;
            case WeatherKind.Snow:
                SpawnDrops(dt * 45 * area * amt, 1);
                break;
        }
        bool seasonal = Settings.Weather != WeatherSetting.Off && Settings.SeasonalTouches;
        if (seasonal && Season == Season.Autumn) SpawnDrops(dt * 1.2f * area, 2);
        if (seasonal && Season == Season.Summer && Night > 0.5f && Drops.Count(d => d.Kind == 3) < 12 * area) SpawnDrops(dt * 2 * area, 3);

        // Snow settles slowly and melts slowly.
        if (Weather == WeatherKind.Snow && seasonal) SnowDepth = Math.Min(5, SnowDepth + dt * 0.03f * amt);
        else SnowDepth = Math.Max(0, SnowDepth - dt * (Weather is WeatherKind.Rain or WeatherKind.Storm ? 0.05f : 0.01f));

        // Thunder and lightning: just for show, far off.
        BoltTime += dt;
        if (Weather == WeatherKind.Storm && amt > 0.5f)
        {
            _thunderTimer -= dt;
            if (_thunderTimer <= 0)
            {
                _thunderTimer = _rng.Range(8f, 22f);
                BoltX = _rng.Range(Width * 0.1f, Width * 0.9f);
                BoltTime = 0;
                Emit(SoundKind.Zap, 0.15f, BoltX);
            }
        }

        for (int i = Drops.Count - 1; i >= 0; i--)
        {
            var d = Drops[i];
            d.Life -= dt;
            d.Phase += dt;
            if (d.Kind == 1) d.Vel = new Vec2(MathF.Sin(d.Phase * 1.3f + d.Pos.X) * 22, d.Vel.Y);
            if (d.Kind == 2) d.Vel = new Vec2(28 + MathF.Sin(d.Phase * 2 + d.Pos.X) * 40, d.Vel.Y);
            if (d.Kind == 3) d.Vel = new Vec2(MathF.Sin(d.Phase * 0.9f + d.Pos.X) * 18, MathF.Cos(d.Phase * 1.1f + d.Pos.Y) * 12);
            d.Pos += d.Vel * dt;
            bool landed = d.Kind != 3 && d.Pos.Y >= FloorScreenY(d.Pos.X, d.Pos.Y - d.Vel.Y * dt) - 1;
            if (landed && d.Kind == 0 && _rng.NextDouble() < 0.25)
                Particles.Add(new Particle { Pos = d.Pos, Vel = new Vec2(_rng.Range(-30f, 30f), _rng.Range(-60f, -20f)), Life = 0.15f, MaxLife = 0.15f, Size = 1f, Color = new Rgba(150, 180, 220, 200), Gravity = true });
            if (landed && d.Kind == 2 && d.Life > 3) { d.Vel = default; d.Life = 3; } // leaves rest a moment
            if (d.Life <= 0 || (landed && d.Kind < 2) || d.Pos.X < -20 || d.Pos.X > Width + 20) { Drops.RemoveAt(i); continue; }
            Drops[i] = d;
        }
    }

    private float _dropDebt;

    private void SpawnDrops(float count, byte kind)
    {
        _dropDebt += count;
        while (_dropDebt >= 1)
        {
            _dropDebt -= 1;
            if (Drops.Count > 900) continue;
            var d = new WeatherDrop { Kind = kind, Phase = _rng.Range(0f, 6f) };
            switch (kind)
            {
                case 0:
                    d.Pos = new Vec2(_rng.Range(-20f, Width + 20), _rng.Range(-30f, 0f));
                    d.Vel = new Vec2(-60, _rng.Range(650f, 800f));
                    d.Life = 5;
                    break;
                case 1:
                    d.Pos = new Vec2(_rng.Range(-20f, Width + 20), _rng.Range(-20f, 0f));
                    d.Vel = new Vec2(0, _rng.Range(35f, 60f));
                    d.Life = 60;
                    break;
                case 2:
                    d.Pos = new Vec2(_rng.Range(-40f, Width * 0.9f), _rng.Range(-20f, Height * 0.3f));
                    d.Vel = new Vec2(30, _rng.Range(30f, 50f));
                    d.Life = 40;
                    d.Color = _rng.Next(3) switch { 0 => new Rgba(220, 120, 30), 1 => new Rgba(190, 60, 30), _ => new Rgba(170, 130, 40) };
                    break;
                default:
                    d.Pos = new Vec2(_rng.Range(0f, Width), Ground - _rng.Range(10f, 120f));
                    d.Life = _rng.Range(8f, 20f);
                    break;
            }
            Drops.Add(d);
        }
    }

    /// <summary>Rain puts fires out sooner; snow slows everyone a little.</summary>
    private float WeatherWalkMul => Weather == WeatherKind.Snow ? 1 - 0.1f * WeatherAmount : 1;
    private bool Raining => Weather is WeatherKind.Rain or WeatherKind.Storm && WeatherAmount > 0.3f;
}
