"""Both ends of the Prototech Industrial: in front the mirror, a round status panel above on its side and an air intake below; the large conveyor port behind."""
import functools
import math
import numpy as np
from kit import BLACK, FLUSH, GLASS as PANE, STEEL, VORTEX, Solid, area, circle, decal, mirror, moved, on, plate, port, rect, soft, turn
from proto_deck import Part
from proto_mouth import Mouth, arc
from proto_part import flat_lamp
from proto_shapes import FRAME, LIGHT, PLATE, bolt, chunk, plaque, scale, strip

GLASS, FACE, REACH, SIDE = .75, -2.385, .98, -.22     # the mirror: radius of the glass, z of its rim, radius of the outermost hoop, its x
PANEL, INTAKE, ROUND = (.875, .835), (.875, -.835), .325     # middles of the two round things, how large they are
mouth = functools.partial(Mouth, GLASS, FACE, REACH, -2.18, 28)


def eight(w, h, c): return [(-w, -h + c), (-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c)]
def to_front(solids): return on("-z", mirror(solids, 1))          # drawn as seen from inside, above and below as they are


class Front(Part):
    HOW = dict(broad=1.4, corner=.008, fine=.003)

    def solids(self):
        L = self.L; n = self.steps(40, 24, 14); r = .80; hole = [(SIDE + r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]; w, h, c = 1.04 * .97, 1.04 * .97, 1.04 * .97 - .64
        wall = [(-w, .64), (-.64, h), (.64, h), (w, .64), (w, -.64), (.64, -h), (-.64, -h), (-w, -.64)]; out = moved(mouth(L).still(), None, (SIDE, 0, 0)) + on("-z", [plate(wall, 2.10, 2.20, FRAME, .02 if L == 0 else 0, [hole])])
        face = self._armour() + moved(self._housing() + self._panel(), None, (*PANEL, 0)) + moved(self._housing() + self._intake(), None, (*INTAKE, 0)); return out + to_front(face + self.fine(self._details()))

    def _armour(self):
        """Plates above and below the mirror, a post with a light between the round things."""
        L = self.L; k = self.steps(9, 5, 3); upper = [(SIDE + 1.006 * math.cos(math.radians(160 - 94 * i / k)), 1.006 * math.sin(math.radians(160 - 94 * i / k))) for i in range(k + 1)] + [(.30, .985), (.44, 1.10), (.44, 1.19), (-.68, 1.19), (-1.19, .68), (-1.19, .36)]; out = []
        for line, w in ((upper, 1), ([(x, -y) for x, y in upper][::-1], -1)):
            out.append(scale(line, 2.16, 2.375, .022, PLATE, L, **self.HOW))
            if L < 2: out.append(scale([(-1.13, w * .74), (-.74, w * 1.13), (-.60, w * 1.13), (-.66, w * 1.02), (-1.02, w * .66), (-1.13, w * .60)][::-w], 2.373, 2.392, .012, PLATE, L, **self.HOW))
        post = [(.83, -.44), (1.06, -.44), (1.19, -.32), (1.19, .32), (1.06, .44), (.83, .44), (.795, .30), (.795, -.30)]; return out + [scale(post, 2.16, 2.345, .022, PLATE, L, **self.HOW)] + flat_lamp([(.875, -.30), (.875, .30)], .050, .040, L, .020, 2.340)

    def _details(self):
        bolts = [q for x, y in ((1.06, .36), (1.06, -.36), (1.13, .28), (1.13, -.28)) for q in bolt(x, y, 2.343, .014)] + [q for x, y in ((-1.13, .46), (-.44, 1.13), (.36, 1.14), (-1.13, -.46), (-.44, -1.13), (.36, -1.14)) for q in bolt(x, y, 2.373, .014)]
        return plaque(1.055, 0, 2.3445, ("sign6", .10, .20, 0), ("row", .045, -.08, 0), angle=90) + bolts + [chunk(-.10 + .07 * i, -.10 + .07 * i + .034, w * 1.04 - .035, w * 1.04 + .035, 2.373, 2.380, FRAME, .002) for i in range(5) for w in (-1, 1)]

    def _housing(self):
        """What both round things stand in: a dark eight-sided foot, a round hoop."""
        r = ROUND; n = self.steps(36, 20, 12); c = .012; foot = [(r * 1.045 * math.cos(math.radians(22.5 + 45 * i)), r * 1.045 * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
        return [plate(foot, 2.16, 2.27, FRAME, .018 if self.L == 0 else 0, [circle(r * .80, n)]), strip([(r * .98, 2.26), (r * .98, 2.36 - c), (r * .98 - c, 2.36), (r * .83 + c, 2.36), (r * .83, 2.36 - c), (r * .83, 2.20)], FRAME, n)] \
            + self.fine([q for i in range(8) for q in bolt(r * .905 * math.cos(math.radians(45 * i)), r * .905 * math.sin(math.radians(45 * i)), 2.36, .012, STEEL)])

    def _panel(self):
        """The status panel: the state's sign, a ring of light round it, under glass."""
        L = self.L; r = ROUND * .83; n = self.steps(36, 20, 12); out = [plate(circle(r, n), 2.28, 2.30, BLACK, 0)] + decal("status", r * 1.20, None, 0, 0, 2.302)
        if L < 2: out += mirror([arc(r * .88, r * .95, -2.303, 45 * a + 3, 45 * a + 42, L) for a in range(8)], 2)
        return out + self.fine([plate(circle(r * .995, n), 2.335, 2.342, PANE, .003)])

    def _intake(self):
        """Light at the back, the wheel (it turns) in front of it, three struts."""
        r = ROUND * .83; n = self.steps(36, 20, 12); glow = Solid([(q * math.cos(2 * math.pi * i / n), q * math.sin(2 * math.pi * i / n), 2.205) for q in (r * .62, r * .92) for i in range(n)], [(i, (i + 1) % n, n + (i + 1) % n, n + i)[::-1] for i in range(n)], LIGHT, "Hide", [((.2, 0), (.2, 1), (.8, 1), (.8, 0))] * n)
        return [plate(circle(r, n), 2.18, 2.20, BLACK, 0), glow] + self.fine([plate(rect(.03, r, -.011, .011), 2.325, 2.345, FRAME, .004).moved(turn("z", 90 + 120 * i)) for i in range(3)] + [plate(circle(.05, 12), 2.32, 2.350, FRAME, .008)])


def fan(level):
    """The wheel in the intake: eight blades."""
    out = [strip([(.075, -.02), (.055, -.05), (0, -.06)], FRAME, 12)]; z = np.array((0, 0, 1.0))
    for i in range(8):
        g = math.radians(45 * i); u, v = np.array((math.cos(g), math.sin(g), 0)), np.array((-math.sin(g), math.cos(g), 0)); p = [u * .06 - v * .022 + z * .030, u * .06 + v * .022 - z * .030, u * .225 + v * .070 - z * .030, u * .225 - v * .035 + z * .030]
        out.append(Solid([q + z * h for h in (-.004, .004) for q in p], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], STEEL, "Hide"))
    return out


class Tail(Part):
    """The large port in the middle, armour on the corners, lights between them."""

    def solids(self):
        L = self.L; b = .018 if L == 0 else 0; hole = soft(rect(-.76, .76, -.76, .76), .215, self.steps(4, 2, 1)); out = port(1.5, 2.5 - FLUSH, FRAME, L) + [plate(eight(.93, .93, .30), 2.10, 2.4765, FRAME, b, [hole] if L < 2 else ()), plate(eight(1.02, 1.02, .38), 2.10, 2.30, FRAME, b)]
        corner = [(-1.19, .42), (-1.055, .42), (-1.035, .62), (-.62, 1.035), (-.42, 1.055), (-.42, 1.19), (-.68, 1.19), (-1.19, .68)]; corner = corner[::-1] if area(corner) < 0 else corner
        part = [scale(corner, 2.12, 2.40, .020, PLATE, L, **Front.HOW)] + flat_lamp([(-.27, 1.115), (.27, 1.115)], .062, .060, L, .030, 2.26) + [chunk(-.40, .40, 1.05, 1.18, 2.10, 2.27, FRAME, .012 if L == 0 else 0)]
        part += self.fine([s for x, y in ((-1.12, .50), (-.50, 1.12), (-.95, .92)) for s in bolt(x, y, 2.398, .014)] + [chunk(x - .02, x + .02, .945, 1.005, 2.29, 2.312, STEEL, .004) for x in (-.36, -.18, 0, .18, .36)])
        return out + [s for q in range(4) for s in moved(part, turn("z", 90 * q))]


def far_front(w, c):
    """From very far. w, c: half the width of the hull, and where its corners are cut."""
    ring = [(math.cos(math.pi * i / 6), math.sin(math.pi * i / 6)) for i in range(12)]; eye = Solid([(SIDE + GLASS * 1.02 * x, GLASS * 1.02 * y, 2.372) for x, y in ring], [tuple(range(12))], VORTEX, "Hide", [tuple(ring)])
    wall = plate([(-w, c), (-c, w), (c, w), (w, c), (w, -c), (c, -w), (-c, -w), (-w, -c)], 2.10, 2.30, PLATE, 0); return on("-z", [wall, plate([(p + SIDE, q) for p, q in circle(REACH, 10)], 2.25, 2.37, FRAME, 0), eye]) + to_front(decal("status", .32, None, *PANEL, 2.305))
