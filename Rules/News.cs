using System.Text.Json;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A point in the world, exact, in a form that travels.</summary>
public readonly record struct Spot(double X, double Y, double Z)
{
    public static implicit operator Spot(Vector3D v) => new(v.X, v.Y, v.Z);
    public static implicit operator Vector3D(Spot s) => new(s.X, s.Y, s.Z);
}

/// <summary>
/// What the server tells the players' games. Times are ages in seconds, never clock times, so clocks needn't agree.
/// One message holds one kind of news; the rest of its fields are empty.
/// </summary>
public sealed record News
{
    /// <summary>Raised whenever a message changes shape, so mismatched plugins say so instead of misreading each other.</summary>
    public const int Version = 11;

    public int V { get; init; } = Version;
    public MouthNews? Mouth { get; init; }
    public MouthClosing? Closing { get; init; }
    public MouthTouched? Touched { get; init; }
    public MouthPassing? Passing { get; init; }
    public BoardingNews? Boarding { get; init; }
    public RideNews? Ride { get; init; }
    public StrikeNews? Strike { get; init; }
    public Notice? Notice { get; init; }
    public Hint? Hint { get; init; }
    public RulesNews? Rules { get; init; }
    public AlarmNews? Alarm { get; init; }
    public GateShown? Gate { get; init; }
    public PlacesNews? Places { get; init; }
    public PlaceChanges? PlaceChanges { get; init; }
    public WayNews? Way { get; init; }
    public SignatureNews? Signature { get; init; }
    public DriveLightNews? Light { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, Compact);
    public static News? Parse(string json) => JsonSerializer.Deserialize<News>(json, Compact);

    private static readonly JsonSerializerOptions Compact = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
}

/// <summary>Entrances are seen into from the side ships come from, exits from the side they come out on; station gates do both.</summary>
public enum MouthKind { Entrance, Exit, Gate }

/// <summary>A mouth stands here. Sent when it opens and to everyone who joins later.</summary>
/// <param name="Axis">The way ships go through it.</param>
/// <param name="ClosesAt">The age at which it starts to close; infinite for a gate that is held open.</param>
/// <param name="Seed">0..63: which way it tears open, so every player sees the same shape the server lets ships through.</param>
public sealed record MouthNews(long Id, Spot Centre, Spot Axis, double Radius, MouthKind Kind, double Age, double ClosesAt, int Seed = 0)
{
    /// <summary>The way out of the dark passage: red and orange all round.</summary>
    public bool Dark { get; init; }
    /// <summary>The lights of ships near it flicker and dim as it tears open (its drive's panel allows it).</summary>
    public bool Flicker { get; init; }
    /// <summary>
    /// How many seconds it takes to form. Null: as long as every other. A game older than 0.9.6 knows nothing of this, so <see cref="Age"/> and
    /// <see cref="ClosesAt"/> are told so much higher (<see cref="Ahead"/>) that there too it stands open at the right moment.
    /// </summary>
    public double? Opening { get; init; }

    /// <summary>By how many seconds the ages told of one that takes so long to form are ahead of its own.</summary>
    public static double Ahead(double? opening) => opening is { } takes ? MouthCycle.ShipOpeningSeconds - takes : 0;

    /// <summary>With its own ages, for a game that knows how long it takes.</summary>
    public MouthNews AsItIs() => this with { Age = Age - Ahead(Opening), ClosesAt = ClosesAt - Ahead(Opening) };
}

/// <param name="ClosesAt">Told ahead like the opening's own (<see cref="MouthNews.Opening"/>).</param>
public sealed record MouthClosing(long Id, double ClosesAt);

/// <summary>A ship's nose has just broken a mouth's surface, going in or coming out. At: the middle of the ship.</summary>
public sealed record MouthTouched(long Id, Spot At);

/// <summary>A ship is passing through a mouth, going in or coming out, or is wholly through (not <paramref name="On"/>). While one does, what is behind the opening is seen only through it.</summary>
public sealed record MouthPassing(long Id, bool On, bool Dark = false)
{
    /// <summary>Seconds until everyone's game takes it to be over, should it never hear so; and after which it is said again while it lasts.</summary>
    public const double Lasts = 90, Again = 30;
    /// <summary>It comes out of a station gate, the same way others go in there: until then it is hidden on the side they come from.</summary>
    public bool Out { get; init; }
}

