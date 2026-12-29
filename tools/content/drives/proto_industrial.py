"""PROTOTECH INDUSTRIAL, 1,875 km: a square, sturdy machine of 2.5 x 2.5 x 5 m with two long drums under its upper edges, a large conveyor port in the middle of +z.

In front the infinity mirror, beside it a round status panel above and an air intake below (proto_industrial_ends.py). The drums lie behind armoured doors that run on rails:
while it holds a wormhole the doors draw apart to both ends, the flanks tip outwards, and the turning drums lie open."""
import functools
import math
import numpy as np
from kit import FLUSH, RUBBER, STEEL, Solid, _triangles, mirror, moved, on, pipe, plate, port, rect, screen
from proto_hull import Hull
from proto_industrial_ends import Front, Tail, far_front
from proto_part import HullPart, flat_lamp
from proto_plates import Cover, Shell, drawn, hinged
from proto_shapes import FRAME, LIGHT, PLATE, SKIN, bolt, chunk, half_turn, lit, plaque, rolled, scale, shifted, strip

SIZE = (2.5, 2.5, 5.0)
W, C = 1.04, .64                            # half the width of the hull; where its corners are cut
BODY = Hull([(-W, C), (-C, W), (C, W), (W, C), (W, -C), (C, -W), (-C, -W), (-W, -C)], [(-2.17, .965, .965), (-2.10, 1, 1), (2.14, 1, 1), (2.24, .95, .95)], fold=.010, near=.20, tile=1.15)
TOP = 2 * C + math.hypot(W - C, W - C); KEEL = -TOP     # s of the middles above and below
DRUM, HALF = (.53, .53), 1.345              # x and y of the drums; half their length
RAILS, SLIDE = (.295, 1.645), .42           # s of the rails, and how far a door runs on them
def behind(line): return [(-a, s) for a, s in line][::-1]        # the same at the other end


# ---------------------------------------------------------------- outlines (a, s); left side, the right one is mirrored
WINDOW = [(-1.42, .46), (-1.32, .36), (1.32, .36), (1.42, .46), (1.42, 1.48), (1.32, 1.58), (-1.32, 1.58), (-1.42, 1.48)]
DOOR = [(-1.50, .50), (-1.38, .37), (-.34, .37), (-.06, .66), (-.06, 1.18), (-.24, 1.57), (-1.38, 1.57), (-1.50, 1.44)]
SLOT = [(-1.20, .79), (-.38, .79), (-.32, .85), (-.32, 1.00), (-.38, 1.06), (-1.20, 1.06), (-1.26, 1.00), (-1.26, .85)]
FLANK = [(-1.46, -.50), (-1.36, -.60), (-.44, -.60), (-.28, -.44), (-.28, .04), (-.46, .22), (-1.36, .22), (-1.46, .12)]
VISOR = [(-2.160, .46), (-2.02, .46), (-1.96, .54), (-1.96, 1.40), (-2.00, 1.46), (-2.00, TOP), (-2.160, TOP)]
CHEEK = [(-2.160, -.50), (-1.76, -.50), (-1.58, -.34), (-1.58, .12), (-1.70, .24), (-1.98, .24), (-2.08, .34), (-2.160, .34)]
BOOT = [(-2.160, -1.42), (-1.72, -1.42), (-1.56, -1.26), (-1.56, -.74), (-1.66, -.62), (-2.160, -.62)]


# ---------------------------------------------------------------- what moves
@functools.lru_cache(None)
def shells():
    p = BODY.place([(0, -.56, .05)])[0]; side = lambda z: tuple(BODY.place([(z, .97, .12)])[0])
    return [Shell("Door", _door(False), *drawn(side(-.8), BODY.out(-.8, .97), (0, 0, -SLIDE))), Shell("Gate", _door(True), *drawn(side(.8), BODY.out(.8, .97), (0, 0, SLIDE))),
            *(Shell(name, _flank(back), *hinged(p + (0, 0, z), p + (0, 0, z + 1), 4.4)) for name, back, z in (("Flank", False, -.8), ("Wing", True, .8)))]


