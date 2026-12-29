"""Adds the plugin's own component to the built block. Keen's builder can't load plugin types, so the block is built from
the game's parts and this puts the drive component into its two compositions and two prefabs afterwards. Neither the
content cache nor the definition sets list component types, so they stay valid.

    python add_plugin_parts.py <WormholeContent folder>
"""
import json, os, sys
from drives.ice_storage import SLOT as STORAGE

SLOT = "ed483e13-8131-5b2c-8ad4-4389ebbea464"  # block_defs.py prints it as "drive slot"
TYPE = "WormholeDrive:WormholeDrive.Game.Drive.WormholeDriveComponent"
BUILDER = {"$Type": "WormholeDrive:WormholeDrive.Game.Drive.WormholeDriveObjectBuilder",
           "JumpKm": 500, "GateMetres": 25, "GateId": "", "PartnerId": "", "GateOpen": False, "StoredKj": 0, "CooldownLeft": 0}
folder = os.path.join(sys.argv[1], "Content", "Blocks", "WormholeDrive")


def edit(name, change):
    path = os.path.join(folder, name)
    with open(path, encoding="utf-8-sig") as f:
        data = json.load(f)
    change(data["$Value"])
    data["$Bundles"]["WormholeDrive"] = "1.0.0.0"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=2)


def put_in(parts, value):
    """Last, but for the storage for ice, which has to stay the last of all (ice_storage.py)."""
    parts.insert(next((at for at, part in enumerate(parts) if part["Key"] == STORAGE), len(parts)), {"Key": SLOT, "Value": value})


def composition(value):
    if any(c["Key"] == SLOT for c in value["Components"]):
        return
    put_in(value["Components"], {"Definition": None, "Type": TYPE})
    value["TagSlots"].append({"$Key": "WormholeDriveComponent", "$Value": SLOT})


def prefab(value):
    builders = value["_entity"]["ObjectBuilders"]
    if not any(b["Key"] == SLOT for b in builders):
        put_in(builders, dict(BUILDER))


END = "_ServerComposition.def"
for block in sorted(f[:-len(END)] for f in os.listdir(folder) if f.endswith(END)):
    for end in ("Server", "Client"):
        edit(f"{block}_{end}Composition.def", composition)
        edit(f"{block}_{end}.def", prefab)
    print("drive component added to", block)
