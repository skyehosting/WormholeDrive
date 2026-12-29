"""The armour of the smaller Prototech drives: plates on a faceted hull (proto_hull.py) that move, one and its mirror image on the other side."""
import functools
import numpy as np
from kit import CHROME, mirror, moved, pipe, plate, rect, soft
from moving_part import MovingPart, Stand
from proto_shapes import FRAME, scale, shifted


class Cover:
    """What a plate is made of: the plate itself, plates laid on it, its dark back, rods into the hull, bolts and signs. Called with a level of detail."""

    def __init__(self, hull, line, over=(), rods=(), marks=(), under=.045, outer=.075, chamfer=.012, holes=(), rod=.008, deep=.09, sheets=None, through=(), more=None):
        """over: (outline, how much higher). sheets: the plate in pieces, (outline, how much higher, holes). rods: (a, s), each deep long under the back. marks: solids in flat coordinates.
        through: holes one can look through, holes: such as end on its back; more: level -> what else moves with it, in place already."""
        self.hull, self.line, self.over, self.rods, self.marks, self.under, self.outer, self.chamfer, self.rod, self.deep = hull, line, over, rods, marks, under, outer, chamfer, rod, deep
        self.sheets, self.through, self.more = sheets or [(line, 0.0, holes)], list(through), more

    def __call__(self, level):
        c, u, o = self.chamfer, self.under, self.outer; how = dict(level=level, broad=1.5, corner=c * .36, fine=max(.002, c * .13))
        flat = [scale(p, u, o + up, c, holes=self.through + (list(holes) if level < 2 else []), **how) for p, up, holes in self.sheets]
        if level < 2 or self.over: flat += [scale(p, o - .002, o + up, min(c, up * .7), **how) for p, up in self.over]
        if level < 2: flat += [plate(shifted(self.line, c * .3), u - .4 * (o - u), u + .001, FRAME, 0, [shifted(h, -.002) for h in self.through])] + [m for m in self.marks if level == 0 or getattr(m, "stays", False)]
        return self.hull.wrap(flat) + (self._rods(level) if level < 2 else []) + (self.more(level) if self.more else [])

    def _rods(self, level):
        out = []
        for a, s in self.rods:
            top = self.hull.place([(a, s, self.under)])[0]; n = self.hull.out(a, s); out.append(pipe([top - n * (self.under + self.deep), top], self.rod, CHROME, 8 if level == 0 else 5))
            if level == 0: out.append(pipe([top - n * self.rod * 2.4, top], self.rod * 1.9, FRAME, 8))
        return out

    def slots(self, stands, spare=.007, thick=.024):
        """The holes its rods need in the hull while it goes its way, where the skin is so thick: outlines (a, s). stands: how far open -> its turn and its shift."""
        out = []
        for a, s in self.rods:
            h = self.hull; o, n, u, v = h.place([(a, s, 0)])[0], h.out(a, s), h.along(a, s), h.across(a, s); q = []
            for t in np.linspace(0, 1, 9):
                r, by = stands(t); p = r @ (o + n * self.under) + by - o; d = r @ n; q += [(p + d * k) @ np.array((u, v)).T for k in [(-e - p @ n) / (d @ n) for e in (0, thick)]]
            q = np.array(q); low, high = q.min(0) - self.rod - spare, q.max(0) + self.rod + spare; out.append(soft(rect(a + low[0], a + high[0], s + low[1], s + high[1]), self.rod * .8, 1))
        return out


def hinged(p, q, degrees):
    """How a plate stands that swings round the line from p to q, and its way: what the plugin has to know (Rules/PlateWay.cs)."""
    y = np.subtract(q, p); y = y / np.linalg.norm(y); x = np.array(p) * (1, 1, 0); x = x - y * (x @ y); x /= np.linalg.norm(x); return Stand(*map(_plain, (p, x, np.cross(x, y)))), (degrees, 0, 0, 0)


def drawn(at, out, shift, late=0.0):
    """The same of one that slides by shift, and begins to when it is so far open."""
    far = float(np.linalg.norm(shift)); z = np.array(shift) / far; x = out - z * (out @ z); x /= np.linalg.norm(x); return Stand(*map(_plain, (at, x, z))), (0, 0, far, 0, late)


def lifted(at, out, far): return Stand(*map(_plain, (at, out, (0, 0, 1)))), (0, far, 0, 0)
def _plain(v): return tuple(float(c) + 0.0 for c in v)


class Shell:
    """A plate that moves as a whole: at -x, and mirrored on the other side."""

    def __init__(self, name, cover, stand, way):
        """cover: level -> its solids where they are when it is shut. stand, way: hinged(), drawn() or lifted()."""
        self.name, self.cover, self._stand, self._way = name, cover, stand, way

    def own(self, level):
        """As a model of its own."""
        turn = self._stand.way.T; return moved(self.cover(level), turn, -turn @ self._stand.at)

    def parts(self):
        left = MovingPart(self.name + "Left", functools.lru_cache(None)(self.own), None, (self._stand,), way=self._way); return [left, MovingPart(self.name + "Right", lambda level: mirror(self.own(level), 1), None, (self._stand.other_hand(),), way=self._way)]

    def slots(self, **how):
        """The holes its cover needs in the left half of the hull."""
        def stands(t): turn, at = self.parts()[0].opened(self._stand, t); r = turn @ self._stand.way.T; return r, np.array(at) - r @ self._stand.at
        return self.cover.slots(stands, **how) if isinstance(self.cover, Cover) else []