def _door(back):
    """One of the pair over a drum: it hangs on the rails with four carriages. back: the rear one."""
    way = behind if back else (lambda line: line); put = lambda a: -a if back else a; o = .1465
    def carriages(level):
        blocks = [plate(rect(*sorted((put(a - .08), put(a + .08))), *q), .078, .122, FRAME, .010 if level == 0 else 0) for a in (-1.18, -.52) for q in ((.255, .42), (1.52, 1.685))]
        return BODY.wrap(blocks + [b for a in (-1.18, -.52) for s in (.31, 1.63) for q in (-.045, .045) for b in bolt(put(a) + q, s, .122, .012, STEEL, level)])
    marks = plaque(put(-.92), 1.385, o + .0155, ("1875", .085, -.14, 0), ("row", .032, .20, 0)) if back else plaque(put(-.88), 1.385, o + .0155, ("sign0", .080, -.27, 0), ("row", .050, .07, 0))
    marks += plaque(put(-1.40), .60, o - .0015, ("sign7" if back else "sign2", .060, 0, 0)) + [b for a, s in ((-1.42, .52), (-1.42, 1.42), (-.16, .72), (-.16, 1.14)) for b in bolt(put(a), s, .1435, .013)]
    over = [(way([(-1.36, 1.27), (-.42, 1.27), (-.34, 1.35), (-.40, 1.49), (-1.36, 1.49)]), .018), (way([(-1.30, .44), (-.42, .44), (-.30, .57), (-1.30, .57)]), .018)]
    return Cover(BODY, way(DOOR), over, marks=marks, under=.095, outer=.145, chamfer=.022, through=[way(SLOT)], more=carriages)


def _flank(back):
    """One of the two plates on the lower side: its hinge is below, its upper edge tips out."""
    way = behind if back else (lambda line: line); put = lambda a: -a if back else a; o = .1115; vents = [way([(-1.30 + i * .10, -.46), (-1.24 + i * .10, -.46), (-1.24 + i * .10, -.30), (-1.30 + i * .10, -.30)]) for i in range(3)]
    marks = plaque(put(-.52), -.10, o + .0155, ("sign4", .080, 0, 0)) if back else plaque(put(-.94), -.03, o + .0155, ("industrial", .066, 0, 0))
    marks += [b for a, s in ((-1.41, -.48), (-.36, -.42), (-1.41, .16), (-.62, -.54)) for b in bolt(put(a), s, .1085, .013)]
    return Cover(BODY, way(FLANK), [(way([(-1.32, -.18), (-.72, -.18), (-.56, -.34), (-.44, -.34), (-.38, -.26), (-.38, .02), (-.50, .13), (-1.32, .13)]), .018)],
                 [(put(-1.16), -.071 if back else -.060), (put(-.60), -.043 if back else -.052)], marks, under=.065, outer=.110, chamfer=.020, holes=vents, rod=.020, deep=.07)


def drum(level):
    """Windings between hoops, lights along it; four times the same."""
    if level > 1: return _far_drum(level)
    n = (32, 16)[level]; long = 1.34; hoops = (-1.30, -.65, 0, .65, 1.30); line = [(.10, -long), (.33, -long)]
    for h, q in zip(hoops, hoops[1:]):
        k = 9 if level == 0 else 1; a, b = h + .05, q - .05; line += [p for i in range(k) for c, d in [(a + (b - a) * i / k, a + (b - a) * (i + 1) / k)] for p in ([(.335, c), (.352, c + .012), (.352, d - .012), (.335, d)] if level == 0 else [(.345, c), (.345, d)])]
    out = [strip((line + [(.33, long), (.10, long)])[::-1], RUBBER, n)]
    for h in hoops: b = .012; out.append(strip([(.30, h - .045), (.385, h - .045), (.395, h - .045 + b), (.395, h + .045 - b), (.385, h + .045), (.30, h + .045)][::-1] if level == 0 else [(.30, h - .045), (.395, h - .045), (.395, h + .045), (.30, h + .045)][::-1], FRAME, n))
    for q in range(4):
        for i, (h, e) in enumerate(zip(hoops, hoops[1:])):
            m = (h + e) / 2; out += rolled([plate(rect(m - .27, m + .27, -.050, .050), .33, .378, FRAME, .008 if level == 0 else 0), lit([(m - .24, 0), (m + .24, 0)], .046, .3795)], 90 * q + 45 * (i % 2))
        if level == 0: out += [s for h in hoops for s in rolled([chunk(h - .030, h + .030, -.05, .05, .392, .405, STEEL, .004)], 90 * q + 22.5)]
    return out


def _far_drum(level):
    """From further away: the winding, its hoops while they can still be made out, the lights."""
    out = [strip([(.10, -1.34), (.35, -1.34), (.35, 1.34), (.10, 1.34)][::-1], RUBBER, (12, 8)[level - 2])]; out += [strip([(.34, h - .045), (.395, h - .045), (.395, h + .045), (.34, h + .045)][::-1], FRAME, 12) for h in (-1.30, -.65, 0, .65, 1.30)] if level == 2 else []
    for q in range(4): out += [s for i, m in enumerate((-.975, -.325, .325, .975)) for s in rolled([lit([(m - .24, 0), (m + .24, 0)], .06, .3795)], 90 * q + 45 * (i % 2))]
    return out


