namespace WormholeDrive.Rules;

/// <summary>Which models are the rings, caps and ribs of a station machine's ball. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>
public static class GimbalTable
{
    public static readonly IReadOnlyDictionary<Guid, GimbalPart> Parts = new Dictionary<Guid, GimbalPart>
    {
        [new("7ed8d4c1-2d94-5b4f-a592-490e4a8836dc")] = GimbalPart.Outer,
        [new("e1a62eb4-ac31-5fa0-8511-1f1a6bd4e657")] = GimbalPart.Middle,
        [new("0b9a5c02-a4ab-546d-a3e3-ac6f79a91230")] = GimbalPart.Inner,
        [new("a4aaefd0-1ebc-5b8a-8b4a-b5e93ef5c579")] = GimbalPart.Cap,
        [new("fb84166c-fd01-58cf-91c7-e34b65840026")] = GimbalPart.Ball,
    };
}
