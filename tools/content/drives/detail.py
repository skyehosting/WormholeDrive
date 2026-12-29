"""The kit's parts at one level of detail. A design made with them is drawn once and comes in every level: round things get as many sides as
they need for their size, outlines lose the corners nobody would miss, small things go."""
import math
import numpy as np
import kit as K
from kit import BLACK, CHROME, STEEL, Solid, _lathe


def simpler(points, error, closed=True):
    """The numbers of the points a line can't do without: no other lies further off it than error."""
    p = np.asarray(points, float); n = len(p)
    def between(a, b):
        if b - a < 2: return []
        way = p[b % n] - p[a]; long = np.linalg.norm(way); off = [np.linalg.norm((q := p[i % n] - p[a]) - (way * (q @ way) / long ** 2 if long > 1e-9 else 0)) for i in range(a + 1, b)]
        k = int(np.argmax(off)); return between(a, a + 1 + k) + [a + 1 + k] + between(a + 1 + k, b) if off[k] > error else []
    if not closed: return [0] + between(0, n - 1) + [n - 1]
    far = int(np.argmax(np.linalg.norm(p - p[0], axis=1))); kept = [0] + between(0, far) + [far] + between(far, n); return kept if len(kept) > 2 else sorted({0, n // 3, 2 * n // 3})


class Detail:
    ERROR = (.0020, .009, .030, .09)     # metres: how far what is drawn may lie off what is meant
    LEAST = (0, .08, .27, 1.0)           # what is smaller goes
    PLAIN = (.07, .30, 9, 9)             # a box up to this size has no bevels

    def __init__(self, level): self.level, self.error, self.least = level, self.ERROR[min(level, 3)], self.LEAST[min(level, 3)]

    def sides(self, r, most=96):
        """How many sides something round needs."""
        return int(max(3 if self.level > 1 else 5, min(most, math.ceil(math.pi / math.acos(max(.3, 1 - self.error / max(r, 1e-6))))))) if r > self.error else 3

    def kept(self, solids):
        """Without what is too small to be seen from as far as this level is for."""
        return [s for s in solids if (s.verts.max(0) - s.verts.min(0)).max() >= self.least]

    # ------------------------------------------------ round
    def turned(self, profile, material, level=0, start=0.0, end=360.0, worn=(), steps=96, kind=""):
        keep = simpler(profile, self.error); n = len(profile); last = keep[1:] + [keep[0] + n]; r = max(p[0] for p in profile)
        rubbed = [i for i, (a, b) in enumerate(zip(keep, last)) if any(e % n in worn for e in range(a, b))] if self.level < 2 else []
        return K.turned([profile[i] for i in keep], material, 0, start, end, rubbed, self.sides(r, steps), kind)

    def shell(self, r0, r1, z0, z1, material, level=0, bevel=0.01, start=0.0, end=360.0, steps=96):
        return self.turned([(r0, z0), (r1 - bevel, z0), (r1, z0 + bevel), (r1, z1 - bevel), (r1 - bevel, z1), (r0, z1)], material, 0, start, end, (1, 3), steps)

    def tube(self, path, r, material, sides=12, kind="Support"):
        path = np.asarray(path, float); return K.pipe(path[simpler(path, max(self.error, r * .12), closed=False)], r, material, self.sides(r, sides), kind)

    def coil(self, r, z0, z1, wire, material=K.COPPER, deep=None):
        """Windings side by side on a drum: one shape with a groove between each two."""
        n = max(1, round((z1 - z0) / wire)) if self.level < 2 else 1; step = (z1 - z0) / n; low = r - (deep or wire * 3); g = wire * .32
        out = [(low, z0)] + [q for i in range(n) for q in ((r - g, z0 + step * i), (r, z0 + step * (i + .28)), (r, z0 + step * (i + .72)))] + [(r - g, z1), (low, z1)]
        return [K.turned(out, material, steps=self.sides(r, 64 if self.level == 0 else 32))] if self.level < 2 else [self.turned([(low, z0), (r, z0), (r, z1), (low, z1)], material)]

    def fins(self, r0, r1, z0, z1, count, material=STEEL):
        """Thin discs side by side: two faces and an edge each."""
        if self.level > 1: return [self.turned([(r0, z0), (r1, z0), (r1, z1), (r0, z1)], material)]
        step = (z1 - z0) / count; t = step * .30; return [self.turned([(r0, z - t), (r1, z - t), (r1, z + t), (r0, z + t)], material, steps=64) for z in (z0 + step * (i + .5) for i in range(count))]

    # ------------------------------------------------ flat
    def plate(self, outline, n0, n1, material, bevel=0.008, holes=(), round_=1, edge=None, back=0.0, kind=""):
        fewer = lambda line: [line[i] for i in simpler(line, self.error)]; wide = lambda line: float(np.ptp(np.asarray(line, float), 0).max())
        bevel, back = (b if b > self.error * 1.2 and self.level < 2 else 0 for b in (bevel, back))
        return K.plate(fewer(list(outline)), n0, n1, material, bevel, [fewer(list(h)) for h in holes if wide(h) >= self.least * .8], round_ if self.level == 0 else 1, edge, back, kind)

    def block(self, size, at, material, bevel=0.01, round_=1, corner=0.0, kind=""):
        if max(size) < self.PLAIN[self.level] or bevel <= self.error: return K.plate(K.rect(-size[0] / 2, size[0] / 2, -size[1] / 2, size[1] / 2), -size[2] / 2, size[2] / 2, material, 0, kind=kind).moved(None, at)
        return K.block(size, at, material, bevel, 1, 0, kind)

    def sweep(self, path, ups, wide, high, material, bevel=0.004, kind=""):
        path = np.asarray(path, float); keep = simpler(path, max(self.error, high * .06), closed=False); ups = np.broadcast_to(np.asarray(ups, float), path.shape); return K.sweep(path[keep], ups[keep], wide, high, material, bevel if self.level == 0 else 1e-4, kind)

    # ------------------------------------------------ small
    def hex_bolt(self, a, b, n, r=0.018, level=0, sunk=False, material=STEEL):
        """Its head, open below, where nobody looks: a hexagon with its chamfer, a round washer under the larger ones, a picture of one for the smallest."""
        if self.level > 0: return self._stud(a, b, n, r, material) if self.level == 1 and r >= .03 else []
        if r < .0135: return K.decal("screw", r * 2.6, r * 2.6, a, b, n + .001, 37 * (a * 91 + b * 53) % 360)
        ring = lambda many, by, z, off=0.0: [(a + by * math.cos(off + 2 * math.pi * i / many), b + by * math.sin(off + 2 * math.pi * i / many), z) for i in range(many)]
        def dome(rows, material_):
            many = len(rows[0]); return Solid([p for row in rows for p in row], [(k * many + i, k * many + (i + 1) % many, (k + 1) * many + (i + 1) % many, (k + 1) * many + i) for k in range(len(rows) - 1) for i in range(many)] + [tuple(range((len(rows) - 1) * many, len(rows) * many))], material_, "Hide")
        foot = r * .16 if r >= .022 else 0; head = dome([ring(6, r, n), ring(6, r, n + r * .58), ring(6, r * .80, n + r * .75)], material)
        return [head] + ([dome([ring(9, r * 1.65, n - .002), ring(9, r * 1.65, n + foot)], BLACK if sunk else material)] if foot else [])

    def _stud(self, a, b, n, r, material): return [K.plate([(a + r * math.cos(t), b + r * math.sin(t)) for t in (math.pi / 3 * i for i in range(6))], n - .002, n + r * .7, material, 0, kind="Hide")]

    def decal(self, name, wide, high=None, a=0.0, b=0.0, n=0.0, angle=0.0, **more): return K.decal(name, wide, high, a, b, n + (.0015 if self.level else 0), angle, **more) if self.level < 2 else []
    def screws(self, points, n, size=.022): return K.screws(points, n, size, self.level)
    def grip(self, long, wide, n0, n1): return K.grip(long, wide, n0, n1, self.level) if self.level < 2 else []
    def h_latch(self, size, n): return K.h_latch(size, n, level=self.level) if self.level < 2 else []
    def pillow(self, w, h, n0, n1, r, puff, material, steps=4, rows=3): return K.pillow(w, h, n0, n1, r, puff, material, steps, rows) if self.level == 0 else self.plate(K.soft(K.rect(-w / 2, w / 2, -h / 2, h / 2), r, 1), n0, n1, material, puff)
    def screen(self, wide, high, **more): return K.screen(wide, high, min(self.level, 2), **more)
    def port(self, size, n, material): return K.port(size, n, material, self.level)

    # ------------------------------------------------ all of it
    PLAIN_EDGES = {K.GREY + "Edge": K.GREY, K.PEARL + "Edge": K.PEARL, BLACK + "Edge": BLACK, K.GLOW: STEEL, K.RED: K.ORANGE}      # (as on the ship drives; and two lamps on a panel aren't worth a surface each)
    COARSE = {CHROME: STEEL, K.BRUSHED: STEEL, K.RUBBER: BLACK, K.PLASTIC_DARK: BLACK, K.GUN: K.IRON}
    def coarse(self, solids):
        """Far away one dark is like another: the fewer materials, the fewer times the game has to draw it."""
        same = self.PLAIN_EDGES if self.level < 2 else {**self.PLAIN_EDGES, **self.COARSE}; mats = lambda s: getattr(s, "mats", None) or [s.material] * len(s.faces)
        return [K.Cast(s.verts, s.faces, [same.get(m, m) for m in mats(s)], s.kind, s.uv, s.section, s.piece) if same.keys() & set(mats(s)) else s for s in solids if self.level < 2 or s.material not in (K.SHEET, K.GLASS)]
