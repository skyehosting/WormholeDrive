using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>Where on its way through a ship is.</summary>
public enum Leg
{
    /// <summary>Outside, before the opening or in it.</summary>
    Before,
    /// <summary>In a lane.</summary>
    Lane,
    /// <summary>Let out, behind the exit or past it.</summary>
    After,
    /// <summary>Somewhere else altogether: it left early, or was never on this way.</summary>
    Elsewhere,
}

/// <summary>
/// What becomes of one ship on its way through, told by its places alone: nobody tells the others' games that a ship is taken in or let
/// out, but no ship flies 10 km in a frame.
/// </summary>
public sealed class Trail(Leg leg)
{
    private const double Near = 5_000, Late = 0.5; // metres from an opening; seconds
    private double _movedAt = double.NegativeInfinity;
    private Sighted _left;

    /// <summary>It has been seen at least once.</summary>
    public bool Known { get; private set; }
    public double SeenAt { get; private set; } = double.NaN;

    public Sighted Seen { get; private set; }
    /// <summary>As it was the frame before, or as long ago as it was last seen.</summary>
    public Sighted Was { get; private set; }
    public Leg Leg { get; private set; } = leg;
    public int Lane { get; private set; } = -1;
    /// <summary>Where it was before it was last moved.</summary>
    public (Leg Leg, int Lane) From { get; private set; } = (Leg.Before, -1);
    /// <summary>When that was; long ago, if it never was.</summary>
    public double MovedAt => _movedAt;
    /// <summary>In this very frame it stands in another place than it flew to.</summary>
    public bool Moved { get; private set; }

    /// <summary>It is in this opening, having come in from before it.</summary>
    public bool Inside { get; private set; }

    /// <summary>In this very frame it went where this player's way doesn't lead: into another opening near by, into this one from its other side, or somewhere else altogether.</summary>
    public bool Lost => Moved && From.Leg == Leg.Before && double.IsNaN(TakenAt);

    /// <summary>When it was taken into its lane through this opening, and how fast it flew then; when it was let out. NaN where this game wasn't there to see it.</summary>
    public double TakenAt { get; private set; } = double.NaN;
    public double SpeedIn { get; private set; } = double.NaN;
    /// <summary>Where across that opening it was then, and up from its middle (<see cref="PlaceAcross"/>). Good where <see cref="TakenAt"/> is.</summary>
    public Vector3D WentInAt { get; private set; }
    public double OutAt { get; private set; } = double.NaN;
    public double SpeedOut { get; private set; } = double.NaN;

    /// <param name="radius">Of the opening; null for one that is known to go through it.</param>
    /// <param name="exit">The way out, once the player is told which opening that is.</param>
    public void See(double now, in Sighted seen, in Way entrance, double? radius, Way? exit)
    {
        (Was, Seen, SeenAt) = (Known ? Seen : seen, seen, now);
        int lane = seen.Lane;
        Moved = Known && (lane != Lane || (seen.At - Was.At).LengthSquared() > ViewLock.Moved * ViewLock.Moved);
        if (Moved)
            (_left, _movedAt, From) = (Was, now, (Leg, Lane));
        if (!Known)
            Leg = lane >= 0 ? Leg.Lane : Leg;
        else if (Moved && lane >= 0)
        {
            (TakenAt, SpeedIn) = Leg == Leg.Before && (radius is not { } r || WentIn(Was, entrance, r)) ? (now, Math.Max(1, Vector3D.Dot(Was.Speed, entrance.Axis))) : (double.NaN, double.NaN);
            (Leg, OutAt, WentInAt) = (Leg.Lane, double.NaN, entrance.Aside(Was.At));
        }
        else if (Moved)
            (Leg, OutAt, SpeedOut) = (Leg.Elsewhere, now, double.NaN);
        if (Leg == Leg.Elsewhere)
        {
            // (Which opening is the exit the player is told with their own trip: another may have been let out of it before that.)
            if (From.Leg == Leg.Lane && exit is { } e && (seen.At - e.Middle).LengthSquared() < Near * Near)
                (Leg, SpeedOut) = (Leg.After, Vector3D.Dot(seen.Speed, e.Axis));
            // (It has come back, or has come out of this very opening, a gate: it may go in again.)
            else if (!Moved && entrance.Along(seen.At) < 0 && (seen.At - entrance.Middle).LengthSquared() < Near * Near)
                (Leg, TakenAt) = (Leg.Before, double.NaN);
        }
        Inside = Leg == Leg.Before && entrance.Along(seen.At) > 0 && (Inside || Known && entrance.Along(Was.At) <= 0 && entrance.Aside(seen.At).Length() < (radius ?? double.PositiveInfinity));
        (Lane, Known) = (lane, true);
    }

    /// <summary>
    /// Whether it was this opening that a ship went into: it was behind it, not too deep, on a line that came through it. (Two openings never stand in each
    /// other, <see cref="Apart"/>; and what goes into one from its other side comes the other way.)
    /// </summary>
    private static bool WentIn(in Sighted last, in Way entrance, double radius)
    {
        double along = entrance.Along(last.At), speed = Math.Max(1, Vector3D.Dot(last.Speed, entrance.Axis));
        return along > 0 && along < Doorway.Deep(radius) + 3 * last.Half + 0.5 * speed && (entrance.Aside(last.At) - entrance.Across(last.Speed) * (along / speed)).Length() < 1.15 * radius;
    }

    /// <summary>Another ship is meant from now on, which has come as far as this one: nothing was moved.</summary>
    public void Take(in Sighted seen) => (Was, Seen) = (seen, seen);

    /// <summary>
    /// For a moment after it was moved: where it would be had it not been. There those of its parts are that this game hasn't heard of yet.
    /// </summary>
    public (Vector3D At, Quaternion Turn)? Before(double now) => now - _movedAt < Late ? (_left.At + _left.Speed * (Seen.Time - _left.Time), _left.Turn) : null;

    /// <summary>How long it has been in its lane; long, where that isn't known.</summary>
    public double Age(double now) => double.IsNaN(TakenAt) ? 1000 : now - TakenAt;
}
