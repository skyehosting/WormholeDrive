"""The living armour of a Prototech drive: 31 plates that lift off, swing and slide (where the plugin moves them: Game/Client/ArmourPlates.cs)."""
import functools
import math
import numpy as np
from kit import CHROME, STEEL, moved, pipe, plate, sweep, turn
from proto_shapes import FRAME, OUTER, PIN, RANGE, UNDER, at_s, bolt, box_of, leaning, low, plaque, scale, shifted, split
from proto_skin import BODY, FACET, HULL, ROUND

# ---------------------------------------------------------------- the armour
JAW = [(.62, .0, 0), (1.86, .0, 0), (1.86, .20), (2.08, .42), (2.80, .42), (2.80, 1.02), (1.95, 1.42), (.62, 2.06), (-.25, 2.46), (-1.95, 2.46), (-.96, .96), (.36, .96), (.62, .70)]
JAW[0] = (.62, .0, 1)
FANG = [(1.70, 2.84), (2.28, 1.80), (2.66, 1.80), (2.20, 2.70), (2.06, 2.84)]
BROW = [(-3.02, 2.02), (-2.30, 2.02), (-1.92, 2.62), (-1.92, 2.84), (-3.02, 2.84)]
SLIP = [(-.42, 2.60), (-.16, 2.60), (.62, 2.24), (1.12, 2.24), (.76, 2.84), (-.42, 2.84)]
CORNER = [(-4.70, 1.10), (-4.34, .93), (-3.60, .93), (-3.42, 1.10), (-3.42, 1.44), (-3.62, 1.52), (-3.62, 2.08), (-3.42, 2.16), (-3.42, 2.50), (-3.60, 2.67), (-4.34, 2.67), (-4.70, 2.50)]
CROWN = [(-4.70, 1.10), (-4.34, .93), (-3.98, .93), (-3.86, 1.10), (-3.86, 1.42), (-3.98, 1.54), (-3.98, 2.06), (-3.86, 2.18), (-3.86, 2.50), (-3.98, 2.67), (-4.34, 2.67), (-4.70, 2.50)]     # the upper shell of a corner; it laps over the lower one
YOKE = [(-1.52, 2.36), (-1.16, 1.80), (-.30, 1.80), (.40, 1.13), (1.46, 1.13), (1.60, 1.30), (1.54, 1.50), (.58, 1.97), (-.27, 2.36)]     # the plate on the plate of the fork
HEEL = [(3.42, 1.78), (3.62, 1.36), (3.96, .93), (4.31, .93), (4.31, 2.67), (3.60, 2.67), (3.42, 2.50), (3.42, 2.42), (3.62, 2.36), (3.62, 1.96), (3.42, 1.90)]
SPUR = [(3.94, 1.20), (4.12, .93), (4.31, .93), (4.31, 2.67), (4.06, 2.67), (3.94, 2.52), (3.94, 2.16), (4.06, 2.04), (4.06, 1.56), (3.94, 1.44)]
TOE = [(4.44, 1.02), (4.80, 1.16), (4.80, 2.44), (4.44, 2.58)]


def smooth_step(x, lo=0.0, hi=1.0): x = min(1.0, max(0.0, (x - lo) / (hi - lo))); return x * x * (3 - 2 * x)


