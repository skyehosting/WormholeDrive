# Working on WormholeDrive

For whoever builds or changes the mod. Players and servers don't need any of this.

## Build from source

```
dotnet build -c Release
dotnet test tests\RulesTests -c Release
bash tools\content\build_content.sh       (the block, with Keen's builder from the Mod SDK)
bash tools\contentcheck\run.sh            (loads it through the game's own code)
dotnet run -c Release --project tools\patchcheck -- "<Game2 folder>" "<full path>\bin\Release\WormholeDrive.dll"
dotnet run -c Release --project tools\loadcheck -- "<Game2 folder>" "<full path>\bin\Release\WormholeDrive.dll" "<scratch folder>"
bash tools\package.sh                     (all of the above, into release\)
```

The build itself runs no program and takes in no other build file: the plugin catalog builds the DLL from this source on a machine of its own
and allows neither (it refused 0.14.0 for a check that ran PowerShell). What has to be checked goes into `tests\RulesTests` or `tools\package.sh`;
`BuildTests.cs` holds both to that, and only the `Game` folder to the game's own code.

## After a game update

The package check (`tools\patchcheck`) also says whether Keen changed what is *inside* the game's methods we hook or count on,
since the version we last looked at. Such a method still fits by its name, and our hook may do something else without a word.
It is a warning and stops nothing. The `tools\patchcheck` line above takes one of these at its end:

```
--show "<Game2 folder of the version before>"     (what changed, side by side; add a part of a name to see only those)
--write                                           (this version was looked at: known\<version>.txt, to be committed)
```

1. `--show`, and look at each method it lists (`~` changed, `-` gone, `+` new) and at the hook of ours named with it. A newer
   compiler at Keen's can write the same thing differently: side by side shows that too.
2. `--write`, also when nothing changed, and after adding a hook. Only fingerprints go into the file, no game code.
3. Keep a copy of this version's own program files (`VRage*.dll`, `Game2*.dll`, `SpaceEngineers2.dll`) for the next time,
   outside the repo: they are Keen's and never go into git.

A method it no longer finds (`NO LONGER FOUND`) was renamed or taken out by Keen, or we stopped using it: find out which before `--write`.

It doesn't see names that are looked up inside a method of ours, nor what the game's methods call in turn, nor values they read that are
set elsewhere: what a field starts with, or what a constructor puts into it (the least distance of a search, say).
`dotnet test tools\patchcheck.tests -c Release` tries it on small programs of its own.

## Changing a block

A world names a block by the `Guid` of its `_ServerComposition.def`, and holds the block's place, turn, paint and settings, but neither its size nor
its looks: those come from the content of today. A block whose ID is gone vanishes from every world: the game says that it lost some, and the next
save makes it final. So ask first what changes:

- **Only the look** (model, colours, lights, sounds, moving parts): leave every ID as it is. There is nothing else to do: every world shows the new
  look as soon as it is loaded. The parts that move are in no save, the player's game makes them anew from `_ConditionalSubParts.def`. (Never
  put one into the server's prefab: that would be saved.) The icon keeps its ID too: a hotbar slot is saved with the one it shows.
- **It becomes a new block** with the same cells, mount faces, conveyor ports and pieces: name the old one and the new one in
  `Rules\BlockSuccessors.cs`. Worlds, ships that come in later, projections and blueprints are then read as if the new one had always stood there
  (`Game\BlockSwap.cs`): same place and turn, with its settings, charge, paint, build state, name and owner. In full:
  1. The old ID of `_ServerComposition.def` and the new one. The same for `_Block.def`, and for the tile and the kind in the menu, if theirs changed.
  2. The new block has the same parts under the same keys (`_ServerComposition.def`), or what they had saved is lost. The old text of its name stays.
  3. The new ID of `_Block.def` goes into `WormholeDriveComponent.Blocks`, and the block into `tools\contentcheck\OurDrives.cs`. The old icon stays.
  4. Try it on worlds with replaced blocks: the self-test does that in six runs, about 90 seconds ("Blocks that were replaced" in its README; it isn't in
     the public source).

  An entry stays for good: whoever comes back after a year has a world with the first of them. If A became B and B becomes C, add B -> C.
- **It gets one more part of the game's** (0.14.0 gave the nine generators with conveyor ports a storage for ice, `tools\content\drives\ice_storage.py`): every ID stays,
  and there is no entry. A block that was saved without the part gets it as it is in `_Server.def`: in worlds, projections, blueprints and stored ships. So:
  1. It goes into the server's half only, under a key that never changes, as the last part of `_ServerComposition.def`. No part of ours may ask for it with
     `[Component]`: the game would then put it before that one. In the code, look it up when it is needed.
  2. In `_Server.def` it has a real, empty state, never `null`: older worlds would not load.
  3. A block with a storage needs a `BlockPermissionsComponent` as well. The oldest small and station generators have none, and so no storage.
  4. Over the network the game brings nothing up to date: with a part more or fewer than a block has on the other side, the other game fails at it as it is placed,
     welded or loaded. `Game\StoragePart.cs` and `Game\OtherVersions.cs` put the storage in or take it out on the way, and mend a save that has such a block; another
     part needs the same. The version goes into `Rules\VersionNotes.cs`, which tells the players. One of the worlds of 0.13.13 for the trial is such a save.
  5. Going back to the version before, the block stays and what was in the part is gone without a word. The readme has to say so. The three generators that 0.8.32
     has get no part more for that reason (the content check holds them to it); those that came later are left out there anyway.
  6. The trial with old worlds (`tools\package.sh`) asks each generator for the storage its definition has. What fills it is `Game\Server\Coolant.cs`, by the rule
     in `Rules\IceFill.cs`. Whoever counts a generator's ice counts the storage and the containers, each once: the conveyors lead to the storage too.
