"""PERFORMANCE drive: Vesper S-500, 1.5 x 1.5 x 2.5 m, long along z, lens at -z, conveyor port (0.5 m) in the middle of +z.

Drawn as our own parts:
  cage()     side frames, eight elbow lugs, two hoist hooks, four tubes, grips, latches; fittings() the hooks and clamps, the only parts with worn edges
  bridges()  the black castings with arcs at both ends, top and bottom, their pads and feet
  deck()     saddle plate, one folded sheet round both tubes (top and bottom), clamps, stripes, black arms
  spine()    the pale plate with three sockets and two cleats; belly() is its quiet twin underneath
  barrel()   lens rim | black shell | pierced band | heat ribs and cover | pearl shell | tail() with the port on its spider
  modules()  two bosses with a white plastic cover and a display per side
MOVING: the coil drum turns about z, the lights of the three sockets run front to back.
A quarter or an eighth is drawn at +x +y (-z) and mirrored; labels are laid on afterwards, so that none is turned round."""
import math
import numpy as np
from kit import *
from kit import _lathe, _uv
SIZE = (1.5, 1.5, 2.5)
TUBE = (.545, .548, .083)                 # middle x, y and radius of the long tubes
FRAME, FACE = .568, .650                  # side frame: inner and outer face
TOP, SHEETS, FOLD, DROP, LEAN = .640, .050, .585, .150, 52.0   # saddle: top face, thickness, where it folds down, how far (along the sheet), by how much
R, ENGINE = .500, .468                    # barrel shells, engine section
K, RIM, LENS_Z = .425, .526, -1.128       # radius of the glass, of its rim, front of the rim
LATCHES = (.70, -.31, -.78)               # z of the three latches on each rail
SOCKETS = (.445, .080, -.285)             # z of the three sockets
ROUND = (64, 28, 14, 8)                   # sides of the barrel per level
SLOT = (-.235, .085)                      # z of the open section where the coil drum turns
RUB = "VesperGreyRub"                     # our grey, rubbed light by hands and straps: corners of hooks and clamps
CRADLE = .541                             # radius of the cradles' arcs, one centre with the lens rim


def MATERIALS(studio):
    """The one surface of our own: plain colour, no picture needed."""
    _, p = studio.node(studio.material(RUB)); p.inputs["Base Color"].default_value = (.43, .42, .395, 1); p.inputs["Roughness"].default_value = .40; p.inputs["Metallic"].default_value = .25


# ---------------------------------------------------------------- tools
def both(part, axis): return part + mirror(part, axis)
def four(part): return both(both(part, 0), 1)
def side(part): return both(on("-x", part), 0)                             # a = z, b = y; both hands


def cast(level, points, r, n0, n1, material, bevel=.010, holes=(), round_=1, back=0.0, kind=""):
    """plate() with its detail by level: 0 soft corners and bevels, 1 bevels, 2 plain."""
    shape = (lambda p: soft(p, r, 2)) if level == 0 else (lambda p: [q[:2] for q in p])
    return plate(shape(points), n0, n1, material, bevel if level < 2 else 0, [shape(h) for h in holes], round_ if level == 0 else 1, back=back if level == 0 else 0, kind=kind)


def cast_x(level, points, r, x0, x1, material, **how): return on("+x", [cast(level, [(q[1], q[0], *q[2:]) for q in points], r, x0, x1, material, **how)])   # points (z, y), raised along x
def rod(r, z0, z1, material, steps=10): return _lathe([(0, z0), (r, z0), (r, z1), (0, z1)], steps, material, "Hide")
def drum_shell(r, z0, z1, material, level, bevel=.012): return turned([(0, z0), (r - bevel, z0), (r, z0 + bevel), (r, z1 - bevel), (r - bevel, z1), (0, z1)] if level < 2 else [(0, z0), (r, z0), (r, z1), (0, z1)], material, level, worn=(1, 3) if level < 2 else (), steps=ROUND[level])


def bare(s, hidden):
    """The same shape without the faces nobody can see. hidden(middle, direction) -> True for a face to leave out."""
    keep = []
    for i, f in enumerate(s.faces):
        p = s.verts[list(f)]; n = np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0); size = np.linalg.norm(n)
        if size > 1e-12 and not hidden(p.mean(0), n / size): keep.append(i)
    mats = getattr(s, "mats", None) or [s.material] * len(s.faces); out = Cast(s.verts, [s.faces[i] for i in keep], [mats[i] for i in keep], s.kind, [s.uv[i] for i in keep] if s.uv else None); out.material = s.material; return out


def inwards(m, n): return m[0] * n[0] + m[1] * n[1] < -.7 * math.hypot(m[0], m[1])   # looks to the barrel's axis


def clean(parts):
    """A showroom piece: edges in plain paint. Take a part out of clean() to give it its worn edge back."""
    for s in parts:
        if isinstance(s, Cast): s.mats = [m[:-4] if m.endswith("Edge") else m for m in s.mats]
        s.material = s.material[:-4] if s.material.endswith("Edge") else s.material
    return parts


