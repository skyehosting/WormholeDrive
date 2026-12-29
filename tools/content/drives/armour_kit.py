"""What a warship's drive is made of besides the common kit: armour plates with worn lips, soot, louvres, shock mounts. No Blender in here.

Every vertical side is built looking at it: a to the right, b up, n outwards (FACE). Top: a = x, b = to the front. Bottom: a = x, b = to the back."""
import kit as K
from kit import *
from solids import lathe, slab, box, tube, rectangle


def cols(*c): return np.array(c, float).T
FACE = {"left": SIDES["-x"], "right": cols((0, 0, -1), (0, 1, 0), (1, 0, 0)), "front": cols((-1, 0, 0), (0, 1, 0), (0, 0, -1)), "back": SIDES["+z"], "top": SIDES["+y"], "bottom": SIDES["-y"]}
BLADE, CORE = "VesperBlade", "VesperStateCore"  # brushed, heat-tinted steel (blade_picture.py); the engine's light, in the colour of the state
GUN = "VesperFrame"                             # the frame's own gunmetal, a step lighter than the kit's, with a sheen on its edges ("VesperFrameEdge")
OWN_EDGE = (OLIVE, GUN)
def edge_of(material): return material + "Edge" if material == GUN else K.edge_of(material)


def plate(outline, n0, n1, material, bevel=0.008, holes=(), round_=1, edge=None, back=0.0, kind=""):
    """The kit's plate, but only olive armour and the frame have edges of their own by themselves; other castings say edge="worn"."""
    edge = edge_of(material) if edge == "worn" or edge is None and material in OWN_EDGE else edge or material
    return K.plate(outline, n0, n1, material, bevel, holes, round_, edge, back, kind)


def flat(s):
    """Every face with corners of its own: hard machined facets, where the shading would round them into a pillow."""
    return Cast(np.concatenate([s.verts[list(f)] for f in s.faces]), [tuple(range(i, i + len(f))) for i, f in zip(np.cumsum([0] + [len(f) for f in s.faces]), s.faces)], getattr(s, "mats", None) or [s.material] * len(s.faces), s.kind)


def scorch(low, high):
    """Heat marks: dark along the line low, fading out softly to the line high (the same number of points each), drawn with half of the sheet's soot, from its dark middle to its rim."""
    k = len(low); x0, y0, x1, y1 = K._uv("soot"); y0 = (y0 + y1) / 2; u = [x0 + (x1 - x0) * (.40 + .20 * i / (k - 1)) for i in range(k)]
    return [Solid([*low, *high], [(i, i + 1, k + i + 1, k + i) for i in range(k - 1)], SHEET, "Hide", [((u[i], y0), (u[i + 1], y0), (u[i + 1], y1), (u[i], y1)) for i in range(k - 1)])]


def streak(foot, across, up, deep=.30):
    """One tongue of soot from a foot point outwards: soft at its end and at both its sides. across, up: its half width and its length, as arrows; deep: how far from the soot's dark middle it begins."""
    x0, y0, x1, y1 = K._uv("soot"); y0 = (y0 + y1) / 2 * (1 - deep) + y1 * deep; foot, across, up = (np.asarray(v, float) for v in (foot, across, up)); return Solid([foot - across, foot + across, foot + across * 1.25 + up, foot - across * 1.25 + up], [(0, 1, 2, 3)], SHEET, "Hide", [((x0, y0), (x1, y0), (x1, y1), (x0, y1))])


def face(side, solids): return [s.moved(FACE[side]) for s in solids]
def both(solids, axis): return solids + mirror(solids, axis)
def tilted(solids, axis, degrees, at): return moved(solids, turn(axis, degrees), at)


def grown(line, by):
    """An outline moved outwards by so much (anticlockwise in, anticlockwise out)."""
    return [tuple(p) for p in K._shift(line, -by)]


def loft(rings, material, edges=(), kind=""):
    """A ring of armour round an opening: loops (outline, n) one after another, closed to a tube; edges: numbers of the bands that are worn."""
    k = len(rings[0][0]); verts = [(a, b, n) for line, n in rings for a, b in line]; faces, mats = [], []
    for r in range(len(rings)):
        s = (r + 1) % len(rings)
        for i in range(k): j = (i + 1) % k; faces.append((r * k + i, r * k + j, s * k + j, s * k + i)); mats.append(edge_of(material) if r in edges and material in OWN_EDGE else material)
    return Cast(verts, faces, mats, kind)


