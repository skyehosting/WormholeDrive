"""Pictures of our models as the game's own files hold them: what contentcheck read out of the built .vrm (WORMHOLE_MODEL_EXPORT=folder), in the surfaces of the content project.
blender -b --factory-startup -P show_built.py -- <that folder> <surfaces> <picture> <model_level[@x/y/z][#hue/saturation/brightness],...> <view> [samples] [width] [Off|Ready|Active|Recharging: which of the content's own lights it wears]
Without a colour each drive has the one it comes in."""
import json
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "../needle")]
import bpy
import numpy as np
from mathutils import Vector
import blender_mesh as mesh
from game_look import GameLook
from line_up import DRIVES
from ship_colour import ShipColour

MIDDLE = .125      # a block's middle on the grid
VIEWS = {"hero": (-1.18, .98, -2.05), "heroR": (1.30, .85, -1.95), "back": (1.45, .95, 1.90), "nose": (-.12, .16, -2.5), "side": (-2.5, .22, -.18), "tail": (.12, .16, 2.5), "top": (-.55, 2.35, -.75), "under": (-1.05, -1.15, -1.75)}
LAMPS = (((-5, 11, -5), 1500, 7), ((10, 5, -8), 560, 4), ((12, 6, 4), 620, 6), ((-11, 2.5, 5), 520, 6), ((-4, 1.2, -12), 240, 5), ((-5, 5, 11), 400, 5))


def way(packed):
    """Directions as the game packs them (Packing.hlsli, UnpackNormal): x and y in fifteen bits each, and over x whether z is above nought."""
    x, y = np.frombuffer(packed, "<u2").reshape(-1, 2).T.astype("i4"); a, b = (x & 32767) / 32767 * 2 - 1, (y & 32767) / 32767 * 2 - 1
    return np.stack([a, b, np.where(x > 32767, 1, -1) * np.sqrt(np.clip(1 - a * a - b * b, 0, 1))], 1)


class BuiltModel:
    """One level of one built model."""

    def __init__(self, folder, name):
        with open(os.path.join(folder, name + ".json"), encoding="utf-8") as f:
            about = json.load(f)
        with open(os.path.join(folder, name + ".bin"), "rb") as f:
            n = about["corners"]; self._places = np.frombuffer(f.read(12 * n), "<f4").reshape(n, 3); self._normals = way(f.read(4 * n)); self.tangents = f.read(4 * n)
            self._uv = np.frombuffer(f.read(4 * n), "<f2").reshape(n, 2); self._index = np.frombuffer(f.read(), "<i4").reshape(-1, 3)[:, ::-1]     # (the game goes round a face the other way)
        self._name, self._parts = name, about["parts"]

    def put(self, look, colour, at, way_=np.eye(3), middle=MIDDLE):
        """Into the scene, turned by way_ and moved by at, in the surfaces it names on a block of that colour. middle: where its own is in the file."""
        places = mesh.to_blender(((self._places - middle) @ way_.T + np.array(at)).tolist()); data = bpy.data.meshes.new(self._name); data.from_pydata(np.asarray(places).tolist(), [], self._index.tolist())
        uv = data.uv_layers.new(name="UVMap"); corner = self._index.reshape(-1); flat = self._uv[corner].astype("f4").copy(); flat[:, 1] = 1 - flat[:, 1]; uv.data.foreach_set("uv", flat.reshape(-1))
        slots, which = {}, []
        for part in self._parts:
            k = slots.setdefault(part["material"], len(slots)); which += [k] * (part["indices"] // 3)
        for asset in slots:
            data.materials.append(look.material(asset, colour))
        data.polygons.foreach_set("material_index", which); data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
        normals = np.asarray(mesh.to_blender((self._normals @ way_.T).tolist())); data.normals_split_custom_set_from_vertices(normals.tolist())
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(self._name, data)); return self._places.max(0) - self._places.min(0)


class Worn(GameLook):
    """With the drive's lights in the colour of a state, as the plugin hangs them in where its own shader can't be used."""

    def __init__(self, surfaces, lamp):
        super().__init__(surfaces); name = lambda state: next(a for a, path in self._files.items() if path.endswith(f"VesperLight{state}.def")); self._instead = {name("Off"): name(lamp)}

    def material(self, asset, colour=None): return super().material(self._instead.get(asset, asset), colour)


