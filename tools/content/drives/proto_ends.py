"""What is seen of a Prototech drive's machine: the core in its windows, the eye in front, the port behind."""
import math
import numpy as np
from kit import BLACK, FLUSH, PLASTIC_DARK, STEEL, Solid, lens, moved, on, plate, port, rect, soft, turn, turned
from proto_deck import Part
from proto_shapes import FRAME, LIGHT, SKIN, bolt, chunk, half_turn, lamp, lit, scale, strip
from proto_skin import BODY

EYE = 1.15                               # radius of the glass


class Core(Part):
    """What is seen in the windows: a stepped, ribbed barrel round the throat. Two of its drums turn."""
    ROTORS = (-.95, .95); HALF = .56

    def _ring(self, r, z0, z1, material=FRAME, c=.012, foot=1.28):
        """A ring of the barrel, only where the windows show it."""
        line = [(foot, z0), (r - c, z0), (r, z0 + c), (r, z1 - c), (r - c, z1), (foot, z1)] if self.L == 0 else [(foot, z0), (r, z0), (r, z1), (foot, z1)]; return [strip(line, material, self.steps(48, 26, 14), m - 43, m + 43) for m in (0, 180)]

    def _staves(self, r, z0, z1, count, high=.05, material=FRAME, all_round=False):
        """Bars side by side round a drum; only where a window shows them, unless it turns."""
        if self.L > 1: return []
        per = 360 / count; half = math.radians(per * .43) * (r + high); one = on("+x", [chunk(-half, half, z0, z1, r - .02, r + high, material, .010 if self.L == 0 else 0)])
        return [s for i in range(count) if all_round or abs((per * (i + .5) + 90) % 180 - 90) < 46 for s in moved(one, turn("z", per * (i + .5)))]

    def solids(self):
        steel = STEEL if self.L == 0 else FRAME; rows = [(1.40, 0, .06), (1.52, .10, .16), (1.40, .06, .30, SKIN), (1.56, .20, .30), (1.60, .32, .37, steel, .008), (1.60, 1.53, 1.60, steel, .008), (1.36, 1.60, 1.96, SKIN), (1.58, 1.98, 2.06), (1.44, 2.06, 2.95, SKIN), (1.60, 2.48, 2.54)]
        half = [s for q in rows for s in self._ring(*q)] + [s for i in range(5) for s in self._ring(1.50 + .04 * (i % 2), 1.63 + i * .065, 1.665 + i * .065, c=.006, foot=1.36)] + self._staves(1.44, 2.10, 2.46, 18, .10) + self._staves(1.44, 2.56, 2.92, 24, .13, SKIN)
        out = half + moved(half, turn("y", 180)); one = self._bridge(); return out + one + half_turn(one)

    def _bridge(self):
        """The lit bar that stands before the turning drum, held by the still rings at both sides, and two small boxes."""
        L = self.L; b = .012 if L == 0 else 0; bar = [plate([(-1.62, -.12), (-1.50, -.21), (-.40, -.21), (-.28, -.12), (-.28, .12), (-.40, .21), (-1.50, .21), (-1.62, .12)], 1.585, 1.665, FRAME, b, [rect(-1.42, -.48, -.088, .088)])]; bar.append(lit([(-1.43, 0), (-.47, 0)], .182, 1.640))
        small = [plate(rect(-1.20, -.70, -.13, .13), 1.585, 1.66, FRAME, b), plate(rect(-1.60, -.30, -.035, .035), 1.55, 1.60, FRAME, 0)] + ([chunk(-1.12 + i * .095, -1.06 + i * .095, -.07, .07, 1.655, 1.675, PLASTIC_DARK, .006) for i in range(4)] + bolt(-.74, .09, 1.66, .012, STEEL) + bolt(-.74, -.09, 1.66, .012, STEEL) if L == 0 else []) + [lit([(-1.10, -.105), (-.80, -.105)], .018, 1.6615)]
        put = lambda part, g: moved(on("-x", part), turn("z", g)); return on("-x", bar) + put(small, 24) + put(small, -24)

    def rotor(self):
        """One drum, its middle at z = 0."""
        h = self.HALF; out = [strip([(1.28, -h), (1.42, -h), (1.42, h), (1.28, h)], SKIN, self.steps(48, 24, 12))]
        for z0, z1, count, high in ((-h + .02, -.20, 20, .10), (-.17, .17, 16, .07), (.20, h - .02, 20, .10)): out += self._staves(1.42, z0, z1, count, high, FRAME, True)
        return out + ([Solid(q.verts, q.faces, LIGHT, "Hide", [((.4, .3), (.6, .3), (.6, .7), (.4, .7))[:len(f)] for f in q.faces]) for q in (turned([(1.41, -.16), (1.462, -.16), (1.462, .16), (1.41, .16)], LIGHT, 0, a - .9, a + .9, steps=360) for a in range(0, 360, 45))] if self.L < 2 else [])