/// <summary>
/// The ship the player is aboard is about to go in (or has turned away, when not <paramref name="On"/>). Sent a moment before
/// its nose reaches the opening, so the player's game can show the tunnel the instant their own eyes pass into it.
/// </summary>
/// <param name="HalfLength">From the middle of the ship to its nose, along the way it goes.</param>
/// <param name="Behind">The way it goes, when it goes in from behind: into the dark passage.</param>
public sealed record BoardingNews(long Mouth, double HalfLength, bool On, Spot? Behind = null);

/// <summary>Lightning in the dark passage: from the clouds to the ship. Sent to everyone in that tunnel.</summary>
public sealed record StrikeNews(Spot From, Spot At, double Force);

/// <summary>The ship has been taken in and rides its lane. Sent to everyone aboard, and again to whoever asks from inside.</summary>
/// <param name="Axis">Which way it travels.</param>
/// <param name="Entrance">The mouth it went in through, and <paramref name="Exit"/> the one it is bound for.</param>
/// <param name="From">The middle of the entrance, seen from the middle of the ship, as it was taken in.</param>
/// <param name="Ahead">How far ahead of the middle of the ship the exit will be as it comes out (see <see cref="Flight"/>).</param>
/// <param name="Radius">Of the entrance; <paramref name="ExitRadius"/> of the exit.</param>
public sealed record RideNews(long Id, int Lane, Spot Axis, long Entrance, long Exit, Spot From, double Ahead, double Radius, double ExitRadius,
    double SpeedIn, double SpeedOut, double Kilometres, double Seconds, double Age)
{
    /// <summary>The middle of everything that travels, seen from the leading ship in its own directions: from it the player's game knows where in the tunnel they are.</summary>
    public Spot Middle { get; init; }
    /// <summary>Through the dark passage.</summary>
    public bool Dark { get; init; }
    /// <summary>Where along its lane it starts: behind the ships that went in before it.</summary>
    public double Start { get; init; }
    /// <summary>
    /// Where on the way that all in this tunnel fly its trip begins, in the tunnel's radii, and which way that is (<see cref="SharedWay"/>). Since 0.13.6: a server
    /// older than that doesn't say, and then each ship has a way of its own, from 0 on, by the number of its trip.
    /// </summary>
    public double? Begins { get; init; }
    public int? Route { get; init; }
    /// <summary>Which way it flies (<see cref="TunnelRoute.WhatLies"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Way => (Route ?? (int)(Id & 15)) & 15;
    /// <summary>The player has crossed over to this ship inside the tunnel: their trip goes on, only its end is another.</summary>
    public bool Changed { get; init; }
    /// <summary>Its tunnel has been shut, and an opening forms for it alone, through which it comes out on the way (told with <see cref="Changed"/>).</summary>
    public bool Shut { get; init; }
    /// <summary>The number of a trip once it is bound for another end: another one, so that the players' games ease over to it, and the same way through the tunnel (<see cref="TunnelRoute"/>), which goes by its last four bits.</summary>
    public static long Again(long id) => id | 1L << 40;
    /// <summary>Someone on their own, without a ship.</summary>
    public bool Alone { get; init; }
    /// <summary>The server flies the ship through the tunnel itself (<see cref="TunnelFlight"/>): the view isn't turned as well.</summary>
    public bool Flies { get; init; }
    /// <summary>Where it will come out. The exit itself may not be open yet.</summary>
    public Spot? ExitAt { get; init; }
    /// <summary>Where across that exit (X) and up (Y) from its middle the ship comes out (<see cref="PlaceAcross"/>). Null: through the middle, as from a server older than 0.9.6.</summary>
    public Spot? Place { get; init; }
    /// <summary>Whether the pilot can leave early by holding the throttle.</summary>
    public bool Steers { get; init; } = true;
    /// <summary>The ship is too wide to pass a bridge: there are none in its tunnel.</summary>
    public bool Wide { get; init; }
    /// <summary>
    /// The ship is held steady in its lane (the ShipsSway setting off), and this is its course: the player's game sways and leans the tunnel
    /// round it by the same sums the server once flew it by (<see cref="Tilt"/>). Null where the ship sways itself, and from a server older than 0.8.23.
    /// </summary>
    public Course? Still { get; init; }
}

