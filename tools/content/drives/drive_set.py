"""Puts all our own drives into the content project: their surfaces once, then each drive's models and definitions."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "../../..")
sys.path[:0] = [HERE, os.path.join(HERE, "../needle")]
from asset_folder import AssetFolder
from drive_block import DriveBlock
from drive_files import DriveFiles
from line_up import DRIVES
from plugin_tables import write_colours, write_cores, write_gimbal, write_plates
from surfaces import SurfaceFolder

MADE, PARTS = os.path.join(ROOT, "obj/DriveModels"), os.path.join(ROOT, "obj/DriveParts")   # what build_drives.sh left


def write_drives(defs):
    """Gives back the names of the blocks."""
    with open(os.path.join(MADE, "meshes.json"), encoding="utf-8") as f:
        meshes = json.load(f)["meshes"]
    worn = {m for levels in meshes.values() for level in levels for m in level["materials"]}; cores = {}; surfaces, plates, gimbals, colours, blocks = SurfaceFolder(AssetFolder(os.path.join(defs.folder, "Surfaces"), "drives/surfaces"), PARTS, worn), {}, {}, {}, []
    for order, make in enumerate(DRIVES, 1):
        drive = make(); surfaces.far(drive); colours[drive.name] = drive.layer.colour.values
        if drive.core: cores[drive.name] = drive.core
        block = DriveBlock(defs, drive, DriveFiles(os.path.join(defs.folder, drive.name), drive, MADE, meshes, surfaces.ids), order); blocks.append(block.name); plates[drive.name], gimbals[drive.name] = block.plates, block.gimbal
    write_plates(os.path.join(ROOT, "Rules/PlateTable.cs"), plates); write_gimbal(os.path.join(ROOT, "Rules/GimbalTable.cs"), gimbals); write_cores(os.path.join(ROOT, "Rules/CoreTable.cs"), cores); write_colours(os.path.join(ROOT, "Rules/ShipColours.cs"), colours)
    return blocks
