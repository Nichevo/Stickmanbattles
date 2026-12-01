# Stickman Battles

Stickmen fight along the bottom of your Windows desktop, just above the taskbar. The window is
transparent, always on top, and click-through, so you can keep working while they brawl.

King of the hill: when a fighter is knocked out, it comes back from the screen edge with a new random
weapon (and maybe a shield) and takes on the champion again. The champion keeps its weapon and gets a
little health back.

## Run it

1. Unzip `StickmanBattles-win-x64.zip` anywhere and double-click `StickmanBattles.exe`.
   Nothing to install. If Windows SmartScreen warns about an unknown publisher, click
   **More info → Run anyway** (the exe isn't code-signed).
2. A small stickman icon appears in the system tray (you may need the `^` arrow). Right-click it for:
   * **Interact**: turn on to play with them (see below)
   * **Drop a weapon crate**
   * **Size**: Small, Normal, Large, Huge, Giant
   * **Mode**: 1 vs 1 (king of the hill), 2 vs 2 (teams), Free for all
   * Add a fighter (free for all), Pause, Hide, Fighters learn on/off, Forget everything, Open settings folder, Quit

Hotkeys: **Ctrl+Alt+I** interact on/off, **Ctrl+Alt+P** pause, **Ctrl+Alt+H** hide/show, **Ctrl+Alt+Q** quit.

### Interact mode

Normally your mouse goes straight through the fighters. Turn on interact mode (Ctrl+Alt+I) and:

* **Drag a fighter** to pick it up by the head, then let go to throw it. A hard throw hurts when it lands.
* **Right-click a fighter** to cheer it on. For 8 seconds it hits 30% harder and moves faster (gold glow at its feet).
* **Click empty space** in the strip to drop a weapon crate. Whoever walks over it swaps to that weapon.

While interact mode is on, the battle strip catches your clicks, so turn it off (Ctrl+Alt+I again) to use the
desktop under it.

## Settings

`%AppData%\StickmanBattles\settings.json` (created on first run; restart the app after editing):

| Setting | Default | What it does |
|---|---|---|
| `Mode` | Duel | `Duel` (1v1 king of the hill), `Teams` (2v2) or `FreeForAll`. Also in the tray menu. |
| `Fighters` | 4 | Number of fighters in free for all (3 to 8). |
| `Scale` | 1.5 | Size of the stickmen. Also in the tray menu (Small 0.75 to Giant 3). |
| `StripHeight` | 200 | Height of the battle strip at Normal size; it grows with the size setting. |
| `GameSpeed` | 1.0 | Simulation speed. |
| `Learning` | true | Whether fighters keep learning. |
| `ShowHud` | true | Names, health bars, weapon names and the scoreboard. |

What they've learned, plus wins and losses, are saved in `%AppData%\StickmanBattles\save.json`.

## How the fighting works

* **Weapons:** dagger, sword, longsword, mace, axe, spear, warhammer, crossbow, bow. Each has its own reach,
  damage, wind-up time, recovery, knockback and blocking ability. Maces, axes and warhammers cut through blocks.
* **Shields:** buckler (best for parrying), round, kite, and tower (blocks nearly everything but slows you down).
  One-handed weapons get a shield 60% of the time.
* **Block:** cuts damage. **Parry:** a block raised at just the right moment (the first ~0.14 s) cancels the hit
  and stuns the attacker, leaving them open to a counter. A shield can also deflect arrows.
* **Dodge:** a quick roll that you can't be hit during. If cornered, they roll forward past the opponent.
* **Kick:** short range and low damage, but it breaks a block. Archers use it to make space.
* **Quick jab:** a fast, weaker attack. Good for beating a slow swing to the punch.
* **Heavy attack:** a slow charged blow (glows while charging) that does about 1.7x damage and smashes through blocks.
  Fighters save it for when the opponent is stunned or off balance.
* **Leap attack:** jumps in from a distance and strikes on landing. Great for closing in on an archer.
* **Shield bash:** with a shield, shove the opponent, break their guard and stun them briefly.
* **Combos:** after a clean hit they can chain more blows while the opponent is reeling.
* **Power shot / snap shot:** archers can take a slow, hard-hitting aimed shot or a quick, inaccurate one.
* **Ranged:** bows and crossbows have to reload, and reloading is slow while moving. Melee fighters
  sprint at an archer who is reloading.

### Getting better at fighting

Fighters react to what they see: they time their blocks so the parry lands right when the blow does, stay
just outside a shorter weapon's reach and poke, punish a stunned opponent with a heavy attack, break a turtling
opponent's guard with a kick or bash, and lead moving targets with arrows. Their **skill** also grows with every
fight they've had (up to about 60 fights): faster reactions, more precise parries and more combos.

### Teams (2v2)

Red and Orange take on Blue and Teal. Teammates can't hurt each other (arrows fly past friends), the shadows under
their feet show the team color, and the scoreboard counts knockouts per team. A knocked-out fighter comes back from
its own team's side with a new weapon.

### Learning

Each fighter has a small "brain" (a contextual bandit, see `Brain.cs`). In every close-range situation
(distance, what the opponent is doing, whether they're cornered) it scores each option (attack, kick,
block/parry, dodge, advance, retreat, hold) by how well it worked before: damage dealt minus damage taken,
plus bonuses for parries and dodges. It keeps one table for general experience and another for each weapon
matchup, so it can learn things like "parry the warhammer, dodge the crossbow". Learning starts from built-in
instincts and can only shift them so far, so the fighters stay aggressive. In a headless test, a learning
fighter won about 76% of its fights against an identical fighter that couldn't learn (two non-learners split 50/50).

## Project layout

```
src/StickmanBattles.Core      game rules, AI and drawing (no Windows dependencies)
  Armory.cs                   weapons and shields. Add a line here to add a weapon
  Game.cs                     simulation: movement, combat, king of the hill, respawns
  Brain.cs                    learning
  Painter.cs                  procedural stickman animation and weapon drawing
src/StickmanBattles.Desktop   Windows overlay: layered click-through window, tray icon, hotkeys
tools/StickmanBattles.Sim     headless test bench (balance, learning, SVG frame renders)
```

### Build from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run `build.cmd`
(or `dotnet publish src/StickmanBattles.Desktop -c Release -o publish`). The exe ends up in `publish\`.

Test bench (works on any OS):

```
dotnet run --project tools/StickmanBattles.Sim -c Release -- matrix 40   # weapon vs weapon win rates
dotnet run --project tools/StickmanBattles.Sim -c Release -- stats 800   # king of the hill run
dotnet run --project tools/StickmanBattles.Sim -c Release -- learn 3000  # learner vs non-learner
```

### Ideas for later

Multi-monitor support, more fighters with team colors, a weapon editor (JSON), sound effects,
jumping and dropping onto windows, and a stats window showing what each fighter has learned.
