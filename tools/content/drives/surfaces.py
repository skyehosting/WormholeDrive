"""Our own surfaces as the game reads them: for each a material (.def) and its three textures (colour and metal, normal and
roughness, extensions), written into the content project's source for Keen's builder to pack.

What has no picture of its own is a plain number in the texture's recipe."""
import os
import sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../needle"))
import numpy as np
from PIL import Image
from light_sheet import LightSheet
from paint_layer import SHIP_SHEET
from paints import INKS, LOOKS, PAINTS, SHIP, STOCK
from ship_colour import to_screen

PBR, STICKER = "28b46a4e-18ee-459f-a3b1-f268e7a20801", "e9645a16-2913-4c3a-a4be-b4caba113cd7"  # the game's ways to draw: solid; see-through where the picture is
COLOUR, NORMAL, EXTRA, CUT_EXTRA = "b8c12ad6-a10b-4fdb-bbc0-8f2d655380f0", "91156de7-286c-4574-8b47-7ef12981f5a6", "aa524acf-9017-43ff-a5d8-48fcbc48cade", "b3ed5977-9015-4325-91a2-a5ef984e5cb9"
STATES = {"Off": (0, 0, 0), "Ready": (.05, .36, 1), "Active": (1, .30, .03), "Recharging": (1, .03, .015)}
LIGHT, GLOW = "VesperLight", 40    # all that glows in the colour of the drive's state; how strong (the game's own lamps are 80, its text screens 10)


