"""The pictures on the control wall's displays, all on one sheet: python screen_pictures.py <folder for screens.png and .json>. Grey is light.
They stand still: the wall is on standby (stations.py) until its displays show what the station does."""
import json
import math
import os
import sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

PLACES = {"link": (0, 0, 1024, 512), "power": (1024, 0, 512, 512), "core": (1536, 0, 512, 512), "gates": (0, 512, 512, 512), "gate": (512, 512, 512, 512), "banner": (0, 1024, 2048, 192), "wave": (1024, 512, 1024, 512), "touch": (0, 1216, 1024, 256)}
SIZE = (2048, 2048); W, M, L = 255, 150, 70


def font(size, weight="SemiBold Condensed"): f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size); f.set_variation_by_name(weight); return f


class Sheet:
    def __init__(self): self.im = Image.new("L", SIZE, 0); self.d = ImageDraw.Draw(self.im)

    def at(self, name): self.x, self.y, self.w, self.h = PLACES[name]
    def text(self, x, y, words, size, tone=W, anchor="ls", weight="SemiBold Condensed"): self.d.text((self.x + x, self.y + y), words, font=font(size, weight), fill=tone, anchor=anchor)
    def line(self, points, tone=W, wide=4): self.d.line([(self.x + a, self.y + b) for a, b in points], fill=tone, width=wide, joint="curve")
    def box(self, a, b, c, d, tone=W, fill=None, wide=3): self.d.rectangle((self.x + a, self.y + b, self.x + c, self.y + d), outline=tone, fill=fill, width=wide)
    def round(self, x, y, r, tone=W, wide=4, start=0, end=360): self.d.arc((self.x + x - r, self.y + y - r, self.x + x + r, self.y + y + r), start, end, fill=tone, width=wide)
    def dot(self, x, y, r, tone=W): self.d.ellipse((self.x + x - r, self.y + y - r, self.x + x + r, self.y + y + r), fill=tone)
    def head(self, words, right=""): self.text(34, 62, words, 44, M); right and self.text(self.w - 34, 62, right, 44, W, "rs"); self.line([(34, 82), (self.w - 34, 82)], L, 3)

    def link(self):
        """This station and the one it is linked to, with the way between them."""
        self.at("link"); self.head("STATION LINK", "READY")
        for x, name in ((190, "THIS STATION"), (834, "STATION B")):
            for r, t in ((74, W), (54, M), (34, W)): self.round(x, 250, r, t, 5)
            self.dot(x, 250, 10); self.text(x, 392, name, 46, W, "ms")
        way = [(280 + i * 464 / 60, 250 - 46 * math.sin(math.pi * i / 60) * math.cos(6 * math.pi * i / 60)) for i in range(61)]
        self.line(way, W, 5); self.text(512, 392, "2,140 KM", 64, W, "ms", "Bold Condensed"); self.text(512, 446, "REACH 4,000 KM", 36, M, "ms")
        for i in range(24): self.box(34 + 40 * i, 474, 34 + 40 * i + 30, 490, W if i < 13 else L, W if i < 13 else None, 2)

    def power(self):
        self.at("power"); self.head("CHARGE", "100 %")
        for i in range(12): self.box(34, 372 - 23 * i, 250, 372 - 23 * i + 16, W, W, 2)
        self.text(290, 190, "12.0", 92, W, weight="Bold Condensed"); self.text(290, 232, "MWh", 40, M); self.text(290, 340, "0 MW", 60, W); self.text(290, 380, "INPUT", 36, M); self.text(34, 462, "STORE 12 MWh   MAX 80 MW", 38, M)

    def core(self):
        self.at("core"); self.head("CORE", "COLD"); self.round(256, 280, 150, L, 26, 140, 400); self.round(256, 280, 150, W, 26, 140, 140 + 260 * .12)
        self.text(256, 300, "12 %", 96, W, "ms", "Bold Condensed"); self.text(256, 350, "HEAT", 40, M, "ms"); self.text(256, 470, "COOLANT FLOW OK", 38, M, "ms")

    def gates(self):
        self.at("gates")
        self.head("STATIONS")
        for i, (name, far) in enumerate((("STATION B", "2,140"), ("ICE MINE", "860"), ("SHIPYARD", "1,310"), ("OUTPOST 4", "3,720"), ("RELAY", "3,980"))):
            y = 144 + 72 * i
            if i == 0: self.box(24, y - 46, 488, y + 18, W, L, 3)
            self.dot(56, y - 14, 9, W if i == 0 else M); self.text(84, y, name, 44, W if i == 0 else M); self.text(470, y, far + " KM", 40, W if i == 0 else M, "rs")

    def gate(self):
        self.at("gate"); self.head("GATE", "50 M")
        for r, t, w in ((150, W, 7), (128, M, 4), (100, L, 4), (72, L, 3)): self.round(256, 290, r, t, w)
        for i in range(24): a = math.radians(15 * i); self.line([(256 + 158 * math.cos(a), 290 + 158 * math.sin(a)), (256 + (176 if i % 2 else 186) * math.cos(a), 290 + (176 if i % 2 else 186) * math.sin(a))], M, 4)
        self.text(256, 312, "SHUT", 64, W, "ms", "Bold Condensed")

    def wave(self):
        """The field over time."""
        self.at("wave"); self.head("FIELD", "STEADY")
        for i in range(9): self.line([(34 + 119.5 * i, 110), (34 + 119.5 * i, 420)], 34, 2)
        for i in range(5): self.line([(34, 110 + 77.5 * i), (990, 110 + 77.5 * i)], 34, 2)
        high = 50
        for shift, tone, wide in ((0, W, 6), (.9, M, 4), (1.8, L, 4)): self.line([(34 + 4 * i, 265 - high * math.sin(i / 17 + shift) * (.55 + .45 * math.sin(i / 61 + shift))) for i in range(240)], tone, wide)
        self.text(34, 474, "A  B  C", 44, M); self.text(990, 474, "LOCK 99.8 %", 44, W, "rs")

    def banner(self):
        self.at("banner"); self.text(60, 128, "WORMHOLE STATION", 104, W, weight="Bold Condensed"); self.text(1210, 126, "TO STATION B   2,140 KM", 80, M, "ms"); self.text(1988, 128, "READY", 104, W, "rs", "Bold Condensed"); self.line([(60, 160), (1988, 160)], L, 4)

    def touch(self):
        """The flat panel on the desk: what is pressed most."""
        self.at("touch")
        for i, (a, b) in enumerate((("OPEN", "GATE"), ("LINK", "STATION"), ("CLOSE", "GATE"), ("COOL", "CORE"))):
            x = 24 + 250 * i; lit = i == 0; self.box(x, 28, x + 226, 228, W if lit else M, L if lit else None, 5); self.text(x + 113, 128, a, 70, W if lit else M, "ms", "Bold Condensed"); self.text(x + 113, 184, b, 44, M, "ms")

    def picture(self):
        """All of them, with the glow light has on glass."""
        for name in PLACES: getattr(self, name)()
        return ImageChops.lighter(self.im, self.im.filter(ImageFilter.GaussianBlur(7)).point(lambda v: v * .35))


if __name__ == "__main__":
    Sheet().picture().save(os.path.join(sys.argv[1], "screens.png"))
    with open(os.path.join(sys.argv[1], "screens.json"), "w", encoding="utf-8") as f: json.dump({"size": SIZE, "places": PLACES}, f)
    print("MADE screens")
