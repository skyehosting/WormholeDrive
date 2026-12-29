using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// What the edge of a mouth does to a ship in its way, while the mouth tears open and while it closes: where one of its points
/// touches the hull a small warhead's blast goes off. What is still half way through as it shuts is cut in two there. Stations
/// are left alone, and so is what stands in one of the game's safe zones.
/// </summary>
internal sealed class RingEdge(Session session, Func<WormholeConfig> config, Blasts blasts)
{
    private sealed class Ring
    {
        public double Stage, LookedAt = double.NegativeInfinity;
        public int Blasts;
        public bool Cut;
        public readonly double[] RestsUntil = new double[TornEdge.Sectors];
    }

    private const int Shattered = 24; // so many blocks of a cut fly apart; the rest are simply gone
    /// <summary>One for each mouth as it opens, and one as it closes.</summary>
    private readonly Dictionary<(long Mouth, bool Closes), Ring> _rings = new();
    private readonly Random _chance = new();
    private readonly SafeZones _safe = new(session);

    /// <summary>A mouth is about to cut these grids: last call to note what there is besides them.</summary>
    public event Action<Mouth, IReadOnlyList<Entity>>? Severing;

    /// <param name="mouths">All there are, without their backs.</param>
    public void Tick(IReadOnlyList<Mouth> mouths, double now)
    {
        WormholeConfig rules = config();
        foreach (Mouth mouth in mouths)
        {
            double stage = mouth.Cycle.Stage(mouth.Age(now));
            bool closes = stage is > 1 and < 2;
            // (A gate that comes back with the world, or is there without anybody opening it, spares what was parked in it.)
            if (!closes && (stage is <= MouthCycle.WarpUntil or >= 1 || mouth.Hole.Again || mouth.Hole.Standing))
                continue;
            if (!_rings.TryGetValue((mouth.Id, closes), out Ring? ring))
                _rings[(mouth.Id, closes)] = ring = new Ring { Stage = closes ? 1 : MouthCycle.WarpUntil };
            bool cuts = closes && stage >= TornEdge.CutsAt && !ring.Cut;
            if (!cuts && now - ring.LookedAt < TornEdge.BetweenBlasts)
                continue;
            if (!cuts && rules.RingBlast > 0 && ring.Blasts < TornEdge.Most)
                Touch(mouth, ring, stage, now, rules.RingBlast);
            (ring.Stage, ring.LookedAt) = (stage, now);
            if (!cuts)
                continue;
            ring.Cut = true;
            if (rules.RingCuts)
                Cut(mouth, rules.RingBlast);
        }
        foreach (var over in _rings.Keys.Where(k => mouths.All(m => m.Id != k.Mouth)).ToList())
            _rings.Remove(over);
    }

    private readonly record struct Piece(CubeBlockComponent Block, Vector3D At, double Depth, double Gap, double Out, double Half, double Angle);

    /// <summary>Every block of a grid, seen from the opening.</summary>
    private static List<Piece> Blocks(Entity grid, Mouth mouth)
    {
        WorldTransform at = grid.Data.GetWorldTransform();
        Quaternion back = Quaternion.Inverse(at.Orientation);
        Quaternion frame = mouth.Frame;
        Vector3D centre = Vector3D.Transform(mouth.Door.Centre - at.Position, back), axis = Vector3D.Transform(mouth.Door.Axis, back),
            right = Vector3D.Transform(Vector3D.Transform(Vector3D.Right, frame), back), up = Vector3D.Transform(Vector3D.Transform(Vector3D.Up, frame), back);
        var all = new List<Piece>();
        foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
        {
            if (block == null || block.Entity.Gone())
                continue;
            BoundingBoxI box = block.AABB;
            var low = new Vector3D(box.Min.X, box.Min.Y, box.Min.Z) * 0.25;
            var high = new Vector3D(box.Max.X + 1, box.Max.Y + 1, box.Max.Z + 1) * 0.25;
            Vector3D half = (high - low) / 2, middle = (low + high) / 2, from = middle - centre;
            double depth = Vector3D.Dot(from, axis), x = Vector3D.Dot(from, right), y = Vector3D.Dot(from, up);
            all.Add(new Piece(block, at.Position + Vector3D.Transform(middle, at.Orientation), depth, TornEdge.Gap(depth, axis, half), Math.Sqrt(x * x + y * y), half.Length(), Math.Atan2(y, x)));
        }
        return all;
    }

