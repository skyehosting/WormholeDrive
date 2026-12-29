"""Outlines and flat parts of a Prototech drive: armour plates, blocks, lamps, signs, drawn as (a, s, n) (proto_skin.py)."""
import json
import math
import os
import numpy as np
from kit import MARKS, PARTS, Cast, Solid, _triangles, area, moved, plate, soft, turn

PLATE, RIM, FRAME, SKIN, LIGHT = "VesperProtoPlate", "VesperProtoRim", "VesperProtoFrame", "VesperProtoMachine", "VesperProtoLight"
# n of the axes of the hinges; of the inner and outer face of a plate
PIN, UNDER, OUTER = .125, .225, .31
with open(os.path.join(PARTS, "proto_marks.json"), encoding="utf-8") as f:
    SHEET_OF_MARKS = json.load(f)


# A drive's signs: its range as it stands on its armour.
RANGE = "3000"


# ---------------------------------------------------------------- outlines. A third number 1 at a point: the edge that begins there is a seam to a neighbour
def shifted(points, by):
    """Every edge moved into the material: by = one distance, or one per edge (edge i runs from point i to the next)."""
    p = np.asarray([q[:2] for q in points], float); k = len(p); by = np.broadcast_to(np.asarray(by, float), (k,)); e = np.roll(p, -1, 0) - p; e /= np.linalg.norm(e, axis=1, keepdims=True); n = np.stack((-e[:, 1], e[:, 0]), 1); out = []
    for i in range(k):
        m = np.array((n[i - 1], n[i])); d = np.array((by[i - 1], by[i])); det = np.linalg.det(m)
        out.append(tuple(p[i] + (np.linalg.solve(m, d) if abs(det) > .05 else (n[i - 1] * d[0] + n[i] * d[1]) / 2)))
    return out


def split(points, p, q):
    """An outline cut in two by the line p to q: (what lies left of it, what lies right)."""
    p, q = np.array(p, float), np.array(q, float); pts = [(*c[:2], c[2] if len(c) > 2 else 0) for c in points]; side_of = lambda c: float((q[0] - p[0]) * (c[1] - p[1]) - (q[1] - p[1]) * (c[0] - p[0])); out = []
    for way in (1, -1):
        part = []
        for i, c in enumerate(pts):
            d = pts[(i + 1) % len(pts)]; x, y = way * side_of(c), way * side_of(d)
            if x >= 0: part.append(c)
            if x * y < 0: t = x / (x - y); m = (c[0] + (d[0] - c[0]) * t, c[1] + (d[1] - c[1]) * t); part.append((*m, 1 if x > 0 else c[2]))
        out.append(part)
    return out


def low(points):
    """The same outline below the middle line."""
    p = [(*q[:2], q[2] if len(q) > 2 else 0) for q in points]; k = len(p); return [(p[i][0], -p[i][1], p[i - 1][2]) for i in reversed(range(k))]
def at_s(points, by): return [(q[0], q[1] + by, *q[2:]) for q in points]
def box_of(points): p = np.array([q[:2] for q in points]); return (*p.min(0), *p.max(0))


def around(points):
    """The convex outline of points, anticlockwise."""
    p = sorted(map(tuple, np.asarray(points).tolist())); out = []
    for way in (p, p[::-1]):
        part = []
        for q in way:
            while len(part) > 1 and (part[-1][0] - part[-2][0]) * (q[1] - part[-2][1]) - (part[-1][1] - part[-2][1]) * (q[0] - part[-2][0]) <= 1e-9: part.pop()
            part.append(q)
        out += part[:-1]
    return out


def ribbon(path, wide):
    """The two long edges of a band along a line, with mitred corners."""
    p = np.asarray(path, float); e = p[1:] - p[:-1]; e /= np.linalg.norm(e, axis=1, keepdims=True); n = np.stack((-e[:, 1], e[:, 0]), 1); left, right = [], []
    for i, q in enumerate(p): u, v = n[max(i - 1, 0)], n[min(i, len(n) - 1)]; m = (u + v) / (1 + u @ v) * wide / 2; left.append(tuple(q + m)); right.append(tuple(q - m))
    return left, right
