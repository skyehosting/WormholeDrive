"""PROTOTECH PERFORMANCE, 750 km: a low, long body that narrows to the tail, 1.5 x 1.0 x 2.5 m, a small conveyor port in the middle of +z.

A round infinity mirror between two brackets of armour; one long blade down the back; behind it three pairs of plates. While it holds a wormhole the cowls draw back from the
mouth under the plates behind them, whose front edges rise like scoops and show light and fins; slim turbines turn in the flanks.
(1.25 m wide and high, a face of five cells of 25 cm would have no middle for the small port, which takes two.)"""
import functools
import math
import numpy as np
from kit import CHROME, FLUSH, STEEL, VORTEX, Solid, _triangles, lens, mirror, moved, on, pipe, plate, port, rect, screen, soft
from proto_hull import Hull
from proto_mouth import Mouth
from proto_part import HullPart, flat_lamp, slices
from proto_plates import Cover, Shell, drawn, hinged, lifted
from proto_shapes import FRAME, LIGHT, PLATE, SKIN, bolt, box_of, chunk, half_turn, lit, plaque, rolled, scale, shifted, split, strip

SIZE = (1.5, 1.0, 2.5)
GLASS, FACE = .335, -1.19                   # radius of the mirror; z of the front of its rim
BODY = Hull([(-.58, .10), (-.30, .375), (.30, .375), (.58, .10), (.58, -.09), (.35, -.375), (-.35, -.375), (-.58, -.09)], [(-1.10, .88, .90), (-.98, 1, 1), (1.04, .84, .72), (1.14, .76, .66)], fold=.005, near=.10, tile=2.2)
FOLD, FOOT = .10 + math.hypot(.28, .275), -.09 - math.hypot(.23, .285); TOP, KEEL = FOLD + .30, FOOT - .35      # s of the folds above and below, and of the middles next to them
WING = Hull([(-.655, .115), (-.50, .37), (.50, .37), (.655, .115), (.655, -.105), (.53, -.36), (-.53, -.36), (-.655, -.105)], [(-1.17, 1, 1), (-.84, 1, 1), (-.20, .93, .9)], fold=.005, near=.10, tile=2.2, straight=-1.0)     # what the blades beside the mouth are bent round
SLIT = [(-.42, -.066), (.40, -.052), (.52, .064), (-.30, .076)]             # the opening over the turbine
TURBINE = (-.383, .002, .05)
mouth = functools.partial(Mouth, GLASS, FACE, .45, -1.0, 20)

# ---------------------------------------------------------------- plates (a, s); left side, the right one is mirrored
IN = TOP - .115                             # where the plates end beside the blade down the back
COWL = [(-.985, .385), (-.90, .385), (-.72, .165), (-.075, .165), (-.205, .395), (-.46, .500), (-.46, IN), (-.985, IN)]
SCOOP = [(-.020, .165), (.555, .165), (.425, .395), (.195, .500), (.195, IN), (-.405, IN), (-.405, .530), (-.155, .425)]
FLAP = [(.610, .165), (.90, .165), (1.04, .30), (1.04, IN), (.25, IN), (.25, .530), (.475, .425)]
SILL = [(-.985, -.36), (-.985, FOOT - .10), (-.30, FOOT - .10), (-.145, -.36), (-.010, -.135), (-.70, -.135), (-.86, -.36)]
SKIRT = [(-.245, FOOT - .10), (.86, FOOT - .10), (1.04, -.36), (.92, -.135), (.045, -.135), (-.09, -.36)]
BLADE = [(-1.165, -.34), (-1.03, -.34), (-.80, -.125), (-.55, -.090), (-.47, .02), (-.55, .105), (-.88, .135), (-1.07, .37), (-1.165, .37)]
BLADE_RODS = (-.88, .005), (-.64, .005)
FRONT_EDGE = (-.30, -.105, .115, .33)       # s of the light on the blade's edge that faces the mouth