def cut(s, at):
    """The same shape with an extra row of corners where a = at, so that it can be folded there."""
    v = [tuple(p) for p in s.verts]; made = {}; faces, mats, uvs = [], [], []; old = getattr(s, "mats", None) or [s.material] * len(s.faces)
    def cross(i, j):
        key = (min(i, j), max(i, j))
        if key not in made: t = (at - v[i][0]) / (v[j][0] - v[i][0]); made[key] = len(v); v.append((at, *(v[i][k] + (v[j][k] - v[i][k]) * t for k in (1, 2))))
        return made[key]
    for n, f in enumerate(s.faces):
        parts = ([], []); uv = s.uv[n] if s.uv else [(0, 0)] * len(f)
        for k in range(len(f)):
            i, j = f[k], f[(k + 1) % len(f)]; a, b = v[i][0] - at, v[j][0] - at; p, q = uv[k], uv[(k + 1) % len(f)]
            if a <= 1e-9: parts[0].append((i, p))
            if a >= -1e-9: parts[1].append((i, p))
            if a * b < 0 and min(abs(a), abs(b)) > 1e-9: t = a / (a - b); m = (cross(i, j), tuple(p[c] + (q[c] - p[c]) * t for c in (0, 1))); parts[0].append(m); parts[1].append(m)
        for part in parts:
            if len(part) > 2 and max(abs(v[i][0] - at) for i, _ in part) > 1e-9: faces.append(tuple(i for i, _ in part)); mats.append(old[n]); uvs.append(tuple(c for _, c in part))
    return Cast(v, faces, mats, s.kind, uvs if s.uv else None)


def fold(s, at, degrees, low):
    """Everything beyond a = at bent down round the line (at, n = low); the fold is mitred, one piece."""
    s = cut(s, at); t = math.radians(degrees); v = s.verts.copy(); a, n = v[:, 0] - at, v[:, 2] - low; far, edge = a > 1e-9, np.abs(a) <= 1e-9
    v[far, 0] = (at + a * math.cos(t) + n * math.sin(t))[far]; v[far, 2] = (low - a * math.sin(t) + n * math.cos(t))[far]; v[edge, 0] = (at + n * math.tan(t / 2))[edge]
    return Cast(v, s.faces, s.mats, s.kind, s.uv)


def draped(parts, lip=False):
    """A flat sheet lying at the top, folded down over both tubes in two soft steps; lip: once more, upright against the outside of the rail."""
    low = TOP - SHEETS; folds = ([(FOLD + .124, 90 - LEAN)] if lip else []) + [(FOLD + .022, LEAN / 2), (FOLD, LEAN / 2)]
    for _ in (0, 1):
        for at, degrees in folds: parts = [fold(s, at, degrees, low) for s in parts]
        parts = mirror(parts, 0)
    return parts


def sign(w, h, n, v0=.09, v1=.80, name="display_dull"):
    """Our display sign on a wide screen: the round sign in the middle, the plain red of the same picture at both sides."""
    x0, y0, x1, y1 = _uv(name); m = h / (v1 - v0) * .80; U = lambda u: x0 + (x1 - x0) * u; V0, V1 = y1 + (y0 - y1) * v1, y1 + (y0 - y1) * v0
    return [Solid([(a0, -h / 2, n), (a1, -h / 2, n), (a1, h / 2, n), (a0, h / 2, n)], [(0, 1, 2, 3)], STATUS, "Hide", [((U(u0), V0), (U(u1), V0), (U(u1), V1), (U(u0), V1))]) for a0, a1, u0, u1 in ((-w / 2, -m / 2, .035, .095), (-m / 2, m / 2, .10, .90), (m / 2, w / 2, .905, .965))]


# ---------------------------------------------------------------- the cage
def latch(level, n, s=.098):
    """The flat orange H on its black bed, legs down."""
    h = [(-.33, -.46), (-.13, -.46), (-.13, .0), (.13, .0), (.13, -.46), (.33, -.46), (.33, .36), (.25, .36), (.25, .48), (.09, .48), (.09, .34), (-.09, .34), (-.09, .48), (-.25, .48), (-.25, .36), (-.33, .36)]
    bed = [(-.45, -.60), (.45, -.60), (.45, .50), (.36, .62), (-.36, .62), (-.45, .50)]
    out = [plate([(a * s, b * s) for a, b in bed], n - .004, n + .004, BLACK, 0, kind="Hide"), plate([(a * s, b * s) for a, b in h], n + .003, n + .010, ORANGE, 0, kind="Hide")]; return [bare(x, lambda m, d: d[2] < -.9) for x in out]


def grips(level, s):
    """Rubber round the bar behind the finger slot, sunk in the notch of the post: four pads, three shallow grooves."""
    if level: return [cast(level, rect(*sorted((s * 1.047, s * 1.139)), -.115, .115), .010, FRAME - .008, FACE + .008, RUBBER, .006, kind="Hide")]
    pads = [cast(0, rect(*sorted((s * 1.047, s * 1.139)), y - .0263, y + .0263), .009, FRAME - .008, FACE + .009, RUBBER, .005, kind="Hide") for y in (-.0887, -.0296, .0296, .0887)]
    return pads + [plate(rect(*sorted((s * 1.050, s * 1.1345)), -.108, .108), FRAME - .004, FACE + .0045, RUBBER, 0, kind="Hide")]


