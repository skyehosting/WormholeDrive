"""MILITARY: the cage of tubes, the engine in it, the magazines, and what every other part goes by: the measures."""
from armour_kit import *

X, Y = 2.475, 3.725     # so far out its armour goes; its ports end where its cells do
TUBE, TUBE_R = (2.14, 3.04), 0.22               # the four long tubes: x, y, radius
FRAME = (2.10, 2.28)                            # the side frames, from and to
RAILS = [(sx * 1.26, sy * 1.26) for sx in (1, -1) for sy in (1, -1)]
STATIONS, RING_SIZES = (-2.2, -1.1, 0.0, 1.1, 2.2), ("Small", "Medium", "Large", "Medium", "Small")
CELLS, CELL_Y, CELL_R = [(i - 2.5) * 0.92 for i in range(6)], 2.47, 0.335   # cartridges: z, height, radius
LENS_R, LENS_N = 1.15, 3.15                     # radius of the glass, how far out its ring stands (55 cm behind the front)
MOUTH = 1.30                                    # radius of the throat ring, which hides the open blades, tips and all
FANS, FAN_R, FAN_TURNS = ((-1.02, 2.46), (1.02, 2.46)), 0.44, 3
WINDOW = [(-2.62, -.82), (-2.02, -1.42), (2.02, -1.42), (2.62, -.82), (2.62, .82), (2.02, 1.42), (-2.02, 1.42), (-2.62, .82)]


