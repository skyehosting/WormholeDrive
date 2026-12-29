using System.Text.Json;
using System.Text.Json.Serialization;

namespace WormholeDrive.Rules;

/// <summary>A place a player marked.</summary>
public sealed record SetPoint(string Id, string Name, Spot At)
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; init; }
}

/// <summary>What one player knows. <paramref name="Known"/> and the rest go by the places' ids: "s:Vallation Station", "p:41".</summary>
public sealed class PlayerPlaces
{
    /// <summary>Stations flown past, the oldest first.</summary>
    public List<string> Known { get; set; } = [];
    /// <summary>All that were ever found: forgotten and found again is no discovery.</summary>
    public List<string> Met { get; set; } = [];
    public List<SetPoint> Points { get; set; } = [];
    /// <summary>What this player calls places that have a name of their own.</summary>
    public Dictionary<string, string> Names { get; set; } = [];
    public List<string> Stars { get; set; } = [];
    /// <summary>Forgotten while still near: they come back only to somebody who has been away from them.</summary>
    public List<string> Near { get; set; } = [];
    /// <summary>Seconds this world has run since the player was last here.</summary>
    public double Away { get; set; }
    /// <summary>Gates of their own or of their faction that they have forgotten: those stand in a list without having been found.</summary>
    public List<string> Hidden { get; set; } = [];
    /// <summary>Places of their list that their faction sees too (<see cref="SharedPlaces"/>).</summary>
    public List<string> Shared { get; set; } = [];
    /// <summary>Who was in their faction as that was last looked at. Kept only while they share something.</summary>
    public List<string> Mates { get; set; } = [];
    /// <summary>Places that others hold out to them, and they haven't taken yet.</summary>
    public List<PlaceOffer> Offers { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>Where one drive goes next, and where its ship came from.</summary>
public sealed class DriveGoal
{
    /// <summary>The place's id; null: straight ahead.</summary>
    public string? Goal { get; set; }
    /// <summary>As whoever picked it calls it.</summary>
    public string Name { get; set; } = "";
    /// <summary>The number of this pick: a wormhole uses up only the one it was opened for.</summary>
    public long Pick { get; set; }
    /// <summary>The player who picked it.</summary>
    public string By { get; set; } = "";
    /// <summary>Picked with "One jump towards it": as far as it takes, jump by jump.</summary>
    public bool Towards { get; set; }
    /// <summary>Where the ship last went into a tunnel.</summary>
    public Spot? Back { get; set; }
    /// <summary>For the way back: where that led as it was picked. (Flying there, the ship goes into a tunnel again.)</summary>
    public Spot? At { get; set; }
    /// <summary>Whoever picked it had it from this player, who shares it. Null: it was in their own list.</summary>
    public string? From { get; set; }
    /// <summary>The favourite that a hotbar picked last: the round goes on from there, also after the ship has arrived.</summary>
    public string? Round { get; set; }
    /// <summary>Seconds this world has run without the drive being seen.</summary>
    public double Gone { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>What was seen of a station when it was last loaded: the middle its gates stand round, and how far its safe zone reaches.</summary>
public sealed record StationMark(Spot Middle, double Zone)
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; init; }
}

/// <summary>
/// Everybody's places, as they lie in the world's save. What a newer version of the plugin put in and this one doesn't know is kept
/// and written again, so that going back a version loses nothing.
/// </summary>
public sealed class PlacesFile
{
    private static readonly JsonSerializerOptions Format = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true,
    };

    public int Version { get; set; } = 1;
    public long NextPoint { get; set; } = 1;
    public long NextPick { get; set; } = 1;
    public long NextOffer { get; set; } = 1;
    public Dictionary<string, PlayerPlaces> Players { get; set; } = [];
    /// <summary>Gates on players' stations, by a number of their own.</summary>
    public Dictionary<string, GateMark> Gates { get; set; } = [];
    public Dictionary<string, DriveGoal> Drives { get; set; } = [];
    public Dictionary<string, StationMark> Stations { get; set; } = [];
    public SignatureShelf Signatures { get; set; } = new();
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    public string Write() => JsonSerializer.Serialize(this, Format);

    /// <summary>One player's part of it, in one line.</summary>
    internal static string Line(PlayerPlaces own) => JsonSerializer.Serialize(own, new JsonSerializerOptions(Format) { WriteIndented = false });

    /// <summary>Null if it can't be read. An empty text is an empty list: the save was made by a version without one.</summary>
    public static PlacesFile? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new PlacesFile();
        try
        {
            return JsonSerializer.Deserialize<PlacesFile>(json, Format)?.Whole();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Parts that are missing or make no sense, in a file somebody had their hands in, cost themselves only.</summary>
    private PlacesFile Whole()
    {
        Gates = Some(Gates);
        foreach ((string id, GateMark gate) in Gates.ToList())
        {
            (gate.Drive, gate.Name, gate.Code, gate.Owner) = (SavedName.Read(gate.Drive).Id, PlaceBook.Clean(gate.Name), PlaceBook.Clean(gate.Code), gate.Owner ?? "");
            (gate.Found, gate.GoneFor, gate.ClosedFor) = (GateMark.IsChoice(gate.Found) ? gate.Found : GateMark.ByCode, Seconds(gate.GoneFor), Seconds(gate.ClosedFor));
            if (!Real(gate.At) || !Real(gate.Middle) || !(gate.Zone >= 0 && gate.Zone < 1e5))
                Gates.Remove(id);
        }
        Players = Some(Players);
        // (A version up to 0.13.13 that was given a world of a later one goes by the whole name a drive is saved under, and may have noted it anew under that.)
        Drives = Some(Drives).GroupBy(d => SavedName.Read(d.Key).Id).ToDictionary(d => d.Key, d => d.MinBy(one => one.Value.Gone).Value);
        Stations = Some(Stations);
        Signatures = (Signatures ?? new SignatureShelf()).Whole();
        foreach (PlayerPlaces player in Players.Values)
        {
            player.Known = Ids(player.Known);
            player.Met = Ids(player.Met);
            player.Stars = Ids(player.Stars);
            player.Near = Ids(player.Near);
            player.Hidden = Ids(player.Hidden);
            player.Shared = Ids(player.Shared);
            player.Mates = Ids(player.Mates);
            player.Offers = (player.Offers ?? []).Where(o => o is { Id.Length: > 0, Place.Length: > 0, From: not null } && Real(o.At) && double.IsFinite(o.Left)).DistinctBy(o => o.Id).Select(o => o with { Name = PlaceBook.Clean(o.Name) is { Length: > 0 } name ? name : "Point" }).ToList();
            player.Names = (player.Names ?? []).Where(n => PlaceBook.Clean(n.Value).Length > 0).ToDictionary(n => n.Key, n => PlaceBook.Clean(n.Value));
            player.Points = (player.Points ?? []).Where(p => p is { Id.Length: > 0 } && Real(p.At)).DistinctBy(p => p.Id).Select(p => p with { Name = PlaceBook.Clean(p.Name) is { Length: > 0 } name ? name : "Point" }).ToList();
            player.Away = Seconds(player.Away);
        }
        foreach (DriveGoal drive in Drives.Values)
        {
            (drive.Name, drive.By, drive.Gone) = (PlaceBook.Clean(drive.Name), drive.By ?? "", Seconds(drive.Gone));
            if (drive.Back is { } back && !Real(back))
                drive.Back = null;
            if (drive.At is { } at && !Real(at))
                drive.At = null;
        }
        foreach (string bad in Stations.Where(s => !Real(s.Value.Middle) || !(s.Value.Zone >= 0 && s.Value.Zone < 1e5)).Select(s => s.Key).ToList())
            Stations.Remove(bad);
        // (Numbers are never given twice, whatever the file says.)
        NextPoint = Math.Max(NextPoint, 1 + Players.Values.SelectMany(p => p.Points).Select(p => p.Id.StartsWith("p:") && long.TryParse(p.Id[2..], out long id) ? id : 0).DefaultIfEmpty(0).Max());
        NextOffer = Math.Max(NextOffer, 1 + Players.Values.SelectMany(p => p.Offers).Select(o => o.Id.StartsWith(PlaceOffers.Offer) && long.TryParse(o.Id[2..], out long id) ? id : 0).DefaultIfEmpty(0).Max());
        NextPick = Math.Max(NextPick, 1 + Drives.Values.Select(d => d.Pick).DefaultIfEmpty(0).Max());
        return this;
    }

    private static Dictionary<string, T> Some<T>(Dictionary<string, T>? all) where T : class => (all ?? []).Where(p => p.Value != null).ToDictionary(p => p.Key, p => p.Value);
    private static List<string> Ids(List<string>? ids) => (ids ?? []).Where(i => !string.IsNullOrEmpty(i)).Distinct().ToList();
    private static bool Real(Spot at) => Math.Abs(at.X) < 1e12 && Math.Abs(at.Y) < 1e12 && Math.Abs(at.Z) < 1e12; // (a thousand times as far as anything in the game)
    private static double Seconds(double value) => double.IsFinite(value) ? Math.Max(0, value) : 0;
}
