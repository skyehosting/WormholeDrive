"""What somebody without a licence paints on a machine, all on one sheet: python site_pictures.py <folder for site_marks.png and .json>"""
import json, os, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import numpy as np
F = "C:/Windows/Fonts/"; S = 2048; sheet = Image.new("RGBA", (S, S), (90, 90, 90, 0)); places = {}; x = y = 8; row = 0; random.seed(7)
def font(size, weight="Bold"): f = ImageFont.truetype(F + "bahnschrift.ttf", size); f.set_variation_by_name(weight); return f
def put(name, im):
    global x, y, row
    if x + im.width + 8 > S: x, y, row = 8, y + row + 10, 0
    sheet.paste(im, (x, y)); places[name] = (x, y, im.width, im.height); x += im.width + 10; row = max(row, im.height)
def text(t, f, ink, pad=10):
    box = f.getbbox(t); im = Image.new("RGBA", (box[2] - box[0] + 2 * pad, box[3] - box[1] + 2 * pad), (*ink, 0)); ImageDraw.Draw(im).text((pad - box[0], pad - box[1]), t, font=f, fill=(*ink, 255)); return im
def worn(im, much=.35):
    """Paint that has gone thin in places."""
    r = np.random.default_rng(im.width); n = np.asarray(Image.fromarray((r.random((im.height // 6 + 2, im.width // 6 + 2)) * 255).astype("u1")).resize(im.size, Image.BICUBIC), float) / 255; n = .6 * n + .4 * np.asarray(Image.fromarray((r.random((im.height // 2 + 1, im.width // 2 + 1)) * 255).astype("u1")).resize(im.size, Image.BICUBIC), float) / 255
    a = np.asarray(im).copy(); a[..., 3] = (a[..., 3] * np.clip((n - much * .75) * 6, 0, 1)).astype("u1"); return Image.fromarray(a)
def stencil(t, size, ink, slit=.045):
    im = text(t, font(size), ink); a = np.asarray(im).copy(); w = max(3, int(size * slit)); f = font(size); at = 10
    for ch in t: c = f.getlength(ch); m = int(at + c / 2); a[:, m - w // 2:m + w // 2 + 1, 3] = 0 if ch not in " 1-/.I" else a[:, m - w // 2:m + w // 2 + 1, 3]; at += c
    return worn(Image.fromarray(a), .30)
def sprayed(im, ink=(14, 14, 15)):
    """A maker's name, gone over with a can of black."""
    w, h = im.size; big = Image.new("RGBA", (w + 60, h + 60), (*ink, 0)); big.paste(im, (30, 30)); mask = Image.new("L", big.size, 0); d = ImageDraw.Draw(mask)
    for k in range(3): yy = 30 + h * (.28 + .22 * k); d.line([(16 + random.random() * 14, yy + random.randint(-6, 6)), (w * .5 + 30, yy + random.randint(-8, 8)), (w + 34 + random.random() * 14, yy + random.randint(-6, 6))], fill=235, width=int(h * .27), joint="curve")
    mask = mask.filter(ImageFilter.GaussianBlur(5)); cover = Image.new("RGBA", big.size, (*ink, 255)); m = np.asarray(mask, float) / 255; b = np.asarray(big, float); rgb = b[..., :3] * (1 - m[..., None]) + np.array(ink) * m[..., None]; a = np.maximum(b[..., 3], m * 255); return Image.fromarray(np.concatenate((rgb, a[..., None]), -1).astype("u1"))
PALE, RED, INK, AMBER, YEL = (218, 216, 206), (176, 34, 22), (18, 18, 19), (236, 150, 22), (222, 176, 20)
hand = lambda t, size, ink, f="Inkfree.ttf": worn(text(t, ImageFont.truetype(F + f, size), ink).rotate(random.uniform(-2.5, 2.5), expand=True, resample=Image.BICUBIC), .12)
def bolder(im, r=3): return Image.merge("RGBA", (*im.split()[:3], im.split()[3].filter(ImageFilter.MaxFilter(r))))
put("seven", stencil("07", 300, PALE)); put("article", stencil("TEST ARTICLE", 120, PALE)); put("seven_red", stencil("07", 200, RED))
put("karrow_out", sprayed(text("KARROW", font(110), PALE))); put("halberd_out", sprayed(text("HALBERD", font(110), (128, 130, 118)))); put("vesper_out", sprayed(text("VESPER", font(110), INK)))
for n, t, s, c in (("pulls", "IT PULLS. STAND BACK", 92, RED), ("never", "NEVER OPEN WHILE IT RUNS", 78, PALE), ("runs", "run 41 ok   run 42 ok   run 43 ??", 70, PALE), ("tony", "ask before touching", 64, PALE), ("hum", "if it hums, leave", 72, YEL), ("fused", "fused shut", 62, RED), ("feed", "feed B is live!", 70, PALE)): put(n, bolder(hand(t, s, c)))
tally = Image.new("RGBA", (420, 130), (*PALE, 0)); d = ImageDraw.Draw(tally)
for g in range(4):
    for i in range(4): d.line([(14 + g * 100 + i * 18 + random.randint(-2, 2), 14 + random.randint(0, 8)), (12 + g * 100 + i * 18 + random.randint(-3, 3), 112 + random.randint(-6, 6))], fill=(*PALE, 255), width=7)
    if g < 3: d.line([(2 + g * 100, 88), (82 + g * 100, 34)], fill=(*PALE, 255), width=7)
put("tally", worn(tally, .1))
def plate_(w, h, ground, edge): im = Image.new("RGBA", (w, h), (0, 0, 0, 0)); ImageDraw.Draw(im).rounded_rectangle((1, 1, w - 2, h - 2), 14, fill=(*ground, 255), outline=(*edge, 255), width=5); return im
p = plate_(420, 230, (168, 170, 172), (60, 62, 64)); d = ImageDraw.Draw(p); f = font(30, "SemiBold")
for i, (a, b) in enumerate((("BUILT BY", 210), ("SERIAL", 160), ("LICENCE", 230), ("MAX FIELD", 120))): d.text((22, 24 + 48 * i), a, font=f, fill=INK); d.rectangle((180, 26 + 48 * i, 180 + b, 54 + 48 * i), fill=INK)
put("plate", p)
p = plate_(420, 190, AMBER, INK); d = ImageDraw.Draw(p); d.polygon([(62, 18), (26, 104), (58, 104), (42, 172), (104, 78), (70, 78), (92, 18)], fill=INK); d.text((130, 22), "400 kV", font=font(84), fill=INK); d.text((132, 122), "NO ISOLATOR FITTED", font=font(28, "SemiBold"), fill=INK); put("live", p)
p = Image.new("RGBA", (900, 90), (*YEL, 255)); d = ImageDraw.Draw(p)
for i in range(-1, 12): d.polygon([(i * 90, 90), (i * 90 + 45, 90), (i * 90 + 135, 0), (i * 90 + 90, 0)], fill=(*INK, 255))
put("chevron", worn(p, .22))
for i in range(1, 9): p = plate_(110, 60, (225, 222, 205), (225, 222, 205)); ImageDraw.Draw(p).text((55, 31), f"A{i}", font=font(44), fill=INK, anchor="mm"); put(f"tag{i}", p)
p = Image.new("RGBA", (520, 110), (150, 152, 150, 255)); a = np.asarray(p).copy(); a[..., :3] = np.clip(a[..., :3] + np.random.default_rng(1).normal(0, 6, a.shape[:2])[..., None], 0, 255); a[:, :6, 3] = 0; a[:, -5:, 3] = 0; p = Image.fromarray(a); p.alpha_composite(bolder(text("hold until Monday", ImageFont.truetype(F + "Inkfree.ttf", 58), INK)), (16, 10)); put("tape", p)
out = sys.argv[1]; sheet.save(os.path.join(out, "site_marks.png"))
with open(os.path.join(out, "site_marks.json"), "w", encoding="utf-8") as f: json.dump(dict(size=S, places=places), f)
print("MADE site marks")
