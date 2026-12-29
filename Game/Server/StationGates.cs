using Keen.Game2.Simulation.GameSystems.Colonization;
using Keen.Game2.Simulation.GameSystems.FastTravel;
using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Stands wormhole gates between stations by the game's own fast-travel network, when the server asks for them. Each station's
/// fast-travel field (the icon on the colonisation map, present whether or not a station drive is built) becomes a gate at the
/// station's force field, facing the station, on the side the station it leads to lies. Only the links the fast-travel system
/// itself lists are stood, so a gate never skips a sector. The gates have no drive and cost nothing.
/// </summary>
internal sealed class StationGates(Session session, Func<WormholeConfig> config, Planets planets)
{
    private const double LookAgain = 5;       // seconds between checks that the network still matches the world
    private const double Shrinks = 11;        // seconds until a gate that was closed has finished shrinking away

    /// <summary>Opens one standing gate and gives back its id; null if it couldn't be placed.</summary>
    public Func<(Vector3D Centre, Vector3D Axis), (Vector3D Centre, Vector3D Axis), double, double, long?> Open { get; set; } = (_, _, _, _) => null;
    /// <summary>Closes a gate this stood, and says why.</summary>
    public Action<long, string> Close { get; set; } = (_, _) => { };
    /// <summary>The links that have a gate now (one that was blown up and comes back counts); null while the network is off.</summary>
    public Action<IReadOnlyCollection<GateLink>?> Serves { get; set; } = _ => { };
    /// <summary>Whether somebody is in a gate, or on their way in.</summary>
    public Func<long, bool> InUse { get; set; } = _ => false;
    /// <summary>A station as it was when it was last loaded; null: nobody has been there yet.</summary>
    public Func<string, StationMark?> LastSeen { get; set; } = _ => null;
    /// <summary>A line for the server's own log (the one an admin can read).</summary>
    public Action<string> Announce { get; set; } = _ => { };

    private readonly Dictionary<GateLink, long> _standing = new();
    private readonly Dictionary<GateLink, double> _waitUntil = new();
    private readonly Dictionary<GateLink, (GateSpot A, GateSpot B)> _places = new();
    private double _checkedAt = double.NegativeInfinity;
    private string _said = "";

    /// <summary>Once in a while: builds the network the rules call for, or clears it when the setting is off.</summary>
    public void Tick(double now)
    {
        if (now - _checkedAt < LookAgain && _checkedAt > double.NegativeInfinity)
            return;
        _checkedAt = now;
        if (!config().StationGateNetwork)
        {
            if (_standing.Count > 0 || _said.Length > 0)
                Say("Station gate network: off.");
            ClearAll();
            Tell(null);
            return;
        }
        Reconcile(Wanted());
        Tell(_places.Keys.ToHashSet());
    }

    private HashSet<GateLink>? _told;

    private void Tell(HashSet<GateLink>? links)
    {
        if (links == null ? _told == null : _told?.SetEquals(links) == true)
            return;
        Serves(_told = links);
    }

    public void ClearAll()
    {
        foreach (long id in _standing.Values)
            Close(id, "The station gate network was turned off.");
        _standing.Clear();
        _places.Clear();
    }

    /// <summary>One end of a gate: at which station, to which one it leads, and whether it stands now (else a warhead has collapsed it, and it is built again).</summary>
    public readonly record struct End(string Station, string To, Vector3D Centre, Vector3D Middle, bool Stands);

    /// <summary>Both ends of every gate of the network.</summary>
    public IEnumerable<End> Ends() => _places.SelectMany(p => new[]
    {
        new End(p.Key.FieldA, p.Key.FieldB, p.Value.A.Centre, p.Value.A.Middle, _standing.ContainsKey(p.Key)),
        new End(p.Key.FieldB, p.Key.FieldA, p.Value.B.Centre, p.Value.B.Middle, _standing.ContainsKey(p.Key)),
    });

