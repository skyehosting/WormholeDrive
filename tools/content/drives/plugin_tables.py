"""What the plugin has to know of our drives' models, written for it while the content is made: how each plate of armour opens (proto_armour.py: Scale.way),
by the number of its model (Rules/PlateTable.cs), and the colour in which each drive looks as designed (paint_layer.py; Rules/ShipColours.cs)."""
import os

MIDDLE = .125                        # a block's middle in cells' measure (drive_block.py)


def write_plates(path, drives):
    """drives: name -> {number of the model: (name, (swing, lift, slide, turn), and with it when it begins to slide if not with the others)}."""
    lines = ["namespace WormholeDrive.Rules;", "", "/// <summary>How each plate of a Prototech drive opens, by its model. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class PlateTable", "{", "    public static readonly IReadOnlyDictionary<Guid, PlateWay> Ways = new Dictionary<Guid, PlateWay>", "    {"]
    for drive, plates in drives.items():
        lines += ["        // " + drive] * bool(plates)
        lines += [f'        [new("{model}")] = new({", ".join(f"{v + 0:g}" for v in way)}), // {name}' for model, (name, way) in plates.items()]
    _write(path, lines)


def write_gimbal(path, drives):
    """drives: name -> {number of the model: what it is of a ball in rings (GimbalPart)}."""
    lines = ["namespace WormholeDrive.Rules;", "", "/// <summary>Which models are the rings, caps and ribs of a station machine's ball. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class GimbalTable", "{", "    public static readonly IReadOnlyDictionary<Guid, GimbalPart> Parts = new Dictionary<Guid, GimbalPart>", "    {"]
    _write(path, lines + [f'        [new("{model}")] = GimbalPart.{part},' for parts in drives.values() for model, part in parts.items()])


def write_cores(path, drives):
    """drives: name -> its Core (drive_model.py), from the drive's middle. On the block everything lies half a cell further."""
    at = lambda spot: "new(" + ", ".join(f"{v + MIDDLE:.3f}f" for v in spot) + ")"
    lines = ["namespace WormholeDrive.Rules;", "", "/// <summary>The balls of the station machines and the ways of the lightning on them. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class CoreTable", "{", "    public static readonly IReadOnlyDictionary<DriveSize, DriveCore> Cores = new Dictionary<DriveSize, DriveCore>", "    {"]
    for drive, core in drives.items():
        lines += [f"        [DriveSize.{drive}] = new({at(core.at)}, {core.radius:g},", "        ["] + [f"            ({at(a)}, {at(b)})," for a, b in core.arcs] + ["        ]),"]
    _write(path, lines)


def write_colours(path, drives):
    """drives: name -> hue, saturation, brightness."""
    lines = ["using Keen.VRage.Library.Mathematics;", "", "namespace WormholeDrive.Rules;", "",
             "/// <summary>The colour each drive comes in, as the game's palette has them: with it, it looks as designed. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class ShipColours", "{", "    public static readonly IReadOnlyDictionary<DriveSize, ColorHSV> Own = new Dictionary<DriveSize, ColorHSV>", "    {"]
    _write(path, lines + [f"        [DriveSize.{drive}] = new({', '.join(f'{v:g}f' for v in colour)}, 1f)," for drive, colour in drives.items()])


def _write(path, lines):
    """Only if it says something else than before."""
    text = "\n".join(lines + ["    };", "}", ""])
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            if f.read() == text:
                return
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
