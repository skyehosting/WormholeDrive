using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>A small world with players' gates: Ann and her mate Cas are one faction, Ben and Dan are strangers.</summary>
internal sealed class GateWorld
{
    public const string Ann = "5021", Cas = "5022", Ben = "77", Dan = "78", AnnsDrive = "a1a1a1", FarDrive = "b2b2b2", Ship = "8d11e7", Base = "Red Harbour Market";
    public static readonly Vector3D Harbour = new(3e6, 0, 0), Outpost = new(3.6e6, 0, 0), Away = new(2.7e6, 0, 0);
    public static readonly WormholeConfig Settings = new();

    public PlacesFile File { get; private set; }
    public PlaceBook Book { get; private set; } = null!;
    public GoalBook Goals { get; private set; } = null!;
    public GateBook Gates { get; private set; } = null!;
    public GateSights Sights { get; private set; } = null!;
    public Aims Aims { get; private set; } = null!;
    public PlaceRows Rows { get; private set; } = null!;
    public double Now { get; set; } = 1000;
    public HashSet<string> Faction { get; } = [Ann, Cas];

    public GateWorld(string? saved = null)
    {
        File = PlacesFile.Read(saved)!;
        Begin();
    }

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
        Aims = new Aims(Goals, Book, () => new Dictionary<string, StationPlace>()) { Gates = Sights };
        Rows = new PlaceRows(Book, Goals, Aims, () => new Dictionary<string, StationPlace>(), p => p switch { Ann => "Ann", Ben => "Ben", _ => null });
    }

    public bool Together(string a, string b) => a == b || Faction.Contains(a) && Faction.Contains(b);

    /// <summary>One look at a drive on its station. Its place's id.</summary>
    public string See(string drive = AnnsDrive, GateState state = GateState.Open, Vector3D? at = null, string name = Base, string owner = Ann, string partner = "", double zone = 0)
    {
        Vector3D there = at ?? Harbour;
        Sights.See(new GateSeen(drive, name, owner, there, there + new Vector3D(0, 40, 0), zone, state == GateState.Open), state, partner);
        Sights.Surveyed = true;
        return Gates.IdOf(drive)!;
    }

    /// <summary>A gate that Ben found when he came by, under the owner's choice.</summary>
    public string FoundByBen(string found = GateMark.ByCode)
    {
        string id = See();
        Gates.Choose(id, found);
        Sights.ComesBy(Ben, id);
        return id;
    }

    public PlaceRow? Row(string player, string id, Vector3D? from = null, bool shut = false) => List(player, from, shut).SingleOrDefault(r => r.Id == id);

    /// <param name="shut">With the player's own gates that aren't open now.</param>
    public IReadOnlyList<PlaceRow> List(string player, Vector3D? from = null, bool shut = false) => Rows.For(player, Ship, from ?? Away, true, Settings, [], out _, shut: shut);

    public void Pass(double seconds)
    {
        Now += seconds;
        Sights.Pass(seconds);
        Book.Pass(seconds, new HashSet<string>(), 0);
    }
}
