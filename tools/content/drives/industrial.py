"""INDUSTRIAL: Karrow Heavy Works M-1250, 1,250 km. Two barrels side by side, one machine. Block of 5.0 x 2.5 x 5.0 m, front at -z.

Unit 1 (-x) is the drive with the lens; unit 2 (+x) is its capacitor bank behind a cast service cover with the state panel.
Built once for the left side and mirrored for the right one; what lies between them is built once.
half()    barrel() with guard() or service_lid() modules() side_frame() clamps() tubes() saddles() lugs() cradles() exhaust()
middle()  spine() pumps() ties() feeds() yoke() with the large conveyor port, fork sleeves
console() the service panel on the right side (+x)
MOVING: coil_drum() (two, against each other, about z), crosshead() (three, up and down), fan() (two, about z)
Places to build on: end(part, front) = u outwards from the barrel's axis, v up, n out of the block; side(part) = z, y, outwards."""
import math
import numpy as np
import kit
from kit import *
from kit import _lathe

SIZE = (5.0, 2.5, 5.0)
AX = 1.22                                   # the barrels' axes: x = +-AX, y = 0
RIM, SHELL_R, CORE = 0.945, 0.88, 0.80      # lens rim, barrel shells, engine section
TU, TI, TY, TR = 0.98, -0.72, 0.96, 0.13    # tubes: outer and inner u, height, radius
TOP, EDGE = 1.195, 2.430                    # saddle plates; the face of the side frame
LENS_Z, CRADLE = 2.415, (2.08, 2.36)        # front of the lens rim; the cradles' depth
DRUM = (-0.62, 0.02)                       # where the coil drums turn (z)
PUMPS, DECK, STROKE = (-0.80, -0.20, 0.40), 0.60, 0.115
FAN_U, FAN_R, FLANGE = 0.42, 0.42, 0.57                   # exhaust: how far outwards of the barrel's axis, its radius, the flange that is held


# ---------------------------------------------------------------- small helpers
def end(part, front=True): return moved(part, turn("y", 180), (-AX, 0, 0)) if front else moved(mirror(part, 0), None, (-AX, 0, 0))
def side(part): return on("-x", part)
def barrel_at(part): return moved(part, None, (-AX, 0, 0))
def pair(make, level): return make(level) + mirror(make(level, True), 1)      # above, and below (simpler: seldom seen)
def plate(outline, n0, n1, material, bevel=0.008, holes=(), round_=1, edge=None, back=0.0, kind=""):
    """The kit's plate, but only the outermost line of a rounded edge is worn: well looked after, not neglected."""
    p = kit.plate(outline, n0, n1, material, bevel, holes, round_, edge, back, kind)
    if round_ == 2:
        n = len(outline) + sum(len(h) for h in holes); sides = n * (4 if back else 3); p.mats[sides - n:sides] = [material] * n
    return p


def curve(points, r, level, low=False):
    """Rounded corners close by, cut ones further off, none from far away."""
    return [tuple(p[:2]) for p in points] if level > 1 else soft(points, r, 2 if level == 0 and not low else 1)
def bev(size, level): return size if level < 2 else 0
def rnd(level, low=False): return 2 if level == 0 and not low else 1
def rod(r, z0, z1, material, sides=12, kind=""): return _lathe([(0, z0), (r, z0), (r, z1), (0, z1)], sides, material, kind)
def cap(r, z0, z1, material, sides=16, bevel=0.01): return turned([(0, z0), (r, z0), (r, z1 - bevel), (r - bevel, z1), (0, z1)], material, 0, worn=(2,), steps=sides)
def bolts(points, n, r=0.03, level=0):
    """Hexagon bolts on washers, in half the triangles of the kit's."""
    if level: return []
    ring = lambda k, q, z, t=0: [(q * math.cos(2 * math.pi * i / k + t), q * math.sin(2 * math.pi * i / k + t), z) for i in range(k)]; out = []
    for m, (a, b) in enumerate(points):
        w = 8; out.append(Solid(ring(w, r * 1.6, n + .003), [tuple(range(w))], STEEL, "Hide").moved(None, (a, b, 0)))
        t = .5 * m; out.append(Solid(ring(6, r, n, t) + ring(6, r * .86, n + r * .62, t), [(i, (i + 1) % 6, 6 + (i + 1) % 6, 6 + i) for i in range(6)] + [tuple(range(6, 12))], STEEL, "Hide").moved(None, (a, b, 0)))
    return out


def box_bar(a0, a1, half, n0, n1): return outwards(Solid([(a, b, n) for a in (a0, a1) for b, n in ((-half, n0), (half, n0), (half, n1), (-half, n1))], [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], STEEL))


def hoop(r0, r1, z0, z1, material, sides):
    """A plain ring, for what is small or half hidden."""
    return turned([(r0, z0), (r1, z0), (r1, z1), (r0, z1)], material, 0, steps=sides)


def skin(profile, sides, material, kind=""):
    """Turned like the rest, but without the face that closes the profile at its hidden back."""
    p = _lathe(profile, sides, material, kind); k = len(profile); back = lambda f: {v % k for v in f} == {0, k - 1} if k > 2 else False
    p.faces = [f for f in p.faces if not back(f)] if k > 2 else [f for f in p.faces if np.cross(p.verts[f[1]] - p.verts[f[0]], p.verts[f[2]] - p.verts[f[0]])[:2] @ p.verts[list(f)].mean(0)[:2] > 0]
    return p


def hazard(wide, high, a, b, n, cut=1.0):
    """Black and orange stripes on a black field of their own: only where the machine is lifted."""
    return [Solid([(a + x * wide / 2, b + y * high / 2, n) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(0, 1, 2, 3)], BLACK, "Hide")] + decal("hazard", wide, high, a, b, n + .0012, 0, 0, cut)


def crop(name, u0, u1, v0, v1, wide, a, b, n):
    """A part of a picture on the sheet (v from its top), lying flat at n."""
    x, y, w, h = kit._S["places"][name]; Z = kit._S["size"]; high = wide * h * (v1 - v0) / (w * (u1 - u0)); q = [(x + w * u0) / Z, 1 - (y + h * v1) / Z, (x + w * u1) / Z, 1 - (y + h * v0) / Z]
    return [Solid([(a + i * wide / 2, b + j * high / 2, n) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(0, 1, 2, 3)], STATUS if name in ("status", "panel") else SHEET, "Hide", [((q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3]))])]


def soot(r0, z0, r1, z1, start, end, steps=8):
    """Exhaust soot on a ring or cone: black at r0, gone at r1, thinner towards both ends."""
    x, y, w, h = kit._S["places"]["grime_edge"]; Z = kit._S["size"]; out = []
    for i in range(steps):
        a, b = (math.radians(start + (end - start) * (i + k) / steps) for k in (0, 1)); u, v = ((x + w * (i + k) / steps) / Z for k in (0, 1)); lo, hi = 1 - (y + h * .98) / Z, 1 - (y + h * .05) / Z
        out.append(Solid([(r0 * math.cos(a), r0 * math.sin(a), z0), (r1 * math.cos(a), r1 * math.sin(a), z1), (r1 * math.cos(b), r1 * math.sin(b), z1), (r0 * math.cos(b), r0 * math.sin(b), z0)], [(0, 1, 2, 3)], SHEET, "Hide", [((u, lo), (u, hi), (v, hi), (v, lo))]))
    return out


