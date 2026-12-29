# Makes what our own drives are built from, into obj/ (not kept in the repo: the conveyor ports are cut from the makers' own mesh in the
# Mod SDK): the pictures on them, the ports, every mesh and the icons. Only when something changed since the last time. About five minutes with Blender.
#   bash tools/content/drives/build_drives.sh
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"; W="$(cygpath -m "$HERE")"; OUT="$HERE/../../../obj"; mkdir -p "$OUT"; O="$(cygpath -m "$(cd "$OUT" && pwd)")"
BLENDER="${BLENDER:-C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe}"
# (Not from the two that only write definitions. And whatever line ends git has given the files here: they are the same files.)
fresh() { for one in "$HERE"/*.py "$HERE"/../needle/{solids,blender_mesh}.py; do case "$one" in */drive_block.py | */ice_storage.py) ;; *) cat "$one" ;; esac; done | tr -d '\r' | sha256sum | cut -c1-32; }
NOW="$(fresh)"; [ "$(cat "$OUT/DriveModels/made_from" 2>/dev/null)" = "$NOW" ] && { echo "drives unchanged"; exit 0; }
# (LOG: where it writes, when several run at once.)
blender() { local log="$OUT/${LOG:-blender}.log"; timeout 900 nice -n 10 "$BLENDER" -b --factory-startup --python-exit-code 1 -t 6 -P "$W/$1" -- "${@:2}" > "$log" 2>&1 || true; grep -aE "^MADE|^DONE|^TOUCH|Error|error|line [0-9]+" "$log" || true; grep -aq "^DONE\|^PORT" "$log" && ! grep -aq "script failed" "$log"; }
rm -rf "$OUT/DriveModels"; mkdir -p "$OUT/DriveParts"
python -B "$HERE/textures.py" "$O/DriveParts"
python -B "$HERE/blade_picture.py" "$O/DriveParts"
python -B "$HERE/proto_pictures.py" "$O/DriveParts"
python -B "$HERE/paint_labels.py" "$O/DriveParts"
python -B "$HERE/site_pictures.py" "$O/DriveParts"
python -B "$HERE/screen_pictures.py" "$O/DriveParts"
blender cut_ports.py "$O/DriveParts/ports.json"
mkdir -p "$OUT/DriveModels"; SHARES=()
for i in 0 1 2 3; do LOG=blender$i blender make_models.py "$O/DriveModels" $i/4 & SHARES+=($!); done
LOG=blender_plates blender check_plates.py 1 & SHARES+=($!)
for share in "${SHARES[@]}"; do wait "$share" || { echo "FAILED: a share of the models, or plates that touch (obj/blender*.log)"; exit 1; }; done
python -B "$HERE/join_meshes.py" "$O/DriveModels"
rm -rf "$OUT/DriveSurfaces"; python -B "$HERE/surfaces.py" "$O/DriveParts" "$O/DriveModels" "$O/DriveSurfaces"
blender make_icons.py "$O/DriveSurfaces" "$O/DriveModels"
ls "$OUT"/DriveModels/*_Icon.png
echo "$NOW" > "$OUT/DriveModels/made_from"
