"""MILITARY: the window side (-x), the closed side with its port (+x), top and bottom."""
from armour_kit import *
from military_frame import *


# ---------------------------------------------------------------- the window side, -x
class WindowSide(Part):
    def solids(self): return face("left", self._embrasure() + self._brows() + self._posts() + self._marks())

    def _embrasure(self):
        """The sloped reveal of the opening, a hand deep, bolted on."""
        w = WINDOW; out = [loft([(grown(w, .20), 2.26), (grown(w, .20), 2.335), (grown(w, .18), 2.355), (grown(w, .10), 2.355), (grown(w, .085), 2.345), (grown(w, -.03), 1.98), (grown(w, -.05), 1.96), (grown(w, -.05), 1.68), (grown(w, .02), 1.68), (grown(w, .02), 2.05)], GUN, (1, 3, 5))] if self.L < 2 else [loft([(grown(w, .20), 2.2), (grown(w, .20), 2.35), (grown(w, .10), 2.35), (grown(w, -.04), 1.7)], GUN)]
        ring = grown(w, .14); pts = [tuple(np.array(ring[i]) * (1 - t) + np.array(ring[(i + 1) % 8]) * t) for i, ts in ((0, (.5,)), (2, (.25, .5, .75)), (4, (.5,)), (6, (.5,)), (3, (.12, .88)), (7, (.12, .88))) for t in ts]
        pad = [armour(chamfered(q - .46, q + .46, -.12, .12, .05), 0, .03, .02, .02, IRON, level=self.L, worn=False) for q in (-1.25, 0, 1.25)] + bolts([(q + t * .38, 0) for q in (-1.25, 0, 1.25) for t in (-1, 1)], .03, .024, self.L)
        if self.L < 2: out += both(tilted(pad, "x", -72.5, (0, -1.445, 2.165)), 1)
        if self.L < 2: out += [plate(grown(w, -.125), 1.700, 1.752, GLASS, self.steps(.024, 0)), loft([(grown(w, -.02), 1.755), (grown(w, -.095), 1.755), (grown(w, -.105), 1.74), (grown(w, -.105), 1.69), (grown(w, -.02), 1.69)], RUBBER), loft([(grown(w, -.104), 1.695), (grown(w, -.104), 1.764), (grown(w, -.112), 1.770), (grown(w, -.122), 1.766), (grown(w, -.127), 1.745), (grown(w, -.127), 1.695)], STEEL)]   # armoured glass, thick, its rim ground, in a steel bead and a rubber seal
        if self.L == 0: out += decal("inspect", .30, None, -1.86, -1.02, 1.7535) + decal("small2", .34, None, 1.80, -1.02, 1.7535) + decal("scratches", .5, .34, 1.45, .75, 1.7535, 20) + decal("scratches", .4, .28, -1.1, -.55, 1.7535, 160) + decal("grime_edge", 3.7, .16, 0, -1.215, 1.7535)   # prints and marks lie on the pane, so the eye finds it
        return out + bolts([p for p in pts if abs(p[1]) < 1.3], 2.355, .026, self.L)

    def _brows(self):
        """Brow armour over and under the opening: three fixed plates each, bolted to the frame, their lips standing out."""
        out = []
        for z0, z1 in ((-2.02, -.72), (-.66, .66), (.72, 2.02)):
            w = (z1 - z0) / 2; leaf = [armour(chamfered(-w, w, -.46, 0, 0, .10, .10, .0, .0), .0, .075, .04, .035, OLIVE, level=self.L)]
            if self.L < 2: leaf += [armour(chamfered(-w + .16, w - .16, -.36, -.11, .05), .07, .098, .02, .016, OLIVE, level=self.L)] + bolts([(s * (w - .09), -.33) for s in (-1, 1)], .076, .024, self.L) + bolts([(s * (w - .09), -.09) for s in (-1, 1)], .076, .024, self.L)
            out += tilted(leaf, "x", -18, ((z0 + z1) / 2, 2.06, 2.235))
        out = both(out, 1)
        return out

    def _posts(self):
        """Left and right of the opening: one tall sloped plate each, folded round the corner; the module in its middle, rungs in the rear one."""
        L, out = self.L, []
        for s, name in ((-1, "Terminal_01"), (1, "Terminal_02")):
            out += tall_post(L, s, (-1.98, -1.62, -1.26, -.90, .90, 1.26, 1.62, 1.98) if s > 0 else (), FRAME[1] - .02) + moved(war_module(L, name, .63, 1.46), None, (s * 3.14, 0, 2.26))
        return out + second_plates(L, -3.15)

    def _marks(self): return [] if self.L else decal("st1", .17, None, -3.15, -1.62, 2.4415) + decal("nostep", .42, None, -1.37, -1.985, 2.29)


