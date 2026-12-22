# Stickman Battles

Stickmen fight on your Windows desktop: along the taskbar, across the bottom half of the screen, or over the
whole screen, climbing on top of your open windows. The window is transparent, always on top, and click-through,
so you can keep working while they brawl.

King of the hill: when a fighter is knocked out, it comes back from the screen edge with a new random weapon
(and maybe a shield, and maybe a war dog) and takes on the king again. Every king's reign is recorded.

![Team fights pair off into duels](docs/v6-duels.gif)

![Weapon counters, finishing blows and kingdoms with landmarks](docs/v52-counters.gif)

![Locked blades, shoves and a disarm](docs/v51-melee.gif)

![A highwayman villain and a bronze hoplite who came to help](docs/v5-legends.gif)

![A tank rolls in while a biplane drops bombs](docs/v5-tank.gif)

![The desktop kraken](docs/v5-kraken.gif)

## New in v6.4

![The European side enters the Stone Age, then the Harbour side enters the Steam Age](docs/v64-ages.gif)

* **Five ages:** in team battles each side works its way from **Wood** to **Stone**, **Iron**, **Gunpowder** and **Steam** on its own. Knockouts,
  quiet spells and special buildings all teach it something, and the losing side learns too, more slowly. At the normal pace it takes
  about 45 minutes to reach Steam. A fanfare and a banner mark each new age.
* **The kingdom changes with it:** timber halls and huts become stone castles, then get iron-bound gates and braziers, bastions with
  cannons, and at last chimneys, brass pipes, gas lamps and a tower clock that tells the real time. Buildings change over one by one, and each of the
  six kingdoms keeps its own style.
* **So do the weapons:** clubs, spears and bows first; longswords and maces in the Stone Age; crossbows and halberds in the Iron Age. New:
  **club**, **musket**, **blunderbuss**, **flintlock pistols**, **steam hammer** and **rivet gun**. Magic turns up in every age.
* **Wall cannons** fire on raiders and monsters from the Gunpowder Age, and a **steam tank** rolls out now and then in the Steam Age.
* **Upgrades:** half way through each age a side picks one of two, such as sharper steel or heavier armour. Its leader decides (experienced ones
  choose better), or you can set attack or defence for each side.
* **Settings** (Game tab): how fast, which age to start in, which to stop at, each side's upgrades, and buttons to jump to the next age. Set the
  pace to Off to play as before. A head start of one age is worth a little, not a walkover: the side ahead won between 47% and 57% of test games.

![Every kingdom in every age, from Wood on the left to Steam on the right](docs/v64-ages.png)

## New in v6.3

![Highland fighters raid a Harbour town](docs/v63-kingdoms.gif)

* **Four new kingdoms:** **Highland**, **Harbour**, **Northern Raiders** and **Desert** join European and Japanese, each with its own castle
  at every level, houses, flags, favourite weapons and shields. Pick each side's kingdom, or leave it to chance and choose which ones
  can turn up.
* **Fourteen new special buildings:**
  * Highland: clan forge, war-horn hall, **beast pens** (a war boar bowls the other side over) and **standing stones** (a rune shield
    sometimes swallows a killing blow).
  * Harbour: **lighthouse** (raiders are seen early and dazzled), **shipwright's yard** (a catapult ship sails in and lobs stones),
    **alchemist** (healing potions, and fire bombs for raiders) and **cathedral** (a healer monk walks out to the worst hurt).
  * Northern Raiders: **mead hall** (knockouts heal more and inspire), **rune stones** (arrows and magic hurt less), **smokehouse**
    (healing between fights) and **longship dock** (raids arrive by longship with an extra raider).
  * Desert: **bazaar** (gilded weapons that hit 15% harder), **desert stable** (fast horses), **water garden** (quicker breath, and fires
    go out fast) and **observatory** (parries are easier to time).
* **Clothing for all six:** kilts, sailor stripes, fur cloaks, desert robes, tabards and hakama, worn under any armour. Villagers dress
  the part too. Everyone, team battles only, or off.
