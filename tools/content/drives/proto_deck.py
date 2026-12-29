"""The hull of a Prototech drive under its armour: skin with windows and slots, lamps, pipes, hard points, and small machinery on all that is left."""
import math
import numpy as np
from kit import PLASTIC_DARK, RUBBER, STEEL, Cast, Solid, moved, plate, rect, soft, turn
from proto_armour import ARMOUR
from proto_shapes import FRAME, PIN, SKIN, at_s, band, bolt, box_of, chunk, half_turn, lamp, lit, low, scale, shifted
from proto_skin import BODY, FACET, HULL, ROUND, SIZE, STRAIGHT

WINDOW = [(-2.72, -.72), (-2.50, -.94), (.34, -.94), (.56, -.72), (.56, .72), (.34, .94), (-2.50, .94), (-2.72, .72)]


# ---------------------------------------------------------------- still parts
class Part:
    """Something built at a level of detail: 0 close by, 1 and 2 plainer."""
    def __init__(self, level): self.L = level
    def steps(self, *by_level): return by_level[min(self.L, len(by_level) - 1)]
    def fine(self, solids): return solids if self.L == 0 else []


class Mosaic:
    """Fills the free parts of the hull with small machinery: blocks, ribs, pipes, vents. used: rectangles to keep clear; lids: plates over it, deep under which the plain hull will do."""
    def __init__(self, used, seed, level, lids=()): self.used, self.dice, self.L, self.lids, self.out = used, np.random.default_rng(seed), level, [np.array(shifted(l, .105)) for l in lids], []

    def _hidden(self, a0, a1, s0, s1):
        def inside(p, x, y): q = np.roll(p, -1, 0); hit = (p[:, 1] > y) != (q[:, 1] > y); return np.sum(hit & (x < (q[:, 0] - p[:, 0]) * (y - p[:, 1]) / np.where(hit, q[:, 1] - p[:, 1], 1) + p[:, 0])) % 2 == 1
        return any(all(inside(l, a, s) for a in (a0, a1) for s in (s0, s1)) for l in self.lids)

    def fill(self, a0, a1, s0, s1, high=.10):
        for u in self.used:
            if u[0] < a1 - .004 and u[2] > a0 + .004 and u[1] < s1 - .004 and u[3] > s0 + .004:
                for axis, at in ((0, u[0]), (0, u[2]), (1, u[1]), (1, u[3])):
                    lo, hi = ((a0, a1), (s0, s1))[axis]
                    if lo + .004 < at < hi - .004:
                        self.fill(*((a0, at, s0, s1) if axis == 0 else (a0, a1, s0, at)), high); self.fill(*((at, a1, s0, s1) if axis == 0 else (a0, a1, at, s1)), high); return
                return
        w, h = a1 - a0, s1 - s0
        if min(w, h) < (.07 if self.L == 0 else .16): return
        hidden = self._hidden(a0, a1, s0, s1)
        if max(w, h) > (.80 if self.L == 0 else 1.1) or (not hidden and max(w, h) > (.58 if self.L == 0 else 1.0) and self.dice.random() < .58):
            k = self.dice.choice((.33, .5, .5, .67)); parts = ((a0, a0 + w * k, s0, s1), (a0 + w * k, a1, s0, s1)) if w * self.dice.uniform(.7, 1.1) > h else ((a0, a1, s0, s0 + h * k), (a0, a1, s0 + h * k, s1))
            for p in parts: self.fill(*p, high)
        elif hidden: return
        else: self._cell(a0 + .008, a1 - .008, s0 + .008, s1 - .008, high)

    def _cell(self, a0, a1, s0, s1, high):
        d, w, h = self.dice, a1 - a0, s1 - s0; kind = d.random(); n = high * d.choice((.30, .45, .60)); skin = d.choice((FRAME, FRAME, SKIN, PLASTIC_DARK)); add = self.out.append
        if self.L or min(w, h) < .10: add(chunk(a0, a1, s0, s1, 0, n, skin, 0 if self.L or max(w, h) < .3 else .010)); return
        if kind < .17:
            add(chunk(a0, a1, s0, s1, 0, high * .22, FRAME, 0)); long = w >= h; k = int(np.clip((w if long else h) / .070, 3, 5)); step = (w if long else h) / k
            for i in range(k): add(chunk(*((a0 + step * (i + .2), a0 + step * (i + .8), s0 + .01, s1 - .01) if long else (a0 + .01, a1 - .01, s0 + step * (i + .2), s0 + step * (i + .8))), high * .2, n + high * .2, skin, 0))
        elif kind < .31:
            k = int(np.clip(h / .07, 2, 3)); step = h / k; r = min(step * .36, high * .36)
            for i in range(k):
                y = s0 + step * (i + .5); add(Solid([(a, y + r * math.cos(t), .004 + r + r * math.sin(t)) for a in (a0, a1) for t in np.linspace(-.4, math.pi + .4, 5)], [(j, j + 5, j + 6, j + 1) for j in range(4)] + [tuple(range(5)), tuple(range(9, 4, -1))], RUBBER if i % 2 else FRAME, "Hide"))
            for a in (a0 + w * .15, a1 - w * .15): add(chunk(a - .016, a + .016, s0, s1, 0, 2 * r + .014, FRAME, .006))
        elif kind < .62:
            add(chunk(a0, a1, s0, s1, 0, n, skin, .010)); i = min(w, h) * .22; add(chunk(a0 + i, a1 - i, s0 + i, s1 - i, n - .002, min(high, n + .025), FRAME if skin != FRAME else SKIN, .008 if min(w, h) > .26 else 0))
        elif kind < .74 and min(w, h) > .14:
            add(chunk(a0, a1, s0, s1, 0, n, skin, .010))
            for a, s in ((a0 + .035, s0 + .035), (a1 - .035, s1 - .035)): self.out += bolt(a, s, n, .012, STEEL)
        else: add(chunk(a0, a1, s0, s1, 0, n, skin, .010))


