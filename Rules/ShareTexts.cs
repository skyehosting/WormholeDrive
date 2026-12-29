namespace WormholeDrive.Rules;

/// <summary>What players read about places and signatures that go from one to another.</summary>
public static class ShareTexts
{
    /// <summary>Behind what a place is, in the list of whoever shares it.</summary>
    public const string Shared = "shared with your faction";
    /// <summary>Before what a place is, in the others' lists.</summary>
    public static string From(IEnumerable<string> names) => $"from {string.Join(" and ", names)}";
    public static string IsShared(string name, bool mates) => mates ? $"{name} is shared with your faction." : $"{name} is shared, but nobody is in your faction yet.";
    public static readonly string SharesEnough = $"You share {SharedPlaces.Most} places. Stop sharing one of them first.";
    public static string IsNotShared(string name) => $"{name} is no longer shared.";
    public static string Told(string name, int people) => people switch
    {
        0 => "Nobody of your faction is in the game who doesn't know it yet.",
        1 => $"You have told one of your faction: {name}.",
        _ => $"You have told {people:N0} of your faction: {name}.",
    };
    /// <summary>For whoever is told.</summary>
    public static string Tells(string who, string name) => $"{who} tells your faction: {name}. It is in your wormhole generator's list.";
    /// <summary>Why a place that is only offered can't be picked.</summary>
    public const string TakeFirst = "take it to fly there";
    public static string Offered(string name, string to) => $"{name} is offered to {to}. They can take it in their wormhole generator's list, for a day.";
    /// <summary>For whoever is offered it.</summary>
    public static string Offers(string who, string name) => $"{who} offers you a place: {name}. Take it in your wormhole generator's list.";
    public static string NotTheirs(string to) => $"Only its owner's faction may find that gate, and {to} isn't in it.";
    public static string TooMany(string to) => $"{to} has enough offers for now. Try again later.";
    public static string LeftAlone(string to) => $"{to} doesn't want places from you at the moment.";
    public static string Taken(string name) => $"{name} is in your list now.";
    /// <summary>For a name that is nobody's: who there is to choose from.</summary>
    public static string Nobody(string typed, IReadOnlyCollection<string> there) => there.Count == 0 ? "Nobody else is in the game. Pass it on when they are."
        : $"{(typed.Length == 0 ? "Who is to have it?" : $"Nobody called {typed} is in the game.")} There {(there.Count == 1 ? "is" : "are")}: {Some(there)}.";
    public static string Several(IReadOnlyCollection<string> they) => they.Distinct().Count() == 1
        ? $"{they.Count} players in the game are called {they.First()}, so it can't be told which one you mean." : $"Which one? {Some(they)}.";
    private static string Some(IReadOnlyCollection<string> names) => string.Join(", ", names.Take(8)) + (names.Count > 8 ? $" and {names.Count - 8} more" : "");
    /// <summary>For the crew of a drive that was set to go there.</summary>
    public static string Ended(string name) => PlaceTexts.Capital($"{name} isn't shared any more. Pick another place.");
    public const string EndedWhy = "not shared any more";
    /// <summary>For somebody who still has the panel of a drive open that they may not use any more.</summary>
    public static string NotAnyMore(string drive) => $"{drive} isn't shared with you any more.";
    /// <summary>For somebody who has gone over to another faction.</summary>
    public static string OtherFaction(int places) => $"You are among other people in your faction now: {PlaceTexts.Count(places, "place")} you shared with the ones before {(places == 1 ? "is" : "are")} no longer shared.";
}