def armour(line, n0, n1, slope=0.10, drop=0.10, material=OLIVE, holes=(), lip=0.014, level=0, worn=None):
    """A faceted plate: upright foot, wide sloped flanks (slope wide, drop high), flat face; both breaks have a worn lip (worn: by itself only on olive and the frame)."""
    worn = material in OWN_EDGE if worn is None else worn
    if level > 0: lip = 0
    loops = [list(line) if area(line) > 0 else list(line)[::-1]] + [list(h) if area(h) < 0 else list(h)[::-1] for h in holes]; e = edge_of(material) if worn else material
    rows = [(0, 0, n0, None), (0, 0, n1 - drop - lip * .5, material)] + ([(lip * .7, lip * .7, n1 - drop + lip * .5, e), (slope - lip * .7, .02, n1 - lip * .6, material), (slope + lip * .5, .03, n1, e)] if lip else [(slope, 0, n1, material)])
    verts, faces, mats, start = [], [], [], []
    for out, ins, n, _ in rows:
        start.append([])
        for h, loop in enumerate(loops): start[-1].append(len(verts)); by = -ins if h else out; verts += [(a, b, n) for a, b in (K._shift(loop, abs(by)) if by else loop)]
    for l in range(len(rows) - 1):
        for h, loop in enumerate(loops):
            k = len(loop); s, t = start[l][h], start[l + 1][h]
            for i in range(k): j = (i + 1) % k; faces.append((s + i, s + j, t + j, t + i)); mats.append(rows[l + 1][3])
    for l, flip in ((0, True), (len(rows) - 1, False)):
        tri = K._triangles([[(start[l][h] + i, verts[start[l][h] + i][:2]) for i in range(len(loop))] for h, loop in enumerate(loops)]); faces += [t[::-1] for t in tri] if flip else tri; mats += [material] * len(tri)
    return Cast(verts, faces, mats)


def chamfered(a0, a1, b0, b1, c=0.1, *each):
    """A rectangle with cut corners; each: own cut of low-low, high-low, high-high, low-high."""
    ll, hl, hh, lh = each or (c,) * 4; p = [(a0 + ll, b0), (a1 - hl, b0), (a1, b0 + hl), (a1, b1 - hh), (a1 - hh, b1), (a0 + lh, b1), (a0, b1 - lh), (a0, b0 + ll)]
    return [q for i, q in enumerate(p) if math.dist(q, p[i - 1]) > 1e-6]


