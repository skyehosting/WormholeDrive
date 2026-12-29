using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>What the server knows about the space round a goal at this moment: planets, openings, gates and safe zones.</summary>
/// <param name="standing">Every opening there is, the exits that wait too.</param>
/// <param name="gates">The openings among them that are gates.</param>
/// <param name="exits">Those that ships' wormholes lead to.</param>
internal sealed class Space(Session session, Planets planets, Func<IReadOnlyCollection<(Vector3D Centre, double Radius)>> standing, Func<IReadOnlyList<GateFace>> gates, Func<IReadOnlyList<ExitWay>> exits)
{
    /// <summary>Safe zones that are known though they aren't loaded.</summary>
    public Func<IEnumerable<(Vector3D Centre, double Radius)>> Remembered { get; set; } = () => [];

    /// <param name="kept">Places kept for exits that are being looked for.</param>
    public Surroundings Now(double now, IReadOnlyList<ExitWay> kept) =>
        new(planets.All(now), [.. standing(), .. kept.Select(k => (k.Centre, k.Radius))], gates(), Guarded()) { Ways = [.. exits(), .. kept] };

    /// <summary>Every safe zone there is: as it stands where it is loaded, as it was last seen where it isn't.</summary>
    public List<(Vector3D Centre, double Radius)> Guarded()
    {
        List<(Vector3D Centre, double Radius)> zones = Zones();
        // (One that is loaded says itself how far it reaches.)
        zones.AddRange(Remembered().Where(r => !zones.Any(z => (z.Centre - r.Centre).Length() < 100)).ToList());
        return zones;
    }

    /// <summary>Every safe zone that is loaded.</summary>
    public List<(Vector3D Centre, double Radius)> Zones()
    {
        var zones = new List<(Vector3D, double)>();
        foreach (Entity e in session.GetEntitiesOfType<SafeZoneComponent>())
            if (!e.Gone() && e.Get<SafeZoneComponent>() is { } zone && zone.WorldArea.Radius > 1)
                zones.Add((zone.WorldArea.Center, zone.WorldArea.Radius));
        return zones;
    }
}
