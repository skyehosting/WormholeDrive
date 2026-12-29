"""MILITARY: the throat with the lens and its armour (-z), the back with the port and the fans (+z)."""
from armour_kit import *
from military_frame import *
from military_sides import war_module


# ---------------------------------------------------------------- the front, -z
class Throat(Part):
    """The mouth: the lens deep behind eight mitred armour blocks in two layers; between them and the lens the blast blades lie open. Front places."""
    SLOPE = ((1.555, 3.487), (1.755, 3.655))   # the flank towards the lens: 40 degrees, from (radius, n) to (radius, n)
    MITRE = math.tan(math.radians(22.5))

    def solids(self):
        L = self.L; k = self.steps(64, 24, 8); out = moved(lens(LENS_R, L + (L == 2), GUN, .22, bulge=.12, hologram="2000"), None, (0, 0, LENS_N))
        out += [turned([(1.40, 2.80), (2.10, 2.80), (2.10, 3.43), (2.045, 3.43), (2.045, 3.10), (1.46, 3.10), (1.40, 3.04)], BLACK, 0, steps=self.steps(32, 24, 8))]
        for i in range(8): out += moved(self._block(i) + self._mouth(i), turn("z", 45 * i)) + (moved(self._key(), turn("z", 45 * i + 22.5)) if L < 2 else [])
        return face("front", out)

    def _wedge(self, line, material, gap, bevel, **k):
        """An outline (radius, n) drawn out along its side of the octagon, both ends cut on the mitre."""
        q = plate(line, -1, 1, material, bevel, back=bevel, **k); v = q.verts
        return flat(Cast(np.stack((v[:, 0], v[:, 2] * (v[:, 0] * self.MITRE - gap), v[:, 1]), 1), [f[::-1] for f in q.faces], q.mats))

    def _block(self, i):
        """An eighth: a dark layer whose edge stands in, a gap, the olive block with one hard slope, burnt from its inner edge outwards."""
        (r0, n0), (r1, n1) = self.SLOPE; b = self.steps(.014, .014, .001); lip = .012 if self.L == 0 else 0
        out = [self._wedge([(r0, 3.468), (2.075, 3.468), (2.075, n1 - .05), (2.03, n1), (r1 + lip, n1)] + ([(r1 - lip * .77, n1 - lip * .64)] if lip else []) + [(r0, n0)], OLIVE, .014, b)]
        if self.L > 1: return out
        out += [self._wedge([(1.50, 3.402), (2.07, 3.402), (2.07, 3.445), (1.515, 3.445), (1.50, 3.43)], GUN, .008, .006, edge="worn"), self._wedge([(1.60, 3.44), (2.05, 3.44), (2.05, 3.47), (1.60, 3.47)], BLACK, .03, 0)] + bolts([(1.90, t) for t in (-.46, 0, .46)], n1, .032, self.L)
        if self.L == 0:   # burnt: an even soft shade from the inner edge, and tongues of it blown outwards, no two alike
            dice = np.random.default_rng(40 + i); up = np.array((r1 - r0, 0, n1 - n0)); lift = np.array((-(n1 - n0), 0, r1 - r0)) / math.hypot(r1 - r0, n1 - n0); foot = lambda t, high: np.array((r0 + .004, t * (r0 * self.MITRE - .02), n0 + .0035)) + lift * high
            out += scorch(np.array([foot(t, .0015) for t in (-1, 0, 1)]), np.array([foot(t, .0015) + up * .80 for t in (-1, 0, 1)]))
            for j, t in enumerate(np.linspace(-.72, .72, 4) + dice.uniform(-.16, .16, 4)): out.append(streak(foot(t, .0018 + .0003 * j), (0, dice.uniform(.10, .22), 0), up * dice.uniform(.60, .97) + np.array((0, t * .05, 0))))
        return out

    def _mouth(self, i):
        """An eighth of the throat ring: it lies over the open blades and hides them all; a rubbed steel lip, a cone, a flat rim with screws. Beneath the joints a dark band."""
        L = self.L; m = self.steps(8, 3, 1); half = 22.5 - (.25 if L < 2 else 0); g = np.radians(np.linspace(-half, half, m + 1)); r = MOUTH
        rows = [(r + .012, 3.336), (r, 3.344), (r, 3.352), (r + .014, 3.361), (r + .105, 3.394), (None, 3.394), (None, 3.336)] if L == 0 else [(r, 3.336), (r, 3.355), (r + .105, 3.394), (None, 3.394), (None, 3.336)]; k = m + 1; q = len(rows)
        verts = [((1.56 / math.cos(t) if a is None else a) * math.cos(t), (1.56 / math.cos(t) if a is None else a) * math.sin(t), n) for a, n in rows for t in g]; faces, mats = [], []
        for l in range(q - 2):   # its outer side and its underside are hidden
            for j in range(m): u = l + 1; faces.append((l * k + j, u * k + j, u * k + j + 1, l * k + j + 1)); mats.append(STEEL if L == 0 and l < 3 else GUN)
        faces += [tuple(l * k for l in range(q))[::-1], tuple(l * k + m for l in range(q))]; mats += [GUN] * 2; out = [Cast(verts, faces, mats)]
        if L < 2: t = np.radians((21, 24)); out.append(Solid([(a * math.cos(v), a * math.sin(v), 3.3355) for a in (r + .02, 1.60) for v in t], [(0, 2, 3, 1)], BLACK, "Hide"))
        if L == 0:
            dice = np.random.default_rng(70 + i); at = lambda a, n, t: np.array((a * math.cos(t), a * math.sin(t), n)); out += scorch(np.array([at(r + .015, 3.3630, t) for t in g]), np.array([at(r + .104, 3.3950, t) for t in g]))
            for j, t in enumerate(np.radians(np.linspace(-17, 17, 4) + dice.uniform(-2, 2, 4))): out.append(streak(at(r + .016, 3.3634 + .0002 * j, t), np.array((-math.sin(t), math.cos(t), 0)) * dice.uniform(.10, .17), at(r + .1, 3.3952, t) - at(r + .016, 3.3634, t)))
            out += bolts([(1.452 * math.cos(t), 1.452 * math.sin(t)) for t in np.radians((-15, 0, 15))], 3.394, .020)
        return out

    def _key(self):
        """A black lug bolted across a joint. Its radius runs along the joint."""
        c = 1 / math.cos(math.radians(22.5)); o = [(1.60 * c, 3.45), (2.03 * c, 3.45), (2.03 * c, 3.67), (1.985 * c, 3.708), (1.775 * c, 3.708), (1.60 * c, 3.575)]
        return [flat(plate(o, -.085, .085, IRON, .012, back=.012).moved(cols((1, 0, 0), (0, 0, 1), (0, -1, 0))))] + bolts([(2.0, 0), (2.10, 0)], 3.708, .026, self.L)


