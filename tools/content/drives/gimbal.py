"""How the ball of the cage and its three rings hang in one another when nothing turns: where Rules/Gimbal.cs begins. In the game's axes."""
import numpy as np
from solids import turn

SPINDLE = (.30, .84, -.45)           # the line the ball turns round, and the light in it
LEANS = (-58, -38, -52)              # degrees, of the outer, the middle and the inner ring round their own axles


def rings():
    """The outer one turns on the frame, each other one on the one before, its axles square to that one's."""
    outer = turn("x", LEANS[0]); middle = outer @ turn("z", -90) @ turn("x", LEANS[1]); return outer, middle, middle @ turn("z", -90) @ turn("x", LEANS[2])


def ball():
    """Its y is the spindle."""
    y = np.array(SPINDLE) / np.linalg.norm(SPINDLE); x = np.cross((0, 1, 0), y); x /= np.linalg.norm(x); return np.stack((x, y, np.cross(x, y)), 1)
