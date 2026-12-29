"""What stands still on the hull of a smaller Prototech drive, at a level of detail: small machinery, dark covers, lights, all folded round it."""
from proto_deck import Mosaic, Part
from proto_shapes import band, box_of, lamp


class HullPart(Part):
    """HULL: what it is folded round; GRAIN: how large its small machinery is, in the Military's; SEED: which of all the ways to lay it out."""
    HULL, GRAIN, SEED = None, 1.0, 1

    def __init__(self, level): super().__init__(level); self.used, self.lids = [], []
    def bevel(self, b): return b if self.L == 0 else 0
    def keep(self, points, by=.01): a0, s0, a1, s1 = box_of(points); r = self.HULL.round; self.used += [(a0 - by, s0 - by + q, a1 + by, s1 + by + q) for q in (-r, 0, r)]

    def machinery(self, regions):
        """On everything not kept free. regions: (a0, a1, s0, s1, how high)."""
        if self.L > 1: return []
        k = self.GRAIN; m = Mosaic([tuple(q / k for q in u) for u in self.used], self.SEED, self.L, [[(a / k, s / k) for a, s, *_ in line] for line in self.lids])
        for region in regions: m.fill(*(q / k for q in region))
        return grown(m.out, k)

    def lights(self, paths):
        """Bars of light in dark frames: (path, width, height)."""
        out = []; g = self.GRAIN
        for path, wide, high in paths:
            out += flat_lamp(path, wide, high, self.L, .030 * g if wide > .05 * g else .016 * g)
            for p, q in zip(path, path[1:]): self.keep(band([p, q], wide + .07 * g, .03 * g), 0)
        return out


def flat_lamp(path, wide, high, level=0, frame=.035, foot=0.0):
    """A bar of light sunk so little into its frame that it shows from the side as well. high: from its foot."""
    return lamp(path, wide, foot + high, level, frame, foot, min(.022, wide * .28))


def grown(solids, k):
    """The same things k times as large."""
    out = []
    for s in solids: c = s.moved(); c.verts = c.verts * k; out.append(c)
    return out


def slices(line, count):
    """Rectangles that cover a slanting outline closely."""
    a0, _, a1, _ = box_of(line); out = []; p = [q[:2] for q in line]
    for i in range(count):
        x0, x1 = a0 + (a1 - a0) * i / count, a0 + (a1 - a0) * (i + 1) / count; s = [q[1] for q in p if x0 <= q[0] <= x1]
        for u, v in zip(p, p[1:] + p[:1]): s += [u[1] + (v[1] - u[1]) * (x - u[0]) / (v[0] - u[0]) for x in (x0, x1) if min(u[0], v[0]) < x < max(u[0], v[0])]
        out.append([(x0, min(s)), (x1, max(s))])
    return out