class Scale:
    """One armour plate that moves. It lifts off along its own middle, slides along the drive and turns round it, or swings round a fixed hinge at
    a = hinge; rods run from its back into slots in the hull (feet: a, s)."""
    def __init__(self, line, pieces=None, feet=(), lift=0.0, turn_by=0.0, slide=0.0, swing=0.0, hinge=None, lean=None, marks=(), knuckles=(), holes=(), skin=None):
        self.line, self.pieces, self.feet, self.lift, self.turn_by, self.slide, self.swing, self.hinge, self.lean, self.marks, self.knuckles, self.holes, self.skin = line, pieces or [(line, 0.0)], feet, lift, turn_by, slide, swing, hinge, lean, marks, knuckles, holes, skin or BODY
        a0, s0, a1, s1 = box_of(line); self.a, self.s = (a0 + a1) / 2, (s0 + s1) / 2; g = self.s / FACET * math.pi / 6; self.out = np.array((-math.cos(g), math.sin(g), 0)); self.round = np.array((math.sin(g), math.cos(g), 0)); self.z = float(self.skin.place([(self.a, 0, 0)])[0, 2]); self.made, self.rods_at = {}, {}

    def below(self):
        """The same plate on the lower half; its marks are put on again by whoever wants them."""
        return Scale(low(self.line), [(low(p), up) for p, up in self.pieces], [(a, -s) for a, s in self.feet], self.lift, -self.turn_by, self.slide, self.swing, self.hinge, self.lean, (), [-s for s in self.knuckles], [low(h) for h in self.holes], self.skin)

    @functools.cached_property
    def slots(self):
        """The slots its rods need in the hull, as wide as their whole way: (a, s, along a, along s)."""
        out = []; mid = math.degrees(self.s / FACET * math.pi / 6)
        for i in range(len(self.feet)):
            way = []
            for t in np.linspace(0, 1, 9): v = self.placed(0, t)[self.rods_at[0] + 2 * i].verts; way.append(v[:8].mean(0) + np.linspace(0, 1, 24)[:, None] * (v[-8:].mean(0) - v[:8].mean(0)))
            way = np.concatenate(way); way = way[np.hypot(way[:, 0], way[:, 1]) < HULL + .16]; g = np.degrees(np.arctan2(way[:, 1], -way[:, 0])); g = g + 360 * np.round((mid - g) / 360); k = np.floor((g + 15) / 30); s = k * FACET + np.tan(np.radians(g - 30 * k)) / math.tan(math.pi / 12) * FACET / 2
            lo, hi = np.array((way[:, 2].min(), s.min())) - .055, np.array((way[:, 2].max(), s.max())) + .055; out.append((*(lo + hi) / 2, *(hi - lo)))
        return out

    def solids(self, level):
        if level not in self.made:
            lap = lambda up: up if abs(up) > .015 else 0      # a lap lies on another plate; anything less is only a step in the face
            flat = [scale(p, n0=UNDER + lap(up), n1=OUTER + up, level=level, chamfer=.034, broad=1.5, holes=[h for h in self.holes if .02 > up >= 0] if level < 2 else ()) for p, up in self.pieces]
            if level < 2: flat += [plate(shifted(self.line, .010), UNDER - .045, UNDER + min(0, min(lap(up) for _, up in self.pieces)) + .003, FRAME, 0)] + [plate(shifted(p, .016), UNDER - .02, UNDER + up + .004, FRAME, 0) for p, up in self.pieces if lap(up) > 0 and level == 0]
            flat += [m for m in self.marks if level == 0 or level == 1 and getattr(m, "stays", False)]
            if self.lean: flat = leaning(flat, *self.lean)
            flat = self.skin.wrap(flat); self.rods_at[level] = len(flat); self.made[level] = flat + (self._rods(level) + self._arms(level) if level < 2 else [])
        return self.made[level]

    def _rods(self, level):
        out = []; k = 8 if level == 0 else 5
        for a, s in self.feet:
            top = self.skin.place([(a, s, UNDER - .03 + (a - self.lean[0]) * self.lean[1] if self.lean else UNDER - .03)])[0]; out.append(pipe([top - self.out * .42, top], .030, CHROME, k))
            if level == 0: out += [pipe([top - self.out * .07, top], .058, FRAME, 8)]
        return out

    def _arms(self, level):
        """What joins the plate to its hinge: a barrel on the axis with a flat arm (the cheeks beside it are the hull's)."""
        out = []; way = 1 if self.hinge is not None and self.a > self.hinge else -1
        for s in self.knuckles:
            c, d = self.skin.place([(self.hinge, s, PIN), (self.hinge + way * .30, s, UNDER - .03)]); out += [pipe([c - self.round * .036, c + self.round * .036], .042, STEEL, 10 if level == 0 else 6), sweep([c, d], [self.out], .075, .035, FRAME, .008)]
        return out

    @property
    def turned(self):
        """Degrees round the drive to where its own x points outwards."""
        return 180 - self.s / FACET * 30

    @functools.cached_property
    def pin(self):
        """Its own zero: its hinge, or a place under its middle."""
        return self.skin.place([(self.a if self.hinge is None else self.hinge, self.knuckles[0] if len(self.knuckles) else self.s, PIN)])[0]

    def own(self, level):
        """As a model of its own: closed, x outwards, z along the drive."""
        way = turn("z", self.turned).T; return moved(self.solids(level), way, -way @ self.pin)

    @property
    def way(self):
        """How it moves when it opens: swing (degrees round its own y), lift, slide (m), turn (degrees round the drive), as ArmourPlates.cs has it."""
        return -self.swing, self.lift, self.slide, -self.turn_by

    def placed(self, level, t):
        """t: 0 closed ... 1 open."""
        up, go, tip = smooth_step(t, 0, .7) if t > .2 else t * smooth_step(.2, 0, .7) / .2, smooth_step(t, .22, 1), t; solids = self.solids(level)
        if self.swing:
            h = self.pin; c, n = math.cos(math.radians(self.swing * tip)), math.sin(math.radians(self.swing * tip)); k = np.array(((0, -self.round[2], self.round[1]), (self.round[2], 0, -self.round[0]), (-self.round[1], self.round[0], 0))); R = np.eye(3) + n * k + (1 - c) * k @ k; solids = moved(solids, R, h - R @ h)
        if self.lift or self.slide: solids = moved(solids, None, self.out * self.lift * up + np.array((0, 0, self.slide * go)))
        return moved(solids, turn("z", -self.turn_by * go)) if self.turn_by else solids


