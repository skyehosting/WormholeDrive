# WormholeDrive for Space Engineers 2

New blocks that open wormholes:

| | Size | Reach | Built from |
|---|---|---|---|
| **Wormhole Generator - Performance** | 1.5 x 1.5 x 2.5 m | 500 km, wormholes up to 100 m wide | 20 parts |
| **Wormhole Generator - Industrial** | 5 x 2.5 x 5 m | 1,250 km, wormholes up to 250 m wide | 62 parts |
| **Wormhole Generator - Military** | 5 x 7.5 x 7.5 m | 2,000 km, wormholes up to 600 m wide | 164 parts |
| **Wormhole Generator - Prototech Performance** | 1.5 x 1 x 2.5 m | 750 km, wormholes up to 150 m wide | 94 parts |
| **Wormhole Generator - Prototech Industrial** | 2.5 x 2.5 x 5 m | 1,875 km, wormholes up to 375 m wide | 312 parts |
| **Wormhole Generator - Prototech Military** | 5 x 5 x 10 m | 3,000 km, wormholes up to 900 m wide | 597 parts |
| **Wormhole Station Generator** (Cage or Vessel, the same with two looks) | Cage 5 x 5 x 5 m, Vessel 5 x 7.5 x 5 m | any distance, station to station | 166 parts |

