using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>Where a place is, and what is the matter with it if nobody can fly there now.</summary>
public enum PlaceState { Fine, Gone, Down, Shut, Silent }

/// <summary>A place as it was found.</summary>
/// <param name="Name">What the player who asked calls it; else its own name.</param>
public readonly record struct FoundPlace(PlaceState State, string Name, Goal Where)
{
    /// <summary>For so many seconds more it is known at all. Null: for good.</summary>
    public double? Left { get; init; }
    /// <summary>A signature that was only overheard: flying there takes a working antenna.</summary>
    public bool Overheard { get; init; }
    /// <summary>Somebody else's place, who shares it. Null: it is in the list of whoever asked.</summary>
    public string? From { get; init; }
}

/// <summary>What a drive is set to: a place, or straight ahead (null), or a place that can't be flown to any more, and why.</summary>
public readonly record struct Aim(FlightGoal? Goal, string? Refusal);

/// <summary>
/// Finds the places that were picked, each time anew: a point may have been deleted since, a station taken out by an update of the
/// game, its gates collapsed. What can't be found is never flown to, and never quietly turned into a jump straight ahead.
/// </summary>
/// <param name="stations">The game's stations by their ids, as they are now.</param>
/// <param name="signatures">The wormholes players have noticed; null: none.</param>
public sealed class Aims(GoalBook goals, PlaceBook book, Func<IReadOnlyDictionary<string, StationPlace>> stations, SignatureWatch? signatures = null)
{
    public const string BackName = "where you came from";

    /// <summary>The gates on players' stations; null: none.</summary>
    public GateSights? Gates { get; set; }

    /// <summary>What players share with their faction; null: nothing.</summary>
    public SharedPlaces? Shares { get; set; }

    /// <summary>Players' own GPS entries; null: they are no goals.</summary>
    public GpsGoals? Gps { get; set; }

    /// <summary>A place out of a player's list; null if it isn't in there.</summary>
    public FoundPlace? Find(string player, string id)
    {
        if (signatures?.Book.Known(player, id) is { } known)
            return new FoundPlace(PlaceState.Fine, SignatureTexts.Name(known.Trace, signatures.Own(known.Trace, player)), new Goal(known.Hearing.At, GoalKind.Point))
                { Left = known.Hearing.Left, Overheard = !known.Hearing.Was };
        if (GpsGoals.Is(id))
            return Gps?.Of(player).TryGetValue(id, out GpsEntry entry) == true ? new FoundPlace(PlaceState.Fine, entry.Name, new Goal(entry.At, GoalKind.Point)) : null;
        if (book.Knows(player, id))
            return Found(player, id, null);
        return Shares?.From(player, id) is { } from ? Found(player, id, from) : null;
    }

    /// <summary>A place that a player knows, or has from somebody who shares it: as this player may see it.</summary>
    internal FoundPlace? Found(string player, string id, string? from)
    {
        if (IsGate(id))
            return Gates?.Find(player, id) is { } gate ? gate with { From = from } : null;
        if (book.PointOf(from ?? player, id) is { } point)
            return new FoundPlace(PlaceState.Fine, from == null ? point.Name : book.NameOf(player, id) ?? point.Name, new Goal(point.At, GoalKind.Point)) { From = from };
        StationPlace? station = stations().GetValueOrDefault(id);
        string name = book.NameOf(player, id) ?? station?.Name ?? OwnName(id);
        return (station == null ? new FoundPlace(PlaceState.Gone, name, default)
            : new FoundPlace(station.Down ? PlaceState.Down : PlaceState.Fine, name, new Goal(station.Middle, GoalKind.Station, station.Zone))) with { From = from };
    }

    /// <summary>What a drive's next wormhole goes to.</summary>
    /// <param name="antenna">Whether an antenna works aboard; asked only if it matters.</param>
    public Aim Of(string drive, Func<bool>? antenna = null)
    {
        if (goals.Picked(drive) is not { Goal: { } id } picked)
            return default;
        if (id == PlaceBook.Back)
            return picked.At is { } left ? new Aim(To(picked, BackName, new Goal(left, GoalKind.Point), drive), null) : new Aim(null, "Nobody knows any more where this ship came from. Pick another place.");
        if (picked.From != null && Find(picked.By, id) == null && Shares?.IsGone(id) != true)
            return new Aim(null, ShareTexts.Ended(picked.Name));
        if (IsGate(id))
            return Find(picked.By, id) switch
            {
                { State: PlaceState.Fine } gate => new Aim(To(picked, Gates!.Openly(picked.By, id), gate.Where, drive), null),
                // (Everybody aboard reads this: whoever may know why reads that in their list.)
                // Whoever may not know it reads the name it was picked by, as ever: another one would tell that its owner has changed something.
                { } => new Aim(null, PlaceTexts.NoReply(Gates!.Friend(picked.By, id) ? Gates.Openly(picked.By, id) : picked.Name)),
                null => new Aim(null, PlaceTexts.Capital($"{picked.Name} is gone. Pick another place.")),
            };
        return Find(picked.By, id) switch
        {
            { Overheard: true } when antenna?.Invoke() == false => new Aim(null, $"To fly to {picked.Name} this ship {SignatureTexts.NeedsAntenna}."),
            { State: PlaceState.Fine } place => new Aim(To(picked, place.Name, place.Where, drive), null),
            { State: PlaceState.Down } down => new Aim(null, $"The gates of {down.Name} are down. They open again soon."),
            _ => new Aim(null, $"{picked.Name} is gone. Pick another place."),
        };
    }

    /// <summary>A place's name as it is kept with the drive that is set to it, where all who use the drive read it.</summary>
    public string Openly(string player, string id, string name) => IsGate(id) ? Gates?.Openly(player, id) ?? GateSights.Nameless : name;

    public static bool IsGate(string id) => id.StartsWith(PlaceBook.Gate, StringComparison.Ordinal);

    /// <summary>A station's own name, out of its id.</summary>
    public static string OwnName(string id) => id.StartsWith(PlaceBook.Station, StringComparison.Ordinal) ? id[PlaceBook.Station.Length..] : id;

    private static FlightGoal To(DriveGoal picked, string name, Goal where, string drive) => new(picked.Goal!, name, where, picked.Towards, picked.Pick) { Drive = drive };
}
