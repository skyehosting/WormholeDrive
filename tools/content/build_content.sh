# Builds the content project with Keen's own content builder from the Mod SDK, then copies what the game reads next to the plugin.
#   bash build_content.sh            (after dotnet build -c Release)
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$HERE/../.."
SDK="C:/Program Files (x86)/Steam/steamapps/common/Space Engineers 2 - Mod SDK"
SRC="$ROOT/obj/WormholeContentSource"
DLL="$ROOT/bin/Release/WormholeDrive.dll"
bash "$HERE/drives/build_drives.sh"
python "$HERE/make_content.py" "$SRC"
for pass in "" "--generateCaches --metadata"; do
  # The plugin's component goes in between the two passes, so the content cache hashes the files as shipped:
  # the game checks every file against it and shows its "corrupted file" dialog on any difference.
  [ -n "$pass" ] && python "$HERE/add_plugin_parts.py" "$SRC"
  "$SDK/Editor/VRage.ContentPipeline.Builder.exe" -p "$(cygpath -w "$SRC/WormholeDrive.vrgproj")" $pass -v \
    --globalProjectDirs "$SDK/GameData" --globalAssemblyDirs "$SDK/Editor" 2>&1 \
    | tr -d '\r' > "$ROOT/obj/builder.log" || true
  grep -vE "loose metafile|GameCodeProvider" "$ROOT/obj/builder.log" | tail -${LINES_SHOWN:-25}
  # What Keen's builder finds wrong with a model, it leaves out and goes on (its complaint about its own leaks at the very end is no matter).
  if awk '/Havok memory has leaked/ { exit } /Issues when processing/ { of = $0 } /(warn|fail): .*(Warning|Error): / { print of; print substr($0, 1, 400); bad = 1 } END { exit !bad }' "$ROOT/obj/builder.log"; then echo "FAILED: the builder left something out"; exit 1; fi
done
OUT="$ROOT/WormholeContent"; rm -rf "$OUT/Content"; mkdir -p "$OUT"
cp "$SRC/WormholeDrive.vrgproj" "$OUT/"; cp -r "$SRC/Content" "$OUT/"
ls -la "$OUT/Content" | head -20
python "$HERE/check_cache.py" "$OUT"
python "$HERE/check_paint.py" "$SRC" "$OUT"