def frame(level):
    """One side, lying flat (a = z, b = y): one casting with a window; posts step out in the middle, tongues hang from the upper rail."""
    e, w, t, g = 1.075, .962, .058, 1.133   # g: how far the post steps out for the grip
    end = [(e - .03, -.527, .012), (e, -.50, .012), (e, -.225, .02), (g, -.168, .02), (g, -.142, .014), (g - .016, -.122, .014), (g - .016, .122, .014), (g, .142, .014), (g, .168, .02), (e, .225, .02), (e, .50, .012), (e - .03, .527, .012), (w + .012, .527, .012), (w - .012, .498, .012)]
    hole = [(-w, -.392), (w, -.392), (w, .422)]
    for z in LATCHES: hole += [(z + t + .012, .422, .012), (z + t, .405, .012), (z + t, .322, .02), (z + t - .02, .302, .02), (z - t + .02, .302, .02), (z - t, .322, .02), (z - t, .405, .012), (z - t - .012, .422, .012)]
    foot = [(w - .012, -.498, .012), (w + .012, -.527, .012)]; right = foot + end; part = [cast(level, right + [(-a, b, r) for a, b, r in right[::-1]], .02, FRAME, FACE, GREY, .012, [hole + [(-w, .422)]] + ([[(s * .984, -.108), (s * 1.052, -.108), (s * 1.052, .108), (s * .984, .108)] for s in (-1, 1)] if level < 2 else []))]
    for s in (-1, 1):
        part += grips(level, s)
        if level == 0: part += screws([(s * 1.018, y) for y in (-.46, -.345, .345, .46)], FACE, .020)
    if level < 2:
        for z in LATCHES: part += moved(latch(level, FACE), by=(z, .386, 0)) + moved(latch(level, FACE + .002), turn("z", 180), (z, -.424, 0))
    if level == 0: part += decal("small1", .15, None, -.545, .462, FACE + .0015) + decal("lifthere", .10, None, -.545, -.446, FACE + .0018)
    return part


def saddle_clamp(level, wide=.150):
    """Swells up from the lower rail and closes over the lower tube (x, y), +x side."""
    o = [(FACE + .002, -.49, .004), (FACE + .002, -.335), (.592, -.272), (.470, -.272), (.432, -.310), (.432, -.500, .004), (.482, -.500, .004), (.482, -.335), (.498, -.320, .006), (.570, -.320), (.602, -.355), (.602, -.49, .004)]
    return rubbed([cast(level, o, .014, -wide / 2, wide / 2, GREY, .007, back=.007)])


def lug(level):
    """The corner at +x +y -z: a strap from the bridge over the tube's end, down to a knuckle with a cross pin, a recessed web in it."""
    o = [(.425, .640, .004), (.612, .640, .014), (.712, .540, .014), (.712, .474, .014), (.724, .455, .014), (.724, .412, .012), (.712, .396, .012), (.712, .345, .013), (.640, .345, .013), (.640, .512, .012), (.580, .572, .012), (.425, .572, .004)]
    out = [cast(level, o, .012, 1.066, 1.186, GREY, .009)]
    if level < 2: out.append(cast(level, [(.452, .61), (.595, .61), (.668, .535), (.668, .470), (.600, .440), (.452, .520)], .02, 1.090, 1.142, GREY, .010)); out[-1] = bare(out[-1], lambda m, n: n[2] < -.9)
    if level == 0: out += [rod(.018, 1.10, 1.194, BLACK, 8).moved(None, (.690, .432, 0)), rod(.011, 1.10, 1.199, STEEL, 6).moved(None, (.690, .432, 0))]
    return mirror(out, 2)


def hoist(level):
    """The hook that stands up from the lug (x, y), square-cut, with a blunt tapered tip; -x side as in the picture."""
    o = [(.714, .530, .006), (.714, .703, .009), (.692, .725, .009), (.548, .725, .009), (.520, .712, .008), (.520, .688, .008), (.536, .678, .008), (.646, .681, .010), (.646, .636, .010), (.600, .630, .004), (.600, .590, .004)]
    return mirror(rubbed([cast(level, o, .008, -1.180, -1.074, GREY, .006, back=.006)]), 0)


def cage(level):
    out = side(frame(level)); x, y, r = TUBE; reach = 1.10 if level < 2 else 1.16
    out += four([bare(rod(r, -reach, reach, BLACK, (24, 16, 8)[level]), lambda m, n: level == 0 and abs(n[2]) > .9).moved(None, (x, y, 0))]) + four(both(lug(level), 2))
    if level == 0: out += four([_lathe([(0, z - .018), (r + .006, z - .018), (r + .006, z + .018), (0, z + .018)], 14, IRON, "Hide").moved(None, (x, y, 0)) for z in (-.98, -.48)])
    return out


def hose(level):
    """The black line the lower saddle clamps close round: up out of the lower tube, along the rail, down again."""
    if level > 1: return [block((.066, .066, 1.86), (.530, -.357, 0), BLACK, 0)]
    return [pipe(smooth([(.530, -.475, -.925), (.530, -.357, -.925), (.530, -.357, .925), (.530, -.475, .925)], .06, 3 if level == 0 else 1), .034, BLACK, 10 if level == 0 else 7)]


def rubbed(parts):
    """Only the outer corners of a grabbed part are rubbed lighter; its straight edges stay plain paint. For plates still lying flat."""
    for s in parts:
        lo, hi = s.verts[:, 2].min(), s.verts[:, 2].max(); mats = []
        for f, m in zip(s.faces, s.mats):
            if m.endswith("Edge"):
                (a, b), (c, d) = s.verts[list(f[:2])], s.verts[list(f[2:4])]; low, high = np.linalg.norm(b - a), np.linalg.norm(d - c); outer, inner = (low, high) if c[2] > hi - 1e-6 else (high, low)
                m = RUB if inner < outer - 1e-5 and outer < .016 else m[:-4]
            mats.append(m)
        s.mats = mats
    return parts


def fittings(level):
    """What is grabbed and tightened: hooks, clamps with the line they hold, clamps in the middle. Their outer corners are rubbed light."""
    return both(hoist(level), 2) + both(hose(level), 0) + both([s for z in LATCHES for s in moved(saddle_clamp(level), by=(0, 0, z))], 0) + both(both(strap(level), 0), 1)


