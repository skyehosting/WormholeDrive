using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>Where a ship is counted from: the entrance out in the world, the middle of its lane, the exit out in the world; or somewhere else altogether.</summary>
enum Stretch { Entrance, Lane, Exit, Away }

/// <summary>One ship as the server moves it. Z: its middle, in metres along the way of travel, counted as its stretch says.</summary>
sealed class Traveller(string name, Hull hull, double speed, double noseAt, Vector3D aside = default)
{
    public string Name { get; } = name;
    public Hull Hull { get; } = hull;
    public Stretch Where { get; set; } = Stretch.Entrance;
    public double Z { get; set; } = noseAt - hull.HalfLength;
    public double Speed { get; set; } = speed;
    /// <summary>Across and up from the middle line it flies along: as its pilot flies it outside.</summary>
    public Vector3D Aside { get; set; } = aside;
    /// <summary>What the pilot does: speeds up or slows down, and to the side, in m/s in a second, so long after it is out (or from the start).</summary>
    public Func<Traveller, double, (double Along, Vector3D Aside)>? Pilot { get; set; }
    public Vector3D AsideSpeed { get; set; }
    /// <summary>It isn't on this way at all, but goes through other wormholes near by: where it is and how fast it flies, by the time.</summary>
    public Func<double, (Vector3D At, Vector3D Speed)>? Stranger { get; init; }
    /// <summary>It never goes through: it waits this far before the opening.</summary>
    public double? StopsAt { get; set; }
    public int Lane { get; set; } = -1;

    public double BegunAt { get; set; } = double.NaN;     // told to those aboard: Boarding
    public double TouchedAt { get; set; } = double.NaN;   // its nose is at the opening
    public double TakenAt { get; set; } = double.NaN;     // moved into its lane
    public double OutAt { get; set; } = double.NaN;       // moved to behind the exit
    public double SternOutAt { get; set; } = double.NaN;
    public bool Announced { get; set; }

    public Course Course { get; set; }
    public Flight? Flight { get; set; }
    /// <summary>Where it went in, across and up from the middle of the opening (RideNews.From).</summary>
    public Vector3D WentIn { get; set; }
    public double Seconds { get; set; }
    /// <summary>It is let out so many seconds after its time: the server finds no room for it sooner, and lets the next one out before it.</summary>
    public double HeldFor { get; init; }
    public double Since { get; set; }      // when its tunnel was dug
    public double SpeedIn { get; set; }
    public double ExitSpeed { get; set; }
    public bool? Runs { get; set; }

    public double Nose => Z + Hull.HalfLength;
    public double Stern => Z - Hull.HalfLength;
    public bool Boarding => !double.IsNaN(BegunAt);
}
