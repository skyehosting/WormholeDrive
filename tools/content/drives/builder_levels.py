"""How many levels of detail Keen's content builder wants a model to have: by its outer surface and its triangles, as it reckons itself (ModelLimitsChecker). With another number it leaves the model out."""
import numpy as np
from kit import triangles

# How long the edge of a cube is, and how many triangles each level of a model as large as that may have.
CUBES = (.25, (4000, 700, 32)), (.5, (12000, 2000, 400, 32)), (2.5, (24000, 7000, 3000, 400, 32)), (5.0, (40000, 14000, 6000, 800, 32))
LIKE_THE_LARGER = 25 / 74        # so far from one of these sizes to the next, a model has as many levels as the larger


def levels(solids):
    """solids: how the model looks from close by."""
    corners = np.concatenate([s.verts for s in solids]); x, y, z = corners.max(0) - corners.min(0); surface, count = 2 * (x * y + y * z + z * x), triangles(solids)
    most = [(6 * edge * edge, limits) for edge, limits in CUBES]; i = next((i for i, (s, _) in enumerate(most) if surface <= s), len(most) - 1); (low, small), (high, large) = most[max(0, i - 1)], most[i]
    share = (surface - low) / (high - low) if low < surface <= high else 0; row = [small[min(k, len(small) - 1)] * (1 - share) + limit * share for k, limit in enumerate(large)]
    spare = max((k for k, limit in enumerate(row) if limit >= count), default=0); full = len(large if share > LIKE_THE_LARGER or i == 0 else small)        # with few triangles it needs fewer levels
    return 1 if full <= spare else full - spare