# ---------------------------------------------------------------- bridges and cradles
def cradle(level):
    """The black casting over the front end (+y, -z): one shape with an arc that hugs the lens rim, two raised pads with a yellow dash."""
    low = arc(CRADLE, 51, 129, (18, 9, 4)[level]); o = [(.355, .418), (.402, .414), (.438, .452), (.438, .646, .014), (-.438, .646, .014), (-.438, .452), (-.402, .414), (-.355, .418)]
    body = soft(o, .02, 2 if level == 0 else 1) if level < 2 else [q[:2] for q in o]
    out = [plate(body + low[::-1], .945, 1.212, BLACK, .016 if level < 2 else 0)]
    if level < 2: out += both(cast_x(level, [(1.075, .630, 0), (1.075, .653, .006), (1.198, .653, .018), (1.224, .632, .014), (1.224, .592, .004), (1.200, .592, 0)], .006, .034, .352, PLASTIC_DARK, bevel=.006, back=.006), 0)
    if level == 0: out += both(cast_x(1, [(1.09, .640, 0), (1.09, .6495, 0), (1.205, .6495, .01), (1.217, .636, .008), (1.217, .588, 0), (1.20, .588, 0)], .003, .012, .026, BLACK, bevel=0), 0) + screws([(s * a, b) for s in (-1, 1) for a, b in ((.405, .60), (.405, .455), (.195, .567), (.352, .462))], 1.212, .021)
    if level < 2: out.append(bare(turned([(.525, .950), (CRADLE + .003, .950), (CRADLE + .003, 1.192), (.531, 1.192), (.525, 1.186)], RUBBER, level, 50, 130, steps=(64, 40)[level]), lambda m, n: abs(n[2]) < .5 and not inwards(m, n)))   # the rubber it holds the ring with
    return mirror(out, 2)


def foot(level):
    """Under a lower bridge (a = x, b = z): a cast shoe, one centimetre in from it the rubber tread in three strips."""
    out = [cast(level, rect(.05, .425, .985, 1.215), .02, .640, .708, IRON, .010)]
    if level: return out + [cast(level, rect(.06, .415, .995, 1.205), .012, .700, .725, RUBBER, .005)]
    return out + [cast(1, rect(.06, .415, z, z + .066), .008, .700, .725, RUBBER, .005) for z in (.995, 1.067, 1.139)]


def bridges(level):
    """Four castings; under the lower ones the feet that stand on the ground, at the box's lower face."""
    feet = on("-y", foot(level)) + (on("-z", screws([(.09, .674), (.385, .674)], 1.2165, .020)) if level == 0 else [])
    out = both(both(cradle(level), 2), 1) + both(both(feet, 0), 2)
    if level == 0: out += [s for turned_, z in ((0, -1.128), (180, 1.128)) for x in (-.193, .193) for s in on("+y", decal("dash", .165, .030, x, -z, .6545, turned_))]
    return out


# ---------------------------------------------------------------- the deck: saddle plate, clamps, black arms
LIP = FOLD + .206   # where the lower plate's tongue ends, along the sheet


def saddle(level, lip=False):
    """One sheet, U-shaped, drawn flat (a = x along the sheet, b = -z) and folded over both tubes. lip: the lower one, with a tongue up the rail that carries the stripes."""
    d = FOLD + DROP
    if level < 2: half = [(.282, -.430, .012), (.318, -.430, .012), (.318, -.362, .010), (.334, -.345, .008), (.408, -.345, .008), (.426, -.362, .010), (.426, -.430, .012), (.512, -.430, .02), (.512, -.110, .02), (.560, -.045, .03), (d - .02, -.045, .014), (d, -.02, .014), (d, .075, .012), (d - .026, .10, .012), (d - .026, .185, .012), (d, .21, .012), (d, .875, .014), (d - .035, .915, .014)]
    if lip and level < 2: half = half[:10] + [(d + .010, -.045, .014), (d + .010, .185, .012), (LIP, .235, .012), (LIP, .485, .012), (d + .010, .535, .012), (d + .010, .632, .008), (d - .016, .652, .008), (d - .016, .748, .008), (d + .010, .768, .008), (d + .010, .870, .014), (d - .025, .915, .014)]
    if level > 1: half = [(.282, -.43), (.512, -.43), (.512, -.11), (.56, -.045), (d, -.045), (d, .915)]
    o = [(.212, .775, .03), (.282, .705, .03)] + half
    return draped([cast(level, [(a, -z, *r) for a, z, *r in o] + [(-a, -z, *r) for a, z, *r in o[::-1]], .02, TOP - SHEETS, TOP, GREY, .012)], lip)


def strap(level):
    """The clamp in the middle of a tube: comes out from under the saddle, over the tube, ends above the rail (x, y)."""
    o = [(.470, .636, .004), (.612, .636, .016), (.698, .550, .016), (.698, .494, .013), (.645, .494, .013), (.645, .535, .012), (.590, .585, .012), (.470, .585, .004)]
    return rubbed([cast(level, o, .012, -.320, -.205, GREY, .007)])


def lip_bolts(level):
    """What holds the lower plate's lip to the rail (drawn at +x): a rubber strip behind it, screws in its face."""
    return on("+x", [plate(rect(-.492, -.440, .245, .475), FACE - .002, .670, RUBBER, 0, kind="Hide")] + (screws([(-.492, z) for z in (.10, .165, .575, .845)] + [(-.440, z) for z in (.262, .458)], .7195, .020) if level == 0 else []))


def black_arm(level):
    """From the saddle's end to the bridge: a cast arm with a hump (z, y)."""
    return cast_x(level, [(-.350, .570, 0), (-.350, .626, .01), (-.565, .626, .05), (-.690, .572, .05), (-.960, .572, 0), (-.960, .510, 0), (-.700, .510, .05), (-.560, .560, .05)], .02, .306, .470, BLACK, bevel=.012, back=.012)


