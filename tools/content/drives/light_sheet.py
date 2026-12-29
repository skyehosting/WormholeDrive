"""The picture behind everything on a drive that glows in the colour of its state, grey, on one sheet:

    round panel (status, range, charge)   |  small display
                                          |  the lens as it looks from straight ahead
                                          |  light rings: lit all over
    figures 0 to 9 and KM

Without the plugin's shader (light_places.py) the sheet itself is seen."""
import json
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from light_places import BALL, BALL_SIDES, BAR, EDGE, FIGURE, FIGURES, GAP, KM, LEDS, LENS, PANEL, RING, SIZE, SMALL, WAVE


def from_labels(sheet_light, parts, name):
    """Cuts a display out of the sheet of labels."""
    with open(os.path.join(parts, "sheet.json"), encoding="utf-8") as f:
        x, y, w, h = json.load(f)["places"][name]
    return Image.fromarray((sheet_light[y:y + h, x:x + w, 0] * 255).astype(np.uint8))


class LightSheet:
    def __init__(self, sheet_light, parts):
        self._image = Image.new("L", (SIZE, SIZE), 0); self._pen = ImageDraw.Draw(self._image)
        self._panel(); self._put(from_labels(sheet_light, parts, "status"), SMALL); self._put(self._lens(), LENS); self._figures()
        for left, top, side in (RING, WAVE):
            self._pen.rectangle((left, top, left + side, top + side), fill=255)
        for i, side in enumerate(BALL_SIDES):
            self._put(self._ball(*side), (BALL[0] + BALL[2] * (i % 2), BALL[1] + BALL[2] * (i // 2), BALL[2]))
        self._put(self._bar(), BAR); self.picture = np.asarray(self._image, float) / 255

    def _put(self, image, box):
        left, top, side = box; self._image.paste(image.resize((side, side), Image.LANCZOS), (left, top))

    @staticmethod
    def _font(size, style="Bold SemiCondensed"):
        font = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size); font.set_variation_by_name(style); return font

    def _panel(self):
        """The dial, twice as fine and made smaller; the range is left out, the shader writes it (at .165 under the middle)."""
        big = 2 * PANEL[2]; im = Image.new("L", (big, big), 0); d = ImageDraw.Draw(im); k = big / 640; m = big / 2
        def arc(cy, r, a, b, wide, light): d.arc((m - r * k, cy - r * k, m + r * k, cy + r * k), a, b, fill=light, width=int(wide * k))
        for i in range(60):
            if 26 <= i <= 34:
                continue        # open below
            t = math.radians(i * 6 - 90); long = i % 5 == 0
            d.line([(m + r * k * math.cos(t), m + r * k * math.sin(t)) for r in (266 if long else 280, 304)], fill=235 if long else 130, width=int((9 if long else 5) * k))
        arc(m, 242, 118, 62, 5, 110)
        for r, g in ((132, 58), (94, 76), (56, 94)):     # our sign
            for side in (0, 180):
                arc(232 * k, r, side - g, side + g, 14, 225)
        d.ellipse((m - 17 * k, 215 * k, m + 17 * k, 249 * k), fill=225); d.text((m, 486 * k), "JUMP RANGE", font=self._font(int(30 * k), "SemiBold SemiCondensed"), fill=170, anchor="mm")
        for i in range(9):
            d.rectangle((m + (-99 + i * 22) * k, 520 * k, m + (-83 + i * 22) * k, 546 * k), fill=225)
        self._put(im, PANEL)

    def _figures(self):
        font = self._font(int(88 * PANEL[2] / 640)); (x, y), (w, h) = FIGURES, FIGURE
        for i in range(10):
            self._pen.text((x + w * (i + .5), y + h / 2), str(i), font=font, fill=255, anchor="mm")
        self._pen.text((KM[0] + KM[2] / 2, KM[1] + h / 2), "KM", font=font, fill=255, anchor="mm")

    @staticmethod
    def _ball(out, right, up, size=64):
        """One side of the ball with a wormhole in it, as it is without the shader: a black middle to the front and to the back, streams of light round it, a few threads over the rest."""
        y, x = np.mgrid[1:-1:size * 1j, -1:1:size * 1j]; p = np.multiply.outer(np.ones_like(x), np.array(out, float)) + np.multiply.outer(x, np.array(right, float)) + np.multiply.outer(y, np.array(up, float)); p /= np.linalg.norm(p, axis=2, keepdims=True)
        far = np.degrees(np.arccos(np.clip(np.abs(p[..., 2]), 0, 1))); round_ = np.arctan2(p[..., 1], p[..., 0]); streams = .72 + .28 * np.sin(far * .75 + round_ * 2) * np.sin(far * 1.9 - round_ * 3)
        light = np.exp(-(far - 27) ** 2 / 45) + .55 * np.exp(-np.clip(far - 27, 0, 90) / 14) * (far > 27); threads = np.exp(-30 * np.abs(np.sin(p @ (3.1, 5.3, 2.2) + 1.7 * np.sin(p @ (4.4, -2.6, 3.9)))))
        return Image.fromarray((np.clip(light * streams + .16 * threads * (far > 40) + .03 * (far > 24), 0, 1) * 255).astype(np.uint8))

    @staticmethod
    def _bar(size=128):
        across = np.abs(np.linspace(-1, 1, size)); return Image.fromarray(np.repeat((np.clip(.16 + .84 * np.clip(1 - across ** 2.2, 0, 1) ** 1.2, 0, 1) * 255).astype(np.uint8)[None], size, 0))

    @staticmethod
    def _lens(size=512):
        """Rings of lights, each deeper and darker, as one sees them from straight ahead."""
        y, x = np.mgrid[0:size, 0:size]; x, y = (x + .5) / size * 2 - 1, (y + .5) / size * 2 - 1; far, turn = np.hypot(x, y), np.arctan2(y, x) / (2 * math.pi) + 1; light = np.zeros((size, size))
        for i in range(16):
            deep = i * GAP / 4; grown = 1 + .30 * GAP * i; r = far * grown; keep = max(0, 1 - deep / 4) * math.exp(-3.4 * deep / 4)
            across = ((turn * LEDS) % 1 - .5) * 2 * math.pi * EDGE / LEDS; g = across ** 2 + (r - EDGE) ** 2
            light += .0010 / (g + .00024) * np.clip(1 - 1150 * g, 0, 1) * keep
        return Image.fromarray((np.clip(light / 3, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1))
