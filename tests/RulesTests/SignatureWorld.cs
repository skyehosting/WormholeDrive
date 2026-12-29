using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>A small world for signatures: ships with a drive, an antenna and people aboard, and the plugin's own rules in between.</summary>
internal sealed class SignatureWorld
{
    internal sealed class Ship(string drive, string owner, Vector3D at, double reachKm = 2000)
    {
        public string Drive => drive;
        public string Owner => owner;
        public Vector3D At { get; set; } = at;
        public double ReachKm => reachKm;
        public bool On { get; set; } = true;
        public bool Antenna { get; set; } = true;
        public List<string> Aboard { get; } = [owner];
        public Whose Whose => new(drive, owner, $"Ship of {owner}");
    }

    private readonly Ears<Ship> _ears = new();
    private long _mouths = 1;

    public WormholeConfig Rules { get; set; } = new();
    public SignatureShelf Shelf { get; private set; }
    public SignatureWatch Watch { get; private set; }
    public List<Ship> Ships { get; } = [];
    public HashSet<string> Here { get; } = [];
    public HashSet<long> Standing { get; } = [];
    public Dictionary<string, string> Faction { get; } = [];
    /// <summary>What went to each player's HUD.</summary>
    public List<(string Player, SignatureNews News)> Huds { get; } = [];
    public List<Faded> Faded { get; } = [];
    public int AntennasAsked { get; private set; }

    public SignatureWorld() => (Shelf, Watch) = Make(new SignatureShelf());

    /// <summary>The server is stopped and started: only what the save held is left.</summary>
    public void Restart()
    {
        Watch.Age(Here);
        Standing.Clear();
        (Shelf, Watch) = Make(PlacesFile.Read(new PlacesFile { Signatures = Shelf }.Write())!.Signatures);
    }

    private (SignatureShelf, SignatureWatch) Make(SignatureShelf shelf)
    {
        var watch = new SignatureWatch(shelf, () => Rules, (a, b) => a == b || Faction.TryGetValue(a, out string? one) && Faction.TryGetValue(b, out string? other) && one == other, new Random(3));
        watch.Listen += opening => _ears.Ask(opening, Ships.ToList());
        watch.Show += (player, news) =>
        {
            if (Here.Contains(player))
                Huds.Add((player, news));
        };
        watch.Faded += Faded.Add;
        return (shelf, watch);
    }

    public Ship Add(string player, double km, double reachKm = 2000)
    {
        var ship = new Ship($"drive of {player}", player, new Vector3D(km * 1000, 0, 0), reachKm);
        Ships.Add(ship);
        Here.Add(player);
        return ship;
    }

    /// <summary>A ship opens a wormhole where it is, so many kilometres ahead.</summary>
    public (long In, long Out) Open(Ship ship, double km, double metres = 50)
    {
        (long entrance, long exit) = (_mouths++, _mouths++);
        Standing.UnionWith([entrance, exit]);
        Watch.Entrance(entrance, ship.Whose, ship.At, metres, exit, ship.At + new Vector3D(km * 1000, 0, 0), ship.Aboard);
        return (entrance, exit);
    }

    public void Tick()
    {
        foreach ((OpeningMark opening, Ship ship) in _ears.Turn())
            if (Ear.Hears(ship.On, ship.ReachKm, ship.At, opening.At, () => { AntennasAsked++; return ship.Antenna; }))
                Watch.Noticed(opening, ship.Aboard);
    }

    /// <summary>So many seconds go by, one after the other.</summary>
    public void Run(double seconds)
    {
        while (!_ears.Idle)
            Tick();
        for (double left = seconds; left > 0; left -= 1)
            Watch.Pass(Math.Min(1, left), Here, Standing);
        while (!_ears.Idle)
            Tick();
    }

    public List<string> List(string player) => Watch.Book.KnownBy(player).Select(k => Watch.NameFor(k, player)).ToList();
    public string Code => Watch.Book.All.MaxBy(t => t.Newest)!.Code;
}