def deck(level):
    out = on("+y", saddle(level)) + mirror(on("+y", saddle(level, True)), 1) + (both(lip_bolts(level), 0) if level < 2 else []) + both(black_arm(level), 0) + mirror(both(black_arm(max(level, 1)), 0), 1)
    if level > 1: return out
    out += both(on("+y", [plate([(.340, .352), (.402, .352), (.402, .412), (.388, .428), (.354, .428), (.340, .412)], TOP - .03, TOP - .002, ORANGE, .006, kind="Hide")]), 0)
    for s in (-1, 1):
        for lip, w in ((False, FOLD + DROP - .302), (True, LIP - .302)): e = on("+y", draped(decal("double_stripe", w, .150, s * (.288 + w / 2), -.36, TOP + .0014, 0 if s > 0 else 180), lip)); out += mirror(e, 1) if lip else e
    if level == 0:
        flat = decal("vesper_ink", .235, None, -.425, -.605, TOP + .0014, 180) + decal("driveworks_ink", .130, None, -.425, -.538, TOP + .0014, 180) + decal("perf", .165, None, .425, -.605, TOP + .0014, 180) + decal("s500", .085, None, .425, -.535, TOP + .0014, 180)
        flat += decal("hatch", .30, .085, 0, -.845, TOP + .0014) + screws([(s * .545, -z) for s in (-1, 1) for z in (.86, .03)], TOP, .022) + decal("scratches", .20, .12, .42, -.12, TOP + .0012) + decal("grime_edge", .40, .05, -.40, -.885, TOP + .0012)
        out += on("+y", flat)
    return out


# ---------------------------------------------------------------- the spine plate
def cleat(level, k=1.0):
    """Two jaws on a foot (z, y), a pin between them; foot at y = 0, 9.7 cm high times k."""
    if level > 1: return [block((.085, .09, .11), (0, .045, 0), GREY, 0)]
    P = lambda points: [(z * k * 1.12, y * k, *r) for z, y, *r in points]
    out = cast_x(level, P([(-.058, 0, 0), (-.058, .070, .012), (-.040, .094, .010), (-.014, .094, .010), (-.004, .080, .006), (-.004, 0, 0)]), .004, -.050, .050, GREY, bevel=.009, back=.009) + cast_x(level, P([(.012, 0, 0), (.012, .070, .004), (.022, .088, .004), (.044, .097, .006), (.050, .086, .006), (.034, .070, .006), (.046, .030, .008), (.046, 0, 0)]), .004, -.040, .040, GREY, bevel=.006, back=.006)
    out += cast_x(1, P([(-.068, -.008, 0), (.060, -.008, 0), (.060, .012, 0), (-.068, .012, 0)]), 0, -.062, .062, GREY, bevel=.005)
    if level == 0: out += [rod(.009, -.050, .050, STEEL, 8).moved(turn("y", 90), (0, .034, .004)), block((.026, .05 * k, .012), (0, .045 * k, -.058 * k * 1.12), IRON, .003)]
    return out


def spine(level):
    top, r, n = .612, .096, (24, 12, 8)[level]
    out = [cast(level, [(.168, -.640), (.168, .470), (.120, .520), (-.120, .520), (-.168, .470), (-.168, -.640), (-.130, -.690), (.130, -.690)], .03, .530, top, GREY, .014, [circle(r + .004, 14, (0, -z)) for z in SOCKETS] if level < 2 else ())]
    out += [cast(level, [(-.205, .450), (.205, .450), (.205, .955), (-.205, .955)], .01, .505, .556, GREY, .010), plate(rect(-.225, .225, -.86, .46), .490, .532, BLACK, .008 if level == 0 else 0)]
    if level < 2:
        for z in SOCKETS:
            dish = [turned([(r - .012, top - .040), (r + .012, top - .010), (r + .010, top + .005), (r - .004, top + .003), (r - .014, top - .016)], GREY, level, steps=n), turned([(0, .528), (r - .010, .528), (r - .010, top - .026), (r - .024, top - .026), (r - .030, .540), (0, .540)], IRON, level, steps=n)]; dish = [bare(x, lambda m, n: n[2] < -.1 or x.material == IRON and n[2] < .5 and not inwards(m, n)) for x in dish]
            if level == 0: dish += [_lathe([(0, .540), (.032, .540), (.024, .566), (0, .566)], 12, STEEL, "Hide"), _lathe([(0, .565), (.013, .565), (.013, .570), (0, .570)], 8, IRON, "Hide")]
            out += moved(dish, by=(0, -z, 0))
    out = on("+y", out) + moved(cleat(level, 1.12), by=(0, .611, .735)) + moved(cleat(level, 1.42), by=(0, .5555, -.790))
    if level == 0: out += on("+y", screws([(s * .145, -z) for s in (-1, 1) for z in (.64, .262, -.102, -.47)], top, .018) + screws([(s * .178, .90) for s in (-1, 1)], .556, .020) + [s for i, z in enumerate(SOCKETS) for s in decal(("st3", "st2", "st1")[i], .016, None, .137, -z - .10, top + .0014, 180)])
    return out + belly(level)


def belly(level):
    """Underneath: a quiet closed plate in the same place, with a sunk grille."""
    part = [cast(level, rect(-.205, .205, -.950, .770), .03, .505, .600, GREY, .014)]
    if level == 0: part += decal("mesh", .27, .17, 0, .45, .6015) + decal("mesh", .27, .17, 0, .22, .6015) + decal("hatch", .32, .24, 0, -.10, .6015) + decal("vesper_ink", .24, None, 0, -.50, .6015) + screws([(a, b) for a in (-.178, .178) for b in (-.90, -.35, .60)], .600, .02)
    return on("-y", part)