    private List<Entity> InTheWay(Mouth mouth)
    {
        var found = new List<Entity>();
        using var hits = Keen.VRage.Library.Memory.Buffer.Inline8<DEntity>("Wormhole.RingEdge");
        var query = new AABBQueryArgs(BoundingBoxD.CreateFromHalfExtent(mouth.Door.Centre, mouth.Cycle.Radius));
        session.Get<IPhysics>().QueryAABB(hits, in query, CollisionPreset.Bodies);
        foreach (DEntity hit in hits)
            if (Entity.TryGetFromDataEntity((Scene: session.Scene, Entity: hit)) is { } body && !body.Gone() && !found.Contains(body) && body.TryGet<CubeGridComponent>() != null
                && !Travellers.IsStatic(body) && body.Data.TryGet<WorldTransform>(out WorldTransform at) && Reaches(body, at, mouth))
                found.Add(body);
        return found;
    }

    /// <summary>Whether any of it can stand in the plane of the opening at all: else there is no need to go through its blocks.</summary>
    private static bool Reaches(Entity body, in WorldTransform at, Mouth mouth)
    {
        if (!body.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
            return true;
        Vector3D middle = at.Position + Vector3D.Transform((Vector3D)box.BoundingBox.Center, at.Orientation);
        return Math.Abs(mouth.Door.Depth(middle)) <= (box.BoundingBox.Max - box.BoundingBox.Min).Length() / 2 + 1;
    }

    private void Touch(Mouth mouth, Ring ring, double stage, double now, double size)
    {
        var shape = new TornEdge(mouth.Cycle.Radius, mouth.Cycle.Seed);
        var touched = new List<Piece>();
        foreach (Entity grid in InTheWay(mouth))
        {
            List<Piece> meets = Blocks(grid, mouth).Where(b => b.Gap < 0.5 && now >= ring.RestsUntil[TornEdge.Sector(b.Angle)] && shape.Meets(ring.Stage, stage, b.Angle, b.Out, b.Half)).ToList();
            if (meets.Count > 0 && _safe.Over(grid.Get<CubeGridComponent>()) is { Count: > 0 } zones)
                meets.RemoveAll(b => SafeZones.Protect(zones, b.Block)); // (a blast there would only shake the ship)
            touched.AddRange(meets);
        }
        if (touched.Count == 0)
            return;
        Piece one = touched[_chance.Next(touched.Count)];
        ring.RestsUntil[TornEdge.Sector(one.Angle)] = now + TornEdge.SectorRests;
        if (ring.Blasts++ == 0)
            Log.Write($"Wormhole {mouth.Hole.Id} {(stage < 1 ? "tears open" : "closes")} on a ship: its edge is touching the hull.");
        blasts.Small(one.At, size);
    }

    /// <summary>Takes a thin slice out of everything that stands through the opening. The game itself then makes two ships of it.</summary>
    private void Cut(Mouth mouth, double blast)
    {
        var cuts = new List<(Entity Grid, List<Piece> Seam)>();
        foreach (Entity grid in InTheWay(mouth))
        {
            List<Piece> near = Blocks(grid, mouth).Where(b => b.Out < mouth.Cycle.Radius * 1.1).ToList();
            List<SafeZoneComponent> zones = _safe.Over(grid.Get<CubeGridComponent>());
            if (TornEdge.Seam(near, b => (b.Depth, b.Gap), b => SafeZones.Protect(zones, b.Block)) is { Count: > 0 } seam)
                cuts.Add((grid, seam));
        }
        if (cuts.Count == 0)
            return;
        Severing?.Invoke(mouth, cuts.Select(c => c.Grid).ToList());
        var breaks = new CubeBlockComponent.CubeBlockDestroyer();
        foreach ((Entity grid, List<Piece> seam) in cuts)
        {
            CubeGridComponent ship = grid.Get<CubeGridComponent>();
            string name = ship.DisplayName.EvaluateText();
            double share = (double)Shattered / seam.Count;
            foreach (Piece b in seam)
            {
                if (b.Block.Entity.Gone())
                    continue;
                if (_chance.NextDouble() < share)
                    breaks.Destroy(b.Block, null, spawnFractures: true);
                else
                    ship.RemoveBlock(b.Block);
            }
            if (blast > 0)
                blasts.Small(seam[_chance.Next(seam.Count)].At, 0.5 * blast);
            Log.Write($"Wormhole {mouth.Hole.Id} shut on {name} and cut it in two: {seam.Count} of its blocks were in the way.");
        }
    }
}
