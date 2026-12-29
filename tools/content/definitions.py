"""Writes definitions of blocks, complete (not partial), into the content project's source. What every drive of ours needs is here;
which drives there are is said in block_defs.py."""
import json
import os
import re
import flat
from asset_folder import asset_id as G

CB = "Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks."
ANIMATION = "VRage:Keen.VRage.Core.Game.GameSystems.RigidAnimations."
CATEGORIES = "Game2:Keen.Game2.Simulation.StreamedUI.Categories."
COMPOSITE = "VRage:Keen.VRage.DCS.Definitions.EntityCompositeDefinitionObjectBuilder"
PREFAB = "VRage:Keen.VRage.Core.Game.Definitions.PrefabDefinitionObjectBuilder"
DRAWN_AS_BLOCK = "Game2:Keen.Game2.Client.WorldObjects.CubeBlocks.Render.BlockSubpartRenderComponent"
TERMINAL = "b15d441f-88d0-4722-a377-7adfd75579e7"
SLOT_BLOCK, SLOT_MODEL, SLOT_BREAK = "4f2bc5f9-6a6d-4347-a1eb-5937cbce6727", "d358358e-30b3-484a-b8b8-2e5568c7298b", "bc5652a0-1296-4040-adc3-a2b9c35d5afc"
REACTOR = "C:/Program Files (x86)/Steam/steamapps/common/SpaceEngineers2/GameData/Vanilla/Content/Blocks/Reactor/Reactor/750/Reactor750_BlockModelDefinition.def"
STALE = {"PreviewOnly", "DecalOverrideDefinition"}  # members old template files still carry; removed in 4.1.1
XYZ = lambda t: dict(zip("XYZW", t))


def unq(d): return {e["$Key"]: e["$Value"] for e in d} if isinstance(d, list) else {json.loads(k): v for k, v in d.items()}
def tags(slots): return [{"$Key": k, "$Value": x} for k, x in slots.items()]


def base(guid):
    """A definition of the game's own with everything it inherits, to be changed and written as ours."""
    v, _ = flat.flat(guid, []); return flat.clean(v)


def strip(v):
    if isinstance(v, dict): return {k: strip(x) for k, x in v.items() if k not in STALE}
    return [strip(x) for x in v] if isinstance(v, list) else v


def dummy(name, kind, pos, scale=(1, 1, 1), euler=(0, 0, 0), q=(0, 0, 0, 1), fr=None, section=True):
    """section: the model has a part of that name that lights up when looked at; without one the whole block does."""
    return {"Key": G("dummy" + name), "Value": {"Name": name, "Transform": {"Transform": {"Position": XYZ(pos), "Orientation": XYZ(q)}, "EulerHint": XYZ(euler)}, "Scale": XYZ(scale), "Type": kind,
            "SupportingFracture": ({"Id": fr} if fr else None), "HighlightSection": {"Id": name} if section else None}}