- **Another size or shape, other mount faces, or a conveyor port in another place**: no entry. The new one would stand in its neighbours, fall off them or
  lose its pipe. It gets IDs of its own, and the old block stays in the content, out of the menu, and works as it did:
  1. Both stand in `WormholeDriveComponent.Blocks` under the same size, so they have the same range, price and settings. What moves and shines on them
     goes by the size as well (`Rules\DriveLook.cs`): if the older one needs something else there, tell the two apart by their ID.
  2. In `tools\contentcheck\OurDrives.cs` the older one says whose older look it is (`OlderOf`), with `InMenu: false`.
  3. One older set at most, or the download would grow with every change. `tools\package.sh` says how much room is left in the zip (it stops at 100 MB); the models
     of one generator take 4 to 15 MB of it.

Never rename or take out a saved field (`WormholeDriveObjectBuilder`), nor change its type, **nor add one**, nor save another type of ours: a world with a field that
the plugin of that moment doesn't have doesn't load at all. Whoever goes back to an older version, or has the older one on another PC, would lose the whole world. So a
generator saves what 0.8.32 saved, for good, and a new setting goes behind its name (`Rules\SavedName.cs`: `<name>;failsafe=off;size=3.5`), which 0.8.32 keeps as it is:

- Only what differs from what a new generator has is written there. A piece that a version doesn't know it passes over, and leaves out at the next save.
- The whole name is only in saves. In memory, in our own files and between server and players it is the plain one. The partner of a station gate is saved under its whole
  name too: 0.8.32 opens a gate again only if the two ends name each other to the letter.
- 0.13.0 to 0.13.13 did have two fields more. `Game\Drive\WormholeDriveMigrations.cs` reads them, in worlds, in blueprints and in what a server sends, and leaves out any
  other field it doesn't know. For that, `VRageBundleVersion` in the project file stays 1.0.0.0. (A field of a type that the plugin doesn't have can't be left out: such a world doesn't load.)

### What holds a release to it

`tools\contentcheck\saved` is the record of all that released versions have written into players' worlds, a line for each thing, with the version it goes back to:
blocks, their parts and icons, saved fields, hotbar actions, our two files in a world's folder, and the names and numbers that stand in them (alarms, coolants, the
choices of our own code: new ones go to the end). `tools\package.sh` releases nothing while something on it is gone or is
something else, nor while something new isn't on it yet. After adding a block, a value in one of our files or a button, this puts it there:

```
WORMHOLE_SAVED=new bash tools/contentcheck/run.sh
```

It only adds lines. To take something out on purpose, take its line out by hand and say why in the commit. The saved fields (`fields.txt`) are closed: nothing is added
there, and a field or a saved type that isn't one of 0.8.32's stops the release, as does a part more on one of its three generators.

`tools\package.sh` then loads a world of each public version with the new DLL, and every generator in it has to stand as it stood. Once a version is public,
a world of it is added ("Worlds of older versions" in the self-test's README). They are not in the public source either: `OLDWORLDS=none GOBACK=none bash tools/package.sh`
goes without them.

And it goes the other way: the new DLL saves a world with every generator, ice in those that take it, an open station gate, and blueprints, and the 0.8.32 that was published has
to open them, with every setting it knows, and leave out only the generators it doesn't have.
That version isn't in git: `GOBACK=<folder with its WormholeDrive.dll and content> bash tools/package.sh`. Without it nothing is released; `GOBACK=none` goes without, and says so.

## Preview

`tools\preview\preview.html` (built by `tools\preview\b.sh`) shows the wormhole's shader live in a browser, on the
game's own cloud noise. Open it with `?loop` for the full cycle. **Sound** plays it with its sounds, in step;
**Export video** plays the loop once from the start and saves it as a video with sound (MP4 where the browser can record
it, WebM otherwise, about 9 MB) to send to someone. Keep the tab in view while it records.
**Follow** (F) plays a whole trip instead: a ship opens an entrance, flies in, crosses it (5 s watching the hole fall
away behind), rides the tunnel, sees the exit grow ahead and bursts out of it, with no cut ([JOURNEY.md](JOURNEY.md)).
The camera list (V) picks Cinematic, Chase, or one of the ship's five bridge seats; drag to look around in any of them,
and the wheel moves the chase camera in and out. Export video records the trip when Follow is on. The ship is your own
subscribed workshop ship, converted on this machine by `tools\ship`, and the sky is the game's own Starfield skybox, copied
from your game by `b.sh`. Neither is part of the release.
