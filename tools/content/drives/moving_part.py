"""A part of a drive that moves by itself while the drive works, most of them by the game's own hand."""
import math
from dataclasses import dataclass
import numpy as np
from kit import turn


def turning(axis, speed):
    """Round and round, degrees a second; less than nought: the other way (which the game wants to be told by the axis)."""
    return "InfiniteRotationAnimation", {"RotationAxis": {k: v if speed > 0 or not v else -v for k, v in zip("XYZ", axis)}, "AngularSpeed": abs(speed), "AngularSpeedup": 15, "AngularSlowdown": 10, "VariableAngularInterpolatedSpeed": 360}


def sliding(way, speed):
    """There and back along way (x, y, z in metres), metres a second. Each starts somewhere else on its way."""
    far = sum(w * w for w in way) ** .5
    return "InfiniteTranslationAnimation", {"Velocity": {k: w / far * speed for k, w in zip("XYZ", way)}, "Distance": far, "Speedup": speed, "Slowdown": speed}


@dataclass(frozen=True)
class Place:
    """Where a part's zero is, from the drive's middle in metres; turned: degrees round the line from front to back; about: and then half a turn
    round the upright line, as on the other long side."""
    x: float = 0
    y: float = 0
    z: float = 0
    turned: float = 0
    about: bool = False

    @property
    def at(self): return self.x, self.y, self.z

    @property
    def way(self): return turn("y", 180) @ turn("z", self.turned) if self.about else turn("z", self.turned)

    @property
    def quaternion(self):
        s, c = math.sin(math.radians(self.turned / 2)), math.cos(math.radians(self.turned / 2)); return (s, c, 0, 0) if self.about else (0, 0, s, c)

    def other_side(self): return Place(-self.x, self.y, -self.z, self.turned, True)


@dataclass(frozen=True)
class Stand:
    """Where a part's zero is, from the drive's middle, and where its own x (out) and its own z (along) point: for one that lies at any angle."""
    at: tuple
    out: tuple
    along: tuple

    @property
    def way(self): return np.column_stack((self.out, np.cross(self.along, self.out), self.along))

    @property
    def quaternion(self):
        """Largest number first, so that none is reckoned from a nought."""
        m = self.way; squares = 1 + np.array((m[0, 0] - m[1, 1] - m[2, 2], m[1, 1] - m[0, 0] - m[2, 2], m[2, 2] - m[0, 0] - m[1, 1], np.trace(m))); i = int(np.argmax(squares))
        rows = ((None, m[0, 1] + m[1, 0], m[0, 2] + m[2, 0], m[2, 1] - m[1, 2]), (m[0, 1] + m[1, 0], None, m[1, 2] + m[2, 1], m[0, 2] - m[2, 0]), (m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], None, m[1, 0] - m[0, 1]), (m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], None))
        full = math.sqrt(squares[i]); return tuple(float(full / 2 if v is None else v / (2 * full)) for v in rows[i])

    def other_hand(self):
        """The same on the other side, as in a mirror: what stands there is itself the other hand, mirrored along its own y (which points the other way there)."""
        return Stand(*(tuple(float(c) for c in np.multiply(v, (-1, 1, 1))) for v in (self.at, self.out, self.along)))


@dataclass(frozen=True)
class MovingPart:
    """One thing that moves, at each of its places.

    solids: level -> its solids round its own zero, or the name of another part it looks like. movement: turning(...) or
    sliding(...); None: the plugin moves it, with the drive's state (Game/Client/BlastBlades.cs, ArmourPlates.cs). begins: how far from its place
    the game sets it off. rider: a MovingPart that is carried along. piece: which of the PieceLayout's it breaks off with; if there
    is none of that name, it goes with what it lies on. way: how the plugin opens it, for a plate of armour (proto_armour.py: Scale.way).
    turns: what it is of a ball in rings, which the plugin turns (Rules/Gimbal.cs, GimbalPart)."""
    name: str
    solids: object
    movement: tuple = None
    places: tuple = (Place(),)
    begins: tuple = (0, 0, 0)
    rider: object = None
    piece: str = None
    way: tuple = None
    turns: str = None

    @property
    def model(self): return self.solids if isinstance(self.solids, str) else self.name

    @property
    def breaks_with(self): return self.piece or self.name

    def opened(self, place, t):
        """How it stands and where, so far open (0 to 1) from that place: the sums of Rules/PlateWay.cs. Without a way: as the game hangs it."""
        if not self.way: return place.way, place.at
        swing, lift, slide, turned, late = (*self.way, .22)[:5]; step = lambda x: (lambda c: c * c * (3 - 2 * c))(min(1, max(0, x))); go = step((t - late) / (1 - late)); up = step(t / .7) if t > .2 else t * step(.2 / .7) / .2
        out = place.way @ (lift * up, 0, slide * go); round_ = turn("z", turned * go); return round_ @ place.way @ turn("y", swing * t), tuple(round_ @ [a + b for a, b in zip(place.at, out)])

    def with_riders(self): return [self] + (self.rider.with_riders() if self.rider else [])