@functools.lru_cache(None)
def shells():
    o = .0765; bolts = lambda *at: [q for a, s in at for q in bolt(a, s, .073, .0055)]
    risen = lambda p, q, degrees: hinged(*BODY.place([(*p, .03), (*q, .03)]), degrees); back = lambda a, s: drawn(BODY.place([(a, s, .06)])[0], BODY.out(a, s), BODY.along(a, s) * .060 + BODY.out(a, s) * .004, .30)
    lip, main = sorted(split(COWL, (-.735, .10), (-.815, .70)), key=lambda p: box_of(p)[2]); vents = [[(q, .500), (q + .014, .500), (q + .014, .585), (q, .585)] for q in (-.900, -.872, -.844)]
    cowl = Cover(BODY, COWL, [([(-.715, .30), (-.655, .25), (-.19, .25), (-.27, .385), (-.52, .475), (-.52, IN - .06), (-.760, IN - .06)], .012)],
                 marks=plaque(-.950, .60, o - .0075, ("sign0", .026, 0, 0), angle=90) + bolts((-.955, .42), (-.12, .19), (-.68, .19), (-.86, .415)), sheets=[(main, 0.0, ()), (lip, -.006, vents)])
    scoop = Cover(BODY, SCOOP, [([(.075, .23), (.42, .23), (.34, .365), (.13, .465), (.13, IN - .055), (-.335, IN - .055), (-.335, .56), (-.075, .46)], .012)], ((-.05, .33), (-.29, .62)),
                  plaque(-.15, .585, o + .0105, ("sign6", .030, 0, 0)) + bolts((.50, .19), (-.375, .56), (.165, .65)))
    flap = Cover(BODY, FLAP, [([(.655, .23), (.87, .23), (.965, .32), (.965, IN - .055), (.32, IN - .055), (.32, .56), (.545, .46)], .012)], ((.60, .33), (.38, .62)),
                 plaque(.72, .560, o + .0105, ("750", .046, .055, .0), ("row", .016, -.095, .0)) + bolts((1.01, .32), (1.01, .65), (.28, .56)))
    sill = Cover(BODY, SILL, [([(-.80, -.42), (-.80, -.51), (-.36, -.51), (-.20, -.35), (-.11, -.19), (-.62, -.19), (-.72, -.37)], .010)], marks=plaque(-.90, -.44, o - .0015, ("sign4", .028, 0, 0)) + bolts((-.955, -.40), (-.05, -.16)))
    skirt = Cover(BODY, SKIRT, [([(-.10, -.51), (.83, -.51), (.96, -.36), (.87, -.19), (.14, -.19), (.02, -.35)], .010)], ((.04, -.24), (.02, -.46)), plaque(.80, -.33, o + .0085, ("sign2", .030, 0, 0)) + bolts((.08, -.16), (1.0, -.35)))
    return [Shell("Cowl", cowl, *back(-.6, .5)), Shell("Scoop", scoop, *risen((.50, .20), (.215, .64), 6.0)), Shell("Flap", flap, *risen((1.0, .20), (1.0, .64), 6.4)),
            Shell("Sill", sill, *back(-.6, -.3)), Shell("Skirt", skirt, *risen((.98, -.50), (.92, -.20), 4.2)), Shell("Blade", blade, *lifted((-.655, 0, -1.0), (-1, 0, 0), .024))]


def blade(level):
    """The armour beside the mouth: a bent blade that runs back along the flank, light on the edge that faces the mouth."""
    ridge = [(-1.11, -.26), (-1.05, -.26), (-.84, -.085), (-.62, -.055), (-.56, .02), (-.62, .070), (-.91, .090), (-1.08, .28), (-1.11, .28)]; o = .0365
    marks = plaque(-.985, .005, o + .0065, ("sign3", .044, 0, 0)) + [q for a, s in ((-1.135, .33), (-1.135, -.30), (-.505, .015)) for q in bolt(a, s, .034, .0055)]
    out = Cover(WING, BLADE, [(ridge, .008)], marks=marks, under=.006, outer=.035, chamfer=.010)(level)
    if level < 2:
        out += front_light(.0125, .0245) + WING.wrap([scale(shifted(BLADE, .022), -.022, .004, .004, FRAME, level, rim=FRAME)])
        for a, s in BLADE_RODS: top = WING.place([(a, s, -.018)])[0]; out += [pipe([top + (.115, 0, 0), top], .011, CHROME, 8 if level == 0 else 5), pipe([top + (.03, 0, 0), top], .020, FRAME, 8 if level == 0 else 5)]
    if level == 0:           # its inner side, which shows from the front
        out += WING.wrap([plate(rect(a, a + .012, -.24, .24), -.034, -.020, STEEL, 0) for a in (-1.13, -1.10, -1.07)] + [plate(rect(-1.03, -.72, s - .010, s + .010), -.036, -.020, FRAME, 0) for s in (-.06, .06)])
    return out


def front_light(n0, n1):
    """Light on the front end of the blade, looking to -z."""
    p = WING.place([(-1.1655, s, n) for n in (n0, n1) for s in FRONT_EDGE]); k = len(FRONT_EDGE); return [Solid(p, [(i, k + i, k + i + 1, i + 1) for i in range(k - 1)], LIGHT, "Hide", [((.2, 0), (.8, 0), (.8, 1), (.2, 1))] * (k - 1))]


