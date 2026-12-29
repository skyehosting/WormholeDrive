using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// For testing alone what it is like with others: two ships that keep by a player's, one going into their wormhole ahead of
/// them and one following them in. They take every step other ships do; only their flying outside is done for them here.
/// </summary>
internal sealed class Escorts(Session session, Func<WormholeConfig> config, ServerNews news, TeleportMarks marks)
{
    private const string Called = "Escort (WormholeDrive test)";
    private const double GoIn = 55, Patience = 45; // m/s; seconds

    private enum Doing { Keeping, GoingIn, Inside, Out }

    private sealed class Escort(WormholeDriveComponent drive, Entity ship, bool leads, double now)
    {
        public WormholeDriveComponent Drive { get; } = drive;
        public Entity Ship { get; } = ship;
        public bool Leads { get; } = leads;
        public Doing Doing { get; private set; } = Doing.Keeping;
        public double Since { get; private set; } = now;
        /// <summary>Which way its cockpit looks, seen from the ship itself. Null until it is known.</summary>
        public Quaternion? Faces { get; set; }
        /// <summary>The speed last given to its middle. Never read back from the ship: that has the swing of its turning in it, which would add up step by step.</summary>
        public Vector3D? Speed { get; set; }
        public Mouth? Through { get; set; }
        public Wormhole? Last { get; set; }
        public void Now(Doing doing, double now) => (Doing, Since) = (doing, now);
    }

    /// <summary>A player's ship as it last was outside a wormhole.</summary>
    private sealed record Seen(Vector3D Centre, Vector3D Velocity);

    private readonly List<Escort> _all = new();
    private readonly Dictionary<WormholeDriveComponent, Seen> _seen = new();
    private readonly List<(WormholeDriveComponent Drive, Task<EntityBundle> Ship, string Name)> _coming = new();
    private bool _swept;
    /// <summary>Copies that wait to be put in a player's way, and those that stand there.</summary>
    private readonly Dictionary<WormholeDriveComponent, EntityBundle> _blocks = new();
    private readonly List<(Entity Ship, double Until)> _standing = new();
    private readonly Dictionary<Entity, List<Entity>> _made = new(); // every grid of each copy

    /// <summary>For testing: a copy of the player's ship will stand right behind their next opening as they go in.</summary>
    public string Block(WormholeDriveComponent drive)
    {
        if (_blocks.Remove(drive))
            return "Escorts sent away: nothing will stand in your way.";
        if (Travellers.IsStatic(drive.Grid.Entity))
            return "Only for a ship in open space.";
        _blocks[drive] = Copy(drive);
        return "A copy of this ship will appear right behind your wormhole as you go in...";
    }

    private void PutInTheWay(IReadOnlyCollection<Wormhole> holes, double now)
    {
        foreach ((Entity ship, double until) in _standing.Where(s => now > s.Until || s.Ship.Gone()).ToList())
        {
            _standing.Remove((ship, until));
            Close(ship);
        }
        foreach ((WormholeDriveComponent drive, EntityBundle copy) in _blocks.ToList())
        {
            if (drive.Entity.Gone() || drive.Grid?.Entity.Gone() != false)
            {
                _blocks.Remove(drive);
                continue;
            }
            if (holes.FirstOrDefault(h => h.Drive == drive && !h.IsGate && h.DarkSeconds == null && !h.Closing)?.Mouths[0] is not { } mouth || !mouth.Cycle.Admits(mouth.Age(now), 0))
                continue;
            ShipProfile size = Travellers.Gather(session, drive.Grid.Entity).Measure(mouth.Door.Axis);
            double nose = mouth.Door.Depth(size.Centre) + size.HalfLength;
            if (nose < -35 || nose > 20)
                continue;
            _blocks.Remove(drive);
            Entity there = Spawn(copy, mouth.Door.Centre + mouth.Door.Axis * (size.HalfLength + 20), Vector3.Zero);
            _standing.Add((there, now + 25));
            Log.Write($"A copy of {drive.Grid.DisplayName.EvaluateText()} stands behind the opening, {-nose:0} m before the ship's nose is there.");
        }
    }

