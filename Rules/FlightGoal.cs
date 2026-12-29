namespace WormholeDrive.Rules;

/// <summary>The place a drive's next wormhole goes to, as it was picked in its panel.</summary>
/// <param name="Id">Which place: a station's, a point's.</param>
/// <param name="Name">As whoever picked it calls it.</param>
/// <param name="Towards">If it is out of reach: a part of the way.</param>
/// <param name="Pick">Tells this pick from the next one of the same place.</param>
public sealed record FlightGoal(string Id, string Name, Goal Where, bool Towards, long Pick)
{
    /// <summary>The drive it was picked for (its GateId): its own ship uses the pick up as it arrives.</summary>
    public string Drive { get; init; } = "";

    /// <summary>As it is written down with a trip, so that a ship which a save caught on its way still knows where it was going.</summary>
    public GoalNote Note => new(Drive, Id, Name, Where.Kind, Where.Middle, Where.Zone, Towards, Pick);

    public static FlightGoal? From(GoalNote? note) => note is not { Id: not null, Drive: not null } ? null
        : new(note.Id, note.Name ?? "", new Goal(note.Middle, note.Kind, Math.Max(0, note.Zone)), note.Towards, note.Pick) { Drive = note.Drive };
}

/// <summary>A goal in a trip's note (<see cref="TripNote.Goal"/>).</summary>
public sealed record GoalNote(string Drive, string Id, string Name, GoalKind Kind, Spot Middle, double Zone, bool Towards, long Pick);
