using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>Where a station's middle is, out of what is known of it: its gates, its safe zone, its place in the game's fast travel.</summary>
public static class StationSight
{
    /// <summary>The safe zone a station stands in; null if it isn't loaded. (Players may have put up wide ones of their own near it: its own lies round it.)</summary>
    public static (Vector3D Centre, double Radius)? ZoneOf(Vector3D station, IReadOnlyCollection<(Vector3D Centre, double Radius)> zones) =>
        zones.Where(z => (z.Centre - station).Length() < Math.Min(z.Radius, 200) + 500).OrderBy(z => (z.Centre - station).Length()).Select(z => ((Vector3D, double)?)z).FirstOrDefault();

    /// <param name="at">Where the game's fast travel has it.</param>
    /// <param name="seen">Its safe zone as it was last seen.</param>
    /// <param name="round">The point its gates stand round: from there all of them are seen from their front.</param>
    public static StationPlace Place(string name, Vector3D at, StationMark? seen, Vector3D? round, IReadOnlyList<string> gatesTo, bool down)
    {
        Vector3D middle = round ?? seen?.Middle ?? at;
        // (The zone needn't lie round the same point.)
        double zone = seen == null ? 0 : seen.Zone + ((Vector3D)seen.Middle - middle).Length();
        return new StationPlace(name, middle, zone, gatesTo, down);
    }
}
