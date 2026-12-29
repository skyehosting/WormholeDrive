using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>The game's own Survival world, as far as the rules of flying to a place see it: its nineteen stations and the four bodies near them.</summary>
internal static class SurvivalWorld
{
    public static readonly IReadOnlyList<PlanetReach> Planets =
    [
        new("Verdure", new Vector3D(65_200, -10_800, -253_500), 81_000), new("Kemik", new Vector3D(1_595_900, -2_100, -3_920_700), 81_000),
        new("Palatine", new Vector3D(201_310, -600, -393_940), 27_000), new("Caligo", new Vector3D(1_431_900, 1_300, -4_025_700), 33_750),
    ];

    public static readonly IReadOnlyDictionary<string, Vector3D> Stations = new Dictionary<string, Vector3D>
    {
        ["Nadirae Station"] = new(5349100, 21800, -7990300),
        ["Oblivara Station"] = new(4327800, 3000, -2163100),
        ["Helionis Station"] = new(6499900, 2500, -4616300),
        ["Kemik Station"] = new(1523100, 100, -3974800),
        ["Vallation Station"] = new(13800, -48600, -304500),
        ["Pyrethra Station"] = new(-2204400, -4200, -13683200),
        ["Zarkon Station"] = new(2274100, -200, -11871400),
        ["Cygnark Station"] = new(5592000, 3500, -12106300),
        ["Trinarc Station"] = new(1269700, -700, -14770900),
        ["Tarnyx Station"] = new(-1649800, 3600, -10117100),
        ["Byblos Station"] = new(-4870600, -1900, -10564100),
        ["Axionis Station"] = new(-4109600, 100, -7598900),
        ["Vantaris Station"] = new(-6926300, -200, -6425700),
        ["Echelon Station"] = new(-2998000, -500, -3205500),
        ["Delfos Station"] = new(319300, -2400, -5935800),
        ["Vallis Reach"] = new(123000, 8600, -237600),
        ["Dustspire Junction"] = new(1616500, -56800, -3937500),
        ["Palatine Station"] = new(190600, -2200, -419200),
        ["Caligo Station"] = new(1436000, -24000, -4051300),
    };

    /// <summary>The stations beside a planet, where not every direction is good.</summary>
    public static readonly string[] BesidePlanets = ["Kemik Station", "Vallation Station", "Vallis Reach", "Dustspire Junction", "Palatine Station", "Caligo Station"];

    /// <summary>A gate to every other station within 5,000 km, more than there are: 1,000 m out, facing the station.</summary>
    public static List<(Vector3D Centre, Vector3D Axis, double Radius)> GatesAt(string name) => Stations.Where(o => o.Key != name && (o.Value - Stations[name]).Length() < 5e6)
        .Select(o => Vector3D.Normalize(o.Value - Stations[name])).Select(way => (Stations[name] + way * 1000, way, 25.0)).ToList();

    public static Vector3D Direction(Random chance)
    {
        double z = 2 * chance.NextDouble() - 1, a = 2 * Math.PI * chance.NextDouble(), r = Math.Sqrt(1 - z * z);
        return new Vector3D(r * Math.Cos(a), r * Math.Sin(a), z);
    }

    public static bool Free(Vector3D at, double room) => Planets.All(p => (at - p.Centre).Length() > p.GravityRadius + room);
}
