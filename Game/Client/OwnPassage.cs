using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Components;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The player's own game may work out by itself how they move on foot or by jetpack, ahead of the server (SE2 Online does). It
/// has to let them through whatever stands behind an opening as the server does, or they would bump into it on their own screen
/// and be dragged on by the server. With them goes the ship they stand in, or they would fall through its deck.
/// </summary>
internal sealed class OwnPassage(Session session)
{
    private const double PassSeconds = 0.1, Front = 0.4; // (as Server.Boarding: until then someone on their own still walks on a station's floor; from the eyes to the front of them)
    private readonly Untouched _untouched = new(session);
    public bool Active => _untouched.All.Count != 0;
    private List<Entity> _party = [];
    private double _lookedAt = double.NegativeInfinity;

    /// <summary>Once a frame.</summary>
    /// <param name="opening">The one the player is on their way through, if any.</param>
    /// <param name="deep">How far behind it they are, in metres.</param>
    /// <param name="me">What the player steers, or is.</param>
    public void Tick(long? opening, double deep, Entity? me, double now)
    {
        if (opening is { } through && me != null && !me.Gone() && MovedHere(me))
        {
            if (now - _lookedAt > 0.25)
            {
                _lookedAt = now;
                _party = [me, .. Around(me)];
            }
            double speed = me.Data.TryGet<RigidBodyData>(out RigidBodyData moves) ? moves.LinearVelocity.Length() : 0;
            if (_party.Count > 1 || deep > -(Front + PassSeconds * speed))
                _untouched.Let(through, _party, now);
        }
        _untouched.Tick(now);
    }

    /// <summary>Whether this game moves the player itself. As SE2 comes only the server does, and here nothing bumps into anything.</summary>
    private static bool MovedHere(Entity me) => me.TryGet<CharacterComponent>() != null && me.AsInterface<IPhysicsMotionProvider>() is { Motion: BodyArgs.Motion.Dynamic };

    /// <summary>The ships they are in or on, with all that is joined to them.</summary>
    private IEnumerable<Entity> Around(Entity me)
    {
        Vector3D spot = me.Data.GetWorldTransform().Position;
        return session.GetEntitiesOfType<CubeGridComponent>().ToList().Where(ship => !ship.Gone() && Holds(ship, spot))
            .SelectMany(ship => ship.Get<CubeGridComponent>().GetAllGridsInShip()).Distinct().Where(ship => !Fixed(ship));
    }

    private static bool Holds(Entity ship, Vector3D spot)
    {
        if (Fixed(ship) || !ship.Data.TryGet<WorldTransform>(out WorldTransform at) || !ship.Data.TryGet<BoundingBoxData>(out BoundingBoxData box) || !box.BoundingBox.IsValid)
            return false;
        var room = new BoundingBoxD((Vector3D)box.BoundingBox.Min - new Vector3D(2), (Vector3D)box.BoundingBox.Max + new Vector3D(2));
        return room.Contains(Vector3D.Transform(spot - at.Position, Quaternion.Inverse(at.Orientation)));
    }

    /// <summary>Part of a station.</summary>
    private static bool Fixed(Entity ship) => ship.AsInterface<IPhysicsMotionProvider>() is { Motion: BodyArgs.Motion.Static };
}