def put_parts(folder, look, colour, drive, level, at, open_):
    """What of a drive (DriveModel) moves, where it is on the whole drive while it works; open_: how far armour is open."""
    for whole in drive.moving:
        for place in whole.places:
            way_, there = whole.opened(place, open_)
            for p in whole.with_riders():
                BuiltModel(folder, f"{drive.name}_{p.model}_{min(level, drive.part_levels(p.model) - 1)}").put(look, colour, np.array(at) + there, way_, 0)


def aim(thing, at, to=(0, 0, 0)):
    a, b = (Vector(mesh.to_blender([p])[0]) for p in (at, to)); thing.location = a; thing.rotation_euler = (b - a).to_track_quat("-Z", "Y").to_euler(); bpy.context.scene.collection.objects.link(thing)


def main(folder, surfaces, picture, models, view, samples="64", width="1400", lamp="Off"):
    mesh.clear(); look = Worn(surfaces, lamp); size = np.zeros(3); places = []; drives = {d.name: d for d in (make() for make in DRIVES)}
    for one in models.split(","):
        one, _, colour = one.partition("#"); name, _, at = one.partition("@"); at = [float(v) for v in at.split("/")] if at else (0, 0, 0); places.append(at); drive, which, level = name.split("_"); drive = drives[drive]
        colour = ShipColour(*(float(v) for v in colour.split("/"))) if colour else drive.layer.colour; size = np.maximum(size, BuiltModel(folder, name).put(look, colour, at))
        if which == "Whole" and int(level) < 3:
            put_parts(folder, look, colour, drive, int(level), at, lamp == "Active")
    k = max(size) / 5; middle = np.mean(places, 0); far = 1 + np.ptp(np.array(places), 0).max() / max(size) * .62; scene = bpy.context.scene
    for i, (at, watts, wide) in enumerate(LAMPS):
        lamp = bpy.data.lights.new(f"lamp{i}", "AREA"); lamp.shape, lamp.energy, lamp.size = "DISK", watts * (k * far) ** 2, wide * k * far; o = bpy.data.objects.new(lamp.name, lamp); aim(o, [v * k * far for v in at]); o.visible_glossy = at[2] > -6
    lens = bpy.data.cameras.new("camera"); lens.lens = 50; eye = bpy.data.objects.new("camera", lens)
    if view.startswith("close:"):
        q = [float(v) for v in view[6:].split("/")]; aim(eye, q[:3], q[3:6])
    else:
        aim(eye, [m + v * max(size) * far for m, v in zip(middle, VIEWS[view])], middle)
    scene.camera = eye; floor = bpy.data.meshes.new("floor"); y, g = -size[1] / 2 - .01, 80; floor.from_pydata(np.asarray(mesh.to_blender([(-g, y, -g), (g, y, -g), (g, y, g), (-g, y, g)])).tolist(), [], [(3, 2, 1, 0)]); ground = bpy.data.materials.new("Floor"); ground.use_nodes = True
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.085, .085, .078, 1); floor.materials.append(ground); view != "under" and scene.collection.objects.link(bpy.data.objects.new("floor", floor))
    world = bpy.data.worlds.new("world"); scene.world = world; world.use_nodes = True; world.node_tree.nodes["Background"].inputs[0].default_value = (.04, .042, .04, 1)
    scene.render.engine = "CYCLES"; scene.cycles.samples, scene.cycles.use_denoising = int(samples), True; scene.view_settings.view_transform, scene.view_settings.look, scene.view_settings.exposure = "AgX", "AgX - Medium High Contrast", .35
    if os.environ.get("DRIVE_GPU") == "1":
        about = bpy.context.preferences.addons["cycles"].preferences; about.compute_device_type = "CUDA"; about.get_devices(); scene.cycles.device = "GPU"
        for d in about.devices:
            d.use = d.type == "CUDA"
    scene.render.resolution_x = int(width); scene.render.resolution_y = int(int(width) * .5625); scene.render.filepath = picture; bpy.ops.render.render(write_still=True); print("DONE", picture)


main(*sys.argv[sys.argv.index("--") + 1:])