def maker(b, n):
    """HALBERD ORDNANCE in one line, both words with letters of one height."""
    return decal("halberd", .52, None, -.345, b, n) + decal("ordnance", .63, None, .29, b, n)


class Ends(Part):
    """Cradles and glacis plates: the armour above and below the barrel, front and back."""
    def cradle(self):
        """The upper casting that hugs the barrel, with two openings that show the shock mounts."""
        k = self.steps(24, 12, 6); line = arc(2.11, 142, 38, k)[::-1]; o = line[::-1] + [(1.82, 1.46), (1.82, 2.52), (1.66, 2.68), (1.66, 2.92), (1.30, 3.04), (-1.30, 3.04), (-1.66, 2.92), (-1.66, 2.68), (-1.82, 2.52), (-1.82, 1.46)]
        hole = soft([(1.24, 2.02), (1.62, 1.70), (1.62, 2.50), (1.46, 2.66), (1.24, 2.66)], .05, self.steps(3, 1, 1)); holes = [hole, [(-a, b) for a, b in hole]]
        out = [plate(o, 2.86, 3.36, GUN, self.steps(.035, .03, 0), holes if self.L < 2 else (), self.steps(2, 1, 1))]
        if self.L < 2: strut = moved(mount(.13, .42, 4, .034, self.L), turn("x", 90)); out += both(moved(moved(strut, turn("z", -22)), None, (1.43, 2.18, 3.08)), 0)
        return out + bolts([(s * a, b) for s in (-1, 1) for a, b in ((1.72, 1.62), (1.72, 2.36), (1.10, 2.02))], 3.36, .032, self.L)

    def glacis(self):
        """The sloped plate over the cradle, leaning back, in two layers."""
        L = self.L; o = [(-.98, .02), (-.72, -.12), (.72, -.12), (.98, .02), (1.10, .30), (1.10, .72), (-1.10, .72), (-1.10, .30)]
        out = [armour(o, -.04, .12, .06, .08, level=L)]
        if L < 2: out += [armour(chamfered(-.84, .84, .12, .62, .10), .13, .175, .025, .025, level=L)] + bolts([(s * a, b) for s in (-1, 1) for a, b in ((.97, .62), (.97, .34))], .12, .028, L)
        return tilted(out, "x", -14, (0, 2.36, 3.53))


