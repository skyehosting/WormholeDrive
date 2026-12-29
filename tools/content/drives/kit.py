"""The parts all our drives are made of: what makes a drive look like a finished product. No Blender in here. Every part is a list of Solids, in metres.
A flat part lies on a side: a, b along it, n outwards; on(side, part) puts it on a side of the block. A barrel's axis is z."""
import json, math, os
import numpy as np
from solids import SIDES, Solid, lathe as _lathe, turn, tube as _tube

# livery paints (own materials); each has a worn twin for its edges: PAINT + "Edge"
GREY, PEARL, BLACK = "VesperGrey", "VesperPearl", "VesperBlack"          # performance
ORANGE, IRON = "VesperOrange", "VesperIron"                              # industrial (IRON: black castings)
OLIVE, GUN = "VesperOlive", "VesperGunmetal"                             # military
SHIP = "PaintedMetalColorable"                                           # takes the ship's colour
STEEL, BRUSHED, CHROME, COPPER, RUBBER, BRAID, CARBON = "MetalDull", "BrushedMetal", "Chrome", "Copper", "Rubber", "BraidedSteel", "CarbonFiber"
RING = "VesperStateLight"   # the light ring round a lens: takes the colour of the state
ATLAS, YELLOW = "ConveyorsAtlas", "PaintedMetalYellow"   # the game's conveyor ports
GLOW, ENERGY, AMBER, GREEN, RED = "EmissiveWhite", "EmissiveColorable", "VesperAmberLight", "EmissiveGreen", "EmissiveRed"
STATUS = "VesperStatus"   # displays that take the colour of the lens: blue ready, orange active, red recharging, dark off
HOLO = "VesperHologram"   # the range as light on the glass of a mirror, in the colour of the state 
PLASTIC, PLASTIC_DARK = "VesperPlastic", "VesperPlasticDark"   # moulded covers and grips: fine grain, soft sheen, no metal under it
SHEET, GLASS, VORTEX, SCREEN = "VesperSheet", "ClearGlass", "Vortex", "Terminal"
MARKS = "VesperProtoMarks"   # a Prototech's signs
PAINTS = (GREY, PEARL, BLACK, ORANGE, IRON, OLIVE, GUN)
STEPS = (64, 32, 16, 8)
PARTS = os.environ.get("DRIVE_PARTS") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../obj/DriveParts")   # what textures.py and cut_ports.py made
_S = json.load(open(os.path.join(PARTS, "sheet.json")))


class Cast(Solid):
    """A Solid whose faces can have different materials (mats: one per face)."""
    def __init__(self, verts, faces, mats, kind="", uv=None, section=None, piece=None):
        super().__init__(verts, faces, mats[0], kind, uv, section, piece); self.mats = list(mats)

    def moved(self, turn=None, by=(0, 0, 0)):
        v = self.verts if turn is None else self.verts @ np.asarray(turn, float).T
        return Cast(v + np.asarray(by, float), self.faces, self.mats, self.kind, self.uv, self.section, self.piece)


def edge_of(material): return material + "Edge" if material in PAINTS else material
def on(side, solids, by=(0, 0, 0)): return [s.moved(SIDES[side], by) for s in solids]
def moved(solids, turn=None, by=(0, 0, 0)): return [s.moved(turn, by) for s in solids]


def mirror(solids, axis):
    """The other hand. Labels and displays keep reading the right way: their picture is turned back."""
    out = []
    for s in solids:
        v = s.verts.copy(); v[:, axis] *= -1; faces = [tuple(reversed(f)) for f in s.faces]; uv = [u and tuple(reversed(u)) for u in s.uv] if s.uv else None
        if uv and s.material in (SHEET, STATUS, MARKS):
            us = [p[0] for u in s.uv for p in u]; lo, hi = min(us), max(us); uv = [tuple((lo + hi - p[0], p[1]) for p in u) for u in uv]
        out.append(Cast(v, faces, s.mats, s.kind, uv, s.section, s.piece) if isinstance(s, Cast) else Solid(v, faces, s.material, s.kind, uv, s.section, s.piece))
    return out


def outwards(s):
    """Turns a closed shape right side out if it is inside out."""
    c = s.verts.mean(0); vol = 0.0
    for f in s.faces:
        p = s.verts[list(f)] - c
        for i in range(1, len(f) - 1): vol += p[0] @ np.cross(p[i], p[i + 1])
    if vol < 0: s.faces = [tuple(reversed(f)) for f in s.faces]; s.uv = [u and tuple(reversed(u)) for u in s.uv] if s.uv else None
    return s


# ---------------------------------------------------------------- outlines
def area(p): p = np.asarray(p); return 0.5 * float(np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]))


