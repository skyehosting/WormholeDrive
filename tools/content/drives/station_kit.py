"""What the station machines are built from: porcelain, electrodes, capacitors, gimbal rings, cables, armour on a ball, the game's ports in frames of
their own. x right, y up, z towards who stands before it, the floor at y = 0; Machine.solids() turns it into the game's axes, its middle at nought."""
import json
import math
import os
import numpy as np
import kit as K
from detail import Detail
from kit import BLACK, BRAID, BRUSHED, CHROME, COPPER, GREY, GUN, IRON, ORANGE, PARTS, PEARL, RING, RUBBER, STEEL, Cast, Solid
from light_places import BALL_SIDES, WAVE, on_ball_sheet, place
from solids import SIDES, turn

CERAMIC, PRIMER, MARKS = "VesperCeramic", "VesperPrimer", "VesperSiteMarks"      # glazed porcelain; red primer; what was painted on by hand (site_pictures.py)
LIGHT, FLOW, CHARGE, HOT = "VesperLight", "Flow", "Charge", RING                 # lights: pulses that run to the heart; the bank that fills as the machine is charged
with open(os.path.join(PARTS, "site_marks.json"), encoding="utf-8") as _f: _M = json.load(_f)
PLACES = _M["places"]


def at(solids, x=0, y=0, z=0): return K.moved(solids, None, (x, y, z))
def up(solids, x=0, y=0, z=0): return K.on("+y", solids, (x, y, z))                  # a part's outwards becomes up (its b runs to the back)
def spun(solids, degrees, x=0, y=0, z=0): return K.moved(solids, turn("y", degrees), (x, y, z))   # round the upright
def tilted(solids, degrees, x=0, y=0, z=0): return K.moved(solids, turn("x", degrees), (x, y, z))  # positive: its top leans to the viewer
def octo(r, cut=None):
    """An eight-sided outline, r to its flat sides; cut: how much its corners take away (None: all sides alike)."""
    c = r * (2 - math.sqrt(2)) if cut is None else cut; return [(r, -r + c), (r, r - c), (r - c, r), (-r + c, r), (-r, r - c), (-r, -r + c), (-r + c, -r), (r - c, -r)]
def facing(solids, way, spot):
    """Lays a part's outwards along a direction."""
    n = np.asarray(way, float); n /= np.linalg.norm(n); a = np.cross((0, 1, 0) if abs(n[1]) < .9 else (1, 0, 0), n); a /= np.linalg.norm(a); return K.moved(solids, np.stack((a, np.cross(n, a), n), 1), spot)
def rim(w, h, nx, ny):
    """Points round a rectangle, for bolts."""
    xs = [(-w / 2 + w * i / (nx - 1)) for i in range(nx)]; ys = [(-h / 2 + h * i / (ny - 1)) for i in range(1, ny - 1)]; return [(x, y) for y in (-h / 2, h / 2) for x in xs] + [(x, y) for x in (-w / 2, w / 2) for y in ys]
def on_ball(lon, lat, r, parts):
    """Lays a flat part on a ball: its outwards is the ball's, b towards the pole (+y), lon 0 looks to +z."""
    a, b = math.radians(lon), math.radians(lat); n = np.array((math.sin(a) * math.cos(b), math.sin(b), math.cos(a) * math.cos(b))); x = np.array((math.cos(a), 0, -math.sin(a))); return K.moved(parts, np.stack((x, np.cross(n, x), n), 1), n * r)


