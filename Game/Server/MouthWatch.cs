using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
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
/// Watches what moves near open mouths: hands every ship and person there to <see cref="Boarding"/>, saying when one's middle
/// passes through the right way.
/// Asks the physics for what is near each mouth, so it costs nothing where nothing moves.
/// </summary>
internal sealed class MouthWatch(Session session)
{
    private const double Reach = 400;
    private const double WatchNear = 6000; // a mouth with nobody within this (plus its radius) isn't watched, so distant standing gates cost nothing
    private readonly Dictionary<(long Mouth, DEntity Body), Vector3D> _last = new();
    private readonly Dictionary<(long Mouth, DEntity Body), double> _immuneUntil = new();
    private readonly HashSet<(long, DEntity)> _seen = new();

    /// <summary>Something that can go in is near. The mouth, the body, and whether its middle has just gone through.</summary>
    public event Action<Mouth, Entity, bool>? Near;
    /// <summary>A ship's nose reached an opening, on its way in: the mouth, and where the ship's middle is.</summary>
    public event Action<Mouth, Vector3D>? Touched;

    private const double TouchEvery = 0.4; // s: what else of the same ship touches meanwhile is one with it (and the players' games show two at a time)
    private double _saidAt = double.NegativeInfinity;
    private readonly Dictionary<long, double> _touchedAt = new();
    /// <summary>
    /// The grids of every ship that sent a ripple over an opening, until it has run out: the rest of that ship sends none (#88). By the opening, not by
    /// its side: as a ship's middle goes in at the front, its nose is still short of the back one's surface, so it would touch that as well.
    /// </summary>
    private readonly Dictionary<(long Mouth, DEntity Grid), double> _rippled = new();
    private readonly HashSet<(long, DEntity)> _through = new();

    /// <summary>Doesn't take these in again through the mouth they have just come out of. Any other is open to them at once.</summary>
    public void Spare(Mouth mouth, IEnumerable<Entity> entities, double until)
    {
        foreach (Entity e in entities)
        {
            _immuneUntil[(mouth.Key, e.DEntity)] = until;
            if (mouth.Back is { } back)
                _immuneUntil[(back.Key, e.DEntity)] = until; // it comes out the same way someone going in from behind would go
        }
    }

    public void Tick(IEnumerable<Mouth> mouths, double now)
    {
        _seen.Clear();
        List<Vector3D> watchers = Watchers();
        using var hits = Keen.VRage.Library.Memory.Buffer.Inline8<DEntity>("Wormhole.Watch");
        foreach (Mouth mouth in mouths)
        {
            // Watched from the moment it starts to form, so a fast ship already near it when it rips is still seen crossing.
            if (!mouth.Enterable || mouth.Cycle.PhaseAt(mouth.Age(now)) == MouthPhase.Closed || mouth.Hole.Closing && !(mouth.Cycle.Formed(mouth.Age(now)) && mouth.Cycle.Admits(mouth.Age(now), 0)))
                continue;
            if (!AnyoneNear(watchers, mouth.Door.Centre, mouth.Cycle.Radius))
                continue; // nobody near this opening: don't ask the physics world about it this frame
            bool admitting = mouth.Cycle.Admits(mouth.Age(now), 0);
            hits.Clear();
            double size = mouth.Cycle.Radius + Reach;
            var query = new AABBQueryArgs(BoundingBoxD.CreateFromHalfExtent(mouth.Door.Centre, size));
            session.Get<IPhysics>().QueryAABB(hits, in query, CollisionPreset.Bodies);
            foreach (DEntity body in hits)
            {
                Entity? entity = Entity.TryGetFromDataEntity((Scene: session.Scene, Entity: body));
                if (entity == null || entity.Gone() || (_immuneUntil.TryGetValue((mouth.Key, body), out double until) && until > now))
                    continue;
                if (entity.TryGet<CubeGridComponent>() == null && entity.TryGet<CharacterComponent>() == null)
                    continue;
                if (Travellers.IsStatic(entity) || !Middle(entity, out Vector3D middle))
                    continue;
                var key = (mouth.Key, body);
                if (!_seen.Add(key))
                    continue; // the same body once more
                bool crossed = admitting && _last.TryGetValue(key, out Vector3D before)
                    && mouth.Door.Test(before, middle, 0, Room(mouth, middle, now)) == Passage.Entered;
                _last[key] = middle;
                if (!admitting)
                    continue;
                Touch(mouth, entity, middle, now);
                try
                {
                    Near?.Invoke(mouth, entity, crossed);
                }
                catch (Exception ex)
                {
                    // One odd body must not keep the others out.
                    if (now - _saidAt > 60)
                    {
                        _saidAt = now;
                        Log.Write($"Something near a wormhole couldn't be looked at: {ex}");
                    }
                }
            }
        }
        _through.RemoveWhere(k => !_seen.Contains(k));
        foreach (var key in _last.Keys.Where(k => !_seen.Contains(k)).ToList())
            _last.Remove(key);
        foreach (var body in _immuneUntil.Where(p => p.Value <= now).Select(p => p.Key).ToList())
            _immuneUntil.Remove(body);
    }