def tall_post(level, side, places, n0, module=True):
    """A post of the cage in armour: a plate from corner block to corner block, and an angle folded over the frame's end. side: -1 left, 1 right; places: heights of rungs. In the side's own a, b, n."""
    pockets = [(side * 3.15 - .15, side * 3.15 + .15, b - .13, b + .13) for b in places] if level < 2 else []
    out = [mantle(ys, sorted((side * 2.89, side * 3.41)), lambda b: 2.42, n0, [h for h in pockets if ys[0] < h[2] < ys[1]], .035) for ys in (((-2.36, -.69), (.69, 2.36)) if module else ((-2.36, 2.36),))]   # a module stands between two plates
    b = (.02, .015, 0)[min(level, 2)]; across = lambda line, b0, b1, material, **k: plate([(side * a, n) for a, n in line], -b1, -b0, material, b, back=b, **k).moved(cols((1, 0, 0), (0, 0, 1), (0, -1, 0)))
    fold = [(3.40, n0), (3.40, 2.40), (3.43, 2.42), (3.645, 2.22), (3.645, 2.125), (3.56, 2.125), (3.56, n0)]
    if level > 1: return out + [across(fold, -2.37, 2.37, OLIVE)]
    out += [across(fold, *q, OLIVE) for q in ((.58, 2.37), (-2.37, -.58))] + [across([(3.40, n0 - .01), (3.40, 2.30), (3.42, 2.30), (3.50, 2.21), (3.50, n0 - .01)], -.60, .60, IRON)]
    out += [across([(3.40, 2.26), (3.445, 2.37), (3.465, 2.37), (3.585, 2.255), (3.585, 2.235), (3.48, 2.18)], s * .45 - .05, s * .45 + .05, GUN, edge="worn") for s in (-1, 1)]   # the grip of the middle: brackets, sleeve
    out += [pipe([(side * 3.513, -.48, 2.297), (side * 3.513, .48, 2.297)], .026, STEEL, 8), pipe([(side * 3.513, -.36, 2.297), (side * 3.513, .36, 2.297)], .036, RUBBER, (10, 8)[level])] + ([lathe([(.034, q - .022), (.043, q - .014), (.043, q + .014), (.034, q + .022)], 10, RUBBER).moved(turn("x", 90), (side * 3.513, 0, 2.297)) for q in (-.30, -.15, 0, .15, .30)] if level == 0 else [])
    shoe = [(2.87, n0), (2.87, 2.43), (2.895, 2.455), (3.44, 2.455), (3.685, 2.235), (3.685, 2.125), (3.56, 2.125), (3.56, n0)]
    for s in (-1, 1): out += [across(shoe, *sorted((s * 2.14, s * 2.37)), GUN, edge="worn")] + bolts([(side * a, s * 2.255) for a in (2.98, 3.32)], 2.455, .028, level)
    for t in (-1, 1): out += [plate([(3.35, 1.66), (3.35, 2.14), (3.62, 2.14), (3.62, 2.05), (3.42, 1.66)], b0 - .035, b0 + .035, GUN, b, back=b).moved(cols((side, 0, 0), (0, 0, 1), (0, 1, 0))) for b0 in (t * 1.68, t * 2.02)]   # gussets to the end plates
    return out + rungs(level, side * 3.15, places, 2.42)


def second_plates(level, a):
    """Two long second plates on a post without rungs, above and below its module."""
    return [] if level > 1 else [armour(chamfered(a - .17, a + .17, b0, b1, .06), 2.40, 2.44, .025, .03, level=level) for b0, b1 in ((1.05, 2.08), (-2.08, -1.05))] + bolts([(a, b) for b in (1.16, 1.97, -1.97, -1.16)], 2.44, .03, level)