def soft(points, r=0.02, steps=2):
    """An outline with rounded corners. points: (a, b) or (a, b, radius of its own); steps: pieces per corner (1 = cut)."""
    p = [np.array(q[:2], float) for q in points]; radii = [q[2] if len(q) > 2 else r for q in points]; out = []
    for i, here in enumerate(p):
        u, v = p[i - 1] - here, p[(i + 1) % len(p)] - here; lu, lv = np.linalg.norm(u), np.linalg.norm(v); u, v = u / lu, v / lv
        half = math.acos(max(-1, min(1, u @ v))) / 2; reach = min(radii[i] / max(math.tan(half), 1e-3), lu * 0.48, lv * 0.48)
        if radii[i] <= 0 or reach < 1e-4 or half > 1.55: out.append(tuple(here)); continue
        s, e = here + u * reach, here + v * reach; k = max(1, round(steps * (math.pi - 2 * half) / (math.pi / 2)))
        rr = reach * math.tan(half); c = here + (u + v) / np.linalg.norm(u + v) * (rr / math.sin(half)); a0 = math.atan2(*(s - c)[::-1]); a1 = math.atan2(*(e - c)[::-1]); d = (a1 - a0 + math.pi) % (2 * math.pi) - math.pi
        out += [tuple(c + rr * np.array((math.cos(a0 + d * j / k), math.sin(a0 + d * j / k)))) for j in range(k + 1)]
    return out


def rect(a0, a1, b0, b1): return [(a0, b0), (a1, b0), (a1, b1), (a0, b1)]
def arc(r, start, end, steps, centre=(0, 0)): return [(centre[0] + r * math.cos(math.radians(start + (end - start) * i / steps)), centre[1] + r * math.sin(math.radians(start + (end - start) * i / steps))) for i in range(steps + 1)]
def circle(r, steps, centre=(0, 0)): return arc(r, 0, 360 - 360 / steps, steps - 1, centre)


def _shift(p, by):
    """Every edge moved to its left by so much (into the material: outer outlines run anticlockwise, holes clockwise)."""
    p = np.asarray(p, float); e = np.roll(p, -1, 0) - p; n = np.stack((-e[:, 1], e[:, 0]), 1); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); m = np.roll(n, 1, 0); dot = np.sum(n * m, 1)
    return p + (n + m) * (by / np.maximum(0.35, 1 + dot))[:, None]


def _triangles(loops):
    """Triangles over an outline with holes. loops: lists of (index, point); the first anticlockwise, the rest clockwise."""
    poly = list(loops[0]); cross = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    def cuts(a, b, c, d):
        if any(math.dist(x, y) < 1e-9 for x in (a, b) for y in (c, d)): return False
        return cross(a, b, c) * cross(a, b, d) < 0 and cross(c, d, a) * cross(c, d, b) < 0
    for hole in sorted(loops[1:], key=lambda h: -max(p[0] for _, p in h)):
        best = None
        for j, (_, q) in enumerate(hole):
            for i, (_, p) in enumerate(poly):
                d = math.dist(p, q)
                if best and d >= best[0]: continue
                edges = [(poly[k][1], poly[(k + 1) % len(poly)][1]) for k in range(len(poly))] + [(h[k][1], h[(k + 1) % len(h)][1]) for h in loops[1:] for k in range(len(h))]
                if not any(cuts(p, q, a, b) for a, b in edges): best = (d, i, j)
        _, i, j = best; poly = poly[:i + 1] + hole[j:] + hole[:j + 1] + poly[i:]
    out = []; guard = 0
    while len(poly) > 3 and guard < 4000:
        guard += 1; n = len(poly); choice = None
        for i in range(n):
            a, b, c = poly[i - 1][1], poly[i][1], poly[(i + 1) % n][1]; x = cross(a, b, c)
            if x <= 1e-12: continue
            if any(cross(a, b, p) >= -1e-12 and cross(b, c, p) >= -1e-12 and cross(c, a, p) >= -1e-12 for _, p in poly if min(math.dist(p, a), math.dist(p, b), math.dist(p, c)) > 1e-9): continue
            longest = max(math.dist(a, b), math.dist(b, c), math.dist(c, a)); q = x / longest ** 2
            if choice is None or q > choice[0]: choice = (q, i)
        if choice is None:
            i = min(range(n), key=lambda k: abs(cross(poly[k - 1][1], poly[k][1], poly[(k + 1) % n][1])))
        else: i = choice[1]; out.append((poly[i - 1][0], poly[i][0], poly[(i + 1) % n][0]))
        poly.pop(i)
    if len(poly) == 3: out.append(tuple(q[0] for q in poly))
    return out


