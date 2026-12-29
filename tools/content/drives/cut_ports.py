"""Takes one port face out of the game's own conveyor models (Mod SDK on this PC) -> ports.json: large 1.5 m, small 0.5 m; a, b along the face, n = 0 at the block's surface, inwards negative.
The makers' mesh is not kept in this repo: it is cut anew for every build.
blender -b -P cut_ports.py -- <folder>/ports.json"""
import json, sys, bpy
S = "C:/Program Files (x86)/Steam/steamapps/common/Space Engineers 2 - Mod SDK/GameData/Vanilla/Assets/Blocks/Conveyors/"; out = {}
# (their small one has a crack along its middle, a fiftieth of a millimetre wide: what lies that near the middle is put on it)
# file, (a, b, n) from blender's x, y, z, height of the surface, half width, how deep the collar is kept
for name, path, turn, top, half, deep in (("large", "ConveyorSlice/150/Models/NonFractured/LargeConveyorSlice_LOD0.fbx", lambda p: (-p.x, p.z, p.y), .125, .75, .055), ("small", "ConveyorJunctionNode/50/Models/NonFractured/SmallConveyorJunctionNode_LOD0.fbx", lambda p: (p.x, p.y, p.z), .25, .25, .030)):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=S + path); bpy.context.view_layer.update(); verts, faces, uvs, mats, count = [], [], [], [], {}
    for o in bpy.data.objects:
        if o.type != "MESH" or "ecal" in o.name: continue
        me = o.data; w = o.matrix_world; flip = w.determinant() < 0; q = [[0 if abs(c) < 2e-5 else c for c in turn(w @ v.co)] for v in me.vertices]; uv = me.uv_layers.active.data; new = {}
        for f in me.polygons:
            m = me.materials[f.material_index].name.split(".")[0]; p = [q[i] for i in f.vertices]
            cover = m in ("ConveyorsAtlas", "PaintedMetalYellow"); lowest = min(v[2] for v in p) - top
            if m.startswith("Atlas") or lowest < (-.11 if cover else -deep) or max(max(abs(v[0]), abs(v[1])) for v in p) > half + .002: continue
            ids = list(f.vertices); us = [tuple(round(c, 5) for c in uv[l].uv) for l in f.loop_indices]
            if flip: ids.reverse(); us.reverse()
            for i in ids:
                if i not in new: new[i] = len(verts); verts.append([round(q[i][0], 5), round(q[i][1], 5), round(q[i][2] - top, 5)])
            faces.append([new[i] for i in ids]); uvs.append(us); mats.append(m); count[m] = count.get(m, 0) + len(ids) - 2
    out[name] = {"verts": verts, "faces": faces, "uv": uvs, "mats": mats}; print("PORT", name, count, [round(min(v[i] for v in verts), 3) for i in range(3)], [round(max(v[i] for v in verts), 3) for i in range(3)])
json.dump(out, open(sys.argv[-1], "w"))
