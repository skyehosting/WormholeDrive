"""THE CAGE: a machine nobody has a licence for. A small wormhole in a ball of glass hangs in three rings, eight electrodes on porcelain feed it; a frame of
castings, clad with plates from other people's drives. 5 x 5 x 5 m, open to the front."""
import math
import numpy as np
import kit as K
from kit import BLACK, CHROME, COPPER, GREY, GUN, IRON, OLIVE, ORANGE, PEARL, RUBBER, STEEL
from solids import SIDES, turn
from station_kit import FLOW, HOT, PRIMER, Machine, at, facing, rim, spun, up


def grown(p, by): return K._shift(p if K.area(p) > 0 else p[::-1], -by)


class Cage(Machine):
    SIZE, HEART, BALL = (5, 5, 5), (0, 2.62, .12), .84
    POST = [(-.17, 3.35), (.17, 3.35), (.50, 3.02), (.36, 2.85), (.16, 2.87), (-.16, 2.87), (-.36, 2.85), (-.50, 3.02)]
    KNOT = [(-.30, 3.225), (.30, 3.225), (.86, 2.665), (.64, 2.44), (.30, 2.54), (-.30, 2.54), (-.64, 2.44), (-.86, 2.665)]

    def still(self):
        return [t for i, a in enumerate((-45, 45, 135, -135)) for t in spun(at(self.post(i), 0, 0, -.085), a)] + self.foot() + self.front_skin() + spun(self.side_skin(1), 90) + spun(self.side_skin(-1), -90) + spun(self.back_skin(), 180) + self.inner_back() + self.crown() + self.heart()

    @staticmethod
    def face45(parts, side, y): return at(K.moved(parts, turn("y", 45 * side)), side * .335, y, 3.185)     # onto one of a post's two slanted faces

    def post(self, i):
        """A corner: a black beam, three plates of cladding (one of them from somebody else's drive), what runs up between them, and the castings at its ends."""
        paint = ((PEARL, STEEL, GREY), (ORANGE, STEEL, PRIMER), (STEEL, PRIMER, GREY), (PRIMER, OLIVE, STEEL))[i]; out = self.column(grown(self.POST, -.055), .2, 4.8, IRON, .02)
        for k, (y0, y1) in enumerate(((1.12, 1.98), (2.12, 3.06), (3.20, 4.0))):
            if k == 1: out += self.open_works(i, y0, y1); continue
            out += self.column(self.POST, y0, y1, paint[k], .022, round_=2); m = (y0 + y1) / 2; h = y1 - y0
            out += self.bolts([(x * .115, m + y * (h / 2 - .06)) for x in (-1, 1) for y in (-1, 1)], 3.35, .017) + at([self.k.plate(K.soft(K.rect(-.09, .09, -h * .24, h * .24), .02, 2), 0, .014, IRON if k else paint[k], .005)] + (self.k.decal("slots", .11, .14, 0, 0, .0155) if k == 0 else at([self.k.tube(K.smooth([(0, -.10, 0), (0, -.10, .05), (0, .10, .05), (0, .10, 0)], .025), .012, STEEL, 10)], 0, 0, .012)), 0, m, 3.35)
            for s in (-1, 1): out += self.face45([self.k.plate(K.soft(K.rect(-.15, .15, -h * .34, h * .34), .025, 2), 0, .016, paint[k], .006)] + self.bolts([(x * .115, y * h * .29) for x in (-1, 1) for y in (-1, 1)], .016, .012) + self.k.decal("slots", .17, .11, 0, -h * .15, .0175) + ([self.k.block((.035, h * .22, .012), (0, h * .12, .018), FLOW, .003)] if s > 0 else self.k.decal("warn_amber", .12, None, 0, h * .13, .0175)), s, m)
        for y in (2.05, 3.13): out += self.column(grown(self.POST, -.02), y - .035, y + .035, STEEL, .01) + at(self.k.decal("dash_orange" if i % 2 else "dash", .16, .015), 0, y, 3.333)
        for y0, y1, k in ((0.0, 1.02, 1), (4.10, 5.0, -1)):   # castings, stepped, with a lifting eye and a big bolt on each face
            out += self.column(self.KNOT, y0 + (.0 if k > 0 else .10), y1 - (.10 if k > 0 else 0), IRON, .05, round_=2) + self.column(grown(self.KNOT, -.06), y0, y1, GUN, .03); m = (y0 + y1) / 2 - k * .05
            out += at([self.k.plate(K.soft(K.rect(-.22, .22, -.27, .27), .05, 2), 0, .02, GUN, .010, [K.soft(K.rect(-.11, .11, -.09, .13), .03, 2)]), self.k.plate(K.rect(-.11, .11, -.09, .13), .0, .004, BLACK, 0), self.k.block((.24, .045, .045), (0, .02, .012), STEEL, .01)] + self.bolts([(x * .17, y * .21) for x in (-1, 1) for y in (-1, 1)], .02, .024), 0, m, 3.227)
            for s in (-1, 1): out += at(K.moved([self.k.plate(K.soft(K.rect(-.27, .27, -.30, .30), .06, 2), 0, .022, STEEL if i in (0, 2) else GUN, .012)] + self.bolts([(0, 0)], .022, .055) + self.bolts([(x * .20, y * .22) for x in (-1, 1) for y in (-1, 1)], .022, .018) + [self.k.turned([(.075, .018), (.115, .018), (.115, .032), (.075, .032)], IRON, steps=32)], turn("y", 45 * s)), s * .58, m, 2.946)
        out += K.moved(self.bundle([(0, 1.0, 0), (0, 1.35, .0), (0, 3.9, .0), (0, 4.2, 0)], .026, 5, .058, material=RUBBER), None, (0, 0, 2.845)) + [self.k.block((.34, .05, .05), (0, y, 2.835), STEEL, .01) for y in (1.5, 2.05, 2.6, 3.13, 3.6)]
        for s in (-1, 1): out += facing(self.electrode(1.28, .15), (0, -s * .84, -2.42), (0, self.HEART[1] + s * 1.02, 2.86)) + facing([self.k.plate(K.soft(K.rect(-.23, .23, -.23, .23), .05, 2), -.12, .0, IRON, .015)] + self.bolts([(x * .17, y * .17) for x in (-1, 1) for y in (-1, 1)], 0, .020), (0, -s * .84, -2.42), (0, self.HEART[1] + s * 1.02, 2.86))
        return out

    def open_works(self, i, y0, y1):
        """A post's middle, without cladding: conductors round the beam, held by clamps."""
        out = []; m = (y0 + y1) / 2
        for s in (-1, 1): out += self.face45([self.k.tube([(x, y0 - m, .015), (x, y1 - m, .015)], .024, (COPPER, STEEL, COPPER)[j], 12) for j, x in enumerate((-.13, -.065, 0))] + [self.k.block((.035, y1 - y0 - .10, .02), (.10, 0, .0), FLOW, .004)] + [self.k.block((.30, .05, .06), (-.03, d, .015), STEEL, .01) for d in (-.28, 0, .28)] + self.bolts([(x, d) for x in (-.16, .045) for d in (-.28, 0, .28)], .045, .011), s, m)
        return out + at(K.moved(self.k.coil(.115, -.36, .36, .08), turn("x", 90)), 0, m, 3.20) + [self.k.block((.26, .06, .20), (0, m + d, 3.22), IRON, .012) for d in (-.42, .42)] + at(self.mark(f"tag{i * 2 + 1}", .13), 0, m + .42, 3.3215)

    def foot(self):
        """The base: a deck with the lower pole piece in a pit, a skin on each side."""
        out = self.column([(-1.9, 1.85), (1.9, 1.85), (2.30, 1.60), (2.30, -1.9), (1.9, -2.30), (-1.9, -2.30), (-2.30, -1.9), (-2.30, 1.9)], .06, .90, BLACK, .02) + [self.k.plate(K.soft(K.rect(-2.25, 2.25, -2.25, 2.25), .3, 2), .90, .98, IRON, .02, [K.circle(1.28, 56)]).moved(SIDES["+y"])]
        out += up([self.k.shell(1.24, 1.40, .93, 1.03, STEEL, bevel=.015, steps=72), self.k.shell(1.215, 1.245, .95, 1.0, FLOW, bevel=.004, steps=72), self.k.turned([(0, .80), (1.12, .80), (1.12, .90), (0, .90)], IRON, steps=72)]) + up(self.k.fins(.62, 1.04, .90, 1.02, 2, COPPER))
        out += [t for i in range(16) for t in spun(up(self.k.hex_bolt(0, 0, 0, .024), 0, 1.03, 1.32), 22.5 * i)] + [t for i in range(8) for t in spun([self.k.block((.10, .10, .42), (0, .96, .86), IRON, .015)], 45 * i + 22.5)]
        for x, z, a in ((-1.62, 1.72, 45), (1.62, 1.72, -45), (-1.62, -1.62, 135), (1.62, -1.62, -135)): out += at(K.moved(K.on("+y", self.k.decal("tread", .9, .45)), turn("y", a)), x * .93, .984, z * .93)
        return out + self.pole(1, .98)

    def pole(self, way, y):
        """The iron that carries the field to the ball: a stepped cone on porcelain, its tip just short of the rings."""
        p = [self.k.turned([(0, 0), (.60, 0), (.60, .05), (.54, .08), (.54, .10), (.0, .10)], STEEL, steps=56), self.k.turned([(0, .08), (.44, .08), (.40, .14), (.30, .16), (0, .16)], COPPER, steps=48), self.k.turned([(.52, .065), (.555, .065), (.555, .11), (.52, .11)], FLOW, steps=56)]
        return K.moved(K.on("+y", p), None if way > 0 else turn("x", 180), (0, y, self.HEART[2]))

    def front_skin(self):
        """Under the window: a bank of capacitors behind bars, the panel at its right."""
        w, y0, y1 = 3.10, .10, .96; mid = (y0 + y1) / 2; out = at([self.k.plate(K.rect(-w / 2, w / 2, -.43, .43), 0, .10, STEEL, .02, [K.soft(K.rect(-1.40, .66, -.31, .31), .06, 3)], back=.01), self.k.plate(K.soft(K.rect(-1.45, .71, -.36, .36), .09, 3), .09, .135, IRON, .012, [K.soft(K.rect(-1.38, .64, -.29, .29), .05, 3)])] + self.bolts([(x, y * .325) for x in (-1.3, -.7, 0, .56) for y in (-1, 1)], .135, .017), 0, mid, 2.31)
        for i in range(9): out += at(up(self.capacitor(.46, .088)), -1.24 + i * .218, .235, 2.20)
        out += [self.k.block((2.0, .06, .5), (-.37, .20, 2.1), IRON, .01)] + self.busbar([(-1.35, .80, 2.20), (.62, .80, 2.20)], .05, .014) + [self.k.tube([(-1.42, y, 2.435), (.68, y, 2.435)], .013, STEEL, 10) for y in (.36, .70)]
        out += at([self.k.plate(K.soft(K.rect(-.31, .31, -.36, .36), .05, 2), 0, .055, ORANGE, .014)] + self.bolts([(x * .26, y * .31) for x in (-1, 1) for y in (-1, 1)], .055, .018) + self.mark("karrow_out", .50, 0, .20, .0565) + at(self.vent(.38, .26, 5), 0, -.10, .055), 1.14, mid, 2.41)
        return out + at(self.panel(.24), 1.20, 1.34, 2.22) + [self.k.block((3.2, .09, .16), (0, 1.0, 2.36), GUN, .02)] + at(self.mark("chevron", 1.05), -.88, 1.0, 2.4415) + at(self.mark("chevron", 1.05), .18, 1.0, 2.4415)

    def side_skin(self, s):
        """Left and right: a small port beside a vent; above them the bearing of the outer ring on its beam, with its motor."""
        out = at([self.k.plate(K.rect(-1.55, 1.55, -.43, .43), 0, .09, STEEL if s > 0 else PRIMER, .02, [K.soft(K.rect(-.27 + c, .27 + c, -.30, .24), .07, 3) for c in (-.75, .75)], back=.01)], 0, .53, 2.31)
        for c in (-.75, .75): out += at(self.port_wall(.5, .72, .72, GREY if c < 0 else PEARL), c, .50, 2.50)
        if self.level > 2: out += [self.k.block((2.22, .74, .16), (0, .50, 2.42), STEEL if s > 0 else PRIMER)]     # (from far off, in place of both ports' frames)
        out += at(self.vent(.44, .50, 7), 0, .53, 2.40) + at(self.bolts([(x, y * .36) for x in (-1.42, -.32, .32, 1.42) for y in (-1, 1)], .0, .020), 0, .53, 2.40) + [self.k.block((3.2, .09, .16), (0, 1.0, 2.36), GUN, .02)] + at(self.mark("live", .30), 1.32, .53, 2.402)
        z, y = 2.18, self.HEART[1]; beam = K.soft([(-.36, .98), (.36, .98), (.30, 1.7), (.44, 2.14), (.44, 3.10), (.30, 3.54), (.36, 4.1), (-.36, 4.1), (-.30, 3.54), (-.44, 3.10), (-.44, 2.14), (-.30, 1.7)], .05, 3); k = -s * self.HEART[2]
        out += [self.k.plate([(a + k, b) for a, b in beam], z - .14, z + .10, IRON, .03, back=.03), self.k.plate([(a * .74 + k, b) for a, b in K._shift(beam, .06)], z + .09, z + .125, GUN, .012)] + at([self.k.turned([(0, -.22), (.27, -.22), (.27, .10), (.52, .10), (.52, .16), (.47, .20), (.40, .20), (.40, .28), (0, .28)], STEEL, steps=56)] + self.k.fins(.2, .43, .20, .29, 4, IRON) + [self.k.turned([(.42, .16), (.485, .16), (.485, .206), (.42, .206)], FLOW, steps=56), self.k.turned([(0, .27), (.25, .27), (.25, .295), (.18, .318), (0, .318)], ORANGE if s > 0 else PEARL, steps=40)] + [t for i in range(10) for t in K.moved(self.k.hex_bolt(.445, 0, .20, .017), turn("z", 36 * i + 18))], k, y, z)
        for b in (1.35, 1.95, 3.30, 3.85): out += at(self.bolts([(x * .20, 0) for x in (-1, 1)], .125, .022), k, b, z)
        out += at(self.mark("tag2" if s > 0 else "tag5", .16), k, 1.62, z + .127) + at(self.k.decal("moving", .26), k, 3.55, z + .127)
        return out + self.cable((k + .30, 1.5, z + .14), (1.62, 1.12, z + .10), .16, .034, away=(0, 0, .06)) + self.cable((k - .28, 3.72, z + .14), (-1.70, 3.35, z + .10), .24, .030, RUBBER, away=(0, 0, .05)) + self.pipe([(k - .20, 1.24, z + .11), (k - .20, 1.24, z + .22), (-1.0, 1.24, z + .22), (-1.0, 1.02, z + .22)], .030, COPPER, .08, False)

    def back_skin(self):
        """Closed: the big port in the middle, a transformer with its fins over it, feeds on both sides."""
        out = [self.k.plate(K.rect(-1.86, 1.86, .10, 4.90), -.02, .10, IRON, .02, [K.soft(K.rect(-.80, .80, self.HEART[1] - .92, self.HEART[1] + .68), .2, 3)], back=.02).moved(None, (0, 0, 2.0))] + at(self.port_wall(1.5, 2.02, 2.02, STEEL, .42), 0, 2.50, 2.50)
        for s in (-1, 1):
            for k, (y0, y1, m) in enumerate(((.20, 1.30, STEEL), (1.42, 2.62, PRIMER if s < 0 else GREY), (2.74, 3.80, STEEL))): out += at([self.k.plate(K.soft(K.rect(-.31, .31, -(y1 - y0) / 2, (y1 - y0) / 2), .05, 2), 0, .10, m, .018)] + self.bolts(rim(.52, y1 - y0 - .14, 2, 4), .10, .017) + (at(self.vent(.34, .5, 7), 0, 0, .10) if k == 1 else self.k.decal("hatch", .44, .34, 0, -.1, .1015)), s * 1.44, (y0 + y1) / 2, 2.10)
            out += self.pipe([(s * .70, .30, 2.24), (s * .70, .98, 2.24), (s * .70, 1.30, 2.24)], .075, STEEL if s > 0 else COPPER, .2) + self.pipe([(s * .38, .16, 2.30), (s * .38, 1.0, 2.30), (s * .38, 1.0, 2.05)], .055, COPPER, .15)
        out += [t for i in range(17) for t in self.box((.035, .72, .30), (-1.04 + .13 * i, 4.16, 2.26), GUN)] + [self.k.block((2.3, .09, .36), (0, y, 2.24), IRON, .015) for y in (3.80, 4.52)] + at(self.mark("feed", .62), .0, .86, 2.105) + at(self.mark("plate", .34), 1.44, .98, 2.202) + at(self.mark("tape", .40, angle=-7), -1.44, 3.52, 2.203)
        for i in range(3): out += at(up(self.insulator(.40, .095, 5)), -.42 + .42 * i, 4.56, 2.26)
        return out + self.busbar([(-.52, 4.97, 2.26), (.52, 4.97, 2.26)], .08, .02)

    def inner_back(self):
        """What is seen behind the ball through the window: a dark dish of coils, ribs, cables."""
        out = [self.k.plate(K.rect(-1.80, 1.80, 1.0, 4.1), -1.98, -1.92, BLACK, .01)] + at([self.k.shell(1.30, 1.52, 0, .16, IRON, bevel=.03, steps=72), self.k.shell(1.275, 1.31, .02, .12, FLOW, bevel=.004, steps=72)] + self.k.coil(1.18, 0, .10, .05), 0, self.HEART[1], -1.92) + at([t for i in range(12) for t in K.moved([self.k.block((.36, .10, .10), (1.42, 0, .17), STEEL, .012)] + self.bolts([(1.42, 0)], .22, .020), turn("z", 30 * i))] + [self.k.turned([(0, 0), (.62, 0), (.56, .16), (.30, .22), (0, .22)], GUN, steps=48)] + [t for i in range(6) for t in K.moved([self.k.block((.55, .07, .09), (.84, 0, .06), IRON, .012)], turn("z", 60 * i))], 0, self.HEART[1], -1.92)
        return out + [t for s in (-1, 1) for t in self.cable((s * 1.62, 3.95, -1.80), (s * 1.70, 1.15, -1.78), -.04, .045, away=(-s * .10, 0, .02)) + self.cable((s * 1.45, 3.95, -1.82), (s * 1.50, 1.12, -1.80), .02, .030, ORANGE, away=(-s * .06, 0, .04))]

    def crown(self):
        """The top: beams, the coil under a lid with fins that glow when it works, the upper pole piece."""
        out = [self.k.plate(K.soft(K.rect(-2.25, 2.25, -2.25, 2.25), .3, 2), 4.12, 4.20, IRON, .02, [K.circle(1.24, 56)], back=.01).moved(SIDES["+y"])] + up([self.k.shell(1.20, 1.38, 4.08, 4.18, STEEL, bevel=.015, steps=72), self.k.shell(1.175, 1.205, 4.10, 4.14, FLOW, bevel=.004, steps=72), self.k.turned([(0, 4.24), (1.8, 4.24), (1.8, 4.30), (0, 4.30)], BLACK, steps=72)]) + self.pole(-1, 4.24)
        out += up(self.k.coil(1.72, 4.30, 4.62, .08)) + up([self.k.shell(1.2, 1.80, 4.60, 4.70, GUN, bevel=.03, steps=72)]) + up(self.k.fins(.5, 1.12, 4.62, 4.90, 5, HOT)) + up([self.k.turned([(0, 4.6), (.60, 4.6), (.60, 4.90), (.50, 4.97), (0, 4.97)], STEEL, steps=48)])
        out += [t for i in range(8) for t in spun([self.k.block((.16, .16, .90), (0, 4.80, 1.30), GUN, .03), self.k.block((.09, .03, .62), (0, 4.885, 1.30), STEEL, .008)] + up(self.k.hex_bolt(0, 0, 0, .026), 0, 4.90, 1.62), 45 * i)]
        for i in range(4):
            beam = [self.k.plate(K.soft([(-1.62, 4.16), (1.62, 4.16), (1.62, 4.86), (1.02, 4.86), (.90, 4.74), (-.90, 4.74), (-1.02, 4.86), (-1.62, 4.86)], .03, 2), 2.18, 2.38, (GUN, STEEL, GUN, STEEL)[i], .025, back=.02)] + at(self.bolts([(x, y) for x in (-1.45, -1.12, 1.12, 1.45) for y in (4.26, 4.72)], 2.38, .022), 0, 0, 0)
            out += spun(beam, 90 * i) if i != 2 else []
        out += at([self.k.plate(K.soft(K.rect(-.46, .46, -.20, .20), .04, 2), 0, .03, PRIMER, .010)] + self.mark("article", .62, 0, .07, .0315) + self.mark("runs", .74, 0, -.09, .0315), 0, 4.44, 2.38) + at([self.k.block((.52, .10, .04), (s * .78, 4.45, 2.395), FLOW, .01) for s in (-1, 1)], 0, 0, 0)
        return out + spun(at(self.mark("hum", .72), 0, 4.46, 2.3815), 90) + spun(at(self.mark("never", .86), 0, 4.46, 2.3815), -90)

    def heart(self):
        """The ball of glass itself, which the shader fills."""
        return at(self.ball_of_light(self.BALL) + self.upright([(0, -.55), (.36, -.42), (.55, 0), (.36, .42), (0, .55)], GUN, 14), *self.HEART)     # (what is left inside when the glass is gone)

    @classmethod
    def arcs(cls):
        """Where lightning jumps: from the tip of each electrode to the ball."""
        out = []
        for i in range(4):
            for s in (-1, 1):
                way = np.array((0, -s * .84, -2.42)); tip = turn("y", 45 + 90 * i) @ (np.array((0, cls.HEART[1] + s * 1.02, 2.86)) + way / np.linalg.norm(way) * 1.28); out.append((tip, cls.on_heart(tip, cls.BALL)))
        return out

    # ------------------------------------------------ what turns, each round its own zero, which is the heart
    def ring(self, number):
        """The three rings of the gimbal, the outer one first. Its axles lie along x."""
        r0, r1, high, paint, packs, axle = ((1.27, 1.42, .23, GREY, 8, 1.98), (1.12, 1.235, .17, GUN, 6, 1.30), (.995, 1.085, .12, STEEL, 6, 1.14))[number]
        return self.part(self.gimbal(r0, r1, high, paint, packs, trunnion=axle)) if self.level < 3 else self.part([K.turned([(r0, -high / 2), (r1, -high / 2), (r1, high / 2), (r0, high / 2)], paint, steps=(12, 8)[self.level - 3])])

    def cap(self):
        """One of the two caps on the ball, its pole up, with the dark eye of a gyroscope in it."""
        if self.level > 2: return self.part(up([K.turned([(0, .74), (.53, .74), (.33, .87), (0, .87)], PEARL, steps=8)]))
        r0, r1, a = self.BALL + .012, self.BALL + .085, 55; lat = lambda r, d: (r * math.cos(math.radians(d)), r * math.sin(math.radians(d)))
        c = [self.k.turned([lat(r0, a), lat(r1 - .02, a), lat(r1, a + 2)] + [lat(r1, d) for d in range(a + 5, 69, 4)] + [lat(r1 - .012, 69), lat(r0, 69)], PEARL, steps=72, worn=(1,)), self.k.turned([lat(r1 - .004, a + 3), lat(r1 + .006, a + 3.3), lat(r1 + .006, a + 4.4), lat(r1 - .004, a + 4.7)], BLACK, steps=72)]
        c += at(self.eye(.285, .09), 0, 0, lat(r1, 70)[1] + .012) + [t for i in range(6) for t in K.moved(facing([self.k.plate(K.soft(K.rect(-.085, .085, -.055, .055), .015, 1), -.01, .014, GREY, .006)] + self.bolts([(x * .055, 0) for x in (-1, 1)], .014, .010), (*lat(1, a + 9)[:1], 0, lat(1, a + 9)[1]), (lat(r1, a + 9)[0], 0, lat(r1, a + 9)[1])), turn("z", 60 * i))]
        return self.part(up(c))

    def ribs(self):
        """The four thin ribs between the caps, long enough for the caps to come apart on them."""
        r = (self.BALL + .085) * .985; return self.part([t for i in range(4) for t in spun([self.k.tube([(0, r * math.sin(math.radians(d)), r * math.cos(math.radians(d))) for d in range(-65, 66, 10)], .013, CHROME, 8)], 90 * i)])
