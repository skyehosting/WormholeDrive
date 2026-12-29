using Keen.Game2.Simulation.GameSystems.Colonization;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Where one going in by the back of a mouth comes out, and through what.</summary>
internal readonly record struct NegativeExit(Vector3D Spot, Vector3D Axis, string Where);

/// <summary>
/// Picks where the back of a mouth leads, afresh for every party that goes in: so nobody can follow anyone through a back,
/// only ride along on the same grid. A station gate's back leads out beside a random other station gate (any but the one gone
/// in by and its partner), else to a random place in a random sector. A ship wormhole's back leads, by an even chance, beside a
/// random station gate (prebuilt or player-built) or to a random place within the reach of the drive that opened it. Wherever
/// it leads, the way out is a mouth of its own: nobody is ever just put down in space.
/// </summary>
internal sealed class NegativeExits(Session session, Random chance)
{
    private const double BesideGateMetres = 3000; // how far out from a gate's far face its clear spot is looked for
    private const int Tries = 20;

    public NegativeExit? For(Mouth back, IReadOnlyList<Wormhole> holes, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets,
        IReadOnlyCollection<(Vector3D Centre, double Radius)> standing)
    {
        double radius = back.Cycle.Radius, clear = rules.PlanetMarginKm * 1000 + 4 * radius;
        bool fromGate = back.Hole.IsGate;
        // A station gate's back may lead anywhere on the map; a ship's stays within the reach of the drive that opened it.
        double reachKm = fromGate ? rules.DarkMaxKm : rules.For(back.Hole.Kind).Drive.MaxKm;
        foreach (NegativePlace place in NegativeRoute.Order(fromGate, chance.NextDouble()))
        {
            NegativeExit? there = place switch
            {
                NegativePlace.BesideGate => BesideAGate(holes, fromGate ? back.Hole : null, radius, standing),
                NegativePlace.InSector => InASector(radius, clear, planets, standing, back.Door.Axis),
                _ => InSpace(back.Door.Centre, reachKm, radius, clear, planets, standing, back.Door.Axis),
            };
            if (there != null)
                return there;
        }
        return null;
    }

    /// <summary>Just out from the far face of a random open station gate, facing on away from it.</summary>
    private NegativeExit? BesideAGate(IReadOnlyList<Wormhole> holes, Wormhole? notThis, double radius, IReadOnlyCollection<(Vector3D Centre, double Radius)> standing)
    {
        // A gate's mouths stand until it is told to close, so one that isn't closing is open.
        List<Mouth> gates = holes.Where(h => h.IsGate && !h.Closing && h.DarkSeconds == null && h != notThis)
            .SelectMany(h => h.Mouths).Where(m => m.Kind == MouthKind.Gate && !m.Dark).ToList();
        while (gates.Count > 0)
        {
            Mouth gate = gates[chance.Next(gates.Count)];
            gates.Remove(gate);
            Vector3D way = Vector3D.Normalize(gate.Door.Axis);
            if (Apart.Further(gate.Door.Centre, way, radius, standing, BesideGateMetres) is { } spot)
                return new NegativeExit(spot, way, $"beside station gate {gate.Hole.Id}");
        }
        return null;
    }

    /// <summary>Somewhere in a random sector of the map, clear of planets and of every other opening.</summary>
    private NegativeExit? InASector(double radius, double clear, IReadOnlyCollection<PlanetReach> planets, IReadOnlyCollection<(Vector3D Centre, double Radius)> standing, Vector3D axis)
    {
        List<SectorComponent> sectors;
        try
        {
            sectors = session.TryGet<SectorsSessionComponent>()?.Sectors.ToList().Where(s => s != null && !s.IsHole && s.Area.Size > 0).ToList() ?? [];
        }
        catch (Exception)
        {
            return null; // no sectors to be had in this game build
        }
        while (sectors.Count > 0)
        {
            SectorComponent sector = sectors[chance.Next(sectors.Count)];
            sectors.Remove(sector);
            SectorArea area = sector.Area;
            if (InSpace(area.Center, area.Size * 0.45 / 1000, radius, clear, planets, standing, axis) is { } there)
                return there with { Where = "in a random sector" };
        }
        return null;
    }

    /// <summary>A random clear spot within so many kilometres of a place.</summary>
    private NegativeExit? InSpace(Vector3D from, double withinKm, double radius, double clear, IReadOnlyCollection<PlanetReach> planets,
        IReadOnlyCollection<(Vector3D Centre, double Radius)> standing, Vector3D axis)
    {
        for (int i = 0; i < Tries; i++)
            if (Ordeal.Somewhere(from, Math.Max(1, withinKm), clear, planets, chance) is { } spot && Apart.Clear(spot, radius, standing))
                return new NegativeExit(spot, Vector3D.Normalize(axis), "out in space");
        return null;
    }
}
