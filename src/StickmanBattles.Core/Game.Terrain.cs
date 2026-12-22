namespace StickmanBattles.Core;

public sealed partial class Game
{
    /// <summary>Everything fighters can stand on. Index 0 is always the arena floor.</summary>
    public List<Platform> Platforms { get; } = new() { GroundPlatform };

    private static readonly Platform GroundPlatform = new(-100000, 100000, 0, Drawn: false, "ground");
    private List<Platform> _generated = new();
    private List<Platform> _windows = new();

    /// <summary>Picks new random ledges (if generated terrain is on) and rebuilds the platform list.</summary>
    public void RegenerateTerrain()
    {
        _generated = Settings.Terrain is TerrainMode.Generated or TerrainMode.Both
            ? Navigator.Generate(_rng, Width, Height)
            : new List<Platform>();
        _holes.Clear();
        RebuildPlatforms();
    }

    /// <summary>
    /// Ledges made from the tops of open windows (world coordinates: height above the arena floor).
    /// Called by the desktop app whenever windows move.
    /// </summary>
    public void SetWindowPlatforms(IEnumerable<Platform> windows)
    {
        var list = windows.Where(p => p.Height > 40 && p.Height < Height - 100 && p.Width >= 40).ToList();
        if (list.Count == _windows.Count && list.Zip(_windows).All(z => z.First == z.Second)) { _windowsAt = Time; return; }
        CarryOnWindows(_windows, list);
        _windows = list;
        RebuildPlatforms();
    }

    private void RebuildPlatforms()
    {
        Platforms.Clear();
        Platforms.Add(GroundPlatform);
        if (Settings.Terrain is TerrainMode.Generated or TerrainMode.Both) Platforms.AddRange(_generated);
        if (Settings.Terrain is TerrainMode.Windows or TerrainMode.Both) Platforms.AddRange(_windows);
    }
}