* **Even odds:** every kingdom was played against every other, and each side wins between 45% and 55% of the time.

![Highland, Harbour, Northern and Desert castles, and the clothing of all six kingdoms](docs/v63-kingdoms.png)

## New in v6.2

![The same fight before and after: planted feet, weighty swings, and hits that knock them the right way](docs/v62-animation.gif)

* **Better fight animation:** feet stay planted when they walk, run or get shoved back. Heavy weapons start slowly, are stepped into and
  carry on past the target; light blades snap back. A hit bends the body by where it lands (a chop drives them down, a rising cut
  lifts them, a thrust folds them up), blocks jolt the guard, and knockouts fall the way they were struck. Tired fighters hunch and
  heave. The fights themselves play out exactly as before. Untick "Smooth fight animation" on the Display tab for the old poses.
* **Out of the way of full-screen apps:** when a game, video or slide show fills their screen, the fighters hide, pause and go quiet,
  then carry on where they left off. Game tab: hide and pause (the default), hide but keep fighting, or stay on top.
  Ctrl+Alt+H brings them back over it.
* **Pick a screen:** with more than one monitor, choose which one they fight on (Game tab or the tray menu). If it's unplugged they
  move to the main one until it's back.
* **Fixed:** a biplane's bomb deciding a tournament match could crash the game (new in v6.1.2). If a fight ever does go wrong, the game now
  starts a fresh one instead of closing.

## New in v6.1.2

A bug-fix release after a full review. The most noticeable fixes:

* **Long sessions:** the game clock no longer drifts or stops after a day or two of running, and the save file levels off instead of
  growing for ever (which caused a hitch after knockouts).
* **Bosses:** the survivor of a boss war can be beaten or leaves like any other boss; giants and dragons in a boss war no longer hurt
  the side they're fighting for; the kraken counts as one boss, not three.
* **Kingdoms:** tournaments and team-size changes no longer lose fort progress; raids wait for bosses, invasions and truces to finish;
  aliens go home if forts are switched off while they hold one.
* **Fair play:** bets that can no longer win are refunded, a visiting legend can't take the crown, every daily challenge is possible
  with your settings, and "Fists" are no longer dropped as a weapon.
* **Fighters:** picking up a one-handed weapon keeps your shield, blasted ledges grow back, and climbers fall if their window goes.
* **Settings and tray:** the settings window follows changes made from the tray and hotkeys and no longer wipes a name while you type
  it. The tray icon comes back if Explorer restarts, the arena follows the taskbar when you move or resize it, sound recovers after a
  headset is unplugged, and "Forget everything" now really does. A damaged settings file is kept as `.broken`.

## New in v6.1.1

![Aliens seize the blue castle, ray-gun a shrine and beam buildings up, until the team wins it back](docs/v611-takeover.gif)

* **Counters that count:** a heavy weapon now beats a light blade about 85% of the time, a long weapon beats a heavy one about 72%,
  and a quick blade beats a long weapon about 79% (it was 69%, 53% and 56%). Counter hits land harder and shove further, the
  countered fighter's own blows are weaker and slower, and heavies rarely snap a spear's haft. A **specialist** (10+ knockouts with
  that weapon) or a **far better fighter** (5+ levels higher, or gifted against an ungifted foe) can still hold their own.