def jaw():
    arm, rest = split(JAW, (-.62, 2.6), (-.10, .8)); claw, main = split(rest, (1.62, 0), (1.30, 2.4)) ; arm, rest = (arm, rest) if box_of(arm)[0] < box_of(rest)[0] else (rest, arm); claw, main = split(rest, (1.90, .1), (1.44, 2.0)); claw, main = (claw, main) if box_of(claw)[2] > box_of(main)[2] else (main, claw)
    vent = [[(.98 + i * .11, .30), (1.03 + i * .11, .30), (1.03 + i * .11, .48), (.98 + i * .11, .48)] for i in range(3)]
    dots = [s for a, b in ((-1.66, 2.38), (-.80, 1.06), (.52, .78), (2.70, .52), (2.70, .96), (2.14, .52)) for s in bolt(a, b, OUTER - .014, .017)]
    return Scale(JAW, [(arm, -.012), (main, .006), (claw, -.012), (YOKE, .092)], ((.10, 1.55), (1.35, 1.10), (-.62, 2.12)), lift=.125, turn_by=4.2, slide=.06, holes=vent, marks=dots + plaque(1.18, .84, OUTER + .006, ("prototech", .105, 0, 0)) + plaque(2.42, .84, OUTER - .012, ("sign0", .085, 0, 0)) + plaque(-.62, 1.30, OUTER - .012, ("tick", .05, 0, 0)) + plaque(.98, 1.32, OUTER + .092, ("sign6", .10, 0, 0)))


def armour():
    """Every plate as (Scale, stands on the other side too)."""
    upper = jaw(); lower = upper.below(); lower.marks = tuple(plaque(.94, -.84, OUTER + .006, (RANGE, .125, 0, 0)) + plaque(1.06, -1.06, OUTER + .006, ("row", .060, 0, 0)) + plaque(2.42, -.84, OUTER - .012, ("sign3", .085, 0, 0)) + moved([m for m in upper.marks if not hasattr(m, "stays")]))
    for s in lower.marks:
        if not hasattr(s, "stays"): s.verts = s.verts * (1, -1, 1); s.faces = [tuple(reversed(f)) for f in s.faces]
    pair = lambda line, sign, **how: (lambda p: [p, p.below()])(Scale(line, marks=sign, **how)); top = OUTER
    sides = [upper, lower] + pair(FANG, plaque(2.44, 1.94, top, ("sign5", .07, 0, 0)), feet=((2.18, 2.35),), lift=.16, turn_by=3.0) + pair(BROW, plaque(-2.86, 2.70, top, ("sign2", .085, 0, 0)), feet=((-2.62, 2.45),), lift=.17, slide=-.05) + pair(SLIP, plaque(.92, 2.36, top, ("sign6", .07, 0, 0)), feet=((.32, 2.62),), lift=.16, slide=.10)
    ends = [Scale(at_s(CORNER, by), [(at_s(CORNER, by), -.020), (at_s(CROWN, by), .068)], ((-3.86, 1.8 + by),), swing=10.0, hinge=-3.49, marks=corner_marks(by), knuckles=(1.62 + by, 1.98 + by), skin=ROUND) for by in (0, 3.6, -3.6, -7.2)]
    for by, below in ((0, False), (-7.2, False), (0, True), (7.2, True)):
        w = -1 if below else 1; put = (lambda line: at_s(low(line), by)) if below else (lambda line: at_s(line, by))
        ends.append(Scale(put(HEEL), [(put(HEEL), -.020), (put(SPUR), .062)], ((3.72, w * 1.60 + by),), swing=-8.0, hinge=3.49, marks=plaque(3.76, w * 2.50 + by, OUTER - .020, ("sign4" if below else "sign1", .085, 0, 0)), knuckles=(w * 2.16 + by,), skin=ROUND))
        ends.append(Scale(put(TOE), None, (), swing=-5.0, hinge=4.46, lean=(5.0, .06), skin=ROUND))
    spine = [Scale(at_s(line, 3.6), None, feet, swing=-4.1, hinge=h, lean=lean, marks=m) for line, feet, h, lean, m in SPINE]
    return [(p, True) for p in sides] + [(p, False) for p in ends + spine]


def corner_marks(by): return plaque(-3.56, 1.10 + by, OUTER - .020, ("sign7", .085, 0, 0)) + plaque(-4.16, 1.8 + by, OUTER + .068, ("row", .05, 0, 0)) + [s for a, b in ((-4.04, 1.02), (-4.04, 2.58)) for s in bolt(a, b + by, OUTER + .054, .016)]
SPINE = [([(-3.02, -.42), (-2.92, -.52), (-1.62, -.52), (-1.22, .52), (-2.92, .52), (-3.02, .42)], ((-2.3, 3.6),), -2.92, (-1.62, .065), plaque(-2.82, 3.6, OUTER, ("sign3", .10, 0, 0))),
         ([(-1.62, -.40), (.52, -.40), (.92, .40), (-1.30, .40)], ((-.7, 3.6), (.35, 3.6)), -1.50, (.50, .057), plaque(-.05, 3.6, OUTER, ("prototech", .12, 0, 0))),
         ([(.62, -.52), (2.92, -.52), (3.02, -.42), (3.02, .42), (2.92, .52), (1.02, .52)], ((1.5, 3.6), (2.6, 3.6)), .74, (2.80, .055), plaque(2.5, 3.6, OUTER, ("row", .07, 0, 0)))]


@functools.lru_cache(None)
def ARMOUR(): return armour()
