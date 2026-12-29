using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What every ship's picture needs to know of the player's own flight in one frame (<see cref="FlyOn{T}"/>).</summary>
/// <param name="Now">The game's clock, in seconds, and how long this frame is by it.</param>
/// <param name="Mine">What has become of the player's own ship.</param>
/// <param name="Line">The line it flies along: the entrance's, its lane's, the exit's.</param>
/// <param name="Self">How far along that line it is.</param>
/// <param name="Speed">How fast it flies along it; <paramref name="SpeedWas"/>: a frame ago.</param>
/// <param name="On">How far through the entrance it would be by now, and how fast, had it not been taken into a lane but flown on.</param>
/// <param name="Tunnel">The tunnel's own speed.</param>
/// <param name="OutAt">When it is let out.</param>
/// <param name="Drift">How fast the tunnel's middle line, as it is drawn, goes across and up from where it truly is: just after they are taken in it comes from where the ship went in.</param>
/// <param name="Ring">How far ahead of the player's ship the entrance is drawn in the lane, below 0, and how fast that changes: it falls away faster than they flew.</param>
/// <param name="Late">For how many seconds the first in the lane should have been out: the far end is in use, or the server slow.</param>
public readonly record struct Moment(double Now, double Dt, Onlooker Me, Trail Mine, Way Line, double Self, double Speed, double SpeedWas,
    Heading On, double Tunnel, double OutAt, Vector3D Drift, Heading Ring = default, double Late = 0)
{
    /// <summary>How far behind an exit a ship's middle is as it is let out; below 0: in front of it.</summary>
    public double OutFrom(double half) => Me.Ahead >= 0 ? half + Doorway.Deep(Me.ExitRadius) : -(half + 10);

    /// <summary>
    /// A picture's place and speed along the line itself, a frame ago, and back again: for one that keeps to the opening and not to the player's ship.
    /// (How far that has flown since is told by its speed, never by its places: those jerk with the server's word, and the picture would with them.)
    /// </summary>
    public Heading InWorld(in Heading own) => new(own.At + Self - 0.5 * (SpeedWas + Speed) * Dt, own.Speed + SpeedWas);
    public Heading FromWorld(in Heading world) => new(world.At - Self, world.Speed - Speed);

    /// <summary>The tunnel's middle line is drawn where it is: the ship has settled into it.</summary>
    public bool Settled => Line.Aside(Me.Drawn.Middle).LengthSquared() < 1e-4;

    /// <summary>The line another ship flies along, or null where it isn't on this way at all.</summary>
    public Way? LineOf(Leg leg, int lane) => leg switch
    {
        Leg.Before => Me.Entrance,
        Leg.Lane when lane >= 0 => new Way(TransitLanes.PositionOf(lane), Me.Entrance.Axis),
        Leg.After => Me.Exit,
        _ => null,
    };

    public Way? LineOf(Trail other) => LineOf(other.Leg, other.Lane);

    /// <summary>Another ship is truly in the same place as the player's own: both before the opening, in one lane, or both let out.</summary>
    public bool Together(Trail other) => other.Leg == Mine.Leg && (other.Leg != Leg.Lane || other.Lane == Mine.Lane);
}