# ---------------------------------------------------------------- what stands still
class Body(HullPart):
    """The left half of the hull with everything on it."""
    HULL, GRAIN, SEED = BODY, .42, 5

    def solids(self):
        L = self.L; b = self.bevel; self.lids = [COWL, SCOOP, FLAP, SILL, SKIRT]; slots = [q for p in shells() for q in p.slots()] + [soft(rect(a - .020, a + .020, s - .020, s + .020), .008, 1) for a, s in BLADE_RODS] if L < 2 else []
        out = [plate(rect(-1.10, 1.14, KEEL, TOP), -.022, 0, SKIN, 0, [SLIT] + slots)] + self.fine([plate(shifted(q, -.010), 0, .012, FRAME, .003, [q]) for q in slots]); self.holes = [box_of(q) for q in slots]
        for q in slots: self.keep(q, .012)
        frame = shifted(SLIT, -.024); out.append(plate(frame, -.034, .024, FRAME, b(.007), [SLIT]))
        for q in slices(frame, 8 if L == 0 else 4): self.keep(q, .001)
        self.keep([(-1.0, TOP - .085), (1.10, TOP + .02)])
        out += self.lights([([(-.952, .40), (-.952, IN - .01)], .026, .028), ([(-.952, -.38), (-.952, FOOT - .075)], .026, .028), ([(-.045, .19), (-.180, .410), (-.432, .515), (-.432, IN - .01)], .014, .028), ([(.585, .19), (.450, .410), (.222, .515), (.222, IN - .01)], .014, .028),
                            ([(.020, -.155), (-.118, -.36), (-.255, -.52)], .014, .028), ([(-.92, IN + .020), (1.0, IN + .020)], .010, .030), ([(-.90, KEEL + .100), (.96, KEEL + .100)], .012, .028)]); self.keep([(-.97, KEEL - .01), (1.06, KEEL + .080)])
        console = rect(.63, .81, -.09, .115); self.keep(console, .002); out.append(scale(console, 0, .022, .006, FRAME, L, rim=FRAME))     # what the display stands on
        return BODY.wrap(out + self._fins() + self.machinery([(-1.08, 1.12, KEEL + .02, FOOT, .029), (-1.08, 1.12, FOOT, -.14, .029), (-1.08, 1.12, -.14, .17, .046), (-1.08, 1.12, .17, FOLD, .029), (-1.08, 1.12, FOLD, IN, .029)]))

    def _fins(self):
        """Cooling fins right behind the front edges of the plates that rise, a line of light among them."""
        out = []
        for a, s0, s1 in ((-.33, .53, IN - .01), (-.02, .20, .38), (.32, .53, IN - .01), (.62, .20, .38)) if self.L < 2 else ():
            self.keep(rect(a - .01, a + .16, s0, s1), 0); out.append(lit([(a + .085, s0), (a + .085, s1)], .020, .012)); k = round((s1 - s0) / (.021 if self.L == 0 else .042))
            out += [chunk(a, a + .15, s - .0045, s + .0045, 0, .029, STEEL, 0) for s in (s0 + (s1 - s0) * (i + .5) / k for i in range(k)) if not any(h[0] - .015 < a + .15 and h[2] + .015 > a and h[1] - .018 < s < h[3] + .018 for h in self.holes)]
        return out


def collar(level):
    """The back of the mouth and what is on its barrel: ribs, and a clamp with a light on each quarter."""
    out = [strip([(.36, -.97), (.45, -1.0)][::-1], FRAME, (52, 28, 16)[min(level, 2)])]
    if level == 0:
        for i in range(48):
            if i % 12 not in (5, 6): out += rolled([chunk(-1.115, -1.020, -.010, .010, .4485, .4570, SKIN, 0)], 7.5 * i + 3.75)
        for q in (45, 135, 225, 315): out += rolled([chunk(-1.125, -1.010, -.048, .048, .4460, .4620, FRAME, .004), chunk(-1.100, -1.035, -.030, .030, .461, .4660, STEEL, .002)], q)
    return out


