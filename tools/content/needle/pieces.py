"""The solid shapes behind the look: which piece breaks off with which part of the outside, and where other blocks can hang on.

Players' ships already hang on the drive. So neither is made up here: both are worked out from the sheet of the block they have
(tools/contentcheck/reference/WormholeDrive.json), and tools/contentcheck proves afterwards that the game sees the same."""
import itertools
import json
import math
import os
import sys
import numpy as np
from scipy.optimize import nnls
from scipy.spatial import ConvexHull
from collision import write_collision
from drive import AXIS, CORE_PIECE, NEEDLE_PIECE, RING_PIECES, STATIONS

SHEET = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../contentcheck/reference/WormholeDrive.json")
CELL, MIDDLE = 0.25, 0.125  # a cell's size; the block's middle in cells' measure
HALF = np.array((2.5, 3.75, 3.75))
# Where two pieces reach into one cell the game takes the first it finds: this order gives the owners players have.
FOUND_FIRST = ["Fracture_%02d" % n for n in (2, 3, 6, 7, 8, 1, 5, 4, 9, 10, 12, 11, 13, 14, 15)]
OUTWARDS = {"Right": (0, 1), "Left": (0, -1), "Up": (1, 1), "Down": (1, -1), "Backward": (2, 1), "Forward": (2, -1)}


def cells_in(box):
    return itertools.product(*[range(box[i], box[i + 3] + 1) for i in range(3)])


def disc(z, half_width, radius, corners=4):
    turn = math.pi / corners  # flat sides up and to the wall
    return [(AXIS[0] + radius * math.cos(turn + 2 * math.pi * i / corners), radius * math.sin(turn + 2 * math.pi * i / corners), z + s * half_width) for i in range(corners) for s in (-1, 1)]


def block(a, b):
    return [tuple((a, b)[k][i] for i, k in enumerate(c)) for c in itertools.product((0, 1), repeat=3)]


def nearest_inside(side, far):
    """The point nearest to 0 with side @ x <= far, None if there is none (Lawson and Hanson's least distance method). Used instead
    of a general solver for sums this small: scipy's (HiGHS) stood still for minutes now and then."""
    rest = np.vstack((-side.T, -far)); shares, _ = nnls(rest, np.append(np.zeros(side.shape[1]), 1.0), maxiter=2000)
    left = rest @ shares; left[-1] -= 1
    return -left[:-1] / left[-1] if -left[-1] > 1e-7 else None


