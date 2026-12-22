namespace StickmanBattles.Core;

public sealed class CommentLine
{
    public string Text = "";
    public Rgba Color;
    public float Age;
}

/// <summary>A little announcer box that calls the action.</summary>
public sealed partial class Game
{
    public List<CommentLine> Commentary { get; } = new();
    public const float CommentLife = 7f;
    private float _lastComment = -10;

    /// <summary>Adds a line to the announcer box. Routine lines are dropped if the announcer has just spoken.</summary>
    public void Announce(string text, Rgba color, bool important = true)
    {
        if (!Settings.Commentator) return;
        if (!important && Time - _lastComment < 2.5f) return;
        Commentary.Add(new CommentLine { Text = text, Color = color });
        while (Commentary.Count > 3) Commentary.RemoveAt(0);
        _lastComment = Time;
    }

    private void UpdateCommentary(float dt)
    {
        foreach (var l in Commentary) l.Age += dt;
        Commentary.RemoveAll(l => l.Age > CommentLife);
    }

    private string Pick(params string[] lines) => lines[_rng.Next(lines.Length)];

    private void CommentKO(Fighter winner, Fighter loser)
    {
        if (winner.IsBoss) { Announce(Pick($"{winner.Shown} swats {loser.Shown} aside!", $"{loser.Shown} is no match for {winner.Shown}!"), winner.Color); return; }
        string w = winner.Weapon.Name.ToLowerInvariant();
        string line = winner.Weapon.Shape switch
        {
            WeaponShape.Bow or WeaponShape.Crossbow => Pick($"{winner.Shown} picks off {loser.Shown} from range!", $"Bullseye! {loser.Shown} is down."),
            WeaponShape.Bomb => Pick($"KABOOM! {loser.Shown} goes up with the bomb.", $"{winner.Shown} blows {loser.Shown} away!"),
            WeaponShape.Warhammer or WeaponShape.Mace or WeaponShape.Club or WeaponShape.SteamHammer => Pick($"{winner.Shown} flattens {loser.Shown}!", $"Bonk! {loser.Shown} won't remember that one."),
            WeaponShape.Spear or WeaponShape.Trident or WeaponShape.Halberd or WeaponShape.Glaive => Pick($"{winner.Shown} keeps {loser.Shown} at arm's length... and wins!", $"Reach wins it for {winner.Shown}."),
            WeaponShape.Katana or WeaponShape.Rapier or WeaponShape.Scimitar => Pick($"A clean cut from {winner.Shown}!", $"{winner.Shown}'s {w} is too quick for {loser.Shown}."),
            WeaponShape.FireStaff => Pick($"{loser.Shown} is toast!", $"{winner.Shown} turns up the heat."),
            WeaponShape.LightningStaff => Pick($"Struck by lightning! {loser.Shown} is down.", $"{winner.Shown} calls down the storm."),
            _ => Pick($"{winner.Shown} knocks out {loser.Shown}!", $"{loser.Shown} is down! {winner.Shown} did it with the {w}.", $"What a finish from {winner.Shown}!", $"{winner.Shown} sends {loser.Shown} flying!"),
        };
        Announce(line, winner.Color, important: false);
        if (winner.Streak is 3 or 5 or 8 or 12) Announce($"{winner.Shown} is on a {winner.Streak}-fight streak!", winner.Color);
    }
}