def band(path, wide, longer=0.0):
    p = [np.array(q, float) for q in path]; u, v = p[0] - p[1], p[-1] - p[-2]; p[0] = p[0] + u / np.linalg.norm(u) * longer; p[-1] = p[-1] + v / np.linalg.norm(v) * longer; left, right = ribbon(p, wide); return right + left[::-1]


# ---------------------------------------------------------------- flat parts
def scale(points, n0=UNDER, n1=OUTER, chamfer=.036, material=PLATE, level=0, holes=(), rim=RIM, corner=.012, fine=.0045, broad=1.0):
    """An armour plate: a wall, a crisp chamfer and a calm face, the edges between them broken by a fine bright line. Seams get only the fine line and 5 mm of air. It has no back: something always lies there. broad: width of the chamfer in heights."""
    seam = np.array([len(q) > 2 and q[2] == 1 for q in points]); points = shifted(points, np.where(seam, .005, 0)); loops = [points] + [[q[:2] for q in (h if area(h) < 0 else h[::-1])] for h in holes]; c, f, w = chamfer, fine * .7, chamfer * broad
    if level == 0 and rim != material: rows = [(0, 0, n0, material), (0, 0, n1 - c - fine, material), (0, f, n1 - c + f, rim), (1, -f, n1 - f, material), (1, fine, n1, rim)]
    elif level < 2: rows = [(0, 0, n0, material), (0, 0, n1 - c, material), (1, 0, n1, material)]     # dark parts do without the bright line
    else: rows = [(0, 0, n0, material), (0, 0, n1, material)]
    share_of = np.where(seam, .14 / broad, 1.0); verts, faces, mats, start = [], [], [], []
    for share, more, n, _ in rows:
        start.append([])
        for i, loop in enumerate(loops):
            by = np.maximum(share * w * (share_of if i == 0 else .30 / broad) + more, 0); ring = shifted(loop, by) if np.any(by) else loop; ring = soft(ring, corner, 1) if level == 0 else ring; start[-1].append((len(verts), len(ring))); verts += [(a, b, n) for a, b in ring]
    for l in range(len(rows) - 1):
        for (s, k), (t, _) in zip(start[l], start[l + 1]):
            for i in range(k): j = (i + 1) % k; faces.append((s + i, s + j, t + j, t + i)); mats.append(rows[l + 1][3])
    tri = _triangles([[(s + i, verts[s + i][:2]) for i in range(k)] for s, k in start[-1]]); faces += tri; mats += [material] * len(tri)
    return Cast(verts, faces, mats)


def chunk(a0, a1, s0, s1, n0, n1, material=FRAME, c=.012, corner=None):
    """A small block without a foot: four walls, a chamfer, a lid (18 triangles)."""
    c = min(c, (a1 - a0) * .4, (s1 - s0) * .4, (n1 - n0) * .8); rows = [(0, n0), (0, n1 - c), (c, n1)] if c > 0 else [(0, n0), (0, n1)]; v = [(a, s, n) for d, n in rows for a, s in ((a0 + d, s0 + d), (a1 - d, s0 + d), (a1 - d, s1 - d), (a0 + d, s1 - d))]; k = len(rows) - 1
    return Solid(v, [(r * 4 + i, r * 4 + (i + 1) % 4, r * 4 + 4 + (i + 1) % 4, r * 4 + 4 + i) for r in range(k) for i in range(4)] + [tuple(range(k * 4, k * 4 + 4))], material, "Hide")


def bolt(a, s, n, r=.018, material=FRAME, level=0): return [] if level else [Solid([(a + r * k * math.cos(i * math.pi / 3), s + r * k * math.sin(i * math.pi / 3), n + h) for k, h in ((1, 0), (.86, r * .7)) for i in range(6)], [(i, (i + 1) % 6, 6 + (i + 1) % 6, 6 + i) for i in range(6)] + [tuple(range(6, 12))], material, "Hide")]


