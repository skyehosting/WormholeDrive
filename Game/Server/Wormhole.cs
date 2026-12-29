using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// A wormhole: a ship's (one way, from its entrance to its exit) or a station gate (two linked mouths, each leading to the
/// other). Traffic always goes through a mouth along its axis, so arrivals never meet ships going in.
/// </summary>
internal sealed class Wormhole
{
    private readonly List<Mouth> _mouths = new();

    public long Id { get; }
    /// <summary>The drive that opened it. Null for one that stands again only to let out who was saved in it.</summary>
    public WormholeDriveComponent? Drive { get; }
    /// <summary>The other station's drive, for a gate.</summary>
    public WormholeDriveComponent? Partner { get; }
    /// <summary>The names (GateId) of its one or two drives: whose tunnel it is, also once its drive is another object (a ship that broke
    /// in two) or it stands again only for whoever was saved in it. Whether a drive has an opening standing now is another question
    /// (WormholeServer.Holding). None for a prebuilt gate.</summary>
    public IReadOnlyList<string> Owners { get; private init; }
    /// <summary>It is a gate, or the dark behind one, or was before the world was loaded.</summary>
    public bool OwnersGate { get; private init; }
    /// <summary>The kind of drive that opened it: how fast the way through it goes, for everybody in it. A gate's is the station one, whoever holds it.</summary>
    public DriveSize Kind { get; private init; }
    /// <summary>A gate between two station drives (two linked mouths), or a prebuilt one the server stood with no drives.</summary>
    public bool IsGate => Partner != null || Standing;
    /// <summary>A prebuilt station gate: no drive, no power, stands until the world ends or the setting is turned off.</summary>
    public bool Standing { get; init; }
    /// <summary>A gate, or the exit of a saved trip, that stood before this world was loaded: what is in its way as it opens again was parked there.</summary>
    public bool Again { get; init; }
    public double Kilometres { get; }
    public double HoldKw { get; set; }
    /// <summary>Since when its two stations no longer share their drives with each other; null while they do.</summary>
    public double? UnsharedSince { get; set; }
    /// <summary>When someone was last in it, or on their way in or out.</summary>
    public double UsedAt { get; set; } = double.NegativeInfinity;
    public Riders Riders { get; } = new();
    /// <summary>Ships that went in and haven't come out yet. A wormhole stays until they all have.</summary>
    public int Riding => Riders.Count;
    /// <summary>What it cost; null for gates and the dark.</summary>
    public JumpQuote? Quote { get; init; }
    /// <summary>Its entrance is to close behind the first ship through.</summary>
    public bool CloseBehind { get; init; }
    /// <summary>A ship is through it, and its entrance closes as soon as nobody else is on their way in.</summary>
    public bool Through { get; set; }
    /// <summary>What has ended it so far, so that nothing ends it twice.</summary>
    public EndMark End { get; } = new();
    /// <summary>It was a warhead that ended it.</summary>
    public bool Collapsed { get; set; }
    /// <summary>Told to close (or shut down, or collapsed). Its mouths shrink away; it is no longer what its drives hold.</summary>
    public bool Closing => End.Closing;
    public IReadOnlyList<Mouth> Mouths => _mouths;

    public Wormhole(long id, WormholeDriveComponent? drive, WormholeDriveComponent? partner, double kilometres)
    {
        Id = id;
        Drive = drive;
        Partner = partner;
        Kilometres = kilometres;
        Owners = new[] { drive, partner }.OfType<WormholeDriveComponent>().Select(d => d.GateId).ToArray();
        OwnersGate = partner != null;
        Kind = partner == null && drive != null ? drive.Size : DriveSize.Station;
    }

    public Mouth Add(long id, Vector3D centre, Vector3D axis, MouthCycle cycle, MouthKind kind, double now)
    {
        var mouth = new Mouth(id, new Doorway(centre, axis), cycle, kind, now, this);
        _mouths.Add(mouth);
        return mouth;
    }

    /// <summary>One that stands again to let out who was saved in it, still belonging to the drives their note names.</summary>
    public static Wormhole Restored(long id, TripNote note) => new(id, null, null, note.Kilometres)
    {
        DarkSeconds = note.Dark ? note.Seconds : null, Again = true, Owners = [.. (note.Owners ?? []).Select(o => SavedName.Read(o).Id)], OwnersGate = note.OwnersGate, Kind = note.Drive, Round = note.Round ?? [], Goal = FlightGoal.From(note.Goal),
    };

    /// <summary>Digs the dark passage: in by the back of one of another wormhole's mouths, out at an exit of its own.</summary>
    public static Wormhole Beneath(long id, Wormhole above, Mouth back, double kilometres, double seconds)
    {
        var hole = new Wormhole(id, above.Drive, null, kilometres) { DarkSeconds = seconds, Owners = above.Owners, OwnersGate = above.OwnersGate, Kind = above.Kind };
        hole._mouths.Add(new Mouth(back.Id, back.Door, back.Cycle, MouthKind.Entrance, back.OpenedAt, hole) { Dark = true });
        return hole;
    }

    /// <summary>An exit alone, for one party whose tunnel has been shut. It is nobody's, and nothing can end it any more.</summary>
    public static Wormhole Out(long id, Wormhole shut)
    {
        var hole = new Wormhole(id, null, null, 0) { DarkSeconds = shut.DarkSeconds, OutOnly = true };
        hole.End.Take(EndCause.Shut);
        return hole;
    }

    /// <summary>It is no more than an exit (<see cref="Out"/>).</summary>
    public bool OutOnly { get; private init; }

    /// <summary>How long the dark passage lasts; null for an ordinary wormhole.</summary>
    public double? DarkSeconds { get; private init; }

    /// <summary>The bends of its way round planets, from its entrance to its exit. None: it is straight.</summary>
    public IReadOnlyList<Bend> Round { get; init; } = [];

    /// <summary>The place it was opened to. Null: straight ahead, a gate, the dark.</summary>
    public FlightGoal? Goal { get; init; }

    /// <summary>The way from one of its ends to the other. A gate is gone through both ways.</summary>
    public WayRound Way(Mouth from, Mouth to) => WayRound.Along(from.Door.Centre, to.Door.Centre, from == _mouths[0] ? Round : WayRound.Back(Round));

    /// <summary>Where a ship that went in through <paramref name="entrance"/> comes out.</summary>
    public Mouth OtherEnd(Mouth entrance) => _mouths.First(m => !ReferenceEquals(m, entrance));

    public bool Closed(double now) => _mouths.All(m => m.Cycle.PhaseAt(m.Age(now)) == MouthPhase.Closed);
}
