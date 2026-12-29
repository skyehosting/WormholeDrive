"""Closed shapes in numbers: what the Needle drive is made of. No Blender in here, so the shapes can be reckoned with anywhere.

Axes and metres are the game's (x right, y up, z back); the middle of the block is 0 0 0."""
import math
import numpy as np


class Solid:
    """A closed shape of one material. kind: '' armour, Frame, Support, Hide (small things that come last when it is built)."""

    def __init__(self, verts, faces, material, kind="", uv=None, section=None, piece=None):
        self.verts = np.asarray(verts, float).reshape(-1, 3)
        self.faces = [tuple(f) for f in faces]
        self.material, self.kind, self.uv, self.section = material, kind, uv, section  # uv: per face, per corner
        self.piece = piece  # the breaking piece it belongs to, when it isn't one of the block's corners

    def moved(self, turn=None, by=(0, 0, 0)):
        verts = self.verts if turn is None else self.verts @ np.asarray(turn, float).T
        return Solid(verts + np.asarray(by, float), self.faces, self.material, self.kind, self.uv, self.section, self.piece)

    def of_piece(self, name):
        self.piece = name; return self

    def middle(self):
        return (self.verts.min(0) + self.verts.max(0)) / 2


# The six sides of the block as places to build on: a and b along the side, n outwards. Turning matrices, columns a b n.
SIDES = {name: np.array(columns, float).T for name, columns in {
    "+x": ((0, 1, 0), (0, 0, 1), (1, 0, 0)), "-x": ((0, 0, 1), (0, 1, 0), (-1, 0, 0)),
    "+y": ((1, 0, 0), (0, 0, -1), (0, 1, 0)), "-y": ((1, 0, 0), (0, 0, 1), (0, -1, 0)),
    "+z": ((1, 0, 0), (0, 1, 0), (0, 0, 1)), "-z": ((1, 0, 0), (0, -1, 0), (0, 0, -1))}.items()}


def turn(axis, degrees):
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return np.array({"x": ((1, 0, 0), (0, c, -s), (0, s, c)), "y": ((c, 0, s), (0, 1, 0), (-s, 0, c)), "z": ((c, -s, 0), (s, c, 0), (0, 0, 1))}[axis], float)


def rectangle(a0, a1, b0, b1, corner=0.0, steps=1):
    """Points of a rectangle, anticlockwise, its corners cut (steps=1) or rounded."""
    if corner <= 0:
        return [(a0, b0), (a1, b0), (a1, b1), (a0, b1)]
    points = []
    for (ca, cb, start) in ((a1 - corner, b0 + corner, -90), (a1 - corner, b1 - corner, 0), (a0 + corner, b1 - corner, 90), (a0 + corner, b0 + corner, 180)):
        for i in range(steps + 1):
            t = math.radians(start + 90 * i / steps)
            points.append((ca + corner * math.cos(t), cb + corner * math.sin(t)))
    return points


def inset(points, by):
    """The same outline, every edge moved inwards."""
    p = np.asarray(points, float); out = []
    for i in range(len(p)):
        before, here, after = p[i - 1], p[i], p[(i + 1) % len(p)]
        e1, e2 = here - before, after - here
        n1, n2 = np.array((-e1[1], e1[0])) / np.linalg.norm(e1), np.array((-e2[1], e2[0])) / np.linalg.norm(e2)
        out.append(here + (n1 + n2) * by / max(0.3, 1 + n1 @ n2))
    return out


def slab(outline, n0, n1, material, bevel=0.0, kind="", bevel_low=None):
    """An outline (anticlockwise in a, b) raised from n0 to n1, its edges bevelled above and below."""
    low = bevel if bevel_low is None else bevel_low
    rings = ([(inset(outline, low), n0)] if low > 0 else []) + [(outline, n0 + low), (outline, n1 - bevel)] + ([(inset(outline, bevel), n1)] if bevel > 0 else [])
    count = len(outline)
    verts = [(a, b, n) for ring, n in rings for a, b in ring]
    faces = [tuple(reversed(range(count))), tuple(range((len(rings) - 1) * count, len(rings) * count))]
    for r in range(len(rings) - 1):
        for i in range(count):
            j = (i + 1) % count
            faces.append((r * count + i, r * count + j, (r + 1) * count + j, (r + 1) * count + i))
    return Solid(verts, faces, material, kind)


