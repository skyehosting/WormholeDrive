"""MILITARY: Halberd Ordnance H-2000, 2,000 km. A warship's own drive, 5.0 x 7.5 x 7.5 m, front at -z.

Still, WHOLE: Cage (tubes, forged hook lugs, clamps, side frames, bulkheads, bridge beams), Engine (barrel shell, needle, rails), Magazine (two rows of six
cartridges), WindowSide (-x), PortSide (+x: one curved armour shell, port, hatch, ladder), Throat (-z: lens, eight mitred blocks), FrontArmour, Back (+z: port,
twin fans, feeds A and B), Deck (top), Keel (bottom). What moves: military_moving.py."""
from armour_kit import *
from military_ends import Back, FrontArmour, Throat
from military_frame import *
from military_sides import Deck, Keel, PortSide, WindowSide

SIZE = (5.0, 7.5, 7.5)


def far():
    """From very far: a box in a cage with a lit window and a lens."""
    out = [plate(chamfered(-2.0, 2.0, -3.0, 3.0, .3), -3.4, 3.4, IRON, 0)] + [pipe([(sx * TUBE[0], sy * TUBE[1], -3.6), (sx * TUBE[0], sy * TUBE[1], 3.6)], .3, GUN, 5) for sx in (1, -1) for sy in (1, -1)]
    for side in ("left", "right"): out += face(side, [plate(rect(-3.5, 3.5, -2.8, 2.8), 1.9, 2.3, OLIVE, 0, [WINDOW] if side == "left" else ())])
    out += face("left", [plate(rect(-2.6, 2.6, -.18, .18), 1.9, 2.02, CORE, 0)] + [plate(rect(z - .16, z + .16, -1.3, 1.3), 1.9, 2.1, COPPER, 0) for z in STATIONS]) + face("front", moved(lens(LENS_R, 3, GUN, .2), None, (0, 0, 3.6)) + [plate(octagon(2.0), 3.3, 3.58, OLIVE, 0, [octagon(1.3)])]) + face("back", [plate(octagon(1.6), 3.3, 3.7, OLIVE, 0)])
    out += face("back", port(1.5, SIZE[2] / 2 - FLUSH, GUN, 3)) + face("right", port(1.5, SIZE[0] / 2 - FLUSH, GUN, 3, 2.2))
    return out + face("top", [plate(rect(-1.7, 1.7, -2.9, 2.9), 2.9, 3.6, OLIVE, 0)]) + face("bottom", [plate(rect(-1.7, 1.7, -2.9, 2.9), 2.9, 3.6, OLIVE, 0)])


def WHOLE(level=0):
    return far() if level >= 3 else [s for part in (Cage, Engine, Magazine, WindowSide, Throat, FrontArmour, Back, PortSide, Deck, Keel) for s in part(level).solids()]