Most parts need a fabricator. The [wiki](https://skyehosting.github.io/WormholeDrive/wiki.html#parts) lists them all.

The older Wormhole Generators, large, small and for stations, have left the G menu. What is built and blueprints that have one keep working.

- **On a ship** it tears a wormhole open 100 m ahead of the ship, sized to fit the ship. Fly through it, and the ship and
  everyone aboard ride a tunnel to a point up to 3,000 km away, in 20 to 48 seconds for each 1,000 km. Which it is goes by the generator.
- **On a station** a station generator holds a gate open to another station's generator, in whatever sector or outside them all, for as long as both stations
  can pay for it.
- It replaces the game's station-to-station fast travel, which it turns off. While the server's own gates between NPC stations stand
  (`StationGateNetwork`), only between stations that have such a gate: to the others fast travel goes on as ever.

Built for game version **4.1.1.97**. It works in single player, when hosting, and on servers running SE2 Online.

## Install

Everyone who plays on a world with wormhole generators needs this plugin, at the same version: the host, every player who
joins, and a dedicated server. Update the server first, then every player.

1. Close the game.
2. Copy the whole `WormholeDrive` folder somewhere, for example to `C:\SE2Plugins\WormholeDrive\`. Keep its contents
   together: the DLL finds `WormholeContent` (the blocks) and `Sounds` next to it.
3. **SE2PL:** take out any WormholeDrive that is in your list already. The catalog's *Immersive Wormholes* is the same mod, and with two of them the
   game doesn't start. Then use *Add Plugin* and pick `C:\SE2Plugins\WormholeDrive\WormholeDrive.dll`. Keep SE2 Online on as well.
   **Without a loader:** add it to the game's `-plugins:` launch option, after any plugins you already have, separated by
   `;`. The game only reads the **first** `-plugins:` option, so put everything in one:
   `-plugins:C:\SE2Plugins\WormholeDrive\WormholeDrive.dll;C:\SE2Online\Y51_SE2Online.dll`
   (SE2 Online last: its own updater only recognises the option when it ends with its DLL.)
4. Start the game. Search the G menu for `wormhole`, or for a class: `performance`, `industrial`, `military`, `prototech`. Under Movement > Gravity one tile has the three
   classes, one their Prototech generators and one the two station generators. All are unlocked from the start in survival.

To check it loaded, open `%APPDATA%\SpaceEngineers2\WormholeDrive\WormholeDrive_*.log` (the newest file). It names
each part as ON or OFF. If it says `There are no wormholes in this game`, it also says what to do; your generators are kept meanwhile.

**If the game doesn't start,** there may be no such log. Look at the game's own then: `%APPDATA%\SpaceEngineers2\Temp\Logs`, the newest `SpaceEngineers2_*.log`.
`Plugin NOT loaded` means that WormholeDrive is in the list twice, or its path is wrong. `0Harmony` means that another plugin brought an older version of
that file, which all plugins share: put WormholeDrive at the top of the list, and update both.

**Remove it** by taking it out of the loader's list, or out of the launch option. A world with a wormhole generator in it doesn't open without the plugin,
whatever version saved it. Put the plugin back, and it does.

### Updating

Close the game (or stop the server) and replace the whole `WormholeDrive` folder: the server first, then every player.

**Worlds keep their generators through updates.** When an update gives a generator a new look, those you have built show it. Should an update put a new
block in the place of an old one, your worlds, ships and blueprints change over as they are loaded: same place, same way round, with the settings, the
paint and the owner they had. The log says how many. So far no block has been replaced.

### Updating from 0.8.32, or anything before 0.13.0

- **Your worlds open,** and since 0.14.0 they can go back to 0.8.32 as well (see below). A copy of the world's folder and of your `config.json` is still the
  surest way back.
- **Everybody updates together**, the server first. There are eight new blocks, and a game that doesn't know them gets an error where one stands.
- **What is built stays.** The older generators keep their place, their settings and their price. The large one goes by the Military's numbers now
  and the small one by the Performance's: they take longer for the same way (2,000 km: 96 s instead of 20), and charge and cool by the new numbers too.
- **What you had set stays.** Settings that have a new name or place take their value along; the log says what went where, and the file as it
  was is `config.json.old` (with the date in its name if there was one already). A travel time of your own is held by `TravelTime`. Set that to `1` for
  the generators' own speeds.

### Going back to 0.8.32

- **It opens a world that 0.14.0 has saved,** and blueprints too. The three generators it has stand as they stood, with every setting it knows, and a station
  gate that was open opens again. Put the old `WormholeDrive` folder back, and the `config.json` as it was. If you no longer have it, set `StationMaxKm`
  in the new one to 4000: 0.8.32 reads 0, any distance, as 1 km. Your list of places is gone once 0.8.32 has saved the world.
- **The newer generators don't exist there.** 0.8.32 leaves them out, with the ice in them, and loads the rest. A ship or station that was held together only
  by one of them comes apart. As long as 0.8.32 hasn't saved the world, 0.14.0 still has them all; once it has, they are gone for good.
- **A world last saved by 0.13.0 to 0.13.13** doesn't open in 0.8.32, and neither does a blueprint from there. Open it with 0.14.0 and save it once, then it does.

### Updating from 0.13

- **Each generator has a storage for ice of its own** since 0.14.0, but for the three oldest. Those that stand get theirs, empty, as the world is loaded; so
  do blueprints. Nothing else about them changes, and there is no new setting.
- **Update the server first, then the players.** Until everybody has 0.14.0 they can still build and paste these generators for each other: each side gets
  them as it knows them. But a game before 0.14.0 doesn't know the storage, and may not open the inventory of a ship or station with one.
- **Going back to 0.13.13** works: it opens the world with all its generators as they stand. The ice inside them is gone, and a failsafe that was switched off
  or a width of its own is as in a new generator there.
- **Going back to 0.8.32** works since 0.14.0, without the newer generators ([see above](#going-back-to-0832)).

### Updating from 0.13.11 or before

- **The blocks have new names:** a Wormhole Drive (up to 0.8.32 a Wormhole Jump Drive) is a Wormhole Generator now. It is the same block. What is built, blueprints and settings stay as
  they are, and a block that was given a name of its own keeps it. The G menu still finds them by `drive` and `jump`.
- **The mod and its settings keep their names:** the folder, the files and settings such as `OneDrivePerShip` are what they were.
- **Block costs of a server's config** hold in every world of a game run. Before, from the second world with other mods on, the blocks cost what they
  were made with.

### Dedicated server (SE2 Online)

SE2 Online's dedicated runner loads exactly one plugin (its own), so WormholeDrive goes in through a .NET startup hook.

1. Stop the server. Copy the whole `WormholeDrive` folder into the server's folder (a subfolder, so a server update leaves it alone). On
   Linux, upper and lower case matter: don't rename anything inside.
2. Start the runner with `DOTNET_STARTUP_HOOKS` set to the **full path** of `WormholeDrive.dll` (no spaces in it):
   - Linux, by hand: `DOTNET_STARTUP_HOOKS=/opt/y51-se2online/WormholeDrive/WormholeDrive.dll ./start.sh`
   - Linux, systemd, under `[Service]`: `Environment=DOTNET_STARTUP_HOOKS=/opt/y51-se2online/WormholeDrive/WormholeDrive.dll`
   - Game panels (Pterodactyl and similar), in front of the startup command:
     `env DOTNET_STARTUP_HOOKS=/home/container/WormholeDrive/WormholeDrive.dll ./Y51_SE2Online.DedicatedServer start`
   - Windows needs a different way: the [steps are on GitHub](https://github.com/skyehosting/WormholeDrive#windows-dedicated-servers).
3. Start it. The log says `[WormholeDrive] ... loaded from ...` and `Wormholes running in this world.` A wrong path stops the server at once
   with "Startup hook assembly ... failed to load".

Nothing has to be switched on for the block: it is our own block with its own id, so no list or setting of the game's (or of
Keen's unfinished jump drive) applies to it. The server's rules, `config.json`, are in the server's `profile/WormholeDrive`.

Every player needs the plugin as well. Without it their game doesn't know the block and can't load the world.

## Using it

Open the block's control panel (K):

| On a ship | On a station |
|---|---|
| **Jump distance**: how far the wormhole reaches | **Size**: how wide the gate is |
| **Stays open**: for how many seconds, 5 to 120 | |
| **Wormhole size**: how many times as wide as the ship, 2.5 to 5, as far as the generator can | |
| **Close after one ship**: it starts to close as soon as a ship is through | |
| **Cool with** / **Backup coolant**: ice or hydrogen, and whether the other takes over | (the same, on servers that have station generators cooled) |
| **Open wormhole**: opens it 100 m ahead | **Link to station**: other station generators you share, with the distance |
| | **Open wormhole** / **Close wormhole**: holds the gate open, or closes it |
| | **Right / left**, **Up / down**, **Ahead / behind** (100 m each way from the generator) and **Turned**: where the gate stands. While you move them an outline shows the ring, the room it takes and the way in. **Show where it opens** shows it again |
| **Known Signatures**: the field says where the wormhole leads, a click on it opens the list. **Blind**, at the top, goes straight ahead as far as the slider says | **Known Signatures**: the places you know, to read |
| **Open backwards**: opens it with its back to you, the way into the dark passage | |
| **Lights flicker**: ship lights near it flicker as it tears open | |
| **Shut down tunnel**: everybody inside comes out where they are | (the same) |

**Overheat sound** picks what a generator sounds when it overheats: seven alarms of ours and six from the game's sound block. **Play it**
lets you hear it.

The buttons also go on the cockpit hotbar, with **Open blind**, **Back to where I came from**, **Next favourite** and **Previous favourite**. The panel shows the generator's charge, what the jump costs and why it can't
open, if it can't.

**The details beside the panel** say what the jump, as you have set it, needs and what there is: power in the generator and the batteries, the
ice or hydrogen it takes to cool the core all the way down again, and the backup. **Orange** means only just enough, or only with the
backup; **red** means not enough, and how much is missing. They change as you change a setting, and are looked at again every second while
you have the panel open (`PanelCheckSeconds`), so ice that a gas generator eats meanwhile shows at once. For a gate they say how long its
coolant will last.

**A ship's wormhole** opens 100 m in front of where the pilot looks (further ahead if the ship is moving fast, so it
can't overshoot while it forms). It is 2.5 times as wide as the ship, docked craft included, as seen from the front, or up to
5 times if you set **Wormhole size**. No generator opens wider than its own limit: a large ship then gets that, down to 1.5 times its width
("a tight fit": keep to the middle; it costs the power of one 2.5 times as wide), and one that is wider still is refused. It
opens slowly, over 10 s: space warps and gathers for about 4 s, rips with a horn blast, then the ring is torn open point by
point, unevenly and in jerks, with lightning lashing off it. Ships can fly in as soon as it has torn open; where its edge touches the
hull, that part is blasted. It stays open for as long as you set (20 s at first), then gives way over 10 s, unevenly, and pinches shut with a flash; space where it was wobbles for a few seconds more. Ships that still fit can race through
while it closes.

**The exit opens later, by itself.** Nothing is to be seen at the far end until the first ship in the tunnel is 12 seconds from it: then it
tears open, has formed and stands steady as the ship comes out, and stays open until the last one has. Where a trip is too short for that
it begins as the ship goes in, and that first ship stays in the tunnel until its exit is ready: no trip takes it less than about 12 s. If
nobody goes in, it never opens. (`ExitOpensLate`)

- Fly in. The ship is taken in once its stern is through, so others see it sink into the wormhole from nose to tail. Everyone
  aboard goes with it: seated, standing, in mid-jump, floating in a corridor, flying alongside with dampeners locked to the
  ship; docked craft too, and a rover parked loose in the hangar. (Not loose items on
  the floor, or the backpack of somebody who dies inside: put them into a container first.)
- **You can let go of the controls, get up and walk about.** The tunnel is round you, not round your seat. The ship is held
  where it is in the tunnel, whatever the throttle does. Whoever stands aboard comes out exactly where they stood on the
  deck, to the centimetre, however the exit faces; whoever walks keeps their walk.
- Keeping the throttle open all the way through is fine. **To leave early**, let go of it and then hold it for a second and a
  half: you come out where you had got to. In the last 3 seconds it does nothing. A notification counts the distance down.
- **The wormhole flies the ship.** As a ship goes in, every gyro on it, its subgrids and anything docked is noted and
  switched off; switching one on again inside doesn't last. Instead the tunnel carries the ship along at `CruiseSpeed`, straight
  and steady; the tunnel sways round it instead. Coming out (at the exit, early, or rescued after a restart) puts each gyro back
  exactly as it was.
- **Your nose leads, your way up stays yours.** However askew you fly in, the tunnel turns the ship until you look the way it
  goes, with all that is docked to it. What counts is the seat it is flown from, on whichever of the docked ships that is. The tunnel
  does the turning, not the gyros, so weight makes no difference. It takes 8 seconds, longer for a long way round. (If the lot would be
  too wide for the openings like that, or the trip is too short for it, its nearest side is brought to face ahead instead.) It never
  rolls a ship: fly in upside down or on your side, and you fly on and come out just so.
- **To see the ships turn in there,** set `TunnelFlight` to true on the server: all ships really turn and lean through the bends. They
  all fly one and the same tunnel, each at its own place in it. So whoever follows you makes your turns a moment later, by as much
  as they are behind, and you see those ahead go round the bend before you. A crew that flies upside down feels the same bend the
  other way round. `ShipsSway` only sways the ships a little. Walking aboard and flying round a ship is harder with either.
- **Ships share the tunnel.** Whoever goes in through the same opening flies in the same tunnel. With nobody in it there is none: the
  first ship in begins one, somewhere else on its way each time, and only the games of those inside draw it. A newcomer comes up out of the
  mist behind and settles in its place in the line, far enough back for its size and shape that no two ever touch. They leave one
  at a time, the first in first out, running on ahead into the mist. Nobody stops for it: whoever waits for their turn flies on
  with the others. A wormhole stays open for a ship on its way through it, and its exit
  until the last is out.
- **Dampeners wait too.** They are off from going in until 5 s after coming out, then back as they were, so the ship isn't
  braked the moment it is out. Touch the throttle and you have it back at once.
- You come out **as fast as you went in** (never under 50 m/s, so you clear the exit).
- **Your camera stays yours.** Its angle and distance are kept as you go in and come out, in first and third person.
- **Never go in from behind.** The back of a ship's wormhole, entrance or exit, burns orange, and it lets you in. That tunnel is
  dark, thick with cloud, and lightning never rests in it: for as long as the way through the front takes, bolts and blasts
  tear at the ship, and it costs between a tenth and six tenths of the ship (`DarkDamageLeast`, `DarkDamageMost`). More and stronger ones for a bigger ship; on one longer than 25 m they
  keep away from the people aboard. You can steer out early as in any tunnel (`DarkSteering`), but not where you aim: it
  throws you out somewhere near. Else it ends somewhere at random within 10,000 km, clear of every
  planet, the wreckage drifting out with you. Station gates have such a back too, on the side away from their station.
  While your ship is on course for one, a flickering **DANGER!** stands at the top of your screen, early enough to turn round (`BackWarning` in effects.json).
- Any number of ships can go through the same wormhole while it is open. The exit can't be entered.

A wormhole can't be opened inside a planet's gravity, or if a planet or its gravity lies anywhere along the way. On the way to a place from the list the wormhole leads round planets by itself.

**A station gate** opens in front of each of the two generators, past the edge of each station. Ships go in from their own
station's side and come out on the far side of the other gate, so arrivals never meet ships going in. A gate takes power
from both stations for as long as it is open, closes when the two together run dry, and opens again by itself when the world is
loaded.

## Power and balance

A generator has a store of its own, 0.8 to 42 MWh by its class, that it fills from the grid at 12 to 36 MW (a station generator 12 MWh and 80 MW). Opening
takes the whole cost at once (a full generator has enough for its widest wormhole over its longest jump, open for 20 s), first from the generator and then, if that isn't enough, from the ship's batteries. Everything that makes
power on the ship charges the generator, reactors, engines and solar panels as well as batteries.

"The ship" is all that hangs together: docked craft, and what rotors, pistons and hinges carry. Out of their batteries, tanks and
containers a generator takes only what belongs to its owner, to their faction or to nobody. A stranger who docks loses nothing.

**In creative** a generator uses up neither power nor coolant, and never overheats; no more does one that belongs to an NPC. That is the
game's own rule for batteries and tanks. A world that is switched to survival goes on by the rules above from that moment, with full generators.
**A blueprint, a paste or a projection** built in survival has an empty, cold generator, as it has empty batteries. Its settings come along.

What a wormhole costs goes by three things: **how far** it reaches, **how wide** it has to be for the ship, and **how long** it stands
open. What the ship weighs doesn't count: the generator opens a way, it doesn't move the ship. The generator's panel adds it all up before you open.

For scale: the game's 2.5 m battery holds 4 MWh and gives 9.6 MW, its 2.5 m reactor makes 20 MW, its 7.5 m reactor
160 MW, and its hydrogen tanks hold 8,000 L (1.5 m), 32,000 L (5 m) and 1,280,000 L (12.5 m).

**A ship's wormhole that stands open for 20 s** (MWh, by distance and wormhole width; a 24 m wide ship needs a 60 m wormhole):

| Distance | 30 m | 60 m | 120 m | 240 m |
|---|---|---|---|---|
| 100 km | 0.23 | 0.40 | 0.69 | 1.20 |
| 500 km | 0.53 | 0.91 | 1.56 | 2.69 |
| 1,000 km | 0.98 | 1.67 | 2.86 | 4.91 |
| 2,000 km | 2.00 | 3.40 | 5.81 | 9.94 |

**Each further minute it stands open** adds (MWh):

| Distance | 30 m | 60 m | 120 m | 240 m |
|---|---|---|---|---|
| 500 km | 0.17 | 0.33 | 0.67 | 1.33 |
| 1,000 km | 0.25 | 0.50 | 1.00 | 2.00 |
| 2,000 km | 0.42 | 0.83 | 1.67 | 3.33 |

The power to hold it open is put by as it opens, so it never falls shut on a ship for want of power. Closed sooner, by hand or behind
the first ship, what wasn't used goes back into the generator.

That is what a Military pays (3,000 km is for its Prototech alone). A Performance pays 40% of it, an Industrial 80%, and each Prototech a tenth less than the generator of its class.

A generator fills up like a battery set to charge: at a steady rate, from what the ship's other systems leave over. Full from empty takes a
Performance 4 minutes, an Industrial 16 and a Military 55, with all the power they can take (12, 20 and 24 MW); a jump only needs what it costs, so a
Military is ready for 2,000 km with a ship 40 m wide after 13. The Prototechs take in half as much power again. Big ships on long jumps need batteries as well as the generator.

**Heat.** A generator's core heats up with the power that goes through it: at once as the wormhole tears open (150° and 500° for each 1,000 km),
and then on and on for as long as it is held open (3° a second at 1,000 km, 5° at 2,000 km). Coolant takes it away again, 8 to 21° a
second as the generator's class goes, from the first moment until the core is cold, and only then can the next wormhole be opened. So coolant isn't paid at once: it
runs while the generator works, and keeps it from going critical. What a whole jump comes to, held open for 20 s, by distance and width:

| Distance | 30 m | 60 m | 120 m | 240 m |
|---|---|---|---|---|
| 500 km | 7,800 L / 2,180 | 11,000 L / 3,080 | 15,600 L / 4,360 | 22,000 L / 6,160 |
| 1,000 km | 12,600 L / 3,510 | 17,800 L / 4,970 | 25,100 L / 7,030 | 35,500 L / 9,940 |
| 2,000 km | 22,100 L / 6,190 | 31,200 L / 8,750 | 44,200 L / 12,370 | 62,500 L / 17,500 |

(litres of hydrogen / ice: either one does it alone. Each further minute open adds about a quarter. A Performance and its Prototech take a
tenth more. The longest jump of a Performance, 500 km for a ship 10 m wide, takes one small tank.)

- **Ice** from any container that is joined to the generator: one that touches it, or that conveyors lead to, either from one of its ports or from
  a container or junction that touches it. A tube has to meet a port of its own size exactly: one that only lies against the generator brings nothing.
  Conveyors lead on through connectors, rotors, pistons and hinges, and through sorters that let ice pass towards the generator. It needs no
  tank and no gas generator, and is worth a little less than the hydrogen made from it. What such a generator at work has in itself is its own.
- **Its own storage** for ice, which every generator has but the three oldest: while it cools with ice it pulls as much out of those containers as its heat
  takes, as far as it fits in, and melts it there. What an open wormhole goes on heating until it closes counts too, and ten minutes of an open gate. So it
  goes on after the ship has undocked, or with its pipe cut, and what it doesn't need stays in the containers for others. It holds 3,500 kg
  (Performance), 9,000 (Industrial), 20,000 (Military), 5,000, 15,000 and 35,000 (their Prototechs), 16,800 (Cage and Vessel); that is no setting. Nothing
  goes in while the generator is cold, in creative, or as long as there is hydrogen and that comes first; nor while it is switched off, unless
  `SwitchedOffCools` is false. Players can put ice in and take it out by hand, other machines can't. A generator that is ground down takes the ice in it along, as the game's gas generators and reactors do; one that is
  destroyed drops it.
- **Hydrogen** from the tanks of the ship, docked craft and moving parts included, whether pipes lead there or not. Tanks on stockpile
  are left alone.

**Cool with** and **Backup coolant** in the panel say which is used, and whether the other one takes over or nothing does. A new generator
picks for itself: ice if there is any in it or in a container joined to it, else hydrogen if there is any aboard. Where a server allows only one
of them (`Cooling`), that is used and the two choices aren't shown.

**Not enough coolant aboard?** The generator says so instead of opening, and by how much. Told to open again within 15 seconds it goes ahead.

Without either the core runs away: an alarm sounds from the generator, and after 60 s at the least it blows up, half as strong again as the game's largest warhead.
Coolant that arrives in time stops it. A wormhole whose generator goes critical falls shut. Only one generator works on a ship; any other stands by while that one charges, has a
wormhole open or cools. Station generators
need cooling too (see below).

**What it costs to be careless**

- The edge of a wormhole sets off a small warhead's blast where it touches a ship, **while it opens and while it closes**, and a wormhole that shuts on a
  ship half way through **cuts it in two**: one part stays outside, the other goes through the tunnel as a wreck.
- A **warhead** that is armed goes off just after the horizon has taken it in, and one that is counting down travels along until
  its time is up. Either way the wormhole collapses: everybody inside drops out where they had got to, and if the generator is intact it opens again after 6 seconds.
  Whoever drops out flies on where their nose points, also out of the middle of a bend.
- Whoever waits **behind** an opening stays in sight and is safe: those who go through touch nothing there, no ship, no station, no rock and
  nobody.

**Station gates** stand for good and work both ways, and take far more for it: three times the power of a ship's wormhole as long and as wide
to open, and then, for as long as they stand:

| Distance | 25 m gate | 50 m gate | 100 m gate |
|---|---|---|---|
| 500 km | 21 MW | 59 MW | 168 MW |
| 1,000 km | 30 MW | 85 MW | 240 MW |
| 4,000 km | 84 MW | 238 MW | 672 MW |
| 8,000 km | 156 MW | 441 MW | 1,248 MW |
| 14,000 km | 264 MW | 747 MW | 2,112 MW |

With `StationCooling` (on in a new config.json; a server that had gates before 0.8.1 keeps it off until its admin switches it on) a gate
also uses coolant all the time, ice or hydrogen:

| Distance, an hour | 25 m gate | 50 m gate | 100 m gate |
|---|---|---|---|
| 500 km | 1.7 t / 6,100 L | 2.4 t / 8,600 L | 3.4 t / 12,200 L |
| 1,000 km | 2.4 t / 8,700 L | 3.5 t / 12,300 L | 4.9 t / 17,400 L |
| 4,000 km | 6.8 t / 24,400 L | 9.7 t / 34,500 L | 13.7 t / 48,800 L |
| 8,000 km | 12.7 t / 45,300 L | 17.9 t / 64,100 L | 25.4 t / 90,600 L |
| 14,000 km | 21.5 t / 76,700 L | 30.4 t / 108,400 L | 42.9 t / 153,400 L |

Opening it takes some at once as well: 2.9 t of ice for a 25 m gate over 1,000 km, 32.3 t over 14,000 km.

**That is for the whole gate: its two stations share it, half each.** It takes a generator on both, but when one of them runs short of power, is
switched off or has no coolant left, the other takes over whatever it leaves, and gives it back when it can again. The gate goes out only
when the two together can't keep it, or one of the two generators is gone.

**Which stations can be linked:** yours, those of your faction, and any whose owner has shared the generator there with everyone. If that ends,
the gate closes after half a minute.

**Who may use a panel** is asked at every button, not only as it is opened: stop sharing a generator, and a panel somebody still has open does nothing more,
and tells them so. Two who have the same panel open see what the other changes.

A gate with no coolant left at either end sounds its alarm and then **shuts itself down** before its core goes critical, so nobody
comes home to a crater. That is the **failsafe**. Each station generator's panel has a switch for it (*Failsafe shutdown*, on as it comes): with it off the gate stays
open longer, and then the generator explodes. With `GateFailsafe` set to false no generator on the server has one.

**How far:** as far as anybody likes, into any sector or outside them all. (The two sectors furthest apart lie some 14,200 km from each other, a trip of 2 minutes 22 seconds.)
A server sets a limit with `StationMaxKm`, 0 is none. A `config.json` from before 0.13 keeps the 4,000 km it has until the admin changes it. A planet between two stations
is no obstacle, the gate leads round it, but neither station may lie in a planet's gravity. A signature on the HUD is still only noticed up to 4,000 km away.

An admin can let the players' gates off part of it: `GatePowerReduction` and `GateCoolantReduction` (percent). With `GateIdleSaving` a gate
takes 75% less while nobody has been in it for half a minute, and the full amount again the moment someone flies up to it.

**The gates between NPC stations** (`StationGateNetwork`, on in a new `config.json`; one from an older version has it off and keeps it so)
have no generator. They never need power or coolant, whatever these settings say.

## Server rules: config.json

`%APPDATA%\SpaceEngineers2\WormholeDrive\config.json` (on a dedicated server: `profile/WormholeDrive/config.json`) is written with every setting on first start. The game that runs
the world (single player, the host, or the dedicated server) uses its own copy; players who join follow the server.
Edit it while the game runs: it is read again within 5 seconds. Values out of range are pulled back into range. A value that makes no
sense leaves only that setting at its default; a file that can't be read at all (a missing comma) changes nothing. Either way the server's
console and log say `PROBLEM:` with the line and what is wrong, and in your own game it shows on screen.

**Every setting is explained in the file itself**, in a comment above it, and in the [wiki](https://skyehosting.github.io/WormholeDrive/wiki.html#config),
where you can search them. (`"Comments": false` leaves the comments out.)

### Debug

With `"Debug": true` the panel of every generator also has:

- **Charge now**, **Show my list**, **Clear my list**, **Escort ships**, **Block my way** (a copy of your ship waits behind the next opening).
- **Heat the core**, and for ice and hydrogen **Put in ice**, **Fill the tanks**, **Empty them**.
- Switches for the rules: critical explosions, cooling, station cooling, the ring's blasts and cuts, warheads,
  waiting for ships, the dark passage, one generator per ship, and quick trips (every trip in a quarter of its time: `QuickTrips`). A switch takes effect at
  once, for the whole server, and is written into config.json.

## Look and sound on your PC: effects.json

In the same folder. Read again within 3 seconds of saving; numbers out of range are pulled back into it. Explained in the file and in the
[wiki](https://skyehosting.github.io/WormholeDrive/wiki.html#effects) too.

## How it works, and why

- **The ride.** Moving a ship at 100,000 m/s for real would make the game rebuild its physics world about ten times a
  second and turn every standing passenger into a projectile. Instead, the ship, its crew and docked craft are moved
  once into an empty stretch of space, where they ride the tunnel at rest while the server counts their way along the
  route, and once more to the exit. That is how the game's own fast travel moves ships. Nothing ever exceeds the speed
  limit, so speed settings and speed mods are never touched, and nothing generates asteroids along the way.
- **Seamless.** No ship is stopped for a jump: it goes in, through and out at its own speed, and so does whatever is docked to it.
  Five things in the game itself stood in the way of that, and each is put right in the one moment it matters. The mark that tells
  players of a jump lasts one step, and a game that takes in two steps at once misses it: it stays on for a quarter of a second. When
  the weight of joined ships changes just as they jump, the game reckons their common centre from where they will be, for bodies
  that are not there yet, and over 10,000 km the rounding leaves a docked ship metres off: they are weighed where they are. A
  player's game is told of the place of each ship for itself, and if word of one jump came a step after that of the other, it joined
  the two from places 10,000 km apart, which left them metres off as well: now they wait for each other, and jump in one step. The
  physics splits space into regions, and joined ships get their common motion anew in another one; whether that comes in the step of
  the jump, with their bodies still 10,000 km off, or in the next, the game leaves to the order of its jobs, and one more plugin can
  change that. It comes in the next now, whatever the order. And a ship that is put elsewhere kept its old speed for one step, a metre
  too far for one picture: it is put there at rest. Nothing is held or pushed, and no ship is ever undocked and docked again.
- **Saves.** Each trip is written down before it starts. A world saved mid-trip is loaded mid-trip: the ship flies on in its tunnel
  from where it was. If that can't be, it is brought out at its exit. Someone who leaves the server in the tunnel stays aboard, and
  finds themself where the ship has got to when they come back.
- **The colours.** The game opens its eye as wide as it likes and then bends all colours by a curve of its own. The shader undoes
  both, so a wormhole looks the same at any exposure; right at an opening and in the tunnel the exposure is held as it was.
- **The look.** The wormhole is drawn by a shader that looks into a real 3D volume behind the opening: the clouds are
  the planets' own cloud noise, wound into a tunnel. The rim refracts the stars like the game's shields. It is the same
  volume you ride through. Every player sees the same tear pattern (the server picks it), so the ship that fits is the
  ship that looks as if it fits. Lightning strikes at random, rarely while the wormhole holds and more often while it
  forms or gives way, and each bolt's sound plays as it strikes.
- **Depth and gloss.** The flares round the edge come in three layers at different depths, which slide against each
  other as you move round the wormhole. The inside of the edge has a glassy sheen that catches the light. Seen through
  the opening, the clouds swirl round the tunnel; now and then lightning flickers deep inside them.
- **The sound.** All synthesised (no recordings to license), and placed in the world at the wormhole, so you hear where
  it is. A vast, heavy hum that swells from silence as space strains, with groans like something enormous under load,
  the air sucked out into the rip and a horn blast, a huge low hit as the ring completes, distant thunder echoing now and
  then while it holds, heavy discharges for the lightning, and a sagging collapse into an implosion as it closes. In the
  tunnel the hum of the mouth you went in by falls away behind you with it, and the exit's swells as it comes up ahead.
  Every generator with a model of its own hums, the station generators too: softly while it is ready, louder while it works.
- **Pressure.** A ship that goes through a station's gate presses on the machine that holds it open. The wormhole in its glass swells and burns
  brighter and swings back a few times before it has settled, more lightning jumps, the rings of the Cage turn faster, and
  each plate of the Vessel gives a little, then draws in and turns on its rod to hold against it. Its neighbours turn the other way.

## Known limits

- Players without the plugin get errors when a world with wormhole generators reaches them, and so do those whose version lacks a block that
  stands there. They are told to update as they join, but nobody is turned away.
- The fast travel button on the map stays visible. Between stations where it is turned off it just won't start a trip.
- A drone goes through an opening only while somebody is within about 6 km of it, on foot or aboard a ship. Steered from further away it
  flies through the picture, and nothing happens.
- People seated in a ship that is ground down mid-trip are left in the empty lane; the server brings them out at the
  exit on its next check.

## Licences

`0Harmony.dll` is [Harmony](https://github.com/pardeike/Harmony) (MIT). WormholeDrive itself is under the GNU GPL v3 (see
LICENSE); its source is at https://github.com/skyehosting/WormholeDrive. The ship generators' models and icons are our own,
all but their conveyor ports. Those, the materials and the other models are Keen Software House's, from Space Engineers 2 and its Mod SDK. The sounds are synthesised by
`tools\sounds\make_sounds.py`.