    /// <summary>How far from the middle something may go through: within the circle that is clear all round, or, while it still tears open, within the edge on its side.</summary>
    private static double Room(Mouth mouth, Vector3D middle, double now) =>
        mouth.Cycle.Formed(mouth.Age(now)) ? mouth.Cycle.Radius * mouth.Cycle.Aperture(mouth.Age(now)) : mouth.EdgeTowards(middle, now);

    /// <summary>Every grid of the ship a grid belongs to: joined by rotors, pistons, hinges, connectors or landing gear.</summary>
    private static IEnumerable<Entity> Ship(Entity grid)
    {
        try
        {
            return grid.Get<CubeGridComponent>().GetAllGridsInShip().Append(grid).Distinct().ToList();
        }
        catch (Exception)
        {
            return [grid];
        }
    }

    /// <summary>Notices a ship's nose breaking the surface, once for each approach. Only for looks: nothing depends on it.</summary>
    private void Touch(Mouth mouth, Entity entity, Vector3D middle, double now)
    {
        if (entity.TryGet<CubeGridComponent>() == null || !entity.Data.TryGet<WorldTransform>(out WorldTransform at)
            || !entity.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
            return;
        Vector3D half = (Vector3D)(box.BoundingBox.Max - box.BoundingBox.Min) / 2;
        Vector3D axis = Vector3D.Transform(mouth.Door.Axis, Quaternion.Inverse(at.Orientation)); // the way in, seen from the ship
        double nose = mouth.Door.Depth(middle) + Math.Abs(axis.X) * half.X + Math.Abs(axis.Y) * half.Y + Math.Abs(axis.Z) * half.Z;
        var key = (mouth.Key, entity.DEntity);
        if (nose <= 0 || mouth.Door.Depth(middle) > 0)
        {
            _through.Remove(key);
            return;
        }
        Vector3D off = middle - mouth.Door.Centre;
        if ((off - mouth.Door.Axis * Vector3D.Dot(off, mouth.Door.Axis)).Length() > (mouth.Cycle.Formed(mouth.Age(now)) ? mouth.Cycle.Radius : Room(mouth, middle, now)) || !_through.Add(key))
            return;
        // A ship is often many grids: the first to touch speaks for them all, however long the ship is and however slowly it goes in
        // (its stern, a rover on its deck, what is docked to it would each have sent a ripple of their own, cutting off its first).
        foreach (var gone in _rippled.Where(r => r.Value <= now).Select(r => r.Key).ToList())
            _rippled.Remove(gone);
        if (_rippled.ContainsKey((mouth.Id, entity.DEntity)) || _touchedAt.TryGetValue(mouth.Id, out double last) && now - last < TouchEvery)
            return;
        foreach (long over in _touchedAt.Where(t => now - t.Value >= TouchEvery).Select(t => t.Key).ToList())
            _touchedAt.Remove(over);
        _touchedAt[mouth.Id] = now;
        foreach (Entity grid in Ship(entity))
            _rippled[(mouth.Id, grid.DEntity)] = now + Wake.Seconds;
        Touched?.Invoke(mouth, middle);
    }

    /// <summary>Where the players are, gathered once a frame: a mouth far from all of them is left alone.</summary>
    private List<Vector3D> Watchers()
    {
        var where = new List<Vector3D>();
        foreach (Entity e in session.GetEntitiesOfType<Keen.Game2.Simulation.WorldObjects.Characters.CharacterComponent>())
            if (!e.Gone() && e.Data.TryGet<WorldTransform>(out var at))
                where.Add(at.Position);
        return where;
    }

    private static bool AnyoneNear(List<Vector3D> watchers, Vector3D at, double radius)
    {
        double r = radius + WatchNear, r2 = r * r;
        foreach (Vector3D w in watchers)
            if ((w - at).LengthSquared() < r2)
                return true;
        return false;
    }

    private static bool Middle(Entity entity, out Vector3D middle)
    {
        middle = default;
        if (!entity.Data.TryGet<WorldTransform>(out WorldTransform at))
            return false;
        middle = entity.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid
            ? at.Position + Vector3D.Transform((Vector3D)box.BoundingBox.Center, at.Orientation)
            : at.Position;
        return true;
    }
}