def box(a0, a1, b0, b1, n0, n1, material, bevel=0.0, kind=""):
    return slab(rectangle(a0, a1, b0, b1, bevel), n0, n1, material, bevel, kind)


def bar(start, end, width, n0, n1, material, bevel=0.0, kind=""):
    """A straight beam lying on a side, from one point (a, b) to another."""
    s, e = np.asarray(start, float), np.asarray(end, float)
    along = (e - s) / np.linalg.norm(e - s); across = np.array((-along[1], along[0])) * width / 2
    return slab([tuple(p) for p in (s - across, e - across, e + across, s + across)], n0, n1, material, bevel, kind)


def lathe(profile, steps, material, kind="", start=0.0, end=360.0):
    """A closed outline (r, z), anticlockwise, turned round the z axis; the whole way or part of it."""
    whole = end - start >= 359.999
    count, rows = len(profile), steps if whole else steps + 1
    verts, faces = [], []
    for i in range(rows):
        t = math.radians(start + (end - start) * i / steps)
        verts += [(r * math.cos(t), r * math.sin(t), z) for r, z in profile]
    for i in range(steps):
        j = (i + 1) % rows
        for k in range(count):
            m = (k + 1) % count
            quad = (i * count + k, j * count + k, j * count + m, i * count + m)
            on_axis = [profile[k][0] < 1e-6, profile[m][0] < 1e-6]
            if all(on_axis):
                continue
            faces.append(quad if not any(on_axis) else (quad[0], quad[2], quad[3]) if on_axis[0] else quad[:3])
    if not whole:
        faces += [tuple(range(count)), tuple(reversed(range((rows - 1) * count, rows * count)))]
    return Solid(verts, faces, material, kind)


def tube(path, radius, steps, material, kind="", ends=True):
    """A pipe along points."""
    p = np.asarray(path, float); rings, side = [], None
    for i in range(len(p)):
        along = p[min(i + 1, len(p) - 1)] - p[max(i - 1, 0)]; along /= np.linalg.norm(along)
        if side is None:
            side = np.cross(along, (0, 0, 1) if abs(along[2]) < 0.9 else (1, 0, 0))
        side = side - along * (side @ along); side /= np.linalg.norm(side); up = np.cross(along, side)
        rings.append([p[i] + radius * (math.cos(2 * math.pi * k / steps) * side + math.sin(2 * math.pi * k / steps) * up) for k in range(steps)])
    faces = [(r * steps + k, r * steps + (k + 1) % steps, (r + 1) * steps + (k + 1) % steps, (r + 1) * steps + k) for r in range(len(p) - 1) for k in range(steps)]
    if ends:
        faces += [tuple(reversed(range(steps))), tuple(range((len(p) - 1) * steps, len(p) * steps))]
    return Solid([v for ring in rings for v in ring], faces, material, kind)


def picture(width, height, material, at_uv=(0, 0, 1, 1), kind="Hide", section=None):
    """A flat picture in the a, b plane, facing n: a screen or a sticker. at_uv: the part of the picture file it shows."""
    w, h = width / 2, height / 2; u0, v0, u1, v1 = at_uv
    return Solid([(-w, -h, 0), (w, -h, 0), (w, h, 0), (-w, h, 0)], [(0, 1, 2, 3)], material, kind, [((u0, v0), (u1, v0), (u1, v1), (u0, v1))], section)


def volume(solid):
    total = 0.0
    for f in solid.faces:
        for i in range(1, len(f) - 1):
            total += np.dot(solid.verts[f[0]], np.cross(solid.verts[f[i]], solid.verts[f[i + 1]])) / 6
    return total