# ---------------------------------------------------------------- what stands still
class Body(HullPart):
    """The left half of the hull with everything on it."""
    HULL, GRAIN, SEED = BODY, .72, 9
    VISOR_OVER = [(-2.12, .62), (-2.05, .62), (-2.02, .67), (-2.02, 1.34), (-2.06, 1.42), (-2.06, 1.62), (-2.12, 1.62)]
    CHEEK_OVER = [(-2.10, -.42), (-1.80, -.42), (-1.66, -.29), (-1.66, .08), (-1.76, .16), (-2.02, .16), (-2.10, .24)]
    BOOT_OVER = [(-2.10, -1.32), (-1.76, -1.32), (-1.64, -1.21), (-1.64, -.80), (-1.72, -.71), (-2.10, -.71)]

    def solids(self):
        L = self.L; b = self.bevel; self.lids = [FLANK, behind(FLANK), CHEEK, behind(CHEEK), BOOT, behind(BOOT)]; slots = [q for p in shells() for q in p.slots(spare=.012, thick=.05)] if L < 2 else []; a0, a1 = BODY.a[0], BODY.a[-1]
        out = [plate(rect(a0, a1, KEEL, RAILS[0]), -.05, 0, SKIN, 0, slots), plate(rect(a0, a1, RAILS[0], TOP), -.05, 0, SKIN, 0, [WINDOW]), plate(shifted(WINDOW, -.045), -.10, .045, FRAME, b(.012), [WINDOW])]; self.keep(shifted(WINDOW, -.05), .002)
        for q in slots: self.keep(q, .025)
        out += self.fine([plate(shifted(q, -.022), 0, .012, FRAME, .004, [q]) for q in slots]) + [scale(rect(a - .07, a + .07, .33, 1.61), -.015, .070, .014, FRAME, L, rim=FRAME) for a in (-.49, .49)]     # the cage over the drum
        out += self._rails()
        for line, over in ((VISOR, self.VISOR_OVER), (CHEEK, self.CHEEK_OVER), (BOOT, self.BOOT_OVER)):
            for way in (lambda q: q, behind): out += self._armour(way(line), way(over), 0 if line is VISOR else .02)
        out += self._pipes() + self._column() + self.fine([q for w in (-1, 1) for a, s in ((-2.125, -.45), (-1.63, -.30), (-1.63, .08), (-2.125, .29), (-2.125, -1.37), (-1.62, -1.22), (-1.62, -.78), (-2.125, -.67)) for q in bolt(w * a, s, .126, .016)])
        if L < 2: out += plaque(-1.89, -.13, .1445, ("sign5", .11, 0, 0)) + plaque(1.89, -.13, .1445, ("sign1", .11, 0, 0)) + plaque(-1.90, -1.0, .1445, ("sign3", .09, 0, 0))
        ends = [(*sorted((w * 2.09, w * 1.46)), s0, s1, h) for w in (-1, 1) for s0, s1, h in ((-.62, .62, .058), (.66, 1.19, .080), (1.23, 1.70, .080))]
        return BODY.wrap(out + self.machinery(ends + [(-1.46, 1.46, -.62, .30, .040), (-2.14, 2.14, -1.19, -.66, .085), (-2.14, 2.14, KEEL + .02, -1.23, .085)])) + self._trough()

    def _rails(self):
        """What the doors run on, and the dark beam beside the armour on top, with a line of light."""
        b = self.bevel; out = []
        for s in RAILS:
            out += [plate(rect(-1.92, 1.92, s - .040, s + .040), 0, .040, FRAME, b(.008)), plate(rect(-1.90, 1.90, s - .020, s + .020), .038, .072, STEEL, b(.006))] + self.fine([chunk(a - .035, a + .035, s - .055, s + .055, 0, .052, FRAME, .008) for a in np.arange(-1.75, 1.8, .5)]); self.keep(rect(-1.94, 1.94, s - .045, s + .045), 0)
        beam = rect(-1.90, 1.90, TOP - .145, TOP); self.keep(beam); return out + [plate(beam, 0, .075, FRAME, 0)] + self.lights([([(-1.86, TOP - .122), (1.86, TOP - .122)], .022, .100)])

    def _armour(self, line, over, foot):
        """A plate that stands still, and one on it."""
        self.keep(shifted(line, .03), 0); how = dict(level=self.L, broad=1.5, corner=.008, fine=.003); return [scale(line, foot, .128, .022, PLATE, **how)] + ([scale(over, .126, .145, .013, PLATE, **how)] if self.L < 2 else [])

    def _pipes(self):
        """The rails it stands on, along the lower edges."""
        L = self.L; out = [plate(rect(-1.52, 1.52, -1.16, -.69), 0, .03, FRAME, self.bevel(.008))]; self.keep(rect(-1.52, 1.52, -1.16, -.69))
        if L < 2: out += [pipe([(-1.55, s, .085), (1.55, s, .085)], .052, material, 10 if L == 0 else 6) for s, material in ((-.80, STEEL), (-1.05, FRAME))] + [q for a in (-1.18, -.42, .42, 1.18) for q in [plate(rect(a - .09, a + .09, -1.15, -.70), .025, .155, FRAME, self.bevel(.018)), *bolt(a, -.925, .155, .024, STEEL, L)]]
        return out

    def _column(self):
        """Between the flanks: the display, lights above and below it."""
        self.keep(rect(-.25, .25, -.60, .24)); L = self.L
        return [scale([(-.20, -.24), (.20, -.24), (.20, .20), (-.20, .20)], 0, .060, .016, FRAME, L, rim=FRAME), plate(rect(-.23, .23, -.58, .235), 0, .022, FRAME, self.bevel(.006))] + flat_lamp([(-.15, -.33), (.15, -.33)], .040, .058, L, .022) + self.fine([chunk(-.16, .16, s - .018, s + .018, .02, .050, STEEL, .005) for s in (-.42, -.475, -.53)])

    def _trough(self):
        """The bed of the drum: two dark walls behind it, light in their corner, a bearing at each end."""
        x, y = DRUM; long = 1.42; wall = [plate(rect(-long, long, 0, .92), -.03, 0, SKIN, 0)]; out = moved(on("-x", wall), None, (-.10, .10, 0)) + moved(wall, np.array(((0, -1, 0), (0, 0, 1), (-1.0, 0, 0))), (-.10, .10, 0))
        out.append(Solid([(-.105, .20, -1.3), (-.105, .20, 1.3), (-.20, .105, 1.3), (-.20, .105, -1.3)], [(0, 1, 2, 3)], LIGHT, "Hide", [((.2, 0), (.2, 1), (.8, 1), (.8, 0))]))
        end = [plate([(-W + .02, y - .45), (-.10, y - .45), (-.10, W - .02), (-C, W - .02), (-W + .02, C)], 1.36, 1.44, FRAME, 0), strip([(.16, 1.34), (.20, 1.35), (.20, 1.37)], STEEL, 20 if self.L == 0 else 10).moved(None, (-x, y, 0))]; return out + end + mirror(end, 2)


