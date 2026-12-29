"""MILITARY: what moves, each round its own zero: five coil rings (a carriage that slides along z, a rotor in it that turns), twelve blast blades, two fans."""
from armour_kit import *
from military_frame import FAN_R, RAILS

SLIDE = 0.4                                     # metres of a ring's way
TONES = (0, 2, 1, 3, 0, 1, 2, 0, 3, 1, 2, 3)    # which of the four tones of steel each blade is, round the lens
BLADES, BLADE_PIN = 12, 1.60                    # blast blades: how many, radius of the pivots
BLADE_IN, BLADE_OUT = 1.34, 2.012               # open they lie between these radii: behind the throat ring, inside the throat's wall
BLADE_SHUT = 2 * math.degrees(math.asin(BLADE_IN / 2 / BLADE_PIN))   # degrees from open to shut: just so many that every tip comes to the middle
BLADE_N, BLADE_TILT, BLADE_RISE = 3.194, .060, 285.0   # how far out a tip lies; the slope of a blade and the direction it rises to (degrees, shut)
BLADE_THICK = .31 * BLADE_TILT                  # thickness for every metre from the tip: the most that lets each blade pass over the next at every moment
BLADE_OVER = 0.10                               # how far each blade reaches under its neighbour when shut
PICTURE = (-1.98, -1.96, 2.10)                  # low corner and side of the square of a shut blade's place that its picture shows; four tones of it, two by two


def ring_line(r0, r1, half, b): return [(r0, -half + b), (r0 + b, -half), (r1 - b, -half), (r1, -half + b), (r1, half - b), (r1 - b, half), (r0 + b, half), (r0, half - b)] if b > 0 else [(r0, -half), (r1, -half), (r1, half), (r0, half)]


class CoilRing(Part):
    """One of the five: a carriage of two hoops that slides on the rails, and between them a rotor that turns. Its middle is 0 0 0, its axis z."""
    INSIDE, HALF = {"Small": 1.06, "Medium": .94, "Large": .78}, {"Small": .17, "Medium": .21, "Large": .26}

    def __init__(self, size, level): super().__init__(level); self.r0, self.half = self.INSIDE[size], self.HALF[size]

    def carriage(self):
        L = self.L
        if L == 2: out = [lathe(ring_line(1.50, 1.62, .20, 0), 10, BRUSHED), lathe(ring_line(1.61, 1.63, .045, 0), 10, CORE)]
        else: out = [lathe([(1.505, -.045), (1.59, -.045), (1.62, -.015), (1.62, .045), (1.505, .045)] if L == 0 else ring_line(1.505, 1.62, .045, 0), self.steps(32, 14), BRUSHED).moved(turn("x", 90 - 90 * s), (0, 0, s * -.165)) for s in (-1, 1)]
        for x, y in RAILS:
            shoe = [armour(rect(-.15, .15, -.21, .21), 1.56, 1.90, .05, .07, OLIVE, level=L)]
            if L == 0: shoe += [plate(rect(-.075, .075, -.018, .018), 1.898, 1.906, RING, 0, kind="Hide"), box(-.08, .08, -.213, -.16, 1.62, 1.66, RING)]
            out += moved(shoe, turn("z", math.degrees(math.atan2(y, x))) @ cols((0, 0, 1), (0, 1, 0), (-1, 0, 0)) @ turn("y", 180))
        if L <= 1: out += [plate(rect(-.20, .20, -.07, .07), 1.495, 1.65, BLACK, self.steps(.02, 0)).moved(turn("z", 22.5 + 45 * i) @ turn("y", 90)) for i in range(0, 8, self.steps(1, 2))]
        return out

    def rotor(self):
        L, half, r0 = self.L, self.half, self.r0
        if L == 2: return [lathe(ring_line(r0 + .04, 1.44, half * .7, 0), 10, COPPER)] + self._blocks()
        k = self.steps(30, 14); out = self._blocks() + [lathe(ring_line(1.31, 1.42, .115, 0), k, BLACK if L == 0 else COPPER), lathe([(1.42, -.020), (1.452, -.020), (1.452, .020), (1.42, .020)], k, CORE), lathe(ring_line(r0 + .03, r0 + .10, half * .60, 0), self.steps(20, 12), STEEL)]
        teeth = self.steps(15, 0)
        for i in range(teeth): out += [box(1.40, 1.47, -.24, .24, *sorted((s * .042, s * .110)), COPPER).moved(turn("z", 360 / teeth * i)) for s in (-1, 1)]
        return out

    def _blocks(self):
        """Nine copper coils and three armoured poles, so that turning shows."""
        L, half, r0 = self.L, self.half, self.r0; out = []
        for i in range(12):
            piece = []
            if i % 4 == 0:
                piece.append(lathe(ring_line(r0, 1.37, half, self.steps(.035, .03, 0)), self.steps(2, 1, 1), OLIVE, start=-11, end=11))
                if L <= 1: piece += [box(r0 + .10, 1.27, -.025, .025, *sorted((s * (half - .01), s * (half + .008))), CORE) for s in ((-1, 1) if r0 < 1 else (-1,))]
            elif L == 0:
                piece.append(lathe(ring_line(r0 + .05, 1.35, half * .68, 0), 1, BLACK, start=-11, end=11)); piece += [lathe(ring_line(r0 + .015, 1.33, half * .84, 0), 1, COPPER, start=t - 2.5, end=t + 2.5) for t in (-7.6, 0, 7.6)]
            elif L == 1: piece.append(lathe(ring_line(r0 + .03, 1.34, half * .8, 0), 1, COPPER, start=-10, end=10))
            out += moved(piece, turn("z", 30 * i))
        return out


