using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

internal enum TripStage { Riding, Leaving, Done }

/// <summary>One group of travellers on their way through a wormhole, from going in to coming out.</summary>
internal sealed class Trip(long id, Travellers group, int lane, Quaternion frame)
{
    public long Id { get; } = id;
    public Travellers Group { get; } = group;
    public DockedGrids? Dock { get; init; }
    public DockedMove? Crossing { get; set; }
    public int ExitFailures { get; set; }
    /// <summary>Not someone travelling on their own.</summary>
    public bool IsShip => Group.Root.TryGet<Keen.Game2.Simulation.WorldObjects.CubeGrids.CubeGridComponent>() != null;
    public int Lane { get; } = lane;
    /// <summary>The way the travellers face, with the way they travel as forward. Kept the same in the lane.</summary>
    public Quaternion Frame { get; } = frame;
    public TripStage Stage { get; set; }
    /// <summary>How fast it comes out, in m/s: as fast as it went in.</summary>
    public required double ExitSpeed { get; init; }
    /// <summary>Its gyros, off while it travels. Null for a ship stranded by a version that didn't lock them.</summary>
    public SwitchLock<PowerableBlockComponent>? Gyros { get; init; }
    /// <summary>Its dampeners, off until it has flown clear of the exit.</summary>
    public Dampeners? Dampers { get; init; }
    /// <summary>The mouth it went in through: everyone who takes the same one shares a tunnel.</summary>
    public long EntranceId { get; init; }
    /// <summary>How it moves in there.</summary>
    public Course Course { get; init; }
    /// <summary>How it flies the tunnel itself (the TunnelFlight setting, decided as it went in); null: straight down its lane.</summary>
    public TunnelFlight? Plan { get; set; }
    public Bubble? Bubble { get; init; }
    /// <summary>When its tunnel was dug: the whole lane flies on from then.</summary>
    public double TunnelSince { get; init; }
    /// <summary>How fast its lane flies on, in m/s.</summary>
    public double Cruise { get; init; }
    /// <summary>
    /// It is held steady in its lane (the ShipsSway setting off, decided for its whole tunnel as the first went in): it glides straight
    /// down it at the lane's steady speed and neither sways nor leans; the players' games sway and lean the tunnel round it instead.
    /// </summary>
    public bool Still { get; init; }
    public double TunnelRadius { get; init; }
    /// <summary>What it goes through in the dark passage; null in an ordinary tunnel.</summary>
    public DarkPassage.Storm? Storm { get; set; }
    /// <summary>Half a ship, cut off as the wormhole shut on it: it rolls along with nobody's hand on it.</summary>
    public bool Wreck { get; init; }
    /// <summary>How the leading ship was turned as it was put in the lane, and where it is from the middle of everything.</summary>
    public Quaternion Turned { get; init; }
    /// <summary>How it is turned once it has been righted (<see cref="Straighten"/>).</summary>
    public Quaternion Straight { get; init; }
    public Vector3D FromMiddle { get; init; }
    /// <summary>As it begins to leave: whether nobody is ahead, so it may run on. Decided once.</summary>
    public bool? Runs { get; set; }
    /// <summary>Keeps those who stand aboard in their places. Null for a stranded ship.</summary>
    public Crew? Crew { get; init; }
    /// <summary>Everyone has been told that it is about to come out of its exit.</summary>
    public bool Announced { get; set; }
    /// <summary>What everyone aboard is told of the trip, to tell again to whoever rejoins during it. Its age counts from <see cref="StartedAt"/>.</summary>
    public RideNews? News { get; init; }
    public double StartedAt { get; init; }

    /// <summary>Null for a ship found stranded in a lane, which is only taken out.</summary>
    public Voyage? Voyage { get; init; }
    public Wormhole? Hole { get; init; }
    public Mouth? ExitMouth { get; init; }
    public double HalfLength { get; init; }
    public double Width { get; init; }

    /// <summary>It is out: what still holds it (its speed, its dampeners) is let go a little later.</summary>
    public bool Arrived { get; set; }

    // Set when it starts to leave.
    /// <summary>When it began to leave, to force it out if it can never find room.</summary>
    public double LeavingSince { get; set; }
    public Vector3D ComeOut { get; set; }
    public Vector3D OutAxis { get; set; }
    /// <summary>Came out where it steered (or a stranded ship): wholly in front of the spot, not out of an opening.</summary>
    public bool Early { get; set; }
    public Landing? Landing { get; set; }
    /// <summary>How often room has been looked for at the far end.</summary>
    public int Looked { get; set; }
    /// <summary>Holding its gyros off went wrong once, and the log says so.</summary>
    public bool HoldFailed { get; set; }
}

/// <summary>Travellers just out of a wormhole, kept at their exit speed for a moment so the exit stays clear.</summary>
internal sealed record Coasting(Travellers Group, Vector3 Velocity, double Until, Dampeners? Dampers)
{
    /// <summary>It is still in the opening until then: nothing the pilot does stops it there.</summary>
    public double NoSteeringBefore { get; init; }
    /// <summary>Nor does anything turn it until then: its gyros are its own again, but what they last aimed at lies where it came from.</summary>
    public bool Straight { get; init; }
}

/// <summary>A ship on its way out of an opening.</summary>
internal sealed record Emerging(Mouth Mouth, Travellers Group, double HalfLength, double Until)
{
    public bool Touched { get; set; }
    public Trip? Trip { get; init; }
    /// <summary>Pieces of it that came out round it and go their own way.</summary>
    public IReadOnlyCollection<Keen.VRage.DCS.Components.Entity> Adrift { get; init; } = [];
}