def plate(outline, n0, n1, material, bevel=0.008, holes=(), round_=1, edge=None, back=0.0, kind=""):
    """THE part for frames, cradles, covers: any outline (also with notches) with holes, raised from n0 to n1, with worn, bevelled edges.
    round_: 1 = cut edge, 2-3 = rounded edge. back: bevel of the far side. edge: material of the bevel (default: the worn twin)."""
    loops = [list(outline) if area(outline) > 0 else list(outline)[::-1]] + [list(h) if area(h) < 0 else list(h)[::-1] for h in holes]; edge = edge or edge_of(material)
    levels = ([(back, n0, material)] if back else []) + [(0, n0 + back, edge if back else material)]; top = [(bevel * (1 - math.cos(t)), n1 - bevel * (1 - math.sin(t))) for t in (math.pi / 2 * i / round_ for i in range(round_ + 1))] if bevel else [(0, n1)]
    levels += [(top[0][0], top[0][1], material)] + [(i, n, edge if (round_ < 3 or 0 < k < round_ - 1 or round_ == 3 and k == 1) else material) for k, (i, n) in enumerate(top[1:])]
    verts, faces, mats, start = [], [], [], []
    for by, n, _ in levels:
        start.append([])
        for loop in loops: start[-1].append(len(verts)); verts += [(a, b, n) for a, b in (_shift(loop, by) if by else loop)]
    for l in range(len(levels) - 1):
        for h, loop in enumerate(loops):
            k = len(loop); s, t = start[l][h], start[l + 1][h]
            for i in range(k): j = (i + 1) % k; faces.append((s + i, s + j, t + j, t + i)); mats.append(levels[l + 1][2])
    for l, flip in ((0, True), (len(levels) - 1, False)):
        tri = _triangles([[(start[l][h] + i, verts[start[l][h] + i][:2]) for i in range(len(loop))] for h, loop in enumerate(loops)])
        faces += [t[::-1] for t in tri] if flip else tri; mats += [material] * len(tri)
    return Cast(verts, faces, mats, kind)


def block(size, at, material, bevel=0.01, round_=1, corner=0.0, kind=""):
    """A box, all its edges bevelled; corner: radius of its four upright (n) edges."""
    w, h, d = (x / 2 for x in size); c = max(corner, bevel); out = soft(rect(-w, w, -h, h), c, 1 if corner <= bevel else 3)
    return plate(out, -d, d, material, bevel, round_=round_, back=bevel, kind=kind).moved(None, at)


def pillow(w, h, n0, n1, r, puff, material, steps=4, rows=3, holes=(), kind=""):
    """A module cover: a rounded rectangle whose rim rolls over softly (puff: radius of the roll)."""
    return plate(soft(rect(-w / 2, w / 2, -h / 2, h / 2), r, steps), n0, n1, material, puff, holes, rows, edge=material, kind=kind)


# ---------------------------------------------------------------- round things
def turned(profile, material, level=0, start=0.0, end=360.0, worn=(), steps=None, kind=""):
    """An outline (r, z), anticlockwise, turned round z. worn: numbers of the outline's edges that are worn."""
    n = steps or STEPS[min(level, 3)]; n = n if end - start > 359.9 else max(2, round(n * (end - start) / 360)); s = _lathe(profile, n, material, kind, start, end)
    if not worn: return s
    k, count = len(profile), len(s.faces); per = k - sum(profile[i][0] < 1e-6 and profile[(i + 1) % k][0] < 1e-6 for i in range(k)); order = [i for i in range(k) if not (profile[i][0] < 1e-6 and profile[(i + 1) % k][0] < 1e-6)]
    return Cast(s.verts, s.faces, [edge_of(material) if f < n * per and order[f % per] in worn else material for f in range(count)], kind)


def shell(r0, r1, z0, z1, material, level=0, bevel=0.01, start=0.0, end=360.0, steps=None):
    """A barrel section: a ring from r0 to r1, both outer rims bevelled and worn."""
    return turned([(r0, z0), (r1 - bevel, z0), (r1, z0 + bevel), (r1, z1 - bevel), (r1 - bevel, z1), (r0, z1)], material, level, start, end, (1, 3), steps)


def pipe(path, r, material, sides=12, kind="Support"): return _tube(path, r, sides, material, kind)


def smooth(points, corner=0.08, steps=4):
    """A path with rounded corners."""
    p = np.asarray(points, float); out = [p[0]]
    for i in range(1, len(p) - 1):
        a, b = p[i - 1] - p[i], p[i + 1] - p[i]; la, lb = np.linalg.norm(a), np.linalg.norm(b); c = min(corner, la * 0.49, lb * 0.49); s, e = p[i] + a / la * c, p[i] + b / lb * c
        out += [(1 - t) ** 2 * s + 2 * t * (1 - t) * p[i] + t * t * e for t in np.linspace(0, 1, steps + 1)]
    return np.array(out + [p[-1]])


