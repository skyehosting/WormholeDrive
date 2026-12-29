using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>A small world for what goes from one player to another: Ann, Ben and Cas are in one faction, Dan is in another, Eve in none.</summary>
internal sealed class ShareWorld
{
    public const string Ann = "5021", Ben = "77", Cas = "5022", Dan = "78", Eve = "79", Ship = "8d11e7", Vallation = "s:Vallation Station";
    public static readonly Vector3D Here = new(1e6, 0, 0);
    private static readonly Dictionary<string, string> Names = new() { [Ann] = "Ann", [Ben] = "Ben", [Cas] = "Cas", [Dan] = "Dan", [Eve] = "Eve" };

    public PlacesFile File { get; private set; } = new();
    public PlaceBook Book { get; private set; } = null!;
    public GoalBook Goals { get; private set; } = null!;
    public SharedPlaces Shares { get; private set; } = null!;
    public PlaceOffers Offers { get; private set; } = null!;
    public GateBook Gates { get; private set; } = null!;
    public GateSights Sights { get; private set; } = null!;
    public Aims Aims { get; private set; } = null!;
    public PlaceRows Rows { get; private set; } = null!;
    public WormholeConfig Rules { get; set; } = new();
    public Dictionary<string, string> Faction { get; } = new() { [Ann] = "Red", [Ben] = "Red", [Cas] = "Red", [Dan] = "Blue" };
    public Dictionary<string, StationPlace> Stations { get; } = SurvivalWorld.Stations.Select(s => new StationPlace(s.Key, s.Value, 200, [], false)).ToDictionary(s => s.Id);
    public List<(string Player, int Many)> Ended { get; } = [];
    public double Now { get; set; } = 1000;
    /// <summary>The players' own GPS entries, as the game keeps them.</summary>
    public Dictionary<string, List<GpsEntry>> Gps { get; } = [];
    public int GpsRead { get; private set; }

    public ShareWorld() => Begin();

    /// <summary>The server is started again with what it saved.</summary>
    public void Restart()
    {
        File = PlacesFile.Read(File.Write())!;
        Begin();
    }

    private void Begin()
    {
        (Book, Goals, Gates) = (new PlaceBook(File), new GoalBook(File), new GateBook(File, new Random(7), Together));
        Sights = new GateSights(Gates, Book, Together, () => Now);
        Book.Given = Sights.Given;
        Shares = new SharedPlaces(File, Book, () => Rules, Together, () => Names.Keys) { MayKnow = (player, id) => !Aims.IsGate(id) || Sights.MayKnow(player, id) };
        Offers = new PlaceOffers(File, Book, () => Rules, () => Now) { MayKnow = Shares.MayKnow };
        Shares.Ended += (player, many) => Ended.Add((player, many));
        Aims = new Aims(Goals, Book, () => Stations) { Gates = Sights, Shares = Shares, Gps = new GpsGoals(ReadGps, () => Rules, () => Now) };
        Rows = new PlaceRows(Book, Goals, Aims, () => Stations, Names.GetValueOrDefault) { Offers = Offers };
    }

    private IReadOnlyList<GpsEntry> ReadGps(string player)
    {
        GpsRead++;
        return Gps.GetValueOrDefault(player) ?? [];
    }

    public bool Together(string a, string b) => a == b || Faction.TryGetValue(a, out string? one) && Faction.TryGetValue(b, out string? other) && one == other;

    /// <summary>A gate of a player's, open to whom they choose, as it is seen on its station.</summary>
    public string Gate(string owner, string found, string name = "Dans Den")
    {
        Sights.See(new GateSeen("d1", name, owner, new(5e6, 0, 0), new(5e6, 0, 0), 0, true), GateState.Open, "");
        Sights.Surveyed = true;
        string id = Gates.IdOf("d1")!;
        Gates.Choose(id, found);
        return id;
    }

    /// <summary>So many seconds go by.</summary>
    public void Pass(double seconds)
    {
        Now += seconds;
        Offers.Pass(seconds, id => Aims.IsGate(id) ? Gates.Of(id) != null : Stations.ContainsKey(id));
    }

    /// <summary>A point of a player's, shared with their faction.</summary>
    public string SharedPoint(string player = Ann, string name = "Home")
    {
        string id = Point(player, name);
        Shares.Toggle(player, id);
        return id;
    }

    public string Point(string player = Ann, string name = "Home") => Book.Mark(player, new Vector3D(5e6, 0, 0), name, 1000)!.Id;

    public IReadOnlyList<PlaceRow> List(string player) => Rows.For(player, Ship, Here, true, Rules, [], out _);
    public PlaceRow? Row(string player, string id) => List(player).SingleOrDefault(r => r.Id == id);

    /// <summary>What a player's drive is set to, as the panel does it.</summary>
    public void Pick(string player, string id)
    {
        FoundPlace place = Aims.Find(player, id)!.Value;
        Goals.Pick(Ship, id, Aims.Openly(player, id, place.Name), player, false, place.From);
    }
}
