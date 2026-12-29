"""What happens to the solids when the drive is hit: cut into its pieces, or dented. Runs inside Blender only (its cutting is used)."""
import random
import bmesh
import numpy as np
from mathutils import Vector, noise
from drive import X, Y
from solids import Solid

TORN = "FracturedMaterial01"
# Where the eight corner pieces meet: as on the block players have (see pieces.py), so what is seen to break off is what does.
MEETING = np.array((-0.5, 0.95, -0.15))
CORNERS = {(1, -1, 1): "Fracture_01", (-1, 1, 1): "Fracture_02", (-1, 1, -1): "Fracture_03", (1, 1, -1): "Fracture_04",
           (1, 1, 1): "Fracture_05", (-1, -1, 1): "Fracture_06", (-1, -1, -1): "Fracture_07", (1, -1, -1): "Fracture_08"}


def _corner_of(point):
    return CORNERS[tuple(1 if p > m else -1 for p, m in zip(point, MEETING))]


def _half(solid, at, normal, torn):
    """The part of a solid behind a plane; the wound gets the torn material. A solid of two materials comes out as two."""
    bm = bmesh.new(); corners = [bm.verts.new(v) for v in solid.verts]
    for f in solid.faces:
        bm.faces.new([corners[i] for i in f])
    old = set(bm.faces)
    cut = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=Vector(at), plane_no=Vector(normal), clear_outer=True)["geom_cut"]
    skin = [f for f in bm.faces]
    wound = []
    if torn:
        edges = [e for e in cut if isinstance(e, bmesh.types.BMEdge) and e.is_boundary]
        if edges:
            wound = [f for f in bmesh.ops.edgenet_fill(bm, edges=edges)["faces"]]
    bm.normal_update(); bm.verts.index_update(); points = np.array([v.co[:] for v in bm.verts]) if bm.verts else np.zeros((0, 3))
    out = []
    if skin:
        out.append(Solid(points, [[v.index for v in f.verts] for f in skin], solid.material, solid.kind, None, solid.section, solid.piece))
    if wound:
        faces = [[v.index for v in (f.verts if f.normal.dot(Vector(normal)) > 0 else reversed(f.verts))] for f in wound]
        out.append(Solid(points, faces, TORN, solid.kind, None, None, solid.piece))
    bm.free(); return out


def in_pieces(solids, wounds=True):
    """Every solid cut where the pieces meet; each part knows its piece afterwards. Not one clean cut: every solid tears elsewhere."""
    chance = random.Random(7); done = []
    for s in solids:
        if s.piece:
            done.append(s); continue
        low, high = s.verts.min(0), s.verts.max(0)
        if s.uv or not ((low < MEETING - 0.02) & (high > MEETING + 0.02)).any():
            done.append(s.of_piece(_corner_of(s.middle()))); continue
        parts = [s]
        for axis in range(3):
            if not (low[axis] < MEETING[axis] - 0.02 and high[axis] > MEETING[axis] + 0.02):
                continue
            normal = np.zeros(3); normal[axis] = 1; normal += [chance.uniform(-0.12, 0.12) for _ in range(3)]; normal /= np.linalg.norm(normal)
            at = MEETING.copy(); at += (s.middle() - at) * (np.arange(3) != axis); at[axis] += chance.uniform(-0.05, 0.05)
            closed = wounds and s.material != "GratingMetallic"
            parts = [half for p in parts for way in (normal, -normal) for half in _half(p, at, way, closed and p.material != TORN)]
        # a wound and its skin share their corners' places: the piece is the one the solid's own middle is in
        for p in parts:
            used = p.verts[sorted({i for f in p.faces for i in f})]
            done.append(p.of_piece(_corner_of(used.mean(0) if p.material != TORN else used.mean(0) - 1e-3)))
    return done


def _finer(solid, longest):
    bm = bmesh.new(); corners = [bm.verts.new(v) for v in solid.verts]
    for f in solid.faces:
        bm.faces.new([corners[i] for i in f])
    bm.normal_update(); bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for _ in range(3):
        long = [e for e in bm.edges if e.calc_length() > longest]
        if not long:
            break
        bmesh.ops.subdivide_edges(bm, edges=long, cuts=1); bm.normal_update(); bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.verts.index_update()
    out = Solid([v.co[:] for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], solid.material, solid.kind, None, solid.section, solid.piece)
    bm.free(); return out


def dented(solids, depth, longest):
    """Pushed about by hits, never outside the block. Small things move as a whole, so that what lies on them stays on them."""
    out = []; edge = np.array((X, Y, Y))
    for s in solids:
        if s.piece:     # needle and rings keep their shape: they would jam
            out.append(s); continue
        large = (s.verts.max(0) - s.verts.min(0)).max() > 1.2
        if large and longest and not s.uv:
            s = _finer(s, longest)
        push = np.array([noise.noise_vector(Vector(v) * 0.9) for v in s.verts])
        if large:
            push += 0.5 * np.array([noise.noise_vector(Vector(v) * 3.7) for v in s.verts])
        out.append(Solid(np.clip(s.verts + push * depth, -edge, edge), s.faces, s.material, s.kind, s.uv, s.section, s.piece))
    return out