def sweep(path, ups, wide, high, material, bevel=0.004, kind=""):
    """A flat bar bent along a path; ups: which way is outwards at each point (one, or one per point). Its foot lies on the path."""
    p = np.asarray(path, float); u = np.broadcast_to(np.asarray(ups, float), p.shape); prof = [(-wide / 2, 0), (wide / 2, 0), (wide / 2, high - bevel), (wide / 2 - bevel, high), (-wide / 2 + bevel, high), (-wide / 2, high - bevel)]; rows = []
    for i in range(len(p)):
        t = p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)]; t /= np.linalg.norm(t); n = u[i] - t * (u[i] @ t); n /= np.linalg.norm(n); s = np.cross(n, t); rows.append([p[i] + s * x + n * y for x, y in prof])
    k = len(prof); e = edge_of(material); faces, mats = [], []
    for r in range(len(p) - 1):
        for i in range(k): j = (i + 1) % k; faces.append((r * k + i, r * k + j, (r + 1) * k + j, (r + 1) * k + i)); mats.append(e if i in (2, 4) else material)
    faces += [tuple(reversed(range(k))), tuple(range((len(p) - 1) * k, len(p) * k))]; mats += [material] * 2
    return outwards(Cast([v for r in rows for v in r], faces, mats, kind))


def on_barrel(points, r, step=8.0):
    """(degrees, z) points -> (path on the barrel of radius r, ups), with points added so that it bends well."""
    out = [points[0]]
    for a, b in zip(points, points[1:]): k = max(1, math.ceil(abs(b[0] - a[0]) / step)); out += [(a[0] + (b[0] - a[0]) * i / k, a[1] + (b[1] - a[1]) * i / k) for i in range(1, k + 1)]
    c = [(math.cos(math.radians(t)), math.sin(math.radians(t)), z) for t, z in out]; return np.array([(r * x, r * y, z) for x, y, z in c]), np.array([(x, y, 0) for x, y, _ in c])


def u_ribs(r, mid, half_deg, z0, z1, count, gap, wide, high, material, corner=5.0, level=0):
    """Nested U-shaped heat ribs wrapped round a barrel, open towards +z; mid: where on the barrel (degrees), outermost: +-half_deg, z0..z1. gap in metres."""
    out = []; per = math.degrees(gap / r)
    for i in range(count):
        h = half_deg - per * i; z = z0 + gap * i; cz = min(math.radians(corner) * r, (z1 - z) * 0.4); ring = [(mid - h, z1), (mid - h, z + cz), (mid - h + corner * 0.3, z + cz * 0.3), (mid - h + corner, z), (mid + h - corner, z), (mid + h - corner * 0.3, z + cz * 0.3), (mid + h, z + cz), (mid + h, z1)]
        p, u = on_barrel(ring, r, 8 if level == 0 else 16); out.append(sweep(p, u, wide, high, material, high * 0.3))
    return out


def truss_ring(r0, r1, z0, z1, count, material, level=0, rim=0.02):
    """A pierced ring: two hoops with slanted struts between them; what turns behind it can be seen."""
    out = [shell(r0, r1, z0, z0 + rim, material, level, 0.004), shell(r0, r1, z1 - rim, z1, material, level, 0.004)]
    if level > 1: return out
    for i in range(count):
        a = 360 / count * i; b = a + 180 / count
        for s, e in ((a, b), (b, a + 360 / count)):
            za, zb = (z0 + rim * .5, z1 - rim * .5) if s == a else (z1 - rim * .5, z0 + rim * .5); p, u = on_barrel([(s, za), (e, zb)], r0 + 0.002, 20); out.append(sweep(p, u, rim * 0.95, r1 - r0 - 0.004, material, 0.003))
    return out