def war_module(level, name=None, w=.63, h=1.46):
    """An armoured instrument: a sloped housing, a real display almost flush in its face under a short hood, a lamp, a sub-plate with the small print. Foot at n = 0."""
    d, b0 = .52, .12; f = d / 2 + .017; hole = rect(-f, f, b0 - f, b0 + f); out = [plate(chamfered(-w / 2, w / 2, -h / 2, h / 2, .10), 0, .17, OLIVE, .010 if level < 2 else 0, [hole] if level < 2 else ())]
    shown = moved(screen(d, d, level), None, (0, b0, .128 if level < 2 else .162))
    for s in shown:
        if s.material == STATUS: s.section = name
    out += shown
    if level > 1: return out
    out += [plate(rect(-f - .01, f + .01, b0 - f - .01, b0 + f + .01), .10, .127, BLACK, 0), plate(chamfered(-f, f, b0 + f + .002, b0 + f + .05, 0, 0, 0, .03, .03), .15, .205, PLASTIC_DARK, .014)]
    if h < 1.2: return out + bolts([(s * (w / 2 - .06), .10 - h / 2) for s in (-1, 1)], .17, .022, level)
    out += [armour(chamfered(-.19, .19, -.62, -.28, .05), .16, .20, .02, .02, PLASTIC_DARK, level=level)]
    return out + bolts([(s * (w / 2 - .06), b) for s in (-1, 1) for b in (h / 2 - .10, .09 - h / 2)], .17, .022, level) + lamp(0, .56, .168, level, .14) + ([] if level else decal("small3", .30, None, 0, -.45, .202))


