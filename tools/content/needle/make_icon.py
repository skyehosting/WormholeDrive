"""Draws the build menu's picture of the drive: blender -b --factory-startup -P make_icon.py -- <folder>. 200 x 200, clear background."""
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
import blender_mesh as mesh
from drive import AXIS, CHROME, DARK, DULL, BRUSHED, GLOW, LAMP, PAINT, RUBBER, SCREEN, Body, resting_rings

LOOKS = {PAINT: ((.42, .45, .48), .3, .5), DARK: ((.06, .065, .075), .4, .45), DULL: ((.2, .21, .22), .8, .45), BRUSHED: ((.45, .47, .5), .9, .3), CHROME: ((.8, .82, .85), 1, .15), RUBBER: ((.02, .02, .02), 0, .8)}
GLOWS = {GLOW: ((.5, .78, 1), 12), LAMP: ((.1, 1, .35), 8), SCREEN: ((.05, .5, .8), 3)}


def look(name, colour, metal=0.0, rough=0.5, glow=0.0):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name); material.use_nodes = True
    into = material.node_tree.nodes["Principled BSDF"].inputs
    into["Base Color"].default_value = into["Emission Color"].default_value = (*colour, 1)
    into["Metallic"].default_value, into["Roughness"].default_value, into["Emission Strength"].default_value = metal, rough, glow


def aim(thing, at):
    thing.location = Vector(mesh.to_blender([at])[0]); thing.rotation_euler = (-thing.location).to_track_quat("-Z", "Y").to_euler(); bpy.context.scene.collection.objects.link(thing)


mesh.clear(); mesh.make_object("drive", Body(0).solids() + resting_rings(0))
for name, (colour, metal, rough) in LOOKS.items():
    look(name, colour, metal, rough)
for name, (colour, glow) in GLOWS.items():
    look(name, colour, glow=glow)
for i, (at, watts) in enumerate((((-9, 9, -8), 2600), ((-8, -4, 9), 900), ((9, 8, 5), 900))):
    lamp = bpy.data.lights.new(f"lamp{i}", "AREA"); lamp.energy, lamp.size = watts, 5; aim(bpy.data.objects.new(lamp.name, lamp), at)
camera = bpy.data.cameras.new("camera"); camera.type, camera.ortho_scale = "ORTHO", 10.6
eye = bpy.data.objects.new("camera", camera); aim(eye, (-12, 6.5, -8.5)); scene = bpy.context.scene; scene.camera = eye
scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"; scene.cycles.samples = 128; scene.cycles.use_denoising = True
scene.render.film_transparent = True; scene.render.resolution_x = scene.render.resolution_y = 200; scene.render.image_settings.color_mode = "RGBA"
world = bpy.data.worlds.new("world"); scene.world = world; world.use_nodes = True; world.node_tree.nodes["Background"].inputs[0].default_value = (.1, .11, .13, 1)
scene.render.filepath = os.path.join(sys.argv[sys.argv.index("--") + 1], "WormholeDrive_Icon.png"); bpy.ops.render.render(write_still=True)
print("DONE icon")
