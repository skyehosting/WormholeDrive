"""Writes the source of the WormholeDrive content project (definitions, texts, icon, survival unlock), ready for Keen's builder.

    python make_content.py <output folder>

The plugin's own component is not in these sources: Keen's builder can't load plugin types. build_content.sh adds it
between the builder's two passes (add_plugin_parts.py).

The big drive wears our own model, the Needle (needle/, made with Blender by needle/build_needle.sh). With WORMHOLE_MODEL=jumpdrive
it wears the jump drive Keen modelled for Space Engineers 2 and never used (GameData/Vanilla/Content/Blocks/JumpDrive/750) instead:
body, damaged and broken models, four spinning rotors and icon, all from the game and its Mod SDK.
"""
import json, os, shutil, subprocess, sys, uuid

from drives.ice_storage import HOLDS

HERE = os.path.dirname(os.path.abspath(__file__))
SDK = r"C:/Program Files (x86)/Steam/steamapps/common/Space Engineers 2 - Mod SDK"
PROJECT_ID = "5b0f1c52-7d7e-4a55-9b0b-6a9a3f5d1e01"  # also the id the shaders are read under (WormholeShaders.Project)
VANILLA = "56dacb76-e25e-468a-9432-21964a9a0569"
GRAVITY_SUBCATEGORY = "846e15ed-ed42-4761-a810-6dafb4dc696a"  # G menu, Movement: where the gravity generator is
INITIAL_UNLOCK = "c7b8e669-e76b-4edb-aa18-8067d0340b96"
EN_US = "f59b9226-51d4-4fe7-9479-dfd24c60a387"
NS = uuid.UUID("6c0f3d52-7d0e-4d0f-9a51-5e2f1c9b7a10")
G = lambda name: str(uuid.uuid5(NS, name))
B = {"System.Runtime": "1.0.0.0", "VRage": "4.1.1.97"}
BG = {"Game2": "4.1.1.97", **B}

out = sys.argv[1]
assets = os.path.join(out, "Assets")
if os.path.exists(out):
    shutil.rmtree(out)


def write(path, value):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(value if isinstance(value, str) else json.dumps(value, indent=2))


def meta(path, asset_id, items=()):
    write(path + ".meta", {"$Bundles": B, "$Type": "VRage:Keen.VRage.ContentPipeline.Metafiles.MetaData", "$Value": {"AssetID": asset_id, "InternalItems": list(items)}})


def in_set(name):
    return {"$Type": "VRage:Keen.VRage.ContentPipeline.Definitions.DefinitionSetItem", "DefinitionSetName": name}


write(os.path.join(out, "WormholeDrive.vrgproj"), {"$Bundles": B, "$Type": "VRage:Keen.VRage.Core.Project.VRageProjectData", "$Value": {
    "Name": "WormholeDrive", "Version": "1.0.0.0", "Type": "DLC",
    "ProjectID": {"Guid": PROJECT_ID, "ModId": None, "ServiceId": ""}, "ModSetup": None,
    "ProjectDependencies": [{"Guid": VANILLA, "ModId": None, "ServiceId": ""}],
    "ProjectDirectories": [], "UsedBuildStream": "", "DefinitionSetNames": ["World", "Core"],
    "GameExecutable": "", "GameExecutableSearchPaths": [], "ReferencedAssemblies": [],
    "ReferencedAssembliesSearchPaths": [],
    "EditorExtensionAssemblies": [], "EditorExtensionAssembliesSearchPaths": [], "SkipContentMounting": False, "EnableIgnoreProcessingErrorFlags": False}})
os.makedirs(os.path.join(out, "Content"), exist_ok=True)
meta(assets, G("Assets"), [in_set("World")])
meta(os.path.join(out, "Content"), G("Content"))
for folder, items in (("Blocks", ()), ("Blocks/WormholeDrive", ()), ("Overrides", ()), ("Texts", (in_set("Core"),))):
    os.makedirs(os.path.join(assets, folder), exist_ok=True)
    meta(os.path.join(assets, folder), G("folder:" + folder), items)