def dome(r, z, bulge, sides, rows=3):
    """A slightly domed window."""
    R = (r * r + bulge * bulge) / (2 * bulge); top = math.asin(r / R); p = [(R * math.sin(top * i / rows), z + R * math.cos(top * i / rows) - R + bulge) for i in range(rows, 0, -1)]
    v = [(q * math.cos(2 * math.pi * j / sides), q * math.sin(2 * math.pi * j / sides), h) for q, h in p for j in range(sides)] + [(0, 0, z + bulge)]
    f = [(i * sides + j, i * sides + (j + 1) % sides, (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j) for i in range(rows - 1) for j in range(sides)] + [((rows - 1) * sides + j, (rows - 1) * sides + (j + 1) % sides, rows * sides) for j in range(sides)]
    return Solid(v, f, GLASS, "Hide")


def fine_lens(level):
    """The kit's lens; from further off with fewer sides than the kit gives it."""
    return lens(0.75, level, bulge=0.15, throat=0.33, steps=(64, 22, 14, 8)[level])


def clean(solids):
    """Edges that nothing rubs against keep their paint."""
    for p in solids:
        if hasattr(p, "mats"): p.mats = [m[:-4] if m in (ORANGE + "Edge", IRON + "Edge") else m for m in p.mats]
    return solids


def chips(places, n):
    """Knocks down to the bare metal, each with a rim of dark primer; no two alike. places: (a, b, length, height, angle)."""
    out = []; k = 15
    for i, (a, b, long, high, angle) in enumerate(places):
        dice = np.random.default_rng(int(1000 * (abs(a) + 3 * abs(b))) + i); rough = dice.uniform(.42, 1.0, k); at = [2 * math.pi * (j + e) / k for j, e in enumerate(dice.uniform(-.35, .35, k))]
        for m, z, less in ((BLACK, .0010, 0), (STEEL, .0018, .004)):
            out.append(Solid([((long / 2 * q - less) * math.cos(t), (high / 2 * q - less * .6) * math.sin(t), n + z) for q, t in zip(rough, at)], [tuple(range(k))], m, "Hide").moved(turn("z", angle)).moved(None, (a, b, 0)))
    return out


def rubbed(p, outer, holes, bare=STEEL):
    """A plate whose hole edges are rubbed to bare metal: real use, where something slides in and out."""
    n = outer + holes
    for i in range(len(p.mats)):
        if n <= i < (len(p.mats) // n) * n and i % n >= outer and i < 3 * n: p.mats[i] = bare
    return p


LIE = np.array(((1, 0, 0), (0, 0, 1), (0, -1, 0)), float)         # n (or z) becomes up: what is drawn flat lies on top, what is turned stands


def roof(outer, inner, stations, material):
    """A bent plate: outer and inner contour (x, y), drawn along z. stations: (z, foot lift left, foot lift right, dz per point, shrink)."""
    k = len(outer); verts, faces, mats = [], [], []; worn = edge_of(material); O, I = np.asarray(outer, float), np.asarray(inner, float)
    for z, fl, fr, dz, shrink in stations:
        o = O + (I - O) * shrink; i = I.copy(); o[0, 1] += fl; i[0, 1] += fl; o[-1, 1] += fr; i[-1, 1] += fr
        verts += [(x, y, z + d) for (x, y), d in zip(o, dz)] + [(x, y, z + d) for (x, y), d in zip(i[::-1], dz[::-1])]
    m = 2 * k
    for s in range(len(stations) - 1):
        for i in range(m):
            j = (i + 1) % m; faces.append((s * m + i, s * m + j, (s + 1) * m + j, (s + 1) * m + i)); mats.append(worn if s in (0, len(stations) - 2) and abs(stations[s + 1][0] - stations[s][0]) < .03 or i in (k - 1, m - 1) else material)
    for s, flip in ((0, 1), (len(stations) - 1, 0)):
        for i in range(k - 1): q = (s * m + i, s * m + i + 1, s * m + m - 2 - i, s * m + m - 1 - i); faces.append(q[::-1] if flip else q); mats.append(material)
    return outwards(Cast(verts, faces, mats))


# ---------------------------------------------------------------- the barrel
def barrel(level, unit):
    n = (36, 18, 8, 6)[level]; out = moved(fine_lens(level), turn("y", 180), (0, 0, -LENS_Z)) + [rod(0.72, -2.10, -2.04, BLACK, n // 2)] if unit == 1 else []     # a disc behind the mirror: its light stays in it
    out += [turned([(0.70, z0), (q - .02, z0), (q, z0 + .02), (q, z1)], IRON, level, worn=(1,), steps=n) for q, z0, z1 in ((0.915, -2.12, -1.96), (SHELL_R, -1.96, DRUM[0] - .05), (SHELL_R, 0.86, 2.00))]
    out += [turned([(SHELL_R - .01, z0), (SHELL_R + .022, z0 + .01), (SHELL_R + .022, z1 - .01), (SHELL_R - .01, z1)], ORANGE, level, worn=(0, 2), steps=n) for z0, z1 in ((-.92, -.76), (0.90, 1.00)) if level < 2]
    out += [skin([(CORE if unit == 1 else .745, DRUM[1] + .03), (CORE if unit == 1 else .745, .64)], n, IRON), skin([(CORE - .06, .62), (SHELL_R, .62), (SHELL_R, .87), (CORE - .06, .87)], n, IRON), rod(0.60, DRUM[0] - .1, DRUM[1] + .05, IRON, n // 2)]
    out += [hoop(0.825, 0.885, z, z + .05, IRON, n) for z in (DRUM[0] - .06, DRUM[1])]
    if level < 2:
        out += truss_ring(0.825, 0.880, DRUM[0] - .06, DRUM[1] + .05, 12 if level == 0 else 7, IRON, level, 0.05)[2:]
        if unit == 2: out += capacitors(level)
        else:
            out += u_ribs(CORE, 180, 50, 0.10, 0.60, 3, 0.10, 0.052, 0.055, RUBBER, 7, 1)
            for a, b in ((34, 124), (236, 330)): out += fins(0.77, 0.872, 0.09, 0.60, 4 if level == 0 and a < 200 else 3, GUN, 1 if a < 200 and level == 0 else 2, a, b)
    out += [turned([(0, 1.96), (0.90, 1.96), (0.90, 2.03), (0.87, 2.06), (0.78, 2.06), (0.70, 2.02), (0, 2.02)] if level < 2 else [(0, 1.96), (0.90, 1.96), (0.90, 2.06), (0, 2.06)], IRON, level, worn=(2,), steps=n)]
    return barrel_at(out)


def capacitors(level):
    """Unit 2 stores the charge: a ring of capacitor cans under two straps, joined at the back by a copper bar."""
    k = 21 if level == 0 else 11; sides = 8 if level == 0 else 6; out = []; z0, z1 = DRUM[1] + .06, .585; r = .068 if level == 0 else .11
    for i in range(k):
        a = math.radians(36 + 288 * i / (k - 1)); at = (.80 * math.cos(a), .80 * math.sin(a), 0); out.append(rod(r, z0 + .07, z1, GUN, sides).moved(None, at))
        if level == 0: out += [rod(r + .006, z0, z0 + .08, ORANGE, sides).moved(None, at)]
    out += [turned([(.845, z - .028), (.888, z - .028), (.888, z + .028), (.845, z + .028)], IRON, level, 30, 330, steps=(28, 16)[level]) for z in (.27, .47)]
    return out + [turned([(.80, .578), (.872, .578), (.872, .606), (.80, .606)], COPPER, level, 30, 330, steps=(28, 16)[level])]


def work_module(level):
    """Seen from the side: a along the barrel, b up. A bolted cover over a black housing, its red display sunk under a hood."""
    w, h, r = .82, .98, rnd(level); d = .40; cb = .10; hole = soft(rect(-d / 2, d / 2, cb - d * .42, cb + d * .42), .03, 2)
    out = [plate(curve(rect(-w / 2 - .09, w / 2 + .09, -h / 2 - .07, h / 2 + .07), .16, level), 1.78, 2.20, ORANGE, .06, round_=r, edge=ORANGE)]
    out += [pillow(w, h, 2.18, 2.42, .17, .055, PLASTIC_DARK, 3 if level == 0 else 2, 3 if level == 0 else 1, [hole] if level < 2 else ())]
    out += moved(screen(d - .045, d * .84 - .045, level), None, (0, cb, 2.386 if level < 2 else 2.411))
    if level < 2: out += [plate(rect(-d / 2 - .02, d / 2 + .02, cb - d * .42 - .02, cb + d * .42 + .02), 2.33, 2.387, BLACK, 0)]
    if level == 0:
        out += [plate(soft([(-d / 2 - .05, cb + d * .42 + .01), (d / 2 + .05, cb + d * .42 + .01), (d / 2 + .02, cb + d * .42 + .055), (-d / 2 - .02, cb + d * .42 + .055)], .01, 1), 2.41, 2.445, PLASTIC_DARK, .012)]
        out += bolts([(s * .325, t * .40) for s in (-1, 1) for t in (-1, 1)], 2.42, .022) + decal("warn_stencil", .10, None, 0, .39, 2.4215) + decal("small2", .42, None, 0, -.15, 2.4215) + decal("slots", .20, .15, 0, -.32, 2.4215)
    return out


def modules(level): return [s for z in (-1.56, 1.42) for s in side(moved(work_module(level), None, (z, 0, 0)))]


# ---------------------------------------------------------------- the frame
TABS = (-0.90, 0.78)


def rubber(level):
    """The ribbed grip on the post: a comb seen from above, drawn along the post's width."""
    n = 5 if level == 0 else 0; o = [(-.25, 2.28), (.25, 2.28), (.25, 2.44), (.235, 2.468)]; w = .43 / max(n, 1)
    for i in range(n - 1): c = .215 - w * (i + 1); o += [(c + .018, 2.468), (c + .010, 2.437), (c - .010, 2.437), (c - .018, 2.468)]
    return plate(o + [(-.235, 2.468), (-.25, 2.44)], -.07, .07, RUBBER, .012, back=.012).moved(np.array(((0, 0, 1), (1, 0, 0), (0, 1, 0)), float))


def side_frame(level):
    """One casting: posts, rails, a window; tabs for the latches; pockets that make the rails lighter."""
    o = [(-2.22, -.60, .05), (-2.04, -.80, .06), (2.04, -.80, .06), (2.22, -.60, .05), (2.22, -.36, .03), (2.13, -.27, .03), (2.13, .27, .03), (2.22, .36, .03), (2.22, .60, .05), (2.04, .80, .06), (-2.04, .80, .06), (-2.22, .60, .05), (-2.22, .36, .03), (-2.13, .27, .03), (-2.13, -.27, .03), (-2.22, -.36, .03)]
    def rail(b, inner): return [p for z in TABS for p in ((z - .17, b, .03), (z - .12, inner, .03), (z + .12, inner, .03), (z + .17, b, .03))] if level < 2 else []
    hole = [(-1.97, -.44, .06), (-1.80, -.61, .06)] + rail(-.61, -.50) + [(1.80, -.61, .06), (1.97, -.44, .06), (1.97, .44, .06), (1.80, .61, .06)] + rail(.61, .50)[::-1] + [(-1.80, .61, .06), (-1.97, .44, .06)]
    slots = [(-1.64, -1.16), (-0.56, 0.02)] ; pockets = [soft(rect(a, b, s * .705 - .045, s * .705 + .045), .035, 1) for a, b in slots for s in (-1, 1)] if level == 0 else []
    out = [plate(curve(o, .04, level), 2.315, EDGE, ORANGE, bev(.026, level), [curve(hole, .04, level)] + pockets, rnd(level))]
    if level == 0:
        for a, b in slots: out += [plate(rect(a - .03, b + .03, s * .705 - .07, s * .705 + .07), 2.33, 2.385, IRON, 0) for s in (-1, 1)]
        for z in TABS: out += [s for b in (-1, 1) for s in moved(h_latch(.17, EDGE - .004, ORANGE, 1), turn("z", 0 if b > 0 else 180), (z, b * .625, 0))]
    if level < 2: out += [rubber(level).moved(None, (a * 2.165, 0, 0)) for a in (-1, 1)]
    if level == 0:
        out += bolts([(a * 2.09, b * .52) for a in (-1, 1) for b in (-1, 1)], EDGE, .028) + decal("industrial", .52, None, 1.40, .705, EDGE + .002) + decal("m1250", .24, None, 1.84, .705, EDGE + .002)
        out += decal("small2", .5, None, 1.42, -.70, EDGE + .002) + decal("arrow", .17, None, .46, .705, EDGE + .002, 180) + decal("scratches", .5, .16, -1.0, -.70, EDGE + .002)
        out += [pipe([(-1.62, .705, 2.40), (-1.62, .705, 2.450), (-1.18, .705, 2.450), (-1.18, .705, 2.40)], .017, STEEL, 6)] + rung(-1.40, -.70, 2.432) + decal("scratches", .5, .14, -1.40, -.76, EDGE + .002)
    return side(out)


def rung(a, b, n, wide=.40):
    """A fold-out rung, folded down: a bare steel bow on two hinge blocks."""
    w = wide / 2; return [pipe([(a - w, b + .06, n + .018), (a - w, b - .055, n + .018), (a + w, b - .055, n + .018), (a + w, b + .06, n + .018)], .018, STEEL, 6)] + [plate(rect(a + q * w - .035, a + q * w + .035, b + .03, b + .085), n - .01, n + .038, IRON, .01) for q in (-1, 1)]


def clamps(level):
    """What rises from the lower rail and hugs the barrel, and what holds the upper tube on the frame."""
    claw = [(1.20, -.66, .02), (1.20, -.45, .06), (1.09, -.34, .06), (.80, -.34, .02), (.70, -.53, .04), (.90, -.53, .06), (.985, -.62, .04), (.985, -.66, .02)]; out = []
    for z in TABS if level < 2 else (): out += end([plate(curve(claw, .04, level), z - .15, z + .15, IRON, .022, round_=rnd(level))], False)
    ring = [(-.21, -.09), (-.11, -.20), (.09, -.22), (.11, -.32), (.245, -.32), (.245, .06), (.13, .20), (-.11, .20), (-.21, .10)]
    for z in (-0.90,): out += end(moved([plate(curve(ring, .03, level), z - .13, z + .13, IRON, .022, [circle(TR, 14 if level == 0 else 8)] if level < 2 else (), rnd(level))], None, (TU, TY, 0)), False)
    if level == 0: out += side(bolts([(-.90 + s * .07, 1.0) for s in (-1, 1)], 2.445, .024)) + [s for z in TABS for t in (-1, 1) for s in side(bolts([(z + t * .09, -.50)], 2.42, .02))]
    return out


def tubes(level):
    sides = (16, 10, 6, 4)[level]; out = [pipe([(-AX - u, TY, -2.24), (-AX - u, TY, 2.24)], TR, BLACK, sides) for u in (TU, TI)]
    out += [pipe([(-AX - u, -TY, s * .88), (-AX - u, -TY, s * 2.24)], TR, BLACK, sides) for u in (TU, TI) for s in (-1, 1)]
    if level == 0: out += [hoop(TR - .002, TR + .016, z - .03, z + .03, STEEL, 12).moved(None, (-AX - u, TY, 0)) for u in (TU, TI) for z in (-1.09, .95)]
    return out


def saddle(z0, z1, level):
    """The heavy bent plate over both tubes: 7 cm thick, its ends stepped back in the middle, two ribs below, a bolted foot on the spine."""
    x0, x1, s = -2.235, -.465, .235; t = .07; mid = [(-2.0, 0), (-1.88, 1), (-.84, 1), (-.72, 0)]
    o = [(x0 - s, .86), (x0 - s, TOP - s)] + [(x0, TOP)] + [(x, TOP) for x, _ in mid] + [(x1, TOP), (x1 + s, TOP - s), (x1 + s, .86)]
    i = [(x0 - s + t, .86), (x0 - s + t, TOP - s - t * .4)] + [(x0 + t * .4, TOP - t)] + [(x, TOP - t) for x, _ in mid] + [(x1 - t * .4, TOP - t), (x1 + s - t, TOP - s - t * .4), (x1 + s - t, .86)]
    step = np.array([0, 0, 0, *(q for _, q in mid), 0, 0, 0]) * .10; zero = step * 0; n = .10; up = .07
    st = [(z0, up, up, step, .30), (z0 + .022, up, up, step, 0), (z0 + n, up, up, step * .6, 0), (z0 + n * 2, 0, 0, zero, 0), (z1 - n * 2, 0, 0, zero, 0), (z1 - n, up, up, -step * .6, 0), (z1 - .022, up, up, -step, 0), (z1, up, up, -step, .30)]
    if level: st = [st[0], *st[2:-2], st[-1]]
    if level >= 2: return [roof(o, i, [st[0], st[-1]], ORANGE)]
    out = [roof(o, i, st, ORANGE)]; zm = (z0 + z1) / 2
    foot = [(-.31, .95), (-.31, DECK), (-.075, DECK), (-.075, DECK + .06), (-.17, DECK + .06), (-.225, DECK + .13), (-.225, .95)]
    out += [plate([(x, y) for x, y in foot], zm - .24, zm + .24, ORANGE, .014, back=.014)]
    if level == 0:
        rib = [(-2.10, TOP - t + .01), (-2.06, 1.00), (-1.92, .90), (-1.72, .94), (-1.22, .985), (-.98, .97), (-.80, .90), (-.64, 1.00), (-.60, TOP - t + .01)]
        out += [plate(rib, z - .03, z + .03, ORANGE, 0) for z in (z0 + .19, z1 - .19)]
        out += moved(bolts([(.12, -(zm + q)) for q in (-.17, .17)], DECK + .06, .026), np.array(((-1, 0, 0), (0, 0, 1), (0, -1, 0)), float) @ np.eye(3))
    return out


def skirt(level, z0, z1, rung_at, ring_at):
    """Low on the side: one thick plate with a straight upper edge; the rung and the lashing ring lie in pockets of it."""
    o = [(z0, -.84, .03), (z0, -1.10, .05), (z0 + .10, -1.212, .05), (z1 - .10, -1.212, .05), (z1, -1.10, .05), (z1, -.84, .03)]
    if level > 0: return side([plate(curve(o, .03, level), 2.31, 2.44, ORANGE, bev(.026, level))])
    pockets = [(ring_at, .12)] + ([(rung_at, .22)] if rung_at else []); holes = [soft(rect(a - w, a + w, -1.15, -.91), .04, 1) for a, w in pockets]; ol = curve(o, .03, 0)
    out = [rubbed(plate(ol, 2.31, 2.44, ORANGE, .026, holes, 2), len(ol), sum(len(h) for h in holes)), plate(rect(min(a - w for a, w in pockets) - .03, max(a + w for a, w in pockets) + .03, -1.17, -.89), 2.315, 2.355, IRON, 0)]
    ring = smooth([(-.075, .05, .03), (-.075, -.08, .03), (.075, -.08, .03), (.075, .05, .03)], .07, 2)
    out += moved([pipe(ring, .018, STEEL, 6), plate(rect(-.10, .10, .02, .08), 0, .06, IRON, .012)], None, (ring_at, -1.02, 2.352))
    if rung_at: out += rung(rung_at, -1.035, 2.38, .34) + chips([(rung_at + .12, -.882, .10, .030, 2), (rung_at - .16, -1.172, .07, .026, 183), (ring_at - .10, -.885, .05, .028, 5)], 2.4402)
    return side(out)


def floors(level):
    """Below: a plate with two ribs under each end of the barrel."""
    out = []
    for z0, z1 in ((-2.06, -1.06), (1.06, 2.06)):
        out += [plate(rect(-2.32, -.33, z0, z1), 1.12, 1.185, ORANGE, bev(.02, level))]
        if level == 0: out += [plate(rect(-2.22, -.43, z - .035, z + .035), 1.18, 1.22, GREY, .012, edge=GREY) for z in (z0 + .28, z1 - .28)] + decal("grime_edge", 1.8, .16, -1.32, z0 + .09, 1.187, 180)
    return on("-y", out)


def bands(places):
    """The family's double stripe, here black: painted across an upper saddle and down its outer slope."""
    s = .235; e = .0015; q = [(-.60, TOP + e), (-2.235, TOP + e), (-2.235 - s, TOP - s + e)]; return [outward_quad([(*q[i], z0), (*q[i], z1), (*q[i + 1], z1), (*q[i + 1], z0)], (-.3, 1, 0)) for z0, z1 in places for i in (0, 1)]


def outward_quad(p, up):
    n = np.cross(np.subtract(p[1], p[0]), np.subtract(p[2], p[1])); return Solid(p if n @ np.array(up, float) > 0 else p[::-1], [(0, 1, 2, 3)], BLACK, "Hide")


def slope(part, z, mid=0.5):
    """On the outer slope of an upper saddle: a along z, b up the slope."""
    q = math.sqrt(.5); m = np.array(((0, q, -q), (0, q, q), (1, 0, 0)), float); x, y = -2.235 - .235 * mid, TOP - .235 * mid
    return moved(part, m, (x, y, z))


def saddles(level, unit):
    FR, BK = (-2.03, -1.20), (1.04, 2.03); out = saddle(*FR, level) + saddle(*BK, level) + skirt(level, -2.06, -1.06, -1.40, -1.80) + skirt(level, 1.06, 2.06, None, 1.56) + floors(level)
    if level > 0: return out
    top = []                                                                # seen from above, read from the front: a to the left (-x), b to the back
    def pad(a0, a1, b0, b1): return [plate(curve(rect(a0, a1, b0, b1), .05, 0), TOP - .01, TOP + .016, RUBBER, .01)] + decal("tread", a1 - a0 - .06, b1 - b0 - .06, (a0 + a1) / 2, (b0 + b1) / 2, TOP + .0175) + screws([(a, b) for a in (a0 + .05, a1 - .05) for b in (b0 + .05, b1 - .05)], TOP + .0165, .035)
    top += pad(1.36, 2.10, -1.84, -1.39) + pad(1.36, 2.10, 1.50, 1.90)
    top += decal("unit%d" % unit, .23, None, .74, -1.62, TOP + .002) + decal("maxload", .56, None, .93, 1.54, TOP + .002) + decal("karrow", .56, None, .93, 1.80, TOP + .002) + decal("heavyworks", .40, None, .93, 1.66, TOP + .002)
    top += decal("grime_edge", 1.05, .20, 1.36, -1.805, TOP + .0015) + decal("weld", 1.0, .03, 1.36, -1.90, TOP + .002) + decal("grime_edge", 1.05, .20, 1.36, 1.265, TOP + .0012) + decal("grime_edge", 1.05, .20, 1.36, -1.425, TOP + .0012, 180) + decal("grime_edge", 1.05, .20, 1.36, 1.805, TOP + .0012, 180) + bolts([(a, b) for a in (.56, 2.18) for b in (-1.95, -1.28, 1.12, 1.95)], TOP, .024)
    out += moved(top, np.array(((-1, 0, 0), (0, 0, 1), (0, 1, 0)), float), (0, 0, 0))
    out += bands(((1.20, 1.28), (1.33, 1.41)))
    out += slope(hazard(.60, .16, 0, 0, .002, .8), -1.62) + slope(decal("karrow", .50, .13, 0, 0, .002), 1.68)
    return out


def lugs(level):
    """The corners: a cast elbow with a collar round the end of the outer tube, a sunk field inside a raised rim, a stepped corner, and a thick blunt hook with a wide mouth."""
    o = [(.265, -.64, .04), (.265, .035, .04), (.205, .095, .04), (.205, .18, .04), (.127, .258, .04), (-.27, .258, .039), (-.27, .145, .039), (-.03, .145, .035), (-.03, -.03, .035), (-.50, -.03, .04), (-.50, -.18, .05), (-.14, -.18, .05), (.075, -.41, .05), (.075, -.64, .04)]
    field = [(-.09, -.10, .02), (.04, -.10, .025), (.04, .03, .02), (.13, .03, .03), (.20, -.04, .03), (.20, -.37, .02), (.145, -.37, .02)]
    def one(l, low=False):
        sunk = l == 0 and not low; out = [plate(curve(o, .03, l, low), 2.19, 2.45, ORANGE, bev(.03, l), [soft(field, .02, 1)] if sunk else (), rnd(l, low))]
        if sunk: out += [plate(kit._shift(soft(field, .02, 1), .02)[::-1], 2.38, 2.425, ORANGE, 0)]
        if l < 2: out += [turned([(TR - .005, 2.055), (TR + .045, 2.055), (TR + .065, 2.075), (TR + .065, 2.21), (TR - .005, 2.21)], ORANGE, 0, worn=(1,), steps=12 if l == 0 else 8)]
        return moved(out, None, (TU, TY, 0)) + bolts([(TU - .40, TY - .105), (TU - .22, TY - .105), (TU + .17, TY - .54)][:2 if low else 3], 2.45, .027, l) + (bolts([(TU + .12, TY - .10)], 2.425, .034, l) if sunk else [])
    out = [s for f in (True, False) for s in end(pair(one, level), f)]
    if level == 0: out += side(bolts([(a * 2.325, b * y) for a in (-1, 1) for b in (-1, 1) for y in ((.42, .62) if b > 0 else ())], 2.445, .028))
    return out


def cradles(level):
    """Black castings above and below the lens; behind, the same ones hold the barrel's tail, cut away for the yoke."""
    r = RIM + .02; steps = (16, 8, 4, 2)[level]; out = []; a0 = math.degrees(math.asin(.40 / r))
    front = [(1.08, .40, .034), (1.08, 1.02, .04), (.95, 1.16, .04), (-.85, 1.16, .04), (-1.0, 1.02, .04), (-1.0, .40, .034)] + [(*p, 0) for p in arc(r, 180 - a0, a0, steps)]
    def pads(l, places): return [s for u in places for s in [plate(rect(-.30, .30, -.12, .12), 0, .031, IRON, .02, edge=IRON).moved(LIE, (u, 1.16, 2.21))] + (moved(decal("dash_orange", .30, .065, 0, 0, .032), LIE, (u, 1.16, 2.21)) if l == 0 else [])]
    def one(l, low=False): return [plate(curve(front, .03, l, low), *CRADLE, IRON, bev(.028, l), round_=rnd(l, low), edge=IRON)] + (pads(l, (.40, -.36)) if l < 2 else []) + bolts([(.36, 1.05), (-.32, 1.05), (.96, .50), (-.92, .50)], CRADLE[1], .028, l)
    out += end(pair(one, level), True); g = FLANGE + .006; back = [(1.08, .36, .034), (1.08, 1.02, .04), (.95, 1.16, .04), (-.05, 1.16, .04), (-.18, 1.02, .04), (-.18, .91, .04), (.05, .68, .04)] + [(*p, 0) for p in arc(g, 122, 39, max(2, steps // 2), (FAN_U, 0))]
    def two(l, low=False): return [plate(curve(back, .03, l, low), *CRADLE, IRON, bev(.028, l), round_=rnd(l, low), edge=IRON)] + (pads(l, (.40,)) if l < 2 else []) + bolts([(.36, .86), (.0, 1.02), (.97, .56)], CRADLE[1], .028, l)
    return out + end(pair(two, level), False)


def guard(level):
    """The steel ring in front of the lens rim with its six short claws."""
    out = [skin([(RIM + .06, 2.35), (RIM + .06, 2.41), (RIM + .045, 2.425), (RIM + .004, 2.425)], (96, 32, 14, 8)[level], STEEL)]
    if level > 1: return []
    if level < 2:
        claw = soft([(.80, -.03), (.86, -.075), (1.02, -.09), (1.02, .09), (.86, .075), (.80, .03)], .015, 1)
        for i in range(6): out += moved([plate(claw, 2.40, 2.452, IRON, .012)] + bolts([(.965, 0)], 2.452, .020, level), turn("z", 30 + 60 * i))
    return end(out, True)


def service_lid(level):
    """Unit 2's front: a cast, dished, eight-sided cover over the capacitor bank. Hinge on the outside, two dogs on the inside, the state panel under glass in its middle."""
    n = (32, 18, 14, 8)[level]; o = [(.875 / math.cos(math.pi / 8) * math.cos(math.radians(t)), .875 / math.cos(math.pi / 8) * math.sin(math.radians(t)), .05) for t in np.arange(22.5, 360, 45)]
    if level > 1: return end([rod(RIM, 2.08, 2.28, IRON, n), plate(curve(o, .05, level), 2.28, 2.40, ORANGE, 0), rod(.53, 2.40, 2.42, BLACK, n)] + decal("panel", .88, None, 0, 0, 2.422), True)
    out = [turned([(.60, 2.08), (RIM - .02, 2.08), (RIM, 2.10), (RIM, 2.235), (RIM - .025, 2.26), (.60, 2.26)], IRON, level, worn=(3,), steps=n), hoop(.70, .885, 2.255, 2.30, RUBBER, n)]
    out += [plate(curve(o, .05, level), 2.295, 2.405, ORANGE, bev(.03, level), [circle(.665, n)], rnd(level)), turned([(.50, 2.318), (.545, 2.318), (.655, 2.392), (.675, 2.392)], IRON, 0, steps=n)]
    out += [turned([(.535, 2.31), (.535, 2.40), (.512, 2.428), (.462, 2.428), (.440, 2.405), (.440, 2.34)], PLASTIC_DARK, 0, steps=max(n, 44) if level == 0 else n), skin([(.496, 2.424), (.496, 2.4315), (.478, 2.4315), (.478, 2.424)], 44 if level == 0 else n, RING, "Hide"), rod(.45, 2.33, 2.366, BLACK, n)] + decal("panel", .86, None, 0, 0, 2.3685) + ([dome(.445, 2.398, .045, 24)] if level == 0 else [])
    out += [plate(rect(.525, .685, -.032, .032), 2.30, 2.398, ORANGE, .014).moved(turn("z", 45 * i)) for i in range(8)]
    out += [plate(rect(.88, 1.085, -.30, .30), 2.06, 2.20, IRON, .015)] + [plate(rect(.90, 1.05, min(q * .115, q * .27), max(q * .115, q * .27)), 2.19, 2.38, IRON, .015) for q in (-1, 1)]     # the hinge: bracket, knuckles, pin, strap
    k = 12 if level == 0 else 8; out += moved([rod(.060, a, b, m, k) for a, b, m in ((-.27, -.115, IRON), (-.105, .105, ORANGE), (.115, .27, IRON))] + [rod(.030, -.295, .295, STEEL, 8)], LIE, (.985, 0, 2.385)) + [plate(rect(.71, .985, -.095, .095), 2.39, 2.435, ORANGE, .014)]
    for t in (135, 225): out += moved([plate(rect(.94, 1.05, -.065, .065), 2.34, 2.41, IRON, .01), plate(soft([(.73, -.045), (.80, -.075), (1.055, -.075), (1.055, .075), (.80, .075), (.73, .045)], .015, 1), 2.402, 2.446, GUN, .014)] + (bolts([(.985, 0)], 2.446, .042) if level == 0 else []), turn("z", t))
    if level == 0:
        out += [pipe([(-.765, -.17, 2.39), (-.765, -.17, 2.452), (-.765, .17, 2.452), (-.765, .17, 2.39)], .018, STEEL, 8)] + bolts([(.79 * math.cos(math.radians(t)), .79 * math.sin(math.radians(t))) for t in np.arange(22.5, 360, 45)], 2.405, .026) + bolts([(.755, -.05), (.755, .05)], 2.435, .018)
        out += decal("karrow", .36, None, 0, .768, 2.407) + decal("small2", .44, None, 0, -.768, 2.407)
    return end(out, True)


def exhaust(level):
    """At the tail, outwards of the port: a duct with a fan in it, its bolted flange held by both cradles and the yoke."""
    if level > 1: return end([rod(FLANGE, 2.05, 2.36, IRON, 8).moved(None, (FAN_U, 0, 0))], False)
    r = FAN_R; n = (36, 14)[level]; out = [turned([(r, 2.0), (FLANGE, 2.0), (FLANGE, 2.29), (FLANGE - .02, 2.31), (r + .07, 2.31), (r + .055, 2.37), (r + .03, 2.39), (r, 2.39)], IRON, 0, worn=(2, 5), steps=n), rod(r, 2.055, 2.085, BLACK, n // 2)]
    out += [turned([(r - .012, 2.355), (r + .034, 2.392), (r + .012, 2.402), (r - .012, 2.392)], STEEL, 0, steps=n)] + [turned([(q, 2.325), (q + .026, 2.325), (q + .013, 2.36)], STEEL, 0, steps=(18, 10)[level]) for q in (.12, .265)] + [box_bar(.125, r + .01, .014, 2.31, 2.335).moved(turn("z", 60 * i + 30)) for i in range(6)]
    if level == 0: out += bolts([((r + .11) * math.cos(math.radians(60 * i)), (r + .11) * math.sin(math.radians(60 * i))) for i in range(6)], 2.31, .024)
    out = moved(out, None, (FAN_U, 0, 0))
    if level == 0: out += moved(soot(r + .010, 2.405, r + .040, 2.394, 20, 175, 12) + soot(r + .010, 2.4045, r + .038, 2.394, 200, 330, 8) + soot(r + .072, 2.3118, FLANGE - .02, 2.3118, 5, 185, 12), None, (FAN_U, 0, 0)) + moved(soot(FLANGE + .01, CRADLE[1] + .0015, FLANGE + .30, CRADLE[1] + .0015, 40, 118, 8), None, (FAN_U, 0, 0))
    return end(out, False)


def far_half(unit):
    """From far away: the big shapes in their colours."""
    lo = lambda a, b, c, d, e, g, m: Solid([(x, y, z) for x in (a, b) for y in (c, d) for z in (e, g)], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], m)
    out = barrel_at([turned([(0, -2.38), (RIM, -2.38), (SHELL_R, 2.06), (0, 2.06)], IRON, 3, steps=8)])
    if unit == 1: out += barrel_at([hoop(.75, RIM, -LENS_Z, -2.3, PEARL, 8), Solid([(.75 * math.cos(math.pi * i / 4), -.75 * math.sin(math.pi * i / 4), -2.40) for i in range(8)], [tuple(range(8))], VORTEX, "Hide", [tuple((math.cos(math.pi * i / 4), math.sin(math.pi * i / 4)) for i in range(8))])])
    else: out += end([plate(circle(.95, 8), 2.30, 2.40, ORANGE, 0), plate(circle(.53, 8), 2.40, 2.42, BLACK, 0)] + decal("panel", .88, None, 0, 0, 2.422))
    for y in (-1, 1): out += [lo(-2.43, -2.31, min(y * .6, y * .8), max(y * .6, y * .8), -2.2, 2.2, ORANGE), lo(-2.33, -2.07, min(y * .83, y * 1.09), max(y * .83, y * 1.09), -2.2, 2.2, BLACK)] + [lo(-2.45, -.25, min(y * .95, y * 1.2), max(y * .95, y * 1.2), a, b, m) for a, b, m in ((-2.36, -2.05, IRON), (-2.03, -1.2, ORANGE), (1.04, 2.03, ORANGE), (2.05, 2.36, IRON))]
    return out + [lo(-2.45, -2.31, -1.2, 1.2, a, b, ORANGE) for a, b in ((-2.45, -2.0), (2.0, 2.45))]


def half(level, unit):
    if level == 3: return far_half(unit)
    return clean(barrel(level, unit) + modules(level) + side_frame(level) + clamps(level) + tubes(level) + saddles(level, unit)) + lugs(level) + clean(cradles(level) + (guard(level) if unit == 1 else service_lid(level)) + exhaust(level))


# ---------------------------------------------------------------- between the barrels: what makes it one machine
def spine(level):
    """The cast beam that carries both barrels: its sides are hollowed to hug them."""
    r = .93; k = (8, 4, 2, 1)[level]; t = math.degrees(math.asin(DECK / r)); right = [(AX + r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in np.linspace(180 + t, 180 - t, k + 1)]
    o = [(-.30, -1.0), (-.24, -1.17), (.24, -1.17), (.30, -1.0), (.30, -.72)] + right + [(-x, y) for x, y in right[::-1]] + [(-.30, -.72)]
    out = [plate(o, -2.10, 2.12, IRON, .02, round_=1)]
    if level < 2:
        out += [pipe([(x, DECK + .025, a), (x, DECK + .025, b)], .022, m, 6) for x, m in ((-.045, RUBBER), (0, BRAID), (.045, RUBBER)) for a, b in ((-2.0, -1.04), (.66, 1.98))]
    out += [plate(curve([(-.18, -.60), (.18, -.60), (.20, -.36), (.155, 0), (.20, .36), (.18, .60), (-.18, .60), (-.20, .36), (-.155, 0), (-.20, -.36)], .03, level), 2.08, 2.34, ORANGE, .025, round_=rnd(level)).moved(turn("y", 180))]
    out += moved([plate(rect(-.215, .215, -.88, .88), 2.05, 2.27, IRON, bev(.02, level))] + ([plate(rect(q * .10 - .02, q * .10 + .02, .56 if t > 0 else -.84, .84 if t > 0 else -.56), 2.26, 2.31, IRON, .008) for q in (-1, 1) for t in (-1, 1)] if level == 0 else []), turn("y", 180))      # closes the front between the barrels
    if level == 0: out += moved(bolts([(s * .10, t * .50) for s in (-1, 1) for t in (-1, 1)], 2.34, .026) + decal("serial_karrow", .24, None, 0, .03, 2.342) + moved(screen(.15, .13, 0), None, (0, .30, 2.34)) + decal("inspect", .22, None, 0, -.24, 2.342), turn("y", 180))
    return out


def pumps(level):
    """One narrow cast plate along the spine, on a web, with the family's row of three sockets: dished collars, each with a thin light, a pump in each."""
    z0, z1 = -1.12, .72; w = .315
    if level > 1: return [block((.6, .34, 1.6), (0, .80, -.2), ORANGE, .03)]
    n = 22 if level == 0 else 12; o = [(-w, z0 + .10), (-w + .10, z0), (w - .10, z0), (w, z0 + .10), (w, z1 - .10), (w - .10, z1), (-w + .10, z1), (-w, z1 - .10)]
    flat = lambda pts: [(x, -z) for x, z in pts]                          # LIE turns b into -z
    out = moved([plate(curve(flat(o)[::-1], .03, level), .90, .995, ORANGE, .022, [circle(.225, n, (0, -z)) for z in PUMPS], rnd(level))], LIE)
    out += [plate(rect(min(q, q * .82), max(q, q * .82), .60, .91), z0 + .06, z1 - .06, IRON, 0) for q in (-.24, .24)]
    for z in PUMPS:
        out += moved([turned([(.062, .885), (.232, .885), (.250, 1.008), (.235, 1.018), (.214, 1.012), (.182, .930), (.170, .905), (.062, .905)], IRON, 0, worn=(3,), steps=n), turned([(.180, .928), (.198, .950), (.186, .955)], RING, 0, steps=n, kind="Hide")], LIE, (0, 0, z))
        if level == 0: out += moved([hoop(.056, .10, .90, .925, STEEL, 12)], LIE, (0, 0, z))
    if level == 0:
        top = [q for i, z in enumerate(PUMPS) for q in decal("st%d" % (3 - i), .05, None, .262, -z - .205, .9968, 180) + decal("soot", .54, .24, -.02 + .05 * i, -z - .26, .9962) + decal("soot", .22, .14, .10 - .08 * i, -z - .27, .9966)]
        out += moved(top + bolts([(s * .25, -z) for s in (-1, 1) for z in (z0 + .125, z1 - .125)], .995, .024), LIE)
    return out


def ties(level):
    """Castings from tube to tube: at both ends of the machine with a lifting eye, and two over the pumps' gaps."""
    o = [(-.70, .81, .05), (-.24, .81, .05), (-.17, .74, .04), (.17, .74, .04), (.24, .81, .05), (.70, .81, .05), (.72, 1.04, .05), (.60, 1.14, .06), (.34, 1.14, .05), (.24, 1.215, .05), (-.24, 1.215, .05), (-.34, 1.14, .05), (-.60, 1.14, .06), (-.72, 1.04, .05)]
    def one(l, low=False, port=False): return [plate(curve([(x, max(y, .80), q) for x, y, q in o] if port else o, .04, l, low), 2.19, 2.452, ORANGE, bev(.03, l), [curve(rect(-.14, .14, .97, 1.12), .06, l)] if l < 2 else (), rnd(l, low))] + bolts([(s * u, .93) for s in (-1, 1) for u in ((.48,) if low else (.36, .60))], 2.452, .032, l) + (hazard(.44, .085, 0, .865, 2.4535) if l == 0 else [])
    out = moved(pair(one, level), turn("y", 180)) + pair(lambda l, low=False: one(l, low, True), level)      # behind, they stay clear of the port
    bridge = [(-.70, .87, .04), (-.60, .78, .05), (-.36, .80, .04), (-.30, .70, .04), (.30, .70, .04), (.36, .80, .04), (.60, .78, .05), (.70, .87, .04), (.70, 1.04, .05), (.60, 1.13, .06), (.36, 1.13, .06), (.30, .90, .03), (-.30, .90, .03), (-.36, 1.13, .06), (-.60, 1.13, .06), (-.70, 1.04, .05)]
    for z in (-.50, .10) if level < 2 else (): out += [plate(curve(bridge, .04, level), z - .065, z + .065, IRON, .018, [circle(TR, 12 if level == 0 else 6, (s * .50, TY)) for s in (-1, 1)] if level < 2 else (), rnd(level))]
    return out


def feeds(level):
    """A cross-feed pipe from barrel to barrel before and behind the pumps: out of a bolted flange on each shell, over the spine."""
    if level > 1: return []
    out = []; k = 8 if level == 0 else 6; c, q = math.cos(math.radians(52)), math.sin(math.radians(52)); m = np.array(((0, q, c), (0, -c, q), (1, 0, 0)), float)
    for z in (-1.13, .745):
        p = [(-AX + c * d, q * d, z) for d in (.86, .957)]; out.append(pipe(smooth(p + [(-x, y, w) for x, y, w in p[::-1]], .06, 2 if level == 0 else 1), .06, STEEL, k))
        one = [turned([(.05, .865), (.125, .865), (.125, .905), (.115, .915), (.078, .915), (.078, .935), (.05, .935)], IRON, 0, worn=(2,), steps=12 if level == 0 else 8)] + bolts([(.100 * math.cos(math.radians(a)), .100 * math.sin(math.radians(a))) for a in (30, 150, 270)], .915, .016, level)
        one = moved(one, m, (-AX, 0, z)); out += one + mirror(one, 0)
        if level == 0: out += [hoop(.055, .085, e - .025, e + .025, COPPER, k).moved(turn("y", 90), (0, q * .957, z)) for e in (0,)]
    return out


def yoke(level):
    """Behind: the casting that grips both barrels and carries the game's large conveyor port; its orange collar keeps a black gap round the port."""
    r = FLANGE + .008; e = AX + FAN_U; k = (8, 4, 2, 1)[level]; ys = .56; t = math.degrees(math.asin(ys / r)) if ys < r else 90; hug = [(e + r * math.cos(math.radians(a)), r * math.sin(math.radians(a)), 0) for a in np.linspace(180 + t * .75, 180 - t * .75, k + 1)]
    o = [(-.86, -1.17, .06), (.86, -1.17, .06), (1.0, -1.0, .06), (1.0, -.86, .05), (1.24, -.62, .05), (1.24, -.50, .03)] + hug + [(1.24, .50, .03), (1.24, .62, .05), (1.0, .86, .05), (1.0, 1.0, .06), (.86, 1.17, .06)]; o += [(-x, y, q) for x, y, q in o[:1:-1]]
    out = [plate(curve(o, .04, level), 2.06, 2.385, IRON, bev(.03, level), [curve(rect(-.76, .76, -.76, .76), .20, level)] if level < 2 else (), edge=IRON), plate(rect(-.80, .80, -.80, .80), 2.30, 2.362, BLACK, 0)]    # the port's hole: 1.52 m wide, 11 cm deep
    c = [(-.70, -.93, .05), (.70, -.93, .05), (.93, -.70, .05), (.93, .70, .05), (.70, .93, .05), (-.70, .93, .05), (-.93, .70, .05), (-.93, -.70, .05)]
    out += [plate(curve(c, .05, level), 2.37, 2.43, ORANGE, bev(.025, level), [curve(rect(-.80, .80, -.80, .80), .21, level)], rnd(level))] + port(1.5, SIZE[2] / 2 - FLUSH, BLACK, min(2 * level, 2) if level < 2 else 3, 2.35)
    if level < 2: out += [plate(rect(.985, 1.135, -.07, .07), 2.36, 2.450, IRON, .014).moved(turn("z", 45 + 90 * i)) for i in range(4)]      # four cast lugs hold the port's collar
    if level == 0: out += bolts([(s * .868, q) for s in (-1, 1) for q in (-.45, 0, .45)], 2.43, .03) + bolts([(a * .767, b * .767) for a in (-1, 1) for b in (-1, 1)], 2.450, .030) + bolts([(s * 1.10, q) for s in (-1, 1) for q in (-.56, .56)], 2.38, .034)
    if level == 0: out += [q for s in (-1, 1) for q in moved([rod(.075, 1.16, 1.18, IRON, 12), turned([(0, 1.17), (.048, 1.17), (.048, 1.205), (.036, 1.218), (0, 1.218)], STEEL, 0, steps=12)], LIE, (s * .50, 0, 2.125))]
    return out


def belly(level):
    """Seen from below: the fork tunnels stand out as two channels with cross ribs; between them a sunk floor with a bolted hatch and a drain, two hatches in the spine's foot."""
    if level > 1: return []
    out = [plate(rect(-2.05, -.30, -.26, .26), 1.04, 1.10, GUN, 0)] + [plate(curve(rect(-1.62, -.72, -.17, .17), .05, 1), 1.09, 1.135, ORANGE, .016)]
    ribs = (-2.02, -1.50, -.98, -.46) if level == 0 else (-2.02, -.42); out += [plate(rect(x - .035, x + .035, z - .31, z + .31), 1.18, 1.222, GREY, .014, edge=GREY) for x in ribs for z in (-.52, .52)]
    if level == 0:
        out += [plate(rect(x - .035, x + .035, -.235, .235), 1.09, 1.165, IRON, .01) for x in (-1.80, -.54)] + bolts([(x, z) for x in (-1.56, -.78) for z in (-.115, .115)], 1.135, .026) + decal("m1250", .48, None, -1.17, 0, 1.1365, 180)
        out += [turned([(0, 1.09), (.075, 1.09), (.075, 1.115), (.062, 1.125), (0, 1.125)], STEEL, 0, steps=12).moved(None, (-1.93, .13, 0))] + bolts([(-1.93, .13)], 1.125, .030)
        out += [plate(soft(rect(-.21, .21, q - .30, q + .30), .05, 1), 1.165, 1.195, ORANGE, .012) for q in (-1.5, 1.5)] + bolts([(x, q + z) for q in (-1.5, 1.5) for x in (-.15, .15) for z in (-.23, .23)], 1.195, .020)
    return on("-y", out)


def forks(level):
    """Two pockets right through the machine below the barrels, their mouths in a black beam on either side."""
    out = []; P = (-.52, .52); w, b0, b1 = .27, -1.165, -.925
    if level > 1: return [block((4.7, .34, 1.9), (0, -1.02, 0), IRON, .04)]
    for z in P: out += on("+x", [plate(rect(b0 - .03, b1 + .03, z - w - .03, z + w + .03), -2.2, 2.2, IRON, 0, [rect(b0, b1, z - w, z + w)])])
    o = [(-.98, -1.12, .04), (-.88, -1.215, .04), (.88, -1.215, .04), (.98, -1.12, .04), (.98, -.90, .04), (.90, -.82, .04), (-.90, -.82, .04), (-.98, -.90, .04)]
    ol = curve(o, .04, level); holes = [curve(rect(z - w, z + w, b0, b1), .035, level) for z in P]; one = [plate(ol, 2.06, 2.45, IRON, .026, holes, rnd(level))]
    if level == 0: rubbed(one[0], len(ol), sum(len(h) for h in holes)); one += chips([(P[0] - .20, -.900, .11, .030, 3), (P[0] + .13, -1.188, .13, .022, 180), (P[1] + .02, -.898, .08, .030, 176), (P[1] + .24, -1.186, .10, .024, 4)], 2.4502)
    if level == 0: one += hazard(.40, .15, 0, -1.045, 2.4515, .6) + bolts([(s * .90, -.99) for s in (-1, 1)], 2.45, .03)
    one = side(one) + belly(level); return out + one + mirror(one, 0)


def console(level):
    """The service screen in the window of the right side: it folds up from a hinge bracket on the lower rail, held by one stay, fed by one cable."""
    if level > 1: return []
    out = [plate(curve(rect(-.30, .30, -.20, .20), .04, level), -.05, .0, PLASTIC_DARK, .012, back=.01), plate(curve(rect(-.30, .30, -.20, .20), .04, level), 0, .03, ORANGE, .012, [curve(rect(-.254, .254, -.154, .154), .025, level)], rnd(level))]
    px, py, _, _ = kit._S["places"]["panel"]; Z = kit._S["size"]; q = .47 / 2, .27 / 2; ground = ((px + 130) / Z, 1 - (py + 320) / Z); k = 24 if level == 0 else 12; turnings = [2 * math.pi * i / k for i in range(k)]
    shown = [Solid([(-q[0], -q[1], .0162), (q[0], -q[1], .0162), (q[0], q[1], .0162), (-q[0], q[1], .0162)], [(0, 1, 2, 3)], STATUS, "Hide", [(ground,) * 4])]
    shown += [Solid([(-.112 + .094 * math.cos(t), .094 * math.sin(t), .018) for t in turnings], [tuple(range(k))], STATUS, "Hide", [tuple(((px + 320 + 145 * math.cos(t)) / Z, 1 - (py + 232 - 145 * math.sin(t)) / Z) for t in turnings)])]      # our sign, cut round so that nothing of the gauge comes with it
    shown += crop("panel", .28, .72, .585, .785, .200, .102, .030, .018) + crop("panel", .335, .665, .805, .860, .150, .102, -.052, .018)
    out += moved(screen(.47, .27, level, shown=shown), None, (0, 0, .004))      # one picture on one black ground: sign, range, charge
    out = moved(out, turn("x", -30), (0, -.205, 2.325)); out += [plate(soft([(-2.365, -.41), (-2.385, -.385), (-2.415, -.385), (-2.435, -.41), (-2.425, -.63), (-2.325, -.63)][::-1], .012, 1), q - .02, q + .02, IRON, .008, back=.008).moved(np.array(((0, 0, 1), (0, 1, 0), (-1, 0, 0)), float)) for q in (-.15, .15)]
    out += [_lathe([(0, -.20), (.020, -.20), (.020, .20), (0, .20)], 8, STEEL, "Hide").moved(turn("y", 90), (0, -.408, 2.408)), plate(rect(-.17, .17, -.64, -.60), 2.33, 2.425, IRON, .01), pipe([(0, -.24, 2.285), (0, -.63, 2.345)], .020, STEEL, 8)]
    if level == 0: out += [pipe(smooth([(.20, -.22, 2.29), (.21, -.30, 2.235), (.24, -.48, 2.26), (.24, -.63, 2.345)], .06, 2), .015, RUBBER, 6)]
    return moved(out, np.array(((0, 0, 1), (0, 1, 0), (-1, 0, 0)), float), (0, 0, .02))


def middle(level):
    if level == 3: return [block((1.0, 2.2, 4.8), (0, 0, 0), IRON, .05)] + port(1.5, SIZE[2] / 2 - FLUSH, IRON, 3)
    return clean(spine(level) + pumps(level) + ties(level) + feeds(level) + yoke(level) + forks(level) + console(level))


# ---------------------------------------------------------------- what moves: each round its own zero
def coil_drum(level):
    """Eight copper packs between separators; two separators are orange so that the turning can be seen. About z."""
    n = (8, 6, 4)[level]; r = .80; z0, z1 = DRUM[0] + .025, DRUM[1] - .025; per = 360 / n; out = [turned([(.64, z0), (.70, z0), (.70, z1), (.64, z1)], BLACK, 0, steps=(20, 12, 8)[level])]; w = (5, 2, 1)[level]; m = .02; step = (z1 - z0 - 2 * m) / w
    prof = [(.69, z0 + m)] + [q for i in range(w) for q in ((r - .03, z0 + m + step * i), (r, z0 + m + step * (i + .3)), (r, z0 + m + step * (i + .7)))] + [(r - .03, z1 - m), (.69, z1 - m)]
    for i in range(n):
        out.append(turned(prof, COPPER, 0, per * (i + .12), per * (i + .88), steps=(36, 24, 20)[level]))
        if level < 2: out.append(turned([(.69, z0), (r + .008, z0), (r + .008, z1), (.69, z1)], ORANGE if i % (n // 2) == 0 else IRON, 0, per * (i - .07), per * (i + .07), steps=72))
    return out


def crosshead(level):
    """A pump's orange head on its chrome rod, at the low end of its way."""
    k = (18, 10, 6)[level]; out = [rod(.05, .72, .97, CHROME, 12 if level == 0 else 6), turned([(0, .955), (.105, .955), (.135, .985), (.135, 1.050), (.108, 1.080), (0, 1.080)], ORANGE, 0, worn=(1, 3), steps=k)]
    if level == 0: out += [shell(.03, .068, 1.075, 1.090, STEEL, 1, .004, steps=6)]
    return moved(out, LIE)


def fan(level):
    """The rotor in an exhaust; from further off only its hub."""
    out = [cap(.11, 2.16, 2.295, IRON, (16, 8, 6)[level], .03)]; n = (9, 6, 0)[level]
    for i in range(n):
        q = [(.09, -.035, 2.14), (FAN_R - .04, -.10, 2.12), (FAN_R - .025, .05, 2.21), (.09, .035, 2.23)]; v = [(x, y, z + d + .05) for d in (0, .012) for x, y, z in q]
        out.append(outwards(Solid(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], GREY)).moved(turn("z", 360 / n * i)))
    return out


def WHOLE(level): return half(level, 1) + mirror(half(level, 2), 0) + middle(level)