# ---------------------------------------------------------------- the barrel
def throat(level):
    """The mouth from the kit, looking to +n, front of the rim at n = 0; a slimmer rim and a longer skirt than its standard."""
    rim, black, light, *rest = lens(K, level, throat=.215, ring=RIM / K, hologram="-500"); back = lambda m, n: n[2] < -.9
    return [bare(rim, lambda m, n: inwards(m, n) and m[2] < -.05), bare(black, lambda m, n: back(m, n) or not inwards(m, n) and abs(n[2]) < .3), bare(light, lambda m, n: back(m, n) or not inwards(m, n) and abs(n[2]) < .3)] + rest


def truss(level, z0=-.236, z1=.086, r0=.466, r1=.492, count=9, rim=.034, wide=.042):
    """One curved band, 2.6 cm thick, pierced by rounded triangles; what turns behind it can be seen. Drawn flat (a = along the band, b = z) cell by cell, then bent."""
    P, H, bevel = 2 * math.pi * r1 / count, z1 - z0, .004 if level == 0 else 0; lean, slant = P / 2 / H, H / math.hypot(H, P / 2); e, d = bevel / slant, wide / 2 / slant
    def fine(loop, step):
        out = []
        for p, q in zip(loop, loop[1:] + loop[:1]): k = max(1, math.ceil(abs(q[0] - p[0]) / step)); out += [(p[0] + (q[0] - p[0]) * i / k, p[1] + (q[1] - p[1]) * i / k) for i in range(k)]
        return out
    step = .06 if level == 0 else .09; one = soft([(lean * rim + d, z0 + rim), (P - lean * rim - d, z0 + rim), (P / 2, z0 + (P / 2 - d) / lean)], .024, 2 if level == 0 else 1); two = [(1.5 * P - a, z0 + z1 - b) for a, b in one]
    cell = plate(fine([(-e, z0), (P + e, z0), (1.5 * P + e, z1), (P / 2 - e, z1)], step), r0, r1, IRON, bevel, [fine(one, step), fine(two, step)]); along = cell.verts[:, 0] - lean * (cell.verts[:, 1] - z0)
    keep = [i for i, f in enumerate(cell.faces) if not (max(along[list(f)]) < 1e-6 or min(along[list(f)]) > P - 1e-6 or max(cell.verts[list(f), 2]) < r0 + 1e-6)]; t = cell.verts[:, 0] / r1; n = cell.verts[:, 2]
    bent = Cast(np.stack((n * np.cos(t), n * np.sin(t), cell.verts[:, 1]), 1), [cell.faces[i] for i in keep], [cell.mats[i] for i in keep]); out = [bent.moved(turn("z", 360 / count * i)) for i in range(count)]
    if level == 0: rivet = bare(_lathe([(0, 0), (.0065, 0), (.0045, .003), (0, .003)], 5, IRON, "Hide"), lambda m, n: n[2] < -.9).moved(turn("y", 90)); out += [rivet.moved(turn("z", 180 / count * (i + .5 * (z > 0))), turn("z", 180 / count * (i + .5 * (z > 0))) @ np.array((r1, 0, z))) for i in range(2 * count) for z in (z0 + .016, z1 - .016)]
    return out


def heat_ribs(level):
    """Nested U-shaped ribs on the +x side, closed towards the back, corners as arcs, and the bolted cover that lies in them."""
    out = []; r, mid, front, back = ENGINE - .004, -9.0, .098, .522
    for i in range(5 if level == 0 else 3):
        gap = (.038 if level == 0 else .060) * i; h = r * math.radians(58) - gap; z = back - gap; c = .105 - gap * .45; bend = [(h - c + c * math.cos(t), z - c + c * math.sin(t)) for t in np.linspace(0, math.pi / 2, 5 if level == 0 else 3)]
        p, u = on_barrel([(mid + math.degrees(s / r), y) for s, y in [(h, front)] + bend + [(-s, y) for s, y in bend[::-1]] + [(-h, front)]], r, 9 if level == 0 else 14); out.append(sweep(p, u, .028 if level == 0 else .044, .026, IRON, .007))
    out = [bare(x, inwards) for x in out]
    return out + [turned([(ENGINE - .01, .090), (.500, .090), (.514, .104), (.514, .306), (.500, .320), (ENGINE - .01, .320)], IRON, level, -33, 15)]


def barrel(level):
    out = on("-z", throat(level), (0, 0, LENS_Z)) + [drum_shell(R, -.905, SLOT[0], BLACK, level), turned([(0, SLOT[1]), (ENGINE, SLOT[1]), (ENGINE, .545), (0, .545)], IRON, level, steps=(48, 28, 14)[level]), bare(drum_shell(R, .528, 1.0, PEARL, level, .016), lambda m, n: n[2] > .9)]
    if level > 1: return out + [turned([(0, SLOT[0]), (.45, SLOT[0]), (.45, SLOT[1]), (0, SLOT[1])], COPPER, level, steps=ROUND[level])] + tail(level)
    out += truss(level) + both(heat_ribs(level), 0)
    for g in (90, 270): out += [turned([(ENGINE - .01, z - .008), (.492, z - .006), (.492, z + .006), (ENGINE - .01, z + .008)], IRON, level, g - 24, g + 24) for z in np.linspace(.13, .49, (4 if g == 90 else 2) if level == 0 else 2)]
    if level == 0:
        out += [rod(.0075, -.002, .005, STEEL, 6).moved(turn("z", g) @ turn("y", 90), turn("z", g) @ np.array((.514, 0, .118))) for a in (-29, -16.5, -4, 8.5) for g in (a, 180 - a)]
        out += decal_round("hot", R + .0015, 52, .64, .13, along="round") + decal_round("hot", R + .0015, 128, .64, .13, along="round") + decal_round("small2", R + .0015, 45, -.56, .20, facing=-1) + decal_round("small2", R + .0015, 135, -.56, .20)
    return out + tail(level)