icon = os.path.join(assets, "Blocks", "WormholeDrive", "WormholeDrive_Icon.png")
OWN_LOOK = os.environ.get("WORMHOLE_MODEL", "needle") == "needle"  # the switch is explained in block_defs.py (LOOK)
shutil.copyfile(os.path.join(HERE, "needle/made/WormholeDrive_Icon.png") if OWN_LOOK else os.path.join(SDK, "GameData/Vanilla/Assets/Blocks/JumpDrive/750/Model/Icon/JumpDriveIcon.png"), icon)
meta(icon, G("icon"))

subprocess.run([sys.executable, os.path.join(HERE, "block_defs.py"), os.path.join(assets, "Blocks", "WormholeDrive"), G("icon"), GRAVITY_SUBCATEGORY], check=True)

OWN = ["WormholeDrivePerformance", "WormholeDriveIndustrial", "WormholeDriveMilitary", "WormholeDrivePrototechPerformance", "WormholeDrivePrototechIndustrial", "WormholeDrivePrototechMilitary", "WormholeDriveStationCage", "WormholeDriveStationVessel"]  # drives/line_up.py; the one on standby (StationWall) is not among them
kinds = [G(name + "_BlockKind") for name in ["WormholeDrive", "WormholeStation"] + OWN]  # without this nobody could build them in survival
write(os.path.join(assets, "Overrides", "InitialUnlock.partialdef"), {"$Bundles": BG, "$Type": "VRage:Keen.VRage.ContentPipeline.Definitions.PartialDefinitionDiff", "$Value": {
    "BaseDefinition": INITIAL_UNLOCK, "PartialDefinitionKind": "Override",
    "Manipulator": {"BlockKinds": {"$DeltaEncoded": True, "Removed": [], "Added": kinds}},
    "DefinitionType": "Game2:Keen.Game2.Simulation.GameSystems.Progression.ProgressionInitialUnlockConfiguration", "PriorityOverride": False}})
meta(os.path.join(assets, "Overrides", "InitialUnlock.partialdef"), G("unlock"))

