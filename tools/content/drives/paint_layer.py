"""What of a drive takes the colour a player gives the block: all that its design sprays in ONE paint, the big plates outside. Everything else keeps its own: the machine and
its frame, bare edges, ports, glass, displays, lights and labels."""
import numpy as np
from kit import PARTS, Cast
from paint_labels import PLAIN, SHEET, LabelPlaces
from paints import PAINTS, SHIP

SHIP_SHEET = "VesperShipSheet"      # the labels on such a plate, each on its plaque (paint_labels.py)
UNDER = .08                         # how far below a label its plate is looked for


def materials(solid): return list(getattr(solid, "mats", None) or [solid.material] * len(solid.faces))


class PaintLayer:
    places = LabelPlaces(PARTS)

    def __init__(self, paint):
        """paint: the design's own, whose edges may have a worn twin."""
        self.paint = paint; self._twins = {n: n + SHIP for n in (paint, paint + "Edge") if n in PAINTS}; self.colour = PAINTS[paint].ship_colour()

    def worn(self, solids):
        """The same solids, with paint that takes a colour and with labels to suit."""
        plates = _Faces([(s, i) for s in solids for i, m in enumerate(materials(s)) if m != SHEET]) if any(SHEET in materials(s) for s in solids) else None; return [self._worn(s, plates) for s in solids]

    def _worn(self, s, plates):
        mats = materials(s); labels = [i for i, m in enumerate(mats) if m == SHEET]
        if not labels and not self._twins.keys() & set(mats):
            return s
        verts, uv = s.verts, list(s.uv) if s.uv else [None] * len(s.faces); new = [self._twins.get(m, m) for m in mats]
        for i in labels:
            name = self.places.named(uv[i])
            if name not in PLAIN and plates.under(s, i) in self._twins:
                if len(s.faces) == 1:
                    verts, uv[i] = self._larger(s, name, plates)
                uv[i], new[i] = self.places.there(self.paint, name, uv[i]), SHIP_SHEET
        out = Cast(verts, s.faces, new, s.kind, uv, s.section, s.piece); out.material = self._twins.get(s.material, new[0] if len(set(new)) == 1 else s.material); return out

    def _larger(self, label, name, plates):
        """Corners and picture of a flat label that has its whole plaque, or as much of one as there is room for on its plate."""
        p, at = label.verts, np.array(label.uv[0]); order = list(label.faces[0]); low, high = at.min(0), at.max(0); share = (at - low) / (high - low); corners = np.linalg.lstsq(np.column_stack((np.ones(len(share)), share)), p[order], rcond=None)[0]
        for much in (1, .75, .5, .25):
            wide = share + (share * 2 - 1) * np.array(self.places.larger(name)) * much; there = np.array(p); there[order] = np.column_stack((np.ones(len(wide)), wide)) @ corners
            if plates.flat(there[order], p[order]):
                return there, [tuple(v) for v in low + wide * (high - low)]
        return p, label.uv[0]


class _Faces:
    """Many faces, to be asked what lies under a label."""

    def __init__(self, faces):
        """faces: solid, number of its face."""
        corners, self._mats = [], []
        for s, i in faces:
            f, m = s.faces[i], materials(s)[i]; corners += [s.verts[[f[0], f[k], f[k + 1]]] for k in range(1, len(f) - 1)]; self._mats += [m] * (len(f) - 2)
        corners = np.array(corners); self._at, self._a, self._b = corners[:, 0], corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]

    def under(self, solid, i):
        """The material straight below the middle of a face; None: nothing near."""
        p = solid.verts[list(solid.faces[i])]; return self._below(p.mean(0), _out(p))[0]

    def flat(self, corners, label):
        """Whether the plate goes on under all these corners as it is under the middle of the label."""
        n = _out(label); mats, deep = zip(*(self._below(p, n) for p in (label.mean(0), *corners))); return len(set(mats)) == 1 and mats[0] is not None and max(deep) - min(deep) < .002

    def _below(self, p, n):
        """What is straight below a point, and how far; n: the way up."""
        down = -n
        across = np.cross(down, self._b); size = (self._a * across).sum(1); flat = np.abs(size) < 1e-12; size = np.where(flat, 1, size); off = p + n * .004 - self._at
        u = (off * across).sum(1) / size; q = np.cross(off, self._a); v = q @ down / size; deep = (self._b * q).sum(1) / size
        hit = ~flat & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (deep > 1e-5) & (deep < UNDER); first = int(np.argmin(np.where(hit, deep, np.inf))); return (self._mats[first], deep[first]) if hit.any() else (None, np.inf)


def _out(p): n = np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), 0); return n / np.linalg.norm(n)
