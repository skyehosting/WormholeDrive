"""The models of one drive in the content project: the meshes Blender made, their solid shapes, and what definitions have to know about both."""
import os
import re
from itertools import product
import numpy as np
from asset_folder import AssetFolder
from model_groups import LIES
from needle.asset_files import ModelFolder
from collision import write_collision

# Keen's builder holds a block of this size to fewer triangles, materials and mesh parts than our designs have. Its makers lift that,
# model by model, for 61 of their own; so do we, and pay with levels of detail that change early.
LIFTED = ("VRage:Keen.VRage.ContentPipeline.Models.ModelAssetSettings", {f"Unlock{limit}Limits": True for limit in ("LOD0Triangle", "AllLODTriangle", "HigherLODMaterial", "Material", "MeshPart")})


class DriveFiles(ModelFolder):
    def __init__(self, folder, drive, made, meshes, materials):
        """made: the folder make_models.py wrote to; meshes: its list of what is in it. materials: name -> id."""
        super().__init__(AssetFolder(folder, "drives/" + drive.name), made, materials)
        self._drive, self._meshes = drive, meshes; box = drive.pieces.whole() + drive.pieces.mount_helpers(drive.mounts, up_to=drive.walls)
        write_collision(os.path.join(made, drive.name + "_Whole_Collision.gltf"), box); write_collision(os.path.join(made, drive.name + "_Broken_Collision.gltf"), drive.pieces.bodies())
        self.whole, self.dented, self.broken = self._look("Whole", "Whole"), self._look("Dented", "Whole"), self._look("Broken", "Broken")
        self.parts = self._parts("Broken"); moving = tuple(drive.pieces.moved.values())
        self.resting = [p for p in self.parts if p.startswith(moving) or f"_{LIES}-" in p] + [p for p in self._parts("Dented") if p.startswith("Moving")]   # stand where they are while the moving ones are away

    def _look(self, look, solid):
        name = f"{self._drive.name}_{look}"
        return self.model(name, self._levels(name), f"{self._drive.name}_{solid}_Collision.gltf", settings=LIFTED)

    def _levels(self, name): return [(level["file"], level["materials"]) for level in self._meshes[name]]
    def _parts(self, look): return list(dict.fromkeys(p for level in self._meshes[f"{self._drive.name}_{look}"] for p in level["parts"]))

    def moving(self, part):
        """A moving part's model: its middle is its own zero, and it has no solid shape. One that takes paint is drawn as a block is, and
        the game wants a shape of every model of those: it gets a box, which nothing uses, as the part has no physics of its own."""
        name, box = f"{self._drive.name}_{part}", None
        if self._drive.takes_paint(part):
            corners = np.concatenate([s.verts for s in self._drive.part(part, 0)]); box = name + "_Collision.gltf"
            write_collision(os.path.join(self.made, box), [("Whole", list(product(*zip(corners.min(0), corners.max(0)))))])
        return self.model(name, self._levels(name), box, moved=False, settings=LIFTED)

    def icon(self):
        return self.files.copy(os.path.join(self.made, self._drive.name + "_Icon.png"))