/// <summary>What the lights of a drive with a model of our own show. Sent when that changes, and again and again for whoever comes near.</summary>
/// <param name="At">Where it is, and <paramref name="InGrid"/> its place in the grid it is built into: by that its own is told from any other in every game.</param>
public sealed record DriveLightNews(string Drive, Spot At, Spot InGrid, Lamp Lamp, int Full, int Km)
{
    /// <summary>Seconds after which it is said again, and after which a game that hears nothing more turns the lights off.</summary>
    public const double Again = 5, Lasts = 16;

    /// <summary>Its class. Null: from a server older than 0.10.0.</summary>
    public DriveSize? Size { get; init; }
}

/// <summary>A drive's core is running away, and where it is. Sent again and again while it does; <paramref name="Left"/> null: it is over.</summary>
public sealed record AlarmNews(string Drive, Spot At, double? Left)
{
    /// <summary>Which alarm it has (AlarmSounds).</summary>
    public string? Sound { get; init; }
}

/// <summary>Where a station's gate would stand, to draw as a hologram for a while.</summary>
public sealed record GateShown(string Drive, Spot From, Spot Centre, Spot Axis, double Radius, double Seconds);

/// <summary>A wormhole that opened, or a call for help, for the player's HUD. Only what this very player has noticed. Since 0.9.4; an older game passes over it.</summary>
/// <param name="Own">It belongs to their own faction.</param>
/// <param name="Left">Seconds it shows. 0: it is taken down.</param>
public sealed record SignatureNews(string Id, string Name, bool Own, Spot At, double Left)
{
    /// <summary>Older ones that it takes the place of.</summary>
    public string[]? Instead { get; init; }
}

public enum Tone { Info, Refused }

public sealed record Notice(string Title, string Text, Tone Tone)
{
    /// <summary>A sound of the game's own that goes with it. Games older than 0.9.2 show it without.</summary>
    public string? Sound { get; init; }
}

/// <summary>A notice the player's own settings have a say in. Since 0.9.0; an older game passes over it.</summary>
/// <param name="Kind">Which setting: <see cref="Entry"/> or <see cref="Crew"/>.</param>
public sealed record Hint(string Kind, string Title, string Text)
{
    /// <summary>Flying up to an entrance.</summary>
    public const string Entry = "entry";
    /// <summary>In the tunnel of one's own drive: shown on the first few trips only.</summary>
    public const string Crew = "crew";
    public const int CrewTimes = 3;
}

/// <summary>The server's rules a player's game needs, sent when it joins.</summary>
public sealed record RulesNews(bool ReplaceFastTravel)
{
    /// <summary>What the drives cost on this server.</summary>
    public Recipes? Recipes { get; init; }
    /// <summary>Whoever goes through an opening touches nothing behind it on this server. One older than 0.8.13 doesn't say so: there rock is solid, and has to be seen.</summary>
    public bool Untouched { get; init; }
    /// <summary>How much of the web the tunnel is a strand of on this server, 0 to 2 (0: none; TunnelRoute.Web). One older than 0.8.27 doesn't say: the player's own counts.</summary>
    public float? Web { get; init; }
    /// <summary>How the tunnel looks on this server, Classic or Citizen (TunnelRoute). One older than 0.8.28 doesn't say: Classic.</summary>
    public string? Style { get; init; }
    /// <summary>What this server can be asked for (<see cref="ServerWords"/>). One older than 0.9.0 doesn't say so, and can't be asked for anything.</summary>
    public string[]? Knows { get; init; }
    /// <summary>The stations that have a gate of the server's own between them (<see cref="FastTravelRule"/>). Null: it stands none, or is older than 0.10.0.</summary>
    public GateLink[]? Gated { get; init; }
    /// <summary>The server's version (<see cref="VersionNotes"/>). One older than 0.10.0 doesn't say.</summary>
    public string? Plugin { get; init; }
    /// <summary>Whether whoever flies in from behind comes into the dark passage (DarkPassage). One older than 0.13.11 doesn't say: taken to be so, as it comes.</summary>
    public bool? Backs { get; init; }
}
