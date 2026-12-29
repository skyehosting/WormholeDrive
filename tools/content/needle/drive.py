"""The look of the big wormhole drive: the Needle. A cage with one closed wall; a dark spike through it; five heavy coil rings
that slide along the spike on four rails and turn. Own work from the first corner to the last, in the game's materials.

Everything is built per level of detail: 0 close by, 1 and 2 plainer, 3 a few hundred triangles, 4 a painted box far away."""
import math
import numpy as np
from solids import SIDES, Solid, bar, box, lathe, picture, rectangle, slab, tube, turn

PAINT, DARK, DULL, BRUSHED, CHROME = "PaintedMetalColorable", "PaintedMetalDarker", "MetalDull", "BrushedMetal", "Chrome"
RUBBER, GLOW, LAMP, SCREEN, GRATING, STICKER = "Rubber", "EmissiveWhite", "EmissiveGreen", "Terminal", "GratingMetallic", "AtlasDecal_Stickers02"
MATERIALS = {
    PAINT: "be89c5c3-25ce-42e9-93f9-72ba32c3d8a7", DARK: "cb933a73-bce4-4224-a7d8-c5083935dac8", DULL: "0e9e7d42-9533-47ed-b814-cf4be55b6aa8",
    BRUSHED: "0c3be477-8bff-4e2c-8a0e-d7d842905ae9", CHROME: "3312f76c-b118-4616-bd95-adfb9b59a996", RUBBER: "ea603341-6e46-42f7-afae-ce60b8848ec5",
    GLOW: "8ffced10-c911-4a5a-921f-075ee31ca2cc", LAMP: "78f2cbaa-112e-4068-99e7-c146d4da58f2", SCREEN: "60363146-c219-42d4-ba67-eceb934647ce",
    GRATING: "2cc33fe2-00c5-4a64-a648-d1ea7aa8e3ee", STICKER: "c3e749ff-35ff-469c-b7ae-84a5a5d829b3", "FracturedMaterial01": "0f2772fd-72d6-4ee9-9211-38d1781ba8b9"}

# The visible outside stays 2.5 cm under the block's true outside, so that nothing seen can add or hide a mount face.
X, Y = 2.475, 3.725
AXIS = np.array((-0.15, 0.0, 0.0))   # the needle and the rings, a bit away from the wall
RAILS = [(sx * 1.26, sy * 1.26) for sx in (1, -1) for sy in (1, -1)]
STATIONS = (-2.2, -1.1, 0.0, 1.1, 2.2)  # where each ring's way has its middle, along z
RING_SIZES = ("Small", "Medium", "Large", "Medium", "Small")
SLIDE = 0.4                             # how far a ring slides
STEPS = (48, 24, 16, 8, 8)              # how round, per level
NEEDLE_PIECE, CORE_PIECE = "Fracture_15", "Fracture_14"  # without either the drive stops
RING_PIECES = ("Fracture_09", "Fracture_10", "Fracture_11", "Fracture_12", "Fracture_13")
TERMINALS = {"Terminal_01": "-x", "Terminal_02": "+y", "Terminal_03": "-y", "Terminal_04": "-z", "Terminal_05": "+z"}
CAUTION_MOVING_PARTS, STRIPES, MAGNET = (0.901, 0.545, 0.982, 0.622), (0.0, 0.9235, 0.5, 0.9525), (0.167, 0.648, 0.264, 0.750)


def on(side, solids, by=(0, 0, 0)):
    return [s.moved(SIDES[side], by) for s in solids]


def terminal_places():
    """Where a player can use each screen: a box from a little behind it to just outside the block, straight from the solids."""
    out = {}
    for s in Body(0).solids():
        if s.section:
            size, at = s.verts.max(0) - s.verts.min(0), s.middle(); flat = int(np.argmin(size)); outside = (X, Y, Y)[flat] + 0.055
            size[flat] = 0.2; at[flat] = math.copysign(outside - 0.1, at[flat])
            out[s.section] = {"at": [round(float(v), 4) for v in at], "size": [round(float(v), 3) for v in size]}
    return out