def drum(r, z0, z1, coils, level=0, wire=0.012, body=BLACK, copper=COPPER):
    """The coil drum that turns: copper packs between separators, every third one marked."""
    out = [turned([(r - wire * 5, z0), (r - wire * 2.2, z0), (r - wire * 2.2, z1), (r - wire * 5, z1)], body, level)]; per = 360 / coils; m = 0.012
    for i in range(coils):
        a = per * i
        if level <= 1:
            turns = max(2, round((z1 - z0 - 2 * m) / (wire * 2.1))); step = (z1 - z0 - 2 * m) / turns
            for q in range(turns): z = z0 + m + step * (q + .5); out.append(turned([(r - wire * 2.2, z - wire * .9), (r - wire * .4, z - wire * .9), (r, z - wire * .4), (r, z + wire * .4), (r - wire * .4, z + wire * .9), (r - wire * 2.2, z + wire * .9)], copper, 0, a + per * .14, a + per * .86, (), max(24, coils * 4)))
        else: out.append(turned([(r - wire * 2.2, z0 + m), (r, z0 + m), (r, z1 - m), (r - wire * 2.2, z1 - m)], copper, 0, a + per * .14, a + per * .86, (), coils * 2))
        if level <= 1: out.append(turned([(r - wire * 2.4, z0), (r + wire * .3, z0), (r + wire * .3, z1), (r - wire * 2.4, z1)], GLOW if i % 3 == 0 else body, 0, a - per * .055, a + per * .055, (), 360 // 6))
    return out


def fins(r0, r1, z0, z1, count, material=STEEL, level=0, start=0.0, end=360.0):
    """Cooling fins: thin discs side by side round the barrel."""
    step = (z1 - z0) / count; t = step * 0.32
    return [turned([(r0, z0 + step * (i + .5) - t), (r1 - t, z0 + step * (i + .5) - t), (r1, z0 + step * (i + .5)), (r1 - t, z0 + step * (i + .5) + t), (r0, z0 + step * (i + .5) + t)], material, max(level, 1), start, end) for i in range(count)]


def tube_clamp(r, wide, material, level=0, thick=0.022, ear=0.045, at=90):
    """A clamp round a tube along z (middle 0): a ring with an ear and a cross bolt at 'at' degrees."""
    out = [shell(r - 0.002, r + thick, -wide / 2, wide / 2, material, level + 1, 0.006)]; g = ear * .35
    ears = [plate(soft([(s * g * .3, r), (s * (g + ear * .5), r), (s * (g + ear * .5), r + thick + ear * .8), (s * g * .3, r + thick + ear * .8)], 0.006, 1), -wide * .42, wide * .42, material, 0.004, back=0.004) for s in (-1, 1)]
    if level < 2: out += moved(ears + ([_lathe([(0, -g - ear * .62), (ear * .2, -g - ear * .62), (ear * .2, g + ear * .62), (0, g + ear * .62)], 8, STEEL, "Hide").moved(turn("y", 90), (0, r + thick + ear * .42, 0))] if level == 0 else []), turn("z", at - 90))
    return out


def hook_lug(r, material, level=0, size=0.13, thick=0.05, pin=STEEL):
    """The family's corner: seen from the front (a: outwards sideways, b: outwards up), a collar round the tube at 0 0 with an elbow that ends in an open hook. Middle of its thickness at n = 0."""
    s = size; o = soft([(-r - .03, -r - .03, .03), (r + .03, -r - .03, .02), (r + .03, r * .2, .01), (s, r * .2, .02), (s, s * .55, .012), (s * .80, s * .55, .012), (s * .80, r + .034, .012), (r + .02, r + .034, .02), (r * .3, r + .034, .02), (-r - .03, r + .03, .03)], 0.02, 3 if level == 0 else 1)
    out = [plate(o, -thick / 2, thick / 2, material, 0.010, [circle(r, 20 if level == 0 else 10)] if level < 2 else (), 2 if level == 0 else 1, back=0.010)]
    if level == 0: out += [_lathe([(0, -thick * .62), (.011, -thick * .62), (.011, thick * .62), (0, thick * .62)], 10, pin, "Hide").moved(None, (s * .90, r * .2 + .028, 0))]
    return out


def h_latch(size, n, colour="VesperOrange", level=0):
    """The small H-shaped latch, standing upright (b up), on a dark bed; n = the surface it sits on."""
    s = size; h = [(-.34, -.5), (-.12, -.5), (-.12, -.12), (.12, -.12), (.12, -.5), (.34, -.5), (.34, .30), (.18, .5), (-.18, .5), (-.34, .30)]; out = [plate(soft(rect(-s * .5, s * .5, -s * .62, s * .62), s * .1, 1), n - .004, n + s * .06, BLACK, s * .04, edge=BLACK, kind="Hide")]
    if level < 2: out.append(plate(soft([(a * s, b * s) for a, b in h], s * .05, 1), n + s * .05, n + s * .24, colour, s * .06, kind="Hide"))
    if level == 0: out.append(_lathe([(0, -s * .40), (s * .06, -s * .40), (s * .06, s * .40), (0, s * .40)], 8, STEEL, "Hide").moved(turn("y", 90), (0, -s * .30, n + s * .15)))
    return out


def grip(long, wide, n0, n1, level=0, material=RUBBER, ribs=9):
    """A ribbed rubber grip, its length along b."""
    out = [plate(soft(rect(-wide / 2, wide / 2, -long / 2, long / 2), wide * .3, 2), n0, n1, material, (n1 - n0) * .4, round_=2, kind="Hide")]
    if level == 0: out += [plate(soft(rect(-wide * .5, wide * .5, -long / ribs * .22, long / ribs * .22), .002, 1), n1 - .004, n1 + .005, material, .002, kind="Hide").moved(None, (0, (i - (ribs - 1) / 2) * long / ribs * .86, 0)) for i in range(ribs)]
    return out


def module(w, h, deep, cover, display="display", level=0, frame=None):
    """A side module: a soft cover with a sunk display. Its foot at n = 0, its face at n = deep. b up."""
    d = min(w, h) * 0.50; cb = h * 0.10; hole = soft(rect(-d / 2, d / 2, cb - d * .42, cb + d * .42), .008, 2); r = min(w, h) * .20; puff = min(.034, deep * .55)
    if level > 1: return [pillow(w, h, 0, deep, r, puff, cover, 2, 1)] + decal(display, d * .9, d * .76, n=deep + .001, b=cb)
    out = [pillow(w, h, 0, deep, r, puff, cover, 4 if level == 0 else 2, 4 if level == 0 else 2, [hole]), plate(soft(rect(-d / 2 - .01, d / 2 + .01, cb - d * .42 - .01, cb + d * .42 + .01), .01, 1), deep - .05, deep - .018, BLACK, 0)]
    out += decal(display, d * .96, d * .80, n=deep - .0165, b=cb)
    if level == 0: out += [plate(soft(rect(-w * .5 - .012, w * .5 + .012, -h * .5 - .012, h * .5 + .012), r + .01, 4), -.004, deep * .22, frame or BLACK, .006)] + decal("small1", w * .5, None, n=deep + .001, b=-h * .5 + puff + .025)
    return out


def spring(r, z0, z1, turns, wire, material=STEEL, level=0):
    """A coil spring along z, with its damper inside."""
    if level > 1: return [_lathe([(0, z0), (r, z0), (r, z1), (0, z1)], 8, material)]
    k = 10 if level == 0 else 6; path = [(r * math.cos(2 * math.pi * i / k), r * math.sin(2 * math.pi * i / k), z0 + (z1 - z0) * i / (turns * k)) for i in range(turns * k + 1)]
    return [_tube(path, wire, 6 if level == 0 else 4, material, "Support"), _lathe([(0, z0), (r * .5, z0), (r * .5, (z0 + z1) / 2), (r * .32, (z0 + z1) / 2), (r * .32, z1), (0, z1)], 12, CHROME, "Support")]


def hex_bolt(a, b, n, r=0.018, level=0, sunk=False, material=STEEL):
    """A real hexagon bolt with its washer; sunk: in a dark dish."""
    if level > 0: return []
    out = [_lathe([(0, n - .004), (r * 1.7, n - .004), (r * 1.7, n + r * .16), (0, n + r * .16)], 12, BLACK if sunk else material, "Hide"), _lathe([(0, n), (r, n), (r, n + r * .55), (r * .8, n + r * .75), (0, n + r * .75)], 6, material, "Hide")]
    return [s.moved(None, (a, b, 0)) for s in out]


# ---------------------------------------------------------------- the lens
def lens(r, level=0, rim=PEARL, throat=0.16, petals=0, opened=0.75, bulge=0.30, ring=1.26, hologram=None, steps=None):
    """The mouth, looking to +n, the front of its rim at n = 0; r: radius of the glass. steps: its sides, if not as many as anything round. The rim reaches ring * r. hologram "500", "2000", "3000": the range drawn in light on the inside of the glass; "-500" the other way up, for lenses placed with on("-z")."""
    k = r; q = [(k * 1.0, -throat), (k * ring, -throat), (k * ring, -k * .030), (k * (ring - .008), -k * .010), (k * (ring - .024), 0), (k * (ring - .105), 0), (k * (ring - .118), -k * .006), (k * 1.040, -k * .082), (k * 1.030, -k * .098), (k * 1.0, -k * .10)]   # a flat face with a hard rim, then a cone down to the glass
    out = [turned(q, rim, level, steps=steps)]; out.append(turned([(k * .930, -throat), (k * 1.004, -throat), (k * 1.004, -k * .08), (k * .97, -k * .085), (k * .960, -k * .12), (k * .945, -k * .125), (k * .940, -k * .235), (k * .930, -k * .235)], BLACK, level, steps=steps))
    out.append(turned([(k * .986, -k * .095), (k * 1.003, -k * .095), (k * 1.003, -k * .078), (k * .986, -k * .083)], RING, level, kind="Hide", steps=steps))
    if level <= 1 and petals:
        inner = k * (.45 + .40 * opened)
        for i in range(petals):
            t, w = math.radians(360 / petals * i), math.radians(360 / petals); z = -k * .19; c = [(k * .93, t), (k * .93, t + w * 1.02), (inner, t + w * 1.75), (inner * .985, t + w * .85)]; lift = (0, .008, .008, 0)
            out.append(Solid([(x * math.cos(g), x * math.sin(g), z + l + d) for d in (-.006, 0) for (x, g), l in zip(c, lift)], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], BRUSHED, "Hide"))
    n = steps or STEPS[min(level, 3)]; out.append(Solid([(0, 0, -k * .24)] + [(k * .95 * math.cos(2 * math.pi * i / n), k * .95 * math.sin(2 * math.pi * i / n), -k * .24) for i in range(n)], [(0, i + 1, (i + 1) % n + 1) for i in range(n)], VORTEX, "Hide", [((0, 0), *((math.cos(2 * math.pi * j / n), math.sin(2 * math.pi * j / n)) for j in (i, i + 1))) for i in range(n)]))
    if level == 0:
        R = (k * k + (bulge * k) ** 2) / (2 * bulge * k); top = math.asin(min(1, k * .99 / R)); prof = [(R * math.sin(top * i / 6), R * math.cos(top * i / 6) - R + bulge * k - k * .10) for i in range(7)]; verts = [(x * math.cos(2 * math.pi * j / n), x * math.sin(2 * math.pi * j / n), z) for x, z in prof[1:] for j in range(n)] + [(0, 0, prof[0][1])]; f = [(i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n) for i in range(len(prof) - 2) for j in range(n)] + [(len(verts) - 1, j, (j + 1) % n) for j in range(n)]
        out.append(Solid(verts, f, GLASS, "Hide"))
    if hologram and level <= 1: out.append(hologram_disc(k, bulge if level == 0 else .02, hologram.strip("-"), 48 if level == 0 else 24, upside=hologram[0] == "-"))
    return out


def hologram_disc(k, bulge, km, n, size=.70, upside=False):
    """A round sheet of light that follows the dome of the glass from the inside. size: its radius in radii of the glass."""
    R = (k * k + (bulge * k) ** 2) / (2 * bulge * k); cell = HOLOGRAMS.index(km); rings = 5; verts = [(0, 0, bulge * k - k * .115)]
    for i in range(1, rings + 1):
        x = size * k * i / rings; verts += [(x * math.cos(2 * math.pi * j / n), x * math.sin(2 * math.pi * j / n), math.sqrt(R * R - x * x) - R + bulge * k - k * .115) for j in range(n)]
    at = lambda i, j: 1 + (i - 1) * n + j % n; faces = [(0, at(1, j), at(1, j + 1)) for j in range(n)] + [(at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)) for i in range(1, rings) for j in range(n)]
    way = -1 if upside else 1; flat = lambda v: ((cell + .5 + .5 * way * v[0] / (size * k)) / len(HOLOGRAMS), .5 + .5 * way * v[1] / (size * k)); return Solid(verts, faces, HOLO, "Hide", [tuple(flat(verts[v]) for v in f) for f in faces])
