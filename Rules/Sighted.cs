using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A ship as this game has it in a frame: all that is known of the others.</summary>
/// <param name="At">A point of the ship, near its middle, the same one all along.</param>
/// <param name="Speed">In the world, in m/s.</param>
/// <param name="Time">The server's time when it was there, in seconds: a ship further off is told of less often, and may be shown some steps older than the player's own.</param>
/// <param name="Half">Half its length along the way of travel.</param>
/// <param name="Wide">How far it reaches to the side.</param>
public readonly record struct Sighted(Vector3D At, Vector3D Speed, double Time, double Half, double Wide)
{
    public int Lane => TransitLanes.LaneAt(At);

    /// <summary>How it is turned in the world.</summary>
    public Quaternion Turn { get; init; } = Quaternion.Identity;

    /// <summary>It stands: the server doesn't tell of it again until it moves, so its time stays an old one, and is good for now as well.</summary>
    public bool Stands => Speed.LengthSquared() < 0.01;

    /// <summary>Where it is at another time, not far from its own.</summary>
    public Vector3D On(double time) => At + Speed * Math.Clamp(time - Time, -0.25, 0.25);
}

/// <summary>
/// The player who looks, in a frame: their own ship and what their game has been told of its trip. Everything the others are drawn by is
/// measured from that ship, for it is moved with the view, and is always drawn where it is.
/// </summary>
/// <param name="Self">The player's own ship (or the player, on foot and alone).</param>
/// <param name="Drawn">The middle line of the tunnel, or of the opening, where it is drawn this frame.</param>
public sealed record Onlooker(Sighted Self, Way Drawn)
{
    /// <summary>The opening their ship goes in by, and the way through it.</summary>
    public required Way Entrance { get; init; }
    public double Radius { get; init; } = 30;
    /// <summary>How wide the tunnel round them is drawn now, from its middle: as the entrance, and in the second half of the trip as the exit.</summary>
    public double Wide { get => _wide ?? Radius; init => _wide = value; }
    private readonly double? _wide;
    /// <summary>The server has said that they are going through it (Boarding): it is their own, and they see all of what is in there.</summary>
    public bool Aboard { get; init; }
    /// <summary>Their eyes are in the tunnel.</summary>
    public bool EyesIn { get; init; }

    /// <summary>The way out of the exit, once it is there.</summary>
    public Way? Exit { get; init; }
    public double ExitRadius { get; init; } = 30;
    /// <summary>How long their trip is, and how much of it is left (RideNews). NaN before they are told.</summary>
    public double Seconds { get; init; } = double.NaN;
    public double Left { get; init; } = double.NaN;
    public double SpeedOut { get; init; } = 100;
    /// <summary>How far ahead of their ship's middle the exit is as they are let out (RideNews.Ahead); below 0 where they are put before it.</summary>
    public double Ahead { get; init; }
    /// <summary>Where across the exit they are let out (RideNews.Place). Null: through its middle, and with this server all the others too.</summary>
    public Vector3D? Place { get; init; }
    /// <summary>How far ahead of their ship's middle the exit is drawn now, in the lane.</summary>
    public double ExitDrawn { get; init; } = double.PositiveInfinity;
    /// <summary>The same of the entrance, below 0: it falls away behind. NaN where that isn't known.</summary>
    public double EntranceDrawn { get; init; } = double.NaN;
    /// <summary>How the tunnel is drawn swaying and leaning round their ship, about <see cref="Pivot"/>: <see cref="Drawn"/> is without that.</summary>
    public Tilt Sway { get; init; } = Tilt.None;
    public Vector3D Pivot { get; init; }
    /// <summary>The tunnel's own speed, where the server tells it (RideNews.SpeedIn less Still.SpeedIn).</summary>
    public double? Tunnel { get; init; }
    /// <summary>Through a station's gate, whose far end stands open: every trip is as long as the way. A ship's own exit has to form first, and all who go in meanwhile arrive together.</summary>
    public bool Gate { get; init; }
}