def tail(level):
    """Closed end with the game's own small conveyor port in the middle, handle level, three quick couplings, serial plate."""
    n = (48, 28, 14)[level]
    if level > 1: return [turned([(0, .99), (.548, .99), (.548, 1.08), (0, 1.08)], PEARL, level, steps=n), plate(soft(rect(-.297, .297, -.297, .297), .077, 1), 1.05, 1.224, GREY, 0)] + port(.5, SIZE[2] / 2 - FLUSH, GREY, level)
    out = [turned([(.45, .96), (RIM, .96), (RIM, 1.072), (RIM - .012, 1.088), (.492, 1.092), (.466, 1.070), (.458, 1.045), (.450, 1.045)], PEARL, level, steps=(64, 28)[level]), turned([(.30, 1.0), (.4505, 1.0), (.450, 1.045), (.448, 1.036), (.440, 1.036), (.438, 1.045), (.352, 1.045), (.346, 1.056), (.30, 1.056)], PEARL, level, steps=n)]
    out = [bare(x, lambda m, n: n[2] < -.9 or inwards(m, n) and m[2] < 1.03 or math.hypot(m[0], m[1]) > .449 and m[2] < 1.03 and math.hypot(m[0], m[1]) < .451 or math.hypot(m[0], m[1]) < .31) for x in out] + neck(level) + [bare(x, lambda m, n: level == 0 and m[2] < 1.222 and (max(abs(m[0]), abs(m[1])) > .238 or abs(m[0]) + abs(m[1]) > .40)) for x in port(.5, SIZE[2] / 2 - FLUSH, GREY, level)]   # without what the liner covers
    for a in (0, 90, 180):
        n = (24, 8)[level]; c = [turned([(.042, 1.040), (.055, 1.040), (.051, 1.051), (.044, 1.051)], PEARL, 0, steps=n, kind="Hide"), rod(.045, 1.040, 1.0475, BLACK, n), _lathe([(0, 1.04), (.032, 1.04), (.032, 1.066), (.030, 1.072), (.030, 1.108), (.017, 1.108), (0, 1.082)], n, STEEL, "Hide"), _lathe([(.028, 1.078), (.0355, 1.078), (.0355, 1.097), (.028, 1.097)], n, ORANGE, "Hide")]
        c = [bare(x, lambda m, n: n[2] < -.9 and m[2] < 1.05 or x.material in (ORANGE, PEARL) and inwards(m, n) or x.material == BLACK and n[2] < .5) for x in c]
        out += moved(c, by=(.398 * math.cos(math.radians(a)), .398 * math.sin(math.radians(a)), 0))
    if level == 0: out += decal("serial", .080, None, .378, -.142, 1.0465)
    return out


def neck(level):
    """One casting: grows from the round neck into the square flange that frames the game's own port, on a spider of four arms."""
    k = 28 if level == 0 else 16; rows = []
    for z, r, q in ((1.040, .347, 0), (1.062, .340, 0), (1.085, .314, .25), (1.112, .288, .65), (1.140, .274, 1), (1.172, .274, 1)):   # q: how square
        ring = []
        for i in range(k):
            t = 2 * math.pi * i / k; c, s = math.cos(t), math.sin(t); e = 2 + 6 * q; d = r / (abs(c) ** e + abs(s) ** e) ** (1 / e); ring.append((d * c, d * s, z))
        rows.append(ring)
    faces = [(a * k + i, a * k + (i + 1) % k, (a + 1) * k + (i + 1) % k, (a + 1) * k + i) for a in range(5) for i in range(k)] + [tuple(range(k))[::-1], tuple(range(5 * k, 6 * k))]
    def square(side_, corner): return [(side_, corner - side_), (side_, side_ - corner), (side_ - corner, side_), (corner - side_, side_), (-side_, side_ - corner), (-side_, corner - side_), (corner - side_, -side_), (side_ - corner, -side_)]
    out = [Solid([p for ring in rows for p in ring], faces[:-2], IRON), cast(level, square(.286, .064), .012, 1.150, 1.236, GREY, .008, [square(.255, .037)])]   # its hole keeps 5 mm from the port all round
    if level == 0: out += screws([(i * x, j * y) for x, y in ((.2705, .140), (.140, .2705)) for i in (-1, 1) for j in (-1, 1)], 1.2365, .018) + [plate(square(.262, .045), 1.170, 1.223, RUBBER, 0, [square(.246, .096)])]   # the black liner, 2.6 cm below the port's face
    if level == 0: out += [s for a in (0, 90, 180, 270) for s in moved([plate(rect(.247, .280, -.022, .022), 1.220, 1.2455, GREY, .003)] + screws([(.268, 0)], 1.2470, .015), turn("z", a))]
    return out + [s for a in (45, 135, 225, 315) for s in moved(arm(level), turn("z", a))]