    /// <summary>Calls them, or sends them away if they are here.</summary>
    /// <returns>What to tell the player.</returns>
    public string Call(WormholeDriveComponent drive)
    {
        if (_coming.Any(c => c.Drive == drive))
            return "The escorts are on their way.";
        if (_all.Where(e => e.Drive == drive).ToList() is { Count: > 0 } here)
        {
            here.ForEach(Remove);
            return "Escorts sent away.";
        }
        if (Travellers.IsStatic(drive.Grid.Entity) || TransitLanes.LaneAt(drive.Grid.Entity.Data.GetWorldTransform().Position) >= 0)
            return "Escorts only join a ship in open space.";
        Task<EntityBundle> ship;
        string name = "a copy of this ship";
        if (!PluginPaths.DedicatedServer && Shipyard.Find(config().EscortShip) is { } found)
            (ship, name) = (Shipyard.Load(found.Folder), found.Name);
        else
            ship = Task.FromResult(Copy(drive));
        _coming.Add((drive, ship, name));
        return $"Calling two escorts: {name}...";
    }

    private EntityBundle Copy(WormholeDriveComponent drive) =>
        GridSerializationExtensions.SerializeGridToBundle(drive.Grid, null, session)?.Item1 ?? throw new InvalidOperationException("this ship can't be copied");

    public void Tick(double now, double seconds, IReadOnlyCollection<Wormhole> holes)
    {
        if (!_swept && config().Debug) // (only who tests has any: else a player's own ship of that very name would go)
        {
            _swept = true;
            SweepOld();
        }
        foreach (var coming in _coming.Where(c => c.Ship.IsCompleted).ToList())
        {
            _coming.Remove(coming);
            Arrive(coming.Drive, coming.Ship, coming.Name, now);
        }
        PutInTheWay(holes, now);
        foreach (WormholeDriveComponent drive in _all.Select(e => e.Drive).Distinct().ToList())
        {
            if (drive.Entity.Gone() || drive.Grid?.Entity.Gone() != false)
            {
                _all.Where(e => e.Drive == drive).ToList().ForEach(Remove);
                _seen.Remove(drive);
                continue;
            }
            Travellers player = Travellers.Gather(session, drive.Grid.Entity);
            Vector3D forward = ShipOpener.Heading(drive);
            ShipProfile size = player.Measure(forward);
            bool inside = TransitLanes.LaneAt(size.Centre) >= 0;
            if (!inside)
                _seen[drive] = new Seen(size.Centre, player.Velocity);
            foreach (Escort e in _all.Where(e => e.Drive == drive).ToList())
                try
                {
                    Fly(e, player, size, forward, inside, holes, now, seconds);
                }
                catch (Exception ex)
                {
                    Log.Write($"An escort couldn't be flown and is sent away: {ex}");
                    Remove(e);
                }
        }
    }

    private void Arrive(WormholeDriveComponent drive, Task<EntityBundle> loaded, string name, double now)
    {
        if (drive.Entity.Gone() || drive.Grid?.Entity.Gone() != false || TransitLanes.LaneAt(drive.Grid.Entity.Data.GetWorldTransform().Position) >= 0)
            return;
        EntityBundle ship;
        if (loaded.IsFaulted)
        {
            Log.Write($"The escort {name} couldn't be read, a copy of the player's ship comes instead: {loaded.Exception!.InnerException}");
            (ship, name) = (Copy(drive), "a copy of this ship");
        }
        else
            ship = loaded.Result;
        Vector3D forward = ShipOpener.Heading(drive);
        ShipProfile size = Travellers.Gather(session, drive.Grid.Entity).Measure(forward);
        Vector3D right = Right(drive, forward);
        double room = 60 + size.HalfLength * (name.StartsWith("a copy", StringComparison.Ordinal) ? 1 : 0);
        try
        {
            foreach (bool leads in new[] { true, false })
            {
                Vector3D at = leads ? size.Centre + right * (size.Width / 2 + room) + forward * size.HalfLength : size.Centre - forward * (size.HalfLength + room);
                _all.Add(new Escort(drive, Spawn(ship, at, (Vector3)Velocity(drive)), leads, now));
            }
        }
        catch (Exception ex)
        {
            _all.Where(e => e.Drive == drive).ToList().ForEach(Remove); // both or none
            Log.Write($"The escorts ({name}) couldn't be put into the world: {ex}");
            Say(drive, "The escorts couldn't come (see the plugin's log).");
            return;
        }
        Log.Write($"Two escorts for {drive.Name}: {name}.");
        Say(drive, $"{name}: one goes in ahead of you, one follows. Press again to send them away.");
    }

