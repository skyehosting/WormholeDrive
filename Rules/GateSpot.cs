using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>Where a gate of the station network stands: beside its station, on the side of the one it leads to.</summary>
/// <param name="Middle">The middle of the station.</param>
/// <param name="Guessed">It depends on the station's shield, and nobody has seen that yet.</param>
public readonly record struct GateSpot(Vector3D Centre, Vector3D Axis, Vector3D Middle, bool Guessed)
{
    /// <summary>What a shield is taken to reach as long as nobody has seen it, in metres.</summary>
    public const double UnseenShield = 150;
    private const double Same = 1; // m

    /// <param name="station">Where the game's fast travel has the station.</param>
    /// <param name="toward">Where the other one is.</param>
    /// <param name="fromCentre">So many metres from the middle, whatever the shield; 0: just outside the shield.</param>
    /// <param name="margin">So many metres outside the shield.</param>
    /// <param name="shield">The shield it stands in, as far as it is loaded now.</param>
    /// <param name="seen">The station as it was when it was last loaded: the game puts it away while nobody is near.</param>
    public static GateSpot Of(Vector3D station, Vector3D toward, double fromCentre, double margin, (Vector3D Centre, double Radius)? shield, StationMark? seen)
    {
        if (fromCentre <= 0 && shield == null && seen is { Zone: > 0 })
            shield = (seen.Middle, seen.Zone);
        (Vector3D middle, double radius) = shield ?? (station, UnseenShield);
        Vector3D way = toward - middle;
        way = way.LengthSquared() > 1e-6 ? Vector3D.Normalize(way) : new Vector3D(1, 0, 0);
        return new GateSpot(middle + way * (fromCentre > 0 ? fromCentre : radius + margin), way, middle, fromCentre <= 0 && shield == null);
    }

    /// <summary>Whether any of a gate here would stand in a planet's gravity: none is put up there, as none of a ship's is opened there.</summary>
    /// <param name="radius">Of the gate, in metres.</param>
    public bool InGravity(double radius, IEnumerable<PlanetReach> planets)
    {
        Vector3D at = Centre;
        return planets.Any(p => (at - p.Centre).Length() < p.GravityRadius + radius);
    }

    /// <summary>Whether a gate that stands here has to move: it was put here by a guess, and it is known better now.</summary>
    public bool Outdated(GateSpot now) => Guessed && !now.Guessed && (now.Centre - Centre).Length() > Same;
}
