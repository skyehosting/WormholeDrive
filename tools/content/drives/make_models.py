"""Makes every mesh and solid shape of our drives: blender -b --factory-startup -P make_models.py -- <folder for the files> [share]

For each drive: whole, dented, broken into its pieces (which is also how it looks while it is built), and its moving parts.
share: 0/4 is the first of four that together make all of them, each in a Blender of its own (join_meshes.py puts together what they say they made)."""
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "../needle")]
from breakage import Breakage
from line_up import DRIVES
from model_files import ModelFiles

out, share = (sys.argv[sys.argv.index("--") + 1:] + ["0/1"])[:2]; part, parts = (int(n) for n in share.split("/"))
files, about = ModelFiles(out), {}


def make(drive):
    broken = Breakage(drive.pieces, drive.size); last = drive.LEVELS - 1
    for level in range(drive.whole_levels()):
        files.save(drive.name + "_Whole", level, drive.solids(level))
    for level in range(drive.LEVELS):
        dented = drive.solids(level) if level == last else broken.dented(drive.solids(level), .035)
        for s in dented:
            s.piece = None
        rest = drive.resting(level)
        files.save(drive.name + "_Broken", level, broken.in_pieces(drive.solids(level), wounds=level < 2) + rest, grouped=True)
        files.save(drive.name + "_Dented", level, dented + [s.of_piece("Moving") for s in rest], grouped=True)
    for name in drive.models():
        for level in range(drive.part_levels(name)):
            files.save(f"{drive.name}_{name}", level, drive.part(name, level))
    about[drive.name] = {"terminals": drive.terminals()}


for drive in DRIVES[part::parts]:
    make(drive())
files.finish(about, "meshes.json" if parts == 1 else f"meshes_{part}.json")