# ---------------------------------------------------------------- the closed side, +x
class PortSide(Part):
    """One thick armour shell, bulging like the barrel under it, in three pieces with deep seams between them; the port in the middle one, louvres and a hatch sunk in the others."""
    FACETS = (-1.93, -1.48, -.95, .95, 1.48, 1.93)

    @staticmethod
    def height(b):
        """How far out the shell stands at a height: flat in the middle, falling off in two slopes above and below."""
        return float(np.interp(abs(b), (0, .95, 1.48, 1.93), (2.41, 2.41, 2.315, 2.17)))

    def solids(self): return face("right", self._shell() + self._port() + self._cooler() + self._hatch() + self._posts() + self._labels())

    def _shell(self):
        L = self.L; piece = lambda a0, a1, *hole: mantle(self.FACETS, (a0, a1), self.height, 2.10, [hole] if L < 2 else (), self.steps(.045, .04, .03))
        out = [piece(-1.17, 1.17, -.79, .79, -.79, .79), piece(-2.80, -1.27, -2.58, -1.49, -.86, .86), piece(1.27, 2.80, 1.49, 2.58, -.86, .86)]
        if L > 1: return out
        for s in (-1, 1):   # what the seams show: the second layer, with keys across
            out += [plate(rect(s * 1.22 - .08, s * 1.22 + .08, -1.88, 1.88), 2.12, 2.17, BLACK, 0)] + [plate(chamfered(s * 1.22 - .15, s * 1.22 + .15, b - .15, b + .15, .05), 2.14, 2.425, GUN, .02) for b in (-1.05, 1.05)]
            out += bolts([(s * 1.22 + t, b) for b in (-1.05, 1.05) for t in (-.07, .07)], 2.425, .026, L)
        return out + bolts([(a, b) for a in (-2.69, -1.38, 1.38, 2.69) for b in (-.70, 0, .70)], 2.411, .032, L)

    def _port(self):
        L = self.L; out = [armour(chamfered(-.98, .98, -.98, .98, .26), 2.36, 2.462, .035, .045, GUN, [chamfered(-.762, .762, -.762, .762, .19)], level=L)] + port(1.5, 2.5 - FLUSH, GUN, L + (L == 2), 2.35) + [plate(rect(-.785, .785, -.785, .785), 2.20, 2.36, BLACK, 0)]
        return out + bolts([(sa * a, sb * b) for sa in (1, -1) for sb in (1, -1) for a, b in ((.87, .52), (.52, .87))], 2.462, .028, L)

    def _cooler(self):
        """Armoured louvres, a hand deep in the shell."""
        L = self.L; out = [plate(rect(-2.60, -1.47, -.88, .88), 2.10, 2.15, BLACK, 0)]
        return out if L > 1 else out + louvres(-2.57, -1.50, -.84, .84, 2.20, 2.32, 7, GUN, L) + [plate(rect(a - .035, a + .035, -.86, .86), 2.18, 2.375, IRON, .015) for a in (-2.26, -1.81)]

    def _hatch(self):
        """A service hatch: sunk, hung on two hinges at its outer side, dogged with a lever."""
        L = self.L; out = [plate(rect(1.47, 2.60, -.88, .88), 2.10, 2.15, RUBBER, 0), armour(chamfered(1.53, 2.54, -.82, .82, .12), 2.14, 2.29, .05, .06, OLIVE, level=L)]
        if L > 1: return out
        out += [armour(chamfered(1.66, 2.34, .16, .66, .08), 2.28, 2.33, .03, .03, OLIVE, level=L)]
        for b in (-.52, .52): out += [plate(chamfered(2.12, 2.54, b - .085, b + .085, .03), 2.28, 2.34, GUN, .015), lathe([(0, b - .13), (.055, b - .13), (.055, b + .13), (0, b + .13)], self.steps(12, 6), GUN).moved(turn("x", -90), (2.515, 0, 2.34))]
        out += moved([lathe([(0, 2.28), (.16, 2.28), (.16, 2.32), (.14, 2.335), (0, 2.335)], self.steps(24, 8), GUN), lathe([(0, 2.33), (.05, 2.33), (.05, 2.40), (0, 2.40)], 8, GUN), plate(chamfered(-.055, .055, -.34, .07, .025), 2.365, 2.41, STEEL, .015, back=.015)], None, (1.80, -.24, 0))
        return out + bolts([(1.62, b) for b in (-.70, .70)], 2.29, .022, L) + bolts([(2.24, b) for b in (-.52, .52)], 2.34, .022, L)

    def _posts(self):
        """A ladder up the left post, from the keel to the hook of the corner block; the right post carries the console."""
        L = self.L; return tall_post(L, -1, [-1.96 + .392 * i for i in range(11)], 2.12, False) + tall_post(L, 1, (), 2.12) + moved(war_module(L, "Terminal_03", .63, 1.46), None, (3.14, 0, 2.26)) + second_plates(L, 3.15)

    def _labels(self):
        if self.L: return []
        lean = lambda q, b: tilted(q, "x", -10.2, (0, b, self.height(b) + .002))
        return lean(decal("halberd", .92, None, -2.03) + decal("h2000", .72, None, 2.03), 1.215) + decal("small3", .52, None, 2.0, .28, 2.3315) + decal("warn_stencil", .26, None, 2.0, .48, 2.3315) + tilted(decal("small3", .66), "x", 10.2, (0, -1.10, PortSide.height(1.10) + .002))


