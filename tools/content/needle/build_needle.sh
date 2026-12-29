# Makes the Needle drive's files anew after a change to its shape: meshes, solid shapes and icon, into made/ (kept in the repo, so
# that building the content needs no Blender). Uses the processor only, at low priority. A minute or two.
#   bash tools/content/needle/build_needle.sh
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"; W="$(cygpath -m "$HERE")"
BLENDER="${BLENDER:-C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe}"
rm -rf "$HERE/made"; mkdir -p "$HERE/made"
for script in make_needle make_icon; do
  timeout 300 nice -n 10 "$BLENDER" -b --factory-startup --python-exit-code 1 -t 6 -P "$W/$script.py" -- "$W/made" 2>&1 | grep -aE "^MADE|^DONE|Error|error|line [0-9]+"
done
timeout 300 nice -n 10 python -B "$HERE/pieces.py" "$W/made"
