using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>One mouth of a wormhole, as the server keeps it.</summary>
internal sealed class Mouth(long id, Doorway door, MouthCycle cycle, MouthKind kind, double openedAt, Wormhole hole)
{
    public long Id { get; } = id;
    public Doorway Door { get; private set; } = door;
    public MouthCycle Cycle { get; } = cycle;
    public MouthKind Kind { get; } = kind;
    public double OpenedAt { get; private set; } = openedAt;
    /// <summary>It is to open later: its place is kept, and nobody sees anything of it yet.</summary>
    public bool Waiting { get; private set; }
    public Wormhole Hole { get; } = hole;
    public double Age(double now) => Waiting ? -1 : now - OpenedAt;

    public void Wait() => Waiting = true;

    public void Open(double now) => (Waiting, OpenedAt) = (false, now);

    /// <summary>It will open somewhere else than it was to: only as long as nobody has seen anything of it.</summary>
    public void MoveTo(Vector3D centre)
    {
        if (Waiting)
            Door = new Doorway(centre, Door.Axis);
    }

    /// <summary>Nobody comes: it never opens.</summary>
    public void CallOff()
    {
        if (!Waiting)
            return;
        (Waiting, OpenedAt) = (false, -1e9);
        Cycle.CloseAt(0);
    }

    public bool Enterable => Kind != MouthKind.Exit || Dark;

    /// <summary>Its directions, as its picture is turned: right and up as seen by whoever looks into it (a back has its front's).</summary>
    public Quaternion Frame => Flying.Frame(Kind == MouthKind.Exit || Dark ? -Door.Axis : Door.Axis);

    /// <summary>How far out its edge stands at a moment, from the middle of it towards a point, in metres.</summary>
    public double EdgeTowards(Vector3D point, double at)
    {
        Quaternion frame = Frame;
        Vector3D from = point - Door.Centre;
        double angle = Math.Atan2(Vector3D.Dot(from, Vector3D.Transform(Vector3D.Up, frame)), Vector3D.Dot(from, Vector3D.Transform(Vector3D.Right, frame)));
        return new TornEdge(Cycle.Radius, Cycle.Seed).Edge(Cycle.Stage(Age(at)), angle);
    }

    /// <summary>The back of another mouth (the same id, its own way in), leading into the dark.</summary>
    public bool Dark { get; init; }
    /// <summary>Tells a mouth from its back.</summary>
    public long Key => Dark ? ~Id : Id;
    /// <summary>Its back (a ship's wormhole, or a station gate's far face), which leads into the dark.</summary>
    public Mouth? Back { get; private set; }

    public Mouth AddBack() => Back ??= new Mouth(Id, new Doorway(Door.Centre, Kind == MouthKind.Exit ? Door.Axis : -Door.Axis), Cycle, MouthKind.Entrance, OpenedAt, Hole) { Dark = true };

    /// <summary>How long it takes to form, where that isn't as long as all the others do.</summary>
    private double? Quick => Cycle.OpeningSeconds == MouthCycle.ShipOpeningSeconds ? null : Cycle.OpeningSeconds;

    /// <summary>For everyone's game: when it closes.</summary>
    public MouthClosing Closes => new(Id, Cycle.ClosesAt + MouthNews.Ahead(Quick));

    public MouthNews News(double now) => new(Id, Door.Centre, Door.Axis, Cycle.Radius, Kind, Age(now) + MouthNews.Ahead(Quick), Cycle.ClosesAt + MouthNews.Ahead(Quick), Cycle.Seed) { Opening = Quick, Dark = Kind == MouthKind.Exit && Hole.DarkSeconds != null, Flicker = Kind != MouthKind.Exit && Hole.Drive?.LightFlicker == true };
}
