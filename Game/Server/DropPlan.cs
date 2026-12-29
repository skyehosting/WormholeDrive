using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Game.Server;

/// <summary>A trip that is let out on its way because its tunnel was ended (<see cref="Dropouts"/>).</summary>
/// <param name="Why">One of <see cref="Rules.DropWhy"/>.</param>
/// <param name="Radius">The ball the ship fits in: so much room is kept for it.</param>
/// <param name="Back">How far it can go back along its way, in metres, if it would come out in somebody else.</param>
/// <param name="From">The tunnel's entrance.</param>
/// <param name="To">Its exit; null for the dark passage, whose end nobody is told.</param>
internal sealed record DropPlan(string Why, double Radius, double Back, Vector3D From, Vector3D? To)
{
    /// <summary>How many seconds the opening takes to form that it comes out through. 0: it is out at once, in a flash.</summary>
    public double Opens { get; init; }
    /// <summary>When its tunnel was shut.</summary>
    public double Since { get; init; }
    /// <summary>It is its turn: room is being looked for.</summary>
    public bool Looking { get; set; }
    /// <summary>How often it had to go somewhere else than where room was found.</summary>
    public int Moved { get; set; }
}
