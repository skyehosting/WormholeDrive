"""One of our drives as the game wants it: its design (performance.py and the like) sorted into what stands still, what moves,
where it glows, where a player reaches its terminal, how it breaks and where conveyors join it. No Blender in here."""
import math
from dataclasses import dataclass
import numpy as np
from far_picture import FarPicture
from armour_kit import CORE
from builder_levels import levels
from kit import HOLO, RING, STATUS, VORTEX, Cast
from model_groups import LIES
from paint_layer import materials
from paints import SHIP
from light_places import BAR, LENS, SMALL, PANEL, WAVE, RING as RING_PLACE, place
from kit import _S as SHEET


BARS = "VesperProtoLight"                # bars and arcs of light, brightest along their middle
LIGHT, GLOWS = "VesperLight", {VORTEX, RING, STATUS, CORE, BARS}  # everything that glows in the colour of the state is one material (surfaces.py)


@dataclass(frozen=True)
class Port:
    """A conveyor port of the game: name of its dummy, small or large, the side it looks to, the middle of it on that side."""
    name: str
    size: str
    side: str
    at: tuple


@dataclass(frozen=True)
class Lens:
    """The mirror of a drive: radius of its glass, how far to the back the front of its rim is, how far to the side and how high its middle."""
    radius: float
    z: float
    x: float = 0
    y: float = 0


@dataclass(frozen=True)
class Core:
    """The ball of a station machine: its middle, its radius, and where lightning jumps on the machine, from where to where. The plugin lights it (Rules/DriveCore.cs)."""
    at: tuple
    radius: float
    arcs: tuple