# ---------------------------------------------------------------- top and bottom
class Deck(Part):
    """The top: a spine with three armoured sockets and two bollards, four saddle plates that fold over the tubes, the open magazine between them. a = x, b = to the front."""
    SADDLE = [(.56, 3.48), (1.56, 3.48), (2.10, 3.30), (2.28, 3.25), (2.37, 3.14), (2.37, 2.90), (2.47, 2.90), (2.47, 3.25), (2.40, 3.33), (1.72, 3.65), (.56, 3.65)]

    def solids(self): return face("top", self._base() + self._spine() + self._saddles() + self._ready_rack()) + self._folds() + self._grab_bars()

    def _base(self): return [plate(rect(-1.86, 1.86, -3.0, 3.0), 2.82, 2.87, BLACK, 0)]

    def _spine(self):
        L = self.L; o = soft([(-.30, -2.95), (.30, -2.95), (.46, -2.75), (.46, -1.62), (.36, -1.48), (.36, 1.48), (.46, 1.62), (.46, 2.75), (.30, 2.95), (-.30, 2.95), (-.46, 2.75), (-.46, 1.62), (-.36, 1.48), (-.36, -1.48), (-.46, -1.62), (-.46, -2.75)], .04, self.steps(2, 1, 1)); sockets = (-1.0, 0, 1.0); k = self.steps(20, 10, 8)
        out = [plate(o, 2.93, 3.56, GUN, self.steps(.035, .03, 0), [circle(.21, k, (0, b)) for b in sockets] if L < 2 else (), self.steps(2, 1, 1))]
        if L > 1: return out
        for b in sockets: out += moved([turned([(.20, 3.40), (.29, 3.54), (.29, 3.58), (.26, 3.61), (.23, 3.61), (.19, 3.56)], OLIVE, 0, worn=(2, 4), steps=k), lathe([(0, 3.28), (.215, 3.28), (.215, 3.34), (.10, 3.34), (.08, 3.42), (0, 3.42)], k, BLACK)] + self.fine([lathe([(.13, 3.335), (.15, 3.335), (.15, 3.35), (.13, 3.35)], k, RING, "Hide")]), None, (0, b, 0))
        for b in (-2.15, 2.15):
            out += moved([plate(chamfered(-.26, .26, -.32, .32, .08), 3.54, 3.60, IRON, .015)] + [plate(soft([(-.20, 3.58), (-.08, 3.58), (-.08, 3.625), (.08, 3.625), (.08, 3.58), (.20, 3.58), (.20, 3.68), (.16, Y), (-.16, Y), (-.20, 3.68)], .02, 1), -.09, .09, GUN, .02, back=.02).moved(cols((1, 0, 0), (0, 0, 1), (0, -1, 0)))] + bolts([(s * .19, t * .25) for s in (-1, 1) for t in (-1, 1)], 3.60, .022, L), None, (0, b, 0))
        return out

    def _folds(self):
        """The saddle plates' bodies: one folded profile across, its thickness along z."""
        out = []
        for z in (1.53, 2.91, -1.53, -2.91): out.append(plate([(.50, 2.86), (1.84, 2.86), (1.84, 3.34), (1.56, 3.50), (.50, 3.50)], z - .05, z + .05, GUN, 0))   # closed ends
        for z0, z1 in ((1.50, 2.94), (-2.94, -1.50)): out += [plate(self.SADDLE, z0, z1, OLIVE, self.steps(.036, .03, 0), back=self.steps(.036, .03, 0))]
        return both(out, 0)

    def _saddles(self):
        L = self.L
        if L > 1: return []
        q = [armour(chamfered(.70, 1.50, 1.66, 2.78, .12), 3.62, Y - .016, .03, .03, level=L)] + bolts([(1.40, 1.78), (1.40, 2.66), (.80, 1.78), (.80, 2.66)], Y - .016, .026, L)
        fold = tilted([armour(chamfered(-.52, .52, .10, .60, .08), 0, .035, .02, .02, level=L)], "z", -90, (0, 0, 0)); fold = moved(moved(fold, turn("y", 25.2)), None, (1.72, 2.22, 3.652)); out = both(both(q + fold, 0), 1)
        if L == 0: out += decal("halberd", .72, None, 1.10, 2.22, Y - .014, 90) + decal("nostep", .5, None, -1.10, 2.22, Y - .014, -90) + decal("h2000", .60, None, -1.10, -2.22, Y - .014, -90) + decal("scratches", .7, .5, 1.15, -2.3, Y - .0145, 200) + decal("grime_edge", .8, .16, 1.1, 1.58, 3.6525) + decal("grime_edge", .8, .16, -1.1, 1.58, 3.6525)
        return out

    def _ready_rack(self):
        """The ready rounds: three short cartridges a side (only their upper halves), close under the deck, in a trough; one thick strap runs over them, saddles stand between them."""
        L = self.L; k = self.steps(24, 10, 6); r = .335; o, i = [rect(.44, 1.80, -1.48, 1.48), rect(.47, 1.77, -1.45, 1.45)], [rect(.54, 1.70, -1.38, 1.38), rect(.56, 1.68, -1.36, 1.36)]; out = [loft([(o[0], 2.84), (o[0], 3.40), (o[1], 3.43), (i[0], 3.43), (i[1], 3.40), (i[1], 2.84)], GUN)]
        for b in (-.92, 0, .92):
            shot = [turned([(0, -.55), (r - .06, -.55), (r - .02, -.51), (r - .02, .34), (0, .34)], BRUSHED, 0, 78, 282, steps=k), turned([(0, .33), (r, .33), (r, .50), (r - .04, .54), (0, .54)], OLIVE, 0, 78, 282, worn=(2,), steps=k)] + ([turned([(r - .03, -.415), (r + .004, -.415), (r + .004, -.345), (r - .03, -.345)], COPPER, 0, 78, 282, steps=k)] if L < 2 else []); out += moved(shot, turn("y", 90), (1.12, b, 3.165))
        if L < 2:
            out += [plate([(-.24, 2.86), (.24, 2.86), (.13, 3.10), (.13, 3.40), (-.13, 3.40), (-.13, 3.10)], .56, 1.68, IRON, .02).moved(cols((0, 1, 0), (0, 0, 1), (1, 0, 0)), (0, b, 0)) for b in (-.46, .46)]
            out += [armour(chamfered(.99, 1.25, -1.47, 1.47, .06), 3.42, 3.56, .04, .05, OLIVE, level=L)] + bolts([(1.12, b) for b in (-1.36, -.46, .46, 1.36)], 3.56, .034, L)
        return both(out, 0)

    def _grab_bars(self):
        """Where the two ladders reach the deck: a bar to pull oneself up by. World places."""
        return [] if self.L > 1 else [pipe(smooth([(s * 1.90, 3.40, 2.30), (s * 1.96, 3.62, 2.30), (s * 1.96, 3.62, 2.86), (s * 1.90, 3.40, 2.86)], .05, 2), .028, STEEL, self.steps(8, 5)) for s in (1, -1)]