class Deck(Part):
    """The hull under the armour: skin with windows and slots, guide bars, lamps, pipes, the keel it stands on and feet for the other sides, and small machinery on all that is left.
    The long sides reach to a = +-END and s = +-3.0 and are made once; the top and bottom facets and both ends stand by themselves."""
    END, STAND = 3.2, SIZE[1] / 2 - .025 - HULL                                              # STAND: how high keel and feet are
    DOCKS = ((-3.62, 0), (3.62, 0), (-3.62, 7.2), (3.62, 7.2), (-3.62, 3.6), (3.62, 3.6))     # a, s: between the end plates, where no plate comes by

    def solids(self):
        e = self.END; doubled, alone = [q for p, twice in ARMOUR() if twice for q in p.slots], [q for p, twice in ARMOUR() if not twice for q in p.slots]
        side = BODY.wrap(self._side(doubled)); out = side + half_turn(side)
        return out + BODY.wrap(self._flat(3.6, [q for q in alone if abs(q[1] - 3.6) < .6 and abs(q[0]) < e], self._spine()) + self._flat(-3.6, [q for q in alone if abs(q[1] + 3.6) < .6 and abs(q[0]) < e], self._keel()) + self._ends([q for q in alone if abs(q[0]) > e])) + ROUND.wrap(self.hinges) + STRAIGHT.wrap([s for at in self.DOCKS for s in self._foot(*at)])

    # ---- tools
    def _start(self, seed, lids=()):
        """A new part of the hull. lids: the plates (Scale) that lie over it."""
        self.used, self.seed, self.lids = [], seed, [at_s(p.line, turned_) for p in lids for turned_ in (0, 14.4)]
    def _keep(self, points, by=.02): a0, s0, a1, s1 = box_of(points); self.used += [(a0 - by, s0 - by + q, a1 + by, s1 + by + q) for q in (-14.4, 0, 14.4)]
    def _bevel(self, b): return b if self.L == 0 else 0

    def _slot(self, a, s, wa, ws):
        """A slot for a rod: (hole in the skin, its collar and the light at its bottom)."""
        hole = soft(rect(a - wa / 2, a + wa / 2, s - ws / 2, s + ws / 2), .03, 1); self._keep(hole, .035)
        return hole, [plate(shifted(hole, -.03), 0, .045, FRAME, self._bevel(.010), [hole])] + ([lit([(a - wa / 2, s), (a + wa / 2, s)], ws, -.345)] if self.L == 0 else [])

    def _hull(self, a0, a1, s0, s1, slots, windows=()):
        made = [self._slot(*q) for q in slots] if self.L < 2 else []; return [plate(rect(a0, a1, s0, s1), -.07, 0, SKIN, 0, list(windows) + [h for h, _ in made])] + [s for _, c in made for s in c]

    def _machinery(self, regions):
        """regions: (a0, a1, s0, s1, how high it may stand)."""
        if self.L > 1: return []
        m = Mosaic(self.used, self.seed, self.L, self.lids)
        for r in regions: m.fill(*r)
        return m.out

    def _dock(self, a, s):
        """The base of a foot, on the flats between the end plates."""
        self._keep(rect(a - .17, a + .17, s - .36, s + .36)); L = self.L
        return [scale(rect(a - .16, a + .16, s - .35, s + .35), 0, .17, .035, FRAME, L, rim=FRAME)] + ([m for q in (-1, 1) for p in (-1, 1) for m in bolt(a + .105 * p, s + .295 * q, .17, .014, STEEL)] if L == 0 else [])

    def _foot(self, a, s):
        """What the drive holds on to a wall or a ceiling with: small, and shaped like the keel it stands on."""
        out = self._pedestal([(-.12, -.18), (-.06, -.25), (.06, -.25), (.12, -.18), (.12, .18), (.06, .25), (-.06, .25), (-.12, .18)], .15)
        if self.L < 2: out.append(plate(rect(-.075, .075, -.115, .115), self.STAND - .045, self.STAND, RUBBER, .010 if self.L == 0 else 0))
        return moved(out, None, (a, s, 0))

    def _pedestal(self, foot, low=0):
        """A block that narrows to its top, as high as a rubber on it leaves room for. foot: its outline (a, b) round nought; low: where it begins."""
        top = self.STAND; rows = [(foot, low), (foot, low + .10), ([(a * .955, b * .84) for a, b in foot], low + .13), ([(a * .80, b * .60) for a, b in foot], top - .055), ([(a * .795, b * .55) for a, b in foot], top - .035)]; v = [(a, b, n) for p, n in rows for a, b in p]; k = len(foot)
        return [Solid(v, [(r * k + i, r * k + (i + 1) % k, (r + 1) * k + (i + 1) % k, (r + 1) * k + i) for r in range(len(rows) - 1) for i in range(k)] + [tuple(range((len(rows) - 1) * k, len(rows) * k))], FRAME)]

    def _hoop(self, a0, a1, s0=-3.6, s1=10.8):
        """A frame that runs round the whole hull, with a clamp on every facet."""
        out = [scale(rect(a0, a1, s0, s1), 0, .155, .03, FRAME, self.L, rim=FRAME)]; self._keep(rect(a0, a1, s0, s1), .008)
        if self.L == 0: out += [m for i in range(-2, 10) for m in [chunk(a0 + .025, a1 - .025, i * FACET - .13, i * FACET + .13, .15, .178, SKIN, .010)] + bolt((a0 + a1) / 2, i * FACET + .22, .155, .014, STEEL)]
        return out

    def _cheeks(self, p):
        """The still half of a plate's hinge: a foot with two cheeks at every barrel."""
        out = []
        for s in p.knuckles:
            a = p.hinge; self._keep(rect(a - .09, a + .09, s - .13, s + .13), 0); self._keep(rect(*sorted((a, a + (.24 if p.a > a else -.24))), s - .06, s + .06), 0); out += [chunk(a - .085, a + .085, s - .125, s + .125, 0, PIN - .06, FRAME, .006)] + [chunk(a - .065, a + .065, s + q * .098 - .022, s + q * .098 + .022, .02, PIN + .055, FRAME, .010) for q in (-1, 1)] + [m for q in (-1, 1) for m in moved(bolt(0, 0, .120, .022, STEEL, self.L), turn("x", -90 * q), (a, s, PIN))]
        return out

    def _under(self, plates_, inset=.095):
        """Lines of light on the hull along the straight edges of the plates that lie over it: a glow in the gaps while they are closed, bright when they lift."""
        out = []
        for p in plates_ if self.L < 2 else ():
            q = shifted(p.line, inset)
            for (a0, s0), (a1, s1) in zip(q, q[1:] + q[:1]):
                if min(abs(a1 - a0), abs(s1 - s0)) > .03 or math.dist((a0, s0), (a1, s1)) < .30: continue
                box = (min(a0, a1) - .03, min(s0, s1) - .03, max(a0, a1) + .03, max(s0, s1) + .03)
                if any(u[0] < box[2] and u[2] > box[0] and u[1] < box[3] and u[3] > box[1] for u in self.used): continue
                out.append(lit([(a0, s0), (a1, s1)], .034, .022)); self._keep([box[:2], box[2:]], 0)
        return out

    def _dark(self, plates_):
        """Larger dark plates among the small machinery: (outline, height)."""
        out = []
        for line, high in plates_: out.append(scale(line, 0, high, .028, FRAME, self.L, rim=FRAME, broad=1.4)); self._keep(line, .004)
        return out

    # ---- the long side
    def _side(self, slots):
        L = self.L; self._start(11, [p for p, twice in ARMOUR() if twice]); out = self._hull(-self.END, self.END, -3.0, 3.0, slots, [WINDOW]); b = self._bevel
        outer = shifted(WINDOW, -.075); out += [plate(outer, -.22, .085, FRAME, b(.018), [WINDOW]), plate(shifted(WINDOW, -.02), -.30, -.215, FRAME, b(.012), [shifted(WINDOW, .05)])]; self._keep(outer, .006)
        for w in (1, -1): out += self._guide(w)
        lamps = [([(2.98, -.80), (3.10, -.62), (3.10, .62), (2.98, .80)], .15, .13)] + [([(2.36, w * 1.40), (2.54, w * 1.62), (3.12, w * 1.62)], .078, .12) for w in (1, -1)] + [([(-2.62, w * 1.60), (-1.75, w * 1.60)], .036, .09) for w in (1, -1)] + [([(-1.70, w * 2.90), (-.60, w * 2.88)], .030, .07) for w in (1, -1)]
        for path, wide, high in lamps:
            out += lamp(path, wide, high, L, .035 if wide > .03 else .018)
            for i in range(len(path) - 1): self._keep(band(path[i:i + 2], wide + .08, .04))
        out.append(scale([(2.10, -.10), (2.26, -.31), (2.78, -.31), (2.78, .31), (2.26, .31), (2.10, .10)], 0, .13, .03, FRAME, L, rim=FRAME)); self._keep(rect(1.9, 2.80, -.40, .40))     # the console of the screen between the claws
        out += self._pipes(); e = self.END; upper = [([(-3.17, .66), (-2.88, .66), (-2.88, 1.70), (-3.17, 1.70)], .13), ([(-1.72, 1.66), (-1.0, 1.66), (-1.0, 1.96), (-1.42, 1.96), (-1.72, 1.80)], .10), ([(2.74, 1.86), (3.17, 1.86), (3.17, 2.86), (2.34, 2.86), (2.34, 2.72)], .13), ([(1.20, 2.06), (1.72, 1.80), (1.88, 1.80), (1.72, 2.14), (1.20, 2.14)], .12), ([(1.24, 2.34), (1.66, 2.34), (1.52, 2.86), (.98, 2.86)], .12)]
        out += self._dark([(rect(-3.17, -2.88, -.58, .58), .15)] + upper + [(low(q), h) for q, h in upper])
        out += self._under([p for p, twice in ARMOUR() if twice])
        return out + self._machinery([(-e, e, w * 1.2 - .592, w * 1.2 + .592, .12) for w in range(-2, 3)])

    def _guide(self, w):
        """The bar beside the window on which an arm of the fork runs."""
        bar = [(-2.66, 1.10), (-2.56, 1.06), (.20, 1.06), (.34, 1.18), (.34, 1.42), (-2.56, 1.42), (-2.66, 1.38)]; self._keep(bar if w > 0 else low(bar)); out = [scale(bar if w > 0 else low(bar), 0, .150, .03, FRAME, self.L, rim=FRAME)]
        if self.L == 0: out += [chunk(a, a + .16, *sorted((w * 1.13, w * 1.35)), .148, .172, PLASTIC_DARK, .01) for a in (-2.50, -2.28)] + [chunk(-1.98, -.9, *sorted((w * q, w * (q + .03))), .148, .162, STEEL, .004) for q in (1.17, 1.28)]
        return out

    def _pipes(self):
        """Pipes beside the spine, over the whole length, held by clamps."""
        L = self.L; out = []; k = self.steps(7, 5, 4)
        for w in (1, -1):
            for q, r in ((2.955, .024),): out.append(Solid([(a, w * q + r * math.cos(t), .045 + r * math.sin(t)) for a in (-3.1, 3.1) for t in np.linspace(-.6, math.pi + .6, k)], [(j, j + k, j + k + 1, j + 1) for j in range(k - 1)], RUBBER, "Hide")); self._keep(rect(-3.1, 3.1, *sorted((w * (q - .035), w * (q + .035)))), 0)
            for a in (np.arange(-2.8, 3.0, .56) if L == 0 else []): out.append(chunk(a - .03, a + .03, *sorted((w * 2.915, w * 2.992)), 0, .085, FRAME, .010))
        return out

    # ---- top, bottom, ends
    def _flat(self, s, slots, more):
        """The facet along the top or the bottom. more: what stands on it already."""
        e = self.END; hull = self._hull(-e, e, s - .6, s + .6, slots); return hull + more + (self._under([p for p, twice in ARMOUR() if not twice and abs(p.a) < e]) if s > 0 else []) + self._machinery([(-e, e, s - .592, s, .045), (-e, e, s, s + .592, .045)])

    def _spine(self): self._start(23, [p for p, twice in ARMOUR() if not twice]); return []

    def _keel(self):
        """The keel: one long fairing that grows out of the bottom facet and carries the drive on two rubber runners."""
        L = self.L; self._start(31, [p for p, twice in ARMOUR() if not twice]); top = self.STAND; foot = [(-3.08, -.30), (-2.86, -.50), (2.86, -.50), (3.08, -.30), (3.08, .30), (2.86, .50), (-2.86, .50), (-3.08, .30)]; self._keep(at_s(foot, -3.6), .01)
        out = self._pedestal(foot)
        if L < 2: out += [plate(rect(a - .86, a + .86, w * .15 - .075, w * .15 + .075), top - .045, top, RUBBER, .012 if L == 0 else 0) for a in (-1.35, 1.35) for w in (1, -1)]
        if L == 0:      # ribs on both flanks
            for w in (1, -1): out += [Solid([(a + q, w * y, n) for q in (-.035, .035) for y, n in ((.42, .12), (.43, .17), (.31, top - .07), (.29, top - .07))], [(0, 1, 2, 3)[::w], (4, 7, 6, 5)[::w], (1, 5, 6, 2)[::w]], FRAME, "Hide") for a in np.arange(-2.2, 2.3, .20)]
        return moved(out, None, (0, -3.6, 0))

    def _ends(self, slots):
        """Both ends, a quarter at a time, each with one corner plate over its middle."""
        self._start(47, [p for p, twice in ARMOUR() if not twice]); out = []; e = self.END
        for q in range(4):
            s = -3.6 + 3.6 * q; mine = [(a, b, x, y) for a, b, x, y in slots if s < b < s + 3.6 or s < b + 14.4 < s + 3.6]; mine = [(a, b if b > s else b + 14.4, x, y) for a, b, x, y in mine]
            out += self._hull(-4.80, -e, s, s + 3.6, [m for m in mine if m[0] < 0]) + self._hull(e, 5.06, s, s + 3.6, [m for m in mine if m[0] > 0])
        for a, s in self.DOCKS: out += self._dock(a, s)
        for a0, a1 in ((-3.36, -3.22), (3.22, 3.36)): out += self._hoop(a0, a1)
        self.hinges = [q for p, twice in ARMOUR() if not twice and self.L < 2 for q in self._cheeks(p)]
        for q in range(4): self.used += [(-4.68, 3.6 * q - 3.6 - .80, -4.14, 3.6 * q - 3.6 + .80), (-4.05, 3.6 * q - 3.6 - .74, -3.79, 3.6 * q - 3.6 + .74), (3.88, 3.6 * q - 3.6 - .72, 4.84, 3.6 * q - 3.6 + .72)]
        out += self._under([p for p, twice in ARMOUR() if not twice and abs(p.a) > e])
        rows = [(a0, a1, 1.2 * i - .592, 1.2 * i + .592, .12) for i in range(-3, 9) for a0, a1 in ((-4.68, -4.12), (-4.08, -e), (e, 3.76), (3.80, 4.37), (4.41, 4.80))]     # clear of the folds
        return out + self._machinery(rows)
