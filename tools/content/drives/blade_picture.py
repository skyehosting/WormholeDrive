"""The picture of the Military's blast blades: brushed steel, blue and straw where the heat reaches, arcs rubbed by the neighbours. Four tones, two by two. python blade_picture.py <folder for the pictures>"""
import os
import sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../needle"))
import numpy as np
from PIL import Image
import military_moving as W

S = 640
def picture(tone, dice):
    x0, y0, wide = W.PICTURE; v, u = np.mgrid[0:S, 0:S]; x, y = x0 + (u + .5) / S * wide, y0 + wide - (v + .5) / S * wide; r = np.hypot(x, y); q = np.hypot(x - W.BLADE_PIN, y); turn_ = np.arctan2(y, x)
    lines = dice.normal(0, 1, 4096); soft = np.convolve(lines, np.ones(5) / 5, "same") * 2.2; fine = lambda d, f: np.interp(d * f, np.arange(4096), lines); broad = lambda d, f: np.interp(d * f, np.arange(4096), soft)
    hum = dice.normal(0, 1, (12, 12)); gx, gy = (np.clip(q_ / S, 0, .999) * 10 for q_ in (u, v)); i, j = gx.astype(int), gy.astype(int); a, b = gx - i, gy - j; a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b); cloud = hum[i, j] * (1 - a) * (1 - b) + hum[i + 1, j] * a * (1 - b) + hum[i, j + 1] * (1 - a) * b + hum[i + 1, j + 1] * a * b
    brush = .55 * fine(r + .004 * np.sin(turn_ * 9), 300) + .45 * broad(r + .01 * np.sin(turn_ * 5 + 1), 120)
    heat = r * (1 + .10 * cloud) ; stops = (0, .10, .20, .32, .46, .64, .90, 9); tint = np.stack([np.interp(heat, stops, c) for c in ((.045, .060, .085, .150, .250, .235, .205, .200), (.045, .062, .100, .110, .190, .210, .203, .200), (.050, .085, .165, .125, .120, .180, .203, .202))], -1)
    light = 1.22 * tone * (1 + .11 * brush + .10 * cloud); rub = np.zeros_like(r)
    for d, w, c, span in zip(dice.uniform(1.7, 3.0, 9), dice.uniform(.0016, .0045, 9), dice.uniform(.3, 3.2, 9), dice.uniform(.2, .6, 9)): angle = np.arctan2(y, x - W.BLADE_PIN); rub += np.exp(-((q - d) / w) ** 2) * np.clip(1 - np.abs(np.angle(np.exp(1j * (angle - np.pi - c * .25)))) / span, 0, 1)
    rub = np.clip(rub, 0, 1)[..., None]; colour = tint * light[..., None]; colour = colour * (1 - rub * .8) + np.array((.46, .45, .43)) * rub * .8
    rough = np.clip(.40 + .055 * brush + .05 * cloud - .10 * rub[..., 0] + .10 * np.clip(1 - r / .25, 0, 1), .18, .75)
    across, along = np.clip((u / S - .02) / .13, 0, 1), S - v; m = u < .17 * S; shine = np.clip(1.08 - 1.15 * across ** 2.2, .0, 1) * (1 + .10 * np.interp(along * 1.7, np.arange(4096), lines) * .6); hot = np.clip(1 - along / S / .22, 0, 1)[..., None]   # the rubbed edge: polished at the rim, back to the brushed face inwards, straw at the tip
    edge = np.array((.70, .69, .66)) * (1 - hot * .5) + np.array((.42, .30, .17)) * hot * .5; plain = tone * 1.22 * (np.array((.205, .203, .200)) * (1 - hot) + np.array((.06, .07, .10)) * hot); blend = np.clip(shine, 0, 1)[..., None]
    colour[m] = (plain * (1 - blend) + edge * blend)[m]; rough[m] = (.42 - .13 * blend[..., 0])[m]; return colour, rough


if __name__ == "__main__":
    dice = np.random.default_rng(2000); colour, rough = np.zeros((2 * S, 2 * S, 3)), np.zeros((2 * S, 2 * S))
    for n, tone in enumerate((1.0, .74, 1.24, .88)):
        c, q = picture(tone, dice); at = np.s_[(1 - n // 2) * S:(2 - n // 2) * S, (n % 2) * S:(n % 2 + 1) * S]; colour[at], rough[at] = c, q
    c = np.clip(colour, 0, 1); c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055); out = sys.argv[1]
    Image.fromarray((c * 255 + .5).astype(np.uint8)).save(os.path.join(out, "blade_colour.png"), optimize=True); Image.fromarray((rough * 255 + .5).astype(np.uint8)).save(os.path.join(out, "blade_rough.png"), optimize=True)
