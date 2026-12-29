"""The front of the smaller Prototech drives round their infinity mirror: housing, glass, a ring that turns with arcs of light on it, still hoops with teeth outside."""
import math
from kit import STEEL, Solid, lens, moved, on, turn
from proto_shapes import FRAME, LIGHT, bolt, chunk, strip

ARCS = (10, 7), (30, 9), (52, 7), (74, 9)      # the light on the ring that turns: middle and half in degrees, the same in every quarter


class Mouth:
    """It looks to -z. r: radius of the glass; face: z of its rim; reach: radius of the outermost hoop; foot: z where all of it ends inside; teeth: how many blocks stand on that hoop."""

    def __init__(self, r, face, reach, foot, teeth, level):
        self.r, self.face, self.reach, self.foot, self.teeth, self.L = r, face, reach, foot, teeth, level; self.k = r / 1.15; self.n = (52, 28, 16)[min(level, 2)]; self.turning = r * 1.105, r * 1.235

    def _hoop(self, r0, r1, z, foot=None):
        c = .010 * self.k; foot = self.foot if foot is None else foot
        return strip([(r1, foot), (r1, z + c), (r1 - c, z), (r0 + c, z), (r0, z + c), (r0, foot)][::-1] if self.L == 0 else [(r0, foot), (r0, z), (r1, z), (r1, foot)], FRAME, self.n)

    def still(self):
        k, L, z = self.k, self.L, self.face; out = on("-z", lens(self.r, L, FRAME, .30 * k, ring=1.09, bulge=.2), (0, 0, z)); r = self.turning[1] + .010 * k; left = self.reach - r; a, b, c = r + left * .30, r + left * .62, self.reach
        out += [self._hoop(r, a - .010 * k, z + .030 * k), self._hoop(a, b - .010 * k, z + .090 * k), self._hoop(b, c, z + .160 * k)]
        if L < 2:
            m, w, t = (a + b) / 2, (b - a) * .16, (c - b) * .36; out += [arc(m - w, m + w, z + .0885 * k, q - 26, q + 26, L) for q in (45, 135, 225, 315)]
            tooth = on("-z", [chunk((b + c) / 2 - t, (b + c) / 2 + t, -.075 * k, .075 * k, 0, .030 * k, FRAME, .010 * k if L == 0 else 0)] + bolt((b + c) / 2, .115 * k, 0, .013 * k, STEEL, L), (0, 0, z + .160 * k)); out += [s for i in range(self.teeth) for s in moved(tooth, turn("z", 360 / self.teeth * (i + .5)))]
        if L == 0:
            notch = on("-z", [chunk(r + .012 * k, a - .022 * k, -.02 * k, .02 * k, 0, .012 * k, STEEL, .004 * k)], (0, 0, z + .030 * k)); out += [s for i in range(24) for s in moved(notch, turn("z", 15 * i))]
        return out

    def rotor(self):
        """The ring next to the mirror; four times the same, so that a quarter turn closes the loop."""
        k, L, z = self.k, self.L, self.face; r0, r1 = self.turning; out = [self._hoop(r0, r1, z + .065 * k, z + .27 * k)]; m = (r0 + r1) / 2
        for q in range(4 if L < 2 else 0):
            out += [arc(m - .020 * k, m + .020 * k, z + .0635 * k, 90 * q + a - w, 90 * q + a + w, L) for a, w in ARCS]; ends = [a - w for a, w in ARCS[1:]] + [ARCS[0][0] - ARCS[0][1] + 90]
            if L == 0: out += [s for (a, w), e in zip(ARCS, ends) for s in moved(on("-z", [chunk(m - .045 * k, m + .045 * k, -.016 * k, .016 * k, 0, .016 * k, STEEL, .004 * k)], (0, 0, z + .065 * k)), turn("z", 90 * q + (a + w + e) / 2))]
        return out


def arc(r0, r1, z, start, end, level=0):
    """A flat arc of light that looks to the front, brightest along its middle."""
    n = max(2, round((end - start) / (5 if level == 0 else 10))); v = [(r * math.cos(t), r * math.sin(t), z) for r in (r0, r1) for i in range(n + 1) for t in [math.radians(start + (end - start) * i / n)]]
    return Solid(v, [(i, n + 1 + i, n + 2 + i, i + 1)[::-1] for i in range(n)], LIGHT, "Hide", [((.2, 0), (.2, 1), (.8, 1), (.8, 0))[::-1]] * n)
