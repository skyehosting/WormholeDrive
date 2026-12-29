"""Where what lies on the sheet of lights (light_sheet.py), in pixels. The shader has the same numbers (Shaders/Wormhole/DriveLight.hlsl):
it draws the lens into the depth, the range that is set and the charge."""
import numpy as np

SIZE = 1024                                                                       # pixels, both ways
PANEL, SMALL, LENS, RING = (0, 0, 768), (768, 0, 256), (768, 256, 256), (768, 512, 256)   # left, top, side
FIGURES, FIGURE, KM = (0, 768), (64, 112), (0, 880, 144)                          # the first one's corner, the size of each; under them KM: corner, width
WAVE = (768, 768, 256)                                                            # lit too: lamps that light up one after another, by their place from left to right
BAR = (256, 888, 128)                                                             # how bright a bar of light is across its width, from left to right
BALL = (640, 768, 64)                                                             # a ball with a small wormhole in it: the six sides of a cube blown up, two next to one another, three high
BALL_SIDES = (((1, 0, 0), (0, 0, -1), (0, 1, 0)), ((-1, 0, 0), (0, 0, 1), (0, 1, 0)), ((0, 1, 0), (1, 0, 0), (0, 0, -1)),
              ((0, -1, 0), (1, 0, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0), (0, 1, 0)), ((0, 0, -1), (-1, 0, 0), (0, 1, 0)))   # of each: which way it looks, and its picture's right and up
LEDS, GAP, EDGE = 40, .26, .93                                                    # of the lens: lights in a ring, way from one ring to the next and place of the ring, in its radii


def place(box, x, y):
    """A spot on the sheet as a model's corners name it; x, y from -1 to 1 over the box, y upwards."""
    left, top, side = box
    return ((left + side * (.5 + .5 * x)) / SIZE, 1 - (top + side * (.5 - .5 * y)) / SIZE)


def on_ball_sheet(side, x, y):
    """A spot on one side of the ball; x, y from -1 to 1."""
    left, top, wide = BALL; return place((left + wide * (side % 2), top + wide * (side // 2), wide), x, y)


def ball_frames(uv):
    """How the picture lies at each corner of a face of the ball, by their spots on the sheet, as the ball stands in a block (its front the other way): the
    way to its right, the way down it and out of the ball; None for any other face. Taken from the ball itself and not from its few flat faces, for by them
    the shader knows how the block stands: Keen's builder takes them from one flat face at each corner, and that is up to 28 degrees off."""
    left, top, wide = BALL; at = np.array([(u * SIZE - left, (1 - v) * SIZE - top) for u, v in uv]) / wide; x, y = at.mean(0)
    if not (0 < x < 2 and 0 < y < 3): return None
    out, a, b = np.array(BALL_SIDES[int(x) + 2 * int(y)], float); frames = []
    for x_, y_ in (at - (int(x), int(y))) * 2 - 1:
        q = out + x_ * a - y_ * b; q /= np.linalg.norm(q); right = a - q * (a @ q); right /= np.linalg.norm(right)
        frames.append(np.stack((right, np.cross(right, q), q)) * (-1, 1, -1))
    return frames
