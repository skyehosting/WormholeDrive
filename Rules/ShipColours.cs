using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>The colour each drive comes in, as the game's palette has them: with it, it looks as designed. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>
public static class ShipColours
{
    public static readonly IReadOnlyDictionary<DriveSize, ColorHSV> Own = new Dictionary<DriveSize, ColorHSV>
    {
        [DriveSize.Performance] = new(0.1235f, 0.0549f, 0.5657f, 1f),
        [DriveSize.Industrial] = new(0.0765f, 0.8784f, 0.8716f, 1f),
        [DriveSize.Military] = new(0.2098f, 0.1569f, 0.3775f, 1f),
        [DriveSize.PrototechPerformance] = new(0.5941f, 0.0314f, 0.9265f, 1f),
        [DriveSize.PrototechIndustrial] = new(0.5941f, 0.0314f, 0.9265f, 1f),
        [DriveSize.PrototechMilitary] = new(0.5941f, 0.0314f, 0.9265f, 1f),
        [DriveSize.StationCage] = new(0.1235f, 0.0549f, 0.5657f, 1f),
        [DriveSize.StationVessel] = new(0.1235f, 0.0549f, 0.5657f, 1f),
        [DriveSize.StationWall] = new(0.1235f, 0.0549f, 0.5657f, 1f),
    };
}
