using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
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
    /// <summary>Looks whether what is docked keeps its place on the way.</summary>
    public DockGuard Guard { get; } = new();
    public bool GuardFailed { get; set; }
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
    public Course Course { get => _course; init => _course = value; }
    /// <summary>How it flies the tunnel itself (the TunnelFlight setting, decided as it went in); null: straight down its lane.</summary>
    public TunnelFlight? Plan { get; set; }
    public Bubble? Bubble { get; init; }
    /// <summary>When its tunnel was dug: the whole lane flies on from then.</summary>
    public double TunnelSince { get; init; }
    /// <summary>The way all in its tunnel fly; null after a world was loaded in which an older version had it on a way of its own.</summary>
    public SharedWay? Way { get; init; }
    /// <summary>How fast its lane flies on, in m/s.</summary>
    public double Cruise { get; init; }
    /// <summary>From the end of its way on: how it flies until it is out.</summary>
    public ExitWait? Wait { get; set; }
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
    /// <summary>How the leading ship was turned as it was put in the lane, and how it is brought straight from there.</summary>
    public Righting Righting { get; init; }
    public Quaternion Turned => Righting.Entered;
    public Quaternion Straight => Righting.Straight;
    /// <summary>Where the leading ship was then, from the middle of everything.</summary>
    public Vector3D FromMiddle { get; init; }
    /// <summary>As it begins to leave: whether nobody is ahead, so it may run on. Decided once.</summary>
    public bool? Runs { get; set; }
    /// <summary>Keeps those who stand aboard in their places. Null for a stranded ship.</summary>
    public Crew? Crew { get; init; }
    /// <summary>Everyone has been told that it is about to come out of its exit.</summary>
    public bool Announced { get; set; }
    /// <summary>What everyone aboard is told of the trip, to tell again to whoever rejoins during it. Its age counts from <see cref="StartedAt"/>.</summary>
    public RideNews? News { get => _news; init => _news = value; }
    public double StartedAt { get; init; }

    /// <summary>Null for a ship found stranded in a lane, which is only taken out.</summary>
    public Voyage? Voyage { get => _voyage; init => _voyage = value; }
    /// <summary>The wormhole it is in, and the exit it is bound for. Another one's after <see cref="HandOver"/>.</summary>
    public Wormhole? Hole { get => _hole; init => _hole = value; }
    public Mouth? ExitMouth { get => _exitMouth; init => _exitMouth = value; }
    /// <summary>The one it went into, once it was handed to another: that one's tunnel has been shut, and they drop out of it. Null: it wasn't.</summary>
    public Wormhole? Before { get; private set; }
    /// <summary>Its place among that wormhole's riders, from going in until its stern is out.</summary>
    public Seat Seat { get; } = new();
    public double HalfLength { get; init; }
    public double Width { get; init; }
    /// <summary>Where across its exit and up from its middle it comes out (<see cref="PlaceAcross"/>); 0: through the middle.</summary>
    public Vector3D Place { get => _place; init => _place = value; }

    /// <summary>It is out: what still holds it (its speed, its dampeners) is let go a little later.</summary>
    public bool Arrived { get; set; }

    // Set when it starts to leave.
    /// <summary>When it began to leave, to force it out if it can never find room.</summary>
    public double LeavingSince { get; set; }
    public Vector3D ComeOut { get; set; }
    public Vector3D OutAxis { get; set; }
    /// <summary>Came out where it steered (or a stranded ship): wholly in front of the spot, not out of an opening.</summary>
    public bool Early { get; set; }
    /// <summary>Its tunnel was ended with it inside, and it is let out on the way. Null: it wasn't.</summary>
    public DropPlan? Drop { get; set; }
    /// <summary>It rides on in its shut tunnel until there is room for the opening it is to come out through.</summary>
    public bool Seeks => Stage == TripStage.Riding && Before == null && Drop is { Opens: > 0 };
    /// <summary>What the journal has of it, to go on from a save.</summary>
    public TripNote? Note { get; set; }
    public Landing? Landing { get; set; }
    /// <summary>How often room has been looked for at the far end.</summary>
    public int Looked { get; set; }
    /// <summary>Holding its gyros off went wrong once, and the log says so.</summary>
    public bool HoldFailed { get; set; }

    private Voyage? _voyage;
    private Wormhole? _hole;
    private Mouth? _exitMouth;
    private Course _course;
    private RideNews? _news;
    private Vector3D _place;

    /// <summary>
    /// Hands it to another wormhole on its way, or as it waits for its turn at the exit: from now on it is that one's rider and bound for
    /// that exit, through the middle of it, and what was begun at the old one is dropped. False, with nothing changed, if it is out or on its way out early.
    /// </summary>
    /// <param name="voyage">Its way there, from the time it set out (<see cref="StartedAt"/>).</param>
    /// <param name="left">How many seconds of it are left.</param>
    /// <param name="news">What those aboard are told of it from now on.</param>
    public bool HandOver(Wormhole hole, Mouth exit, Voyage voyage, double left, RideNews? news)
    {
        if (!Seat.HandTo(hole.Riders, leaving: Stage == TripStage.Done || Early))
            return false;
        Before ??= _hole;
        (_hole, _exitMouth, _voyage, _news, _place) = (hole, exit, voyage, news, default);
        (_course, Plan) = (_course.CutShort(voyage.Seconds - left, left), null);
        (Stage, LeavingSince, Looked, Announced, Runs) = (TripStage.Riding, 0, 0, false, null);
        Landing?.Dispose();
        Landing = null;
        return true;
    }
}

/// <summary>Travellers just out of a wormhole, kept at their exit speed for a moment so the exit stays clear.</summary>
internal sealed record Coasting(Travellers Group, Vector3 Velocity, double Until, Dampeners? Dampers)
{
    /// <summary>It is still in the opening until then: nothing the pilot does stops it there.</summary>
    public double NoSteeringBefore { get; init; }
    /// <summary>Nor does anything turn it until then: its gyros are its own again, but what they last aimed at lies where it came from.</summary>
    public bool Straight { get; init; }
    /// <summary>What it is slowed to once it is out of the opening, in m/s (<see cref="ArrivalSpeed"/>). 0: it isn't.</summary>
    public double SlowTo { get; init; }
    /// <summary>Those on their feet aboard, whose places are taken anew as it begins to slow.</summary>
    public Crew? Crew { get; init; }
    public bool Slowing { get; set; }
    /// <summary>What was docked to it as it went in, for the log.</summary>
    public DockedGrids? Dock { get; init; }
    public long TripId { get; init; }
}

/// <summary>A ship on its way out of an opening.</summary>
internal sealed record Emerging(Mouth Mouth, Travellers Group, double HalfLength, double Until)
{
    public bool Touched { get; set; }
    /// <summary>When everyone was last told that it comes out.</summary>
    public double SaidAt { get; set; }
    public Trip? Trip { get; init; }
    /// <summary>Pieces of it that came out round it and go their own way.</summary>
    public IReadOnlyCollection<Keen.VRage.DCS.Components.Entity> Adrift { get; init; } = [];
}
