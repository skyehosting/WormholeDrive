"""What the surfaces of our drives are: the game's own by their ids (STOCK), and our paints. The numbers are the designs' own (their
showroom pictures). A paint's worn twin for edges that are rubbed is called the same with "Edge" behind; the twin that takes the colour
a player gives the block has "Ship" behind (paint_layer.py)."""
from dataclasses import dataclass
import numpy as np
from ship_colour import ShipColour

STOCK = {
    "MetalDull": "0e9e7d42-9533-47ed-b814-cf4be55b6aa8", "BrushedMetal": "0c3be477-8bff-4e2c-8a0e-d7d842905ae9", "Chrome": "3312f76c-b118-4616-bd95-adfb9b59a996",
    "Copper": "87b4f3bd-8eb2-4a46-bf00-4662bed27260", "Rubber": "ea603341-6e46-42f7-afae-ce60b8848ec5", "ConveyorsAtlas": "3020a2ff-e3b5-4990-8f96-6da1338c3de2", "PaintedMetalYellow": "d74fe97a-dbf1-4b0f-8e1b-90f6fa3b1b27", "ClearGlass": "30072ea8-c740-4a4c-8c5c-1276d102d939",
    "EmissiveGreen": "78f2cbaa-112e-4068-99e7-c146d4da58f2", "EmissiveWhite": "8ffced10-c911-4a5a-921f-075ee31ca2cc", "PaintedMetalColorable": "be89c5c3-25ce-42e9-93f9-72ba32c3d8a7",
    "BraidedSteel": "98b87954-45fb-4e50-8073-73bb126eb159", "CarbonFiber": "051014be-4744-4a6c-8f95-bfd9d651c9e7", "FracturedMaterial01": "0f2772fd-72d6-4ee9-9211-38d1781ba8b9"}


LOOKS = {"paint": .40, "ceramic": .36, "machine": .42}     # pictures <name>_tone and <name>_rough (textures.py, proto_pictures.py), and how rough the middle of the second is
TONE = .90                                                 # the middle of the first, of a paint and of ceramic
SHIP = "Ship"


@dataclass(frozen=True)
class Paint:
    """colour as light is reckoned with (not as a screen shows it); coat: how much clear lacquer lies on it, how smooth that is."""
    colour: tuple
    rough: float
    metal: float = 0.0
    grain: str = "paint_normal"
    depth: float = 0.30              # of the grain
    coat: tuple = (0.0, 0.3)
    uneven: str = "paint"            # tone and shine vary a little over it, as on what is sprayed, ground or milled (LOOKS); none: they don't
    size: int = 512                  # of its pictures
    worn: tuple = None               # an edge: how light the bare metal is that shows, how far it is rubbed

    def shine(self):
        """The game's surfaces have no lacquer: it is reckoned into the roughness."""
        return self.rough - self.coat[0] * 0.5 * (self.rough - self.coat[1])

    def usual(self):
        """Its colour where it is neither lighter nor darker than on the whole."""
        return np.array(self.colour) * (TONE if self.uneven else 1)

    def ship_colour(self):
        """The colour a drive is given by itself, when this is the paint that takes one: it then looks as designed."""
        return ShipColour.that_looks(self.usual())

    def afar(self):
        """How light it looks in the picture for far away (far_picture.py), which is painted: metal mostly mirrors the dark around it."""
        return tuple(c * (1 - .7 * self.metal) for c in self.colour)


ORANGE, IRON, GUN, OLIVE = ((.70, .165, .012), .40), ((.026, .026, .027), .48), ((.052, .052, .051), .38, .6), ((.085, .092, .066), .52)      # colour, roughness, metal
PAINTS = {
    "VesperGrey": Paint((.245, .238, .220), .45, coat=(.25, .22)), "VesperPearl": Paint((.82, .815, .79), .30, coat=(.7, .08)),
    "VesperBlack": Paint((.017, .018, .020), .36, coat=(.8, .10)), "VesperOrange": Paint(*ORANGE, coat=(.5, .14)), "VesperOrangeEdge": Paint(*ORANGE, coat=(.5, .14), worn=(.42, 1.0)),
    "VesperIron": Paint(*IRON, grain="cast_grain", depth=.55), "VesperIronEdge": Paint(*IRON, worn=(.30, 1.0)), "VesperGunmetal": Paint(*GUN, grain="cast_grain", depth=.55), "VesperGunmetalEdge": Paint(*GUN, worn=(.34, .85)),
    "VesperOlive": Paint(*OLIVE), "VesperOliveEdge": Paint(*OLIVE, worn=(.26, .90)),
    "VesperFrame": Paint((.088, .088, .0867), .37, .65, grain="cast_grain", depth=.5), "VesperFrameEdge": Paint((.150, .150, .1478), .29, .80, worn=(.36, .60)),
    "VesperGreyRub": Paint((.43, .42, .395), .40, metal=.25, uneven=""),
    "VesperPlastic": Paint((.78, .775, .75), .46, grain="plastic_grain", depth=.35, uneven=""),
    "VesperPlasticDark": Paint((.024, .025, .028), .38, grain="plastic_grain", depth=.35, uneven=""),
    # the station machines: brown glazed porcelain, and red primer nobody ever painted over
    "VesperCeramic": Paint((.115, .030, .018), .22, coat=(1.0, .05), uneven=""), "VesperPrimer": Paint((.20, .050, .028), .72, grain="cast_grain", depth=.40),
    # Prototech: white ceramic plates over a black machine, which players can paint, with a fine bright line along every edge
    "VesperProtoPlate": Paint((.745, .768, .798), .38, .28, "ceramic_normal", .30, (.10, .12), "ceramic"),
    "VesperProtoRim": Paint((.55, .58, .62), .28, .85, depth=0, uneven="", size=4),
    "VesperProtoFrame": Paint((.085, .090, .100), .30, .60, "ceramic_normal", .5, uneven="ceramic"), "VesperProtoMachine": Paint((.085, .090, .101), .38, .60, "machine_normal", .9, uneven="machine", size=1024)}
INKS = {"VesperProtoMarks": (.55, .60, .66)}     # the signs on it, on dark plaques of their own