class BuildStages:
    """How a drive looks while it is built, from its broken model's parts: a bare frame first, then plates that turn from bare metal to paint."""

    METAL = {0.1: "d5d7f641-9756-4776-abb5-ffd52f2f80a8", 0.2: "9f97552e-a56c-4f5a-8c6c-3be96ab453f5", 0.3: "857c023a-0cbb-43e0-9af4-5ce18d9ab587", 0.5333: "f49fee87-8abf-4faf-89d1-d49b9ef46a0b", 0.7667: "851d4d6e-9ec8-467f-87a5-06ef06e97336"}

    def __init__(self):
        with open(REACTOR, encoding="utf-8-sig") as f:
            stages = json.load(f)["$Value"]["BuildProgressModels"]
        used = lambda stage, start: next(d["Value"]["SetMaterial"] for d in stages[stage]["Value"]["PartChanges"]["_data"] if (d["Value"]["SetMaterial"] or "").startswith(start))
        self._bare, self._frame, self._frame_done = used(0, "2a8225c1"), used(0, "4050183d"), used(3, "0c3be477")

    @staticmethod
    def suffix(part):
        m = re.match(r"Fracture_\d\d(_[A-Za-z]+)?-(.*)", part); return m.group(1) or "", m.group(2).replace("_Subpart", "")

    @staticmethod
    def _change(part, stage, show=None, material=None):
        return {"Key": G(f"{stage}{part}{show}{material}"), "Value": {"MeshPart": part, "ShowPart": show, "SetMaterial": material, "ResetToSkinMaterial": False, "ApplyOnlyWhenDamaged": False}}

    def of(self, parts, skin, body, broken, torn):
        """skin: materials that are bare metal first; torn: hide wounds while it is only a frame."""
        change, suffix = self._change, self.suffix; shell = [n for n in parts if suffix(n)[0] in ("", "_Lies") and suffix(n)[1] in skin]; frame = [n for n in parts if suffix(n)[0] == "_Support"]
        stages = [(0, broken, [change(n, 0, False) for n in parts if suffix(n)[0] == "_Hide" or suffix(n)[1] == "FracturedMaterial01" and torn] + [change(n, 0, None, self._bare) for n in shell] + [change(n, 0, None, self._frame) for n in frame])]
        for built, m in self.METAL.items():
            stages.append((built, None, [change(n, built, None, m) for n in shell] + ([change(n, built, None, self._frame_done) for n in frame] if built == 0.3 else [])))
        return [{"Key": G("stage%s" % built), "Value": {"BuildRatioLowerBound": built, "Model": m, "PartChanges": {"_data": c}}} for built, m, c in stages + [(1, body, [])]]


