"""Whether the plates of the Vessel run into anything: as they lift, and as they are drawn in again and turned on their rods while a ship goes through
(Rules/PlateHold.cs). In Blender, for what it knows about shapes that cross: blender -b --factory-startup -P check_plates.py -- <level>"""
import math
import os
import sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "..", "needle")]
import numpy as np
from mathutils.bvhtree import BVHTree
from stations import vessel_drive
from vessel import Vessel

TWIST = 7                                             # degrees either way: a little more than Turned * Most in PlateHold.cs
STEPS = [(open_, 0) for open_ in (0, .04, .1, .2, .35, .6, 1)] + [(open_, TWIST) for open_ in (.74, .85, 1)]
BY_DESIGN = {"Slide"}                                 # the telescope that is hidden in a plate as long as that is shut
Vessel.rod = Vessel.pin = lambda self: []             # (and what holds a plate slides in a sleeve)


SEAT = .16                                            # metres round a plate's own line: there its telescope stands on the frame, and is in the plate while that is shut


def tree(solids):
    v, f = [], []
    for s in solids:
        n = len(v); v += [tuple(p) for p in s.verts]; f += [tuple(n + i for i in q) for q in s.faces]
    return BVHTree.FromPolygons(v, f, epsilon=0)


class Hung:
    """One part where it hangs."""
    def __init__(self, drive, part, at, level):
        self.part, self.at, self.solids = part, at, drive.part(part.model, min(level, drive.part_levels(part.model) - 1))
        x, y, z = np.array(at.at) - (0, Vessel.HEART[1] - Vessel.SIZE[1] / 2, -Vessel.HEART[2]); self.eighth, self.row = round(math.degrees(math.atan2(x, -z)) / 45) % 8, int(np.sign(round(y, 2)))
        self.name = f"{part.name} at {self.eighth}{'+' if self.row > 0 else '-' if self.row < 0 else ''}"; self.turns = part.name.startswith("Plate")

    def stand(self, open_, degrees):
        """As it hangs so far open; a plate turned about its rod, its neighbours the other way."""
        way, spot = (np.array(v) for v in self.part.opened(self.at, open_))
        if not self.turns or not degrees: return tree([s.moved(way, spot) for s in self.solids])
        x, y = way[:, 0], way[:, 1]; a = math.radians(degrees) * (-1) ** (self.eighth + (self.row > 0)); c, s = math.cos(a), math.sin(a)
        turn = c * np.eye(3) + (1 - c) * np.outer(x, x) + s * np.array(((0, -x[2], x[1]), (x[2], 0, -x[0]), (-x[1], x[0], 0)))
        aside = (Vessel.ARMOUR + .04) * math.sin(math.radians(Vessel.LAT - Vessel.HOLD)) if self.eighth % 2 else 0; rod = spot - y * aside * self.row * (1 if y[1] > 0 else -1)
        return tree([t.moved(turn @ way, rod + turn @ (spot - rod)) for t in self.solids])


def beside_the_seat(hung, still_at, hits):
    """What of the block a part touches, without the foot of its own telescope."""
    if not hung.turns or hung.eighth % 2: return hits
    out = np.array(hung.part.opened(hung.at, 0)[0])[:, 0]; heart = np.array((0, Vessel.HEART[1] - Vessel.SIZE[1] / 2, -Vessel.HEART[2])); off = [still_at[j] - heart for _, j in hits]
    return [h for h, d in zip(hits, off) if np.linalg.norm(d - out * (d @ out)) > SEAT]


def main():
    level = int(sys.argv[sys.argv.index("--") + 1]); drive = vessel_drive(); parts = [Hung(drive, p, at, level) for p in drive.moving for at in p.places if p.name not in BY_DESIGN]
    block = drive.solids(level); still = tree(block); still_at = [np.mean([s.verts[i] for i in f], 0) for s in block for f in s.faces]; wrong = {}
    for open_, degrees in STEPS:
        now = [(p, p.stand(open_, degrees)) for p in parts]; others = [(p, p.stand(1 - open_, 0)) for p in parts if p.part.name == "Front"]   # (the plates don't all open at once)
        pairs = [(a, b) for i, a in enumerate(now) for b in now[i + 1:] + [(None, still)]] + [(a, b) for a in now if a[0].turns for b in others]
        for (a, at), (b, bt) in pairs:
            hits = at.overlap(bt)
            if b is None: hits = beside_the_seat(a, still_at, hits)
            if hits: wrong.setdefault((a.name, b.name if b else "the block"), []).append(f"{open_:.2f}{'t' if degrees else ''}:{len(hits)}")
    for (a, b), where in wrong.items(): print(f"TOUCH {a} and {b}: {' '.join(where)}")
    if wrong: sys.exit("Error: plates run into something")
    print(f"DONE {len(parts)} moving parts of the Vessel touch nothing at {len(STEPS)} stands", flush=True)


main()
