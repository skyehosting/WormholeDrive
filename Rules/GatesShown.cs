using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Which gates on players' stations stand in a list: of each station one, however many drives it has, and in a ship's list of the
/// player's own and their faction's only those that are open now (<see cref="GateSights.Listed"/>). The game's own stations always
/// stand there; and what is picked stays, so that nobody wonders where it went.
/// </summary>
internal static class GatesShown
{
    private const double OneStation = 50; // metres: its middle moves a little as it is built on

    /// <param name="ship">It is a ship's list. (A station's names all of them: those are the ones it can be linked to.)</param>
    public static List<PlaceRow> Of(string player, List<PlaceRow> rows, GateSights gates, string? picked, bool ship)
    {
        var shown = new List<PlaceRow>();
        var stations = new Dictionary<(string Owner, string Name), List<(Vector3D Middle, int At)>>();
        foreach (PlaceRow known in rows)
        {
            if (!Aims.IsGate(known.Id) || gates.Gates.Of(known.Id) is not { } mark)
            {
                shown.Add(known);
                continue;
            }
            if (ship && known.Id != picked && !gates.Listed(player, known.Id))
                continue;
            PlaceRow row = gates.SeenOpen(player, known.Id) ? known with { Open = true } : known;
            if (!stations.TryGetValue((mark.Owner, mark.Name), out var same))
                stations[(mark.Owner, mark.Name)] = same = [];
            int there = same.FindIndex(s => ((Vector3D)mark.Middle - s.Middle).LengthSquared() < OneStation * OneStation);
            if (there < 0)
            {
                same.Add((mark.Middle, shown.Count));
                shown.Add(row);
            }
            else if (Before(row, shown[same[there].At], picked))
                shown[same[there].At] = row;
        }
        return shown;
    }

    /// <summary>Which of one station's gates stands for it.</summary>
    private static bool Before(PlaceRow one, PlaceRow other, string? picked) =>
        (one.Id == picked, one.Open == true, one.Why == null, one.Star, one.Own).CompareTo((other.Id == picked, other.Open == true, other.Why == null, other.Star, other.Own)) > 0;
}
