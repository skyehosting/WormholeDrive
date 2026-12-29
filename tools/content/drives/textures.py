"""Our own surfaces: a paint tile, worn edges, and the sheet of labels, screws, vents and dirt. python textures.py <folder> -> *.png and sheet.json"""
import json, math, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
T = sys.argv[1]; rng = np.random.default_rng(7)


def cloud(size, octaves, fall=0.55, first=4):
    """Tileable cloudy noise, 0..1."""
    out = np.zeros((size, size)); weight = 1.0; total = 0; n = first
    for _ in range(octaves):
        small = rng.random((n, n)); small = np.pad(small, 3, mode="wrap"); im = Image.fromarray((small * 65535).astype(np.float32)); k = size // n
        big = np.asarray(im.resize(((n + 6) * k, (n + 6) * k), Image.BICUBIC))[3 * k:3 * k + size, 3 * k:3 * k + size]
        out += big / 65535 * weight; total += weight; weight *= fall; n = min(n * 2, size)
    out /= total; return (out - out.min()) / (out.max() - out.min())


def save(name, a, mode="L"): Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8), mode).save(T + "/" + name)


def normals(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength; dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.stack((-dx, dy, np.ones_like(dx)), -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return n * 0.5 + 0.5


# -- the paint: nearly even; broad patches, a fine orange peel, a few faint streaks
N = 1024; broad, peel, streak = cloud(N, 5, 0.6, 8), cloud(N, 3, 0.8, 128), cloud(N, 6, 0.7, 8)
save("paint_tone.png", 0.90 + 0.07 * (broad - 0.5) + 0.04 * (streak - 0.5)); save("paint_rough.png", 0.40 + 0.16 * (streak - 0.5) + 0.07 * (broad - 0.5)); save("paint_normal.png", normals(peel, 0.35), "RGB")
grain = cloud(N, 2, 0.9, 256); save("plastic_grain.png", normals(grain, 1.5), "RGB"); cast = cloud(N, 4, 0.75, 64); save("cast_grain.png", normals(cast, 1.6), "RGB")   # moulded plastic
# -- worn edges: 1 = bare metal, 0 = paint. Mostly a thin broken rub; larger chips rarely, and never evenly spaced
chips = cloud(N, 6, 0.72, 16); where = np.clip((cloud(N, 4, 0.55, 6) - 0.50) * 5, 0, 1); fine = cloud(N, 3, 0.8, 128); mid = cloud(N, 5, 0.8, 32)
save("edge_wear.png", np.clip(np.clip((fine - 0.56) * 6, 0, 1) * where * .8 + np.clip((mid - 0.64) * 9, 0, 1) * where, 0, 1)); save("edge_soft.png", np.clip((chips - 0.30) * 2.2, 0, 1))

# -- the sheet: colour + how much covers, height -> normals, roughness, metal, light
Z = 2048; col = Image.new("RGBA", (Z, Z), (0, 0, 0, 0)); hgt = Image.new("L", (Z, Z), 128); rough = Image.new("L", (Z, Z), 153); metal = Image.new("L", (Z, Z), 0); shine = Image.new("RGB", (Z, Z), 0)
C, H, R, M, E = (ImageDraw.Draw(i) for i in (col, hgt, rough, metal, shine)); PLACES = {}; pen = [0, 0, 0]
F = lambda s, bold=True: ImageFont.truetype("C:/Windows/Fonts/" + ("bahnschrift.ttf"), s)
def font(s, style="Bold Condensed"):
    f = F(s)
    try: f.set_variation_by_name(style)
    except Exception: pass
    return f


def cell(name, w, h):
    if pen[0] + w + 8 > Z: pen[0] = 0; pen[1] += pen[2] + 8; pen[2] = 0
    x, y = pen[0] + 4, pen[1] + 4; pen[0] += w + 8; pen[2] = max(pen[2], h)
    assert y + h <= Z, "the sheet is full: " + name
    PLACES[name] = (x, y, w, h); return x, y


def words(name, text, size, colour, style="Bold Condensed", pad=6):
    f = font(size, style); b = C.multiline_textbbox((0, 0), text, font=f, spacing=size // 6); w, h = math.ceil(b[2] - b[0]) + 2 * pad, math.ceil(b[3] - b[1]) + 2 * pad
    x, y = cell(name, w, h); C.multiline_text((x + pad - b[0], y + pad - b[1]), text, font=f, fill=colour, spacing=size // 6)


INK, PALE, AMBER, RED, STENCIL = (18, 19, 21, 235), (226, 226, 220, 240), (240, 150, 20, 245), (196, 32, 24, 245), (150, 154, 146, 200)
for tone, c in (("ink", INK), ("pale", PALE), ("stencil", STENCIL)):
    words("vesper_" + tone, "VESPER", 104, c, "Bold SemiCondensed"); words("driveworks_" + tone, "DRIVEWORKS", 40, c, "SemiBold SemiCondensed")
# one maker per type: VESPER DRIVEWORKS performance, KARROW HEAVY WORKS industrial, HALBERD ORDNANCE military
words("karrow", "KARROW", 104, PALE, "Bold SemiCondensed"); words("heavyworks", "HEAVY WORKS", 40, PALE, "SemiBold SemiCondensed"); words("halberd", "HALBERD", 104, STENCIL, "Bold SemiCondensed"); words("ordnance", "ORDNANCE", 40, STENCIL, "SemiBold SemiCondensed")
words("perf", "PERF", 92, INK, "Bold SemiCondensed"); words("s500", "S-500", 60, INK); words("industrial", "INDUSTRIAL", 104, PALE, "Bold SemiCondensed"); words("m1250", "M-1250", 72, PALE)
words("military", "MILITARY", 104, STENCIL, "Bold SemiCondensed"); words("h2000", "H-2000", 72, STENCIL); words("maxload", "MAX LOAD 48 t", 52, PALE); words("nostep", "NO STEP", 56, STENCIL); words("lifthere", "LIFT HERE", 40, INK)
for d in "12": words("unit" + d, d, 230, PALE, "Bold")
for d in "123456AB": words("st" + d, d, 110, STENCIL)
words("small1", "SERVICE EVERY 200 JUMPS\nTORQUE 85 Nm   SEE MANUAL 7-14", 22, INK, "SemiBold"); words("small2", "SERVICE EVERY 200 JUMPS\nTORQUE 210 Nm   SEE MANUAL 7-14", 22, PALE, "SemiBold"); words("small3", "KEEP CLEAR OF THROAT WHILE CHARGED\nEARTH BOTH FEEDS BEFORE OPENING", 22, STENCIL, "SemiBold")


def triangle(name, edge, inside, size=120):
    x, y = cell(name, size, int(size * .9)); p = [(x + size / 2, y + 6), (x + size - 6, y + size * .9 - 8), (x + 6, y + size * .9 - 8)]
    C.polygon(p, fill=inside); C.line(p + p[:2], fill=edge, width=size // 14, joint="curve"); C.rectangle((x + size * .46, y + size * .33, x + size * .54, y + size * .60), fill=edge); C.rectangle((x + size * .46, y + size * .66, x + size * .54, y + size * .74), fill=edge)
triangle("warn_red", RED, (0, 0, 0, 0)); triangle("warn_amber", INK, AMBER); triangle("warn_stencil", STENCIL, (0, 0, 0, 0))


def tag(name, head, body, ground, ink, w=250, h=110):
    x, y = cell(name, w, h); C.rounded_rectangle((x, y, x + w - 1, y + h - 1), 8, fill=ground); C.rounded_rectangle((x + 4, y + 4, x + w - 5, y + h - 5), 6, outline=ink, width=3)
    C.text((x + 14, y + 10), head, font=font(38), fill=ink); C.multiline_text((x + 14, y + 56), body, font=font(18, "SemiBold"), fill=ink, spacing=3)
tag("hot", "HOT SURFACE", "LET COOL 10 MIN BEFORE\nTOUCHING THE SHELL", AMBER, INK); tag("moving", "MOVING PARTS", "KEEP HANDS OUT WHILE\nTHE DRUM TURNS", AMBER, INK); tag("danger", "DANGER", "FIELD OPENS FORWARD\nNO ONE WITHIN 40 m", (150, 30, 24, 240), PALE)
tag("inspect", "INSPECTED", "BAY 12     NEXT 04 / 82\nBY  J.T.", (222, 220, 210, 245), INK, 220, 110)
def plate(name, maker, number, spot=None):
    """A maker's plate. spot: a free place on the sheet, so that nothing else moves."""
    if spot: PLACES[name] = (*spot, 300, 170); x, y = spot
    else: x, y = cell(name, 300, 170)
    box = (x, y, x + 299, y + 169); C.rounded_rectangle(box, 8, fill=(172, 174, 176, 255)); M.rounded_rectangle(box, 8, fill=230); R.rounded_rectangle(box, 8, fill=80)
    C.text((x + 14, y + 10), maker, font=font(26), fill=INK); C.multiline_text((x + 14, y + 46), "TYPE    FIELD DRIVE\nNo.       %s\nCELL   1.2 GJ   30 kA\nMASS  SEE FRAME" % number, font=font(20, "SemiBold"), fill=INK, spacing=5)
    for i in range(11):
        for j in range(11):
            if rng.random() < .5 or (i in (0, 10) and j % 2 == 0): C.rectangle((x + 214 + i * 6, y + 84 + j * 6, x + 219 + i * 6, y + 89 + j * 6), fill=INK)
plate("serial", "VESPER DRIVEWORKS", "VD-7719-04"); plate("serial_karrow", "KARROW HEAVY WORKS", "KH-1250-31", (1560, 1330)); plate("serial_halberd", "HALBERD ORDNANCE", "HO-2000-07", (1560, 1520))
# the paint stripes: crisp edges, a chip here and there
wear = Image.fromarray((np.clip((cloud(N, 5, 0.75, 16) - 0.27) * 7, 0.0, 1) * 255).astype(np.uint8))
def painted(name, w, h, shapes, colour):
    x, y = cell(name, w, h); mask = Image.new("L", (w, h), 0); d = ImageDraw.Draw(mask)
    for s in shapes: d.polygon(s, fill=242)
    rub = np.asarray(mask, float); near = np.asarray(mask.filter(ImageFilter.GaussianBlur(max(2, h / 14))), float) / 242; chew = np.asarray(wear.crop((0, 0, w, h)), float) / 255
    rub *= np.where((near < 0.62) & (chew < .25), .35, 0.94 + 0.06 * chew); ground = Image.new("RGBA", (w, h), colour + (0,)); ground.putalpha(Image.fromarray(rub.astype(np.uint8))); col.paste(ground, (x, y))
YELLOW = (226, 172, 6)
painted("double_stripe", 600, 180, [[(4, 4), (596, 4), (596, 74), (4, 74)], [(4, 106), (596, 106), (596, 176), (4, 176)]], YELLOW)
painted("dash", 200, 40, [[(2, 2), (198, 2), (198, 38), (2, 38)]], YELLOW); painted("dash_orange", 200, 40, [[(2, 2), (198, 2), (198, 38), (2, 38)]], (232, 104, 16)); painted("dash_pale", 200, 40, [[(2, 2), (198, 2), (198, 38), (2, 38)]], (214, 214, 206))
painted("hazard", 640, 90, [[(i * 80 + 0, 88), (i * 80 + 40, 88), (i * 80 + 86, 2), (i * 80 + 46, 2)] for i in range(-1, 8)], (232, 104, 16)); painted("arrow", 150, 70, [[(2, 24), (90, 24), (90, 2), (148, 35), (90, 68), (90, 46), (2, 46)]], (214, 214, 206))


def bump(name, w, h, draw, ground=None, m=0, r=110):
    """A thing with height: draw(set of pens, x, y). ground: colour over the whole cell, or None = only what draw paints."""
    x, y = cell(name, w, h)
    if ground: C.rectangle((x, y, x + w, y + h), fill=ground); M.rectangle((x, y, x + w, y + h), fill=m); R.rectangle((x, y, x + w, y + h), fill=r)
    draw(x, y)
def screw(x, y, s=64):
    C.ellipse((x + 2, y + 2, x + s - 2, y + s - 2), fill=(26, 27, 29, 255)); H.ellipse((x + 2, y + 2, x + s - 2, y + s - 2), fill=70); C.ellipse((x + 8, y + 8, x + s - 8, y + s - 8), fill=(150, 152, 156, 255)); M.ellipse((x + 8, y + 8, x + s - 8, y + s - 8), fill=255); R.ellipse((x + 8, y + 8, x + s - 8, y + s - 8), fill=80); H.ellipse((x + 8, y + 8, x + s - 8, y + s - 8), fill=170)
    p = [(x + s / 2 + s * .19 * math.cos(math.radians(60 * i + 12)), y + s / 2 + s * .19 * math.sin(math.radians(60 * i + 12))) for i in range(6)]; C.polygon(p, fill=(14, 14, 15, 255)); H.polygon(p, fill=60)
bump("screw", 64, 64, screw)
def slots(x, y):
    for i in range(6):
        b = (x + 8, y + 8 + i * 24, x + 192, y + 20 + i * 24); C.rounded_rectangle(b, 6, fill=(8, 8, 9, 255)); H.rounded_rectangle(b, 6, fill=30)
bump("slots", 200, 156, slots)
def mesh(x, y):
    C.rounded_rectangle((x, y, x + 319, y + 199), 14, fill=(20, 21, 23, 255)); M.rectangle((x, y, x + 319, y + 199), fill=200); H.rounded_rectangle((x + 5, y + 5, x + 314, y + 194), 12, fill=90)
    for j in range(12):
        for i in range(20):
            q = (x + 16 + i * 14.6 + (j % 2) * 7, y + 14 + j * 14.6); C.ellipse((*q, q[0] + 9, q[1] + 9), fill=(2, 2, 3, 255)); H.ellipse((*q, q[0] + 9, q[1] + 9), fill=20)
bump("mesh", 320, 200, mesh)
def hatch(x, y):
    H.rounded_rectangle((x + 4, y + 4, x + 295, y + 195), 26, fill=60); H.rounded_rectangle((x + 12, y + 12, x + 287, y + 187), 20, fill=135); C.rounded_rectangle((x + 4, y + 4, x + 295, y + 195), 26, outline=(10, 10, 11, 235), width=7)
    for q in ((24, 24), (252, 24), (24, 152), (252, 152)): screw(x + q[0], y + q[1], 28)
bump("hatch", 300, 200, hatch)
def seam(x, y): C.rectangle((x, y + 6, x + 499, y + 11), fill=(8, 8, 9, 240)); H.rectangle((x, y + 6, x + 499, y + 11), fill=40)
bump("seam", 500, 18, seam)
def weld(x, y):
    for i in range(62): C.ellipse((x + i * 8, y + 4, x + i * 8 + 16, y + 28), fill=(96, 92, 88, 255)); H.ellipse((x + i * 8 + 2, y + 5, x + i * 8 + 14, y + 27), fill=150 + (i % 2) * 40); M.ellipse((x + i * 8, y + 4, x + i * 8 + 16, y + 28), fill=200)
bump("weld", 512, 32, weld)
def tread(x, y):
    for j in range(8):
        for i in range(16):
            cx, cy = x + 16 + i * 32, y + 16 + j * 32; s = 1 if (i + j) % 2 else -1; p = [(cx - 12, cy - 9 * s - 3), (cx - 9, cy - 9 * s + 4), (cx + 12, cy + 9 * s + 3), (cx + 9, cy + 9 * s - 4)]; H.polygon(p, fill=210)
bump("tread", 512, 256, tread, (24, 25, 27, 255), 120, 120)
def display(x, y, colour, ground):
    C.rectangle((x, y, x + 255, y + 255), fill=(6, 3, 3, 255)); [E.rounded_rectangle((x + 6 + i, y + 6 + i, x + 249 - i, y + 249 - i), 14, fill=tuple(int(g * (.12 + .88 * min(1, i / 60))) for g in ground)) for i in range(0, 61, 2)]; R.rectangle((x, y, x + 255, y + 255), fill=30)
    for r, g in ((92, 60), (66, 78), (40, 96)):   # our sign: three nested arcs and a dot
        for s in (0, 180): E.arc((x + 128 - r, y + 112 - r, x + 128 + r, y + 112 + r), s - g + 90 * 0, s + g, fill=colour, width=11)
    E.ellipse((x + 116, y + 100, x + 140, y + 124), fill=colour); E.rectangle((x + 96, y + 228, x + 160, y + 234), fill=colour); E.rectangle((x + 14, y + 14, x + 60, y + 20), fill=colour); E.rectangle((x + 196, y + 14, x + 242, y + 20), fill=colour)
bump("status", 256, 256, lambda x, y: display(x, y, (255, 255, 255), (20, 20, 20)))   # grey: the material gives it the colour of the lens (blue, orange, red, off)
def panel(x, y):
    """The industrial drive's big round status panel, grey like the small one: charge round the rim, our sign, range and a row of bars."""
    C.ellipse((x, y, x + 639, y + 639), fill=(5, 5, 6, 255)); R.rectangle((x, y, x + 639, y + 639), fill=30); m = (x + 320, y + 320); E.ellipse((x + 8, y + 8, x + 631, y + 631), fill=(4, 4, 4))
    for i in range(60):
        if 26 <= i <= 34: continue   # open below
        t = math.radians(i * 6 - 90); big = i % 5 == 0; E.line([(m[0] + r * math.cos(t), m[1] + r * math.sin(t)) for r in (262 if big else 274, 302)], fill=(255,) * 3 if big else (150,) * 3, width=11 if big else 7)
    E.arc((x + 78, y + 78, x + 562, y + 562), 118, 62, fill=(120,) * 3, width=6)
    for r, g in ((132, 58), (94, 76), (56, 94)):
        for s in (0, 180): E.arc((m[0] - r, y + 232 - r, m[0] + r, y + 232 + r), s - g, s + g, fill=(255,) * 3, width=15)
    E.ellipse((m[0] - 17, y + 215, m[0] + 17, y + 249), fill=(255,) * 3); E.text((m[0], y + 424), "1250 KM", font=font(84, "Bold SemiCondensed"), fill=(255,) * 3, anchor="mm"); E.text((m[0], y + 484), "JUMP RANGE", font=font(30, "SemiBold SemiCondensed"), fill=(170,) * 3, anchor="mm")
    for i in range(9): E.rectangle((m[0] - 99 + i * 22, y + 520, m[0] - 83 + i * 22, y + 546), fill=(255,) * 3)
bump("panel", 640, 640, lambda x, y: panel(x, y))


def soft(name, w, h, f, colour):
    x, y = cell(name, w, h); v, u = np.mgrid[0:h, 0:w]; a = np.clip(f(u / w, v / h), 0, 1) * (0.55 + 0.45 * np.asarray(Image.fromarray((streak * 255).astype(np.uint8)).resize((w, h)), float) / 255)
    im = Image.new("RGBA", (w, h), colour + (0,)); im.putalpha(Image.fromarray((a * 255).astype(np.uint8))); col.paste(im, (x, y)); R.rectangle((x, y, x + w, y + h), fill=210)
soft("grime_edge", 512, 128, lambda u, v: (v ** 2.2) * 0.75 * np.clip(np.minimum(u, 1 - u) * 8, 0, 1), (22, 19, 16)); soft("soot", 256, 256, lambda u, v: np.clip(1.05 - 2.1 * np.hypot(u - .5, v - .5), 0, 1) ** 1.3 * 0.85, (10, 9, 9))
def scratches(u, v): return np.clip(np.asarray(SC, float) / 255, 0, 1)
SC = Image.new("L", (384, 256), 0); sd = ImageDraw.Draw(SC)
for s in range(4):   # long scrapes beside one another, each deep in the middle and gone at its ends
    y0 = 70 + s * 34 + rng.random() * 10; x0, x1 = 24 + rng.random() * 90, 250 + rng.random() * 110
    for i in range(60): u = i / 60; x = x0 + (x1 - x0) * u; deep = math.sin(math.pi * u) * (.45 + .55 * rng.random()); sd.line((x, y0 - 34 * u, x + (x1 - x0) / 60 + 1, y0 - 34 * (u + 1 / 60)), fill=int(210 * deep), width=1 + (s % 2) + int(deep > .7))
soft("scratches", 384, 256, scratches, (196, 194, 188))
# colour bleeds under see-through parts, so that edges don't get dark rims
rgb = np.asarray(col, float); a = rgb[..., 3:] / 255; blur = np.stack([np.asarray(Image.fromarray((rgb[..., i] * a[..., 0]).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)), float) for i in range(3)], -1); wa = np.asarray(Image.fromarray((a[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)), float)[..., None] / 255
filled = np.where(a > 0.02, rgb[..., :3], blur / np.maximum(wa, 1e-3)); Image.fromarray(np.clip(filled, 0, 255).astype(np.uint8)).save(T + "/sheet_colour.png"); Image.fromarray(rgb[..., 3].astype(np.uint8)).save(T + "/sheet_cover.png")
save("sheet_normal.png", normals(np.asarray(hgt.filter(ImageFilter.GaussianBlur(1.2)), float) / 255, 5.0), "RGB"); rough.save(T + "/sheet_rough.png"); metal.save(T + "/sheet_metal.png"); shine.save(T + "/sheet_light.png")
json.dump({"size": Z, "places": PLACES}, open(T + "/sheet.json", "w"), indent=0); prev = Image.new("RGB", (Z, Z), (110, 112, 114)); prev.paste(Image.open(T + "/sheet_colour.png"), mask=Image.open(T + "/sheet_cover.png")); prev = Image.fromarray(np.maximum(np.asarray(prev), np.asarray(shine))); prev.resize((1200, 1200)).save(T + "/preview.png"); print(len(PLACES), "things on the sheet, used down to", pen[1] + pen[2], "of", Z)


# -- the hologram: the round panel as pure light, one cell per range, twice as fine, with a soft halo
def hologram(ranges, S=1024):
    sheet = Image.new("L", (S * len(ranges), S), 0)
    for n, km in enumerate(ranges):
        im = Image.new("L", (2 * S, 2 * S), 0); d = ImageDraw.Draw(im); k = 2 * S / 640; m = (S, S); arc = lambda cx, cy, r, a, b, w, v: d.arc((cx - r * k, cy - r * k, cx + r * k, cy + r * k), a, b, fill=v, width=int(w * k))
        for i in range(60):
            if 26 <= i <= 34: continue
            t = math.radians(i * 6 - 90); big = i % 5 == 0; d.line([(S + r * k * math.cos(t), S + r * k * math.sin(t)) for r in (266 if big else 280, 304)], fill=235 if big else 130, width=int((9 if big else 5) * k))
        arc(S, S, 242, 118, 62, 5, 110)
        for r, g in ((132, 58), (94, 76), (56, 94)):
            for s in (0, 180): arc(S, 232 * k, r, s - g, s + g, 14, 225)
        d.ellipse((S - 17 * k, 215 * k, S + 17 * k, 249 * k), fill=225); d.text((S, 424 * k), km + " KM", font=font(int(88 * k), "Bold SemiCondensed"), fill=255, anchor="mm"); d.text((S, 486 * k), "JUMP RANGE", font=font(int(30 * k), "SemiBold SemiCondensed"), fill=170, anchor="mm")
        for i in range(9): d.rectangle((S + (-99 + i * 22) * k, 520 * k, S + (-83 + i * 22) * k, 546 * k), fill=225)
        im = im.resize((S, S), Image.LANCZOS); a = np.asarray(im, float); halo = np.asarray(im.filter(ImageFilter.GaussianBlur(14)), float); yy, xx = np.mgrid[0:S, 0:S]; r = np.hypot(xx - S / 2, yy - S / 2) / (S / 2); haze = np.where(r < .97, 7 + 10 * np.clip((r - .8) / .17, 0, 1), 0)
        sheet.paste(Image.fromarray(np.clip(a + halo * .30 + haze, 0, 255).astype(np.uint8)), (n * S, 0))
    sheet.save(T + "/holo.png")
hologram(("500", "2000", "3000"))