    private readonly record struct Field(string Name, Vector3D At);
    private double Radius => Math.Max(5, config().StationGateMetres / 2);

    /// <summary>The gates the world calls for now, with where each end stands.</summary>
    private Dictionary<GateLink, (GateSpot A, GateSpot B)> Wanted()
    {
        FastTravelSessionComponent? ft = session.TryGet<FastTravelServerSessionComponent>() ?? session.TryGet<FastTravelSessionComponent>();
        if (ft == null)
        {
            Say("Station gate network: the game's fast-travel system isn't available on this server.");
            return [];
        }

        var shields = new List<(Vector3D Centre, double Radius)>();
        foreach (Entity e in session.GetEntitiesOfType<SafeZoneComponent>())
            if (!e.Gone() && e.Get<SafeZoneComponent>() is { } zone && zone.WorldArea.Radius > 1)
                shields.Add((zone.WorldArea.Center, zone.WorldArea.Radius));

        SectorsSessionComponent? sectors = session.TryGet<SectorsSessionComponent>();
        var fields = new Dictionary<string, Field>(StringComparer.OrdinalIgnoreCase);
        var ids = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var destinations = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        var sectorOf = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);        // field -> its sector
        var adjacent = new Dictionary<string, HashSet<Guid>>(StringComparer.OrdinalIgnoreCase); // field -> neighbouring sectors
        foreach (FastTravelFieldComponent field in ft.Fields)
            if (field is { Name: { Length: > 0 } name } && !field.Entity.Gone() && field.Entity.Data.TryGet<WorldTransform>(out WorldTransform at))
            {
                fields[name] = new Field(name, at.Position);
                ids[name] = Guid.NewGuid();
                destinations[name] = field.Destinations.ToList();
                SectorComponent? sc = sectors?.TryGetSectorAt(at.Position);
                sectorOf[name] = sc?.Id ?? Guid.Empty;
                adjacent[name] = sc == null ? new HashSet<Guid>() : sc.ConnectedSectors.Where(s => s != null).Select(s => s.Id).ToHashSet();
            }

        // A gate is allowed only to a station in a DIFFERENT, NEIGHBOURING sector, so it can't skip a sector or join a station
        // to another in its own sector. Without sector info, keep every fast-travel link.
        bool Allowed(string a, string b) => sectors == null
            || (sectorOf[a] != Guid.Empty && sectorOf[b] != Guid.Empty && sectorOf[a] != sectorOf[b] && adjacent[a].Contains(sectorOf[b]));

        // Reuse the planner: one gate per allowed pair, each pair once.
        var infos = new List<SectorInfo>();
        foreach ((string name, _) in fields)
            infos.Add(new SectorInfo(ids[name], name, destinations[name], destinations[name].Where(d => fields.ContainsKey(d) && Allowed(name, d)).Select(d => ids[d]).ToList()));

        var wanted = new Dictionary<GateLink, (GateSpot, GateSpot)>();
        foreach (GateLink link in SectorGates.Plan(infos))
            if (fields.TryGetValue(link.FieldA, out Field a) && fields.TryGetValue(link.FieldB, out Field b))
                wanted[link] = (Anchor(a, b.At, shields), Anchor(b, a.At, shields));
        IReadOnlyList<PlanetReach> reach = planets.All(_checkedAt);
        int heavy = wanted.Where(w => w.Value.Item1.InGravity(Radius, reach) || w.Value.Item2.InGravity(Radius, reach)).ToList().Count(w => wanted.Remove(w.Key));

