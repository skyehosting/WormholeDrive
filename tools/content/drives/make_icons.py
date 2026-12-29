"""Draws the build menu's picture of each drive, as the game shows it when it is ready and in the colour it comes in: blender -b --factory-startup -P make_icons.py -- <surfaces> <folder> [drive ...]. 200 x 200, clear background."""
import json
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "../needle")]
import bpy
from mathutils import Vector
import blender_mesh as mesh
from game_look import GameLook
from line_up import DRIVES

surfaces, out, *only = sys.argv[sys.argv.index("--") + 1:]
with open(os.path.join(surfaces, "ids.json"), encoding="utf-8") as f:
    ids = json.load(f)
ids["VesperLight"] = ids["VesperLightReady"]
VIEW = (-1.18, .98, -2.05)      # as in the designs' own pictures


def aim(thing, at):
    thing.location = Vector(mesh.to_blender([at])[0]); thing.rotation_euler = (-thing.location).to_track_quat("-Z", "Y").to_euler(); bpy.context.scene.collection.objects.link(thing)


def draw(drive):
    mesh.clear(); look = GameLook(surfaces); mesh.make_object("drive", drive.solids(0) + drive.resting(0)); o = bpy.data.objects["drive"]
    for slot in o.material_slots:
        slot.material = look.material(ids[slot.material.name], drive.layer.colour)
    k = max(drive.size)
    for i, (at, watts, wide) in enumerate((((-5, 11, -5), 1500, 7), ((10, 5, -8), 560, 4), ((-4, 1.2, -12), 300, 5), ((-11, 2.5, 5), 520, 6))):
        lamp = bpy.data.lights.new(f"lamp{i}", "AREA"); lamp.energy, lamp.size = watts * k * k / 25, wide * k / 5; aim(bpy.data.objects.new(lamp.name, lamp), [v * k / 5 for v in at])
    camera = bpy.data.cameras.new("camera"); camera.type = "ORTHO"; eye = bpy.data.objects.new("camera", camera); aim(eye, [v * k * 2 for v in VIEW]); scene = bpy.context.scene; scene.camera = eye
    turn = eye.rotation_euler.to_matrix().transposed(); seen = [turn @ v.co for v in o.data.vertices]; camera.ortho_scale = 2.08 * max(abs(v[i]) for v in seen for i in (0, 1))
    scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"; scene.cycles.samples = 96; scene.cycles.use_denoising = True; scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 200; scene.render.image_settings.color_mode = "RGBA"
    world = bpy.data.worlds.new("world"); scene.world = world; world.use_nodes = True; world.node_tree.nodes["Background"].inputs[0].default_value = (.12, .125, .13, 1)
    scene.render.filepath = os.path.join(out, drive.name + "_Icon.png"); bpy.ops.render.render(write_still=True); print("MADE", drive.name, "icon")


for drive in (d() for d in DRIVES):
    if not only or drive.name in only:
        draw(drive)
print("DONE icons")
