# Builds everything and lays out the release: release/WormholeDrive/ (what players and servers install) and a zip of it.
#   GOBACK=<folder> bash tools/package.sh            (add --content to rebuild the block with Keen's builder first)
# GOBACK is the folder with the published 0.8.32 (WormholeDrive.dll and its content, unpacked from that release's zip; it is kept outside of git).
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; cd "$ROOT"
GAME="C:/Program Files (x86)/Steam/steamapps/common/SpaceEngineers2/Game2"
# The compiler that stays in memory has been seen to load the game's code generator wrongly and to build without what it writes. That stops a build now (WormholeDrive.csproj), and this keeps it from happening.
export UseSharedCompilation=false
# Every release has to leave worlds that the published 0.8.32 can open (the catalog's condition), and that is tried further down with that very DLL: said now, not after ten minutes.
if [ "$GOBACK" = none ]; then echo "NOT CHECKED: whether worlds can go back to 0.8.32 (GOBACK=none). NOT TO BE PUBLISHED LIKE THIS"
elif [ ! -f "$GOBACK/WormholeDrive.dll" ]; then echo "NOT RELEASED: the published 0.8.32 is missing, so nobody can tell whether worlds can go back to it (GOBACK=<its folder>; GOBACK=none goes without)"; exit 1
elif [ "$(sha256sum < "$GOBACK/WormholeDrive.dll" | cut -c1-64)" != e16ec4c6709628091611f2fbbeb36ecb7541473f958c7114644038c91b56adab ]; then echo "NOT RELEASED: what is in GOBACK isn't the 0.8.32 that was published"; exit 1; fi
# The self-contained shaders are kept in the repo (the catalog builds from source without node): made fresh here.
for shader in WormholePixel WormholeGlass DriveLight; do node tools/inline_shader.js Shaders/Wormhole/$shader.hlsl WormholeContent/Shaders/Wormhole/$shader.hlsl; done
# The site's wiki says what this version's settings and prices are.
dotnet run -c Release --project tools/wiki -- . | tail -1
dotnet build -c Release --nologo -v q
# The fly-through check (below) runs while the tests do: both are built first, so that neither builds under the other.
dotnet build tests/RulesTests -c Release --nologo -v q > obj/build-tests.txt || { cat obj/build-tests.txt; exit 1; }
dotnet build tools/crossings -c Release --nologo -v q > obj/build-crossings.txt || { cat obj/build-crossings.txt; exit 1; }
dotnet run -c Release --no-build --project tools/crossings -- all only=spaced > obj/crossings.txt & CROSSINGS=$!
# The tests take about a minute; the test runner itself now and then loses its test host or hangs. Each try gets three minutes, and a
# stuck one is stopped (only the test hosts it started) and tried again, up to three times. A test that fails stops the release.
WRITTEN=$(cat tests/RulesTests/*.cs | grep -cE '^\s*\[(Fact|Theory)\b')
for try in 1 2 3; do
  began=$(date +%s)
  if VSTEST_CONNECTION_TIMEOUT=200 timeout 180 dotnet test tests/RulesTests -c Release --no-build --nologo > obj/tests.txt 2>&1; then
    grep -E "Passed!|Failed!" obj/tests.txt
    # (A run cut short has been seen to say "Passed!" for the few tests it came to: there have to be at least as many as are written.)
    ran=$(sed -nE 's/.*Passed: +([0-9]+).*/\1/p' obj/tests.txt | tail -1); [ "${ran:-0}" -ge "$WRITTEN" ] && break
    echo "ONLY ${ran:-0} OF AT LEAST $WRITTEN TESTS RAN"
  fi
  if grep -qE "Failed!|\[FAIL\]|error CS" obj/tests.txt && ! grep -q "Test Run Aborted" obj/tests.txt; then cat obj/tests.txt; echo "NOT RELEASED: a test failed"; exit 1; fi
  echo "TEST RUNNER STUCK OR DROPPED (try $try of 3): stopped and started again"
  powershell -NoProfile -Command "Get-Process testhost -ErrorAction SilentlyContinue | Where-Object { \$_.StartTime -ge [DateTimeOffset]::FromUnixTimeSeconds($began).LocalDateTime } | Stop-Process -Force" || true
  [ "$try" = 3 ] && { tail -5 obj/tests.txt; echo "NOT RELEASED: the test runner hung three times"; exit 1; }
done
# Ships that fly on through an opening (ShipsFlyOn): flown in a model of the server, none may blink, jump or touch another.
wait $CROSSINGS || { grep BROKEN obj/crossings.txt | head; echo "NOT RELEASED: ships that fly on break a limit"; exit 1; }
tail -1 obj/crossings.txt
[ "$1" = "--content" ] || [ ! -f WormholeContent/Content/definitionsets.vrb ] && bash tools/content/build_content.sh
# Built next to the installed copy: a running game may be using release/WormholeDrive.
STAGE="$ROOT/release/new"; OUT="$STAGE/WormholeDrive"; rm -rf "$STAGE"; mkdir -p "$OUT/WormholeContent/Shaders/Wormhole" "$OUT/Sounds"
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build_plain.ps1 > obj/plain.txt || { tail -3 obj/plain.txt; echo "NOT RELEASED: no DLL without this PC's folders in it"; exit 1; }
cp bin/Release/WormholeDrive.dll bin/Release/0Harmony.dll "$OUT/"
# Nor with the self-test in it (tools/selftest): that one builds, flies and blows things up in the world it is loaded into.
! grep -aq "SelfTest" "$OUT/WormholeDrive.dll" || { echo "NOT RELEASED: the self-test is in the DLL"; exit 1; }
cp Sounds/*.ogg "$OUT/Sounds/"
# Developer mode is off in what players get: no settings file goes along, and the tests hold its default to false (Debug_is_off_unless_the_server_says_so).
cp WormholeContent/WormholeDrive.vrgproj "$OUT/WormholeContent/"; cp -r WormholeContent/Content "$OUT/WormholeContent/"
# Two self-contained shader files: the game compiles them on first use and needs nothing else of ours.
cp WormholeContent/Shaders/Wormhole/WormholePixel.hlsl WormholeContent/Shaders/Wormhole/WormholeGlass.hlsl WormholeContent/Shaders/Wormhole/DriveLight.hlsl "$OUT/WormholeContent/Shaders/Wormhole/"
cp docs/README.md docs/INSTALL.txt docs/0Harmony-LICENSE.txt LICENSE NOTICE "$OUT/"
# These three only read what is laid out and each write a report of their own, so they run side by side. Each is judged further down.
dotnet build tools/shadercheck -c Release --nologo -v q > obj/build-shadercheck.txt || { cat obj/build-shadercheck.txt; exit 1; }
for part in 0 1 2 3 4 5; do dotnet run -c Release --no-build --project tools/shadercheck -- "$(cygpath -w "$OUT/WormholeContent")" $part/6 > obj/shadercheck-$part.txt & SHADERS="$SHADERS $!"; done
dotnet run -c Release --project tools/patchcheck -- "$GAME" "$(cygpath -w "$OUT/WormholeDrive.dll")" > obj/patchcheck.txt & PATCHES=$!
bash tools/contentcheck/run.sh > obj/contentcheck-shown.txt & CONTENT=$!
for one in $SHADERS; do wait $one || true; done; wait $PATCHES || true; wait $CONTENT || true
# Nor with a shader the game's own compiler won't take (it would show as a wormhole that isn't there).
cat obj/shadercheck-[0-5].txt > obj/shadercheck.txt
# (All six have to have come to their end without a failure, and together to have compiled every one there is.)
awk '/ compiled, 0 failed/ {good++; done += $1} /^part .* out of / {all = $NF} END {print done " of " all " compiled, " good " of 6 parts without a failure"; exit !(good == 6 && all > 0 && done == all)}' obj/shadercheck.txt || { grep -iE "FAIL|error" obj/shadercheck.txt | head; echo "NOT RELEASED: a shader doesn't compile"; exit 1; }
# Nothing is released with a hook that doesn't fit the game.
sed -n 's/^INSIDE|//p' obj/patchcheck.txt   # (what Keen changed inside the methods we use: to be looked at, it stops nothing)
tail -1 obj/patchcheck.txt; grep -q "ALL CHECKS PASSED" obj/patchcheck.txt || { grep -E "OFF|FAIL|on=False" obj/patchcheck.txt | head; echo "NOT RELEASED"; exit 1; }
grep -E "G MENU|BLASTS|DRIVE OK|COST OK|BLUEPRINT OK|STORAGE OK|BLOCK SAFE|PORT OK|MIRROR OK|DISPLAY OK|CORE OK|MOVING OK|HUNG OK|COLOUR OK|ESCORT OK 3664853177|FAIL|drive component present|unlocked at start" obj/contentcheck-shown.txt
# So many drives, ports (each on the server and in the player's game) and mirrors we have (tools/contentcheck/OurDrives.cs): every one of them has to come through.
read -r DRIVES PORTS MIRRORS MOVING CORES < <(sed -n 's/^OURS //p' obj/contentcheck-shown.txt)
all() { [ "${2:-0}" -gt 0 ] && [ "$(grep -c "^$1" obj/contentcheck-shown.txt)" = "$2" ] || { echo "NOT RELEASED: $3"; exit 1; }; }
# Nor with a drive that has another shape, weight or mount face than the ones on players' ships: they would fall apart on loading.
all "BLOCK SAFE" "$DRIVES" "a drive block is no longer the one players have (tools/contentcheck/BlockSheet.cs)"
# Nor with a server's costs that are forgotten in the next world.
all "COST OK" 2 "a block doesn't cost what the server's config says (tools/contentcheck/CostProbe.cs)"
# Nor with a drive that comes full, hot or with ice out of a blueprint in survival.
all "BLUEPRINT OK" "$DRIVES" "a blueprint of a drive brings its charge or its ice along (tools/contentcheck/SurvivalProbe.cs)"
# Nor with a storage for ice that takes something else, holds more or less, or isn't the last part of its block.
all "STORAGE OK" "$DRIVES" "the storage of a generator is not as it should be (tools/contentcheck/StorageProbe.cs)"
# Nor with one whose conveyor port joins less than the game's own does, or whose mirror would show its lights the wrong way.
all "PORT OK" "$PORTS" "a drive's conveyor port doesn't fit the game's (tools/contentcheck/PortProbe.cs)"
all "MIRROR OK" "$MIRRORS" "a drive's mirror lies wrong (tools/contentcheck/MirrorProbe.cs)"
all "CORE OK" "$CORES" "the ball of a station machine doesn't say how the machine stands (tools/contentcheck/CoreProbe.cs)"
all "DISPLAY OK" "$MIRRORS" "a display of a drive is aslant or seen through a bent pane (tools/contentcheck/DisplayProbe.cs)"
all "MOVING OK" "$MOVING" "a part of a drive doesn't move, hangs wrong or doesn't take paint (tools/contentcheck/MovingProbe.cs)"
grep -q "^HUNG OK" obj/contentcheck-shown.txt || { echo "NOT RELEASED: a part the plugin moves leaves its drive (tools/contentcheck/HungProbe.cs)"; exit 1; }
all "COLOUR OK" "$((DRIVES + 1))" "a drive is not placed in its own colour, or another block is (tools/contentcheck/PlacedColourProbe.cs)"
# Nor without something that released versions have written into players' worlds (tools/contentcheck/saved): a block, a saved field, a hotbar action. The FAIL lines above say what.
grep "^SAVED" obj/contentcheck-shown.txt || true
all "SAVED OK" 1 "a world that players have would lose something, or what is new isn't on record yet (tools/contentcheck/SavedProbe.cs)"
! grep -q "FAIL|" obj/contentcheck-shown.txt || { echo "NOT RELEASED: something of the content failed its check"; exit 1; }
# Nor when a world of an older version doesn't come back as it was: one saved by each public version, loaded here with the very DLL that goes out.
OLDWORLDS="${OLDWORLDS:-tools/selftest/oldworlds}"
if [ "$OLDWORLDS" = none ]; then echo "NOT CHECKED: worlds of older versions"
elif [ ! -f "$OLDWORLDS/run.sh" ]; then echo "NOT RELEASED: the trial with worlds of older versions isn't in this source (OLDWORLDS=<its folder> says where it is, OLDWORLDS=none goes without)"; exit 1
else bash "$OLDWORLDS/run.sh" "$OUT/WormholeDrive.dll" || { echo "NOT RELEASED: a world of an older version doesn't come back as it was"; exit 1; }; fi
# Nor when players could not go back: a world, blueprints and an open gate that this very DLL saves, opened by the 0.8.32 that was published.
if [ "$GOBACK" = none ]; then echo "NOT CHECKED: whether worlds can go back to 0.8.32 (GOBACK=none). NOT TO BE PUBLISHED LIKE THIS"
elif [ ! -f "$OLDWORLDS/run.sh" ]; then echo "NOT RELEASED: the trial of going back isn't in this source (GOBACK=none goes without)"; exit 1
else bash "$OLDWORLDS/run.sh" back "$OUT/WormholeDrive.dll" "$GOBACK/WormholeDrive.dll" || { echo "NOT RELEASED: a world of this version can't go back to 0.8.32"; exit 1; }; fi
# The server's start command: the game's own plugin loader must find us through it.
dotnet build tools/startcheck -c Release --nologo -v q > obj/build-startcheck.txt || { cat obj/build-startcheck.txt; exit 1; }
DOTNET_STARTUP_HOOKS="$(cygpath -w "$OUT/WormholeDrive.dll")" tools/startcheck/bin/Release/net10.0-windows/startcheck.exe "$GAME" "$(cygpath -w "${TMPDIR:-/tmp}/wormhole-startcheck")" </dev/null > obj/startcheck.txt 2>&1 || true
tail -1 obj/startcheck.txt; grep -q "^LOADED FROM THE START COMMAND" obj/startcheck.txt || { cat obj/startcheck.txt; echo "NOT RELEASED: a server can't load it from its start command"; exit 1; }
# Nor with a DLL that ends the game's start: whichever Harmony another plugin has brought before us, the game has to come up (tools/loadcheck).
dotnet build tools/loadcheck -c Release --nologo -v q > obj/build-loadcheck.txt || { cat obj/build-loadcheck.txt; exit 1; }
tools/loadcheck/bin/Release/net9.0-windows/loadcheck.exe "$GAME" "$(cygpath -w "$OUT/WormholeDrive.dll")" "$(cygpath -w "$ROOT/obj/loadcheck")" </dev/null > obj/loadcheck.txt || true
grep -E "^LOAD" obj/loadcheck.txt || true
grep -q "^LOADS WITH EVERY HARMONY" obj/loadcheck.txt || { grep "^FAIL" obj/loadcheck.txt; echo "NOT RELEASED: the game doesn't start with us after another plugin's Harmony"; exit 1; }
[ -z "$(find "$OUT" -name "config.json" -o -name "effects.json")" ] || { echo "NOT RELEASED: somebody's settings are in the package"; exit 1; }
VERSION=$(grep -oE "<Version>[^<]+" WormholeDrive.csproj | cut -c10-)
# (Only this version's zip is replaced: the older ones are the way back.)
# Not PowerShell's Compress-Archive: it writes backslashes, which a Linux server unpacks into wrongly named files.
(cd release && rm -f "WormholeDrive-$VERSION.zip" && python -c "import shutil; shutil.make_archive('WormholeDrive-$VERSION', 'zip', 'new', 'WormholeDrive')")
# Nor with a zip of more than 100 MB: each older look that is kept for the worlds it stands in makes it bigger by its models (docs/DEVELOPING.md).
SIZE=$(stat -c %s "release/WormholeDrive-$VERSION.zip"); MOST=$((100 * 1024 * 1024))
echo "ZIP: $SIZE bytes, room for $((MOST - SIZE)) more"
[ "$SIZE" -le "$MOST" ] || { rm "release/WormholeDrive-$VERSION.zip"; echo "NOT RELEASED: the zip has more than 100 MB ($SIZE bytes). An older look or a model has to become smaller or go"; exit 1; }
[ -n "$HOLD" ] && echo "HELD: checked, not installed" || bash tools/install_new.sh   # HOLD=1: only to see whether it would pass
ls -la release