    private Entity Spawn(EntityBundle ship, Vector3D at, Vector3 velocity)
    {
        EntityBundle copy = Shipyard.Ready(ship, at, velocity, Called); // by its name it is known again if the world is saved with it
        OwnershipSessionComponent.ChangeOwnership(copy, session.Get<OwnershipSessionComponent>().GetDefaultOwner());
        List<Entity> made = [];
        foreach (Entity part in session.Get<IEntitySpawner>().SpawnBundle(copy))
            made.Add(part);
        _made[made[0]] = made;
        return made[0];
    }

    private void Fly(Escort e, Travellers player, ShipProfile size, Vector3D forward, bool playerInside, IReadOnlyCollection<Wormhole> holes, double now, double seconds)
    {
        if (e.Ship.Gone() || !e.Ship.Data.TryGet<WorldTransform>(out WorldTransform at))
        {
            _all.Remove(e);
            return;
        }
        bool inside = TransitLanes.LaneAt(at.Position) >= 0;
        if (inside)
        {
            if (e.Doing != Doing.Inside)
                e.Now(Doing.Inside, now);
            e.Speed = null;
            return; // the wormhole flies it
        }
        if (e.Doing == Doing.Inside)
            e.Now(Doing.Out, now);

        Travellers group = Travellers.Gather(session, e.Ship);
        if (e.Faces == null)
        {
            // Just arrived, turned as it was drawn: set down facing the player's way.
            e.Faces = Quaternion.Normalize(Quaternion.Inverse(at.Orientation) * ShipOpener.Facing(e.Ship.Get<CubeGridComponent>(), at.Orientation));
            Quaternion was = Quaternion.Normalize(at.Orientation * e.Faces.Value);
            Vector3D middle = group.Measure(forward).Centre;
            group.Move(new WorldTransform(middle, was), new WorldTransform(middle, Frame(forward, Up(e.Drive, forward))), (Vector3)player.Velocity);
            marks.Keep(group.Grids, now);
            e.Speed = player.Velocity;
            at = e.Ship.Data.GetWorldTransform();
        }
        Quaternion faces = Quaternion.Normalize(at.Orientation * e.Faces.Value);
        ShipProfile own = group.Measure(Vector3D.Transform(new Vector3D(0, 0, -1), faces));
        Vector3D wanted;
        Vector3D look = forward;
        switch (e.Doing)
        {
            case Doing.Out:
                // As any ship does, straight on for a while; then back to its place if the player is about.
                e.Speed = null;
                if (now - e.Since < 8 || playerInside && now - e.Since < Patience)
                    return;
                if (playerInside || (size.Centre - own.Centre).Length() > 20_000)
                {
                    Remove(e);
                    return;
                }
                e.Now(Doing.Keeping, now);
                return;
            case Doing.Keeping:
                if (NextIn(e, playerInside, holes, now) is { } opening)
                {
                    (e.Through, e.Last) = (opening, opening.Hole);
                    e.Now(Doing.GoingIn, now);
                    return;
                }
                if (playerInside)
                    return;
                if ((size.Centre - own.Centre).Length() > 20_000)
                {
                    Remove(e); // left behind for good
                    return;
                }
                Vector3D right = Right(e.Drive, forward);
                Vector3D place = e.Leads ? size.Centre + right * (size.Width / 2 + own.Width / 2 + 20) + forward * (size.HalfLength + own.HalfLength)
                    : size.Centre - forward * (size.HalfLength + own.HalfLength + 40);
                wanted = Formation.Keep(place - own.Centre, player.Velocity);
                break;
            default:
                Mouth mouth = e.Through!;
                double depth = mouth.Door.Depth(own.Centre);
                if (now - e.Since > Patience || !mouth.Cycle.Admits(mouth.Age(now), 0) || mouth.Hole.Closing)
                {
                    if (depth + own.HalfLength > 0)
                        return; // on its way through: not ours to say any more
                    e.Now(Doing.Keeping, now); // missed it
                    return;
                }
                // The wormhole waits for them, as it does for a ship already in it.
                if (mouth.Cycle.ClosesAt - mouth.Age(now) is < 3 and > 0)
                {
                    mouth.Cycle.ClosesNowAt(mouth.Age(now) + 4);
                    news.ToAll(new News { Closing = new MouthClosing(mouth.Id, mouth.Cycle.ClosesAt) });
                }
                if (depth + own.HalfLength > 0)
                {
                    e.Speed = null; // the wormhole has it now
                    return;
                }
                look = mouth.Door.Axis;
                wanted = Formation.Thread(own.Centre - mouth.Door.Centre, look, own.HalfLength, GoIn);
                break;
        }
        Vector3 turn = Flying.Turn(faces, Frame(look, Up(e.Drive, look))) * 1.5f;
        if (turn.Length() > 1.2f)
            turn *= 1.2f / turn.Length();
        e.Speed = Formation.Towards(e.Speed ?? group.Velocity, wanted, Math.Max(seconds, 1 / 60.0));
        group.Fly(Formation.AtOrigin(e.Speed.Value, turn, at.Position - own.Centre), turn);
    }

