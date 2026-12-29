using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Which player is on which ship, listed once a second at most: from each player to the grid they sit in, stand on or brake against,
/// which costs next to nothing, instead of from a ship to everybody aboard (Travellers.Gather goes through the whole world for that).
/// For texts, requests and marks; what goes through an opening together is still found the thorough way.
/// </summary>
internal sealed class WhoIsWhere(Session session)
{
    /// <summary>A player's body in the world, and the grid it is on (null: on none, or merely inside one).</summary>
    public sealed record Player(ClientId Client, Entity Body, Entity? Grid)
    {
        public Vector3D? At => PlaceOf(Body);
    }

    private const double Fresh = 1, Outline = 2; // seconds a list is good for; metres round a grid that still count as aboard
    private List<Player> _players = [];
    private List<(Entity Body, Entity? Grid)> _bodies = [];
    private double _listedAt = double.NegativeInfinity;

    /// <summary>Everyone in the game now who has a body.</summary>
    public IReadOnlyList<Player> All(double now)
    {
        if (now - _listedAt < Fresh && now >= _listedAt)
            return _players;
        _listedAt = now;
        var identities = session.Get<IdentitiesSessionComponent>();
        var found = new List<Player>();
        var bodies = new List<(Entity, Entity?)>();
        foreach (Entity body in session.GetEntitiesOfType<CharacterComponent>())
            if (!body.Gone() && body.TryGet<CharacterLifeComponent>() is not { IsAlive: false }) // (the dead lie there for a while, still theirs who live on elsewhere)
            {
                Entity? grid = GridUnder(body);
                bodies.Add((body, grid));
                if (identities.TryGetClientFromEntity(body) is { } client)
                    found.Add(new Player(client, body, grid));
            }
        _bodies = bodies;
        return _players = found;
    }

    /// <summary>Everyone aboard a ship or station and whatever is joined to it.</summary>
    /// <param name="ship">Any grid of it.</param>
    public List<Player> Aboard(CubeGridComponent ship, double now)
    {
        HashSet<Entity> parts = PartsOf(ship);
        return All(now).Where(p => IsAboard(p, parts)).ToList();
    }

    /// <summary>Every body aboard, also of those who have left the game there.</summary>
    /// <param name="ship">Any grid of it.</param>
    public List<Entity> BodiesAboard(CubeGridComponent ship, double now)
    {
        All(now);
        HashSet<Entity> parts = PartsOf(ship);
        return _bodies.Where(b => !b.Body.Gone() && IsAboard(b.Body, b.Grid, parts)).Select(b => b.Body).ToList();
    }

    /// <summary>Whether a player's body is there: aboard the ship or station a drive is on, or within so many metres of the drive.</summary>
    public bool IsAt(ClientId client, WormholeDriveComponent drive, double metres, double now)
    {
        List<Player> bodies = All(now).Where(p => p.Client.Equals(client)).ToList();
        if (bodies.Count == 0)
            return false;
        Vector3D block = drive.Entity.Data.GetWorldTransform().Position;
        if (bodies.Any(b => b.At is { } at && (at - block).LengthSquared() <= metres * metres))
            return true;
        HashSet<Entity> parts = PartsOf(drive.Grid);
        return bodies.Any(b => IsAboard(b, parts));
    }

    public static HashSet<Entity> PartsOf(CubeGridComponent ship) => ship.GetAllGridsInShip().Append(ship.Entity).ToHashSet();

    private static bool IsAboard(Player player, HashSet<Entity> parts) => IsAboard(player.Body, player.Grid, parts);

    private static bool IsAboard(Entity body, Entity? on, HashSet<Entity> parts) =>
        on is { } grid ? parts.Contains(grid) : PlaceOf(body) is { } at && parts.Any(p => Inside(p, at));

    private static Vector3D? PlaceOf(Entity body) => !body.Gone() && body.Data.TryGet<WorldTransform>(out WorldTransform at) ? at.Position : null;

    /// <summary>Whether a spot is within a grid's outline: someone in mid-jump or afloat in a corridor.</summary>
    private static bool Inside(Entity grid, Vector3D spot)
    {
        if (grid.Gone() || !grid.Data.TryGet<WorldTransform>(out WorldTransform at) || !grid.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
            return false;
        var room = new BoundingBoxD((Vector3D)box.BoundingBox.Min - new Vector3D(Outline), (Vector3D)box.BoundingBox.Max + new Vector3D(Outline));
        return room.Contains(Vector3D.Transform(spot - at.Position, Quaternion.Inverse(at.Orientation)));
    }

    /// <summary>What someone sits in, else stands on, else brakes against.</summary>
    private static Entity? GridUnder(Entity body)
    {
        if (body.AsInterface<ISeatable>()?.CurrentSeat is { } seat && GridOf(seat.Parent) is { } sits)
            return sits;
        if (body.TryGet<CharacterSupportTrackerComponent>()?.SupportingEntities is { Count: > 0 } under)
            foreach (Entity one in under)
                if (GridOf(one) is { } stands)
                    return stands;
        return body.Data.TryGet<RelativeDampeningData>(out var locked) ? GridOf(Entity.TryGetFromDataEntity((body.Scene, locked.Target))) : null;
    }

    private static Entity? GridOf(Entity? thing) =>
        thing == null || thing.Gone() ? null : thing.TryGet<CubeGridComponent>() != null ? thing : thing.TryGet<CubeBlockComponent>()?.Grid.Entity;
}