def crown(level):
    """The armour along the top, a dark bridge between its halves."""
    how = dict(level=level, broad=1.4, corner=.008, fine=.003); d = .092; out = [scale(rect(a, e, TOP - d, TOP + d), .07, .145, .020, PLATE, **how) for a, e in ((-1.88, -.62), (.62, 1.88))]
    if level < 2:
        out += [scale(rect(-.60, .60, TOP - d, TOP + d), .07, .125, .014, FRAME, level, rim=FRAME)] + [chunk(a - .030, a + .030, TOP - .07, TOP + .07, .124, .145, STEEL if i % 2 else SKIN, .005) for i, a in enumerate(np.arange(-.54, .55, .09))]
        out += plaque(-1.25, TOP, .145, ("prototech", .085, 0, 0)) + plaque(1.25, TOP, .145, ("industrial", .085, 0, 0))
    return BODY.wrap(out)


def displays(level): one = on("-x", screen(.28, .28, level, bezel=.018, corner=.022), (-W - .058, -.02, 0)); return one + half_turn(one)


def still(level):
    half = Body(level).solids(); return half + mirror(half, 0) + crown(level) + Front(level).solids() + Tail(level).solids() + displays(level)


def far():
    """From very far: the hull, the outlines of the plates, the drums' light, the ends."""
    hull = BODY.sharp(); half = [Solid([(a, s, 0) for a in (BODY.a[0], BODY.a[-1]) for s in (KEEL, TOP)], [(0, 2, 3, 1)], SKIN)] + [lit([(w * 1.2, .92), (w * .4, .92)], .20, .147) for w in (-1, 1)]
    for line, n in ((VISOR, .13), (DOOR, .145), (behind(DOOR), .145), (behind(VISOR), .13), (CHEEK[:2] + FLANK[2:5] + CHEEK[-3:], .12), (behind(FLANK), .11), (BOOT, .13), (behind(BOOT), .13)): half.append(Solid([(a, s, n) for a, s in line], _triangles([list(enumerate(line))]), PLATE))
    half = hull.wrap(half); return half + mirror(half, 0) + far_front(W, C) + port(1.5, SIZE[2] / 2 - FLUSH, FRAME, 3) + [plate(rect(-1.0, 1.0, -1.0, 1.0), 2.18, 2.45, FRAME, 0)]


def WHOLE(level=0): return far() if level > 2 else still(level)