    /// <summary>The opening it should go into now, if it is its turn.</summary>
    private Mouth? NextIn(Escort e, bool playerInside, IReadOnlyCollection<Wormhole> holes, double now)
    {
        Wormhole? hole = holes.FirstOrDefault(h => h.Drive == e.Drive && !h.IsGate && h.DarkSeconds == null && !h.Closing && h != e.Last && h.Mouths[0].Cycle is var c && c.Formed(h.Mouths[0].Age(now)) && c.Admits(h.Mouths[0].Age(now), 0));
        if (hole == null)
            return null;
        if (e.Leads)
            return hole.Mouths[0];
        if (!playerInside || !_seen.TryGetValue(e.Drive, out Seen? last))
            return null;
        // After the player, by whichever side of whichever opening they took.
        Mouth near = hole.Mouths.OrderBy(m => (m.Door.Centre - last.Centre).LengthSquared()).First();
        bool wrongWay = near.Back is { } back && Vector3D.Dot(last.Velocity, back.Door.Axis) > 0 && (near.Kind == MouthKind.Exit || Vector3D.Dot(last.Velocity, near.Door.Axis) < 0);
        return wrongWay ? near.Back : near.Enterable ? near : null;
    }

    private static Vector3D Velocity(WormholeDriveComponent drive) => drive.Grid.Entity.Data.TryGet<Keen.VRage.Physics.Data.RigidBodyData>(out var body) ? (Vector3D)body.LinearVelocity : Vector3D.Zero;

    private static Vector3D Up(WormholeDriveComponent drive, Vector3D forward)
    {
        Vector3D up = Vector3D.Transform(Vector3D.Up, drive.Grid.Entity.Data.GetWorldTransform().Orientation);
        return Math.Abs(Vector3D.Dot(up, forward)) < 0.9 ? up : Math.Abs(forward.Y) < 0.9 ? Vector3D.Up : Vector3D.Right;
    }

    private static Vector3D Right(WormholeDriveComponent drive, Vector3D forward) => Vector3D.Normalize(Vector3D.Cross(forward, Up(drive, forward)));

    private static Quaternion Frame(Vector3D forward, Vector3D up) =>
        Quaternion.CreateFromForwardUp((Vector3)forward, (Vector3)Vector3D.Normalize(up - forward * Vector3D.Dot(up, forward)));

    private void Remove(Escort e)
    {
        _all.Remove(e);
        Close(e.Ship);
    }

    /// <summary>Only what was made with it: a player's own ship may be docked to it by now.</summary>
    private void Close(Entity ship)
    {
        List<Entity> made = _made.Remove(ship, out List<Entity>? parts) ? parts : [ship];
        if (ship.Gone() || ship.TryGet<CubeGridComponent>() is not { } grid)
            return;
        foreach (Entity part in grid.GetAllGridsInShip().Append(ship).Distinct().ToArray())
            if (!part.Gone() && made.Contains(part))
                session.MarkEntityForClose(part);
    }

    /// <summary>Escorts that were about when the world was last saved.</summary>
    private void SweepOld()
    {
        List<Entity> old = session.GetEntitiesOfType<CubeGridComponent>().Where(g => !g.Gone() && g.Get<CubeGridComponent>().DisplayName.RawText == Called).ToList();
        foreach (Entity ship in old)
            session.MarkEntityForClose(ship);
        if (old.Count > 0)
            Log.Write($"{old.Count} test escorts left over in this world were removed.");
    }

    private void Say(WormholeDriveComponent drive, string text) =>
        news.ToPeople(Travellers.Gather(session, drive.Grid.Entity).People, new News { Notice = new Notice("Escorts", text, Tone.Info) });
}