class Eye(Part):
    """The front: the mirror, a turning ring with lit arcs, two still rings, and between the corner plates four blocks with a small lit window."""
    FACE = -4.83
    def solids(self):
        L = self.L; k = self.steps(52, 28, 14); out = on("-z", lens(EYE, L, FRAME, .30, ring=1.10, bulge=.2, hologram="-3000"), (0, 0, self.FACE))
        out += [turned([(1.27, -4.50), (1.72, -4.50), (1.72, -4.40), (1.27, -4.40)][::-1], FRAME, L, steps=k), self._hoop(1.435, 1.505, -4.80, k), self._hoop(1.515, 1.60, -4.74, k), self._hoop(1.61, 1.70, -4.67, k)]
        if L < 2:
            out += [self._arc(1.545, 1.572, -4.7415, a - w, a + w) for a in (45, 135, 225, 315) for w in (26,)]
            tooth = [chunk(1.625, 1.69, -.075, .075, 0, .035, FRAME, .010 if L == 0 else 0)] + bolt(1.655, .112, .0, .014, STEEL, L); tooth = on("-z", tooth, (0, 0, -4.67)); out += [s for i in range(24) for s in moved(tooth, turn("z", 15 * i + 7.5))]
            notch = on("-z", [chunk(1.445, 1.495, -.02, .02, 0, .012, STEEL, .004)], (0, 0, -4.80)); out += [s for i in range(self.steps(24, 0)) for s in moved(notch, turn("z", 15 * i))]
        return out + [s for q in range(4) for s in moved(BODY.wrap(self._gate()), turn("z", 90 * q))]

    def _hoop(self, r0, r1, z, k, foot=-4.45, c=.010):
        return strip([(r1, foot), (r1, z + c), (r1 - c, z), (r0 + c, z), (r0, z + c), (r0, foot)][::-1] if self.L == 0 else [(r0, foot), (r0, z), (r1, z), (r1, foot)], FRAME, k)

    def _arc(self, r0, r1, z, start, end):
        """A flat arc of light that looks to the front, brightest in its middle."""
        n = max(2, round((end - start) / self.steps(5, 10))); v = [(r * math.cos(math.radians(start + (end - start) * i / n)), r * math.sin(math.radians(start + (end - start) * i / n)), z) for r in (r0, r1) for i in range(n + 1)]
        return Solid(v, [(i, n + 1 + i, n + 2 + i, i + 1)[::-1] for i in range(n)], LIGHT, "Hide", [((.2, 0), (.2, 1), (.8, 1), (.8, 0))[::-1]] * n)

    def _gate(self):
        """The dark block between two corner plates (drawn on -x): a small lit window that looks forward, stepped side cheeks."""
        L = self.L; out = [scale([(-4.66, -.70), (-4.30, -.78), (-4.16, -.66), (-4.16, .66), (-4.30, .78), (-4.66, .70)], 0, .13, .03, FRAME, L, rim=FRAME)] + moved(lamp([(-4.42, -.15), (-4.42, .15)], .10, .085, L, .05), None, (0, 0, .125)) + lamp([(-3.92, -.62), (-3.92, .62)], .125, .14, L, .045)
        if L == 0: out += [chunk(-4.60, -4.24, w * .46 - .13, w * .46 + .13, .128, .165, SKIN, .012) for w in (1, -1)] + [chunk(-4.56 + i * .075, -4.52 + i * .075, w * .46 - .09, w * .46 + .09, .163, .178, FRAME, .006) for w in (1, -1) for i in range(4)] + [chunk(-4.64, -4.20, w * .275 - .012, w * .275 + .012, .128, .15, STEEL, .004) for w in (1, -1)]
        return out

    def rotor(self):
        """The ring next to the eye. Four times the same, so a quarter turn closes the loop."""
        L = self.L; out = [self._hoop(1.285, 1.425, -4.765, self.steps(52, 28, 16), -4.55)]
        for q in range(4 if L < 2 else 0):
            for a, w in ((10, 7), (30, 9), (52, 7), (74, 9)): out.append(self._arc(1.335, 1.375, -4.7665, 90 * q + a - w, 90 * q + a + w))
            if L == 0: out += [s for a in (20, 41, 63, 87) for s in moved(on("-z", [chunk(1.31, 1.40, -.018, .018, 0, .016, STEEL, .004)], (0, 0, -4.765)), turn("z", 90 * q + a))]
        return out


