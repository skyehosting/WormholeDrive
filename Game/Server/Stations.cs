using Keen.Game2.Simulation.GameSystems.FastTravel;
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
/// The game's own stations, by its fast travel: that knows all of them all the time, also those the server has put away because nobody
/// is near. Their safe zones it only knows while they are loaded, so what was seen of them then is remembered with the world.
/// </summary>
/// <param name="file">Holds what was seen of them.</param>
internal sealed class Stations(Session session, StationGates gates, Space space, PlacesFile file)
{
    private const double LookAgain = 5;
    private double _lookedAt = double.NegativeInfinity;
    private bool _said;

    /// <summary>By their ids.</summary>
    public IReadOnlyDictionary<string, StationPlace> All { get; private set; } = new Dictionary<string, StationPlace>();

    /// <summary>Safe zones as they were when last seen, for those that aren't loaded.</summary>
    public IEnumerable<(Vector3D Centre, double Radius)> Zones() => file.Stations.Values.Where(s => s.Zone > 0).Select(s => ((Vector3D)s.Middle, s.Zone));

    /// <summary>One of them as it was when it was last loaded; null: it hasn't been yet.</summary>
    public StationMark? LastSeen(string name) => file.Stations.GetValueOrDefault(name);

    public void Tick(double now)
    {
        if (now - _lookedAt < LookAgain && now >= _lookedAt)
            return;
        _lookedAt = now;
        FastTravelSessionComponent? travel = session.TryGet<FastTravelServerSessionComponent>() ?? session.TryGet<FastTravelSessionComponent>();
        if (travel == null)
        {
            if (!_said)
                Log.Write("Places: the game's fast travel isn't there, so no stations can be found in this world.");
            _said = true;
            All = new Dictionary<string, StationPlace>();
            return;
        }
        List<(Vector3D Centre, double Radius)> zones = space.Zones();
        ILookup<string, StationGates.End> ends = gates.Ends().ToLookup(e => e.Station, StringComparer.OrdinalIgnoreCase);
        var all = new Dictionary<string, StationPlace>();
        foreach (FastTravelFieldComponent field in travel.Fields)
            if (field is { Name: { Length: > 0 } name } && !field.Entity.Gone() && field.Entity.Data.TryGet<WorldTransform>(out WorldTransform at))
            {
                if (StationSight.ZoneOf(at.Position, zones) is { } seen)
                    file.Stations[name] = file.Stations.TryGetValue(name, out StationMark? before) ? before with { Middle = seen.Centre, Zone = seen.Radius } : new StationMark(seen.Centre, seen.Radius);
                List<StationGates.End> own = ends[name].ToList();
                StationPlace place = StationSight.Place(name, at.Position, file.Stations.GetValueOrDefault(name), own.Count > 0 ? own[0].Middle : null, own.Select(e => e.To).ToList(), own.Count > 0 && own.All(e => !e.Stands));
                all[place.Id] = place;
            }
        All = all;
    }
}
