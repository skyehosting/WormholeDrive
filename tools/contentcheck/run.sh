# Loads the game's content and ours through the game's own code, with content validation on, and the plugin's types
# known the way the game knows them. Does not start the game. Writes its own throwaway user folder under obj\.
#   bash run.sh
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$HERE/../.."
cd "$HERE" && dotnet build -c Release -v q --nologo 2>&1 | grep -E " error " | sort -u | head; [ "${PIPESTATUS[0]}" = 0 ] || { echo "FAIL|contentcheck itself does not build"; exit 1; }
EXE=$(find "$HERE/bin" -name contentcheck.exe | head -1); DATA="$ROOT/obj/contentcheck-userdata"; mkdir -p "$DATA"; rm -f "$DATA"/Temp/Logs/*.log   # (so that the log looked at below is this run's)
timeout 300 "$EXE" "$(cygpath -w "$DATA")" "$(cygpath -w "$ROOT/bin/Release/WormholeDrive.dll")" "$(cygpath -w "$ROOT/WormholeContent/WormholeDrive.vrgproj")" > "$ROOT/obj/contentcheck.txt" 2>&1
grep -v "^   at\|^---\|^  JD " "$ROOT/obj/contentcheck.txt" | cut -c1-400 | head -1000
L=$(find "$DATA" -name "*.log" | xargs ls -t 2>/dev/null | head -1); [ -n "$L" ] || { echo "FAIL|the game's own code left no log, so nobody knows what it had to say of our content"; exit 1; }
grep -a -B1 -A3 "Error:" "$L" | cut -c1-400 | head -40
# What the game itself finds wrong stands in its log and nowhere else: a file that isn't as it was built (its "corrupted file" dialog), a block with a storage that nobody may use, a definition it won't take.
WRONG=$(grep -aE "Failed to validate|BlockPermissionsComponent|During definition validation" "$L" | cut -c1-400 | head -20); [ -z "$WRONG" ] || { sed 's/^/FAIL|the game finds: /' <<< "$WRONG"; exit 1; }
! grep -qE "FAIL\||^FATAL" "$ROOT/obj/contentcheck.txt"
