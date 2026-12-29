"""THE CONTROL WALL: a long machine against a wall. The mirror in the middle, a lying drum behind the left window, pumps and fans behind the right one, a desk
to stand at all along it. 10 x 5 x 2.5 m. On standby (stations.py)."""
import math
import numpy as np
import kit as K
from fittings import Fittings
from kit import BLACK, BRAID, BRUSHED, CHROME, COPPER, GLASS, GREY, GUN, IRON, ORANGE, PEARL, RING, RUBBER, STEEL
from solids import turn
from station_kit import at, facing, rim, spun, up

FACE, MID, BAY = .30, 3.08, (1.72, 4.42, 1.98, 4.22)      # the face; the mirror's height; a window: x from, to, y from, to
PORT_Z = .25                                              # how far behind the middle the ports at its ends are


class Wall(Fittings):
    SIZE, HEART, REACH, MID = (10, 5, 2.5), (0, MID, 0), 5.0, MID
    EYE, RIM = 1.12, FACE + .20                           # the mirror: radius of its glass, the front of its rim
    DRUM = (-(BAY[0] + BAY[1]) / 2, 3.10, -.48)           # the middle of the lying drum
    WHEELS = tuple((BAY[0] + .90 + .92 * i, 3.66, -1.0) for i in range(2))

    def still(self): return self.hull() + self.header() + self.mouth() + self.turbine() + self.pumps() + self.works() + self.ends() + self.cladding() + self.dressing() + self.voltage() + self.coolant() + self.on_top() + self.at_back()

    def solids(self): return self.done(self.still()) + self.k.coarse(K.moved(K.lens(self.EYE, self.level, throat=.35, bulge=.22, ring=1.20), turn("y", 180), (0, MID - self.SIZE[1] / 2, -self.RIM)))   # (its ring is a gauge, no lamp whose light runs)

    # ------------------------------------------------ what moves, each round its own middle
    def drum(self): return self.part(K.moved(self.rotor(.64, 1.35), turn("y", 90)))
    def wheel(self): return self.part(self.fan_wheel(.40))

    # ------------------------------------------------ what stands still
    def hull(self):
        """The face with its two windows and the hole for the mirror, floor, ceiling, the columns at its ends."""
        x0, x1, y0, y1 = BAY; window = lambda s: K.soft(K.rect(*sorted((s * x0, s * x1)), y0, y1), .16, 4)
        face = K.soft([(-4.72, .10), (4.72, .10), (4.72, 4.62), (-4.72, 4.62)], .04, 2); eye = [(x, y + MID) for x, y in K.circle(1.30, 72)]
        out = [self.k.plate(face, FACE - .16, FACE, GREY, .02, [window(-1), window(1), eye]), self.k.block((9.6, .16, 1.4), (0, 4.66, -.5), IRON, .02), self.k.block((9.6, .14, 1.5), (0, .07, -.45), IRON, .02), self.k.block((9.6, .10, 1.3), (0, y0 - .10, -.52), IRON, .02)]
        out += [self.k.block((.14, 2.7, 1.3), (s * x, 3.1, -.52), IRON, .02) for s in (-1, 1) for x in (x0 - .16, x1 + .16)]
        for s in (-1, 1):
            out += [self.k.plate(K.soft(K.rect(-.21, .13, 0, 4.98) if s > 0 else K.rect(-.13, .21, 0, 4.98), .04, 2), -1.24, .52, IRON, .04).moved(None, (s * 4.67, 0, 0)), self.k.block((.22, 2.7, .05), (s * 4.68, 3.05, .53), GREY, .02), self.k.block((.05, 2.2, .02), (s * 4.68, 3.05, .56), RING, .006)] + at(self.anchor(.44, .44), s * 4.68, 0, .78)
            fx = s * (x0 + x1) / 2; w, h = x1 - x0, y1 - y0
            out += at([self.k.plate(K.soft(K.rect(-w / 2 - .09, w / 2 + .09, -h / 2 - .09, h / 2 + .09), .22, 4), 0, .06, IRON, .015, [K.soft(K.rect(-w / 2 + .02, w / 2 - .02, -h / 2 + .02, h / 2 - .02), .15, 4)], 2), self.k.plate(K.soft(K.rect(-w / 2 + .01, w / 2 - .01, -h / 2 + .01, h / 2 - .01), .15, 4), .012, .026, GLASS, .002)], fx, (y0 + y1) / 2, FACE)
            out += [t for a in range(6) for b in (-1, 1) for t in at(self.k.hex_bolt(0, 0, 0, .022), fx + (a - 2.5) * w / 5.4, (y0 + y1) / 2 + b * (h / 2 + .045), FACE + .06)]
            out += [self.k.block((w - .5, .05, .05), (fx, y1 - .05, z), K.GLOW, .01) for z in (.02, -.62)] + [self.k.block((w - .5, .05, .05), (fx, y0 + .02, -.95), K.GLOW, .01), self.k.block((w - .5, .04, .04), (fx, y0 + .02, -.15), RING, .01)]
        for s in (-1, 1):   # what fills the face between the windows and the eye
            out += [self.k.plate([(s * a, b) for a, b in ((1.62, 1.92), (1.62, 2.16), (1.26, 2.16), (.98, 1.92))][::s], FACE, FACE + .035, IRON, .01), self.k.plate([(s * a, b) for a, b in ((1.62, 4.30), (1.62, 4.04), (1.30, 4.04), (1.02, 4.30))][::s], FACE, FACE + .035, IRON, .01)] + at(self.k.decal("small2", .34), s * 1.40, 2.04, FACE + .037) + at(self.k.decal("slots", .22, .14), s * 1.45, 4.17, FACE + .037)
        return out

    def header(self):
        """The beam over it with the long display, and the pipes that lie on it."""
        out = [self.k.block((9.0, .50, .62), (0, 4.70, .06), IRON, .05), self.k.block((8.9, .05, .02), (0, 4.475, .375), RING, .005)] + at(self.display("banner", .30), 0, 4.72, .372)
        for s in (-1, 1): out += at(self.k.decal("mesh", .92, .26), s * 2.65, 4.72, .372) + at(self.k.decal("mesh", .92, .26), s * 3.70, 4.72, .372)
        for i, (r, m, z) in enumerate(((.085, STEEL, -.25), (.085, STEEL, -.50), (.055, COPPER, -.70))): out += [self.k.tube([(-4.9, 4.90 - .02 * i, z), (4.9, 4.90 - .02 * i, z)], r * .8, m, 16)]
        return out

    def mouth(self):
        """What stands round the mirror. (The mirror itself: glass.)"""
        out = at(self.rim_marks(1.12, 1.20, 36), 0, MID, FACE + .20) + at([self.k.shell(1.24, 1.50, 0, .045, IRON, bevel=.01)] + at(self.coil_ring(1.275, 1.50), 0, 0, .085), 0, MID, FACE)
        for i in range(4): out += at(K.moved([self.k.block((.40, .30, .20), (1.52, 0, .08), GREY, .04), self.k.block((.16, .14, .03), (1.56, 0, .19), ORANGE, .01)], turn("z", 90 * i + 45)), 0, MID, FACE)
        return out

    def coil_ring(self, r0, r1):
        """Round the eye: copper packs between clamps, as on the rings of the two test machines."""
        return self.gimbal(r0, r1, .16, IRON, 12, lamps=False)

    def turbine(self):
        """Left window: the bearings of the lying coil drum, which turns between them (drum)."""
        cx, cy, z = -(BAY[0] + BAY[1]) / 2, 3.10, -.48; out = []
        for s in (-1, 1): out += [self.k.plate(K.soft([(-.42, -1.05), (.42, -1.05), (.30, .20), (.16, .36), (-.16, .36), (-.30, .20)], .04, 2), -.07, .07, GREY, .02, back=.02).moved(turn("y", 90), (cx + s * 1.02, cy, z))] + K.moved([self.k.shell(.18, .28, -.10, .10, ORANGE)], turn("y", 90), (cx + s * 1.02, cy, z))
        for i in range(3): out += K.moved([self.k.shell(.80, .90, -.035, .035, STEEL, bevel=.01, start=-200, end=-50)], turn("y", 90), (cx + (i - 1) * .50, cy, z))
        return out + self.pipe([(cx - .5, 4.6, -.95), (cx - .5, 4.05, -.95), (cx + .7, 4.05, -.95), (cx + .7, 4.6, -.95)], .05, COPPER, .15, False)

    def voltage(self):
        """Left window: what feeds the turbine: porcelain, busbars, a row of capacitors, cables."""
        x0, x1 = -BAY[1], -BAY[0]; cx = (x0 + x1) / 2; y = BAY[2]; out = [self.k.block((x1 - x0 - .2, .07, .95), (cx, y + .02, -.55), GUN, .015)] + [t for i in range(9) for t in at(up(self.capacitor(.40, .066)), cx - .72 + .18 * i, y + .05, -.02 - .05)]
        out += self.busbar([(cx - .74, y + .545, -.07), (cx + .74, y + .545, -.07)], .04, .012) + [t for s in (-1, 1) for t in at(up(self.insulator(.46, .10, 5)), cx + s * 1.02, 3.50, -.48) + self.busbar([(cx + s * 1.02, 3.98, -.48), (cx + s * 1.02, 4.10, -.48), (cx + s * .55, 4.12, -.60), (cx + s * .30, 4.12, -1.0)], .07, .018, ups=(0, .2, 1))]
        for s in (-1, 1): out += K.moved(self.k.fins(.20, .36, -.03, .11, 4, STEEL) + self.bolts([(.25 * math.cos(math.radians(60 * i)), .25 * math.sin(math.radians(60 * i))) for i in range(6)], .12, .016), turn("y", 90 * s), (cx + s * 1.12, 3.10, -.48))
        out += self.cable((x0 + .12, 4.05, -.25), (cx - .92, 2.10, -.20), .10, .028, away=(-.06, 0, .05)) + self.cable((x0 + .20, 4.05, -.35), (cx - .80, 2.08, -.28), .06, .022, ORANGE, away=(-.02, 0, .06)) + at(self.mark("live", .26), cx + .99, 2.52, -.40 + .0) + [self.k.plate(K.soft(K.rect(-.62, .62, -.05, .05), .01, 1), 0, .02, GREY, .005).moved(None, (cx, y + .10, .055))] + self.k.decal("moving", .20, None, cx - .30, y + .10, .077)
        return out

    def pumps(self):
        """Right window: three pumps, two fans, whose wheels turn (wheel), and the coolant between them."""
        x0 = BAY[0]; out = [t for i in range(3) for t in at(self.pump(1.30, .23, PEARL if i == 1 else GREY), x0 + .48 + i * .86, BAY[2] - .06, -.42)]
        for i in range(3): out += self.pipe([(x0 + .48 + .86 * i, 3.20, -.42), (x0 + .48 + .86 * i, 3.72, -.42), (x0 + .48 + .86 * i, 3.72, -1.0)], .06, COPPER if i == 1 else STEEL, .16)
        out += [t for i in range(2) for t in at(self.fan_house(.40), x0 + .90 + .92 * i, 3.66, -.92)]
        return out + self.pipe([(x0 + .05, 2.24, -.12), (BAY[1] - .05, 2.24, -.12)], .055, STEEL, .1, False) + [t for i in range(3) for t in facing(self.flange(.055), (1, 0, 0), (x0 + .48 + .86 * i, 2.24, -.12))]

    def coolant(self):
        """Right window: valves, gauges, a filter, the pipes along the back."""
        x0 = BAY[0]; out = [self.k.tube(K.smooth([(x0 + .1, y, -1.02), (BAY[1] - .1, y, -1.02)], .05), r, m, 16) for y, r, m in ((2.75, .07, STEEL), (2.95, .05, COPPER), (3.12, .05, STEEL))] + [self.k.block((.05, .62, .09), (x, 2.93, -1.0), IRON, .01) for x in (x0 + .3, x0 + 1.2, x0 + 2.1)]
        for i in range(3): out += at(self.valve(.10), x0 + .48 + .86 * i, 2.24, .02) + at(self.gauge(.055, (.3, .7, .5)[i]), x0 + .70 + .86 * i, 2.40, -.10) + [self.k.tube([(x0 + .70 + .86 * i, 2.24, -.12), (x0 + .70 + .86 * i, 2.40, -.10)], .014, STEEL, 10)]
        out += at(up([self.k.turned([(0, 0), (.13, 0), (.15, .03), (.15, .10), (.12, .12), (.12, .62), (.15, .64), (.15, .72), (.10, .80), (0, .82)], BRUSHED, steps=32), self.k.turned([(.118, .22), (.128, .22), (.128, .52), (.118, .52)], ORANGE, steps=32)]), BAY[1] - .20, BAY[2] + .02, -.62)
        return out + [t for i in range(2) for t in self.cable((x0 + .48 + .86 * i, 3.18, -.20), (x0 + .60 + .86 * i, 4.15, -.45), -.02, .020, RUBBER if i else BRAID, away=(.05, 0, .06))]

    def works(self):
        """The one long desk, and what hangs under it."""
        out = []
        for x, pics, high in ((-3.03, ("power", "wave", "core"), .47), (0, ("gates", "link", "status"), .47), (3.03, ("core", "wave", "power"), .47)): out += at(self.desk(2.98, pics, True, True, True, PEARL, high), x, 0, FACE + .06)
        return out

    def ends(self):
        """Left and right: the port at the height of a corridor's middle, vents and a service cover over it, castings at the corners."""
        out = []
        for s in (-1, 1):
            side = lambda parts, y, z, deep=0: K.moved(parts, turn("y", 90 * s), (s * (5.0 - deep), y, z))
            out += side(self.port_wall(1.5, 1.54, 1.80, GREY, .22), 1.25, -PORT_Z) + side([self.k.plate(K.soft(K.rect(-.84, .84, -.92, .92), .06, 2), -.18, -.02, GREY, .02)] + at(self.vent(1.0, .60, 9), 0, -.42, -.02) + at([self.k.pillow(1.40, .62, 0, .035, .07, .014, PEARL, 3, 2)] + self.k.screws([(x * .62, y * .24) for x in (-1, 1) for y in (-1, 1)], .035, .024) + self.k.decal("inspect", .30, None, -.40, .04, .0365) + self.k.decal("warn_amber", .15, None, .40, .02, .0365) + at([self.k.tube(K.smooth([(-.09, 0, 0), (-.09, 0, .05), (.09, 0, .05), (.09, 0, 0)], .02), .010, STEEL, 10)], 0, -.17, .035), 0, .42, -.02) + self.bolts(rim(1.56, 1.72, 3, 4), -.02, .022), 3.20, -.375, .08)
            for y, h in ((.16, .32), (4.76, .46)):   # corner castings
                for z in (.36, -1.035): out += [self.k.block((.62, h, .42), (s * 4.66, y, z), GUN, .05, 2, corner=.06)] + side(self.bolts([(0, 0)], .012, .048) + [self.k.turned([(.065, .0), (.10, .0), (.10, .018), (.065, .018)], STEEL, steps=28)], y, z, .05)
                out += at(self.bolts([(-.18, 0), (.18, 0)], .0, .030) + [self.k.plate(K.soft(K.rect(-.09, .09, -h * .22, h * .22), .02, 2), 0, .012, STEEL, .004)], s * 4.70, y, .571)
            out += side([self.k.block((1.0, .30, .10), (0, 0, -.06), IRON, .02)] + self.k.decal("hazard", .90, .12, 0, 0, -.008), 4.72, -.345)
        return out

    def cladding(self):
        """The columns' fronts: plates, a grip, latches, a feed that runs up beside the light."""
        out = []
        for s in (-1, 1):
            x = s * 4.68; out += at([self.k.plate(K.soft(K.rect(-.19, .19, -.42, .42), .04, 2), 0, .045, ORANGE if s < 0 else GREY, .012)] + self.bolts([(a * .145, b * .36) for a in (-1, 1) for b in (-1, 1)], .045, .016) + at(self.k.grip(.46, .13, .045, .075), 0, .06) + self.k.decal("st1" if s < 0 else "st2", .07, None, 0, -.29, .047), x, .92, .52)
            out += at([t for b in (-.30, .30) for t in at(self.k.h_latch(.15, .0), 0, b)], x, 1.72 + .02, .555) + [self.k.tube([(x + d, 1.50, .565), (x + d, 4.40, .565)], .018, m, 12) for d, m in ((-.17, COPPER), (.17, COPPER))] + [self.k.block((.42, .05, .06), (x, y, .575), STEEL, .012) for y in (2.05, 2.75, 3.45, 4.15)] + [t for y in (2.05, 2.75, 3.45, 4.15) for t in self.bolts([(x - .115, y), (x + .115, y)], .605, .012)]
        return out

    def dressing(self, F=FACE):
        """The face itself: seams, bolts, small covers, pipes under the windows, gauges."""
        out = []
        for s in (-1, 1):
            out += self.pipes(s * 1.86, s * 4.30, 1.86, F, clamps=4)
            out += at(self.gauge(.085, .62 if s < 0 else .35), s * 1.50, 1.80, F) + at(self.gauge(.060, .4), s * 1.33, 1.86, F)
            for x, w, n in ((2.10, .50, "small1"), (2.75, .62, None), (3.42, .50, "small2"), (4.02, .50, None)): out += at([self.k.plate(K.soft(K.rect(-w / 2, w / 2, -.055, .055), .015, 1), 0, .014, PEARL if n is None else GREY, .005)] + self.bolts([(q * (w / 2 - .035), 0) for q in (-1, 1)], .014, .010) + (self.k.decal(n, w * .62, None, 0, 0, .0155) if n else self.k.decal("slots", .16, .075, 0, 0, .0155)), s * x, 4.37, F)
            # beside the windows, towards the eye: a stack of small things between dark plates
            q = s * 1.545; out += at([self.k.plate(K.soft(K.rect(-.075, .075, -.15, .15), .015, 1), 0, .03, BLACK, .008)] + [self.k.turned([(0, .03), (.022, .03), (.022, .045), (0, .05)], c, steps=16).moved(None, (0, y, 0)) for y, c in ((.09, RING), (.0, ORANGE), (-.09, BLACK))], q, 3.75, F) + at([self.k.plate(K.soft(K.rect(-.075, .075, -.19, .19), .015, 1), 0, .025, ORANGE, .008)] + self.bolts([(0, y) for y in (-.14, .14)], .025, .012) + self.k.decal("arrow", .11, None, 0, 0, .0265, 90), q, 2.42, F)
        return out

    def on_top(self):
        """What is fixed to the beam: handles, bolts, cooling ribs."""
        out = []
        for s in (-1, 1):
            out += [self.k.block((.34, .10, .05), (s * 1.90, 4.72, .395), GREY, .012)] + at([self.k.tube(K.smooth([(-.10, 0, 0), (-.10, 0, .06), (.10, 0, .06), (.10, 0, 0)], .025), .012, CHROME, 12)], s * 1.90, 4.72, .42)
            out += self.bolts([(s * x, y) for x in (1.38, 2.12, 3.18, 4.24) for y in (4.56, 4.88)], .370, .018)
            out += [t for i in range(14) for t in self.box((.03, .16, .52), (s * (2.0 + .16 * i), 4.99 - .07, -.62), GUN)]
        return out

    def at_back(self):
        """The back is a face of its own: the large port in the middle, service covers, the heat's way out, pipes and the power feed. All of it lies between 1.10 and 1.25 m behind the middle."""
        B = 1.178; s = .762; cover = lambda w, h, m, d=.032: [self.k.plate(K.soft(K.rect(-w / 2, w / 2, -h / 2, h / 2), .05, 2), -.01, d, m, .012)] + self.bolts(rim(w - .13, h - .13, max(2, round(w / .55)), max(2, round(h / .55))), d, .018)
        out = [self.k.plate(K.rect(-4.8, 4.8, .04, 4.76), 1.135, B, BLACK, .02, [K.soft([(x, y + 1.25) for x, y in K.rect(-s, s, -s, s)], .21, 3)]), self.k.block((9.5, .10, .07), (0, 4.62, 1.205), IRON, .015), self.k.block((3.4, .10, .07), (-3.05, .14, 1.205), IRON, .015), self.k.block((3.4, .10, .07), (3.05, .14, 1.205), IRON, .015)]
        out += at(self.port_wall(1.5, 2.1, 2.1, STEEL, .10), 0, 1.25, 1.25) + at(self.k.decal("hazard", 1.9, .10), 0, 2.36, B + .002)
        out += at(cover(2.1, 1.75, GREY) + at(self.vent(1.60, .95, 11, False), 0, -.20, .032) + at(self.k.decal("inspect", .30), -.72, .62, .0335) + at(self.k.decal("warn_amber", .16), .78, .62, .0335), 0, 3.50, B)
        for q in (-1, 1):
            out += at(cover(1.55, 2.05, PEARL if q > 0 else GREY) + at(self.vent(1.10, .70, 9, False), 0, .46, .032) + at(cover(.95, .62, STEEL, .018), 0, -.50, .032) + at([self.k.tube(K.smooth([(-.10, 0, 0), (-.10, 0, .022), (.10, 0, .022), (.10, 0, 0)], .012), .010, CHROME, 10)], 0, -.62, .038) + at(self.k.decal("small1", .44), 0, -.36, .0515), q * 2.05, 3.35, B)
            out += at(cover(1.55, 1.75, GREY) + at(self.k.decal("nostep" if q > 0 else "maxload", .60), 0, .50, .0335) + at(self.k.decal("mesh", 1.10, .60), 0, -.25, .0335), q * 2.05, 1.18, B)
            out += at(cover(1.45, 1.20, ORANGE if q < 0 else GREY) + at(self.k.decal("st1" if q < 0 else "st2", .16), .50, .34, .0335) + at([self.k.tube(K.smooth([(0, -.14, 0), (0, -.14, .026), (0, .14, .026), (0, .14, 0)], .012), .012, STEEL, 10)], -.52, 0, .032) + at(self.mark("live", .30), 0, -.06, .034), q * 3.82, 3.78, B)
            out += at(cover(1.45, 2.65, IRON) + [self.k.block((.05, 2.25, .035), (x, 0, .048), STEEL, .008) for x in np.linspace(-.55, .55, 12)], q * 3.82, 1.70, B)
            out += [self.k.tube([(q * (2.92 + d), .20, B + .038), (q * (2.92 + d), 4.55, B + .038)], .030, m, 14) for d, m in ((.0, COPPER), (.075, STEEL))] + [self.k.block((.22, .06, .066), (q * 2.957, y, B + .038), IRON, .010) for y in (.55, 1.35, 2.15, 2.95, 3.75, 4.35)]
        return K.moved(out, turn("y", 180))