HOLOGRAMS = ("500", "2000", "3000")


# ---------------------------------------------------------------- labels, screws, vents and dirt from our sheet
def _uv(name, u0=0.0, u1=1.0):
    x, y, w, h = _S["places"]["status" if name.startswith("display") else name]; Z = _S["size"]; return (x + w * u0) / Z, 1 - (y + h) / Z, (x + w * u1) / Z, 1 - y / Z


def decal(name, wide, high=None, a=0.0, b=0.0, n=0.0, angle=0.0, u0=0.0, u1=1.0):
    """A thing from the sheet (preview.png and sheet.json in obj/DriveParts) lying flat at n. high None: its own proportion. Lift it 1 to 2 mm off the surface."""
    name = "status" if name.startswith("display") else name; _, _, w, h = _S["places"][name]; high = high or wide * h / (w * (u1 - u0)); x0, y0, x1, y1 = _uv(name, u0, u1)
    return [Solid([(-wide / 2, -high / 2, 0), (wide / 2, -high / 2, 0), (wide / 2, high / 2, 0), (-wide / 2, high / 2, 0)], [(0, 1, 2, 3)], STATUS if name in ("status", "panel") else SHEET, "Hide", [((x0, y0), (x1, y0), (x1, y1), (x0, y1))]).moved(turn("z", angle), (a, b, n))]