texts = os.path.join(assets, "Texts", "WormholeDrive.loc-texts")
# (A tile's name is what the G menu's search reads, and what stands over the hotbar: two lines there, or it would be cut off.
#  "jump drive" is in it for the search: whoever looks for a jump drive has to find these.)
write(texts, {"WormholeDrive": "Wormhole Generator",
              "WormholeDriveTile": "Wormhole Generator (jump drive)\nPerformance, Industrial, Military",
              "WormholePrototechTile": "Prototech Wormhole Generator (jump drive)\nPerformance, Industrial, Military",
              "WormholeDriveSmall": "Wormhole Generator (small)",
              "WormholeDriveStation": "Wormhole Station Generator",
              "WormholeStation": "Wormhole Station Generator",
              "WormholeStationTile": "Wormhole Station Generator (jump drive)\nCage, Vessel",
              "WormholeDriveStationCage": "Wormhole Station Generator - Cage",
              "WormholeDriveStationCageDescription": f"Nobody signed for it. A small wormhole in a ball of glass, hung in three rings inside a frame that was put together from other people's generators, in a yard under no flag. It holds a gate open to the wormhole generator of another station of yours, for as long as both have the power. Its conveyor ports, a large one at the back and two small ones on either side, take the ice it is cooled with, up to {HOLDS['StationCage']:,} kg at a time into its own storage; hydrogen comes from the station's tanks. Only its grey plates take paint. It only works on a station.",
              "WormholeDriveStationVessel": "Wormhole Station Generator - Vessel",
              "WormholeDriveStationVesselDescription": f"Nobody signed for it. A small wormhole in a pressure vessel of borrowed armour, held by four clamps, which it lifts off while it works. It does just what the cage does: it holds a gate open to the wormhole generator of another station of yours, for as long as both have the power. Its three large conveyor ports, at the back and on either side of its foot, take the ice it is cooled with, up to {HOLDS['StationVessel']:,} kg at a time into its own storage; hydrogen comes from the station's tanks. Only its grey plates take paint. It only works on a station.",
              "WormholeDriveStationWall": "Wormhole Station Generator - Control Wall",
              "WormholeDriveStationWallDescription": f"Not in service yet. A long machine against a wall, with a desk to stand at all along it: a mirror, a lying drum, pumps and fans behind glass. It does just what the cage and the vessel do. Its three large conveyor ports, at the back and at both ends, take the ice it is cooled with, up to {HOLDS['StationWall']:,} kg at a time into its own storage. Only its grey plates take paint. It only works on a station.",
              "WormholeIceStorage": "{Entity}: Ice for cooling",  # its name in the inventory screen; the game puts the name of the block in
              "WormholeDrivePerformance": "Wormhole Generator - Performance",
              "WormholeDrivePerformanceDescription": f"By Vesper Driveworks. Small and light, for fighters and scouts: quick trips and a core that sheds its heat at once, but a short reach. Its small conveyor port at the back takes the ice it is cooled with, up to {HOLDS['Performance']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its shell takes paint. Only one wormhole generator works on a ship.",
              "WormholeDriveIndustrial": "Wormhole Generator - Industrial",
              "WormholeDriveIndustrialDescription": f"By Karrow Heavy Works. Wide and sturdy, for haulers and miners: the middle way in speed, reach and cooling, built to do the same job all day. Its large conveyor port at the back takes the ice it is cooled with, up to {HOLDS['Industrial']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its big panels take paint. Only one wormhole generator works on a ship.",
              "WormholeDriveMilitary": "Wormhole Generator - Military",
              "WormholeDriveMilitaryDescription": f"By Halberd Ordnance. Armoured, for warships of any size: it reaches far, but it is slow, takes long to charge, and its armour keeps the heat in. Its large conveyor ports at the back and on the right take the ice it is cooled with, up to {HOLDS['Military']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its outer plates take paint. Only one wormhole generator works on a ship.",
              "WormholeDrivePrototechPerformance": "Wormhole Generator - Prototech Performance",
              "WormholeDrivePrototechPerformanceDescription": f"Slim living armour round a core of unknown make. For fighters and scouts: the quickest trips of all, half as far again as Vesper's and through wider wormholes, and it charges and cools faster; it costs five times as much to build. Its small conveyor port at the back takes the ice it is cooled with, up to {HOLDS['PrototechPerformance']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its armour plates take paint. Only one wormhole generator works on a ship.",
              "WormholeDrivePrototechIndustrial": "Wormhole Generator - Prototech Industrial",
              "WormholeDrivePrototechIndustrialDescription": f"Two great drums behind armoured doors, of unknown make and half as wide as Karrow's generator. For haulers and miners: it reaches half as far again, in less time and through wider wormholes, and charges and cools faster. Its large conveyor port at the back takes the ice it is cooled with, up to {HOLDS['PrototechIndustrial']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its armour plates take paint. Only one wormhole generator works on a ship.",
              "WormholeDrivePrototechMilitary": "Wormhole Generator - Prototech Military",
              "WormholeDrivePrototechMilitaryDescription": f"Living armour round a core of unknown make. A warship's generator that reaches half as far again as Halberd's, in less time and through wider wormholes, and charges and cools faster; nothing costs more to build. Its large conveyor port at the back takes the ice it is cooled with, up to {HOLDS['PrototechMilitary']:,} kg at a time into its own storage; hydrogen comes from the ship's tanks. Only its armour plates take paint. Only one wormhole generator works on a ship.",
              "WormholeDriveDescription": "An older model: it has left the build menu, but still works. It opens a wormhole 100 m ahead, through which the ship jumps. Afterwards its core has to be cooled: with hydrogen from the ship's tanks, or with ice from a container that touches the generator. Only one wormhole generator works on a ship.",
              "WormholeStationDescription": "An older model: it has left the build menu, but still works. Holds a gate open to the wormhole generator of another station of yours, for as long as both have the power."})
meta(texts, G("texts"))
write(os.path.join(assets, "Texts", "en-US_WormholeDrive.def"), {"$Bundles": B, "$Type": "VRage:Keen.VRage.Library.Localization.CultureInfoAssetDefinitionObjectBuilder", "$Value": {
    "Guid": G("culture"), "CultureId": EN_US, "Resources": [{"Key": G("texts-resource"), "Value": {"ContentId": "WormholeDriveTexts", "Asset": "{G}" + G("texts")}}]}})
meta(os.path.join(assets, "Texts", "en-US_WormholeDrive.def"), G("culture"))
print("content source written to", out)
