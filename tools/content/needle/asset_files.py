"""Puts meshes and solid shapes into the content project's source: copies them, and writes the .model that ties them together."""
import json
import os
from asset_folder import AssetFolder

OLD = {"System.Runtime": "1.0.0.0", "VRage": "2.3.0.2210"}  # the version the makers' own .model files say
IN_THE_BLOCK = 0.125  # a block's middle lies on a corner of the 25 cm cells, its zero in the middle of one


class ModelFolder:
    """The folder of the content project a drive's models go to."""

    def __init__(self, files, made, materials):
        self.files, self.made, self.materials = files, made, materials  # files: where to; made: where Blender left its files; materials: name -> id

    def _copy(self, file):
        return self.files.copy(os.path.join(self.made, file))

    def model(self, name, levels, collision=None, moved=True, settings=None):
        """levels: per level the .fbx file and the materials it uses. Gives back the model's id as definitions name it."""
        v = lambda x: {"X": x, "Y": x, "Z": x}
        geometry = [{"AssetReference": self._copy(file), "UsedMaterials": used,
                     "Transformations": {"Translation": v(IN_THE_BLOCK if moved and i == 0 else 0), "Rotation": v(0), "Scale": 1}} for i, (file, used) in enumerate(levels)]
        if collision:
            self._copy(collision.replace(".gltf", ".bin"))
        used = sorted({m for _, materials in levels for m in materials})
        return "{G}" + self.files.write(name + ".model", "VRage:Keen.VRage.ContentPipeline.Models.ModelAssetData", {
            "MaterialAssignments": [{"MaterialName": m, "MaterialReference": self.materials[m]} for m in used], "MaterialStateOverrides": [], "GeometryAssets": geometry,
            "SnapToGrid": False, "SuggestedModelSize": None,
            "CollisionShapesAsset": {"AssetReference": self._copy(collision) if collision else None, "GroupsByFracture": [], "GeneratePreciseCollider": True}}, settings, OLD)


class NeedleDrive(ModelFolder):
    """The Needle's models in the content project. Everything a definition has to know about them comes from here."""

    def __init__(self, folder):
        made = os.path.join(os.path.dirname(os.path.abspath(__file__)), "made")
        with open(os.path.join(made, "meshes.json"), encoding="utf-8") as f:
            about = json.load(f)
        super().__init__(AssetFolder(folder, "needle"), made, about["materials"])
        self.places, self.rings, self._levels = about["places"], about["rings"], about["meshes"]
        self.whole = self._drive("Needle_Whole", "Needle_Whole_Collision.gltf")
        self.broken = self._drive("Needle_Broken", "Needle_Broken_Collision.gltf")
        self.dented = self._drive("Needle_Dented", "Needle_Whole_Collision.gltf")
        self.broken_parts = list(dict.fromkeys(part for level in self._levels["Needle_Broken"] for part in level["parts"]))
        self.dented_rings = sorted({part for level in self._levels["Needle_Dented"] for part in level["parts"] if part.startswith("Rings-")})

    def _drive(self, name, collision=None, moved=True):
        return self.model(name, [(level["file"], level["materials"]) for level in self._levels[name]], collision, moved)

    def moving(self, name):
        """A moving part's model: its middle is its own zero, and it has no solid shape."""
        return self._drive(name, None, False)
