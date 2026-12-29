"""What happens to a drive's solids when it is hit: cut into its pieces, or dented. Runs inside Blender only (its cutting is used).

As needle/breaking.py, for solids with a material on every face and pictures laid on some of them."""
import random
import bmesh
import numpy as np
from mathutils import Vector, noise
from drive_model import LIGHT
from kit import FLUSH, Cast

TORN = "FracturedMaterial01"


class Workpiece:
    """A solid as Blender's mesh, and back. Its materials, and which faces have a picture laid on, live through cutting."""

    def __init__(self, solid):
        self._solid, self.mesh = solid, bmesh.new(); mats = getattr(solid, "mats", None) or [solid.material] * len(solid.faces)
        self._materials = list(dict.fromkeys(mats)); self._laid = self.mesh.faces.layers.int.new("laid"); self._uv = self.mesh.loops.layers.uv.new("uv")
        corners = [self.mesh.verts.new(v) for v in solid.verts]
        for i, f in enumerate(solid.faces):
            if len(set(f)) < len(f):
                continue
            try:
                face = self.mesh.faces.new([corners[k] for k in f])
            except ValueError:
                continue        # (the same face twice)
            face.material_index = self._materials.index(mats[i]); uv = solid.uv[i] if solid.uv else None; face[self._laid] = int(bool(uv))
            for loop, at in zip(face.loops, uv or ()):
                loop[self._uv].uv = at
        self.mesh.normal_update()

    def torn_index(self):
        if TORN not in self._materials:
            self._materials.append(TORN)
        return self._materials.index(TORN)

    def back(self):
        """The solid; None when nothing is left."""
        self.mesh.verts.index_update(); faces, s = list(self.mesh.faces), self._solid; out = None
        if faces:
            uv = [tuple(tuple(c[self._uv].uv) for c in f.loops) if f[self._laid] else None for f in faces]
            used = sorted({v.index for f in faces for v in f.verts}); new = {v: i for i, v in enumerate(used)}; places = [v.co[:] for v in self.mesh.verts]
            out = Cast([places[i] for i in used], [[new[v.index] for v in f.verts] for f in faces], [self._materials[f.material_index] for f in faces], s.kind, uv if any(uv) else None, s.section, s.piece)
        self.mesh.free()
        return out


class Breakage:
    def __init__(self, layout, size):
        self._layout, self._edge, self._chance = layout, np.array(size, float) / 2 - FLUSH, random.Random(7)

    def in_pieces(self, solids, wounds=True):
        """Every solid knows its piece afterwards. Not one clean cut: every solid tears a little elsewhere."""
        out = []
        for s in solids:
            whole = s.piece or self._layout.round_of(s)
            if whole:
                out.append(s.of_piece(whole)); continue
            parts = [s]
            for axis, at in self._layout.crossed(s) if len(s.faces) > 2 else ():     # (a label stays in one piece)
                normal = np.zeros(3); normal[axis] = 1; normal += [self._chance.uniform(-.06, .06) for _ in range(3)]; normal /= np.linalg.norm(normal)
                spot = s.middle(); spot[axis] = at + self._chance.uniform(-.015, .015)
                parts = [half for p in parts for way in (normal, -normal) if (half := self._half(p, spot, way, wounds))]
            out += [p.of_piece(self._layout.outside_of(p.middle())) for p in parts]
        return out

    @staticmethod
    def _half(solid, at, normal, wound):
        """The part of a solid behind a plane, its wound closed with torn metal."""
        work = Workpiece(solid); bm = work.mesh
        cut = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=Vector(at), plane_no=Vector(normal), clear_outer=True)["geom_cut"]
        edges = [e for e in cut if isinstance(e, bmesh.types.BMEdge) and e.is_boundary] if wound else []
        if edges:
            torn = work.torn_index()
            for f in bmesh.ops.edgenet_fill(bm, edges=edges)["faces"]:
                f.material_index = torn; f.normal_update()
                if f.normal.dot(Vector(normal)) < 0:
                    f.normal_flip()
        return work.back()

    def dented(self, solids, depth):
        """Pushed about by hits, never outside the block. Small things, and glass that is lit from behind, move as a whole, so that what lies on them stays on them."""
        out = []
        for s in solids:
            large = (s.verts.max(0) - s.verts.min(0)).max() > self._edge.max() * .5 and set(getattr(s, "mats", None) or [s.material]) != {LIGHT}
            push = np.array([noise.noise_vector(Vector(v) * 2.2) for v in s.verts]) if large else np.array(noise.noise_vector(Vector(s.middle()) * 2.2))
            way = np.where(s.verts < 0, -1, 1); room = np.maximum(self._edge - np.abs(s.verts), 0) * .9; push = way * np.minimum(way * push * depth, room)      # (outwards never quite up to the edge: what lies there in layers, as a port does, stays in layers)
            out.append(Cast(s.verts + push, s.faces, getattr(s, "mats", None) or [s.material] * len(s.faces), s.kind, s.uv, s.section, s.piece))
        return out