class PieceMap:
    """Pieces 1 to 8 are the corners of the block, each the hull of the outside cells that were its own; 9 to 15 are inside."""

    def __init__(self, inner):
        with open(SHEET, encoding="utf-8-sig") as f:
            self.sheet = json.load(f)
        self.owner = {c: face["Piece"] for faces in self.sheet["Faces"].values() for face in faces for c in cells_in(face["Box"])}
        self.names = sorted(set(self.owner.values()))
        self.cuts, self._known = {}, {}
        self.bodies = {name: self._corner_hull(name) for name in self.names}
        self._keep_apart()
        self._join()
        self.bodies.update({name: np.asarray(corners, float) for name, corners in inner.items()})

    @staticmethod
    def _place(cell):
        return np.asarray(cell, float) * CELL - MIDDLE

    def _corner_hull(self, name):
        """Each own cell is touched, but not in its middle: a little towards the piece, and never past a cut that keeps the
        piece out of a neighbour's cell. All chosen points keep to the cuts, so their hull does too."""
        own = np.array([self._place(c) for c, piece in self.owner.items() if piece == name]); towards = own.mean(0); half = 0.115
        cuts = self.cuts.get(name, []); points = own + np.clip(towards - own, -half, half)
        if cuts:
            side, far = np.array([c[0] for c in cuts]), np.array([c[1] for c in cuts])
            for i in np.nonzero(((points @ side.T) > far).any(1))[0]:
                points[i] = self._nearest(points[i], own[i] - half, own[i] + half, side, far)
        return points[ConvexHull(points).vertices]

    @staticmethod
    def _nearest(point, low, high, side, far):
        """The nearest point of a box that keeps to the cuts (Dykstra's projections)."""
        x, owed = point.copy(), np.zeros((len(side) + 1, 3)); size = (side ** 2).sum(1)
        for _ in range(400):
            before = x.copy()
            for k in range(len(side)):
                y = x + owed[k]; x = y - side[k] * max(0.0, side[k] @ y - far[k]) / size[k]; owed[k] = y - x
            y = x + owed[-1]; x = np.clip(y, low, high); owed[-1] = y - x
            if np.abs(x - before).max() < 1e-7:
                break
        return x

    def _cut_between(self, name, cell):
        """A plane with a bit of every cell of the piece on one side and all of a neighbour's cell on the other; None if there is none."""
        own = np.array([self._place(c) for c, piece in self.owner.items() if piece == name]); at = self._place(cell); best = None
        for signs in itertools.product((-1, 1), repeat=3):
            # Seen from the cell's middle. Unknown: the plane's direction w (of these signs) and place b, with room 1 on both sides
            signs = np.array(signs, float); near = own - at - signs * 0.112; low = -signs * 0.124
            side = np.vstack((np.hstack((near, -np.ones((len(own), 1)))), [np.append(-low, 1)], np.hstack((-np.diag(signs), np.zeros((3, 1))))))
            x = nearest_inside(side, np.append(-np.ones(len(own) + 1), np.zeros(3)))
            if x is None or (side[:-3] @ x > -0.9).any():
                continue
            size = np.abs(x[:3]).max(); w = x[:3] / size
            if best is None or 1 / size > best[2]:
                best = (w, x[3] / size + w @ at, 1 / size)
        return best

    def _keep_apart(self):
        """Cuts the hulls back until each mount cell is reached by its own piece alone."""
        for _ in range(6):
            wrong = [(cell, other) for cell, piece, other in self.wrong_cells() if other != piece]
            if not wrong:
                return
            for cell, other in wrong:
                cut = self._cut_between(other, cell)
                if cut:
                    self.cuts.setdefault(other, []).append(cut)
            for name in {other for _, other in wrong}:
                self.bodies[name] = self._corner_hull(name)

    def _join(self):
        """Pieces hold on to each other where their shapes touch: each reaches a little past the middle of the block, so the eight
        corners hold together as they did, and what is inside them too. How far past gives a piece its old share of the strength,
        as near as that goes."""
        old = {p["Name"]: p["Health"] for p in self.sheet["Pieces"]}; least, most = 0.06, 0.8

        def grown(n, past):
            points = np.vstack((self.bodies[n], -past * np.sign(self.bodies[n].mean(0)))); return points[ConvexHull(points).vertices]

        per_point = min(ConvexHull(grown(n, least)).volume / old[n] for n in ("Fracture_01", "Fracture_08"))
        for n in self.names:
            low, high = least, most
            for _ in range(20):
                past = (low + high) / 2; low, high = (past, high) if ConvexHull(grown(n, past)).volume < old[n] * per_point else (low, past)
            self.bodies[n] = grown(n, low)

    def touches(self, name, cell):
        """Whether a piece reaches into a cell: how the game finds the piece a mount face belongs to."""
        side, far = self._planes(name); at, half = self._place(cell), 0.124
        body = self.bodies[name]
        if (at + half < body.min(0)).any() or (at - half > body.max(0)).any() or (side @ at - np.abs(side).sum(1) * half > far + 1e-9).any():
            return False
        if (side @ at <= far).all():
            return True
        return nearest_inside(np.vstack((side, np.eye(3), -np.eye(3))), np.append(far + 1e-9 - side @ at, np.full(6, half))) is not None

    def touch_each_other(self, one, other):
        side, far = (np.concatenate(x) for x in zip(self._planes(one), self._planes(other)))
        return nearest_inside(side, far + 1e-6) is not None

    def _planes(self, name):
        body = self.bodies[name]
        if self._known.get(name, (None,))[0] is not body:
            hull = ConvexHull(body); self._known[name] = (body, hull.equations[:, :3], -hull.equations[:, 3])
        return self._known[name][1:]

    def wrong_cells(self):
        """Mount cells another piece reaches too, or that their own piece doesn't reach."""
        return [(cell, piece, other) for cell, piece in self.owner.items() for other in self.bodies if self.touches(other, cell) != (other == piece)]

    def corner_count(self):
        return sum(len(ConvexHull(b).vertices) for b in self.bodies.values())

    def mount_helpers(self):
        """Thin boxes just under the outside, where other blocks could hang on before."""
        out = []
        for side, faces in self.sheet["Faces"].items():
            axis, sign = OUTWARDS[side]
            for i, box in enumerate(self._merged(faces)):
                low = np.array(box[:3], float) * CELL - MIDDLE - CELL / 2 + 0.01; high = np.array(box[3:], float) * CELL - MIDDLE + CELL / 2 - 0.01
                low[axis], high[axis] = sorted((sign * HALF[axis], sign * (HALF[axis] - 0.06)))
                out.append((f"mountpoints_{side}_{i}", block(low, high)))
        return out

    @staticmethod
    def _merged(faces):
        """The sides' rectangles without the borders between pieces: long rows first, equal rows joined."""
        cells = {c for f in faces for c in cells_in(f["Box"])}; flat = next(i for i in range(3) if len({c[i] for c in cells}) == 1)
        a, b = [i for i in range(3) if i != flat]; rows = {}
        for row in sorted({c[b] for c in cells}):
            line = sorted(c[a] for c in cells if c[b] == row); start = line[0]
            for x, after in zip(line, line[1:] + [None]):
                if after != x + 1:
                    rows.setdefault((start, x), []).append(row); start = after
        out = []; level = next(iter(cells))[flat]
        for (first, last), lines in rows.items():
            start = lines[0]
            for y, after in zip(lines, lines[1:] + [None]):
                if after != y + 1:
                    low, high = [0, 0, 0], [0, 0, 0]
                    low[flat] = high[flat] = level; low[a], high[a], low[b], high[b] = first, last, start, y
                    out.append(low + high); start = after
        return out


