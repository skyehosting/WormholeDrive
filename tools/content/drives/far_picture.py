"""A drive from far away: a box that carries a picture of it on each side, seen straight on. Twelve triangles, one surface."""
import numpy as np
from kit import FLUSH
from solids import SIDES, Solid

CELL, ACROSS = 128, 3                       # pixels of one side's picture; pictures beside one another
SEEN = {"Copper": (.60, .30, .18), "Rubber": (.05, .05, .05), "MetalDull": (.07, .07, .074), "BrushedMetal": (.14, .145, .15), "Chrome": (.21, .21, .216),
        "ConveyorsAtlas": (.03, .03, .03), "PaintedMetalYellow": (.62, .31, .012)}
CLEAR = {"ClearGlass", "VesperHologram"}
SIZE = (512, 256)


class FarPicture:
    def __init__(self, name, size, solids):
        self.material, self._size, self._solids = f"Vesper{name}Far", np.array(size, float), solids   # solids: gives them when they are needed

    def _corners(self, side):
        """Middle of a side, how far it reaches along a and b."""
        turn = SIDES[side]; half = np.abs(self._size @ turn) / 2; return turn, half

    def box(self):
        """Up to the edges of the block, as its ports are: what is joined to it from far away shows no slit either."""
        verts, faces, uv = [], [], []
        for i, side in enumerate(SIDES):
            turn, (a, b, n) = self._corners(side); left, low = i % ACROSS * CELL / SIZE[0], i // ACROSS * CELL / SIZE[1]; wide, high = CELL / SIZE[0], CELL / SIZE[1]
            for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                verts.append(turn @ np.array((x * (a - FLUSH), y * (b - FLUSH), n - FLUSH)))
            faces.append(tuple(range(4 * i, 4 * i + 4))); uv.append(tuple((left + wide * (.5 + .5 * x), 1 - (low + high * (.5 - .5 * y))) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))))
        return [Solid(verts, faces, self.material, "", uv)]

    def picture(self, colours):
        """All six sides: colour, as light is reckoned with, and how far it takes a ship's colour. colours: material -> both; what isn't named there or in SEEN is dark."""
        out = np.zeros((SIZE[1], SIZE[0], 4)); solids = self._solids(); known = {**{m: (*c, 0) for m, c in SEEN.items()}, **colours}
        for i, side in enumerate(SIDES):
            turn, half = self._corners(side); y, x = i // ACROSS * CELL, i % ACROSS * CELL; out[y:y + CELL, x:x + CELL] = self._side(solids, turn, half, known)
        return out[..., :3], out[..., 3]

    @staticmethod
    def _side(solids, turn, half, known):
        """Draws every triangle that looks this way, the nearest on top."""
        image, near = np.full((CELL, CELL, 4), (.02, .02, .02, 0)), np.full((CELL, CELL), -np.inf)
        for s in solids:
            v = s.verts @ turn; at = np.stack(((v[:, 0] / half[0] * .5 + .5) * CELL, (.5 - v[:, 1] / half[1] * .5) * CELL), 1); mats = getattr(s, "mats", None) or [s.material] * len(s.faces)
            for f, m in zip(s.faces, mats):
                if m in CLEAR:
                    continue
                n = np.cross(v[f[1]] - v[f[0]], v[f[2]] - v[f[0]]); size = np.linalg.norm(n)
                if size < 1e-12 or n[2] <= 0:
                    continue
                colour = np.array(known.get(m, (.02, .02, .02, 0))) * ([.55 + .45 * n[2] / size] * 3 + [1])
                for k in range(1, len(f) - 1):
                    FarPicture._fill(image, near, at[[f[0], f[k], f[k + 1]]], v[[f[0], f[k], f[k + 1]], 2], colour)
        return image

    @staticmethod
    def _fill(image, near, p, depth, colour):
        low, high = np.floor(p.min(0)).astype(int).clip(0, CELL - 1), np.ceil(p.max(0)).astype(int).clip(0, CELL - 1); d = p[1] - p[0], p[2] - p[0]; area = d[0][0] * d[1][1] - d[0][1] * d[1][0]
        if abs(area) < 1e-9:
            return
        y, x = np.mgrid[low[1]:high[1] + 1, low[0]:high[0] + 1]; x, y = x + .5 - p[0][0], y + .5 - p[0][1]; s = (x * d[1][1] - y * d[1][0]) / area; t = (y * d[0][0] - x * d[0][1]) / area
        z = depth[0] + s * (depth[1] - depth[0]) + t * (depth[2] - depth[0]); part = near[low[1]:high[1] + 1, low[0]:high[0] + 1]; seen = (s >= 0) & (t >= 0) & (s + t <= 1) & (z > part)
        part[seen] = z[seen]; image[low[1]:high[1] + 1, low[0]:high[0] + 1][seen] = colour
