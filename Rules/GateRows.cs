using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How gates on players' stations read in a list. Their owner's faction reads the code others know it by, where it leads and what is the
/// matter with it; everybody else how far it is, and at most that it doesn't answer.
/// </summary>
internal static class GateRows
{
    public static PlaceRow Of(string player, string id, FoundPlace place, GateSights gates, PlaceBook book, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        bool friend = gates.Friend(player, id);
        string own = gates.NameFor(player, id), what = friend ? GateSights.Code(gates.Gates.Of(id)!) : GateSights.Nameless;
        if (gates.LeadsTo(player, id) is { } other)
            what = $"{what} to {other}";
        var row = new PlaceRow(id, place.Name, PlaceRows.Joined(own == place.Name || what.StartsWith(own, StringComparison.Ordinal) ? "" : own, what)) { Star = book.Starred(player, id), Own = true };
        if (place.State == PlaceState.Gone)
            return row with { Why = "no longer there" };
        Goal where = friend ? place.Where : place.Where with { Zone = 0 }; // (whether it is guarded is nobody else's to know)
        if (place.State == PlaceState.Fine && fly)
            return PlaceRows.Judged(row, null, where, from, rules, planets);
        return row with
        {
            Km = PlaceRows.Far(from, where, rules, planets, out _),
            Why = place.State switch { PlaceState.Down => "its gate is down, it opens again soon", PlaceState.Shut => "its gate is shut", PlaceState.Silent => "no answer", _ => null },
        };
    }

    /// <summary>One that somebody else picked and this player hasn't found. If it isn't theirs to know, they read only that it is set.</summary>
    public static PlaceRow Others(DriveGoal picked, GateSights gates, string player, Func<string, string?> nameOf, Vector3D? from, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        string by = $"picked by {nameOf(picked.By) ?? "somebody else"}";
        if (!gates.MayKnow(player, picked.Goal!))
            return new PlaceRow(GateSights.Hidden, PlaceTexts.Capital(GateSights.Nameless), by);
        var row = new PlaceRow(picked.Goal!, PlaceTexts.Capital(gates.Openly(picked.By, picked.Goal!)), by);
        return gates.Find(picked.By, picked.Goal!) is { State: PlaceState.Fine } place ? PlaceRows.Judged(row, null, place.Where with { Zone = 0 }, from, rules, planets) : row with { Why = "no answer" };
    }
}
