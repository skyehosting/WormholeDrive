"""Makes every mesh of the Needle drive: blender -b --factory-startup -P make_needle.py -- <folder for the files>

Leaves .fbx files and meshes.json (what is in each: levels, materials, mesh parts), which make_content.py builds on."""
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_mesh as mesh
from breaking import CORNERS, MEETING, dented, in_pieces
from solids import Solid, box
from drive import AXIS, X, Y, MATERIALS, PAINT, RING_PIECES, RING_SIZES, SLIDE, STATIONS, Body, Ring, resting_rings, terminal_places

OUT = sys.argv[sys.argv.index("--") + 1]
made = {}


def save(name, level, solids, grouped=False):
    """grouped: mesh parts are named after their breaking piece, Fracture_01-Chrome; otherwise after the material alone."""
    mesh.clear(); groups = {}
    for s in solids:
        if s.piece and s.piece != "Rings" and s.material.startswith("Emissive"):
            s.kind = "Hide"
        group = (s.piece + ("_" + s.kind if s.kind else "")) if grouped and s.piece else ""
        groups.setdefault((group, s.section or ""), []).append(s)
    names = {g for g, _ in groups}
    for (group, section), members in sorted(groups.items()):
        about = {"Group": group} if group else {}
        if section:
            about["SECTION"] = section
        if group and "_" not in group[9:]:  # the piece itself says which groups fall with it
            about["ColliderMeshGroups"] = "|".join(g for g in (group, *(f"{group}_{k}" for k in ("Frame", "Hide", "Support"))) if g in names)
        mesh.make_object((group or "Whole") + ("_" + section if section else ""), members, about)
    file = f"{name}_LOD{level}.fbx"; mesh.save_fbx(os.path.join(OUT, file))
    parts = sorted({(g + "-" if g else "") + s.material for (g, _), members in groups.items() for s in members})
    made.setdefault(name, []).append({"file": file, "triangles": mesh.triangles(), "materials": sorted({s.material for s in solids}), "parts": parts})
    print("MADE", file, made[name][-1]["triangles"], "triangles", len(parts), "parts")


def one_colour(solids):
    for s in solids:
        s.material = PAINT
    return solids


def for_dented(solids, rings):
    """Needle and machine stand still like the rest; the five rings are one group of their own, hidden while the moving ones run."""
    for s in solids:
        s.piece = None
    for s in rings:
        s.piece, s.kind = "Rings", ""
    return solids + rings


def far_pieces():
    """The broken drive from far away: for each corner piece the three outside faces it has."""
    out = []
    for signs, name in CORNERS.items():
        ends = [(m, s * e) for m, s, e in zip(MEETING, signs, (X, Y, Y))]
        whole = box(*sorted(ends[0]), *sorted(ends[1]), *sorted(ends[2]), PAINT)
        outside = [f for f in whole.faces if any(all(abs(whole.verts[i][axis] - ends[axis][1]) < 1e-6 for i in f) for axis in range(3))]
        out.append(Solid(whole.verts, outside, PAINT).of_piece(name))
    return out


os.makedirs(OUT, exist_ok=True)
for level in range(5):
    save("Needle_Whole", level, Body(level).solids())
for level in range(4):
    save("Needle_Dented", level, for_dented(dented(Body(level).solids(), 0.075, (2.6, None, None, None)[level]), resting_rings(3 if level else 1)), grouped=True)
save("Needle_Dented", 4, Body(4).solids())
for level in range(4):
    pieces = in_pieces(Body(level).solids(), wounds=level < 2) + resting_rings(level + 1)
    save("Needle_Broken", level, one_colour(pieces) if level == 3 else pieces, grouped=True)
save("Needle_Broken", 4, far_pieces(), grouped=True)
for level, shown in enumerate((0, 2, 3)):
    save("Needle_Carriage", level, Ring("Medium", shown).carriage())
for level in range(4):
    for size in Ring.INSIDE:
        save("Needle_Rotor" + size, level, Ring(size, level).rotor())
with open(os.path.join(OUT, "meshes.json"), "w", newline="\n") as f:
    rings = [{"at": [float(AXIS[0]), 0.0, z - SLIDE / 2], "slide": SLIDE, "rotor": "Needle_Rotor" + size, "piece": piece} for z, size, piece in zip(STATIONS, RING_SIZES, RING_PIECES)]
    json.dump({"materials": MATERIALS, "places": terminal_places(), "rings": rings, "meshes": made}, f, indent=1)
print("DONE")
