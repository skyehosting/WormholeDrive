"""The pictures only Prototech drives have. python proto_pictures.py <folder>
machine    fine machined panels for the black body (tone, rough, normal), repeats
ceramic    the armour (tone, rough, normal), repeats
proto_marks  PROTOTECH, the three classes, their ranges and eight signs of its own, as cover; proto_marks.json says where each one is"""
import json
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

OUT, S = sys.argv[1], 1024


def save(name, x): Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, name + ".png"), optimize=True)
def soft(x, by): return gaussian_filter(x, by, mode="wrap")
def normal(h, deep):
    """Height in pixels to a tangent space normal map (green up)."""
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2 * deep, (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2 * deep; n = np.stack((-dx, -dy, np.ones_like(h)), -1); return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5


class Machine:
    """A repeating field of small panels: grooves, slots, ribs, pins."""
    def __init__(self, dice): self.dice, self.h, self.tone, self.rough = dice, np.zeros((S, S)), np.ones((S, S)), np.full((S, S), .42)

    def split(self, x0, y0, x1, y1):
        w, h = x1 - x0, y1 - y0
        if max(w, h) > 250 or (max(w, h) > 90 and self.dice.random() < .72):
            k = self.dice.choice((.35, .5, .5, .65))
            if w >= h: m = int(round((x0 + w * k) / 8) * 8); self.split(x0, y0, m, y1); self.split(m, y0, x1, y1)
            else: m = int(round((y0 + h * k) / 8) * 8); self.split(x0, y0, x1, m); self.split(x0, m, x1, y1)
        else: self.panel(x0 + 2, y0 + 2, x1 - 2, y1 - 2)

    def panel(self, x0, y0, x1, y1):
        d = self.dice; w, h = x1 - x0, y1 - y0; at = np.s_[y0:y1, x0:x1]
        if min(w, h) < 6: return
        self.h[at] = 3 + d.integers(0, 4) * 1.6; self.tone[at] = d.uniform(.80, 1.15); self.rough[at] = d.uniform(.33, .52); kind = d.random()
        if kind < .22 and min(w, h) > 30:
            n = max(2, max(w, h) // 14)
            for i in range(n):
                q = 7 + i * (max(w, h) - 14) / n; a, b = int(q), int(q + (max(w, h) - 14) / n * .5)
                self.h[(np.s_[y0 + 7:y1 - 7, x0 + a:x0 + b] if w > h else np.s_[y0 + a:y0 + b, x0 + 7:x1 - 7])] -= 4
        elif kind < .40 and min(w, h) > 36: self.h[y0 + 9:y1 - 9, x0 + 9:x1 - 9] += 2.4; self.h[y0 + 14:y1 - 14, x0 + 14:x1 - 14] -= 1.2
        elif kind < .52 and min(w, h) > 24: m = (y0 + y1) // 2; self.h[m - 2:m + 2, x0 + 6:x1 - 6] -= 3
        if min(w, h) > 26 and d.random() < .45:
            for px, py in ((x0 + 6, y0 + 6), (x1 - 7, y0 + 6), (x0 + 6, y1 - 7), (x1 - 7, y1 - 7)): v, u = np.mgrid[-4:5, -4:5]; r = np.hypot(u, v); self.h[py - 4:py + 5, px - 4:px + 5][r < 3.6] -= 2.2; self.h[py - 4:py + 5, px - 4:px + 5][r < 1.6] += 1.5

    def write(self):
        self.split(0, 0, S, S); h = soft(self.h, .8); brush = soft(self.dice.normal(0, 1, (S, S)), (.6, 14)); brush /= brush.std(); cavity = np.clip((soft(self.h, 7) - self.h) / 6, 0, 1)
        save("machine_normal", normal(h + brush * .05, .55)); save("machine_tone", (self.tone * (1 + .05 * brush) * (1 - .55 * soft(cavity, .8))) * .72); save("machine_rough", soft(self.rough, .7) + .03 * brush + .18 * soft(cavity, 1))


def ceramic(dice):
    n = lambda *by: (lambda x: x / x.std())(soft(dice.normal(0, 1, (S, S)), by)); cloud, mid, grain = n(90, 90), n(18, 18), n(1.3, 1.3)
    lay = (lambda x: x / x.std())(soft(dice.normal(0, 1, (S, S)), (.7, 9)))      # the fine lay left by grinding
    save("ceramic_tone", .90 + .004 * cloud + .004 * mid + .010 * lay); save("ceramic_rough", .36 + .008 * cloud + .008 * mid + .022 * lay + .008 * grain); save("ceramic_normal", normal(grain * .06 + lay * .16 + mid * .3, .30))


# strokes of our own letters on a field 1 wide and 1 high, y down
LETTERS = {"0": [[(.22, 0), (.78, 0), (1, .2), (1, .8), (.78, 1), (.22, 1), (0, .8), (0, .2), (.22, 0)]], "1": [[(.1, .2), (.8, 0), (.8, 1)]],
           "3": [[(0, 0), (.78, 0), (1, .18), (1, .34), (.8, .5), (1, .66), (1, .82), (.78, 1), (0, 1)], [(.3, .5), (.8, .5)]], "5": [[(1, 0), (0, 0), (0, .44), (.78, .44), (1, .62), (1, .8), (.78, 1), (0, 1)]],
           "7": [[(0, 0), (1, 0), (1, .2), (.42, 1)]],
           "8": [[(.22, 0), (.78, 0), (1, .18), (1, .34), (.8, .5), (.2, .5), (0, .34), (0, .18), (.22, 0)], [(.2, .5), (0, .66), (0, .82), (.22, 1), (.78, 1), (1, .82), (1, .66), (.8, .5)]],
           "A": [[(0, 1), (0, .24), (.26, 0), (.74, 0), (1, .24), (1, 1)], [(.26, .62), (1, .62)]], "C": [[(1, 0), (.22, 0), (0, .2), (0, .8), (.22, 1), (1, 1)]],
           "D": [[(0, 0), (.74, 0), (1, .24), (1, .76), (.74, 1), (0, 1), (0, .26)]], "E": [[(1, 0), (.22, 0), (0, .2), (0, .8), (.22, 1), (1, 1)], [(.26, .5), (.86, .5)]],
           "F": [[(1, 0), (.22, 0), (0, .2), (0, 1)], [(.26, .5), (.86, .5)]], "H": [[(0, 0), (0, 1)], [(1, 0), (1, 1)], [(.26, .5), (1, .5)]], "I": [[(.5, 0), (.5, 1)]], "L": [[(0, 0), (0, .8), (.22, 1), (1, 1)]],
           "M": [[(0, 1), (0, 0), (.5, .46), (1, 0), (1, 1)]], "N": [[(0, 1), (0, 0), (1, 1), (1, 0)]], "O": [[(.22, 0), (.78, 0), (1, .2), (1, .8), (.78, 1), (.22, 1), (0, .8), (0, .2), (.22, 0)]],
           "P": [[(0, 1), (0, 0), (.78, 0), (1, .2), (1, .42), (.78, .62), (.26, .62)]], "R": [[(0, 1), (0, 0), (.78, 0), (1, .2), (1, .4), (.78, .58), (.26, .58)], [(.62, .58), (1, 1)]],
           "S": [[(1, 0), (.22, 0), (0, .18), (0, .34), (.2, .5), (.8, .5), (1, .66), (1, .82), (.78, 1), (0, 1)]], "T": [[(0, 0), (1, 0)], [(.5, .22), (.5, 1)]],
           "U": [[(0, 0), (0, .8), (.22, 1), (.78, 1), (1, .8), (1, 0)]], "Y": [[(0, 0), (.5, .46), (1, 0)], [(.5, .46), (.5, 1)]]}
SIGNS = [[[(0, .2), (.5, 0), (1, .2)], [(0, .5), (.5, .3), (1, .5), (1, 1)], [(.5, .62), (.5, 1)]], [[(0, 0), (0, .7), (.5, 1)], [(.4, 0), (.4, .55), (1, .85)], [(.8, 0), (1, .3)]], [[(.5, 0), (1, .5), (.5, 1), (0, .5)], [(.5, .42), (.5, .58)]], [[(0, 1), (.35, .5), (0, 0)], [(.45, 1), (.8, .5), (.45, 0)], [(1, .4), (1, .6)]],
         [[(0, 0), (1, 0)], [(.2, .3), (.2, 1), (1, 1)], [(.6, .3), (1, .3), (1, .7)]], [[(0, .3), (.3, 0), (1, 0)], [(0, .7), (.3, 1), (1, 1)], [(.4, .5), (1, .5)]], [[(0, 0), (.5, .35), (1, 0)], [(.5, .55), (.5, 1)], [(0, .6), (0, 1)], [(1, .6), (1, 1)]], [[(1, 0), (0, .4), (1, .8)], [(0, .75), (.6, 1)]]]


class Marks:
    """The sheet of signs: rows of cells, written four times as large and made small."""
    def __init__(self, w=1024, h=512): self.w, self.h, self.places, self.x, self.y = w, h, {}, 8, 8; self.im = Image.new("L", (w * 4, h * 4)); self.pen = ImageDraw.Draw(self.im)

    def strokes(self, lines, x, y, w, h, thick):
        t = thick * 4
        for line in lines:
            p = [((x + a * w) * 4, (y + b * h) * 4) for a, b in line]
            for (ax, ay), (bx, by) in zip(p, p[1:]):
                d = max(np.hypot(bx - ax, by - ay), 1e-6); ux, uy = (bx - ax) / d * t / 2, (by - ay) / d * t / 2; ax, ay, bx, by = ax - ux * .42, ay - uy * .42, bx + ux * .42, by + uy * .42; self.pen.polygon([(ax - uy, ay + ux), (bx - uy, by + ux), (bx + uy, by - ux), (ax + uy, ay - ux)], fill=255)

    def cell(self, name, w, h):
        if self.x + w > self.w: self.x, self.y = 8, self.y + h + 16
        self.places[name] = (self.x - 4, self.y - 4, w + 8, h + 8); at = self.x, self.y; self.x += w + 20; return at

    def word(self, name, text, high, thick, gap=.42):
        """I and 1 take less room."""
        full = high * .92; wide = [full * {"I": .34, "1": .60}.get(c, 1) for c in text]; x, y = self.cell(name, int(sum(wide) + full * gap * (len(text) - 1)) + thick, high + thick); x += thick / 2
        for c, w in zip(text, wide): self.strokes(LETTERS[c], x, y + thick / 2, w, high, thick); x += w + full * gap

    def line(self): self.x, self.y = 8, self.y + 90

    def write(self):
        for words in (("PROTOTECH", "PERF"), ("INDUSTRIAL",), ("MILITARY",)):
            for w in words: self.word(w.lower(), w, 60, 9)
            self.line()
        for km in ("750", "1875", "3000"): self.word(km, km, 60, 9, .32)
        self.line()
        for i, s in enumerate(SIGNS): x, y = self.cell(f"sign{i}", 46, 56); self.strokes(s, x + 4, y + 4, 38, 48, 6)
        x, y = self.cell("row", 330, 40)
        for i, k in enumerate((3, 0, 6, 5, 1, 7, 4, 2)): self.strokes(SIGNS[k], x + 3 + i * 41, y + 4, 23, 31, 3.6)
        x, y = self.cell("tick", 70, 40)
        for i in range(5): self.pen.rectangle([(x + i * 14) * 4, y * 4, (x + i * 14 + 6) * 4, (y + (40 if i in (0, 4) else 22)) * 4], fill=255)
        self.im.resize((self.w, self.h), Image.LANCZOS).save(os.path.join(OUT, "proto_marks.png"), optimize=True)
        with open(os.path.join(OUT, "proto_marks.json"), "w", encoding="utf-8") as f:
            json.dump({"size": (self.w, self.h), "places": self.places}, f)


if __name__ == "__main__":
    Machine(np.random.default_rng(5000)).write(); ceramic(np.random.default_rng(7)); Marks().write()
