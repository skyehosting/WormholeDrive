using WormholeDrive.Rules;

namespace WormholeDrive.Wiki;

/// <summary>What the wiki says of one of the ship drives besides what its rules do.</summary>
/// <param name="Metres">Wide, high and long.</param>
/// <param name="Usual">How wide a ship is that it is made for, in metres.</param>
internal sealed record ShipDrive(DriveSize Size, string Maker, string Metres, string Ports, string For, double Usual)
{
    private const string Unknown = "nobody knows";

    public static readonly ShipDrive[] Classes =
    [
        new(DriveSize.Performance, "Vesper Driveworks", "1.5 x 1.5 x 2.5", "one small, at the back", "fighters and scouts", 25),
        new(DriveSize.Industrial, "Karrow Heavy Works", "5 x 2.5 x 5", "one large, at the back", "haulers and miners", 60),
        new(DriveSize.Military, "Halberd Ordnance", "5 x 7.5 x 7.5", "two large, at the back and on the right", "warships", 75),
    ];

    public static readonly ShipDrive[] Prototechs =
    [
        new(DriveSize.PrototechPerformance, Unknown, "1.5 x 1 x 2.5", "one small, at the back", "fighters and scouts", 25),
        new(DriveSize.PrototechIndustrial, Unknown, "2.5 x 2.5 x 5", "one large, at the back", "haulers and miners", 60),
        new(DriveSize.PrototechMilitary, Unknown, "5 x 5 x 10", "one large, at the back", "warships", 75),
    ];

    public static ShipDrive[] All => [.. Classes, .. Prototechs];

    public string Name => DriveClass.Name(Size);
}