class Machine:
    """One design at one level of detail. A design says what stands still (still), and gives its moving parts one by one."""
    SIZE, HEART = (5, 5, 5), (0, 2.5, 0)

    @classmethod
    def on_heart(cls, spot, r):
        """The place on a ball of that radius round the heart that is nearest to it."""
        away = np.asarray(spot, float) - cls.HEART; return np.asarray(cls.HEART) + away / np.linalg.norm(away) * r
    REACH = 2.6                                       # from how far the pulses run to the heart

    def __init__(self, level): self.level, self.k = level, Detail(level)

    def still(self): raise NotImplementedError

    def solids(self): return self.done(self.still())

    def done(self, solids, middle=None, turned=None, heart=None):
        """As the game wants them: lit, without what is too small for the level, seen from the middle of the block (or from a part's own zero)."""
        solids = self.k.coarse(self.k.kept(self._lit(solids, self.HEART if heart is None else heart))); zero = np.array((0, self.SIZE[1] / 2, 0) if middle is None else middle, float)
        return K.moved(K.moved(solids, None, -zero), turn("y", 180) if turned is None else turned)

    def part(self, solids, middle=(0, 0, 0), turned=None):
        """A part that moves, built round the heart as its nought: its lamps go by how far from there they are, as all the others do."""
        return self.done(solids, middle, turned, heart=(0, 0, 0))

    def ball_of_light(self, r):
        """The ball the shader draws the small wormhole in: six sides of a cube blown up, each with its own field on the sheet of lights, by which
        the shader knows how the block stands (light_places.py, BALL)."""
        n = (16, 8, 4, 2)[self.level]; v, f, uv = [], [], []
        for side, (out, a, b) in enumerate(BALL_SIDES):
            start = len(v); row = [-1 + 2 * i / n for i in range(n + 1)]; v += [r * p / np.linalg.norm(p) for y in row for x in row for p in (np.asarray(out, float) + x * np.asarray(a) + y * np.asarray(b),)]
            for j in range(n):
                for i in range(n): f.append([start + q for q in (j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i)]); uv.append(tuple(on_ball_sheet(side, row[p], row[q]) for p, q in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))))
        return [Solid(v, f, LIGHT, "Hide", uv)]

    # ------------------------------------------------ lights
    def _lit(self, solids, heart):
        """Every light has its place in the wave on the sheet of lights: so far along that all of it runs to the heart; a bank of charge fills from the left."""
        out = []
        for s in solids:
            mats = getattr(s, "mats", None) or [s.material] * len(s.faces)
            if not {FLOW, CHARGE, RING} & set(mats): out.append(s); continue
            uv = list(s.uv) if s.uv else [None] * len(s.faces); x = s.middle()[0]
            for i, (f, m) in enumerate(zip(s.faces, mats)):
                if m in (FLOW, RING): uv[i] = tuple(place(WAVE, self._along(s.verts[c] - heart), 0) for c in f)
                elif m == CHARGE: uv[i] = (place(WAVE, self._filled(x), 0),) * len(f)
            out.append(Cast(s.verts, s.faces, [LIGHT if m in (FLOW, CHARGE, RING) else m for m in mats], s.kind, uv, s.section, s.piece))
        return out

    def _along(self, off): return .98 - 1.9 * min(1, float(np.linalg.norm(off)) / self.REACH)
    def _filled(self, x): return max(-.98, min(.98, x / 1.5))

    # ------------------------------------------------ parts
    def mark(self, name, wide, a=0.0, b=0.0, n=0.0, angle=0.0):
        """Something painted or stuck on by hand, lying flat at n."""
        if self.level > 1: return []
        x, y, w, h = PLACES[name]; Z = _M["size"]; high = wide * h / w; u0, v0, u1, v1 = x / Z, 1 - (y + h) / Z, (x + w) / Z, 1 - y / Z
        return [Solid([(-wide / 2, -high / 2, 0), (wide / 2, -high / 2, 0), (wide / 2, high / 2, 0), (-wide / 2, high / 2, 0)], [(0, 1, 2, 3)], MARKS, "Hide", [((u0, v0), (u1, v0), (u1, v1), (u0, v1))]).moved(turn("z", angle), (a, b, n + .0015 * self.level))]

    def round_(self, solids, count, start=0.0): return [s for i in range(count) for s in spun(solids, start + 360 / count * i)]

    def across(self, outline, wide, material, bevel=.01, x=0.0, **more):
        """A profile seen from the side, points (z, y), drawn out over its width."""
        return [self.k.plate(outline, -wide / 2, wide / 2, material, bevel, back=bevel, **more).moved(np.array(((0, 0, 1), (0, 1, 0), (-1, 0, 0)), float).T, (x, 0, 0))]

    def upright(self, profile, material, steps=48, x=0, y=0, z=0, **more): return up([self.k.turned(profile, material, steps=steps, **more)], x, y, z)

    def flange(self, r, material=STEEL, bolts=6):
        out = [self.k.turned([(r * .9, -.03), (r * 1.55, -.03), (r * 1.6, -.022), (r * 1.6, .022), (r * 1.55, .03), (r * .9, .03)], material, steps=24)]
        for i in range(bolts): a = 2 * math.pi * i / bolts; out += self.k.hex_bolt(r * 1.3 * math.cos(a), r * 1.3 * math.sin(a), .03, r * .15)
        return out

    def pipe(self, path, r, material=STEEL, corner=None, ends=True, bands=0):
        """A pipe with round bends and flanges at its ends."""
        p = K.smooth(path, corner or r * 3.2, 7); out = [self.k.tube(p, r, material, 20)]
        if ends:
            for i, j in ((0, 1), (-1, -2)): v = p[j] - p[i]; v /= np.linalg.norm(v); out += facing(self.flange(r), v, p[i] + v * .03)
        return out

    def bundle(self, path, r=.026, count=4, gap=.062, side=(1, 0, 0), material=BRAID): s = np.asarray(side, float); return [self.k.tube(K.smooth(np.asarray(path, float) + s * (i - (count - 1) / 2) * gap, .16, 6), r, material if i % 3 else RUBBER, 12) for i in range(count)]

    def socket(self, wide=.42, deep=.30): return up([self.k.block((wide, deep, .10), (0, 0, .05), IRON, .02), self.k.block((wide * .82, deep * .7, .05), (0, 0, .115), BLACK, .012)])

    def big_button(self, x, y): return at([self.k.plate(K.soft(K.rect(-.055, .055, -.055, .055), .012, 2), 0, .014, K.YELLOW, .004), self.k.turned([(0, .01), (.030, .01), (.030, .028), (0, .028)], STEEL, steps=20), self.k.turned([(0, .026), (.036, .026), (.040, .034), (.036, .046), (0, .052)], K.RED, steps=24)], x, y)

    def knobs(self, x, y, count=3): return [s for i in range(count) for s in at([self.k.turned([(0, 0), (.02, 0), (.02, .004), (.015, .006), (.013, .026), (0, .028)], K.PLASTIC_DARK, steps=18), self.k.block((.003, .012, .003), (0, .006, .029), K.GLOW, .0)], x + i * .055, y)]

    # side view of a desk, (z, y): its back at z 0, whoever works at it stands beyond z = .75

    def anchor(self, w=.46, d=.46):
        """A foot bolted to the floor."""
        return up([self.k.block((w, d, .06), (0, 0, .03), IRON, .015), self.k.block((w * .55, d * .55, .10), (0, 0, .09), IRON, .02)]) + [s for x in (-1, 1) for z in (-1, 1) for s in up(self.k.hex_bolt(0, 0, 0, .026), x * w * .37, .06, z * d * .37)]

    def column(self, outline, y0, y1, material, bevel=.02, **more):
        """An outline seen from above, (x, z), standing from y0 to y1."""
        return up([self.k.plate([(x, -z) for x, z in outline], y0, y1, material, bevel, back=bevel, **more)])

    def box(self, size, at_, material, bevel=.01): return [self.k.block(size, at_, material, min(bevel, min(size) * .3))]

    def bolts(self, points, n, r=.022, sunk=False): return [t for a, b in points for t in self.k.hex_bolt(a, b, n, r, sunk=sunk)]

    def insulator(self, long, r=.12, sheds=6, foot=True):
        """Glazed porcelain with its sheds, metal caps at both ends."""
        q = r * .58; step = long * .84 / sheds; z = long * .08; p = [(0, z), (q, z)]
        for i in range(sheds): low = z + step * i; big = r if i % 2 == 0 else r * .84; p += [(q, low + step * .12), (big, low + step * .52), (big * .95, low + step * .66), (q, low + step * .84)]
        out = [self.k.turned(p + [(q, long * .92), (0, long * .92)], CERAMIC, steps=20 if r < .2 else 32)]; cap = lambda a, b: self.k.turned([(r * .3, a), (r * .78, a), (r * .78, b), (r * .3, b)], STEEL, steps=16)
        return out + [cap(0, long * .10), cap(long * .90, long)] + ([self.k.turned([(0, -.02), (r * 1.18, -.02), (r * 1.18, .012), (0, .012)], IRON, steps=20)] + self.bolts([(r * .98 * math.cos(math.pi / 3 * i), r * .98 * math.sin(math.pi / 3 * i)) for i in range(6)], .012, r * .11) if foot else [])

    def electrode(self, long=1.2, r=.12):
        """An insulator, a finned copper collar, a tapering rod and the ball at its tip, with the ring that evens out its field."""
        a = long * .46; out = self.insulator(a, r) + at(self.k.fins(r * .3, r * .80, 0, long * .16, 5, COPPER), 0, 0, a) + [self.k.turned([(0, a - .01), (r * .46, a - .01), (r * .46, a + long * .18), (r * .36, a + long * .22), (r * .16, long * .94), (0, long * .94)], BRUSHED, steps=24), self.k.turned([(0, long * .92), (r * .20, long * .935), (r * .27, long * .965), (r * .20, long * .992), (0, long)], K.CHROME, steps=20)]
        out += at(self.torus(r * .72, r * .085, CHROME), 0, 0, long * .80) + [self.k.tube([(r * .15 * math.cos(t), r * .15 * math.sin(t), long * .78), (r * .72 * math.cos(t), r * .72 * math.sin(t), long * .80)], r * .045, STEEL, 8) for t in (.3, 2.4, 4.5)]
        return out + [self.k.turned([(r * .34, a + long * .185), (r * .49, a + long * .185), (r * .49, a + long * .20), (r * .34, a + long * .20)], FLOW, steps=24)]

    def torus(self, R, r, material, steps=72, sides=18): return [self.k.turned([(R + r * math.cos(t), r * math.sin(t)) for t in (2 * math.pi * i / sides for i in range(sides))], material, steps=steps)]

    def capacitor(self, high=.62, r=.085):
        """A can with slits in its side through which its charge is seen. Stands on z."""
        t = lambda p, m, n=14: self.k.turned(p, m, steps=n); ring = lambda a, b, r_, m: t([(0, a), (r_, a), (r_, b), (0, b)], m)
        out = [ring(0, high * .13, r, IRON), ring(high * .12, high * .86, r * .74, CHARGE), t([(0, high * .85), (r, high * .85), (r, high * .95), (r * .8, high * .98), (0, high * .98)], STEEL)]
        if self.level < 2: out += [t([(r * .70, z), (r * .96, z), (r * .96, z + high * .06), (r * .70, z + high * .06)], STEEL) for z in (high * (.20 + .13 * i) for i in range(5))]
        if self.level == 0: out += [self.k.block((r * .34, r * .34, high * .75), (r * .84 * math.cos(a), r * .84 * math.sin(a), high * .50), BLACK, 0) for a in (.8, 2.4, 3.9, 5.5)]
        return out + [t([(0, high * .97), (r * .44, high * .97), (r * .44, high * 1.02), (r * .26, high * 1.05), (r * .40, high * 1.10), (r * .26, high * 1.14), (0, high * 1.14)], CERAMIC, 10), ring(high * 1.13, high * 1.22, r * .2, COPPER)]

    def busbar(self, path, wide=.09, thick=.022, material=COPPER, ups=(0, 1, 0)): return [self.k.sweep(K.smooth(path, .07, 5), ups, wide, thick, material, .004)]

    def cable(self, a, b, sag=.2, r=.03, material=RUBBER, away=(0, 0, 0), ends=True, count=18):
        """A cable that hangs as it was left. away: how far its middle is pushed aside."""
        a, b, away = (np.asarray(v, float) for v in (a, b, away)); p = [a + (b - a) * t + (np.array((0, -sag, 0)) + away) * 4 * t * (1 - t) for t in np.linspace(0, 1, count + 1)]; out = [self.k.tube(p, r, material, 14)]
        if ends:
            for i, j in ((0, 1), (-1, -2)): out += facing([self.k.turned([(0, -.02), (r * 1.7, -.02), (r * 1.7, .05), (r * 1.35, .06), (r * 1.35, .13), (0, .13)], STEEL if i else ORANGE, steps=16)], p[j] - p[i], p[i])
        return out

    def gimbal(self, r0, r1, high, colour, packs=6, lamps=True, trunnion=None):
        """A ring of a gimbal, lying in a, b (its axis is n): hoops, copper packs between them, clamps. trunnion: its axles reach so far out along a."""
        h = high / 2; t = (r1 - r0); out = [self.k.shell(r0, r0 + t * .22, -h, h, STEEL, bevel=.006, steps=96), self.k.shell(r1 - t * .30, r1, -h, h, colour, bevel=.012, steps=96), self.k.shell(r0 + t * .2, r1 - t * .28, -h * .55, h * .55, BLACK, bevel=.002, steps=96)]; per = 360 / packs
        for i in range(packs):
            s, e = per * i + 4.5, per * (i + 1) - 4.5; k = 5
            out += [self.k.turned([(r0 + t * (.24 + .46 * (q + .12) / k), -h * .82), (r0 + t * (.24 + .46 * (q + .88) / k), -h * .82), (r0 + t * (.24 + .46 * (q + .88) / k), h * .82), (r0 + t * (.24 + .46 * (q + .12) / k), h * .82)], COPPER, start=s, end=e, steps=96) for q in range(k)]
            clamp = K.on("+x", [self.k.plate(K.soft(K.rect(-h * 1.22, h * 1.22, -.052, .052), .012, 1), r0 - .004, r1 + .016, IRON, .008), self.k.plate(K.soft(K.rect(-h * .8, h * .8, -.030, .030), .008, 1), r1 + .014, r1 + .024, ORANGE if i == 1 else STEEL, .005)] + self.bolts([(0, 0)], r1 + .024, .010)); out += K.moved(clamp, turn("z", per * i))
            out += [self.k.turned([(r1 - .002, -h * .14), (r1 + .005, -h * .14), (r1 + .005, h * .14), (r1 - .002, h * .14)], FLOW if lamps else BLACK, start=s + per * .1, end=e - per * .1, steps=96)]
            for z in (-1, 1): out += [t_ for a in (s + per * .1, (s + e) / 2, e - per * .1) for t_ in K.moved(self.k.hex_bolt(r1 - t * .14, 0, h, .010) if z > 0 else K.moved(self.k.hex_bolt(-(r1 - t * .14), 0, h, .010), turn("y", 180)), turn("z", a))]
        if trunnion:
            for s in (0, 180): out += K.moved(K.on("+x", [self.k.turned([(0, r1 - .01), (.105, r1 - .01), (.105, r1 + .04), (.066, r1 + .06), (.066, trunnion), (0, trunnion)], CHROME, steps=28), self.k.turned([(0, r1 - .02), (.13, r1 - .02), (.13, r1 + .028), (0, r1 + .028)], IRON, steps=28)]), turn("z", s))
        return out

    def patch(self, r0, r1, lat0, lat1, lon0, lon1, material, bevel=.02, fine=5.0, cut=0.0, hole=None):
        """A plate of a ball's shell between two parallels and two meridians, bevelled and worn at its edges. cut: its corners are cut off by so many degrees.
        hole: (at which meridian on the equator, metres across half of it) something round stands before the ball there, and the plate ends where that begins."""
        fine = max(fine, (0, 11, 21, 45)[self.level])
        def ring(r, inn):
            wide = math.cos(math.asin((hole[1] + inn) / r)) if hole else 0; spares = lambda degrees: math.degrees(math.acos(min(1, wide / math.cos(math.radians(degrees)))))
            d = math.degrees(inn / r); a0, a1 = lat0 + d, lat1 - d; least = 2 if self.level < 2 else 1; ny = max(least, round((lat1 - lat0) / fine)); nx = max(least, round((lon1 - lon0) / fine)); rows = []
            for j in range(ny + 1):
                la = a0 + (a1 - a0) * j / ny; k = d / max(.15, math.cos(math.radians(la))); near = min(la - a0, a1 - la); less = max(0, cut - near) / max(.15, math.cos(math.radians(la))) if cut else 0; o0, o1 = lon0 + k + less, lon1 - k - less
                if hole and hole[0] < lon0: o0 = max(o0, hole[0] + spares(la))
                if hole and hole[0] > lon1: o1 = min(o1, hole[0] - spares(la))
                spots = [(o, la) for o in (o0 + (o1 - o0) * i / nx for i in range(nx + 1))]
                if hole and lon0 < hole[0] < lon1:   # (it is above or below: every column ends there instead of every row)
                    ends = lambda o: (max(a0, spares(o - hole[0])), a1) if a0 > 0 else (a0, min(a1, -spares(o - hole[0])))
                    spots = [(o, low + (high - low) * j / ny) for o, _ in spots for low, high in (ends(o),)]
                rows.append([(r * math.sin(math.radians(o)) * math.cos(math.radians(b)), r * math.sin(math.radians(b)), r * math.cos(math.radians(o)) * math.cos(math.radians(b))) for o, b in spots])
            return rows, nx, ny
        v, f, m = [], [], []; layers = [ring(r0, 0), ring(r1 - bevel, 0), ring(r1, bevel)] if self.level < 2 else [ring(r0, 0), ring(r1, 0)]; top = len(layers) - 1; nx, ny = layers[0][1:]; w = nx + 1
        for rows, _, _ in layers: v += [p for row in rows for p in row]
        size = w * (ny + 1); at_ = lambda l, j, i: l * size + j * w + i; edge = [(0, i) for i in range(nx)] + [(j, nx) for j in range(ny)] + [(ny, i) for i in range(nx, 0, -1)] + [(j, 0) for j in range(ny, 0, -1)]
        for l, mat in ((0, material), (1, K.edge_of(material)))[:top]:
            for p, q in zip(edge, edge[1:] + edge[:1]): f.append((at_(l, *p), at_(l, *q), at_(l + 1, *q), at_(l + 1, *p))); m.append(mat)
        for j in range(ny):
            for i in range(nx): f.append((at_(top, j, i), at_(top, j, i + 1), at_(top, j + 1, i + 1), at_(top, j + 1, i))); m.append(material); f.append((at_(0, j, i), at_(0, j + 1, i), at_(0, j + 1, i + 1), at_(0, j, i + 1))); m.append(BLACK)
        return [K.Cast(v, f, m)]

    def globe(self, r, lat):
        """A globe of clear glass, open at its poles: from so many degrees below the middle to as many above it."""
        n = (72, 40, 16, 8)[self.level]; rows = (24, 12, 6, 3)[self.level]; v = []
        for j in range(rows + 1):
            b = math.radians(-lat + 2 * lat * j / rows); v += [(r * math.cos(b) * math.sin(a), r * math.sin(b), r * math.cos(b) * math.cos(a)) for a in (2 * math.pi * i / n for i in range(n))]
        return [Solid(v, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(rows) for i in range(n)], K.GLASS, "Hide")]

    def eye(self, r, deep=.10):
        """The dark eye of the gyroscope's ball: a dish with steps, a broken ring of light, a hub. Looks to +z, its rim at 0."""
        out = [self.k.turned([(r * .97, -deep), (r * 1.14, -deep), (r * 1.14, -.012), (r * 1.10, .006), (r * 1.0, .006), (r * .97, -.012)], STEEL, steps=64), self.k.turned([(0, -deep), (r * .98, -deep), (r * .98, -deep * .35), (r * .86, -deep * .45), (r * .80, -deep * .75), (0, -deep * .75)], BLACK, steps=64), self.k.turned([(0, -deep * .8), (r * .40, -deep * .8), (r * .40, -deep * .30), (r * .33, -deep * .18), (0, -deep * .18)], IRON, steps=48), self.k.turned([(0, -deep * .2), (r * .10, -deep * .2), (r * .10, -deep * .12), (0, -deep * .12)], RING, steps=20)]
        for i in range(4): out += [self.k.turned([(r * .88, -deep * .44), (r * .95, -deep * .40), (r * .95, -deep * .28), (r * .88, -deep * .32)], RING, start=90 * i + 14, end=90 * i + 76, steps=64)] + K.moved([self.k.block((r * .40, r * .15, deep * .4), (r * .60, 0, -deep * .60), IRON, .006), self.k.block((r * .16, r * .20, deep * .5), (r * .91, 0, -deep * .35), STEEL, .006)], turn("z", 90 * i))
        return out

    def panel(self, high=.26):
        """The one way in: a small display on a bent arm, a lever, a red button. Its foot at 0, looks to +z."""
        return K.moved([self.k.block((.40, .46, .05), (0, 0, .14), IRON, .02), self.k.block((.36, .42, .03), (0, 0, .172), BLACK, .012)] + at(self.k.screen(high, high), -.045, .06, .185) + at(self.big_button(0, 0), .125, -.14, .186) + at(K.moved(self.knobs(0, 0, 2), None), -.12, -.15, .186), turn("x", -16)) + [self.k.tube(K.smooth([(0, -.18, -.02), (0, -.16, .08), (0, -.02, .13)], .05), .03, STEEL, 14)] + [self.k.plate(K.soft(K.rect(-.12, .12, -.26, -.06), .02, 2), -.01, .02, IRON, .006)]

    def vent(self, w, h, slats=6, hot=True):
        """A framed opening with slanted slats, something hot behind (not on a thin wall: it lies 9 cm deep)."""
        out = [self.k.plate(K.soft(K.rect(-w / 2 - .03, w / 2 + .03, -h / 2 - .03, h / 2 + .03), .03, 2), 0, .03, IRON, .008, [K.soft(K.rect(-w / 2, w / 2, -h / 2, h / 2), .02, 2)]), self.k.plate(K.rect(-w / 2, w / 2, -h / 2, h / 2), -.09, -.08, HOT, 0)][:2 if hot else 1]
        return out + [self.k.block((w, h / slats * .72, .012), (0, 0, 0), STEEL, .003).moved(turn("x", 38), (0, -h / 2 + h / slats * (i + .5), -.015)) for i in range(slats)]

    def port_wall(self, size, w, h, material=GREY, deep=.14):
        """The game's own conveyor port in a frame of ours: looks to +z, its face at 0, w by h the frame."""
        s = size / 2 + .012; hole = K.soft(K.rect(-s, s, -s, s), size * .14, 3); g = min(w, h) / 2; m = (s + g) / 2; out = [self.k.plate(K.soft(K.rect(-w / 2, w / 2, -h / 2, h / 2), .05, 2), -deep, -.012, IRON, .02, [hole])] + self.k.port(size, 0, material); k = size / 1.5
        for a in range(4): out += K.moved([self.k.plate(K.soft(K.rect(-size * .30, size * .30, -(g - s) * .34, (g - s) * .34), .015, 1), -.014, .0, material, .006)] + self.bolts([(x * size * .44, 0) for x in (-1, 1)], -.012, .014 if size > 1 else .011), turn("z", 90 * a), K.np.asarray(turn("z", 90 * a)) @ (0, m, 0)) if g - s > .05 else []
        return out