def spine(level):
    """The long blades down the back and along the belly."""
    how = dict(level=level, broad=1.5, corner=.004, fine=.002); back = [(-1.0, TOP - .075), (.70, TOP - .075), (1.0, TOP - .055), (1.09, TOP - .02), (1.09, TOP + .02), (1.0, TOP + .055), (.70, TOP + .075), (-1.0, TOP + .075)]
    keel = [(a, KEEL + s) for a, s in ((-.94, -.070), (.92, -.070), (1.04, -.03), (1.04, .03), (.92, .070), (-.94, .070), (-.97, .04), (-.97, -.04))]; out = [scale(back, 0, .078, .012, **how), scale(keel, 0, .052, .010, **how)]
    if level < 2: out += plaque(-.36, TOP, .078, ("prototech", .050, -.115, 0), ("perf", .050, .295, 0), room=.40) + plaque(.62, TOP, .078, ("row", .020, 0, 0)) + plaque(.86, KEEL, .052, ("sign5", .040, 0, 0))
    return BODY.wrap(out)


def tail(level):
    """The small port in the middle, lights beside it that answer the blades at the front."""
    b = .008 if level == 0 else 0; hole = soft(rect(-.258, .258, -.258, .258), .07, (4, 2, 1)[min(level, 2)]); eight = lambda w, h, c: [(-w, -h + c), (-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c)]
    end = [(-.472, .095), (-.30, .275), (.30, .275), (.472, .095), (.472, -.085), (.33, -.275), (-.33, -.275), (-.472, -.085)]
    out = port(.5, SIZE[2] / 2 - FLUSH, FRAME, level) + [plate(eight(.300, .300, .105), 1.10, 1.2445, FRAME, b, [hole] if level < 2 else ()), plate(eight(.330, .315, .115), 1.06, 1.180, FRAME, b), plate(end, 1.10, 1.150, FRAME, b)]
    for w in (-1, 1):
        out += moved(flat_lamp([(w * .385, .165), (w * .432, .075), (w * .432, -.070), (w * .392, -.160)][::w], .022, .030, level, .012), None, (0, 0, 1.150))
        if level == 0: out += moved([chunk(w * .318 - .008, w * .318 + .008, y - .035, y + .035, 0, .010, STEEL, .003) for y in (-.18, 0, .18)], None, (0, 0, 1.180))
    return out


def displays(level): one = lambda z: on("-x", screen(.112, .112, level, bezel=.016, corner=.014), (-.529, .010, z)); return one(.72) + half_turn(one(-.72))


def still(level):
    half = Body(level).solids(); return half + mirror(half, 0) + spine(level) + mouth(level).still() + collar(level) + tail(level) + displays(level)


def far():
    """From very far: the hull, the outlines of the plates, the lights, the eye."""
    body, wing = BODY.sharp(), WING.sharp(); lid = lambda hull, line, n: hull.wrap([Solid([(a, s, n) for a, s in line], _triangles([list(enumerate(line))]), PLATE)]); behind = lid(wing, BLADE, 0)
    for q in behind: q.faces = [f[::-1] for f in q.faces]; q.uv = [u[::-1] for u in q.uv]
    half = body.wrap([Solid([(a, s, 0) for a in (-1.10, 1.14) for s in (KEEL, TOP)], [(0, 2, 3, 1)], SKIN), lit([(-.35, 0), (.35, 0)], .06, .006)]) + [q for l in (COWL, SCOOP, FLAP, SILL[:3] + SKIRT[1:4] + SILL[-2:]) for q in lid(body, l, .075)] + lid(wing, BLADE, .035) + behind + front_light(0, .035)
    return half + mirror(half, 0) + lid(body, [(-1.0, TOP - .075), (1.09, TOP - .03), (1.09, TOP + .03), (-1.0, TOP + .075)], .078) + [strip([(.36, -.98), (.45, -1.0), (.45, -1.15), (.37, -1.19)][::-1], FRAME, 8), plate(rect(-.30, .30, -.30, .30), 1.10, 1.21, FRAME, 0)] \
        + on("-z", [q for q in lens(GLASS, 3, FRAME, .09, ring=1.10) if q.material == VORTEX], (0, 0, -1.20)) + port(.5, SIZE[2] / 2 - FLUSH, FRAME, 3)


def turbine(level):
    """A slim drum in the flank: four times the same round its axis."""
    out = [strip([(.02, -.40), (.055, -.40), (.070, -.38), (.070, .38), (.055, .40), (.02, .40)][::-1], FRAME, (24, 12)[min(level, 1)])]
    for q in range(4): out += rolled([lit([(-.35, 0), (.35, 0)], .022, .0735)] + ([chunk(a - .010, a + .010, -.045, .045, .062, .078, STEEL, .003) for a in np.arange(-.33, .34, .11)] if level == 0 else []), 90 * q)
    return out


def WHOLE(level=0): return far() if level > 2 else still(level)
