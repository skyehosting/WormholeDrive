namespace WormholeDrive.Rules;

/// <summary>What is seen and heard of a drive with a model of our own.</summary>
/// <param name="Deep">How deep its mirror seems, in radii of the glass: its lights are gone at <see cref="InfinityMirror.Black"/> of that.</param>
/// <param name="OnGlass">The dial with the range it is set to floats in the mirror. If not, the mirror is clear, and the dial is on a panel.</param>
/// <param name="Blades">It has blast blades before its mirror, which snap shut as its state changes (<see cref="BladeSnap"/>).</param>
/// <param name="Armour">How long it is from front to back, in metres, if it has living armour, whose plates open and breathe (<see cref="ArmourBreath"/>).</param>
/// <param name="Hum">How loud it hums while it works, and <paramref name="Heard"/> how far away that is heard, in metres.</param>
public sealed record DriveLook(double Deep, bool OnGlass, double Hum, double Heard, bool Blades = false, double Armour = 0)
{
    /// <summary>The ball with a small wormhole in it, on a station machine. One that has it has no mirror.</summary>
    public DriveCore? Core { get; init; }

    private static readonly DriveLook Performance = new(Deep: 4.55, OnGlass: true, Hum: 0.35, Heard: 30), Industrial = new(Deep: 6.67, OnGlass: false, Hum: 0.6, Heard: 60),
        Military = new(Deep: 6.52, OnGlass: true, Hum: 0.75, Heard: 90, Blades: true),
        PrototechPerformance = new(Deep: 7.4, OnGlass: true, Hum: 0.4, Heard: 35, Armour: 2.5), PrototechIndustrial = new(Deep: 6.4, OnGlass: true, Hum: 0.65, Heard: 65, Armour: 5),
        PrototechMilitary = new(Deep: 7.9, OnGlass: true, Hum: 0.8, Heard: 100, Armour: 10),
        StationCage = new(Deep: 0, OnGlass: false, Hum: 0.6, Heard: 80) { Core = CoreTable.Cores[DriveSize.StationCage] },
        StationVessel = new(Deep: 0, OnGlass: false, Hum: 0.6, Heard: 80, Armour: 5) { Core = CoreTable.Cores[DriveSize.StationVessel] },
        StationWall = new(Deep: 1.45, OnGlass: false, Hum: 0.8, Heard: 80);

    /// <summary>Null for one of the first three, whose models have no such lights.</summary>
    public static DriveLook? Of(DriveSize size) => size switch
    {
        DriveSize.Performance => Performance,
        DriveSize.Industrial => Industrial,
        DriveSize.Military => Military,
        DriveSize.PrototechPerformance => PrototechPerformance,
        DriveSize.PrototechIndustrial => PrototechIndustrial,
        DriveSize.PrototechMilitary => PrototechMilitary,
        DriveSize.StationCage => StationCage,
        DriveSize.StationVessel => StationVessel,
        DriveSize.StationWall => StationWall,
        _ => null,
    };

    /// <summary>How loud it is, by what it does.</summary>
    public double Loud(Lamp lamp) => lamp switch { Lamp.Active => Hum, Lamp.Recharging => 0.45 * Hum, Lamp.Ready => 0.15 * Hum, _ => 0 };
}
