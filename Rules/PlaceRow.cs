namespace WormholeDrive.Rules;

/// <summary>One place in a player's list, worded by the server. The player's game only puts it in its place and draws it.</summary>
/// <param name="Name">What this player calls it.</param>
/// <param name="Sub">What it is, and what is to be known before flying there.</param>
public sealed record PlaceRow(string Id, string Name, string Sub)
{
    /// <summary>How far along the way there, roughly (<see cref="RoughKm"/>). Null: nobody can say (in a tunnel, or no way leads there).</summary>
    public double? Km { get; init; }
    /// <summary>Why it can't be picked. Null: it can.</summary>
    public string? Why { get; init; }
    public bool Star { get; init; }
    /// <summary>It stands in this player's own list: they can star, rename and forget it. (Else it is where the ship came from, or what somebody else picked.)</summary>
    public bool Own { get; init; }
    /// <summary>The player set it: forgotten, it is gone for good.</summary>
    public bool Point { get; init; }
    /// <summary>Too far for one jump, but one can be made towards it.</summary>
    public bool Towards { get; init; }
    /// <summary>It is a signature, and this its number: the higher, the newer. It can be forgotten, but not named or starred.</summary>
    public long? Heard { get; init; }
    /// <summary>A station of the player's own or their faction's with a wormhole open at it. Null: it is none, or none is open there.</summary>
    public bool? Open { get; init; }
    /// <summary>A signature whose wormhole has closed: only its trace is left. Null: it stands open.</summary>
    public bool? Shut { get; init; }
    /// <summary>A signature that is no wormhole, but where somebody dropped out of a tunnel, or calls for help.</summary>
    public bool? Fell { get; init; }
    /// <summary>The way to a signature may be shown.</summary>
    public bool Shows { get; init; }
    /// <summary>Whether the player's faction sees it too. Null: it can't be shared.</summary>
    public bool? Shared { get; init; }
    /// <summary>It is somebody else's, who shares it: this player can star and name it for themselves, and no more.</summary>
    public bool? Theirs { get; init; }
    /// <summary>A signature that this player can tell their faction of.</summary>
    public bool? Tells { get; init; }
    /// <summary>It can be passed on to another player.</summary>
    public bool? Gives { get; init; }
    /// <summary>Somebody holds it out to this player, who can take it or not.</summary>
    public bool? Offer { get; init; }
    /// <summary>One of the player's own GPS entries.</summary>
    public bool? Gps { get; init; }
}

/// <summary>What stands round the list, for one drive.</summary>
/// <param name="Goal">The id of what is picked; null: straight ahead.</param>
public sealed record PlacesHead(string? Goal)
{
    /// <summary>Why nothing can be picked here at all: a station's drive, or a server that allows it to no ship. Null: it can.</summary>
    public string? Only { get; init; }
    /// <summary>Whether this ship finds stations, and why not.</summary>
    public string? Antenna { get; init; }
    /// <summary>What to do about it that this player knows no place yet. Null: they do.</summary>
    public string? Empty { get; init; }
    /// <summary>What stands under "Open wormholes" while there are none. Null: they aren't to be found here at all.</summary>
    public string? NoWormholes { get; init; }
    /// <summary>What stands under the player's own GPS entries while there are none. Null: ships aren't flown to those here.</summary>
    public string? NoGps { get; init; }
    /// <summary>Whether this player may set points.</summary>
    public bool Marks { get; init; }
    /// <summary>Who can find this station's gate. Null: this player has no say in that.</summary>
    public GateFinds? Finds { get; init; }
    /// <summary>So many places more than are sent.</summary>
    public int More { get; init; }
    /// <summary>Whether this player may call for help, or does.</summary>
    public HelpState Help { get; init; }
}

/// <summary>A player's whole list, as they open a drive's panel.</summary>
/// <param name="Round">Its number: what is told of it later says which list it means.</param>
/// <param name="Drive">The drive it was asked for at (GateId).</param>
public sealed record PlacesNews(int Round, string Drive, PlacesHead Head, IReadOnlyList<PlaceRow> Rows);

/// <summary>What has changed in a list since it was last sent.</summary>
public sealed record PlaceChanges(int Round)
{
    public PlacesHead? Head { get; init; }
    /// <summary>New ones, and those that read otherwise now.</summary>
    public IReadOnlyList<PlaceRow>? Rows { get; init; }
    public IReadOnlyList<string>? Gone { get; init; }
    /// <summary>Distances that have changed: pairs of a row's number (they are counted as they come, from 0) and kilometres.</summary>
    public IReadOnlyList<double[]>? Km { get; init; }
}

/// <summary>Shows a player where a place is, on their own screen only.</summary>
/// <param name="At">Null: it isn't shown any more, or can't be.</param>
public sealed record WayNews(string Id, string Name, Spot? At)
{
    /// <summary>It goes by itself after so long. Null: when the player says so, or gets there.</summary>
    public double? Seconds { get; init; }
}
