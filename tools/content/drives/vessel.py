"""THE VESSEL: an armoured ball that must never be opened, held by four clamps under a corona ring. While it runs its plates lift off and the light gets
out, through the globe of glass that is under them: the clamps pull those before them by their rods, the others are pushed by telescopes. 5 x 7.5 x 5 m."""
import math
import numpy as np
import kit as K
from kit import BLACK, BRUSHED, CHROME, COPPER, GREY, GUN, IRON, OLIVE, ORANGE, PEARL, RING, STEEL
from solids import turn
from station_kit import FLOW, PRIMER, Machine, at, facing, octo, on_ball, rim, spun, up


class Vessel(Machine):
    SIZE, HEART, BALL, ARMOUR = (5, 7.5, 5), (0, 3.72, .10), 1.18, 1.58
    GLASS = 1.385                                     # the globe: outside the ribs that hold it, inside the armour when that is shut

    RIM = .865                                        # and how far the window's rim reaches from its middle

    LAT, HOLD, ARM = 21, 9, 2.60                      # where the middle of a plate is, where a rod holds it, and how far out the arm is that the rod slides in
    PLATES = (                                        # name; paint, what is written on it, whether it has a slot of light; how far it lifts; where: above (1) or below (-1) the middle, and at which eighth. (Those at odd ones are before a clamp.)
        ("PlateVesper", (GREY, ("vesper_out", .52)), .40, ((1, 1),)), ("PlateHalberd", (OLIVE, ("halberd_out", .52), True), .45, ((1, 2),)), ("PlateKarrow", (ORANGE, ("karrow_out", .52)), .43, ((1, 5),)), ("PlateSeven", (GREY, ("seven_red", .34)), .47, ((1, 7),)),
        ("PlateTony", (GREY, ("tony", .50, 0, 0, 0, 180), True), .47, ((-1, 1),)), ("PlateRuns", (PEARL, ("runs", .56, 0, 0, 0, 180), True), .40, ((-1, 3),)), ("PlateFused", (PEARL, ("fused", .40, 0, 0, 0, 180), True), .45, ((-1, 5),)), ("PlatePulls", (OLIVE, ("pulls", .56, 0, 0, 0, 180), True), .43, ((-1, 7),)),
        ("PlatePearl", (PEARL, None, True), .43, ((1, 3),)), ("PlateWhite", (PEARL, None, True), .43, ((1, 6),)), ("PlateGrey", (GREY,), .42, ((1, 4), (-1, 4), (-1, 6))), ("PlateOrange", (ORANGE,), .46, ((-1, 2),)))

    def still(self): return self.foot() + [t for i in range(4) for t in at(spun(self.clamp(i), 90 * i + 45), 0, 0, self.HEART[2])] + at(self.core_frame() + self.glazing() + self.ball_of_light(self.BALL), *self.HEART) + self.mast() + spun(self.spine(), 180)

    @classmethod
    def arcs(cls):
        """Where lightning jumps: from the tip of each electrode in between the plates to the glass, and from the corona ring down to the clamps."""
        way = np.array((0, -.62, -.78)); out = []
        for i in range(4):
            round_, off = turn("y", 45 + 90 * i), np.array((0, 0, cls.HEART[2])); tip = off + round_ @ (np.array((0, 5.36, 1.95)) + way / np.linalg.norm(way) * .86); out += [(tip, cls.on_heart(tip, cls.GLASS))] * 2 + [(round_ @ np.array((0, 6.94, 1.28)), off + round_ @ np.array((0, 5.52, 2.12)))]
        return out

    # ------------------------------------------------ the armour: what moves. Built round the ball's middle; each part's own x points out of the ball, its zero lies on it
    def plate(self, paint, name=None, lamp=False, clamped=True, beside=0):
        """One plate, as all of them are shaped: a thick inner tray, the plate, a raised field on it, bolts, a handle or a slot of light, and what it is held by. name: what is
        written on it. beside: the window's rim is at that side of it (-1, 1), so it is cut round there, and what is fixed on it keeps clear."""
        lat0, lat1, lon0, lon1, R = 2.8, 39.2, -21.6, 21.6, self.ARMOUR; a, dl, dn = (lat0 + lat1) / 2, lat1 - lat0, lon1 - lon0; way = 1 if beside <= 0 else -1
        clear = lambda more: {"hole": (45 * beside, self.RIM + .045 + more), "fine": 2.6} if beside else {}; field = sorted((way * (lon0 + dn * .16), way * (lon1 - dn * .30)))
        out = (self.patch(R - .16, R - .03, lat0 + 1, lat1 - 1, lon0 + 1.2, lon1 - 1.2, IRON, .02, cut=3, **clear(.035)) + self.patch(R - .04, R + .04, lat0, lat1, lon0, lon1, paint, .022, cut=4.5, **clear(0))
               + self.patch(R + .035, R + .062, lat0 + dl * .20, lat1 - dl * .20, *field, paint, .010, cut=3, **clear(.11)))
        for x in (-1, 1):
            for y in (-1, 1): out += on_ball(x * (9 if x == beside and y < 0 else dn * .41), a + y * dl * .37, R + .04, self.k.hex_bolt(0, 0, 0, .026, sunk=True))
        slot = [self.k.block((.055, .34, .02), (0, 0, 0), FLOW, .006), self.k.plate(K.soft(K.rect(-.055, .055, -.21, .21), .02, 2), -.004, .012, BLACK, .003, [K.rect(-.03, .03, -.17, .17)])]
        out += on_ball(way * dn * .31, a, R + .042, slot if lamp else [self.k.tube(K.smooth([(0, -.11, 0), (0, -.11, .07), (0, .11, .07), (0, .11, 0)], .03), .016, STEEL, 12)] + [self.k.block((.06, .06, .02), (0, y, 0), IRON, .008) for y in (-.11, .11)])
        if name and beside: name = (name[0], name[1] * .9, *name[2:])
        return self._armour(out + (on_ball(-way * (1 if beside else dn * .07), a, R + .066, self.mark(*name)) if name else []) + (self.rod() if clamped else self.pin()), 0, a)

    @classmethod
    def line(cls, way=1):
        """The line a rod slides on, seen from the ball's middle with its clamp ahead (+z): where it holds the plate, which way, and how far from there the arm is. way -1: below the middle."""
        a, b = math.radians(cls.HOLD * way), math.radians(cls.LAT * way); foot, n = (cls.ARMOUR + .04) * np.array((0, math.sin(a), math.cos(a))), np.array((0, math.sin(b), math.cos(b))); return foot, n, (cls.ARM - foot[2]) / n[2]

    def rod(self):
        """What a clamp holds a plate by: it is bolted to the plate, slides through the clamp's sleeve as the plate lifts, and comes out behind it."""
        foot, n, far = self.line(); bolts = [t for i in range(4) for t in K.moved(self.k.hex_bolt(.105, 0, .03, .016), turn("z", 90 * i + 45))]
        out = on_ball(0, self.HOLD, self.ARMOUR + .035, [self.k.turned([(0, 0), (.14, 0), (.14, .03), (0, .03)], STEEL, steps=32)] + bolts)
        return out + facing([self.k.turned([(0, -.02), (.085, -.02), (.085, .09), (.070, .13), (0, .13)], IRON, steps=28), self.k.turned([(0, .12), (.052, .12), (.052, far + .15), (0, far + .15)], CHROME, steps=24)]
                            + [self.k.turned([(.050, z), (.0545, z), (.0545, z + .018), (.050, z + .018)], BLACK, steps=24) for z in (.24, .32, .40)] + [self.k.turned([(0, far + .125), (.092, far + .125), (.092, far + .165), (.074, far + .185), (0, far + .185)], ORANGE, steps=28)], n, foot)

    def pin(self):
        """The last step of the telescope that pushes a plate which has no clamp before it."""
        return on_ball(0, self.LAT, 0, [self.k.turned([(0, 1.22), (.046, 1.22), (.046, 1.43), (0, 1.43)], CHROME, steps=20)])

    def slide(self):
        """Its middle step, which goes half as far. Shut it is hidden in the plate."""
        return self._armour(on_ball(0, self.LAT, 0, [self.k.turned([(0, 1.19), (.074, 1.19), (.074, 1.57), (0, 1.57)], STEEL, steps=24), self.k.turned([(.050, 1.55), (.092, 1.55), (.092, 1.60), (.050, 1.60)], COPPER, steps=24)]), 0, self.LAT)

    def front(self):
        """The front plate, which carries the window."""
        R, side = self.ARMOUR, lambda a, b: self.patch(self.ARMOUR - .16, self.ARMOUR - .02, -38, 38, a, b, IRON, .02); out = side(-23.2, -21.4) + side(21.4, 23.2)
        out += at([self.k.turned([(.60, -.30), (.84, -.30), (.86, -.10), (.82, .02), (.74, .08), (.64, .08), (.60, .04)], STEEL, steps=80, worn=(2, 3)), self.k.turned([(.575, -.30), (.61, -.30), (.61, .02), (.575, -.02)], BLACK, steps=80)] + [self.k.turned([(.585, -.03), (.60, -.03), (.60, .01), (.585, -.005)], RING, start=90 * i + 12, end=90 * i + 78, steps=80) for i in range(4)], 0, 0, R)
        out += at([t for i in range(8) for t in K.moved([self.k.block((.12, .17, .10), (.80, 0, .05), IRON, .02)] + self.bolts([(.80, 0)], .10, .030), turn("z", 45 * i + 22.5))] + [t for i in range(16) for t in K.moved(self.k.hex_bolt(.69, 0, .08, .018), turn("z", 22.5 * i))], 0, 0, R)
        for s in (-1, 1): out += self.patch(R - .14, R - .09, *sorted((s * 27, s * 39)), -19, 19, IRON, .012) + self.patch(R - .10, R + .03, *sorted((s * 29.5, s * 40)), -21, 21, PEARL if s > 0 else GREY, .022, cut=3, hole=(0, self.RIM + .012), fine=2.6)
        return self._armour(out, 0, 0)

    def cap(self):
        """The cap over a pole: six sectors."""
        R = self.ARMOUR
        if self.level > 2: return self._armour(up([K.turned([(.74, 1.25), (1.18, 1.06), (.74, 1.42)], GUN, steps=8)]), 0, 90)
        return self._armour([t for i in range(6) for t in self.patch(R - .14, R + .02, 42, 60, 60 * i - 29, 60 * i + 29, GUN if i % 2 else STEEL, .022, cut=3) + on_ball(60 * i, 51, R + .02, self.k.hex_bolt(0, 0, 0, .04, sunk=True) + self.k.decal("dash_orange", .20, .03, .28, 0, .003))], 0, 90)

    def _armour(self, solids, lon, lat):
        """What was built over that spot of the ball, seen from there."""
        out, along = self.facing_out(lon, lat); return self.part(solids, out * self.ARMOUR, np.stack((out, np.cross(along, out), along)))

    @staticmethod
    def facing_out(lon, lat):
        """Two of a plate's own three ways: out of the ball, and to the side."""
        a, b = math.radians(lon), math.radians(lat); return np.array((math.sin(a) * math.cos(b), math.sin(b), math.cos(a) * math.cos(b))), np.array((math.cos(a), 0, -math.sin(a)))

    # ------------------------------------------------ what stands still
    def core_frame(self):
        """What stays when the armour lifts: ribs round the ball, straps between them with the feet of the telescopes, and the collars at its poles."""
        r = self.BALL + .10; out = [t for i in range(8) for t in spun([self.k.sweep([(0, r * math.sin(math.radians(d)), r * math.cos(math.radians(d))) for d in range(-68, 69, 8)], [(0, math.sin(math.radians(d)), math.cos(math.radians(d))) for d in range(-68, 69, 8)], .075, .06, IRON, .01)] + [t for d in (-44, -22, 22, 44) for t in on_ball(0, d, r + .06, [self.k.block((.11, .09, .035), (0, 0, .01), STEEL, .008)] + self.bolts([(0, 0)], .027, .015))] + [t for d in (-33, 33) for t in on_ball(0, d, r + .06, [self.k.turned([(0, 0), (.045, 0), (.045, .11), (0, .11)], CHROME, steps=20)])], 45 * i + 22.5) if i not in (0, 7)]
        for i in (2, 4, 6):
            for s in (-1, 1): out += spun(self.patch(1.25, 1.325, *sorted((s * 17.5, s * 24.5)), -24, 24, IRON, .012, cut=1) + on_ball(0, s * self.LAT, 0, [self.k.turned([(0, 1.30), (.125, 1.30), (.125, 1.37), (.104, 1.39), (.104, 1.49), (0, 1.49)], GUN, steps=28), self.k.turned([(.100, 1.42), (.112, 1.42), (.112, 1.44), (.100, 1.44)], FLOW, steps=28)]), 45 * i)
        for s in (-1, 1): out += self.upright([(.38, s * 1.10), (.62, s * 1.10), (.62, s * 1.66), (.38, s * 1.66)][::s], IRON, 48) + self.upright([(.60, s * 1.30), (.66, s * 1.30), (.66, s * 1.36), (.60, s * 1.36)][::s], FLOW, 48) + self.upright([(.60, s * 1.44), (.70, s * 1.44), (.70, s * 1.62), (.60, s * 1.62)][::s], STEEL, 48)
        return out

    def glazing(self):
        """The globe of glass between the ball of light and the armour: a steel band over each rib, a belt round the middle, a seal where a telescope comes through it, a rim round the window."""
        r = self.GLASS; out = self.globe(r, 64)
        seal = lambda wide: [self.k.turned([(wide, r - .025), (wide + .034, r - .025), (wide + .034, r + .012), (wide + .022, r + .018), (wide, r + .018)], BLACK, steps=32), self.k.turned([(wide + .032, r - .025), (wide + .056, r - .025), (wide + .056, r + .006), (wide + .032, r + .010)], STEEL, steps=32)]
        for i in range(8):
            if i not in (0, 7): out += spun(self.patch(r - .02, r + .012, -63, 63, -1.15, 1.15, STEEL, .004), 45 * i + 22.5)
        for i in range(1, 8): out += [t for x in (-14, 0, 14) for t in spun(on_ball(x, 0, r + .010, self.k.hex_bolt(0, 0, 0, .013)), 45 * i)] + spun(self.patch(r - .02, r + .012, -1.15, 1.15, -21.4, 21.4, STEEL, .004), 45 * i)
        for i in (2, 4, 6): out += [t for s in (-1, 1) for t in spun(on_ball(0, s * self.LAT, 0, seal(.104)), 45 * i)]
        return out

    def foot(self):
        """The base: a stepped octagon, ports left and right, capacitors in front, feet at its corners."""
        out = up([self.k.plate(octo(2.18, .72), .10, 1.62, BLACK, .02), self.k.plate(octo(2.34, .80), 0, .16, IRON, .03), self.k.plate(octo(2.30, .80), 1.52, 1.72, GUN, .04, back=.02), self.k.plate(octo(1.72, .6), 1.72, 1.86, STEEL, .03), self.k.shell(1.24, 1.42, 1.86, 1.96, IRON, bevel=.02, steps=72), self.k.shell(1.20, 1.235, 1.86, 1.94, FLOW, bevel=.004, steps=72)]) + up(self.k.fins(.6, 1.12, 1.84, 2.0, 3, COPPER))
        for i in range(4):   # corners: a buttress with its foot and jack
            b = [self.k.plate(K.soft([(-.46, 0), (.46, 0), (.46, 1.30), (.34, 1.60), (-.34, 1.60), (-.46, 1.30)], .05, 2), 2.36, 2.62, IRON, .03), self.k.plate(K.soft(K.rect(-.34, .34, .30, 1.22), .05, 2), 2.61, 2.66, (STEEL, PRIMER, STEEL, GREY)[i], .014)] + self.bolts([(x * .28, y) for x in (-1, 1) for y in (.36, .76, 1.16)], 2.66, .020) + at(self.k.decal("slots", .34, .20), 0, .98, 2.6615) + at(self.k.decal("hatch", .40, .28), 0, .56, 2.6615)
            out += spun(b + at(self.anchor(.62, .62), 0, 0, 2.88) + [self.k.block((.30, .16, .5), (0, .18, 2.80), IRON, .03)], 90 * i + 45)
        # front: capacitors and the one panel
        f = [self.k.plate(K.rect(-1.36, 1.36, .18, 1.52), 2.16, 2.26, STEEL, .02, [K.soft(K.rect(-1.16, .52, .34, 1.36), .08, 3)]), self.k.plate(K.soft(K.rect(-1.22, .58, .28, 1.42), .10, 3), 2.25, 2.31, IRON, .014, [K.soft(K.rect(-1.13, .49, .37, 1.33), .07, 3)]), self.k.block((1.9, .06, .5), (-.32, .36, 2.02), IRON, .01)] + self.bolts([(x, y) for x in (-1.175, -.74, -.32, .10, .535) for y in (.325, 1.375)], 2.31, .017)
        f += [t for i in range(7) for t in at(up(self.capacitor(.72, .10)), -1.01 + .23 * i, .39, 2.12)] + self.busbar([(-1.1, 1.27, 2.12), (.46, 1.27, 2.12)], .06, .016) + [self.k.tube([(-1.17, y, 2.33), (.53, y, 2.33)], .014, CHROME, 10) for y in (.60, 1.04)]
        f += at([self.k.plate(K.soft(K.rect(-.32, .32, -.58, .58), .05, 2), 0, .05, ORANGE, .014)] + self.bolts([(x * .27, y * .53) for x in (-1, 1) for y in (-1, 1)], .05, .018) + self.mark("karrow_out", .5, 0, -.42, .0515), .96, .85, 2.26) + at(self.panel(.27), .96, .98, 2.18)
        out += f
        for s in (-1, 1): out += spun(at(self.port_wall(1.5, 1.70, 1.54, STEEL if s > 0 else PRIMER, .30), 0, 1.00, 2.50) + at(self.bolts([(x * 1.02, y) for x in (-1, 1) for y in (.4, .9, 1.4)], 2.18, .022)), 90 * s) + spun(at(self.mark("live", .30), 1.13, 1.18, 2.19) + at(self.k.decal("mesh", .34, .24), -1.13, 1.16, 2.19), 90 * s)
        return out + at(self.mark("chevron", 1.0), -.62, 1.62, 2.3015) + at(self.mark("chevron", 1.0), .42, 1.62, 2.3015)

    def clamp(self, i):
        """From the base up and round the ball: two cheeks, and the sleeves in which the rods of two plates slide. Seen from the side in the plane of radius and height."""
        y = self.HEART[1]; arm = K.soft([(1.70, 1.60, .02), (2.92, 1.60, .02), (2.98, 2.2, .1), (2.80, 2.9, .2), (2.74, 3.72, .3), (2.80, 4.6, .3), (2.52, 5.36, .15), (1.96, 5.66, .06), (1.82, 5.44, .06), (2.28, 5.02, .15), (2.46, 4.5, .2), (2.42, 3.72, .3), (2.48, 2.9, .2), (2.34, 2.36, .15), (1.78, 2.02, .06)], .05, 4)
        side = np.array(((0, 0, 1), (0, 1, 0), (-1, 0, 0)), float).T; lay = lambda parts, x=0: K.moved(parts, side, (x, 0, 0)); paint = (GREY, STEEL, PRIMER, GREY)[i]; out = []
        slot = lambda r0, h0, r1, h1, w: K.soft([(r0 - w, h0), (r0 + w, h0), (r1 + w, h1), (r1 - w, h1)], .03, 3); holes = [slot(2.665, 2.72, 2.60, 3.36, .055), slot(2.585, 3.58, 2.60, 4.22, .055), slot(2.62, 4.42, 2.50, 4.98, .050), K.circle(.15, 24, (2.62, 1.98))]
        for s in (-1, 1):
            out += lay([self.k.plate(arm, -.045, .045, IRON, .016, holes, back=.016)], s * .175) + lay([self.k.plate(p, .040 if s < 0 else -.066, .066 if s < 0 else -.040, m, .008, back=.008) for p, m in ((K.soft([(1.80, 1.68), (2.40, 1.68), (2.36, 1.98), (2.30, 2.14), (1.86, 1.96)], .03, 2), paint), (K.soft([(2.80, 1.68), (2.90, 1.68), (2.92, 2.16), (2.80, 2.56), (2.74, 2.56), (2.80, 2.16)], .02, 2), STEEL), (K.soft([(2.46, 5.04), (2.60, 5.06), (2.46, 5.30), (1.99, 5.57), (1.92, 5.46), (2.32, 5.18)], .03, 2), ORANGE if i == 1 else paint))], s * .175)
            out += lay(at(K.moved([self.k.turned([(.150, -.06), (.185, -.06), (.185, .06), (.150, .06)], STEEL, steps=32)], None), 2.62, 1.98, 0), s * .175)
        out += [self.k.block((.27, .10, .10), (0, h, r), IRON, .02) for r, h in ((2.60, 3.47), (2.60, 4.32))]
        for r, h in ((2.10, 1.84), (2.72, 2.50), (2.60, 3.47), (2.60, 4.32), (2.40, 5.16), (2.02, 5.50)): out += [self.k.tube([(-.25, h, r), (.25, h, r)], .050, STEEL, 16)] + [t for s in (-1, 1) for t in at(K.moved(self.k.hex_bolt(0, 0, 0, .040), turn("y", 90 * s)), s * .245, h, r)]
        for d in (-1, 1):   # the sleeves, open at both ends
            foot, n, far = self.line(d); bore = lambda r, z0, z1, c, m: self.k.turned([(.058, z0), (r, z0), (r, z1 - c), (r - c, z1), (.058, z1), (.058, z0)], m, steps=28)
            out += facing([bore(.128, -.30, .115, .02, ORANGE if d > 0 else IRON), bore(.100, -.36, -.29, .0, STEEL), self.k.turned([(.12, -.10), (.136, -.10), (.136, -.06), (.12, -.06)], FLOW, steps=28)], n, (0, y + foot[1] + n[1] * far, foot[2] + n[2] * far))
        out += [self.k.block((.20, .50, .16), (0, 5.42, 1.92), IRON, .03)] + facing(self.electrode(.86, .125), (0, -.62, -.78), (0, 5.36, 1.95))
        out += K.moved(self.bundle([(0, 1.9, 2.42), (0, 2.3, 2.62), (0, 3.1, 2.60), (0, 3.72, 2.56), (0, 4.5, 2.60), (0, 5.0, 2.46)], .024, 4, .055), None) + [self.k.block((.27, .04, .06), (0, h, r), STEEL, .008) for h, r in ((2.3, 2.62), (3.1, 2.60), (4.6, 2.59))]
        return out

    def mast(self):
        """On top: porcelain, busbars and the ring that keeps the voltage in, as long as it does."""
        y = 5.36; out = up([self.k.turned([(0, y), (.78, y), (.78, y + .10), (.66, y + .16), (0, y + .16)], STEEL, steps=56), self.k.turned([(.70, y + .02), (.795, y + .02), (.795, y + .05), (.70, y + .05)], FLOW, steps=56)]) + up(self.insulator(1.16, .30, 9), 0, y + .15) + [t for i in range(3) for t in spun(up(self.insulator(1.06, .105, 9), 0, y + .15, .56), 120 * i + 60)]
        top = y + 1.34; out += up(self.torus(1.10, .20, BRUSHED, 96, 24) + self.torus(.60, .09, CHROME, 72, 16), 0, top + .36) + up([self.k.turned([(0, top - .06), (.66, top - .06), (.66, top + .02), (0, top + .02)], COPPER, steps=56), self.k.turned([(0, top), (.34, top), (.30, top + .34), (.20, top + .44), (0, top + .44)], STEEL, steps=48), self.k.turned([(0, top + .42), (.12, top + .42), (.10, top + .56), (0, top + .60)], CHROME, steps=24)])
        for i in range(6): out += spun([self.k.sweep(K.smooth([(0, top, .50), (0, top + .20, .74), (0, top + .30, .93)], .1, 5), (0, .8, -.6), .13, .035, STEEL, .008)] + at(up(self.k.hex_bolt(0, 0, 0, .026)), 0, top + .02, .56), 60 * i)
        return out

    def spine(self):
        """At the back: the tower that brings the power up, with a transformer, pipes and cables, and an arm over to the mast."""
        out = [self.k.plate(K.soft([(-.62, .16), (.62, .16), (.62, 5.2), (.40, 6.5), (-.40, 6.5), (-.62, 5.2)], .05, 2), 2.08, 2.30, IRON, .03, back=.03)]
        for k, (y0, y1, m) in enumerate(((1.80, 2.75, STEEL), (2.87, 3.85, OLIVE), (3.97, 5.05, PRIMER))): out += at([self.k.plate(K.soft(K.rect(-.50, .50, -(y1 - y0) / 2, (y1 - y0) / 2), .05, 2), 0, .06, m, .015)] + self.bolts(rim(.86, y1 - y0 - .12, 2, 3), .06, .018) + (at(self.vent(.60, .56, 7), 0, 0, .06) if k != 1 else self.mark("halberd_out", .66, 0, .22, .0615) + self.mark("plate", .36, 0, -.18, .0615)), 0, (y0 + y1) / 2, 2.30)
        for s in (-1, 1):
            out += [t for i in range(10) for t in self.box((.30, .035, .34), (s * .82, 2.0 + .15 * i, 2.18), GUN)] + [self.k.block((.06, 1.6, .30), (s * .68, 2.68, 2.18), IRON, .012)]
            out += self.pipe([(s * .82, 1.72, 2.10), (s * .82, 1.86, 2.10)], .07, STEEL, .1, False) + self.pipe([(s * .80, 3.55, 2.16), (s * .80, 5.0, 2.16), (s * .46, 5.6, 2.16), (s * .46, 6.2, 2.16)], .055, COPPER if s > 0 else STEEL, .25) + self.cable((s * .52, 6.05, 2.26), (s * 1.30, 1.70, 2.0), .10, .045, away=(s * .22, 0, .02)) + self.cable((s * .40, 6.2, 2.30), (s * 1.02, 1.70, 2.12), .05, .030, ORANGE, away=(s * .16, 0, .05))
        tip = 5.36 + 1.30; out += [self.k.sweep([(0, 6.36, 2.18), (0, 6.52, 1.9), (0, 6.60, 1.4), (0, tip - .02, .62)], (0, 1, .1), .30, .16, IRON, .02)] + at(up(self.insulator(.34, .10, 4, False)), 0, 6.30, 2.05) + [t for x in (-.07, .07) for t in self.busbar([(x, 6.58, 2.10), (x, 6.74, 1.80), (x, 6.80, 1.4), (x, 6.86, .66)], .05, .02)]
        return out + at(self.port_wall(1.5, 1.70, 1.54, GREY, .30), 0, 1.00, 2.50)
