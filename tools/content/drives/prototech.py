"""PROTOTECH: living armour round a stepped core. 5 x 5 x 10 m, long along z, the eye at -z, a large conveyor port in the middle of +z."""
import numpy as np
from kit import FLUSH, SIDES, VORTEX, Solid, _triangles, lens, on, plate, port, rect, screen
from proto_armour import ARMOUR
from proto_deck import Deck
from proto_ends import EYE, Core, Eye, Tail
from proto_shapes import FRAME, LIGHT, OUTER, PLATE, SKIN, around, half_turn, lit, strip
from proto_skin import HULL, PLAIN, ROUND, SIZE, STRAIGHT


def plates():
    """Name -> the plates that have one model: as (Scale, stands on the other side too), the first gives the model. Those round the ends are the
    same one, turned; sides and spine have signs of their own."""
    names = ["JawUp", "JawLow", "FangUp", "FangLow", "BrowUp", "BrowLow", "SlipUp", "SlipLow", *["Corner"] * 4, "HeelUp", "Toe", "HeelUp", "Toe", "HeelLow", "Toe", "HeelLow", "Toe", "SpineFront", "SpineMiddle", "SpineBack"]; out = {}
    for name, plate_ in zip(names, ARMOUR(), strict=True):
        out.setdefault(name, []).append(plate_)
    return out


def displays(level):
    """The status on both long sides, between the claws of the fork."""
    one = on("-x", screen(.40, .40, level, bezel=.022, corner=.03), (-(HULL + .128), 0, 2.53)); return one + half_turn(one)


def far():
    """From very far: the hull, the lids of the plates, the lights, the eye."""
    def lid(p, n=OUTER):
        q = np.array([c[:2] for c in p.line]); q = around(q) if p.skin is ROUND else q.tolist(); return Solid([(a, s, n) for a, s in q], _triangles([list(enumerate(q))]), PLATE)
    sides = PLAIN.wrap([lid(p) for p, twice in ARMOUR() if twice and p.a < 3] + [lit([(3.05, -.7), (3.05, .7)], .09, .08)]); once = PLAIN.wrap([lid(p) for p, twice in ARMOUR() if not twice and abs(p.a) < 4.3])
    hull = strip([(1.0, 4.85), (1.36, 4.74), (HULL, 3.78), (HULL, -4.10), (1.42, -4.72), (1.0, -4.80)][::-1], SKIN, 12, 15, 375); feet = [plate(rect(-.45, .45, z - .5, z + .5), HULL, 2.475, FRAME, 0).moved(SIDES["-y"]) for z in (-2.35, 2.35)] + STRAIGHT.wrap([plate(rect(a - .1, a + .1, s - .18, s + .18), 0, Deck.STAND, FRAME, 0) for a, s in Deck.DOCKS])
    return sides + half_turn(sides) + once + [hull] + feet + on("-z", [s for s in lens(EYE, 3, FRAME, .3, ring=1.10) if s.material == VORTEX], (0, 0, -4.90)) + port(1.5, SIZE[2] / 2 - FLUSH, FRAME, 3) + on("-x", [plate(rect(-1.6, -.3, -.1, .1), HULL, HULL + .02, LIGHT, 0)]) + on("+x", [plate(rect(.3, 1.6, -.1, .1), HULL, HULL + .02, LIGHT, 0)])


def WHOLE(level=0): return far() if level > 2 else Deck(level).solids() + Core(level).solids() + Eye(level).solids() + Tail(level).solids() + displays(level)