def arm(level):
    """One arm of the cast spider (a: outwards, b: across), 8 cm wide: runs out of the flange's corner in a fillet, down at 45 degrees, flat foot with two screws on the barrel's rim."""
    o = [(.318, .085, 0), (.356, .055, .03), (.396, .040, .04), (.466, .040, .025), (.482, .051, .012), (.510, .051, .012)]; T = .04
    s = plate(soft([(a, -b, q) for a, b, q in o] + o[::-1], 0.01, 2 if level == 0 else 1), 0, T, GREY, .009 if level == 0 else 0); line = (.358, .384, .464, .480)
    for u in line: s = cut(s, u)
    at = (.31, *line, .52); low = np.interp(s.verts[:, 0], at, (1.152, 1.152, 1.144, 1.080, 1.080, 1.080)); high = np.interp(s.verts[:, 0], at, (1.206, 1.206, 1.200, 1.120, 1.110, 1.110)); s.verts = np.stack((s.verts[:, 0], s.verts[:, 1], low + (high - low) * s.verts[:, 2] / T), 1)
    return [bare(s, lambda m, n: n[2] < -.5 or m[0] < .319)] + (screws([(.495, -.032), (.495, .032)], 1.1115, .018) if level == 0 else [])


def modules(level):
    """Seen from the side (a = z, b = y): a boss that swells out of the barrel, a soft white plastic cover with a real display in it: black frame, sunk picture, clear pane."""
    out = []; w, h, q, dw, dh, up = .388, .372, (3, 2, 1)[level], .194, .122, .035; P = lambda a, b, r: soft(rect(-a / 2, a / 2, -b / 2, b / 2), r, 2 if level == 0 else 1)
    for z, skin in ((-.487, PLASTIC_DARK), (.765, PLASTIC)):
        part = [pillow(.468, .560, .36, .560, .13, .055, skin, q, min(q, 2)).moved(None, (0, .035, 0)), pillow(w, h, .552, .612, .064, .028, PLASTIC, (5, 2, 1)[level], min(q, 2), [[(a, b + up) for a, b in P(dw + .032, dh + .032, .018)]] if level < 2 else ())]
        if level == 0: part += [plate(soft(rect(-w / 2 - .010, w / 2 + .010, -h / 2 - .010, h / 2 + .010), .074, 6), .550, .566, RUBBER, 0)] + decal("warn_red", .054, None, 0, .247, .5615) + decal("small1", .15, None, 0, -.125, .6135)
        part = [bare(x, lambda m, n: n[2] < -.9) for x in part]; out += moved(part + moved(screen(dw, dh, level, bezel=.014, corner=.018, shown=sign(dw + .002, dh + .002, .017) if level < 2 else None) if level < 2 else sign(dw, dh, .0335), by=(0, up, .580)), by=(z, -.032, 0))
    return side(out)


# ---------------------------------------------------------------- the drive
def WHOLE(level=0):
    return simple() if level > 2 else clean(cage(level) + bridges(level) + deck(level) + spine(level) + barrel(level) + modules(level)) + fittings(level)


def simple():
    """Far away: a few hundred triangles with the same outline and colours."""
    x, y, r = TUBE; out = four([rod(r, -1.18, 1.18, BLACK, 5).moved(None, (x, y, 0))])
    out += side([plate(rect(-1.14, 1.14, -.52, .52), FRAME, FACE, GREY, 0, [rect(-.96, .96, -.40, .42)])]) + both(both([block((.876, .10, .27), (0, .60, 1.08), BLACK, .0)], 2), 1)
    out += both(on("+y", [plate(rect(-.60, .60, -.915, .10), .59, TOP, GREY, 0)]), 1) + [rod(.5, .5, 1.10, PEARL), rod(.49, -.95, .5, BLACK), rod(.52, -1.14, -.95, PEARL, 12)]
    out += port(.5, SIZE[2] / 2 - FLUSH, GREY, 3) + on("-z", [s for s in lens(K, 3) if s.material == VORTEX], (0, 0, -1.27))
    return out + side([s for z in (-.485, .765) for s in [plate(rect(z - .19, z + .19, -.21, .16), .45, .61, PLASTIC, 0)] + moved(sign(.2, .13, .612), by=(z, 0, 0))])


def coil_drum(level, r=.456, z0=-.205, z1=.055, coils=12):
    """What turns behind the truss: a dark hub, copper packs with two waists, steel separators."""
    out = [turned([(.36, z0), (r - .040, z0), (r - .040, z1), (.36, z1)], IRON, level, steps=36 if level == 0 else 18)]; per = 360 / coils; w = (z1 - z0 - .024) / 3; zs = z0 + .012
    prof = [(r - .042, zs)] + [p for i in range(3) for p in ((r - .010, zs + w * i + .002), (r, zs + w * (i + .5)), (r - .010, zs + w * (i + 1) - .002))] + [(r - .042, z1 - .012)] if level == 0 else [(r - .042, zs), (r - .004, zs), (r - .004, z1 - .012), (r - .042, z1 - .012)]
    for i in range(coils): out += [turned(prof, COPPER, 0, per * (i + .14), per * (i + .86), steps=36), turned([(r - .044, z0 + .004), (r + .002, z0 + .004), (r + .002, z1 - .004), (r - .044, z1 - .004)], STEEL, 0, per * (i - .05), per * (i + .05), steps=36)]
    return [bare(x, inwards) for x in out]


def MOVING(level=0, phase=0.0):
    if level > 1: return []
    out = moved(coil_drum(level), turn("z", 360 * phase))
    for i, z in enumerate(SOCKETS[::-1]): out += on("+y", [bare(turned([(.0735, .588), (.0825, .588), (.0825, .5955), (.0735, .5955)], RING if int(phase * 6) % 3 == i else IRON, 0, steps=24, kind="Hide"), lambda m, n: n[2] < .5 and not inwards(m, n))], (0, 0, z))
    return out


if __name__ == "__main__":
    for l in range(4): print(l, triangles(WHOLE(l)), triangles(MOVING(l, 0)))
    for f in (cage, fittings, bridges, deck, spine, barrel, modules, tail, throat): print(f.__name__, *(triangles(f(l)) for l in range(3)))