class FrontArmour(Ends):
    def _beacon(self):
        """A hooded state lamp beside the maker's name: it shows the state when the blades are shut."""
        a, b, n = .98, 3.235, 3.52; return moved([plate(chamfered(-.23, .23, -.085, .10, .03), 0, .045, BLACK, self.steps(.010, 0)), plate(soft(rect(-.17, .17, -.040, .040), .03, self.steps(2, 1)), .04, .062, RING, self.steps(.008, 0), kind="Hide"), plate(chamfered(-.22, .22, .045, .095, .0, .0, .0, .02, .02), .04, .135, GUN, self.steps(.012, 0))] + [plate(rect(s * .20 - .018, s * .20 + .018, -.05, .05), .04, .10, GUN, self.steps(.010, 0)) for s in (-1, 1)], None, (a, b, n))

    def solids(self):
        top = self.cradle() + self.glacis(); out = both(top, 1)
        if self.L == 0:
            out += tilted(decal("military", 1.16, None, 0, .37, .1775), "x", -14, (0, 2.36, 3.53)) + tilted(decal("warn_stencil", .24, None, -.60, -.37, .1775) + decal("small3", .84, None, .06, -.37, .1775), "x", 14, (0, -2.36, 3.53))
            out += maker(3.235, 3.5215) + bolts([(s * 1.36, t * 3.24) for s in (-1, 1) for t in (-1, 1)], 3.521, .040)
        if self.L < 2: out += both(self._beacon(), 0)
        return face("front", out)


