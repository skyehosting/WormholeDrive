"""What a machine that people work at has besides: displays, a desk with keys and levers, pumps, fans, a lying coil drum, gauges and valves."""
import json
import math
import os
import kit as K
from kit import BLACK, BRUSHED, CHROME, COPPER, GREY, IRON, ORANGE, PARTS, PEARL, RING, STEEL, Solid
from solids import turn
from station_kit import Machine, at, facing, spun, up

PICTURE = "VesperScreens"                            # the pictures on its displays (screen_pictures.py)
with open(os.path.join(PARTS, "screens.json"), encoding="utf-8") as _f: SCREENS = json.load(_f)
TOP_BACK, TOP_FRONT, RISER_TOP = (.24, 1.02), (.72, .90), (.06, 1.62)     # a desk from the side, (z, y): its back at z 0, whoever works at it stands beyond z = .75
SLOPE = math.degrees(math.atan2(TOP_BACK[1] - TOP_FRONT[1], TOP_FRONT[0] - TOP_BACK[0])); LEAN = math.degrees(math.atan2(TOP_BACK[0] - RISER_TOP[0], RISER_TOP[1] - TOP_BACK[1]))


class Fittings(Machine):
    def shown(self, name, wide, high):
        """One of the pictures of screen_pictures.py, lying flat."""
        x, y, w, h = SCREENS["places"][name]; W, H = SCREENS["size"]; u0, v0, u1, v1 = x / W, 1 - (y + h) / H, (x + w) / W, 1 - y / H
        return Solid([(-wide / 2, -high / 2, 0), (wide / 2, -high / 2, 0), (wide / 2, high / 2, 0), (-wide / 2, high / 2, 0)], [(0, 1, 2, 3)], PICTURE, "Hide", [((u0, v0), (u1, v0), (u1, v1), (u0, v1))])

    @staticmethod
    def shape(name):
        """How wide a display is for its height."""
        _, _, w, h = SCREENS["places"].get(name, (0, 0, 1, 1)); return w / h

    def display(self, name, high, wide=None):
        """A real display in its frame, its back at z = 0, its proportions those of its picture. "status": the live one, at which the machine is used."""
        if name == "status": return self.k.screen(high, high)
        wide = wide or high * self.shape(name); picture = self.shown(name, wide * .985, high * .985).moved(None, (0, 0, .017)); return self.k.screen(wide, high, shown=[picture]) if self.level < 2 else [picture]

    def rim_marks(self, r, ring, count=24, z=0.0):
        """What a big rim needs to look made and not moulded: joints, bolts, a scale and small plates, on its flat face (from ring - .105 to ring - .024 radii)."""
        a, b = r * (ring - .100), r * (ring - .028); m = (a + b) / 2; out = []
        for i in range(count):
            t = turn("z", 360 / count * i); big = i % 3 == 0; out += K.moved([self.k.block((b - a if big else (b - a) * .45, .010, .006), (m if big else b - (b - a) * .24, 0, z), BLACK, 0)], t)
            if i % 3 == 1: out += K.moved(self.k.hex_bolt(m, 0, z, min(.026, (b - a) * .22), sunk=True), K.np.asarray(t) @ turn("z", 180 / count))
        return out

    def keys(self, columns, rows, step=.027):
        out = [self.k.plate(K.soft(K.rect(-columns * step / 2 - .015, columns * step / 2 + .015, -rows * step / 2 - .015, rows * step / 2 + .015), .012, 2), 0, .012, K.PLASTIC_DARK, .004)]
        for i in range(columns):
            for j in range(rows):
                hot = (i, j) in ((columns - 1, rows - 1), (0, rows - 1)); out.append(self.k.block((step * .82, step * .82, .012), ((i - (columns - 1) / 2) * step, (j - (rows - 1) / 2) * step, .016), ORANGE if hot else K.PLASTIC, .003, kind="Hide"))
        return out

    def lever(self, x, y, lean):
        knob = [self.k.tube([(0, 0, .0), (0, 0, .13)], .008, CHROME, 10), self.k.turned([(0, .115), (.018, .118), (.024, .135), (.024, .15), (.016, .168), (0, .172)], K.PLASTIC_DARK, steps=16)]
        return at([self.k.plate(K.soft(K.rect(-.03, .03, -.075, .075), .012, 2), 0, .012, BLACK, .004), self.k.plate(K.soft(K.rect(-.006, .006, -.06, .06), .004, 1), .010, .0135, STEEL, 0)] + K.moved(knob, turn("x", lean), (0, 0, .008)), x, y)

    def desk_top(self, parts, wide):
        """Lays things on the slope of a desk: a right, b away from who works at it, 0 0 its middle."""
        m = (TOP_BACK[0] + TOP_FRONT[0]) / 2, (TOP_BACK[1] + TOP_FRONT[1]) / 2; return K.moved(K.on("+y", parts), turn("x", SLOPE), (0, m[1] + .001, m[0]))

    def riser(self, parts): m = (TOP_BACK[0] + RISER_TOP[0]) / 2, (TOP_BACK[1] + RISER_TOP[1]) / 2; return K.moved(parts, turn("x", -LEAN), (0, m[1], m[0]))

    def desk(self, wide=1.5, pictures=("link", "power"), cheeks=True, foot=True, tools=True, shell=PEARL, high=.42):
        """An operator's desk to stand at: displays leaning back, a slope with keys, a touch panel, levers and the big red button."""
        out = []; w = wide - (.12 if cheeks else 0)
        body = [(0, .98), (0, .16), (.05, .10), (.34, .10), (.40, .16), (.42, .62), (.62, .78), TOP_FRONT, TOP_BACK, RISER_TOP, (0, 1.60)]
        out += self.across(body[::-1], w, BLACK, .012)
        out += self.desk_top([self.k.plate(K.soft(K.rect(-w / 2 + .01, w / 2 - .01, -.235, .235), .02, 2), 0, .014, GREY, .006)], wide)
        count = max(1, round(w / .85)); each = (w - .10) / count
        for i in range(count):   # service covers under the slope: a vent, a plain one with a label, a vent
            x = (i - (count - 1) / 2) * each; tilt = lambda parts: K.moved(parts, turn("x", -2.7), (x, .40, .417)); out += tilt([self.k.pillow(each - .025, .40, 0, .026, .035, .012, GREY, 3, 2)] + self.k.screws([(p * (each / 2 - .05), q * .165) for p in (-1, 1) for q in (-1, 1)], .026, .022))
            out += tilt(at([self.k.plate(K.soft(K.rect(-each * .30, each * .30, -.085, .085), .02, 2), .02, .030, BLACK, .003)], 0, .02) + self.k.decal("mesh", each * .56, .15, 0, .02, .0315) + self.k.decal("dash_orange", .10, .018, each * .5 - .13, -.150, .0275) if i % 2 == 0 else self.k.decal("small1", .30, None, 0, .10, .0275) + at([self.k.tube(K.smooth([(-.10, 0, .02), (-.10, 0, .055), (.10, 0, .055), (.10, 0, .02)], .02), .008, STEEL, 10)], 0, -.06))
        if foot: out += [self.k.block((wide * .94, .10, .50), (0, .05, .24), IRON, .02)] + [s for x in (-1, 1) for s in up(self.k.hex_bolt(0, 0, 0, .022), x * wide * .40, .10, .44)]
        if cheeks:
            side = K.soft([(-.03, 1.66), (-.03, .06), (.46, .06), (.47, .60), (.76, .77), (.785, .885), (.755, .925), (.29, 1.045), (.10, 1.67)], .035, 3)
            for s in (-1, 1): out += self.across(side, .06, shell, .010, s * (wide / 2 - .03), round_=2) + self.across(K.soft([(.05, .22), (.34, .22), (.35, .56), (.05, .56)], .03, 3), .066, BLACK, .004, s * (wide / 2 - .03))
        out += [self.k.tube([(-w / 2 + .05, TOP_FRONT[1] - .035, TOP_FRONT[0] + .055), (w / 2 - .05, TOP_FRONT[1] - .035, TOP_FRONT[0] + .055)], .016, CHROME, 14)] + [self.k.tube([(x, TOP_FRONT[1] - .035, TOP_FRONT[0] + .055), (x, TOP_FRONT[1] - .05, TOP_FRONT[0] - .03)], .011, STEEL, 10) for x in (-w / 2 + .12, 0, w / 2 - .12)]
        out += [self.k.block((w - .16, .014, .014), (0, .775, .628), RING, .002)]                                                     # light for the feet
        sizes = [self.shape(n) * high for n in pictures]; gap = .06; x = -(sum(sizes) + gap * (len(sizes) - 1)) / 2
        for n, s in zip(pictures, sizes): out += self.riser(at(self.display(n, high), x + s / 2, .0, .006)); x += s + gap
        if tools:
            out += self.desk_top(at(self.keys(14, 5), -w * .5 + .27, -.06, .014) + at(self.keys(4, 5), -w * .5 + .56, -.06, .014), wide)
            out += self.desk_top(at(self.display("touch", .13), w * .5 - .36, .075, .008) + at(self.lever(0, 0, -20) + self.lever(.08, 0, 14) + self.lever(.16, 0, -8), w * .5 - .56, -.11, .014) + at(self.big_button(0, 0), w * .5 - .10, -.12, .014) + at(self.knobs(0, 0, 3), w * .5 - .32, -.12, .014), wide)
            out += self.desk_top(at(self.display("wave", .11), -w * .5 + .18, .13, .006), wide)
        return out

    def pump(self, high=1.25, r=.21, colour=GREY):
        """An upright pump: motor with cooling ribs above, casing with its two mouths below."""
        k = high; out = up([self.k.block((r * 2.9, r * 2.9, .07), (0, 0, .035), IRON, .015)]) + [s for x in (-1, 1) for z in (-1, 1) for s in up(self.k.hex_bolt(0, 0, 0, .018), x * r * 1.2, .07, z * r * 1.2)]
        out += self.upright([(0, .07), (r * 1.15, .07), (r * 1.25, .12), (r * 1.25, .30 * k), (r * 1.1, .36 * k), (r * .62, .39 * k), (r * .62, .47 * k), (0, .47 * k)], IRON, 32) + self.upright([(0, .43 * k), (r * .95, .43 * k), (r * .95, .47 * k), (r * .9, .48 * k), (r * .9, .86 * k), (0, .86 * k)], colour, 32)
        for i in range(20): out += spun([self.k.block((.012, .34 * k, .035), (0, .67 * k, r * .915), colour, .003)], 18 * i)
        out += self.upright([(0, .86 * k), (r, .86 * k), (r, .90 * k), (r * .86, .97 * k), (r * .3, k), (0, k)], ORANGE, 32) + self.upright([(r * .905, .455 * k), (r * .99, .455 * k), (r * .99, .468 * k), (r * .905, .468 * k)], RING, 32)
        return out + facing(self.flange(r * .5), (0, 0, 1), (0, .21 * k, r * 1.32)) + facing([self.k.turned([(0, -.1), (r * .5, -.1), (r * .5, .04), (0, .04)], IRON, steps=20)], (0, 0, 1), (0, .21 * k, r * 1.28))

    def valve(self, r=.13, colour=ORANGE): return self.torus(r, r * .14, colour, 36, 10) + [self.k.tube([(0, 0, 0), (r * math.cos(t), r * math.sin(t), 0)], r * .09, colour, 8) for t in (0, 2.09, 4.19)] + [self.k.turned([(0, -.10), (.022, -.10), (.022, .02), (0, .02)], STEEL, steps=14), self.k.turned([(0, -.14), (.05, -.14), (.05, -.08), (0, -.08)], IRON, steps=20)]

    def pipes(self, x0, x1, y, z, radii=(.045, .030, .045), clamps=4):
        """A run of pipes on the face, held by saddles, turning into it at both ends."""
        out = []; b = y
        for i, r in enumerate(radii):
            out += [self.k.tube(K.smooth([(x0, b, z - .10), (x0, b, z + .055), (x1, b, z + .055), (x1, b, z - .10)], .07, 6), r, (STEEL, COPPER, STEEL)[i % 3], 16)]; b -= r + (radii[i + 1] if i + 1 < len(radii) else 0) + .022
        m, h = (y + b) / 2 + .02, (y - b) + .10
        for k in range(clamps): x = x0 + (x1 - x0) * (k + .7) / (clamps + .4); out += [self.k.block((.05, h, .022), (x, m, z + .112), IRON, .006), self.k.block((.05, .03, .11), (x, m + h / 2 - .015, z + .055), IRON, .006), self.k.block((.05, .03, .11), (x, m - h / 2 + .015, z + .055), IRON, .006)] + self.bolts([(x, m + h / 2 - .03), (x, m - h / 2 + .03)], z + .122, .011)
        return out

    def fan_house(self, r=.42, deep=.16):
        """The housing of a fan with the grille before it: looks to +z, its front at 0."""
        out = [self.k.turned([(r, -deep), (r * 1.16, -deep), (r * 1.16, -.02), (r * 1.13, 0), (r * 1.02, 0), (r, -.03)], IRON, steps=48), self.k.turned([(0, -deep), (r, -deep), (r, -deep + .01), (0, -deep + .01)], BLACK, steps=48), self.k.turned([(r * .985, -deep + .02), (r * 1.001, -deep + .02), (r * 1.001, -deep + .035), (r * .985, -deep + .035)], RING, steps=48)]
        return out + [self.k.turned([(q - .006, -.022), (q + .006, -.022), (q + .006, -.010), (q - .006, -.010)], STEEL, steps=48) for q in (r * .35, r * .55, r * .75, r * .93)] + [self.k.block((r * 2.02, .014, .010), (0, 0, -.020), STEEL, .002).moved(turn("z", a)) for a in (45, 135)]

    def fan_wheel(self, r=.42, blades=7, deep=.16):
        """What turns in it, round its own middle: the housing's front is deep / 2 before that."""
        out = [self.k.turned([(0, -deep * .3), (r * .24, -deep * .3), (r * .24, deep * .25), (r * .15, deep * .30), (0, deep * .32)], ORANGE, steps=32)]
        points = [(far, way, z) for far, wide, lean in ((r * .22, 30, .035), (r * .60, 28, .040), (r * .95, 26, .030)) for way, z in ((-wide / 2 + far / r * 16, lean), (wide / 2 + far / r * 16, -lean))]
        corners = [(far * math.cos(math.radians(way)), far * math.sin(math.radians(way)), z + thick) for thick in (-.004, .004) for far, way, z in points]
        faces = [(0, 2, 3, 1), (2, 4, 5, 3), (6, 7, 9, 8), (8, 9, 11, 10), (0, 6, 8, 2), (2, 8, 10, 4), (1, 3, 9, 7), (3, 5, 11, 9), (4, 10, 11, 5), (0, 1, 7, 6)]
        return out + [K.outwards(Solid(corners, faces, BRUSHED)).moved(turn("z", 360 / blades * i)) for i in range(blades)]

    def rotor(self, r, long, packs=14, wires=11):
        """A lying coil drum with its shaft, along z, its middle at 0: copper packs, each one shape with a groove between each two wires."""
        h, per, step = long / 2, 360 / packs, (long - .05) / wires; low = r * .955; wound = [(low, .025 - h)] + [q for i in range(wires) for q in ((r * .985, .025 - h + step * i), (r, .025 - h + step * (i + .28)), (r, .025 - h + step * (i + .72)))] + [(r * .985, h - .025), (low, h - .025)]
        out = [self.k.turned([(r * .90, -h), (r * .957, -h), (r * .957, h), (r * .90, h)], BLACK, steps=64), self.k.turned([(0, -h * 1.3), (r * .2, -h * 1.3), (r * .2, h * 1.3), (0, h * 1.3)], CHROME, steps=32)]
        out += [self.k.turned(wound, COPPER, start=per * (i + .10), end=per * (i + .90), steps=64) for i in range(packs)] if self.level < 2 else [self.k.turned([(low, .025 - h), (r, .025 - h), (r, h - .025), (low, h - .025)], COPPER)]
        out += [self.k.block((r * .05, r * .05, long * .96), (r * .975 * math.cos(t), r * .975 * math.sin(t), 0), ORANGE if i % 7 == 0 else STEEL, .004).moved(None) for i, t in enumerate(math.radians(per * i) for i in range(packs))] if self.level < 2 else []
        return out + [self.k.turned([(0, a), (r * .98, a), (r * .98, b), (0, b)], IRON, steps=64) for a, b in ((-h * 1.10, -h), (h, h * 1.10))]

    def gauge(self, r=.09, shows=.6):
        """A round dial with its hand, so far along its scale."""
        dial = [self.k.turned([(0, 0), (r, 0), (r * 1.06, .012), (r * 1.06, .035), (r * .94, .045), (r * .92, .03), (0, .03)], STEEL, steps=32), self.k.turned([(0, .028), (r * .92, .028), (r * .92, .031), (0, .031)], K.PLASTIC, steps=32), self.k.turned([(0, .03), (r * .12, .03), (r * .12, .042), (0, .042)], BLACK, steps=16)]
        return dial + [self.k.block((r * .72, .010, .004), (r * .30, 0, 0), K.RED, 0).moved(turn("z", 225 - 270 * shows), (0, 0, .036))] + [self.k.block((r * .14, .006, .002), (r * .78, 0, .033), BLACK, 0).moved(turn("z", 225 - 27 * i)) for i in range(11)]
