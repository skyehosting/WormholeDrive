namespace WormholeDrive.Rules;

/// <summary>What each class of ship drive is called and good at, in the words of its panel and of the wiki. The two first drives play the parts
/// of the ones that took their places (<see cref="WormholeConfig.For"/>).</summary>
public static class DriveClass
{
    public static string Name(DriveSize size) => size switch
    {
        DriveSize.Small or DriveSize.Performance => "Performance",
        DriveSize.Industrial => "Industrial",
        DriveSize.PrototechPerformance => "Prototech Performance",
        DriveSize.PrototechIndustrial => "Prototech Industrial",
        DriveSize.PrototechMilitary => "Prototech Military",
        _ => "Military",
    };

    public static string GoodAt(DriveSize size) => size switch
    {
        DriveSize.Small or DriveSize.Performance => "quick trips, soon ready again, short reach",
        DriveSize.Industrial => "the middle way in speed, reach and cooling",
        DriveSize.PrototechPerformance => "the quickest trips of all, and the soonest ready again",
        DriveSize.PrototechIndustrial => "a hauler's generator with half as much reach again",
        DriveSize.PrototechMilitary => "the furthest reach of all",
        _ => "far reach, but slow, and long to charge and cool",
    };

    /// <summary>One line for its panel, with the limits as this world has them.</summary>
    /// <param name="rules">Those for a drive of this size.</param>
    public static string Line(DriveSize size, WormholeConfig rules) =>
        $"{Name(size)} class: {GoodAt(size)}. Up to {rules.Drive.MaxKm:N0} km, wormholes up to {rules.MaxMouthMetres:0} m wide, ships up to {Math.Floor(rules.WidestShip):0} m.";
}
