"""The station machines: one function, looks of their own (cage.py, vessel.py, wall.py), each with what the game has to know about it."""
import functools
import numpy as np
import gimbal
from cage import Cage
from drive_model import Core, DriveModel, Lens, Port
from kit import GREY
from moving_part import MovingPart, Place, Stand, turning
from paint_layer import PaintLayer
from piece_layout import PieceLayout, Round
from solids import turn
from vessel import Vessel
from wall import PORT_Z, Wall

ABOUT = turn("y", 180)                                # from the way a machine is drawn, its front to +z, to the game's


def in_game(machine, spot): return tuple(float(v) for v in ABOUT @ (np.asarray(spot, float) - (0, machine.SIZE[1] / 2, 0)))


def heart(machine): return in_game(machine, machine.HEART)


def core(machine): return Core(heart(machine), machine.BALL, tuple((in_game(machine, a), in_game(machine, b)) for a, b in machine.arcs()))


def standing(at, way): return Stand(at, tuple(way[:, 0]), tuple(way[:, 2]))


def cage_drive():
    """The plugin turns its three rings and the ball in them, and draws the two caps of the ball apart (Rules/Gimbal.cs)."""
    at = heart(Cage); ball = gimbal.ball(); look = lambda make: lambda level: make(Cage(level)); piece = dict(piece="Gimbal"); r = 1.42
    rings = [MovingPart("Ring" + name, look(functools.partial(Cage.ring, number=i)), places=(standing(at, way),), turns=name, **piece) for i, (name, way) in enumerate(zip(("Outer", "Middle", "Inner"), gimbal.rings()))]
    moving = (*rings, MovingPart("Cap", look(Cage.cap), places=(standing(at, ball), standing(at, ball @ turn("x", 180))), turns="Cap", **piece), MovingPart("Ribs", look(Cage.ribs), places=(standing(at, ball),), turns="Ball", **piece))
    ports = [Port(f"Conveyor{name}0{i + 1}", "small", side, (-2.0, z)) for name, side in (("Right", "+x"), ("Left", "-x")) for i, z in enumerate((-.75, .75))]
    return DriveModel("StationCage", Cage.SIZE, lambda level: Cage(level).solids(), moving, layer=PaintLayer(GREY), lens=None, ports=[Port("ConveyorBack01", "large", "+z", (0, 0)), *ports], mounts=("Right", "Left", "Up", "Down", "Backward"), cost="StationMachine", core=core(Cage),
                      pieces=PieceLayout(Cage.SIZE, planes=((0.0,), (0.0,), (0.0,)), rounds=(Round(.95, at[2] - .95, at[2] + .95, at[:2]),), moving={"Gimbal": tuple((v - r, v + r) for v in at)}, critical=("Fracture_09",)))


def vessel_drive():
    """The plugin lifts the plates of its armour off the ball while it works, and lets them breathe while it is ready."""
    at = np.array(heart(Vessel))
    def lies(lon, lat, about=1):
        """Where a plate lies on the ball. about -1: turned half round, as those below its middle are."""
        out, along = Vessel.facing_out(lon, lat); return Stand(tuple(at + ABOUT @ out * Vessel.ARMOUR), tuple(ABOUT @ out), tuple(ABOUT @ along * about))

    beside = lambda way, i: way * {1: -1, 7: 1}.get(i, 0)   # at which side of a plate the window is, if it is next to it
    lat = Vessel.LAT; between = [(way, i) for *_, places in Vessel.PLATES for way, i in places if i % 2 == 0]
    plates = [MovingPart(name, lambda level, look=look, held=places[0][1] % 2, beside=beside(*places[0]): Vessel(level).plate(*look, **{"clamped": bool(held), "beside": beside}), places=tuple(lies(45 * i, lat * way, way) for way, i in places), way=(0, lift, 0, 0)) for name, look, lift, places in Vessel.PLATES]
    moving = (*plates, MovingPart("Slide", lambda level: Vessel(level).slide(), places=tuple(lies(45 * i, lat * way, way) for way, i in between), way=(0, .22, 0, 0)), MovingPart("Front", lambda level: Vessel(level).front(), places=(lies(0, 0),), way=(0, .20, 0, 0)), MovingPart("Pole", lambda level: Vessel(level).cap(), places=(lies(0, 90), lies(0, -90)), way=(0, .18, 0, 0)))
    return DriveModel("StationVessel", Vessel.SIZE, lambda level: Vessel(level).solids(), moving, layer=PaintLayer(GREY), lens=None, ports=[Port(f"Conveyor{name}01", "large", side, spot) for name, side, spot in (("Back", "+z", (0, -2.75)), ("Right", "+x", (-2.75, 0)), ("Left", "-x", (-2.75, 0)))],
                      mounts=("Right", "Left", "Down", "Backward"), walls=-2.0, cost="StationMachine", core=core(Vessel),
                      pieces=PieceLayout(Vessel.SIZE, planes=((0.0,), (-2.2, 2.0), (0.0,)), rounds=(Round(1.42, at[2] - 1.5, at[2] + 1.5, tuple(at[:2])),), critical=("Fracture_13",), neck=((-1.3, 1.3), (2.0, 3.75), (-1.3, 2.35))))


def wall_drive():
    """On standby: its displays stand still, and the map of who is under way that is to float in its mirror isn't there yet. To give it to players: standby=False here,
    its name in OWN and in the tile's text (make_content.py), and InMenu in tools/contentcheck/OurDrives.cs."""
    high = Wall.MID - Wall.SIZE[1] / 2; at = lambda spot: Place(*in_game(Wall, spot))
    moving = (MovingPart("Drum", lambda level: Wall(level).drum(), turning((1, 0, 0), 45), (at(Wall.DRUM),)), MovingPart("Wheel", lambda level: Wall(level).wheel(), turning((0, 0, 1), 180), tuple(at(w) for w in Wall.WHEELS)))
    ports = [Port("ConveyorBack01", "large", "+z", (0, -1.25)), *(Port(f"Conveyor{name}01", "large", side, (-1.25, PORT_Z)) for name, side in (("Right", "+x"), ("Left", "-x")))]
    return DriveModel("StationWall", Wall.SIZE, lambda level: Wall(level).solids(), moving, layer=PaintLayer(GREY), lens=Lens(Wall.EYE, -Wall.RIM, y=high), ports=ports, mounts=("Right", "Left", "Up", "Down", "Backward"), cost="StationMachine", standby=True,
                      pieces=PieceLayout(Wall.SIZE, planes=((-3.3, -1.62, 1.62, 3.3), (-.55,), ()), rounds=(Round(1.60, -.60, .10, (0, high)),), critical=("Fracture_11",)))