def decal_round(name, r, degrees, z, wide, high=None, along="z", facing=1):
    """A thing from the sheet wrapped on a barrel of radius r at an angle; along 'z': its reading direction runs with the barrel, 'round': round it. facing -1 turns it by 180 degrees."""
    _, _, w, h = _S["places"][name]; high = high or wide * h / w; x0, y0, x1, y1 = _uv(name); span = high if along == "z" else wide; k = max(1, math.ceil(math.degrees(span / r) / 7)); verts, faces, uv = [], [], []
    for i in range(k + 1):
        t = (i / k - .5); g = math.radians(degrees) + t * span / r
        for e in (-.5, .5): verts.append((r * math.cos(g), r * math.sin(g), z + e * (wide if along == "z" else high)))
    for i in range(k):
        q = (2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1); faces.append(q); c = []
        for v in q:
            t, e = (v // 2) / k, v % 2; p = (e, 1 - t) if along == "z" else (t, e)
            if facing < 0: p = (1 - p[0], 1 - p[1])
            c.append((x0 + (x1 - x0) * p[0], y0 + (y1 - y0) * p[1]))
        uv.append(tuple(c))
    return [Solid(verts, faces, SHEET, "Hide", uv)]


def screws(points, n, size=0.022, level=0): return [s for i, (a, b) in enumerate(points) for s in decal("screw", size, size, a, b, n + .001, 37 * i)] if level < 2 else []


_PORTS = json.load(open(os.path.join(PARTS, "ports.json")))
FLUSH = .0005   # so far inside its cells a port's face ends, as the game's own tubes do: the two meet without a slit
def port(size, n, material, level=0, foot=None):
    """THE GAME'S OWN conveyor port (operator's wish): 1.5 m or 0.5 m, cut from its conveyor models by cut_ports.py, face at n (half the drive less FLUSH); needs a hole of size + 1 to 3 cm, 11 cm deep.
    material: the collar's paint. foot: down to where the collar goes on where what is round it lies lower than its own 5 cm (large ports only): nobody shall look in behind it.
    The yellow ring, the dark cover and its handles stay as they are in the game, so that players know a port when they see one."""
    p = _PORTS["large" if size > 1 else "small"]; h = size / 2; k = size / 1.5; lift = lambda v: np.asarray(v, float) + (0, 0, n)
    cut = lambda r, by=.28: soft(rect(-r, r, -r, r), r * by, 1)
    if level >= 2:   # from afar: collar, in it the yellow ring and the dark cover
        low = n - .12 if foot is None else foot
        return [plate(cut(h), low, n, material, 0)] if level > 2 else [plate(cut(h), low, n, material, 0, [cut(h * .865)]), plate(cut(h * .87), n - .03, n - .004, YELLOW, 0), plate(cut(h * .72), n - .03, n - .002, BLACK, 0)]
    keep = [i for i, m in enumerate(p["mats"]) if level == 0 or m in (ATLAS, YELLOW)]; name = {"PaintedMetalColorable": material}
    out = [Cast(lift(p["verts"]), [tuple(p["faces"][i]) for i in keep], [name.get(p["mats"][i], p["mats"][i]) for i in keep], "", [tuple(map(tuple, p["uv"][i])) if p["mats"][i] in (ATLAS, YELLOW) else None for i in keep])]
    if level == 1: out.append(plate(cut(h), n - .05, n - .0015, material, .01 * k, [soft(rect(-h * .86, h * .86, -h * .86, h * .86), h * .24, 1)], 1))
    if foot is not None: out.append(plate(cut(h * .999, .336), foot, n - .05, material, 0, [cut(h * .80, .336)]))
    return out


def triangles(solids): return sum(len(f) - 2 for s in solids for f in s.faces)


def screen(wide, high, level=0, name="status", bezel=.016, corner=.02, shown=None):
    """A real display, back at n = 0, 3 cm deep: a black frame, the picture sunk 9 mm, a clear pane with its own edge. shown: other pictures for the inside, their faces at n = .017."""
    w, h = wide / 2, high / 2; picture = shown if shown is not None else moved(decal(name, wide, high), None, (0, 0, .017))
    if level > 1: return moved(decal(name, wide, high), None, (0, 0, .012))
    frame = plate(soft(rect(-w - bezel, w + bezel, -h - bezel, h + bezel), corner, 3 if level == 0 else 1), 0, .030, PLASTIC_DARK, .005 if level == 0 else 0, [soft(rect(-w, w, -h, h), corner * .5, 2 if level == 0 else 1)], 2 if level == 0 else 1)
    out = [frame, plate(rect(-w - .004, w + .004, -h - .004, h + .004), .008, .0155, BLACK, 0)] + picture
    return out + ([plate(soft(rect(-w + .001, w - .001, -h + .001, h - .001), corner * .45, 2), .021, .026, GLASS, .0015)] if level == 0 else [])