def inner_bodies():
    """Rings, needle and the machine on the wall, as plain bodies."""
    bodies = {piece: disc(z, 0.2, 1.9) for piece, z in zip(RING_PIECES, STATIONS)}
    bodies[NEEDLE_PIECE] = block((AXIS[0] - 0.32, -0.32, -3.28), (AXIS[0] + 0.32, 0.32, 3.28)); bodies[CORE_PIECE] = block((1.52, -0.9, -0.9), (2.0, 0.9, 0.9))
    return bodies


if __name__ == "__main__":
    # python pieces.py <folder>: writes the solid shapes of the whole and of the broken drive
    out = sys.argv[1]; pieces = PieceMap(inner_bodies()); wrong = pieces.wrong_cells()
    print("corners", pieces.corner_count(), "of 180; mount helpers", len(pieces.mount_helpers()), "; cells two pieces reach", wrong)
    old = {p["Name"]: p["Health"] for p in pieces.sheet["Pieces"]}; whole = sum(ConvexHull(b).volume for b in pieces.bodies.values())
    for n, b in sorted(pieces.bodies.items()):
        print(n, len(b), "corners, %.1f m3, share %.0f (was %.0f), touches" % (v := ConvexHull(b).volume, v / whole * sum(old.values()), old[n]), " ".join(m[-2:] for m in sorted(pieces.bodies) if m != n and pieces.touch_each_other(n, m)))
    write_collision(os.path.join(out, "Needle_Whole_Collision.gltf"), [("Needle_Whole", block(-HALF - 0.0058, HALF + 0.0058))] + pieces.mount_helpers())
    write_collision(os.path.join(out, "Needle_Broken_Collision.gltf"), [(n, pieces.bodies[n]) for n in FOUND_FIRST])