def strip(profile, material, steps, start=0.0, end=360.0):
    """An open line (r, z) turned round z: only the faces that can be seen. Its material lies to the right of the line, going along it with r to the right and z up."""
    whole = end - start > 359.9; n = steps if whole else max(2, round(steps * (end - start) / 360)); k = len(profile); rows = n if whole else n + 1; v = [(r * math.cos(t), r * math.sin(t), z) for i in range(rows) for t in [math.radians(start + (end - start) * i / n)] for r, z in profile]
    return Solid(v, [(i * k + j, (i + 1) % rows * k + j, (i + 1) % rows * k + j + 1, i * k + j + 1) for i in range(n) for j in range(k - 1)], material, "Hide")


def lit(path, wide, n):
    """A band of light: brightest along its middle."""
    left, right = ribbon(path, wide); k = len(path); return Solid([(*q, n) for q in right + left], [(i, i + 1, k + i + 1, k + i) for i in range(k - 1)], LIGHT, "Hide", [((.2, 0), (.8, 0), (.8, 1), (.2, 1))] * (k - 1))


def lamp(path, wide, high, level=0, frame=.035, foot=0.0, sunk=.022):
    """A bar of light sunk in a dark frame of its own. foot, high: from where to where the frame stands."""
    if level > 1: return [lit(path, wide, high)]
    return [plate(band(path, wide + 2 * frame, frame), foot, high, FRAME, min(.012, frame * .35) if level == 0 else 0, [band(path, wide)]), lit(path, wide + .004, high - sunk)]


def mark(name, high, a, s, n, angle=0.0, material=MARKS):
    """A sign from the sheet of marks, its reading direction along a."""
    x, y, w, h = SHEET_OF_MARKS["places"][name]; W, H = SHEET_OF_MARKS["size"]; u, v = high * w / h / 2, high / 2; uv = ((x / W, 1 - (y + h) / H), ((x + w) / W, 1 - (y + h) / H), ((x + w) / W, 1 - y / H), (x / W, 1 - y / H))
    return [Solid([(-u, -v, 0), (u, -v, 0), (u, v, 0), (-u, v, 0)], [(0, 1, 2, 3)], material, "Hide", [uv]).moved(turn("z", angle), (a, s, n))]


def plaque(a, s, n, *signs, angle=0.0, room=.45, thick=.005):
    """Signs on a small dark plate of their own, which no paint reaches: they can be read on any colour. signs: (name, height, along, across) from the plaque's middle."""
    box = []
    for name, high, u, v in signs:
        _, _, w, h = SHEET_OF_MARKS["places"][name]; half = high * w / h / 2; r = high * room; box += [(u - half - r, v - high / 2 - r * .8), (u + half + r, v + high / 2 + r * .8)]
    a0, s0, a1, s1 = box_of(box); c = min(a1 - a0, s1 - s0) * .26; b = min(.4 * thick, .003); k = lambda q: c + q * .4
    eight = lambda q: [(a0 + k(q), s0 + q), (a1 - k(q), s0 + q), (a1 - q, s0 + k(q)), (a1 - q, s1 - k(q)), (a1 - k(q), s1 - q), (a0 + k(q), s1 - q), (a0 + q, s1 - k(q)), (a0 + q, s0 + k(q))]
    foot = Solid([(*p, h) for q, h in ((0, -.001), (0, thick - b), (b, thick)) for p in eight(q)], [(r * 8 + i, r * 8 + (i + 1) % 8, r * 8 + 8 + (i + 1) % 8, r * 8 + 8 + i) for r in range(2) for i in range(8)] + [tuple(range(16, 24))], FRAME, "Hide")
    out = moved([foot] + [q for name, high, u, v in signs for q in mark(name, high, u, v, thick + .0007)], turn("z", angle), (a, s, n))
    for q in out:
        q.stays = True          # a step further away too
    return out


def rolled(solids, degrees):
    """Flat parts (a along z, s round it, n = radius) put on a barrel round z."""
    c, n = math.cos(math.radians(degrees)), math.sin(math.radians(degrees)); return moved(solids, np.array(((0, n, c), (0, -c, n), (1.0, 0, 0))))


BACK = turn("y", 180)
def half_turn(solids): return moved(solids, BACK)                            # the other long side
def leaning(solids, a0, slope):
    """Tail edges stand higher than front edges, as with scales."""
    for s in solids: s.verts[:, 2] += (s.verts[:, 0] - a0) * slope
    return solids
