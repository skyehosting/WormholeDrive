namespace WormholeDrive.Rules;

/// <summary>
/// One sector, as the prebuilt gate network reads it: its id, the fast-travel field at its capital station, where that field
/// leads (the names of other sectors' fields), and which sectors are next to it.
/// </summary>
public readonly record struct SectorInfo(Guid Id, string? FieldName, IReadOnlyList<string> Destinations, IReadOnlyCollection<Guid> Connected);

/// <summary>A gate the network should stand between two stations, named by their fast-travel fields.</summary>
public readonly record struct GateLink(string FieldA, string FieldB)
{
    public bool Joins(string one, string other) => Same(FieldA, one) && Same(FieldB, other) || Same(FieldA, other) && Same(FieldB, one);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Works out which prebuilt station gates to stand, from the game's own fast-travel links. A gate is allowed only between two
/// stations whose sectors are next to each other: a link that would skip a sector is left out. Each pair of stations gets one
/// gate, however many ways the fast-travel graph names it.
/// </summary>
public static class SectorGates
{
    public static IReadOnlyList<GateLink> Plan(IReadOnlyList<SectorInfo> sectors)
    {
        var byField = new Dictionary<string, SectorInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (SectorInfo s in sectors)
            if (!string.IsNullOrEmpty(s.FieldName))
                byField[s.FieldName!] = s;

        var seen = new HashSet<(string, string)>();
        var links = new List<GateLink>();
        foreach (SectorInfo from in sectors)
        {
            if (string.IsNullOrEmpty(from.FieldName))
                continue;
            foreach (string dest in from.Destinations ?? [])
            {
                if (!byField.TryGetValue(dest, out SectorInfo to) || to.Id == from.Id || string.IsNullOrEmpty(to.FieldName))
                    continue; // leads nowhere we know, or back to the same station
                // Next to each other, or it would skip a sector. Checked both ways: the graph may name adjacency once.
                if (!(from.Connected?.Contains(to.Id) == true || to.Connected?.Contains(from.Id) == true))
                    continue;
                (string a, string b) = string.CompareOrdinal(from.FieldName, to.FieldName!) <= 0 ? (from.FieldName!, to.FieldName!) : (to.FieldName!, from.FieldName!);
                if (seen.Add((a, b)))
                    links.Add(new GateLink(a, b));
            }
        }
        return links;
    }
}