# ---------------------------------------------------------------- the cage
class Cage(Part):
    """What carries everything: tubes, lugs, clamps, side frames, bulkheads, bridges."""
    def solids(self):
        L, out = self.L, []
        for sx in (1, -1):
            for sy in (1, -1): out.append(pipe([(sx * TUBE[0], sy * TUBE[1], -3.40), (sx * TUBE[0], sy * TUBE[1], 3.40)], TUBE_R, IRON, self.steps(18, 10, 5)))
        quarter = self._lug() + self._clamp()
        out += both(both(quarter + [s for s in mirror(self._lug(), 2)], 0), 1)
        for side in ("left", "right"): out += face(side, self._frame(side))
        for side in ("front", "back"): out += face(side, self._bulkhead())
        return out

    def _lug(self):
        """A forged corner block: it grips the tube, runs down into the post, and ends above in a towing hook. Right, top, back; its thickness along z."""
        o = [(1.76, 2.34, .05), (2.36, 2.34, .05), (2.475, 2.46, .05), (2.475, 3.47, .06), (2.22, 3.725, .06), (1.60, 3.725, .05), (1.46, 3.60, .05), (1.46, 3.44, .04), (1.60, 3.44, .04), (1.67, 3.54, .04), (2.09, 3.54, .05), (2.18, 3.45, .04), (2.18, 3.39, .04), (2.10, 3.31, .04), (1.70, 3.31, .05), (1.56, 3.18, .05), (1.56, 2.98, .05), (1.76, 2.80, .05)]
        out = [plate(soft(o, .05, 2) if self.L == 0 else [q[:2] for q in o], 3.08, 3.66, GUN, self.steps(.045, .04, 0), round_=self.steps(2, 1, 1), back=self.steps(.045, 0, 0), edge="worn")]
        if self.L > 1: return out
        out.append(plate(chamfered(1.86, 2.40, 2.52, 3.22, .12), 3.58, Y - .012, GUN, .04, edge="worn")); out += bolts([(1.97, 2.64), (2.29, 2.64), (2.29, 3.10), (1.97, 3.10)], Y - .0125, .029, self.L)   # end cap over the tube
        if self.L == 0: out += [lathe([(0, -.33), (.045, -.33), (.045, .33), (0, .33)], 8, GUN, "Hide").moved(None, (2.31, 3.42, 3.37))]
        return out

    def _clamp(self):
        """The middle of a tube: a forged saddle with a tongue that locks the side frame."""
        o = chamfered(1.80, X - .014, 2.72, 3.36, 0, .05, .06, .20, .14); out = [plate(o, -.17, .17, GUN, self.steps(.03, .02, 0), back=self.steps(.03, 0, 0), edge="worn")]
        if self.L < 2: out += face("right", [armour(chamfered(-.15, .15, 1.98, 2.80, .06), 2.10, 2.44, .04, .05, GUN, level=self.L)] + bolts([(0, 2.90), (0, 3.08)], X - .0145, .03, self.L)) + self.fine(face("right", moved(h_latch(.16, 2.434, STEEL), None, (0, 2.34, 0))))
        return out

    def _frame(self, side):
        """One casting: a window for the engine (left side only), two for the magazines, four for the shock mounts."""
        n0, n1 = FRAME if side == "left" else (2.02, 2.14); k = self.steps(3, 1, 1); b = self.steps(.028, .02, 0)
        half = [(3.55, -.95), (3.55, .95), (3.50, 1.05), (3.50, 2.62), (3.36, 2.80), (-3.36, 2.80), (-3.50, 2.62), (-3.50, 1.05), (-3.55, .95), (-3.55, -.95), (-3.50, -1.05), (-3.50, -2.62), (-3.36, -2.80), (3.36, -2.80), (3.50, -2.62), (3.50, -1.05)]
        slot = soft(chamfered(-2.76, 2.76, 2.10, 2.74, .08), .04, k); holes = [slot, [(a, -q) for a, q in slot]]
        if side == "left": holes.append(soft(WINDOW, .06, k))
        opening = soft([(2.42, 1.18), (2.98, 1.56), (2.98, 1.92), (2.62, 1.92), (2.24, 1.36)], .05, k)
        for sa in (1, -1) if side == "left" else ():
            for sb in (1, -1): holes.append([(sa * a, sb * q) for a, q in opening])
        out = [plate(soft(half, .05, k), n0, n1, GUN, b, holes if self.L < 1 else ([[(a, b) for a, b in chamfered(-2.76, 2.76, sb * 2.42 - .32, sb * 2.42 + .32, .08)] for sb in (1, -1)] + ([WINDOW] if side == "left" else [])), self.steps(2, 1, 1))]
        ends = [plate(soft(chamfered(3.02, 3.46, 1.12, 2.76, .06), .03, 1), 1.80, 2.11, GUN, 0)]; out += both(both(ends, 0), 1)
        if self.L < 2 and side == "left":
            strut = moved(mount(.125, .36, 4, .030, self.L), turn("y", 90)); strut = moved(strut, turn("z", 45), (2.64, 1.58, 2.02)); out += both(both(strut, 0), 1)
        return out

    def _bulkhead(self):
        """Closes the box behind the armour: black, with a bridge beam above and below."""
        out = [plate(chamfered(-1.90, 1.90, -2.95, 2.95, .2), 2.74, 2.86, BLACK, 0, [circle(1.40, self.steps(32, 16, 8))])]
        beam = soft([(-1.76, 2.98), (1.76, 2.98), (1.76, 3.40), (1.60, 3.56), (.62, 3.56), (.54, 3.48), (-.54, 3.48), (-.62, 3.56), (-1.60, 3.56), (-1.76, 3.40)], .03, self.steps(2, 1, 1))
        top = [plate(beam, 2.98, 3.52, GUN, self.steps(.08, .07, 0), back=self.steps(.03, 0, 0))]
        if self.L < 2: top += both([plate(chamfered(.70, 1.52, 3.52, Y, .07), 3.04, 3.44, BLACK, .03, back=.03)], 0)
        return out + both(top, 1)