def octagon(r, centre=(0, 0)): return [(centre[0] + r / math.cos(math.pi / 8) * math.cos(math.radians(22.5 + 45 * i)), centre[1] + r / math.cos(math.pi / 8) * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]


def bolts(points, n, r=0.034, level=0):
    """Hexagon heads sunk in a dark dish; the small ones are painted screws from the sheet."""
    if r < .0275 and level == 0: return screws(points, n + .0005, r * 3.0)
    out = []
    for i, (a, b) in enumerate(points if level == 0 else ()):
        disc = [(r * 1.75 * math.cos(math.pi * k / 5), r * 1.75 * math.sin(math.pi * k / 5), .002) for k in range(10)]; head = [(r * math.cos(math.pi * k / 3 + i), r * math.sin(math.pi * k / 3 + i), z) for z in (0, r * .42) for k in range(6)]
        out += [s.moved(None, (a, b, n)) for s in (Solid(disc, [tuple(range(10))], BLACK, "Hide"), Solid(head, [tuple(range(6, 12))] + [(k, (k + 1) % 6, 6 + (k + 1) % 6, 6 + k) for k in range(6)], STEEL, "Hide"))]
    return out


def louvres(a0, a1, b0, b1, n0, n1, count, material=IRON, level=0):
    """Armour slats: thick, slanted, one above the other, in front of the dark. The opening round them is somebody else's."""
    out = [plate(rect(a0, a1, b0, b1), n0 - .02, n0, BLACK, 0)]; step = (b1 - b0) / count; w = (a1 - a0) / 2
    if level > 1: return out
    for i in range(count): out += tilted([plate(rect(-w, w, -step * .52, step * .40), -.022, .022, material, .010 if level == 0 else 0)], "x", 40, ((a0 + a1) / 2, b0 + step * (i + .5), (n0 + n1) / 2 + .02))
    return out


def mount(r, half, turns, wire, level=0):
    """A shock mount along z: a heavy coil spring round a damper, both ends seated."""
    if level: return [lathe([(0, -half), (r, -half), (r, half), (0, half)], 6, STEEL, "Support")]
    k = 7; path = [(r * math.cos(2 * math.pi * i / k), r * math.sin(2 * math.pi * i / k), -half + 2 * half * i / (turns * k)) for i in range(turns * k + 1)]
    return [tube(path, wire, 4, STEEL, "Support"), lathe([(0, -half), (r * .5, -half), (r * .5, 0), (r * .34, 0), (r * .34, half), (0, half)], 8, BLACK, "Support")] + [lathe([(0, s * half - .03), (r * 1.4, s * half - .03), (r * 1.4, s * half + .03), (0, s * half + .03)], 10, GUN, "Support") for s in (-1, 1)]


def mantle(ys, zs, height, n0, holes=(), low=.05, material=OLIVE):
    """One thick shell over a grid (a: zs, b: ys), its outer face at height(b), so that it can bulge like the barrel under it.
    holes: (a0, a1, b0, b1); every rim, also round the holes, is cut back by low and worn."""
    def lines(v, edges): return sorted({round(x, 5) for x in v} | {round(e, 5) for e, _ in edges} | {round(e + d * low, 5) for e, d in edges})
    A = lines([], [(zs[0], 1), (zs[1], -1)] + [q for h in holes for q in ((h[0], -1), (h[1], 1))]); B = lines(ys, [(ys[0], 1), (ys[-1], -1)] + [q for h in holes for q in ((h[2], -1), (h[3], 1))]); w = len(B); t = len(A) * w
    inside = lambda i, j: 0 <= i < len(A) - 1 and 0 <= j < w - 1 and not any(h[0] < (A[i] + A[i + 1]) / 2 < h[1] and h[2] < (B[j] + B[j + 1]) / 2 < h[3] for h in holes)
    rim = lambda i, j: not all(inside(i + p, j + q) for p in (-1, 0) for q in (-1, 0)); verts = [(a, b, n0) for a in A for b in B] + [(a, b, height(b) - (low * .8 if rim(i, j) else 0)) for i, a in enumerate(A) for j, b in enumerate(B)]; faces, mats = [], []
    for i in range(len(A) - 1):
        for j in range(w - 1):
            if not inside(i, j): continue
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; ids = [u * w + v for u, v in q]; high = [n for n, c in enumerate(q) if not rim(*c)]; m = material if len(high) == 4 or len(high) == 3 and low == 0 else edge_of(material)
            if len(high) in (1, 3):   # a corner: two flat triangles, folded from the odd point outwards
                k = high[0] if len(high) == 1 else next(n for n in range(4) if n not in high); ids = ids[k:] + ids[:k]; faces += [(t + ids[0], t + ids[1], t + ids[2]), (t + ids[0], t + ids[2], t + ids[3])]; mats += [m] * 2
            else: faces.append(tuple(t + v for v in ids)); mats.append(m)
            for n, (di, dj) in enumerate(((0, -1), (1, 0), (0, 1), (-1, 0))):
                if not inside(i + di, j + dj): u, v = [q[e][0] * w + q[e][1] for e in (n, (n + 1) % 4)]; faces.append((u, v, t + v, t + u)); mats.append(material)
    return Cast(verts, faces, mats)


def rungs(level, a, places, n, wide=.30):
    """What lies behind the holes of a ladder: a dark pocket and a round bar for each rung."""
    return [] if level > 1 else [q for b in places for q in (plate(rect(a - wide / 2 - .02, a + wide / 2 + .02, b - .15, b + .15), n - .20, n - .14, BLACK, 0), pipe([(a - wide / 2 - .01, b, n - .035), (a + wide / 2 + .01, b, n - .035)], .024, STEEL, (8, 5)[level]))]


def lamp(a, b, n, level=0, wide=.10): return [] if level > 1 else [plate(rect(-wide * .75, wide * .75, -.042, .042), 0, .022, BLACK, .008).moved(None, (a, b, n)), plate(rect(-wide / 2, wide / 2, -.018, .018), .02, .026, RING, 0, kind="Hide").moved(None, (a, b, n))]


class Part:
    """Something built at a level of detail: 0 close by, 1 and 2 plainer."""
    def __init__(self, level): self.L = level
    def steps(self, *by_level): return by_level[min(self.L, len(by_level) - 1)]
    def fine(self, solids): return solids if self.L == 0 else []
