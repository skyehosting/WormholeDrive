"""Which breaking piece every part of a drive belongs to, and the plain bodies the pieces are for the game's physics."""
import itertools
from dataclasses import dataclass
import numpy as np


@dataclass(frozen=True)
class Round:
    """What lies within a radius round a line along z and breaks off as a whole (a barrel, a port). centre: x and y of the line."""
    radius: float
    start: float
    end: float
    centre: tuple = (0, 0)

    def holds(self, points, z): return np.hypot(points[:, 0] - self.centre[0], points[:, 1] - self.centre[1]).max() <= self.radius and self.start <= z <= self.end


class PieceLayout:
    """The outside is cut along planes into pieces of its own; round parts break off as a whole.

    planes: per axis (x, y, z) where the outside is cut. rounds: the Rounds, each a piece. moving: name -> box (per axis from,
    to) of each piece that is made of moving parts. Numbers run on from 01: the outside first, then the rounds, then the moving
    ones; 15 at most, Keen's builder takes no more. critical: the pieces without which the drive is lost."""

    MOST = 15

    def __init__(self, size, planes, rounds, moving=None, critical=(), neck=None):
        """neck: for a drive that is slimmer above: a box per axis; above where that begins, there is nothing beside it."""
        self.half, self.planes, self.rounds, self.moving, self.critical, self.neck = np.array(size, float) / 2, planes, rounds, moving or {}, critical, neck
        self._cells = list(itertools.product(*[range(len(p) + 1) for p in planes])); outside, inside = len(self._cells), len(self._cells) + len(rounds)
        self.names = ["Fracture_%02d" % (i + 1) for i in range(inside + len(self.moving))]; assert len(self.names) <= self.MOST, "%d pieces" % len(self.names)
        self.outside, self.round, self.moved = self.names[:outside], self.names[outside:inside], dict(zip(self.moving, self.names[inside:]))

    def round_of(self, solid):
        return next((n for n, r in zip(self.round, self.rounds) if r.holds(solid.verts, solid.middle()[2])), None)

    def outside_of(self, point):
        return self.outside[self._cells.index(tuple(sum(p > at for at in planes) for p, planes in zip(point, self.planes)))]

    def piece_at(self, point):
        return next((n for n, r in zip(self.round, self.rounds) if r.holds(np.array([point]), point[2])), None) or self.outside_of(point)

    def whole(self):
        """The solid shapes of the whole drive, by name: a box, or one on another."""
        ends = [(-h, h) for h in self.half]
        return [("Whole", self._box(ends))] if not self.neck else [("Whole", self._box([ends[0], (ends[1][0], self.neck[1][0]), ends[2]])), ("Whole_Neck", self._box(self.neck))]

    def _within(self, ends):
        """A box of the outside, no wider than the neck where it is part of that."""
        return [(max(a, c), min(b, d)) for (a, b), (c, d) in zip(ends, self.neck)] if self.neck and ends[1][0] >= self.neck[1][0] - .001 else ends

    def crossed(self, solid, least=0.02):
        """The cuts that go through a solid: (axis, place)."""
        low, high = solid.verts.min(0), solid.verts.max(0)
        return [(axis, at) for axis, planes in enumerate(self.planes) for at in planes if low[axis] < at - least and high[axis] > at + least]

    def bodies(self):
        """(name, corners) of every piece, in the order the game is to look for one in: what is found first owns a mount face."""
        ends = [(-h, *p, h) for h, p in zip(self.half, self.planes)]
        out = [(n, self._box(self._within([(e[i], e[i + 1]) for e, i in zip(ends, cell)]))) for n, cell in zip(self.outside, self._cells)]
        inner = [(n, self._box([(c - r.radius * .8, c + r.radius * .8) for c in r.centre] + [(r.start, min(r.end, self.half[2]))])) for n, r in zip(self.round, self.rounds)]
        return inner[::-1] + out + [(n, self._box(box)) for n, box in zip(self.moved.values(), self.moving.values())]

    @staticmethod
    def _box(ends): return [tuple(c) for c in itertools.product(*ends)]

    def mount_helpers(self, sides, margin=0.01, up_to=None):
        """Thin boxes just under the sides other blocks can hang on to. up_to: how high the walls are that carry any."""
        way = {"Right": (0, 1), "Left": (0, -1), "Up": (1, 1), "Down": (1, -1), "Backward": (2, 1), "Forward": (2, -1)}; out = []
        for i, side in enumerate(sides):
            axis, sign = way[side]; ends = [(-h + margin, h - margin) for h in self.half]
            if up_to is not None and axis != 1: ends[1] = (ends[1][0], up_to - margin)
            ends[axis] = tuple(sorted((sign * self.half[axis], sign * (self.half[axis] - .06)))); out.append((f"mountpoints_{side}_{i}", self._box(ends)))
        return out