# ---------------------------------------------------------------- the engine
class Engine(Part):
    """What the window shows and does not move: the barrel's shell, the needle with its lit channel, rails, ends. World places."""
    def solids(self):
        L = self.L; k = self.steps(40, 24, 10)
        out = [turned([(1.95, -2.76), (2.05, -2.76), (2.05, 2.76), (1.95, 2.76)], IRON, 0, -133, 133, (), k)] + self._needle() + self._ends() + [pipe([(a, b, -2.67), (a, b, 2.76)], .062, BRUSHED, self.steps(10, 6, 3)) for a, b in RAILS]
        if L > 1: return out
        for z in (-1.65, -.55, .55, 1.65): out.append(turned([(1.80, z - .07), (1.955, z - .10), (1.955, z + .10), (1.80, z + .07)], GUN, 0, -36, 36, (), self.steps(12, 5)))   # ribs of the lining
        for sy in (1, -1): out += [plate(rect(-2.66, 2.70, -.03, .03), 1.31, 1.71, GUN, .015).moved(FACE["left"], (0, sy * 1.475, 0))]   # sills between the reveal and the shell
        for g in (-27, 27): out.append(plate(rect(-2.6, 2.6, -.028, .028), 0, .012, GLOW, 0, kind="Hide").moved(cols((0, 0, 1), (0, 1, 0), (-1, 0, 0)), (1.93, 0, 0)).moved(turn("z", g)))
        for g in (-13, 0, 13):
            out += [pipe([(1.86 * math.cos(math.radians(g)), 1.86 * math.sin(math.radians(g)), z) for z in (-2.7, 2.7)], .052, COPPER if g else BRAID, self.steps(8, 5))]
        for g in (-62, 62, -112, 112): out.append(turned([(1.915, -2.6), (1.955, -2.6), (1.955, 2.6), (1.915, 2.6)], GUN, 0, g - 9, g + 9, (), 2))
        return out

    @staticmethod
    def radius(z): return .17 + .33 * (z + 2.45) / 4.75

    def _needle(self):
        r = self.radius; k = self.steps(16, 10, 6); z0, z1 = -2.45, 2.30; out = [lathe([(0, z0), (r(z0) * .74, z0), (r(z1) * .74, z1), (0, z1)], k, CORE)]
        for i in range(6):
            t = [math.radians(60 * i + w) for w in (-21, 21)]; pts = [(q * r(z) * math.cos(v), q * r(z) * math.sin(v), z) for z in (z0, z1) for q, vs in ((.70, t), (1.0, t[::-1])) for v in vs]
            out.append(Solid(pts, [(0, 1, 2, 3), (7, 6, 5, 4), (4, 5, 1, 0), (5, 6, 2, 1), (6, 7, 3, 2), (7, 4, 0, 3)], BRUSHED if i % 2 else BLACK))
        for z in (-1.65, -.55, .55, 1.65):
            q = r(z); out.append(lathe([(q * .8, z - .12), (q + .06, z - .12), (q + .06, z + .12), (q * .8, z + .12)], k, GUN)); out += self.fine([lathe([(q + .05, z - .055), (q + .095, z - .045), (q + .095, z + .045), (q + .05, z + .055)], k, COPPER)])
        return out

    def _ends(self):
        k = self.steps(28, 14, 8); out = [lathe([(0, -2.68), (.60, -2.68), (.60, -2.655), (.40, -2.59), (.26, -2.52), (.20, -2.44), (0, -2.44)], k, COPPER), lathe([(0, 2.28), (.56, 2.28), (.64, 2.34), (.64, 2.60), (.92, 2.64), (.92, 2.78), (0, 2.78)], k, GUN)]
        out += [turned([(0, z - .03), (1.96, z - .03), (1.96, z + .03), (0, z + .03)], GUN, 0, steps=k) for z in (-2.69, 2.78)]
        if self.L < 2:
            out += [turned([(1.66, z - .05), (1.95, z - .05), (1.95, z + .05), (1.66, z + .05)], GUN, 0, -133, 133, (), k) for z in (2.70,)] + [lathe([(.63, z - .03), (.71, z - .03), (.71, z + .03), (.63, z + .03)], k, COPPER) for z in (2.42, 2.53)]
            out += [lathe([(.91, 2.69), (.935, 2.69), (.935, 2.74), (.91, 2.74)], k, CORE)]
        return out