# ---------------------------------------------------------------- the back, +z
class Back(Ends):
    """The second large port in a stepped collar; twin fans above; the feeds A and B below."""
    def solids(self):
        L = self.L; k = self.steps(48, 20, 8); out = [turned([(1.0, 2.80), (2.05, 2.80), (2.05, 3.02), (1.98, 3.10), (1.0, 3.10)], IRON, 0, worn=(2,), steps=k)]
        out += [armour(octagon(1.86), 3.06, 3.40, .12, .16, GUN, [octagon(.95)], level=L, worn=True), *(q for i in range(4) for q in moved([armour([(.677, -.656), (.972, -.951), (1.124, -.799), (1.5, -.621), (1.5, .621), (1.124, .799), (.972, .951), (.677, .656), (.762, .572), (.762, -.572)], 3.38, 3.64, .10, .14, OLIVE, level=L)] + ([armour([(.94, -.60), (1.10, -.62), (1.33, -.48), (1.33, .48), (1.10, .62), (.94, .60)], 3.63, 3.685, .03, .03, OLIVE, level=L)] + bolts([(1.12, -.50), (1.12, .50)], 3.685, .03, L) if L < 2 else []), turn("z", 90 * i)))] + port(1.5, 3.75 - FLUSH, GUN, L + (L == 2), 3.60)
        out += [plate(rect(-.80, .80, -.80, .80), 3.36, 3.61, BLACK, 0)] + bolts([p for r in (1.66,) for p in [(r * math.cos(math.radians(45 * i + 22.5 + d)), r * math.sin(math.radians(45 * i + 22.5 + d))) for i in range(8) for d in (0,)]], 3.40, .034, L)
        out += self._lugs() + mirror(self.cradle(), 1) + self._fan_deck() + self._feeds()
        if L == 0: out += decal("halberd", .62, None, 0, 1.155, 3.6875) + decal("small3", .62, None, 0, -1.155, 3.6875) + maker(3.235, 3.5215) + bolts([(s * 1.36, 3.24) for s in (-1, 1)], 3.521, .040)
        return face("back", out)

    def _lugs(self):
        """Four gussets that key the collar into the barrel's end."""
        return [] if self.L > 1 else [s for i in range(4) for s in moved([armour([(-.20, 1.40), (.20, 1.40), (.27, 1.96), (.18, 2.05), (-.18, 2.05), (-.27, 1.96)], 3.08, 3.52, .05, .08, GUN, level=self.L, worn=True)] + bolts([(0, 1.88)], 3.52, .034, self.L), turn("z", 45 + 90 * i))]

    def _fan_deck(self):
        L, r = self.L, FAN_R; k = self.steps(48, 16, 6); holes = [circle(r + .03, k, c) for c in FANS]
        line = arc(2.11, 142, 38, self.steps(24, 12, 6)); o = line + [(1.82, 1.46), (1.82, 2.90), (1.68, 3.04), (-1.68, 3.04), (-1.82, 2.90), (-1.82, 1.46)]
        out = [plate(o, 2.86, 3.36, GUN, self.steps(.035, .03, 0), holes, self.steps(2, 1, 1))]
        for c in FANS:
            out.append(plate(circle(r + .05, 16, c), 2.87, 3.0, BLACK, 0)); out += moved([turned([(r + .02, 3.30), (r + .13, 3.30), (r + .13, 3.45), (r + .09, 3.50), (r + .05, 3.50), (r + .02, 3.46)], OLIVE, 0, worn=(2, 4), steps=k)], None, (*c, 0))
            if L < 2: out += moved([plate(rect(-r - .04, r + .04, q - .028, q + .028), 3.462, 3.53, GUN, .012 if L < 1 else 0) for q in (-.24, 0, .24)] + bolts([((r + .075) * math.cos(t), (r + .075) * math.sin(t)) for t in (math.pi / 4 + math.pi / 2 * i for i in range(4))], 3.498, .018, L), None, (*c, 0))
        return out

    def _feeds(self):
        """Twin redundant power feeds: an armoured gland, two thick cables, and a flanged socket block on the keel beam that they are screwed into."""
        L, out = self.L, []
        for s in (-1, 1):
            x = s * 1.10; out += [armour(chamfered(x - .42, x + .42, -2.62, -2.02, .10), 3.34, 3.62, .07, .10, level=L), armour(chamfered(x - .44, x + .44, -3.52, -3.08, .08), 3.44, 3.70, .05, .06, GUN, level=L)]
            if L < 2:
                for q in (-.19, .19):
                    out += [pipe([(x + q, -2.56, 3.52), (x + q, -3.14, 3.52)], .105, RUBBER, self.steps(14, 6))] + [lathe([(0, z - h), (.155, z - h), (.155, z + h), (0, z + h)], self.steps(12, 6), GUN).moved(turn("x", 90), (x + q, 0, 3.52)) for z, h in ((2.66, .04), (3.04, .05))]
                    out += self.fine([lathe([(0, 2.80), (.120, 2.80), (.120, 2.88), (0, 2.88)], 12, COPPER).moved(turn("x", 90), (x + q, 0, 3.52))])
                out += bolts([(x + t * .34, b) for t in (-1, 1) for b in (-3.20, -3.40)], 3.70, .028, L)
            if L == 0: out += decal("stA" if s < 0 else "stB", .24, None, x - .16, -2.30, 3.6215) + lamp(x + .18, -2.30, 3.62) + decal("warn_stencil", .15, None, x, -3.30, 3.7015)
        return out + moved(war_module(L, "Terminal_04", .62, 1.0), None, (0, -2.60, 3.34))
