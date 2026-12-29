"""Looks at every material our own drives wear, ours and the game's, in the built textures: only the paint of a drive's one layer (drives/paint_layer.py) may take the colour a player
gives a block, and a drive that takes it nearby must take it far away too. python check_paint.py <content source> <built content>"""
import glob
import json
import os
import sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.join(HERE, "drives"), os.path.join(HERE, "needle")]
from paints import SHIP, STOCK

GAME = "C:/Program Files (x86)/Steam/steamapps/common"
GAME_RECIPES, GAME_BUILT = GAME + "/Space Engineers 2 - Mod SDK/GameData/Vanilla/Assets/BlockMaterials", GAME + "/SpaceEngineers2/GameData/Vanilla/Content/BlockMaterials"
TAKES = "Ship", "Far"                   # how the names of what takes paint end
STRAY = 4                               # of 255: what the packing of a texture may leave where it had nought


class Masks:
    """How far a material takes a block's colour: the blue of its extensions texture."""

    def __init__(self, recipes, built):
        self._files, self._built = {}, {}
        for path in (p for f in recipes for p in glob.glob(os.path.join(f, "**/*.meta"), recursive=True) if len(p) < 260):
            self._files[self._read(path)["AssetID"]] = path[:-5]
        for path in (p for f in built for p in glob.glob(os.path.join(f, "**/*_add.dds"), recursive=True)):
            self._built[os.path.basename(path)[:-4]] = path
        self.ids = {os.path.splitext(os.path.basename(p))[0]: i for i, p in self._files.items() if p.endswith(".def")}

    @staticmethod
    def _read(path):
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)["$Value"]

    def model_of(self, definition): return os.path.splitext(os.path.basename(self._files[self._read(definition)["Model"][3:]]))[0]

    def most(self, material):
        recipe = self._read(self._files[material]).get("ExtensionsTexture")
        return int(np.asarray(Image.open(self._built[os.path.splitext(os.path.basename(self._files[recipe[3:]]))[0]]).convert("RGBA"))[..., 2].max()) if recipe else 0


def main(source, built):
    masks, wrong, seen = Masks((GAME_RECIPES, os.path.join(source, "Assets")), (GAME_BUILT, os.path.join(built, "Content"))), set(), {}
    with open(os.path.join(HERE, "../../obj/DriveModels/meshes.json"), encoding="utf-8") as f:
        meshes = json.load(f)["meshes"]
    for model, levels in meshes.items():
        for n, level in enumerate(levels):
            for m in level["materials"]:
                if m not in seen:
                    seen[m] = masks.most(STOCK.get(m) or masks.ids.get(m) or masks.ids[m + "Off"])
                    if seen[m] < 250 if m.endswith(TAKES) and m != "VesperShipSheet" else seen[m] > STRAY:
                        wrong.add(f"{m} takes a block's colour by {seen[m]} of 255")
                    if "Colorable" in m:
                        wrong.add(m + " is a lamp of the game's that takes a block's colour")
            if not model.endswith("_Whole"):
                continue
            on_it = [parts[n]["materials"] for name, parts in meshes.items() if name.startswith(model[:-5]) and len(parts) > n and not name.endswith(("_Dented", "_Broken"))]
            if not any(m.endswith(TAKES) for of_one in on_it for m in of_one):      # (some wear it on what moves)
                wrong.add(f"level {n} of {model} has nothing that takes a colour")
    follow = 0
    for path in glob.glob(os.path.join(source, "Assets/Blocks/WormholeDrive/*_Composite.def")):      # what hangs on a drive and moves
        model = masks.model_of(path[:-len("_Composite.def")] + "_Model.def")
        if model not in meshes:
            continue
        with open(path, encoding="utf-8-sig") as f:
            follows = "BlockSubpartRenderComponent" in f.read()
        follow += follows
        if follows != any(m.endswith(SHIP) for level in meshes[model] for m in level["materials"]):
            wrong.add(f"{os.path.basename(path)[:-14]} {'follows' if follows else 'does not follow'} the colour of its block")
    print("\n".join("FAILED: " + w for w in sorted(wrong)) if wrong else f"PAINT OK {len(seen)} materials, a block's colour goes to {', '.join(sorted(m for m in seen if seen[m] > STRAY))} and to nothing else; {follow} parts that move follow it"); return bool(wrong)


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