        Say($"Station gate network: {fields.Count} fast-travel fields{(sectors == null ? " (no sector info; linking all)" : "")}, {wanted.Count} gates (neighbouring sectors only){(heavy > 0 ? $", {heavy} left out because they would stand in gravity" : "")}.");
        return wanted;
    }

    /// <summary>A gate at the station's force field, on the side that faces <paramref name="toward"/>, its front looking back at the station.</summary>
    private GateSpot Anchor(Field station, Vector3D toward, IReadOnlyList<(Vector3D Centre, double Radius)> shields)
    {
        WormholeConfig rules = config();
        // (Just outside the shield it counts whose shield that is: a player's wide one near a station that is put away is not its own.)
        (Vector3D Centre, double Radius)? shield = rules.StationGateFromCentreMetres > 0 ? Shield(station.At, shields) : StationSight.ZoneOf(station.At, shields);
        return GateSpot.Of(station.At, toward, rules.StationGateFromCentreMetres, rules.StationGateMarginMetres, shield, LastSeen(station.Name));
    }

    private static (Vector3D Centre, double Radius)? Shield(Vector3D station, IReadOnlyList<(Vector3D Centre, double Radius)> shields)
    {
        double nearest = double.MaxValue;
        (Vector3D Centre, double Radius)? best = null;
        foreach (var (c, r) in shields)
        {
            double d = (c - station).Length();
            if (d < r + 500 && d < nearest)   // the force field this station sits in
                (nearest, best) = (d, (c, r));
        }
        return best;
    }

    /// <summary>The station one end of a gate leads to; null if it isn't one of these.</summary>
    /// <param name="first">Its first end (at the station the link names first).</param>
    public string? Leads(long id, bool first) => _standing.Where(p => p.Value == id).Select(p => first ? p.Key.FieldB : p.Key.FieldA).FirstOrDefault();

    /// <summary>A warhead collapsed one of the gates: forget it and let it build again after the cooldown.</summary>
    public void Collapsed(long id, double now)
    {
        foreach (GateLink link in _standing.Where(p => p.Value == id).Select(p => p.Key).ToList())
        {
            _standing.Remove(link);
            _waitUntil[link] = now + config().RebuildSeconds + Shrinks;
        }
    }

    private void Reconcile(Dictionary<GateLink, (GateSpot A, GateSpot B)> wanted)
    {
        foreach (GateLink gone in _standing.Keys.Where(k => !wanted.ContainsKey(k)).ToList())
        {
            Close(_standing[gone], "The gate closed: the network of station gates has no place for it any more.");
            _standing.Remove(gone);
        }
        foreach (GateLink gone in _places.Keys.Where(k => !wanted.ContainsKey(k)).ToList())
            _places.Remove(gone);
        // Put up before anybody had seen the station's shield, and wrongly, as it turns out: it is built again where it belongs.
        foreach (GateLink link in _standing.Keys.Where(k => _places.TryGetValue(k, out var at) && (at.A.Outdated(wanted[k].A) || at.B.Outdated(wanted[k].B)) && !InUse(_standing[k])).ToList())
        {
            Close(_standing[link], "The gate closed: it is built again further from its station.");
            _standing.Remove(link);
            _waitUntil[link] = _checkedAt + Shrinks;
            Log.Write($"Station gate {link.FieldA} <-> {link.FieldB} moves: the station's shield has been seen only now.");
        }
        foreach ((GateLink link, (GateSpot a, GateSpot b)) in wanted)
        {
            if (_standing.ContainsKey(link) || (_waitUntil.TryGetValue(link, out double until) && _checkedAt < until))
                continue;
            _waitUntil.Remove(link);
            double radius = Radius;
            double km = (b.Centre - a.Centre).Length() / 1000;
            if (Open((a.Centre, a.Axis), (b.Centre, b.Axis), radius, km) is { } id)
            {
                _standing[link] = id;
                _places[link] = (a, b);
                Log.Write($"Station gate stood: {link.FieldA} <-> {link.FieldB}, {km:N0} km, {radius * 2:0} m wide.");
            }
        }
    }

    private void Say(string line)
    {
        if (line == _said)
            return;
        _said = line;
        Log.Write(line);
        Announce(line);   // also to the server's own log, so an admin can see it
    }
}