class SurfaceFolder:
    """The folder of the content project our surfaces go to. ids: name -> id, as definitions and models name them."""

    def __init__(self, files, parts, worn):
        """files: writes assets into one folder; parts: the pictures textures.py drew; worn: the materials our models have: only those paints are written."""
        self.files, self.parts, self.ids = files, parts, dict(STOCK)
        for name, paint in PAINTS.items():
            if name in worn:
                self._paint(name, paint)
            if name + SHIP in worn:
                self._paint(name + SHIP, paint, PAINTS[name.removesuffix("Edge")].ship_colour())
        self._blades()
        self._labels()
        self._signs()
        self._by_hand()
        self._lights()
        if "VesperScreens" in worn: self._screens()

    def _picture(self, name, size=None):
        im = Image.open(os.path.join(self.parts, name + ".png"))
        return np.asarray(im.resize((size, size), Image.LANCZOS) if size and im.size[0] != size else im, float) / 255

    def _save(self, name, values):
        """Gives back what a recipe calls the picture by."""
        path = self.files.path(name + ".png"); Image.fromarray(np.clip(values * 255 + .5, 0, 255).astype(np.uint8)).save(path)
        return self.files.named(name + ".png")

    def _recipe(self, name, preset, sources):
        kind = "VRage:Keen.VRage.ContentPipeline.Textures.Composite.CompositeTexturePresetModel+Source"
        given = [{"$Type": kind + "Texture", "Texture": "{G}" + s} if isinstance(s, str) else {"$Type": kind + "ConstantValue", "ConstantValue": s} for s in sources]
        self.files.write(name + ".comptex", "VRage:Keen.VRage.ContentPipeline.Textures.Composite.CompositeTextureModel",
                         {"PresetReference": "{G}" + preset, "Rotation": "None", "Flip": "None", "PresetModel": {"TextureSourceModels": given}})
        return "{G}" + self.files.id_of(name + ".comptex")

    def _material(self, name, colour, normal, extra, glow=0.0, state=PBR):
        self.ids[name] = self.files.write(name + ".def", "VRage:Keen.VRage.Core.Render.Materials.Templates.PBRMaterialDefinitionObjectBuilder", {
            "Guid": self.files.id_of(name + ".def"), "DefaultState": state, "PinTextures": False, "CustomTexelDensity": None,
            "ColorMetalTexture": colour, "NormalRoughnessTexture": normal, "ExtensionsTexture": extra, "EmissivityMultiplier": glow})

    def _colour(self, name, screen_colour, metal): return self._recipe(name + "_cm", COLOUR, [self._save(name + "_albedo", screen_colour)] * 3 + [metal, 1])
    def _normal(self, name, normal, rough): return self._recipe(name + "_nr", NORMAL, [normal] * 3 + [rough])

    def _plain_extra(self):
        """No glow, no ship's colour: the same for all our solid surfaces."""
        if not hasattr(self, "_extra"):
            self._extra = self._recipe("Plain_add", EXTRA, [self._save("Plain_ao", np.ones((4, 4))), 0, 0, 1])
        return self._extra

    def _taking(self, name, mask):
        """No glow, and a ship's colour as far as mask says (a picture)."""
        return self._recipe(name + "_add", EXTRA, [1, 0, self._save(name + "_colormask", mask), 1])

    def _paint(self, name, p, ship=None):
        """ship: the colour with which it is to look like this, on a drive that takes one."""
        size = p.size; look = p.uneven
        even = np.ones((size, size)); colour = np.array(p.colour) * (self._picture(look + "_tone", size) if look else even)[..., None]
        rough = (self._picture(look + "_rough", size) - LOOKS[look] if look else even * 0) + p.shine()
        if p.worn:
            colour, metal, rubbed, covered = self._rubbed(p, colour, self._picture("edge_wear", size)); extra = self._taking(name, covered) if ship else self._plain_extra()
            self._material(name, self._colour(name, to_screen(ship.ground(colour, covered) if ship else colour), self._save(name + "_metal", metal)), self._normal(name, self._flat(size), self._save(name + "_roughness", rough - rubbed)), extra); return
        n = self._picture(p.grain, size)[..., :3] * 2 - 1; n[..., :2] *= p.depth; n /= np.linalg.norm(n, axis=-1, keepdims=True)
        self._material(name, self._colour(name, to_screen(ship.ground(colour, even) if ship else colour), p.metal),
                       self._normal(name, self._save(name + "_normal", n * .5 + .5), self._save(name + "_roughness", rough)), self._taking(name, even[:4, :4]) if ship else self._plain_extra())

    @staticmethod
    def _rubbed(paint, colour, wear):
        """An edge: lighter paint, a rim of dark primer, bare metal where it is rubbed most. Colour, metal, how much smoother it is, and how far paint covers it."""
        bare, much = paint.worn; keep = (wear * much)[..., None]; lighter = np.minimum(1, colour * 1.12 + .004); primer = np.minimum(keep * 5, 1)
        primed = lighter + (np.array((.030, .029, .028)) - lighter) * primer; shown = np.clip((keep - .28) * 3, 0, 1)
        return primed + (bare * np.array((1, .985, .96)) - primed) * shown, np.maximum(paint.metal, keep[..., 0] * .8), keep[..., 0] * .06, ((1 - primer) * (1 - shown))[..., 0]

    def _labels(self):
        """Labels, screws, stripes and vents, all on one sheet: cut out along their edge. Those on what takes a ship's colour have their own (paint_labels.py)."""
        name = SHIP_SHEET; about = {k: self._save(f"{name}_{k}", self._picture("shipsheet_" + k)) for k in ("rough", "metal", "cover")}
        self._material(name, self._colour(name, self._picture("shipsheet_colour"), about["metal"]), self._normal(name, self._flat(1024), about["rough"]), self._recipe(name + "_add", CUT_EXTRA, [1, 0, 0, about["cover"]]), state=STICKER)
        name = "VesperSheet"; normal = self._save(name + "_normal", self._picture("sheet_normal", 1024)[..., :3])
        self._material(name, self._colour(name, self._picture("sheet_colour")[..., :3], self._save(name + "_metal", self._picture("sheet_metal"))),
                       self._normal(name, normal, self._save(name + "_roughness", self._picture("sheet_rough", 1024))),
                       self._recipe(name + "_add", CUT_EXTRA, [1, 0, 0, self._save(name + "_alphamask", self._picture("sheet_cover"))]), state=STICKER)

    def _signs(self):
        """A Prototech's signs in ink, cut out along their edge (proto_pictures.py)."""
        cover = self._recipe("VesperProtoMarks_add", CUT_EXTRA, [1, 0, 0, self._save("VesperProtoMarks_alphamask", self._picture("proto_marks"))])
        for name, ink in INKS.items():
            self._material(name, self._colour(name, to_screen(np.full((4, 4, 3), ink)), 0), self._normal(name, self._flat(), .45), cover, state=STICKER)

    def _by_hand(self):
        """What was painted on the station machines by hand, cut out where the paint has gone (site_pictures.py)."""
        name = "VesperSiteMarks"; sheet = self._picture("site_marks"); self._material(name, self._colour(name, sheet[..., :3], 0), self._normal(name, self._flat(), .62), self._recipe(name + "_add", CUT_EXTRA, [1, 0, 0, self._save(name + "_alphamask", sheet[..., 3])]), state=STICKER)

    def _screens(self):
        """The control wall's displays (screen_pictures.py): blue, as what is ready."""
        name = "VesperScreens"; sheet = self._picture("screens"); lit = np.array(STATES["Ready"]) * sheet[..., None] + .004; glow = self._recipe(name + "_add", EXTRA, [1, self._save(name + "_emissive", sheet), 0, 1])
        self._material(name, self._colour(name, to_screen(lit), 0), self._normal(name, self._flat(), .12), glow, glow=10)

    def far(self, drive):
        """What a drive wears far away (far_picture.py): one small picture of it, neither shiny nor rough, whose plates take a ship's colour too."""
        far = drive.far(); name = far.material; seen, mask = far.picture({n + twin: (*p.afar(), 1 if twin else 0) for n, p in PAINTS.items() for twin in ("", SHIP)})
        self._material(name, self._colour(name, to_screen(drive.layer.colour.ground(seen, mask)), 0), self._normal(name, self._flat(), .5), self._taking(name, mask))

    def _flat(self, size=4):
        """The surface of what is smooth, as large as the picture it is put together with: Keen's builder wants them alike."""
        flat = np.full((size, size, 3), .5); flat[..., 2] = 1; return self._save(f"Plain_normal{size}", flat)

    def _blades(self):
        """The Military's blast blades: brushed steel in four tones, tinted by the heat (blade_picture.py)."""
        name, size = "VesperBlade", 1024
        self._material(name, self._colour(name, self._picture("blade_colour", size), .85), self._normal(name, self._flat(size), self._save(name + "_roughness", self._picture("blade_rough", size))), self._plain_extra())

    def _lights(self):
        """One material per state of the drive, for lens, light rings and displays together (light_sheet.py). The models wear the dark one.
        The plugin hangs in the one that fits, and as soon as it is compiled its own shader, which reads the same sheet."""
        sheet = LightSheet(self._picture("sheet_light"), self.parts); whole = sheet.picture; small = np.asarray(Image.fromarray((whole * 255).astype(np.uint8)).resize((256, 256), Image.LANCZOS), float) / 255
        glow = self._recipe(LIGHT + "_add", EXTRA, [1, self._save(LIGHT + "_emissive", whole), 0, 1])
        glass = self._normal(LIGHT, self._flat(), .12)
        for state, colour in STATES.items():
            lit = np.array(colour) * small[..., None] + .006
            self._material(LIGHT + state, self._colour(LIGHT + state, to_screen(lit), 0), glass, glow, glow=GLOW if any(colour) else 0)
        self.ids[LIGHT] = self.ids[LIGHT + "Off"]


if __name__ == "__main__":
    # python surfaces.py <parts> <models> <folder>: writes them somewhere else than into the content project, for pictures of the drives
    import json
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
    from asset_folder import AssetFolder
    parts, models, out = sys.argv[1:]
    with open(os.path.join(models, "meshes.json"), encoding="utf-8") as f:
        made = SurfaceFolder(AssetFolder(out, "drives/surfaces"), parts, {m for levels in json.load(f)["meshes"].values() for level in levels for m in level["materials"]})
    with open(os.path.join(out, "ids.json"), "w", encoding="utf-8") as f:
        json.dump(made.ids, f)
