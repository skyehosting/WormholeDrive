using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A gate that stands somewhere. <paramref name="Into"/>: the way ships fly into it; past it, behind, begins the dark passage.</summary>
public readonly record struct GateFace(Vector3D Centre, Vector3D Into, double Radius);

/// <summary>An exit that another ship comes out of, or will: straight along <paramref name="Axis"/>.</summary>
public readonly record struct ExitWay(Vector3D Centre, Vector3D Axis, double Radius);

/// <summary>Everything an exit has to keep clear of, as it is known at one moment. (Rock, ships and buildings are looked for by the game itself, once the place is loaded.)</summary>
/// <param name="Planets">Where nothing may be: in their pull.</param>
/// <param name="Taken">Every opening there is, the exits that wait and the places kept for those being looked for, gates too.</param>
/// <param name="Zones">Safe zones.</param>
public sealed record Surroundings(IReadOnlyList<PlanetReach> Planets, IReadOnlyCollection<(Vector3D Centre, double Radius)> Taken, IReadOnlyList<GateFace> Gates, IReadOnlyList<(Vector3D Centre, double Radius)> Zones)
{
    /// <summary>The way out of an exit that has to be free, in metres.</summary>
    public const double WayOut = 2000;
    private const double Least = 300;   // metres between an exit and any other opening
    private const double Beside = 50;   // metres a ship has to spare as it flies past something on its way out
    /// <summary>The exits among the openings, and the places kept for some.</summary>
    public IReadOnlyList<ExitWay> Ways { get; init; } = [];

    private const double Near = 5000;   // metres: a gate further off has no behind any more

    /// <summary>It lies outside every planet's pull, with room to spare.</summary>
    public bool OutOfPull(Vector3D at, double room) => Planets.All(p => (at - p.Centre).Length() > p.GravityRadius + room);

    /// <summary>No opening stands, or is about to, within 300 m, or within more for wide ones.</summary>
    public bool Apart(Vector3D at, double radius) => Taken.All(o => (o.Centre - at).Length() > Least) && Rules.Apart.Clear(at, radius, Taken);

    /// <summary>Seen from there, every gate near shows its front.</summary>
    public bool InFront(Vector3D at) => Gates.All(g => at - g.Centre is var from && (from.Length() > Near || Vector3D.Dot(from, g.Into) < -1));

    /// <summary>It lies outside every safe zone, the whole width of it.</summary>
    public bool Unshielded(Vector3D at, double radius) => Zones.All(z => (at - z.Centre).Length() > z.Radius + radius + Beside);

    /// <summary>The first two kilometres out of an exit: through no opening, into no pull and no zone.</summary>
    /// <param name="half">Half the width of the ship.</param>
    public bool WayOutFree(Vector3D at, Vector3D axis, double half)
    {
        double From(Vector3D centre) => (centre - at - axis * Math.Clamp(Vector3D.Dot(centre - at, axis), 0, WayOut)).Length();
        return Planets.All(p => From(p.Centre) > p.GravityRadius + half)
            && Zones.All(z => From(z.Centre) > z.Radius + half)
            && Taken.All(o => IsGate(o) || From(o.Centre) > o.Radius + half + Beside)
            && Gates.All(g => !Through(g, at, axis, half));
    }

    /// <summary>
    /// Nobody's way out of another exit comes near its own: ships that arrive together don't meet out there. (Better so, but no must: an
    /// exit where two ways cross is better than none.)
    /// </summary>
    public bool Uncrossed(Vector3D at, Vector3D axis, double half) => Ways.All(w => Between(at, axis * WayOut, w.Centre, w.Axis * WayOut) > w.Radius + half + Beside);

    /// <summary>How near two straight ways come to each other.</summary>
    internal static double Between(Vector3D a, Vector3D along, Vector3D b, Vector3D other)
    {
        Vector3D off = a - b;
        double aa = along.LengthSquared(), bb = other.LengthSquared(), ab = Vector3D.Dot(along, other), ao = Vector3D.Dot(along, off), bo = Vector3D.Dot(other, off);
        double flat = aa * bb - ab * ab, s = flat > 1e-9 * aa * bb ? Math.Clamp((ab * bo - ao * bb) / flat, 0, 1) : 0;
        double t = Math.Clamp((ab * s + bo) / bb, 0, 1);
        s = Math.Clamp((ab * t - ao) / aa, 0, 1);
        return (off + along * s - other * t).Length();
    }

    private bool IsGate((Vector3D Centre, double Radius) opening) => Gates.Any(g => (g.Centre - opening.Centre).LengthSquared() < 1);

    /// <summary>A gate is flat: what counts is where the ship crosses it, not how near it flies past its edge.</summary>
    private static bool Through(GateFace gate, Vector3D at, Vector3D axis, double half)
    {
        double toward = Vector3D.Dot(axis, gate.Into), t = toward == 0 ? double.PositiveInfinity : Vector3D.Dot(gate.Centre - at, gate.Into) / toward;
        return t > 0 && t < WayOut + half && (at + axis * t - gate.Centre).Length() < gate.Radius + half + Beside;
    }
}
