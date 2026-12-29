# WormholeDrive — wormhole generators for Space Engineers 2, a jump-drive mod

**Tear open a wormhole, fly your ship through a living tunnel, and come out thousands of kilometres away.**
WormholeDrive adds buildable blocks that open cinematic wormholes — on a ship, between stations, and as a
prebuilt gate network across the map — and it works in single player, when hosting, and on dedicated servers running
SE2 Online.

🌐 **Website / install guide:** https://skyehosting.github.io/WormholeDrive/
📖 **Wiki, with every setting explained:** https://skyehosting.github.io/WormholeDrive/wiki.html
📦 **Latest build:** see [Releases](https://github.com/skyehosting/WormholeDrive/releases)

![A wormhole mouth](docs/look/1-mouth.jpg)

---

## The blocks

| Block | Size | Reach |
|---|---|---|
| **Wormhole Generator - Performance** | 1.5 x 1.5 x 2.5 m | up to 500 km, wormholes up to 100 m wide |
| **Wormhole Generator - Industrial** | 5 x 2.5 x 5 m | up to 1,250 km, wormholes up to 250 m wide |
| **Wormhole Generator - Military** | 5 x 7.5 x 7.5 m | up to 2,000 km, wormholes up to 600 m wide |
| **Wormhole Generator - Prototech Performance** | 1.5 x 1 x 2.5 m | up to 750 km, wormholes up to 150 m wide |
| **Wormhole Generator - Prototech Industrial** | 2.5 x 2.5 x 5 m | up to 1,875 km, wormholes up to 375 m wide |
| **Wormhole Generator - Prototech Military** | 5 x 5 x 10 m | up to 3,000 km, wormholes up to 900 m wide |
| **Wormhole Station Generator** (Cage or Vessel, the same with two looks) | Cage 5 x 5 x 5 m, Vessel 5 x 7.5 x 5 m | station-to-station, any distance |

### The ship generators

Only one works on a ship at a time. Their conveyor ports are the game's own. Through them a generator pulls the ice it is cooled with out of your containers, into a storage of its own.

Three classes, each for a kind of ship: quick and short, far and slow, and one between the two. Each has a Prototech generator, a smaller
block, white until you paint it, that does the same half as far again and opens half as wide again, charges and cools one and a half times as fast, and costs far more to build.
Each comes in its own colour. Paint takes to its big outer plates only: labels, lights, edges and the machine inside stay as they are.

| | Made for | 1,000 km take | Charges with | Stores | Cools, a second | Ice inside | Ports | Parts |
|---|---|---|---|---|---|---|---|---|
| **Performance** (Vesper Driveworks) | fighters, scouts | 24 s | 12 MW | 0.8 MWh | 14° | 3,500 kg | one small, back | 14 + 6 |
| **Industrial** (Karrow Heavy Works) | haulers, miners | 35 s | 20 MW | 5.4 MWh | 10° | 9,000 kg | one large, back | 44 + 18 |
| **Military** (Halberd Ordnance) | warships | 48 s | 24 MW | 22 MWh | 8° | 20,000 kg | two large, back and right | 116 + 48 |
| **Prototech Performance** | fighters, scouts | 20 s | 18 MW | 1.2 MWh | 21° | 5,000 kg | one small, back | 66 + 28 |
| **Prototech Industrial** | haulers, miners | 30 s | 30 MW | 10 MWh | 15° | 15,000 kg | one large, back | 225 + 87 |
| **Prototech Military** | warships | 40 s | 36 MW | 42 MWh | 12° | 35,000 kg | one large, back | 422 + 175 |

Parts: what it needs to work + what completes it. No trip takes less than about 12 s: its exit has to open first.
A wormhole is 2.5 times as wide as the ship, or up to 5 times if the pilot wants it, as far as the generator can. A large ship gets the widest
the generator can open, as long as that is at least 1.5 times as wide as the ship, for the power of one 2.5 times as wide. A full generator has the power for its widest wormhole over its longest jump.

Every one of these numbers but the ice inside is a setting, for each generator on its own; `TravelTime` makes every trip longer or shorter.

Mirror, displays and lamps show how a generator stands: **light blue** ready, **orange** opening a wormhole or holding one, **red** charging or
cooling (the ring fills like a gauge), **dark** off. The older 7.5 m generator, its small version and the older station generator have left the G menu;
what is built and blueprints that have one keep working.

### What they do

- **On a ship** it tears a wormhole open just ahead, sized to fit. Fly through and the whole ship — and everyone
  aboard — rides a tunnel to the far end. Travel time is configurable.
- **Docked ships come along** as they are docked, and ships that fly in one after another share the tunnel and see each other in it.
- **Known Signatures:** the panel keeps a list of the stations and points you have found. Pick one, and the wormhole leads there, whichever way
  your ship points.
- **It needs cooling:** ice or hydrogen. While it cools with ice it pulls what its heat takes out of your containers into its own storage, so it goes on
  after you have undocked, and the rest is left for others.
  Without either the generator overheats and explodes.
- **Never fly in from behind:** the orange back leads into a dark passage full of lightning that tears at your ship. A flickering *DANGER!* at the top of
  your screen warns you in time.
- **On a station** a station generator holds a gate open to another station's generator, however far away, for as long as both can power and cool it.
  Out of coolant, its failsafe shuts the gate before anything explodes.
- **A prebuilt gate network** stands wormholes between NPC stations in neighbouring sectors, for everyone to use. It is on for
  whoever installs the mod now. A `config.json` from an older version has it off: set `StationGateNetwork` to true there.
- It can replace the game's station-to-station fast travel. While the gate network stands, only between stations that have a gate.

Built for game version **4.1.1.97**.

---

## Requirements

- **Space Engineers 2** (4.1.1.97).
- **[SE2 Plugin Loader](https://se2pl.dev/)** — the recommended way to load plugins, by the author of SE2 Online.
- **[SE2 Online](https://se2pl.dev/plugins/se2online)** — only for multiplayer (hosting or a dedicated server). Not needed for single player.

Everyone on a world with wormhole generators needs this plugin **at the same version** — the host, every player who joins,
and the dedicated server.

## Install

### Single player
1. Close the game.
2. Download the latest `WormholeDrive-x.y.z.zip` from [Releases](https://github.com/skyehosting/WormholeDrive/releases)
   and unzip the whole `WormholeDrive` folder somewhere, e.g. `C:\SE2Plugins\WormholeDrive\`. Keep its contents
   together — the DLL loads `WormholeContent` and `Sounds` from next to it.
3. In **[SE2 Plugin Loader](https://se2pl.dev/)**, take out any WormholeDrive that is in your list already: the catalog's
   *Immersive Wormholes* is the same mod, and with two of them the game doesn't start. Then choose **Add Plugin** and pick
   `C:\SE2Plugins\WormholeDrive\WormholeDrive.dll`.
4. Launch the game. Search the **G menu** for `wormhole`, or for a class: `performance`, `industrial`, `military`, `prototech`.

### Multiplayer (hosting or joining, SE2 Online)
1. Do the single-player install above (SE2 Plugin Loader + the WormholeDrive plugin).
2. Keep **SE2 Online** enabled in the loader as well — WormholeDrive runs alongside it.
3. **Every player** on the world needs the same WormholeDrive version, loaded the same way. Update the server first, then every player.
   If yours isn't the server's, take that very one from [Releases](https://github.com/skyehosting/WormholeDrive/releases): the
   loader's catalog can be a version behind for a while.

### The game doesn't start, or there are no wormholes
- **It stops at the start picture, or a box says "Invalid arguments":** look at the loader's list. There must be only one WormholeDrive in it, and its
  path must be right. The box can lie behind the picture: press Alt+Tab.
- **It closes without a word:** the game's own log says why, in `%APPDATA%\SpaceEngineers2\Temp\Logs`, the newest `SpaceEngineers2_*.log`. WormholeDrive has no
  log of its own from such a start. If the game's names `0Harmony`, another plugin brought an older version of that file, which all plugins share: put
  WormholeDrive at the top of the list, and update both. (Up to 0.13.12, WormholeDrive didn't start after SE2 Online.)
- **It starts, but no generator does anything:** the newest `WormholeDrive_*.log` in `%APPDATA%\SpaceEngineers2\WormholeDrive` says
  `There are no wormholes in this game`, and what to do. Your generators are kept meanwhile. Don't save under a new name until then, and don't go on
  from an autosave made then: such a save doesn't hold who was in a tunnel, nor everybody's lists of places.

Asking for help? [Open an issue](https://github.com/skyehosting/WormholeDrive/issues) with the newest of these logs. The game keeps only a few: copy it right away.

### Dedicated server (SE2 Online's runner)
SE2 Online's dedicated runner loads exactly one plugin (its own), so WormholeDrive goes in through a .NET startup hook.
1. Stop the server. Copy the whole `WormholeDrive` folder into the server's folder. On Linux, case matters — don't
   rename anything inside.
2. Start the runner with `DOTNET_STARTUP_HOOKS` set to the **full path** of `WormholeDrive.dll` (no spaces):
   - **Linux, by hand** (official package in `/opt/y51-se2online`):
     ```
     DOTNET_STARTUP_HOOKS=/opt/y51-se2online/WormholeDrive/WormholeDrive.dll ./start.sh
     ```
   - **Linux, systemd** — add under `[Service]` in `y51-se2online.service`, then `systemctl daemon-reload`:
     ```
     Environment=DOTNET_STARTUP_HOOKS=/opt/y51-se2online/WormholeDrive/WormholeDrive.dll
     ```
   - **Game panels** (Pterodactyl and similar) — in front of the startup command:
     ```
     env DOTNET_STARTUP_HOOKS=/home/container/WormholeDrive/WormholeDrive.dll ./Y51_SE2Online.DedicatedServer start
     ```
   - **Windows** — see below: the Windows runner replaces this variable with its own hook.
3. Start it. The log should show `[WormholeDrive] ... loaded`, the blocks added, and `Wormholes running in this world.`
   A wrong path stops the server at once with "Startup hook assembly ... failed to load".

#### Windows dedicated servers
SE2 Online's Windows runner starts the game with `DOTNET_STARTUP_HOOKS` set to **its own** hook
(`Y51_SE2Online.StartupHook.dll`), replacing anything you set, so the variable above is lost on Windows (Linux keeps it).
.NET also reads startup hooks from the game's `runtimeconfig.json` and runs them after the variable's, which works:

- **Server running from its own SE2 game files** (`"GameDirectory"` in `runner.json` points at a Steam install):
  in that install's `Game2\SpaceEngineers2.runtimeconfig.json`, add inside `"configProperties"` (create it if missing):
  ```json
  "STARTUP_HOOKS": "C:\\SE2Server\\WormholeDrive\\WormholeDrive.dll"
  ```
  Use your real path, with doubled backslashes and no spaces. A game update or a Steam "verify files" puts the file back,
  so check it after updates.
- **The standalone package (bundled `runtime\` folder)**: the runner checks every bundled runtime file's size before it
  starts, so editing that `runtimeconfig.json` makes it refuse to start. Not supported until SE2 Online's runner passes
  existing startup hooks along instead of replacing them.

The server's console (and each player's game) says when a newer release is out; set `"CheckForUpdates": false` to turn
that off.

The server's rules live in `profile/WormholeDrive/config.json` and can be edited live.

### Updating
Close the game (or stop the server) and replace the whole `WormholeDrive` folder: the server first, then every player.

**Worlds keep their generators through updates.** When an update gives a generator a new look, those you have built show it. Should an update put a new
block in the place of an old one, your worlds, ships and blueprints change over as they are loaded: same place, same way round, with the settings, the
paint and the owner they had.

**Coming from 0.13:** since 0.14.0 each generator but the three oldest has a storage for ice of its own, and those you have built get theirs, empty, as
the world is loaded. You can still go back to 0.13.13: it opens your world with all its generators, only the ice inside them is gone, and a failsafe that
was switched off or a wormhole's own width is as in a new generator there.

### Your worlds can go back to 0.8.32
A world that 0.14.0 has saved opens in 0.8.32 too. The three generators that 0.8.32 has stand there as they stood, with their settings, and a station gate
that was open opens again. The newer generators don't exist in 0.8.32: it leaves them out and loads the rest, and what was held together only by one of them
comes apart. Once 0.8.32 has saved the world, they are gone for good.

- **A world last saved by 0.13.0 to 0.13.13** doesn't open in 0.8.32. Open it with 0.14.0 and save it once, then it does.
- **Without the plugin** a world with a wormhole generator in it doesn't open, whatever version saved it. Put the plugin back, and it does.

### Updating from 0.8.32, or anything before 0.13.0
Your worlds open, with everything you have built. They can go back to 0.8.32 as well, without the newer generators (see above). A copy of the world's folder
and of your `config.json` is still the surest way back. Put that `config.json` back too: 0.8.32 reads a `StationMaxKm` of 0, any distance, as 1 km. Your list of places
is gone once 0.8.32 has saved the world.

Your settings stay too. The blocks have a new name: a *Wormhole Jump Drive* is a *Wormhole Generator* now. What else is
different is in [docs/README.md](docs/README.md#updating-from-0832-or-anything-before-0130).

### What does it cost? (benchmark)

Off by default. To measure it on your own PC, set `"Benchmark": true` in `%APPDATA%\SpaceEngineers2\WormholeDrive\effects.json`
(it is read while the game runs). Then look at a wormhole from far off, from close by and from right in front of it, holding still
for half a minute each time, and fly through one. Wormholes blink once a second while they are measured, and stop by themselves.
The result is in `benchmark.txt` beside that file: the graphics card time of each frame with and without the wormhole, from the
game's own timer. Use a fixed resolution scale, and no frame limit or vertical sync, so that the card runs at full speed.

On a server, `"Benchmark": true` in `config.json` logs once a minute how long the mod's own work takes of each tick.

To check any install, open the newest `WormholeDrive_*.log` in the plugin's data folder; it lists each feature as ON or OFF.

---

## Contributing

Contributions are welcome — issues and pull requests both. By contributing you agree your work is released under the
same license as this project. How to build and check it is in [docs/DEVELOPING.md](docs/DEVELOPING.md).

**Contributors**

- [LordXaosa](https://github.com/LordXaosa): generators find the hydrogen in your tanks again, tanks fill up again after it,
  and the panel shows the power a generator draws ([#2](https://github.com/skyehosting/WormholeDrive/pull/2)). Their work on docked ships is part of
  how those go through a wormhole together ([#3](https://github.com/skyehosting/WormholeDrive/pull/3)).

## License & credits

Released under the [GNU General Public License v3.0](LICENSE) (see also [NOTICE](NOTICE)). In short: you may use, study, modify, fork and
redistribute it freely, **but** any fork or redistribution must **stay open source under the GPL**, must keep the
copyright notice — which credits the original author (**skyehosting**) and links back to this project — and may not be
presented as your own work.

If you fork it, please keep that link to the original project visible.