* **Watch the kingdoms grow:** each time the game starts, both sides begin from a bare fort (turn on "Keep the kingdoms between
  sessions" for the old way), and forts take a little longer to grow.
* **Tougher bosses and invaders:** 25% more health and 15% harder hits. Any that wander into a village wreck its newest building:
  giants, brutes and robots knock it flat; dragons, tanks and ray-gun aliens set it alight.
* **Alien takeovers:** invaders who outlast the defenders sometimes stay and seize the nearer castle, under a green force field and
  their own flag. Every 30-45 seconds the saucer flies over and beams up a building. Knock out every alien to win the castle back
  (or wait three minutes and they leave with what they took). Away from the forts, they dig in for another round instead.

## New in v6.1 (part 2: the kingdoms)

![A European and a Japanese village on fire: one is saved by the bucket chain, one burns to ruins](docs/v61-fire.gif)

* **Two cultures:** each side of the arena is a **European** or a **Japanese** kingdom, picked at random when a side starts from
  a bare fort (or set it: Random, One of each, Both European, Both Japanese). A side that's sacked back to nothing may come back as
  the other culture.
* **Smaller castles that grow in style:** European palisade, stone wall with a portcullis, round tower with a slate cone, then a full
  castle with a keep and a long banner. Japanese bamboo fence with nobori banners, plaster wall on a stone base, a two-storey turret,
  then a three-storey keep with sweeping roofs and gold roof fish. Houses are smaller too: half-timbered cottages, or townhouses with
  slatted fronts, team-coloured noren curtains and paper lanterns.
* **Four special buildings each, with their own skills:**
  * European: **forge** (hit 6% harder, weapons wear slower), **stables** (a quarter of fighters ride back in on a horse),
    **great hall** (a war horn now and then inspires the whole team), **siege workshop** (raids always bring a tougher siege engine).
  * Japanese: **swordsmith** (hit 6% harder, blades almost never snap), **dojo** (+25% XP and quicker swings),
    **shrine** (heal between fights, more second winds), **fire watchtower** (fight 15% harder at home, rings the bell on raiders,
    and puts out fires fast).
* **Culture weapons:** about half the time a fighter comes back with its kingdom's own weapons: longswords, axes, warhammers and
  shields, or katanas, spears, glaives and bows.
* **Fire:** raiders who sack a palisade torch the newest building, and explosions or fire magic near a village can set it alight.
  Villagers form a bucket chain (rain helps); if they lose, it burns down to smoking ruins and is rebuilt later, with scaffolding and
  a builder hammering away. The castle itself never burns. Fire is **Off**, **Light** (the default) or **Harsh** in the settings.

![The castles at each level, European on top and Japanese below](docs/v61-castles.png)

## New in v6.0 (part 1: the fighting)

* **Duels, not pile-ons:** in team fights each fighter picks an enemy nobody on their team is already fighting, so a 2 v 2 becomes
  two one-on-one duels. They only double up to save a teammate who's about to go down, or now and then for drama.
* **Back and forth:** three hits in a row can leave the attacker **winded** (slow to wind up) while the other fighter **fights back**
  with a burst of strength. Anyone nearly beaten may find a **second wind** (once a life). Heavy blows shove harder, being pinned
  against the screen edge hurts more, and locked blades last longer and sway back and forth. A win from below 30% health is a **comeback!**
* **Injuries:** a hard blow can hurt a leg (a limp, slower walking, no rolls or leaps) or an arm (slower swings, weaker blows, or a dropped
  shield). Bandages show where. They heal in about a minute, or on respawn.
* **Breaking things for real:** weapons now wear down when they block and show cracks; shields wear about three and a half times faster.
  Expect a shield to shatter about once a minute and a weapon to snap every couple of minutes in a busy team fight, with a short freeze,
  flying pieces and a screen shake.
* **Smarter:** fighters go after weapons that beat what their enemy holds, long weapons keep enemies at the tip, quick blades slip inside
  a long weapon's reach, and heavy weapons wait for an opening and then step in.
* **Fewer critters:** birds and cats come about half as often, at most two at once, and leave sooner. Tick "Lots of critters" to get the old amount.
* New settings: **Lots of critters**, **Injuries**, **Team fights pair off into one-on-one duels**.

## New in v5.2

* **Weapon counters you can see:** heavy weapons (axes, hammers, maces, flails, longswords) beat quick blades, long weapons
  (spears, halberds, glaives, tridents, staffs, whips) beat heavy ones, and quick blades beat long weapons. A hit with the edge pops up
  "counter!", the announcer says why the first time, weapon names over the fighters are coloured by kind with a ^ when they have the edge,
  and a new **Weapons** tab lays it all out. Long weapons are also the answer to riders.
* **Breaking things:** heavy weapons crack shields until they shatter, and a heavy blow can snap a light blade or staff.
* **Kingdoms:** the team that's ahead builds faster. After a castle and six cottages come five landmarks, each with a perk:
  blacksmith (+6% damage), chapel (heal between fights), training yard (+25% XP), watchtower (+15% damage defending the fort)
  and great hall (8% less damage taken). The king's village in 1 vs 1 gets them too. Raiders burn the newest one first.
* **Fighting:** fighters bounce in and out of range instead of standing still, run in to land a finishing blow on someone who's down,
  and each kind of weapon has its own three-hit combo (slash, slash, thrust; chop, hook, whirlwind; jab, jab, sweep).

## New in v5.1

* **Proper sword fights:** blades that meet lock together, and the stronger fighter wins the shove, lands a pommel strike or a headbutt,
  or twists the weapon right out of the other's hand. A clean parry can disarm too. Disarmed fighters fight with their fists while they
  scramble to get it back, and anyone else can grab it first. Big heavy blows knock people flat, and they have to get back up.
* **Fewer ranged weapons:** about one fighter in five carries a ranged weapon now (fewer still when the other side already has one),
  and fighters would rather pick up a melee weapon. Daggers, shadow daggers and the drum SMG are toned down.
* **New defaults:** war dogs are off, and every extra event and feature is on. Your saved settings are brought up to this once.

## New in v5

* **New look:** shaded, lit fighters with metal sheen and soft shadows (switch back to the classic flat look any time),
  and an optional backdrop (colosseum, castle walls, trenches, moon base, or one that changes with the action). It stays see-through by default.
* **Enchanted weapons:** frost blade (three hits freeze), vine whip (roots), storm hammer (chain lightning), sun spear (blinding burst),
  shadow daggers (blink behind you) and the meteor staff.
* **Weapons from other eras:** musket, revolver, bolt-action rifle, trench club, stick grenades, drum SMG, flamethrower, bazooka,
  modern rifle, service pistol and baton. Magazines, reloads, bursts, muzzle flash and brass, but no gore.
* **Armour sets:** knight, samurai, viking, rune and starsteel. Wearing a full set gives a bonus, and armour gets scuffed and cracked as it takes hits.
* **Vehicles:** a tank that has to be hit in the hatch or the back, biplanes that drop crates or bombs (the god hand can swat them),
  jeeps, and mech suits that a fighter climbs into.
* **Legends, 20 of them:** heroes (a hoplite, a strongman, a runner, a samurai, a jarl, a musketeer, a gunslinger) drop in to help or spar.
  Villains (a pirate captain and crew, a mummy king, a highwayman), mythic beasts (cyclops, hydra, minotaur, gorgon) and
  supervillains come to fight, sometimes with a hero or superhero turning up to help. Every one has its own moves, and they're all our own characters.
* **Smarter fighters:** badly hurt fighters sometimes run off to catch their breath (and can get caught), they bait each other,
  the best chain three-hit combos, and skill stars show who's good. Fewer backward rolls, more ducks, vaults and sidesteps.
  They climb your windows now, including big ones.
* **Bloodlines:** a retiring fighter's heir is the child of two fighters ("Brann, son of Rex and Tilly"), inheriting a blend of strength,
  toughness, speed, reach and reflexes, plus gifts and flaws. You can play matchmaker, and each family's crest gets grander over the generations.
* **Crazy extras:** the desktop kraken (tentacles that grab and fling), time rifts (everyone re-armed from two eras at once),
  boss wars (two bosses, each fighting for a team), an instant replay of the best knockout, screen shake, and fighters who ride along,
  wobble or get flung off when you drag the window they're standing on.
* **Horses charge** at a gallop. **Animals** come less often but look and act better (cats stalk birds).
* **Events tab:** every event has its own setting, shown as roughly how often it happens ("about 2 an hour"), when it's next due,
  how many times you've seen it, and a **Now** button.

## Run it

1. Unzip `StickmanBattles-v5.2-win-x64.zip` anywhere and double-click `StickmanBattles.exe`.
   Nothing to install. If Windows SmartScreen warns about an unknown publisher, click
   **More info → Run anyway** (the exe isn't code-signed).
2. The settings window opens the first time. After that, **click the stickman icon in the system tray**
   (you may need the `^` arrow) or press **Ctrl+Alt+S** to open it. Right-click the tray icon for a quick menu.

Everything is saved when you close it: settings, names, levels, gear, what each fighter has learned,
records, kings and bets live in `%AppData%\StickmanBattles\`.

### Hotkeys

| Keys | What it does |
|---|---|
| Ctrl+Alt+S | Settings, fighters, betting and kings window |
| Ctrl+Alt+M | Mute or unmute |
| Ctrl+Alt+I | Interact mode on/off (grab, throw, cheer) |
| Ctrl+Alt+G | Change the god hand: grab, smite, heal, food |
| Ctrl+Alt+L | Leaderboard on/off |
| Ctrl+Alt+P | Pause |
| Ctrl+Alt+H | Hide / show |
| Ctrl+Alt+Q | Quit |

## The settings window

* **Game:** mode (1 vs 1 king of the hill, teams from 2 vs 2 up to 5 vs 5, free for all with up to 10), team size, number of fighters, game speed, learning,
  level bonuses, fall damage, sudden death, arena (strip above the taskbar, bottom half, whole screen),
  strip height, fighter size, terrain (flat, random ledges, the tops of your windows, or both), how often bosses
  and tournaments happen, slow-motion and ragdoll knockouts, war dogs, birds, rabbits and cats, personalities and
  speech bubbles, and team forts with raids. Buttons to start a raid, summon a boss, start or end a tournament, drop a
  weapon crate, add a fighter, roll new ledges, and pause.
* **Display:** the look (v5 shaded or classic flat, backdrop, screen shake, skill stars, instant replay, compatibility renderer), your hemisphere for the seasons, weather (follow the seasons, always clear, rain, thunderstorms, snow, or none), night on your PC's
  clock, seasonal touches, names and health bars, damage numbers, the leaderboard (on or off, which corner, with or without
  kings), frame rate, and whether they react to your mouse and typing.
* **Events:** every event on its own: off, rare, now and then, or often, each shown in times per hour, with when it's next due,
  how often you've seen it, and a button to start it now.
* **Sound:** on/off and volume. Sound starts quiet (20%) and Ctrl+Alt+M mutes it any time.
* **Fighters:** every fighter's record and personality. Rename them, change their personality, **award any hat, armour or cape**, let them dress
  themselves in the best gear they've unlocked, cheer them on, give them a war dog, or wipe what one has learned.
* **Family:** each fighter's crest, parents, inherited strengths, gifts and flaws, the whole family tree, and the Matchmaker
  to choose who the next heir will be with.
* **Legends:** the Hall of Legends: every legend, how often they've turned up, who beat them, and a button to summon any of them.
* **Betting:** you start with 100 points. When a fight starts, bet on who scores the next knockout; the odds
  come from records, levels and current health. You get a point for every knockout you watch, and if you go
  broke a kind stranger tops you up.
* **Kings:** the current king, a hall of fame of the longest reigns, every reign with how many challengers it
  survived and who ended it, and all-time records.

## What's in the fight

* **Weapons:** dagger, sword, longsword, katana, rapier, scimitar, mace, axe, warhammer, whip (very long reach,
  flimsy), flail (hard to parry, cuts through blocks), nunchaku (fast, awkward to parry), and polearms: spear,
  halberd (cuts through blocks), glaive, trident and bo staff. Ranged: crossbow, bow, sling, javelins, throwing axes,
  bombs (lobbed, fizz, then explode), fire staff (sets people on fire) and lightning staff (a scorch mark warns you,
  then the bolt falls), healing staff and necromancer's staff (raises a skeleton). Sci-fi set: plasma blade (bats
  laser bolts and arrows straight back when it blocks), twin plasma staff, laser pistol and laser rifle. Ranged and
  close-up weapons are balanced to win about half their fights against each other.
* **Fighting styles:** every fighter has one: duelist, brawler (fists up, kicks, quick combos), fencer (side-on,
  lunges), berserker (weapon high, huge swings), guardian (low guard, blocks and shoves) or acrobat (bouncy, leaps).
  Each has its own stance and swings: overhead chops, flat cuts, rising cuts, lunges and a whirlwind. Blows land
  with a tiny freeze and a shockwave, and swords leave a swoosh.
* **Shields:** buckler (best for parrying), round, kite and tower.
* **Moves:** attack, quick jab, heavy charged blow, leap attack, plunge (leap down from a ledge), kick and shield
  bash (break a guard), block and parry, a quick backstep, and (rarely) a full roll that slips past anything.
* **Stamina:** attacks, rolls and soaking blows on a block all tire a fighter (the thin yellow bar). A tired
  fighter swings slower and walks slower, and a guard with no stamina left caves in.
* **Terrain:** fighters jump up onto ledges and window tops, drop down, get knocked off edges, and take fall damage
  from big drops. Higher ground gives melee fighters a small damage bonus.
* **Gear:** fighters earn XP and level up, unlocking a headband, cap, helmets, leather, chainmail and plate
  armour, capes and a royal cape. Some items can only be awarded: by you, or for winning a tournament (crown)
  or slaying a boss (horned skull). Armour soaks a little damage; heavy armour slows a bit.
* **Events:** bosses (a brute, a giant whose blows shake the ground, a dragon that circles and breathes fire, a
  robot that zaps from its eye), 8-fighter tournament brackets, treasure chests on parachutes, siege weapons in
  raids, bombs that blast holes in ledges, sudden death, slow-motion ragdoll knockouts, rivalries and revenge, and
  a commentator box calling the action.
* **Alien invasions:** a flying saucer drops off a crew and everyone teams up against it. Eight kinds: grey
  zappers with ray guns, gloopers that lob slime, squidlings with long tentacles, star brutes with energy blades,
  skitterbugs that leap and snap, sky raptors, packs of tiny zip mites, and (now and then) a towering cyclotitan.
* **Robots, drones and horses:** some fighters are robots (or make one a robot yourself). Sci-fi fighters may bring
  a little drone that hovers by them and takes pot shots. Some fighters ride in on horses: faster, harder hitting
  at a gallop, and two riders with polearms joust. A hard hit unhorses them, and anyone nearby can hop on.
* **Dynasties:** after a long career a fighter retires and its heir (Rex II, Rex III...) takes over with the family's
  gear, grudges and know-how. The fighters tab shows the family history.
* **Tiny kingdoms:** once a team's fort is a castle it builds cottages behind it, up to a little village with
  smoking chimneys and a villager; raiders burn one if they flatten the fort. In 1 vs 1 the king's village grows with
  every challenger the king sees off.
* **Taskbar events:** now and then everyone calls a truce and charges the Start button. Plug in your laptop's
  charger and they all perk up; when the battery is nearly flat they get sleepy.
* **Daily challenge:** a new one each day ("3 knockouts with a katana", "12 parries"...), shown under the
  leaderboard. When any fighter completes it you get 50 points.
* **Animals:** war dogs that guard their owner, bite, trip people up and interrupt their swings (and run home if
  hurt). Flocks of birds, rabbits and cats wander through, sit on ledges, and move somewhere quieter when the
  fighting or your mouse gets close.
* **Personalities:** every fighter is brave, reckless, cowardly, a show-off, cautious, vengeful, cheerful or grumpy.
  It changes how they fight a little and what they say in their speech bubbles: taunts, celebrations, cries for
  help and grudges ("You again!"). Vengeful fighters pick up rivals faster.
* **Forts and raids (teams):** each team has a fort at its end of the screen that grows from a palisade to a stone
  wall, a tower and a castle as the team wins. Every minute or so one side raids the other's fort; if they knock it
  down it loses a level. In 1 vs 1 the king's banner flies at the edge of the screen.
* **Weather and time:** the weather follows the real season (snow in winter, more rain in spring and autumn,
  summer thunderstorms) and night falls on your PC's clock, with stars, a moon, and lanterns on every fighter.
  Snow settles on the ground and ledges, autumn leaves drift by, flowers grow in spring and fireflies come out on
  summer nights. Rain puts fires out faster; snow slows everyone a little.
* **Reactions:** a fast mouse makes nearby fighters flinch out of the way. A burst of typing fires them up.
  (Key presses are only counted, never recorded.)

### Interact mode

Normally your mouse goes straight through the fighters. Turn on interact mode (Ctrl+Alt+I) and:

* **Drag a fighter** to pick it up by the head, then let go to throw it. A hard throw hurts when it lands.
* **Right-click a fighter** to cheer it on (hits harder and moves faster for 8 seconds).
* **Click empty space** to drop a weapon crate.
* **Ctrl+Alt+G** (or the tray menu) changes what a click does: **Smite** calls down lightning, **Heal** mends the
  fighter you click, **Food** drops a drumstick that hurt fighters go and eat.

While interact mode is on, the arena catches your clicks, so turn it off again to use the desktop under it.

## How they get smarter

* **Learning:** each fighter has a small "brain" (a contextual bandit, see `Brain.cs`) that scores its options in
  each close-range situation by how well they worked before, with one table for general experience and one per
  weapon matchup. Learning starts from built-in instincts and can only shift them so far, so they stay aggressive.
  In a headless test a learner goes from 50% to about 60% wins against an identical fighter that can't learn.
* **Reading opponents:** they remember each opponent's habits (how often they attack, block, dodge or back off)
  and counter them: kick and bash a turtle, parry a swinger, chase a runner. This is saved too.
* **Feints:** against fighters who block or dodge a lot, they fake an attack and punish the flinch.
* **Archers keep their distance:** ranged fighters back away from anyone close, climb onto ledges to get away,
  and look for high ground to shoot from. Rolls are rare; they mostly backstep, block and parry.
* **Better weapons:** a knocked-out fighter sometimes drops its weapon, and fighters will go and grab a weapon
  that has done well for them (or for everyone) in the past.
* **Team play (2 vs 2):** they gang up on one enemy, go after whoever is beating up a hurt teammate, and jump over
  an enemy their teammate is already fighting to hit it from behind (blows from behind can't be blocked).
* **Skill** grows with every fight (up to about 60): faster reactions, sharper parries, more combos and feints.

## Project layout

```
src/StickmanBattles.Core      game rules, AI and drawing (no Windows dependencies)
  Armory.cs, Gear.cs          weapons, shields, hats and armour. Add a line to add one
  Game*.cs                    simulation: movement and terrain, combat, events, betting, animals, tactics
  Brain.cs                    learning
  Painter.cs                  procedural stickman animation, weapons, gear, animals, leaderboard
src/StickmanBattles.Desktop   Windows overlay, tray icon, hotkeys, settings window, sound, window terrain
tools/StickmanBattles.Sim     headless test bench (balance, learning, soak tests, SVG frame renders)
```

### Build from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run `build.cmd`
(or `dotnet publish src/StickmanBattles.Desktop -c Release -o publish`). The exe ends up in `publish\`.

Test bench (works on any OS):

```
dotnet run --project tools/StickmanBattles.Sim -c Release -- matrix 40          # weapon vs weapon win rates
dotnet run --project tools/StickmanBattles.Sim -c Release -- stats 800          # king of the hill run
dotnet run --project tools/StickmanBattles.Sim -c Release -- learn 3000         # learner vs non-learner
dotnet run --project tools/StickmanBattles.Sim -c Release -- soak 60 Teams      # an hour with everything switched on
```