class Keel(Part):
    """The bottom: skids on rubber, a sump hatch, two armoured intakes. a = x, b = to the back."""
    def solids(self):
        L = self.L; b = self.steps(.03, .02, 0)
        wrap = [(.56, 3.44), (1.86, 3.44), (2.04, 3.275), (2.24, 3.275), (2.375, 3.14), (2.375, 2.80), (2.42, 2.76), (2.47, 2.80), (2.47, 3.22), (2.10, 3.64), (.56, 3.64)]; strap = [(1.78, 3.40), (2.02, 3.24), (2.20, 3.24), (2.34, 3.10), (2.34, 2.72), (2.44, 2.72), (X, 2.76), (X, 3.24), (2.12, 3.675), (1.78, 3.675)]
        low = [plate(wrap, q * 2.27 - .74, q * 2.27 + .74, OLIVE, b, back=b) for q in (-1, 1)] + ([plate(strap, z - .06, z + .06, GUN, .015, back=.015, edge="worn") for z in (-2.90, -1.64, 1.64, 2.90)] if L < 2 else [])   # armour wrapped round the lower tubes, held by straps
        out = [plate(rect(-1.86, 1.86, -3.0, 3.0), 2.86, 3.0, BLACK, 0)] + mirror(both(low, 0), 1)
        mid = [armour(chamfered(-.48, .48, -2.90, 2.90, .14), 2.98, 3.58, .08, .10, GUN, level=L)] + [armour(chamfered(-1.70, 1.70, -1.40, 1.40, .20), 2.98, 3.44, .10, .12, level=L)]
        if L < 2: mid += [armour(chamfered(-.38, .38, b - .5, b + .5, .10), 3.57, 3.66, .04, .05, level=L) for b in (-1.9, 0, 1.9)] + both([armour(chamfered(.74, 1.52, -1.10, 1.10, .10), 3.43, 3.50, .03, .03, OLIVE, level=L)] + bolts([(a, b) for a in (.82, 1.44) for b in (-1.0, 0, 1.0)], 3.50, .028, L), 0)
        skid = [armour(chamfered(1.04, 1.34, s * 2.22 - .60, s * 2.22 + .60, .08), 3.60, Y - .035, .04, .05, GUN, level=L) for s in (-1, 1)] + ([plate(chamfered(1.09, 1.29, s * 2.22 - .55, s * 2.22 + .55, .06), Y - .045, Y, RUBBER, .012) for s in (-1, 1)] if L < 2 else [])
        return out + face("bottom", mid + both(skid, 0) + ([] if L else decal("hatch", .56, None, 0, 0, 3.6625, 90) + decal("serial_halberd", .34, None, 0, 1.9, 3.6625)))
