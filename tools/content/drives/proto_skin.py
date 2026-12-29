"""The faceted hull of a Prototech drive, as a place to build on.

Everything on a Prototech hull is drawn flat as (a, s, n): a along the drive (a = z on the straight part, then on over the shoulder), s round it
(1.2 m = one of twelve facets; 0 = the middle of -x, 3.6 = the top, -3.6 = the bottom), n outwards; Skin folds it round the hull."""
import math
import numpy as np
from kit import Cast

SIZE = (5.0, 5.0, 10.0)
FACET, HULL = 1.2, 1.98                  # width of a facet in s; radius of the hull's flats


def cut(s, axis, at):
    """The same shape with a row of corners more where its coordinate = at, so that it can be folded there."""
    x = s.verts[:, axis] - at
    if x.min() > -1e-7 or x.max() < 1e-7: return s
    v = [tuple(p) for p in s.verts]; made = {}; faces, mats, uvs = [], [], []; old = getattr(s, "mats", None) or [s.material] * len(s.faces); x = [0.0 if abs(d) < 1e-7 else float(d) for d in x]
    def cross(i, j):
        key = (min(i, j), max(i, j))
        if key not in made: t = x[i] / (x[i] - x[j]); made[key] = len(v); v.append(tuple(at if k == axis else p + (q - p) * t for k, (p, q) in enumerate(zip(v[i], v[j]))))
        return made[key]
    for n, f in enumerate(s.faces):
        uv = s.uv[n] if s.uv else None
        if all(x[i] >= 0 for i in f) or all(x[i] <= 0 for i in f): faces.append(f); mats.append(old[n]); uvs.append(uv); continue
        parts = ([], [])
        for k in range(len(f)):
            i, j = f[k], f[(k + 1) % len(f)]; p, q = (uv[k], uv[(k + 1) % len(f)]) if uv else ((0, 0), (0, 0))
            if x[i] <= 0: parts[0].append((i, p))
            if x[i] >= 0: parts[1].append((i, p))
            if x[i] * x[j] < 0: t = x[i] / (x[i] - x[j]); m = (cross(i, j), tuple(p[c] + (q[c] - p[c]) * t for c in (0, 1))); parts[0].append(m); parts[1].append(m)
        for part in parts:
            if len(part) > 2: faces.append(tuple(i for i, _ in part)); mats.append(old[n]); uvs.append(tuple(c for _, c in part) if uv else None)
    return Cast(v, faces, mats, s.kind, uvs if s.uv else None)


def pictured(s, tile):
    """With its picture laid on flat, from the side a face looks to most. tile: pictures per metre."""
    uv = []
    for f in s.faces:
        p = s.verts[list(f)]; n = np.abs(np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0)); axis = 2 if n[2] >= .5 * n.max() else int(np.argmax(n)); i, j = ((1, 2), (0, 2), (0, 1))[axis]; uv.append(tuple((q[i] * tile, q[j] * tile) for q in p))
    return Cast(s.verts, s.faces, getattr(s, "mats", None) or [s.material] * len(s.faces), s.kind, uv)


class Skin:
    """The faceted hull as a place to build on; its radius follows a line from end to end. Every fold is a narrow chamfer."""
    TILE = .8                            # pictures per metre on whatever is folded

    def __init__(self, line, fold=.011, facet=FACET):
        """line: (a, r, z) from front to tail; facet: how wide one is in s (1.2: twelve of them, .6: twenty-four)."""
        self.facet = facet
        p = np.array(line, float); e = p[1:, 1:] - p[:-1, 1:]; long = np.linalg.norm(e, axis=1); e /= long[:, None]; normals = np.stack((e[:, 1], -e[:, 0]), 1); rows, self.folds, self.fold = [(*p[0], *normals[0])], [], fold
        for i in range(1, len(p) - 1):      # at a fold things stand along the mitre; a little away from it straight up again
            before, after = normals[i - 1], normals[i]; mitre = (before + after) / (1 + before @ after); self.folds += [p[i, 0] - fold, p[i, 0] + fold]; on = lambda w, d: p[i] + d * np.array((1, *e[i - 1 + w])); near = min(.30, long[i - 1] * .45), min(.30, long[i] * .45)
            rows += [(*on(0, -near[0]), *before), (*on(0, -fold), *mitre), (*on(1, fold), *mitre), (*on(1, near[1]), *after)]
        rows.append((*p[-1], *normals[-1])); rows = np.array(rows); self.a, self.r, self.z, self.off = rows[:, 0], rows[:, 1], rows[:, 2], rows[:, 3:]

    def _section(self, s):
        """Where s lies on a twelve-sided figure whose flats are 1 from the middle."""
        half, f = self.facet / 2, self.fold; i = np.floor((s + half) / self.facet); t = s - i * self.facet; edge = half - f; far = np.abs(t) > edge; step = self.facet / FACET * math.pi / 6; reach = math.tan(step / 2); mid = i * step
        def at(angle, u): return np.stack((-np.cos(angle) + u * np.sin(angle), np.sin(angle) + u * np.cos(angle)), -1)
        flat = at(mid, t / half * reach); way = np.sign(t); mine, other = at(mid, way * edge / half * reach), at(mid + way * step, -way * edge / half * reach); k = ((np.abs(t) - edge) / (2 * f))[:, None]
        return np.where(far[:, None], mine + (other - mine) * k, flat)

    def place(self, points):
        p = np.asarray(points, float).reshape(-1, 3); r, z, dr, dz = (np.interp(p[:, 0], self.a, q) for q in (self.r, self.z, self.off[:, 0], self.off[:, 1])); d = self._section(p[:, 1]); return np.column_stack(((r + p[:, 2] * dr)[:, None] * d, z + p[:, 2] * dz))

    def wrap(self, solids):
        out = []
        for s in solids:
            lo, hi = s.verts.min(0), s.verts.max(0)
            if not s.uv: s = pictured(s, self.TILE)
            for at in sorted({round(q, 6) for q in self.folds}):
                if lo[0] < at < hi[0]: s = cut(s, 0, at)
            for i in range(math.floor(lo[1] / self.facet) - 1, math.ceil(hi[1] / self.facet) + 1):
                for at in sorted({round((i + .5) * self.facet + w * self.fold, 6) for w in (-1, 1)}):
                    if lo[1] < at < hi[1]: s = cut(s, 1, at)
            out.append(Cast(self.place(s.verts), s.faces, getattr(s, "mats", None) or [s.material] * len(s.faces), s.kind, s.uv)); out[-1].material = s.material
        return out


def line_of(front, back):
    """Corners (r, z) of both ends, outermost last, with a counted on along the slope."""
    out = []
    for corners, way in ((front, -1), (back, 1)):
        a, part = corners[0][1], []
        for i, (r, z) in enumerate(corners): a += way * math.dist(corners[i - 1], (r, z)) if i else 0; part.append((a, r, z))
        out = part[::-1] if way < 0 else out + part
    return out
_LINE = line_of([(HULL, -4.10), (1.42, -4.72)], [(HULL, 3.78), (1.74, 4.34), (1.36, 4.74)])
STRAIGHT = Skin([(-5, HULL, -5), (5, HULL, 5)])      # as if the hull went on straight: for what stands upright near an end
BODY, PLAIN, ROUND = Skin(_LINE), Skin(_LINE, fold=1e-7), Skin(_LINE, facet=.6)      # PLAIN: sharp folds, for far away; ROUND: for the shells at the ends, which follow the round more closely   # the front falls in at 42 degrees, the tail in two steps
