"""Writes the solid shapes of a model as the glTF file Keen's builder reads: one convex body per name, corners given in metres."""
import json
import os
import numpy as np
from scipy.spatial import ConvexHull


def write_collision(path, bodies):
    """bodies: list of (name, corners). Corners that are inside the others are left out."""
    blob, views, accessors, meshes, nodes, colliders = b"", [], [], [], [], []

    def add(data, target, **about):
        nonlocal blob
        views.append({"buffer": 0, "byteLength": len(data), "byteOffset": len(blob), "target": target})
        blob += data + b"\0" * (-len(data) % 4); accessors.append({"bufferView": len(views) - 1, **about}); return len(accessors) - 1

    for name, corners in bodies:
        hull = ConvexHull(np.asarray(corners, float)); points = hull.points[hull.vertices].astype("<f4")
        index = {v: i for i, v in enumerate(hull.vertices)}; triangles = []
        for tri, plane in zip(hull.simplices, hull.equations):
            a, b, c = hull.points[tri]
            triangles += [index[v] for v in (tri if np.cross(b - a, c - a) @ plane[:3] > 0 else tri[::-1])]
        position = add(points.tobytes(), 34962, componentType=5126, count=len(points), type="VEC3", min=points.min(0).tolist(), max=points.max(0).tolist())
        indices = add(np.asarray(triangles, "<u2").tobytes(), 34963, componentType=5123, count=len(triangles), type="SCALAR")
        meshes.append({"name": name, "primitives": [{"attributes": {"POSITION": position}, "indices": indices}]})
        colliders.append({"collisionSystems": ["System_0"], "collideWithSystems": ["System_0"], "convex": {"mesh": len(meshes) - 1}})
        nodes.append({"name": name, "mesh": len(meshes) - 1, "extensions": {"MSFT_rigid_bodies": {"rigidBody": {"inverseMass": 1}, "collider": len(colliders) - 1, "physicsMaterial": 0}}})
    binary = os.path.splitext(path)[0] + ".bin"
    with open(binary, "wb") as f:
        f.write(blob)
    with open(path, "w", newline="\n") as f:
        json.dump({"asset": {"generator": "WormholeDrive tools/content/needle", "version": "2.0"}, "extensionsUsed": ["MSFT_collision_primitives", "MSFT_rigid_bodies"],
                   "extensions": {"MSFT_collision_primitives": {"colliders": colliders}, "MSFT_rigid_bodies": {"physicsMaterials": [{"staticFriction": 0.5, "dynamicFriction": 0.5, "restitution": 0}]}},
                   "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "accessors": accessors, "bufferViews": views,
                   "buffers": [{"byteLength": len(blob), "uri": os.path.basename(binary)}]}, f)