class Iris:
    """The shape of one blast blade, thought out shut, its tip in the middle: its bright edge is the arc that frames the lens when open, its other edge the same arc a twelfth further back and BLADE_OVER more.
    Because the arc goes exactly through the middle and the blade lies on the far side of its pivot, every tip rests on its neighbour at every moment: the hole is always a regular figure of twelve arcs."""
    PIN = np.array((BLADE_PIN, 0.0))

    def __init__(self, steps):
        self.swing = [turn("z", -a)[:2, :2] for a in np.linspace(0, BLADE_SHUT, 13)]; self.eye = self.PIN + turn("z", BLADE_SHUT)[:2, :2] @ -self.PIN; self.steps = steps

    def opened(self, p): return self.PIN + turn("z", -BLADE_SHUT)[:2, :2] @ (np.asarray(p, float) - self.PIN)

    def bright(self, r):
        """Direction (degrees) of the bright edge at a distance from the middle, shut."""
        return math.degrees(math.atan2(self.eye[1], self.eye[0]) - math.acos(min(1, r / 2 / BLADE_IN)))

    def limit(self, degrees):
        """How far out the blade may reach in a direction so that no point of it ever leaves BLADE_OUT on its way."""
        u = np.array((math.cos(math.radians(degrees)), math.sin(math.radians(degrees)))); lo, hi = 0.0, 3.0
        for _ in range(30): mid = (lo + hi) / 2; lo, hi = (mid, hi) if max(np.hypot(*(self.PIN + m @ (u * mid - self.PIN))) for m in self.swing) < BLADE_OUT else (lo, mid)
        return lo

    def edge(self, side):
        """Points (distance, degrees) of one long edge outwards from the tip, the tip left out. side: 0 the bright one, 1 the other."""
        at = lambda r: self.bright(r) - side * min(60.0, 360 / BLADES + math.degrees(BLADE_OVER / r)); lo, hi = .02, 2.0
        for _ in range(30): mid = (lo + hi) / 2; lo, hi = (mid, hi) if mid < self.limit(at(mid)) else (lo, mid)
        return [(r, at(r)) for r in lo * (np.arange(1, self.steps + 1) / self.steps) ** 1.25]

    def outline(self):
        """The shut blade, anticlockwise from its tip along the dull edge, and how many of its last points belong to the bright one."""
        a, b = self.edge(0), self.edge(1); arc_ = [(self.limit(g), g) for g in np.linspace(b[-1][1], a[-1][1], self.steps // 2 + 2)[1:-1]]
        return np.array([(0, 0)] + [(r * math.cos(math.radians(g)), r * math.sin(math.radians(g))) for r, g in b + arc_ + a[::-1]]), len(a)


def petal(level):
    """One blast blade lying open, its pivot at (BLADE_PIN, 0); all twelve are this one. Brushed steel, blue and straw from the heat towards its tip, the edge towards the lens rubbed bright, a knife's edge at the tip."""
    iris = Iris((18, 8, 3)[min(level, 2)]); line, bright = iris.outline(); k = len(line); far_ = np.hypot(*line.T); rise = np.array((math.cos(math.radians(BLADE_RISE)), math.sin(math.radians(BLADE_RISE)))) * BLADE_TILT; x0, y0, wide = PICTURE
    grow = np.minimum(1, far_ / .35) * np.where(np.arange(k) >= k - bright, 1, .2); inner = line + (np.array(K._shift(line, .040)) - line) * grow[:, None]; inner[0] = line[0]
    loops = [(line, 0), (line, .45), (inner, 1)] if level < 2 else [(line, 0), (line, 1)]; shut = np.concatenate([l for l, _ in loops]); high = np.concatenate([BLADE_N + l @ rise + share * BLADE_THICK * np.hypot(*l.T) for l, share in loops])
    faces, mats = [], []; top = (len(loops) - 1) * k
    for l in range(len(loops) - 1): faces += [(l * k + j, l * k + (j + 1) % k, (l + 1) * k + (j + 1) % k, (l + 1) * k + j) for j in range(k)]; mats += [BLADE] * k
    tri = K._triangles([[(top + j, tuple(shut[top + j])) for j in range(k)]]); faces += tri; mats += [BLADE] * len(tri)   # no underside: only the lens could see it
    turned_ = np.array([iris.opened(p) for p in shut]);
    rubbed = lambda v: ((.02 + .13 * (0, .3, 1)[v // k]), .05 + .90 * far_[v % k] / 2)   # the left margin of the picture is the bright edge: across it from the rim inwards, up it from the tip outwards
    return Cast(np.c_[turned_, high], faces, mats), [tuple(rubbed(v) if level < 2 and n < top and n % k >= k - bright else ((shut[v][0] - x0) / wide, (shut[v][1] - y0) / wide) for v in f) for n, f in enumerate(faces)]


def blade(tone, level):
    """That blade in one of the four tones its picture holds, two by two; its pivot is its zero, as it hangs in the front."""
    one, uv = petal(level); lie = Cast(one.verts, one.faces, one.mats, "", [tuple(((tone % 2 + u) / 2, (tone // 2 + v) / 2) for u, v in f) for f in uv])
    return face("front", [lie.moved(None, (-BLADE_PIN, 0, -BLADE_N))])


def blade_places(tone):
    """(x, y, z, degrees about z) of the blades of a tone."""
    round_ = [360 / BLADES * (i + .5) for i in range(BLADES) if TONES[i] == tone]
    return [(-BLADE_PIN * math.cos(math.radians(g)), BLADE_PIN * math.sin(math.radians(g)), -BLADE_N, -g) for g in round_]


def fan_rotor(r, level):
    """An armoured fan's rotor, facing +n, its front at n = 0."""
    out = [lathe([(0, -.20), (r * .30, -.20), (r * .28, -.07), (r * .14, -.04), (0, -.04)], (14, 8, 6)[min(level, 2)], GUN)]; blades = (11, 7, 5)[min(level, 2)]
    for i in range(blades):
        q = [(r * .2, -r * .10, -.17), (r * .95, -r * .26, -.19), (r * .95, r * .20, -.08), (r * .2, r * .10, -.09)]
        out.append(Solid([(x, y, z + d) for d in (-.008, .008) for x, y, z in q], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], STEEL).moved(turn("z", 360 / blades * i)))
    return out