# ---------------------------------------------------------------- the magazines
class Magazine(Part):
    """A row of six capacitor cartridges lying across the block like shells in a rack; heads at -x, breeches at +x. World places; the lower row is this one mirrored, its numbers put on apart."""
    def solids(self):
        out = []
        for i, z in enumerate(CELLS):
            for s in (1, -1): out += [q.moved(FACE["left"], (0, s * CELL_Y, z)) for q in self._cell(i + 1, s > 0)]
        for s in (1, -1): out += face("left", [m.moved(None, (0, s * CELL_Y, 0)) for m in self._rack()]) + face("right", [m.moved(None, (0, s * CELL_Y, 0)) for m in self._rack(True)])
        return out

    def _cell(self, number, top):
        """One cartridge along n: a steel flask with bands, an olive head with a sunk face, a pull handle, a lamp."""
        L, r = self.L, CELL_R; k = self.steps(18, 10, 6)
        if L > 1: return [lathe([(0, 1.6), (r * .9, 1.6), (r * .9, 2.16), (0, 2.16)], k, GUN)]
        out = [lathe([(0, -1.9), (r - .02, -1.9), (r - .02, 1.90), (0, 1.90)], k if top else 8, BRUSHED), turned([(r - .10, 1.88), (r, 1.88), (r, 2.17), (r - .035, 2.21), (r - .085, 2.21), (r - .10, 2.17)], OLIVE, 0, worn=(2,), steps=k), lathe([(0, 1.9), (r - .095, 1.9), (r - .095, 2.12), (0, 2.12)], k, PLASTIC_DARK)]
        out += [turned([(r - .03, z - .06), (r + .004, z - .05), (r + .004, z + .05), (r - .03, z + .06)], COPPER, 0, 0, 180, (), k) for z in ((-.95, .95) if top else ())]
        out += [plate(soft([(-.19, -.045), (.19, -.045), (.19, .045), (-.19, .045)], .03, 1), 2.23, 2.29, STEEL, .014)] + [plate(rect(s * .15 - .03, s * .15 + .03, -.03, .03), 2.11, 2.24, STEEL, 0) for s in (-1, 1)]
        if L == 1: return out[:3] + [plate(rect(-.19, .19, -.045, .045), 2.13, 2.29, STEEL, 0)]
        if L == 0: out += decal(f"st{number}", .10, None, 0, -.145, 2.122) + [plate(rect(-.05, .05, .125, .155), 2.115, 2.130, RING, 0, kind="Hide")]
        return out

    def _rack(self, breech=False):
        """The casting the shells sit in, with a locking finger between every two."""
        k = self.steps(24, 12, 6); hole = CELL_R + .012; out = [plate(rect(-2.90, 2.90, -.46, .42), 1.78, 1.94, IRON, 0, [circle(hole, k, (z, 0)) for z in CELLS] if self.L < 1 and not breech else ())] if self.L < 1 or breech else [plate(rect(-2.90, 2.90, -.46, .42), 1.78, 1.88, IRON, 0)]
        if self.L < 2 and not breech: out += [s.moved(None, (z, 0, 0)) for z in [c + .46 for c in CELLS[:-1] if abs(c + .46) > .1] for s in [armour(chamfered(-.085, .085, -.31, .31, .05), 1.93, 2.20, .035, .06, GUN, level=self.L)] + bolts([(0, -.19), (0, .19)], 2.20, .022, self.L)]
        if breech and self.L == 1: out += [plate(octagon(.29, (z, 0)), 1.93, 2.16, OLIVE, .05) for z in CELLS]
        if breech and self.L < 1:
            for z in CELLS: out += moved([armour(octagon(.29), 1.93, 2.16, .05, .06, OLIVE, level=self.L), plate(octagon(.12), 2.15, 2.20, GUN, .02)] + self.fine([plate(rect(-.20, .20, -.028, .028), 2.19, 2.225, STEEL, .008)]), None, (z, 0, 0))
        return out