class Tail(Part):
    """The large conveyor port in nested rings, stepped back from it, and the lit slots on the four flats between the plates."""
    def solids(self):
        L = self.L; k = self.steps(52, 28, 14); face = 5 - FLUSH; hole = soft(rect(-.76, .76, -.76, .76), .215, self.steps(4, 2, 1)); b = .02 if L == 0 else 0
        out = port(1.5, face, FRAME, L) + [plate(rect(-1.0, 1.0, -1.0, 1.0), 4.70, 4.80, BLACK, 0)] + [plate(self._octagon(1.10), 4.50, 4.974, FRAME, b, [hole] if L < 2 else (), 1), plate(self._octagon(1.17), 4.50, 4.885, FRAME, b, [self._octagon(1.08)[::-1]] if L < 2 else ())]
        ring = lambda r0, r1, z, foot=4.42, c=.010: strip([(r1, foot), (r1, z - c), (r1 - c, z), (r0 + c, z), (r0, z - c), (r0, foot)] if L == 0 else [(r1, foot), (r1, z), (r0, z), (r0, foot)], FRAME, k)
        out += [ring(1.0, 1.36, 4.78), ring(1.37, 1.455, 4.835), ring(1.465, 1.57, 4.70), ring(1.0, 1.61, 4.46, 4.36)]
        if L < 2:
            arcs = [Eye(L)._arc(1.285, 1.315, -4.7815, a - 17, a + 17) for a in (0, 45, 90, 135, 180, 225, 270, 315)]; out += half_turn(arcs)
            tooth = moved([chunk(1.48, 1.56, -.085, .085, 0, .04, FRAME, .010 if L == 0 else 0)], None, (0, 0, 4.70)); out += [s for i in range(24) for s in moved(tooth, turn("z", 15 * i + 7.5))]
        if L == 0:
            out += [s for i in range(4) for s in moved([chunk(.86, 1.05, -.30, .30, 0, .012, SKIN, .006)] + bolt(1.0, .36, 0, .018, STEEL) + bolt(1.0, -.36, 0, .018, STEEL), turn("z", 90 * i), (0, 0, 4.974))]
        return out + [s for q in range(4) for s in moved(BODY.wrap(self._gate()), turn("z", 90 * q))]

    def _octagon(self, r): return [(r / math.cos(math.pi / 8) * math.cos(math.radians(22.5 + 45 * i)), r / math.cos(math.pi / 8) * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]

    def _gate(self):
        L = self.L; out = [scale([(3.90, -.62), (4.26, -.70), (4.26, .70), (3.90, .62)], 0, .16, .03, FRAME, L, rim=FRAME), scale([(4.50, -.66), (4.82, -.58), (4.82, .58), (4.50, .66)], 0, .10, .02, FRAME, L, rim=FRAME)] + lamp([(4.385, -.66), (4.385, .66)], .085, .10, L)
        if L == 0: out += [chunk(3.97, 4.20, q - .11, q + .11, .158, .185, SKIN, .012) for q in (-.42, -.14, .14, .42)] + [chunk(4.58, 4.76, q - .05, q + .05, .098, .115, PLASTIC_DARK, .008) for q in np.arange(-.42, .43, .14)]
        return out
