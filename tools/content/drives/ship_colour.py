"""The colour a player gives a block, on a surface of ours, as the game reckons it (its HSVDeltaColoring, and ColorizeGray in its shaders' Common/Color.hlsli).

Hue and saturation are the paint's. Its brightness, less SHIFT, is ADDED to the surface's own: on a black surface white paint would be a dark grey. On GROUND, which is
as light as the game's own armour, a drive takes a colour just as the armour beside it does; what is a little lighter or darker there stays so in every colour."""
import numpy as np

SHIFT, GROUND = .55, .494


def to_screen(light):
    light = np.clip(light, 0, 1)
    return np.where(light <= .0031308, light * 12.92, 1.055 * light ** (1 / 2.4) - .055)


def to_light(screen):
    return np.where(screen <= .04045, screen / 12.92, ((screen + .055) / 1.055) ** 2.4)


class ShipColour:
    """hue, saturation, brightness, each 0 to 1, as the game's palette has them."""

    def __init__(self, hue, saturation, brightness):
        self.values = hue, saturation, brightness; sent = lambda v: int(255 * v) / 255     # (the shader gets eight bits of each)
        self._hue, self._full, self._more = sent(hue), max(0, sent(saturation * .5 + .5) * 2 - 1), sent((brightness - SHIFT) * .5 + .5) * 2 - 1

    @classmethod
    def that_looks(cls, light):
        """The colour that looks like this on GROUND, each number in the middle of what is sent as the same."""
        r, g, b = to_screen(np.asarray(light, float)); high, low = max(r, g, b), min(r, g, b); wide = max(high - low, 1e-9)
        hue = ((g - b) / wide % 6 if high == r else (b - r) / wide + 2 if high == g else (r - g) / wide + 4) / 6; middle = lambda v: (round(255 * v) + .5) / 255
        return cls(*(round(v, 4) for v in (middle(hue), middle((high - low) / high * .5 + .5) * 2 - 1, middle((high - GROUND) * .5 + .5) * 2 - 1 + SHIFT)))

    def _seen(self, bright):
        """The paint itself, on a surface as bright as that (as a screen shows it)."""
        p = np.abs((self._hue + np.array((1, 2 / 3, 1 / 3))) % 1 * 6 - 3); return to_light(np.clip(bright + self._more, 0, 1)[..., None] * (1 + (np.clip(p - 1, 0, 1) - 1) * self._full))

    def on(self, light, mask):
        """How a surface looks painted. light: its own colour; mask: how far it takes paint, 0 to 1."""
        mask = np.asarray(mask, float)[..., None]; return light + (self._seen(to_screen(np.max(light, -1))) - light) * mask

    def ground(self, wanted, mask):
        """The colour a surface must have by itself to look as wanted when it is painted with this."""
        mask = np.asarray(mask, float); high = np.max(wanted, -1); low, top = np.zeros_like(high), np.ones_like(high)
        for _ in range(24):
            at = (low + top) / 2; less = (1 - mask) * to_light(at) + mask * to_light(np.clip(at + self._more, 0, 1)) < high; low, top = np.where(less, at, low), np.where(less, top, at)
        own = wanted / np.maximum(high, 1e-9)[..., None]; return to_light((low + top) / 2)[..., None] * (1 + (own - 1) * (1 - mask)[..., None])     # grey where it takes paint