class DriveModel:
    def __init__(self, name, size, still, moving, layer, lens, pieces, ports, mounts, cost=None, walls=None, core=None, standby=False):
        """still: level -> solids. moving: its MovingParts. mounts: the sides other blocks can hang on to. layer: what of it takes
        the colour a player gives it (PaintLayer). cost: its recipe's name (recipes.json), if it is not its own. lens: None, where there is no mirror.
        walls: up to what height its sides carry other blocks; None: all the way. core: its Core, if it has one. standby: it is in the game, but in no tile of the build menu and not unlocked."""
        self.cost, self.layer, self.walls, self.core, self.standby = cost or name, layer, walls, core, standby; self.name, self.size, self.moving, self.lens, self.pieces, self.ports, self.mounts = name, size, moving, lens, pieces, ports, mounts
        self._still, self._looks = still, {p.name: p.solids for whole in moving for p in whole.with_riders() if p.model == p.name}

    LEVELS = 5

    def solids(self, level):
        """What stands still, at levels 0 to 3; the last is a box with a picture of the drive on every side."""
        if level == self.LEVELS - 1:
            return self.far().box()
        return self._sections([self._lit(s) for s in self.layer.worn(self._still(level)) if s.material != HOLO])

    def models(self):
        """The moving parts that have a model of their own."""
        return list(self._looks)

    def part_levels(self, model):
        """How many levels of detail a moving part has."""
        return levels(self.part(model, 0))

    def whole_levels(self):
        """And the drive itself, without its moving parts: a small one does without the box."""
        return min(self.LEVELS, levels(self.solids(0)))

    def part(self, model, level): return [self._lit(s) for s in self.layer.worn(self._looks[model](level))]

    def takes_paint(self, model): return any(m.endswith(SHIP) for s in self.part(model, 0) for m in materials(s))

    def resting(self, level):
        """The moving parts where they stand while the drive is off or broken."""
        return [self._breaks_off(s.moved(at.way, at.at), whole, at) for whole in self.moving for at in whole.places
                for p in whole.with_riders() for s in self.part(p.model, min(level, self.part_levels(p.model) - 1))] if level < 3 else []

    def _breaks_off(self, solid, part, at):
        """With the piece that is made of such parts, or with the piece of the outside it lies on."""
        own = part.breaks_with in self.pieces.moved
        solid = solid.of_piece(self.pieces.moved[part.breaks_with] if own else self.pieces.outside_of(at.at)); solid.kind = "" if own else LIES; return solid

    def port_place(self, port):
        """The middle of a port on its side, seen from the drive's middle."""
        way = "xyz".index(port.side[1]); at = list(port.at); at.insert(way, (1 if port.side[0] == "+" else -1) * self.size[way] / 2); return at

    def far(self): return FarPicture(self.name, self.size, lambda: self.layer.worn(self._still(2)) + self.resting(1))

    def terminals(self):
        """Where a player can use each display: a box from a little behind it to just outside the block."""
        out = {}
        for s in self.solids(0):
            if s.section:
                low, high = (np.array(v) for v in out.get(s.section, (s.verts.min(0), s.verts.max(0)))); out[s.section] = (np.minimum(low, s.verts.min(0)), np.maximum(high, s.verts.max(0)))
        places = {}
        for name, (low, high) in out.items():
            size, at = high - low, (low + high) / 2; flat = int(np.argmin(size)); size[flat] = .2; at[flat] = math.copysign(self.size[flat] / 2 + .055 - .1, at[flat])
            places[name] = {"at": [round(float(v), 4) for v in at], "size": [round(float(v), 3) for v in size]}
        return places

    # ------------------------------------------------ what glows
    def _lit(self, s):
        """Lens, light rings and displays get their place on the light sheet."""
        mats = getattr(s, "mats", None) or [s.material] * len(s.faces)
        if not GLOWS & set(mats):
            return s
        uv = [None] * len(s.faces) if not s.uv else list(s.uv); new = list(mats)
        reach = self._reach(s, mats) if VORTEX in mats else 1
        for i, (f, m) in enumerate(zip(s.faces, mats)):
            if m == VORTEX:
                uv[i] = tuple(place(LENS, *self._from_front(s.verts[c], reach)) for c in f)
            elif m in (RING, CORE):
                uv[i] = self._ring(s, f, m)
            elif m == BARS:
                uv[i] = tuple(place(BAR, 2 * at[0] - 1, 0) for at in uv[i] or [(.5, 0)] * len(f))
            elif m == STATUS:
                uv[i] = tuple(self._display(*at) for at in uv[i])
            new[i] = LIGHT if m in GLOWS else m
        out = Cast(s.verts, s.faces, new, s.kind, uv, s.section, s.piece); out.display = s.material == STATUS; return out

    def _from_front(self, corner, radius):
        """Upright for whoever stands before the drive and looks at it: their right is its -x."""
        return (self.lens.x - corner[0]) / radius, (corner[1] - self.lens.y) / radius

    def _reach(self, s, mats):
        """How wide the mirror is by its own picture, whichever way that was laid on it: from the middle to where it ends."""
        return max(math.hypot(s.verts[c][0] - self.lens.x, s.verts[c][1] - self.lens.y) / max(math.hypot(*at), 1e-9) for f, m, uv in zip(s.faces, mats, s.uv or []) if m == VORTEX for c, at in zip(f, uv) if math.hypot(*at) > .5)

    def _ring(self, s, face, glows):
        """The ring round the lens is a gauge, each corner at its own angle; any other is a lamp that takes its turn along the drive."""
        lens = self.lens; x, y, z = s.middle()
        if abs(z - lens.z) < lens.radius * .5 and math.hypot(x - lens.x, y - lens.y) < .01:
            return tuple(place(RING_PLACE, *self._from_front(s.verts[i], lens.radius / .9)) for i in face)
        along = lambda at: place(WAVE, 1.6 * at / self.size[2], 0)          # -.5 at the lens, .5 at the back
        return tuple(along(s.verts[i][2] if glows == CORE else z) for i in face)      # (a lamp is lit as a whole, a shaft of light has the wave run through it)

    @staticmethod
    def _display(u, v):
        x, y, w, h = SHEET["places"]["status"]; Z = SHEET["size"]; at = ((u * Z - x) / w, ((1 - v) * Z - y) / h)
        if all(-.01 <= c <= 1.01 for c in at):
            return place(SMALL, at[0] * 2 - 1, 1 - at[1] * 2)
        x, y, w, h = SHEET["places"]["panel"]; at = ((u * Z - x) / w, ((1 - v) * Z - y) / h)
        return place(PANEL, at[0] * 2 - 1, 1 - at[1] * 2)

    def _sections(self, solids):
        """Each display is a terminal: numbered from the front, the left one first."""
        displays = []          # each a list of its parts, which lie next to one another
        for s in sorted((s for s in solids if getattr(s, "display", False)), key=lambda s: (round(s.middle()[2], 2), s.middle()[0])):
            near = next((d for d in displays if min(np.linalg.norm(p.middle() - s.middle()) for p in d) < .22), None)
            near.append(s) if near else displays.append([s])
        for i, parts in enumerate(displays):
            for s in parts:
                s.section = "Terminal_%02d" % (i + 1)
        return solids