def disc_solid(r, n0, n1, steps, material, bevel=0.0, kind="", at=(0, 0)):
    low = [(0, n0), (r, n0)]; high = [(r - bevel, n1), (0, n1)]
    return lathe(low + ([(r, n1 - bevel)] if bevel else []) + high, steps, material, kind).moved(by=(at[0], at[1], 0))


def ring_outline(r0, r1, half, bevel):
    if bevel <= 0:
        return [(r0, -half), (r1, -half), (r1, half), (r0, half)]
    b = bevel
    return [(r0 + b, -half), (r1 - b, -half), (r1, -half + b), (r1, half - b), (r1 - b, half), (r0 + b, half), (r0, half - b), (r0, -half + b)]


class Body:
    """The part of the drive that stands still, at one level of detail."""

    def __init__(self, level):
        self.level, self.steps = level, STEPS[level]
        self.bevel = lambda b: b if level == 0 or (level == 1 and b >= 0.04) else 0.0

    def solids(self):
        if self.level >= 4:
            return [box(-X, X, -Y, Y, -Y, Y, PAINT)]
        out = self._wall() + self._front()
        for side in ("+y", "-y", "+z", "-z"):
            out += on(side, self._side(side))
        out += [s.of_piece(NEEDLE_PIECE) for s in self._needle()] + self._rails()
        if self.level <= 2:
            out += self._inside()
        return out

    def core(self):
        """The machine on the wall behind the needle: one of the two pieces the drive can't do without."""
        b = self.bevel; octagon = lambda r: [(r * math.cos(math.radians(22.5 + 45 * i)), r * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
        out = [slab(octagon(0.95), -1.96, -1.62, DARK, b(0.06), "", 0)]
        if self.level <= 2:
            out += [slab(octagon(0.62), -1.64, -1.54, BRUSHED, b(0.03), "", 0), slab(octagon(0.34), -1.55, -1.515, GLOW, 0, "Hide")]
        if self.level <= 1:
            out += [box(-0.07, 0.07, 0.66, 0.9, -1.64, -1.55, CHROME, b(0.02)).moved(turn("z", 45 * i)) for i in range(8)]
        return [s.of_piece(CORE_PIECE) for s in on("-x", out)]

    # -- the closed wall
    def _wall(self):
        b, L = self.bevel, self.level
        out = [box(-3.62, 3.62, -3.62, 3.62, 1.95, 2.36, DARK, b(0.05), "Frame")]
        edges = (-Y, -1.0, 1.0, Y); gap = 0.02 if L <= 2 else 0
        for i in range(3):
            for j in range(3):
                if (i, j) != (1, 1) and L <= 2:
                    lo_a, hi_a = edges[i] + gap * (i > 0), edges[i + 1] - gap * (i < 2); lo_b, hi_b = edges[j] + gap * (j > 0), edges[j + 1] - gap * (j < 2)
                    out.append(box(lo_a, hi_a, lo_b, hi_b, 2.33, X, PAINT, b(0.045)))
        if L == 3:
            out.append(box(-Y, Y, -Y, Y, 2.36, X, PAINT))
        else:
            out += self._port(2.30, X - 0.03, 0.96)
        return on("+x", out)

    def _port(self, n0, n1, half):
        """A flat place of 1.5 m in the middle of a side, for a conveyor one day."""
        b = self.bevel
        out = [box(-half, half, -min(half, 0.84), min(half, 0.84), n0, n1 - 0.03, DARK, b(0.05), "Frame"), slab(rectangle(-0.75, 0.75, -0.75, 0.75, 0.14 if self.level < 2 else 0), n1 - 0.06, n1, BRUSHED, b(0.02), "Support", 0)]
        if self.level <= 1:
            out.append(lathe([(0.50, n1 - 0.01), (0.58, n1 - 0.01), (0.565, n1 + 0.008), (0.515, n1 + 0.008)], self.steps // 2, DULL, "Hide"))
        if self.level == 0:
            out += [disc_solid(0.035, n1 - 0.01, n1 + 0.012, 6, DULL, 0.006, "Hide", (0.66 * sx, 0.66 * sy)) for sx in (-1, 1) for sy in (-1, 1)]
            out += [disc_solid(0.035, n1 - 0.01, n1 + 0.012, 6, DULL, 0.006, "Hide", p) for p in ((0.66, 0), (-0.66, 0), (0, 0.66), (0, -0.66))]
        return out

    # -- the front with the round opening
    def _front(self):
        b, L = self.bevel, self.level; arc = {0: 14, 1: 8, 2: 5, 3: 3}[L]
        out = []
        for q in range(4):
            out.append(self._corner_plate(2.74, 3.66, q * 90, 90, arc, 1.93, 2.36, DARK, b(0.04), "Frame"))
        if L == 3:
            out += [self._corner_plate(2.74, Y, q * 90, 90, arc, 2.36, X, PAINT, 0, "") for q in range(4)]
            return on("-x", out)
        for q in range(4):
            out += [s.moved(turn("z", 90 * q)) for s in self._corner_armour(max(3, arc - 4))]
        for q in range(4):
            if q == 2:
                continue  # the terminal stands there
            out.append(slab(self._between(2.90, 3.68, -15, 15, 4), 2.33, 2.44, DARK, b(0.03), "").moved(turn("z", 90 * q)))
            if L <= 1:
                out += [box(3.36, 3.42, c - 0.16, c + 0.16, 2.43, 2.452, LAMP, 0, "Hide").moved(turn("z", 90 * q)) for c in (-0.45, 0, 0.45)]
        r = [(2.62, 2.02), (2.90, 2.02), (2.90, 2.40), (2.85, 2.45), (2.74, 2.45), (2.62, 2.33)]
        out.append(lathe(r if L <= 1 else [r[0], r[1], r[3], r[5]], self.steps, BRUSHED, "Support"))
        out.append(lathe([(2.665, 2.36), (2.685, 2.34), (2.735, 2.44), (2.715, 2.455)], self.steps, GLOW, "Hide"))
        if L <= 1:
            for i in range(12):
                out.append(box(2.58, 2.98, -0.13, 0.13, 2.20, 2.472, DARK, b(0.035), "Support").moved(turn("z", 15 + 30 * i)))
        out += self._terminal("Terminal_01", (-3.27, 0.0), 2.33, 2.452)
        if L <= 1:
            out += [picture(0.42, 0.42 * 0.95, STICKER, CAUTION_MOVING_PARTS).moved(by=(3.28, 1.95, X + 0.003)), picture(0.34, 0.31, STICKER, MAGNET).moved(by=(-3.35, -3.32, X - 0.026))]
        return on("-x", out)

    def _corner_armour(self, arc):
        """The armour over one corner of the front: a plate along the ring, and a smaller one over the corner itself."""
        b, L = self.bevel, self.level; cut = 2.62
        along = self._between(2.90, Y, 17.5, 72.5, arc); near = along[:arc + 2] + [(Y, cut), (cut, Y)] + along[-1:]
        out = [slab(near, 2.33, X, PAINT, b(0.045), "", 0)]
        gap = 0.045 if L <= 1 else 0
        out.append(slab([(Y, cut + gap), (Y, Y - 0.10), (Y - 0.10, Y), (cut + gap, Y)], 2.33, X - (0.03 if L <= 1 else 0), PAINT, b(0.05), "", 0))
        if L <= 1:
            for i in range(3):   # louvres along the ring's side of the plate
                d = 4.50 + 0.10 * i; long = 0.36
                out.append(bar((d / 2 ** 0.5 * 1 + long, d / 2 ** 0.5 - long), (d / 2 ** 0.5 - long, d / 2 ** 0.5 + long), 0.035, X - 0.01, X + 0.003, DARK, 0, "Hide"))
        if L == 0:
            for p in ((3.55, 1.45), (3.55, 2.45), (2.45, 3.55), (1.45, 3.55), (3.58, 3.30), (3.30, 3.58)):
                out.append(disc_solid(0.032, X - 0.05, X + 0.003 if sum(p) < 6.5 else X - 0.02, 6, DULL, 0.005, "Hide", p))
        return out

    @staticmethod
    def _between(r, half, a0, a1, arc):
        """An outline between a circle and the square round it, over a range of degrees."""
        angle = lambda i: math.radians(a0 + (a1 - a0) * i / arc)
        inner = [(r * math.cos(angle(i)), r * math.sin(angle(i))) for i in range(arc, -1, -1)]
        edge = lambda t: tuple(half * v / max(abs(math.cos(t)), abs(math.sin(t))) for v in (math.cos(t), math.sin(t)))
        outer = [edge(math.radians(a0))]
        for corner in (45, 135, 225, 315):
            if a0 + 1e-6 < corner < a1 - 1e-6:
                outer.append(edge(math.radians(corner)))
        return inner + outer + [edge(math.radians(a1))]

    def _corner_plate(self, r, half, start, width, arc, n0, n1, material, bevel, kind):
        return slab(self._between(r, half, start % 90, start % 90 + width, arc), n0, n1, material, bevel, kind, 0).moved(turn("z", start - start % 90))

    def _terminal(self, name, at, n0, n1, upside=1):
        """A console a player can walk up to: a screen in a frame."""
        b = self.bevel
        out = [box(-0.34, 0.34, -0.27, 0.27, n0, n1 - 0.03, DARK, b(0.02), "Frame")]
        if self.level <= 1:
            for a0, a1, b0, b1 in ((-0.34, 0.34, 0.21, 0.27), (-0.34, 0.34, -0.27, -0.21), (-0.34, -0.28, -0.21, 0.21), (0.28, 0.34, -0.21, 0.21)):
                out.append(box(a0, a1, b0, b1, n1 - 0.04, n1, BRUSHED, b(0.012), "Support"))
        out.append(picture(0.56, 0.42, SCREEN, (0.02, 0.12, 0.98, 0.84), "Hide", name).moved(by=(0, 0, n1 - 0.024)))
        return [s.moved(turn("z", 0 if upside > 0 else 180), (at[0], at[1], 0)) for s in out]

    # -- the four open sides
    def _side(self, side):
        b, L = self.bevel, self.level; upright = side in ("+y", "-y"); up = -1 if side == "-z" else 1
        end = Y if upright else 3.24           # the upper and lower sides carry the long edges of the block
        a0, a1 = -1.93, 1.97; out = []
        if L == 3:
            for s in (-1, 1):
                out += [box(a0, a1, *sorted((s * 2.0, s * end)), 3.4, Y, PAINT), box(*sorted((s * 1.02, s * 1.95)), -2.0, 2.0, 3.4, Y, PAINT)]
            return out + [box(-1.0, 1.0, -0.8, 0.8, 3.4, 3.62, DARK, 0, "Frame")]
        for s in (-1, 1):
            if upright:  # the long edge: a dark core, armour in three lengths over it
                out.append(box(a0, a1, *sorted((s * 3.28, s * 3.66)), 3.26, 3.66, DARK, b(0.03), "Frame"))
                cuts = (a0, -0.68, 0.72, a1) if L <= 1 else (a0, a1)
                for lo, hi in zip(cuts, cuts[1:]):
                    out.append(box(lo + 0.015, hi - 0.015, *sorted((s * 3.30, s * Y)), 3.30, Y, PAINT, b(0.06)))
            else:
                out.append(box(a0, a1, *sorted((s * 2.86, s * end)), 3.3, 3.69, DARK, b(0.04), "Frame"))
            inner_edge = 3.30 if upright else 2.88
            out.append(box(a0, a1, *sorted((s * 1.98, s * 2.32)), 3.32, 3.70, PAINT, b(0.05)))
            # the lattice between them
            count = 4; step = (a1 - a0 - 0.2) / count
            for i in range(count):
                p, q = a0 + 0.1 + step * i, a0 + 0.1 + step * (i + 1); low, high = s * 2.27, s * inner_edge
                out.append(bar((p, low if i % 2 else high), (q, high if i % 2 else low), 0.17, 3.38 - 0.004 * i, 3.65 - 0.004 * i, DARK, b(0.03), "Frame"))
            if L <= 1:
                lo, hi = sorted((s * 2.3, s * inner_edge)); plate = [(a0, lo, 3.43), (a1, lo, 3.43), (a1, hi, 3.43), (a0, hi, 3.43)]
                out.append(Solid(plate + [(x, y, z - 0.01) for x, y, z in plate], [(0, 1, 2, 3), (7, 6, 5, 4)], GRATING, "Support"))
            # the posts beside the slot
            post = sorted((s * 1.04, s * 1.95)); out.append(box(*post, -1.99, 1.99, 3.28, 3.60, DARK, b(0.03), "Frame"))
            for t in (-1, 1):
                out.append(box(post[0], post[1], *sorted((t * 0.02, t * 1.965)), 3.56, Y, PAINT, b(0.05)))
            out.append(box(*sorted((s * 0.97, s * 1.05)), -1.99, 1.99, 3.24, 3.68, BRUSHED, b(0.02), "Support"))
            out.append(box(*sorted((s * 0.955, s * 0.975)), -1.9, 1.9, 3.47, 3.53, GLOW, 0, "Hide"))
            if L <= 1:
                for t in (-1, 1):
                    out.append(picture(0.5, 0.07, STICKER, STRIPES).moved(turn("z", 90), (s * 1.12, t * 1.6, Y + 0.004)))
            if L == 0:
                out += [disc_solid(0.03, 3.6, Y + 0.003, 6, DULL, 0.006, "Hide", (s * 1.82, t * d)) for t in (-1, 1) for d in (0.18, 1.0, 1.8)]
                out += [box(s * 1.5 - 0.2, s * 1.5 + 0.2, t * 1.0 - 0.02, t * 1.0 + 0.02, Y - 0.01, Y + 0.004, DARK, 0, "Hide") for t in (-1, 1)]
        out += self._port(3.28, 3.69, 0.98)
        name = next(n for n, s in TERMINALS.items() if s == side)
        out += self._terminal(name, (0.0, up * 1.10), 3.34, 3.69, up)
        # what carries the needle and the rails, behind the port
        out.append(lathe([(0.0, 2.96), (0.44, 2.96), (0.62, 3.10), (0.62, 3.30), (0.0, 3.30)], max(8, self.steps // 2), DULL, "Support").moved(by=(AXIS[0], 0, 0))) if not upright else None
        if not upright:
            centre = np.array((AXIS[0], 0.0))
            for i, (ra, rb) in enumerate(RAILS):
                p = np.array((ra, rb)); out.append(bar(centre + p * 0.3, centre + p * 1.06, 0.24, 3.06 - 0.003 * i, 3.30, DARK, b(0.04), "Support"))
                if L <= 1:
                    out.append(disc_solid(0.17, 2.98, 3.2, max(8, self.steps // 3), BRUSHED, b(0.03), "Support", centre + p).moved(turn("x", 0)))
        return out

    # -- the spike
    def _needle(self):
        steps = max(8, self.steps // 2)
        line = [(0.40, 3.0), (0.40, 2.86), (0.20, 2.78), (0.20, 2.66), (0.46, 2.52), (0.46, 2.30), (0.11, -2.55), (0.11, -2.80), (0.24, -2.90), (0.24, -3.0)]
        if self.level >= 3:
            line = [(0.40, 3.0), (0.46, 2.4), (0.11, -2.6), (0.24, -3.0)]
        out = [lathe([(0, -3.0)] + line[::-1] + [(0, 3.0)], steps if self.level < 3 else 6, DARK).moved(by=AXIS)]
        if self.level <= 2:
            for z in (-1.65, -0.55, 0.55, 1.65):   # a lit band between every two rings
                r = 0.11 + (0.46 - 0.11) * (z + 2.55) / 4.85
                out.append(lathe([(r - 0.03, z - 0.05), (r + 0.012, z - 0.05), (r + 0.018, z + 0.05), (r - 0.03, z + 0.05)], steps, GLOW, "Hide").moved(by=AXIS))
                if self.level <= 1:
                    for w in (-0.11, 0.11):
                        q = r + w * 0.072
                        out.append(lathe([(q - 0.03, z + w - 0.03), (q + 0.03, z + w - 0.03), (q + 0.03, z + w + 0.03), (q - 0.03, z + w + 0.03)], steps, CHROME).moved(by=AXIS))
        return out

    def _rails(self):
        if self.level >= 3:
            return []
        return [tube([(AXIS[0] + a, b, -3.1), (AXIS[0] + a, b, 3.1)], 0.062, (12, 8, 5)[self.level], CHROME, "Support") for a, b in RAILS]

    # -- what stands on the inside of the wall
    def _inside(self):
        b, L = self.bevel, self.level; out = self.core()
        n = 1.96
        for s in (-1, 1):
            out += on("+x", [box(s * 1.25 - 0.05, s * 1.25 + 0.05, -2.9, 2.9, n - 0.06, n, GLOW, 0, "Hide")])
            if L <= 1:
                for i in range(13 if L == 0 else 7):
                    z = -2.7 + 5.4 * i / (12 if L == 0 else 6)
                    out += on("+x", [box(*sorted((s * 1.42, s * 2.0)), z - 0.035, z + 0.035, n - 0.34, n, DULL, b(0.012), "Support")])
            # a row of capacitors above and below the rings
            for i in range(4):
                z = -2.1 + 1.4 * i; at = (1.42, s * 2.62, z); round_ = max(8, self.steps // 3)
                out.append(lathe(([(0, -0.6), (0.36, -0.6), (0.40, -0.56), (0.40, 0.56), (0.36, 0.6), (0, 0.6)] if L <= 1 else [(0, -0.6), (0.4, -0.6), (0.4, 0.6), (0, 0.6)]), round_, DULL, "Support").moved(by=at))
                if L <= 1:
                    for w in (-0.4, 0.4):
                        out.append(lathe([(0.36, w - 0.07), (0.44, w - 0.07), (0.44, w + 0.07), (0.36, w + 0.07)], round_, BRUSHED, "Support").moved(by=at))
                    out.append(lathe([(0.37, -0.03), (0.41, -0.03), (0.41, 0.03), (0.37, 0.03)], round_, GLOW, "Hide").moved(by=at))
            if L <= 1:
                for k, (x, y) in enumerate(((0.62, 3.08), (0.36, 3.08), (0.10, 3.08))):
                    path = [(x, s * y, -3.2), (x, s * y, -0.9 - 0.12 * k), (x - 0.1, s * (y - 0.08), -0.6 - 0.12 * k), (x - 0.1, s * (y - 0.08), 0.6 + 0.12 * k), (x, s * y, 0.9 + 0.12 * k), (x, s * y, 3.2)]
                    out.append(tube(path, 0.085, 10 if L == 0 else 5, RUBBER, "Support"))
        return out


def band(r0, r1, half, steps, material):
    """A ring from far away: its outer and inner skin only."""
    whole = lathe(ring_outline(r0, r1, half, 0), steps, material)
    return Solid(whole.verts, [f for i, f in enumerate(whole.faces) if i % 4 in (1, 3)], material)


class Ring:
    """One of the five: a carriage that slides on the rails, and in it a rotor that turns. Its own middle is 0 0 0, its axis z.
    A ring is small to the makers' limits, so its levels get plain fast: 2 a few hundred triangles, 3 only 32."""
    INSIDE = {"Small": 1.08, "Medium": 0.94, "Large": 0.76}
    HALF = {"Small": 0.15, "Medium": 0.20, "Large": 0.26}

    def __init__(self, size, level):
        self.inside, self.half, self.level, self.steps = self.INSIDE[size], self.HALF[size], level, STEPS[level]
        self.bevel = lambda b: b if level == 0 or (level == 1 and b >= 0.035) else 0.0

    def carriage(self):
        L, b = self.level, self.bevel
        if L >= 3:
            return [band(1.50, 1.62, 0.17, 8, DARK)]
        out = [lathe(ring_outline(1.50, 1.62, 0.17, b(0.03)), self.steps, BRUSHED)]
        for i, (x, y) in enumerate(RAILS):
            angle = math.degrees(math.atan2(y, x)); reach = math.hypot(x, y)
            shoe = [box(1.56, reach + 0.13, -0.15, 0.15, -0.22, 0.22, PAINT, b(0.04))]
            if L <= 1:
                shoe += [box(reach - 0.10, reach + 0.10, -0.11, 0.11, -0.25, 0.25, DULL, b(0.02)), box(1.64, 1.70, -0.155, 0.155, -0.10, 0.10, LAMP)]
            out += [s.moved(turn("z", angle)) for s in shoe]
        if L <= 1:
            for i in range(8):
                out.append(box(1.47, 1.655, -0.09, 0.09, -0.19, 0.19, DARK, b(0.02)).moved(turn("z", 22.5 + 45 * i)))
        return out

    def rotor(self):
        L, b, half, r0 = self.level, self.bevel, self.half, self.inside
        if L >= 3:
            return [band(r0, 1.46, half * 0.8, 8, DARK)]
        blocks = self._blocks()
        if L == 2:
            return blocks + [lathe(ring_outline(1.22, 1.465, half * 0.7, 0), 10, DARK)]
        out = blocks + [lathe(ring_outline(1.28, 1.465, half * 0.72, b(0.03)), self.steps, DARK), lathe(ring_outline(r0 + 0.05, 1.30, half * 0.55, b(0.03)), self.steps, CHROME)]
        out.append(lathe([(r0 + 0.02, -0.035), (r0 + 0.07, -0.035), (r0 + 0.07, 0.035), (r0 + 0.02, 0.035)], self.steps, GLOW))
        return out

    def _blocks(self):
        """The coils: twelve blocks round the ring, every fourth one heavier and in the ship's paint, so that turning shows."""
        L, b, half, r0 = self.level, self.bevel, self.half, self.inside; out = []; count = 12
        for i in range(count):
            heavy = i % 4 == 0; wide = 11.5 if heavy else 8.5; h = half * (1.0 if heavy else 0.84)
            outline = ring_outline(r0, 1.40 if heavy else 1.34, h, b(0.035))
            out.append(lathe(outline, 3 if L == 0 else 2 if L == 1 else 1, PAINT if heavy else DULL, start=30 * i - wide, end=30 * i + wide))
            if L <= 1:
                for s in (-1, 1):
                    slit = box(r0 + 0.10, 1.26, -0.028, 0.028, h - 0.01, h + 0.006, GLOW) if heavy else box(r0 + 0.12, 1.24, -0.045, 0.045, h - 0.01, h + 0.004, BRUSHED)
                    out.append(slit.moved(turn("x", 0 if s > 0 else 180)).moved(turn("z", 30 * i)))
        return out

    def whole(self):
        return self.carriage() + self.rotor()


def resting_rings(level):
    """The rings standing still, for the models that show a drive which doesn't run: broken, dented or half built."""
    out = []
    for z, size, piece in zip(STATIONS, RING_SIZES, RING_PIECES):
        parts = [band(Ring.INSIDE[size], 1.62, 0.17, 8, DARK)] if level >= 3 else Ring(size, level).whole()
        out += [s.moved(by=AXIS + (0, 0, z)).of_piece(piece) for s in parts]
    return out