class DefinitionFolder:
    """The folder of the content project our definitions go to; each has the id its name always had."""

    def __init__(self, folder, costs, menu):
        self.folder, self._costs, self._menu, self.count = folder, costs, menu, 0   # costs: recipes.json; menu: the part of the build menu our drives are in
        os.makedirs(folder, exist_ok=True)

    def write(self, name, typ, val):
        val = {"Guid": G(name), **{k: v for k, v in val.items() if k != "Guid"}}; bundles = {"System.Runtime": "1.0.0.0", "VRage": "4.1.1.97"}; text = json.dumps(val)
        if "Game2:" in text or typ.startswith("Game2:"): bundles["Game2"] = "4.1.1.97"
        if "WormholeDrive:" in text or typ.startswith("WormholeDrive:"): bundles["WormholeDrive"] = "1.0.0.0"
        path = os.path.join(self.folder, name + ".def")
        self._save(path, {"$Bundles": dict(sorted(bundles.items())), "$Type": typ, "$Value": val})
        self._save(path + ".meta", {"$Bundles": {"System.Runtime": "1.0.0.0", "VRage": "4.1.1.97"}, "$Type": "VRage:Keen.VRage.ContentPipeline.Metafiles.MetaData", "$Value": {"AssetID": G(name), "InternalItems": []}})
        self.count += 1

    @staticmethod
    def _save(path, value):
        with open(path, "w", newline="\n") as f:
            json.dump(value, f, indent=2)

    def moving_part(self, name, model, anim, child=None, painted=False):
        """A part the game moves by itself while the drive works: model, movement (None: it only hangs there), composition and prefab. child: a prefab that rides on it.
        painted: it takes the colour of the block it hangs on. Most parts of the game's don't: only what is drawn as the rods of its pistons are."""
        looks = {"Model": model, "Dummies": [], "SubpartColliderOffset": dict(X=0, Y=0, Z=0)}
        if painted: self.write(name + "_Model", CB + "Models.BlockModelComponentDefinitionObjectBuilder", {**looks, "FractureModel": None, "DamagedModel": None, "BuildProgressModels": [], "DamagedReplacementModels": [], "FractureReplacementModels": []})
        else: self.write(name + "_Model", "VRage:Keen.VRage.Game.Components.Models.ModelComponentDefinitionObjectBuilder", looks)
        if anim: self.write(name + "_Movement", ANIMATION + anim[0] + "DefinitionObjectBuilder", anim[1])
        v = base("1297bc6b-92aa-430a-b702-195393d7f84e"); slots = unq(v["TagSlots"]); mover = G("slotMovement")
        for e in v["Components"]:
            if e["Key"] == slots["ModelComponent"]: e["Value"]["Definition"] = G(name + "_Model")
        if painted: self._follow_colour(v["Components"], slots)
        if anim: v["Components"].append({"Key": mover, "Value": {"Definition": G(name + "_Movement"), "Type": ANIMATION + anim[0] + "Component"}}); slots["RigidAnimationComponent"] = mover
        v["TagSlots"] = tags(slots); self.write(name + "_Composite", COMPOSITE, v)
        p = base("107bcdfc-f977-4486-b14a-6acb61fe0f03"); p["_entity"]["Definition"] = G(name + "_Composite")
        if anim: p["_entity"]["ObjectBuilders"].append({"Key": mover, "Value": None})
        if child:
            inside = next(o["Value"] for o in p["_entity"]["ObjectBuilders"] if o["Key"] == slots["HierarchyComponent"])
            inside["Children"] = [{"Key": G(name + "child"), "Value": {"$ObjectId": 0, **child["_entity"], "DebugName": "Rotor"}}]
        self.write(name, PREFAB, p); return p

    @staticmethod
    def _follow_colour(components, slots):
        """The two components of a part that differ, in the order a piston's rod has them: what draws it, then its model."""
        drawn = slots.pop("ModelRenderBaseComponent"); slots["BlockSubpartRenderComponent"] = drawn; kinds = {drawn: DRAWN_AS_BLOCK, slots["ModelComponent"]: CB + "Models.BlockModelComponent"}
        for e in components: e["Value"]["Type"] = kinds.get(e["Key"], e["Value"]["Type"])
        components.sort(key=lambda e: list(kinds).index(e["Key"]) + 1 if e["Key"] in kinds else 0)

    def own_group(self, name):
        """A group nobody sees in the menu, for one kind of block. A terminal shows the text of the first kind in the first group of a block's kind:
        without a group of its own that would be the first of all drives in the menu's tile, or none at all. Every group has to be somewhere in the
        menu, but one whose first kind has no blocks is left out there: so the first in it is a kind that is nothing but the text."""
        self.write(name + "_OwnText", CATEGORIES + "BlockKindDefinitionObjectBuilder", {"Name": name, "Description": name + "Description", "OrderingPriority": 0, "BlockGroups": []})
        self.write(name + "_OwnGroup", CATEGORIES + "BlockGroupDefinitionObjectBuilder", {"Name": name, "Order": 0, "Subcategories": [{"Key": G("sub" + name + "_OwnGroup"), "Value": self._menu}],
            "BlockKinds": [{"Key": G(name + "_OwnText1"), "Value": G(name + "_OwnText")}]})

    def recipe(self, name, cost):
        c = self._costs[cost]; line = lambda part: [{"Key": G(name + part + n), "Value": {"Item": self._costs["items"][n], "Amount": a}} for n, a in c[part].items()]
        self.write(name, CB + "CubeBlockRecipeDefinitionObjectBuilder", {"CriticalItems": line("critical"), "OptionalItems": line("optional"), "BuildTimePerItem": round(c["tenths"] * 1e6)})   # (in 100 ns)

    def composition(self, name, donor, own, extra):
        """own: slot of the donor -> our definition's name there. extra: components it gets besides: (slot, type, definition, tag)."""
        v = base(donor); slots = unq(v["TagSlots"])
        for e in v["Components"]:
            if e["Key"] in own: e["Value"]["Definition"] = G(own[e["Key"]])
        for slot, kind, definition, tag in extra:
            v["Components"].append({"Key": slot, "Value": {"Definition": definition, "Type": kind}}); slots[tag] = slot
        v["TagSlots"] = tags(slots); self.write(name, COMPOSITE, v)

    def prefab(self, name, donor, composition, extra):
        """extra: (slot, saved state) of the components the composition got besides."""
        v = strip(base(donor)); v["_entity"]["Definition"] = G(composition)
        for slot, state in extra:
            v["_entity"]["ObjectBuilders"].append({"Key": slot, "Value": state})
        self.write(name, PREFAB, v)

    def binding(self, name):
        """Ties the server's and the client's half of a block together."""
        self.write(name, "VRage:Keen.VRage.Multiplayer.Data.PrefabBindingDefinitionObjectBuilder", {"ServerComposite": G(name + "_ServerComposition"), "ClientPrefab": G(name + "_Client"), "ReplicatedData": None})
