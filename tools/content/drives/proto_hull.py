"""A faceted hull of any convex section, as a place to build on: things are drawn flat as (a, s, n) and folded round it. (The Military Prototech has one of its own, proto_skin.py.)"""
import copy
import math
import numpy as np
from kit import Cast
from proto_skin import cut, pictured


class Hull:
    """corners: (x, y) of its section, from the upper end of the side at -x over the top round to the lower end of that side; s = 0 lies on -x at y = 0 and runs upwards.
    line: (z, kx, ky) from front to tail, how wide and high the section is there. a = z on the straight part and is counted on along the slopes. Every fold is a narrow chamfer."""

    def __init__(self, corners, line, fold=.011, near=.30, tile=.8, straight=0.0):
        """near: how far from a fold things stand straight up again; tile: pictures per metre; straight: a z on the straight part."""
        c = np.array(corners, float); k = len(c); long = np.linalg.norm(np.roll(c, -1, 0) - c, axis=1); self.fold, self.tile = fold, tile; self.round = float(long.sum())
        self.at = long[-1] * (1 + c[-1, 1] / (c[0, 1] - c[-1, 1])) + np.concatenate(([0], np.cumsum(long[:-1])))      # s of every corner
        line = np.array(line, float); half = np.abs(c).max(0); step = np.hypot(np.diff(line[:, 0]), np.max(np.abs(np.diff(line[:, 1:], axis=0)) * half, axis=1)); a = np.concatenate(([0], np.cumsum(step)))
        i = int(np.searchsorted(line[:, 0], straight, "right")) - 1; self.a = a - a[i] + line[i, 0]; self.folds = [q for m in self.a[1:-1] for q in (m - fold, m + fold)]; self.bends = [q for m in self.at for q in (m - fold, m + fold)]
        corner = np.stack([np.column_stack((c * scale, np.full(k, z))) for z, *scale in line]); self._knots(corner, self._outwards(corner), long, near)

    @staticmethod
    def _outwards(corner):
        """The way out of facet j (it ends at corner j) on stretch i."""
        out = np.zeros((len(corner) - 1, corner.shape[1], 3))
        for i in range(out.shape[0]):
            for j in range(out.shape[1]):
                near, far = corner[i], corner[i + 1]; n = np.cross(far[j - 1] + far[j] - near[j - 1] - near[j], near[j] + far[j] - near[j - 1] - far[j - 1]); out[i, j] = n / np.linalg.norm(n)
        return out

    def _knots(self, corner, out, long, near):
        """A net of places on the hull, and at each how far one goes for a metre upwards: along the mitre at a fold, straight up a little away from it."""
        fold = self.fold; last, k = len(corner) - 1, corner.shape[1]; ka = [(self.a[0], 0, 0.0, (0,))]        # along a: (a, between which stations, how far, the stretches whose sides meet there); along s the same with facets
        for i in range(1, last):
            b, f = self.a[i] - self.a[i - 1], self.a[i + 1] - self.a[i]
            ka += [(self.a[i] - q, i - 1, 1 - q / b, w) for q, w in ((min(near, b * .45), (i - 1,)), (fold, (i - 1, i)))] + [(self.a[i] + q, i, q / f, w) for q, w in ((fold, (i - 1, i)), (min(near, f * .45), (i,)))]
        ka.append((self.a[-1], last - 1, 1.0, (last - 1,))); ks = []
        for j in range(k):
            b, f, after = long[j - 1], long[j], (j + 1) % k
            ks += [(self.at[j] - q, j, 1 - q / b, w) for q, w in ((min(near, b * .45), (j,)), (fold, (j, after)))] + [(self.at[j] + q, after, q / f, w) for q, w in ((fold, (j, after)), (min(near, f * .45), (after,)))]
        ks.append((ks[0][0] + self.round, *ks[0][1:])); self._ka, self._ks = np.array([q[0] for q in ka]), np.array([q[0] for q in ks]); self._ground, self._up = np.zeros((2, len(ka), len(ks), 3))
        for x, (_, i, t, stretches) in enumerate(ka):
            for y, (_, j, q, facets) in enumerate(ks):
                p = corner[i] * (1 - t) + corner[i + 1] * t; self._ground[x, y] = p[j - 1] * (1 - q) + p[j] * q; planes = np.array([out[u, v] for u in stretches for v in facets]); self._up[x, y] = np.linalg.pinv(planes, rcond=.05) @ np.ones(len(planes))

    def sharp(self):
        """The same hull with one edge at a fold instead of a chamfer: for very far."""
        h = copy.copy(self); h.folds, h.bends = list(self.a[1:-1]), list(self.at); return h

    def place(self, points):
        p = np.asarray(points, float).reshape(-1, 3); s = (p[:, 1] - self._ks[0]) % self.round + self._ks[0]; i, j = (np.clip(np.searchsorted(knots, at, "right") - 1, 0, len(knots) - 2) for knots, at in ((self._ka, p[:, 0]), (self._ks, s)))
        t, q = ((p[:, 0] - self._ka[i]) / (self._ka[i + 1] - self._ka[i]))[:, None], ((s - self._ks[j]) / (self._ks[j + 1] - self._ks[j]))[:, None]
        between = lambda net: (net[i, j] * (1 - t) + net[i + 1, j] * t) * (1 - q) + (net[i, j + 1] * (1 - t) + net[i + 1, j + 1] * t) * q
        return between(self._ground) + between(self._up) * p[:, 2:3]

    def out(self, a, s): o = self.place([(a, s, 1), (a, s, 0)]); o = o[0] - o[1]; return o / np.linalg.norm(o)
    def along(self, a, s): d = self.place([(a + .002, s, 0), (a - .002, s, 0)]); d = d[0] - d[1]; return d / np.linalg.norm(d)
    def across(self, a, s): return np.cross(self.out(a, s), self.along(a, s))

    def wrap(self, solids):
        out = []
        for s in solids:
            lo, hi = s.verts.min(0), s.verts.max(0)
            if not s.uv: s = pictured(s, self.tile)
            for at in self.folds:
                if lo[0] < at < hi[0]: s = cut(s, 0, at)
            for times in range(math.floor((lo[1] - self._ks[0]) / self.round), math.floor((hi[1] - self._ks[0]) / self.round) + 1):
                for at in self.bends:
                    if lo[1] < at + times * self.round < hi[1]: s = cut(s, 1, at + times * self.round)
            out.append(Cast(self.place(s.verts), s.faces, getattr(s, "mats", None) or [s.material] * len(s.faces), s.kind, s.uv)); out[-1].material = s.material
        return out
