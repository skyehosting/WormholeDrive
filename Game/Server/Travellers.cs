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
using Keen.VRage.Multiplayer.Replications.FailureStrategies;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Components;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Everything that goes through a wormhole together: a ship, whatever is docked or hinged to it, whoever sits or stands in it
/// (the same search the game's fast travel uses), anyone flying alongside with their jetpack's dampeners locked to it, and
/// whatever that search misses aboard: a person in mid-jump or afloat in a corridor, a rover parked loose in the hangar.
/// </summary>
internal sealed class Travellers
{
    private readonly List<Entity> _members;

    /// <summary>Those among them who have left the ship and fly about the tunnel by themselves.</summary>
    public HashSet<Entity> Afloat { get; } = new();

    public Entity Root { get; }
    public IReadOnlyList<Entity> Members => _members;
    public bool HasStatic { get; }

    private Travellers(Entity root, List<Entity> members, bool hasStatic)
    {
        Root = root;
        _members = members;
        HasStatic = hasStatic;
    }

    /// <summary>True when the body that touched off the search is a person standing in or on a ship: the ship goes, not them.</summary>
    public bool AboardShip(Entity body) => body.TryGet<CharacterComponent>() != null && Grids.Any();

    /// <summary>Just these, the first of them leading.</summary>
    public static Travellers Of(IReadOnlyList<Entity> these) => new(these[0], these.ToList(), these.Any(IsStatic));

    /// <summary>Only what is fixed, docked or seated to it.</summary>
    public static Travellers Joined(Session session, Entity root) => Led(root, Connected(session, root));

    /// <param name="besides">Those who go by themselves: however near they are, they are nobody's cargo.</param>
    public static Travellers Gather(Session session, Entity root, HashSet<Entity>? besides = null)
    {
        var found = new HashSet<Entity>(Connected(session, root));
        // Jetpacks dampened relative to the ship follow it in the game too; here they go along.
        var bodies = new HashSet<Keen.VRage.DCS.Accessors.DEntity>(found.Select(e => e.DEntity));
        foreach (Entity character in session.GetEntitiesOfType<CharacterComponent>())
            if (!found.Contains(character) && character.Data.TryGet<RelativeDampeningData>(out var dampening) && bodies.Contains(dampening.Target))
                found.Add(character);
        AddLoose(session, found, besides ?? []);
        return Led(root, found);
    }

    private static Travellers Led(Entity root, IReadOnlyCollection<Entity> found)
    {
        bool hasStatic = found.Any(IsStatic);
        // The biggest grid leads: its pilot steers, and the trip lasts as long as it does.
        Entity lead = found.Where(e => e.TryGet<CubeGridComponent>() != null)
            .OrderByDescending(e => e.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0)
            .FirstOrDefault() ?? root;
        return new Travellers(lead, found.ToList(), hasStatic);
    }

    /// <summary>What is inside the outline of a ship and moves along with it, though nothing joins the two.</summary>
    private static void AddLoose(Session session, HashSet<Entity> found, HashSet<Entity> besides)
    {
        const double room = 2, personSpeed = 15, craftSpeed = 4; // metres round the outline; m/s against the ship
        var ships = new List<(WorldTransform At, BoundingBoxD Box, Vector3 Speed)>();
        foreach (Entity ship in found)
            if (ship.TryGet<CubeGridComponent>() != null && !IsStatic(ship) && ship.Data.TryGet<WorldTransform>(out WorldTransform at)
                && ship.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid)
                ships.Add((at, new BoundingBoxD((Vector3D)box.BoundingBox.Min - new Vector3D(room), (Vector3D)box.BoundingBox.Max + new Vector3D(room)),
                    ship.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? body.LinearVelocity : Vector3.Zero));
        if (ships.Count == 0)
            return;
        bool Aboard(Entity e, double speed)
        {
            if (!e.Data.TryGet<WorldTransform>(out WorldTransform at))
                return false;
            Vector3 moves = e.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? body.LinearVelocity : Vector3.Zero;
            return ships.Any(s => (moves - s.Speed).LengthSquared() < speed * speed
                && s.Box.Contains(Vector3D.Transform(at.Position - s.At.Position, Quaternion.Inverse(s.At.Orientation))));
        }
        var bodies = new HashSet<Keen.VRage.DCS.Accessors.DEntity>(found.Select(e => e.DEntity));
        foreach (Entity person in session.GetEntitiesOfType<CharacterComponent>())
            if (!found.Contains(person) && !besides.Contains(person) && !person.Gone()
                && person.TryGet<CharacterSupportTrackerComponent>() is not { SupportingEntities.Count: > 0 }            // stands on something else: on the ship itself they were found before
                && !(person.Data.TryGet<EntityParentData>(out var seat) && !bodies.Contains(seat.ParentEntity))          // sits in another ship
                && !(person.Data.TryGet<RelativeDampeningData>(out var locked) && !bodies.Contains(locked.Target))       // flies along with another
                && Aboard(person, personSpeed))
                found.Add(person);
        foreach (Entity craft in session.GetEntitiesOfType<CubeGridComponent>().ToList())
        {
            if (found.Contains(craft) || besides.Contains(craft) || craft.Gone() || IsStatic(craft) || !Aboard(craft, craftSpeed))
                continue;
            List<Entity> all = Connected(session, craft);
            if (!all.Any(IsStatic))
                found.UnionWith(all);
        }
    }

    /// <summary>
    /// Whether something near a mouth is being carried by a ship it isn't fixed to: a person afloat in a corridor or flying
    /// along with their dampeners locked to it, a rover loose in a hangar. It goes when the ship goes, never ahead of it.
    /// </summary>
    /// <param name="axis">The way in: a ship that isn't going there carries nobody in, however near it is.</param>
    public static bool IsCarried(Session session, Entity body, Vector3D axis)
    {
        bool person = body.TryGet<CharacterComponent>() != null;
        if (!body.Data.TryGet<WorldTransform>(out WorldTransform here))
            return false;
        RelativeDampeningData locked = default;
        bool follows = person && body.Data.TryGet(out locked);
        double own = Volume(body), speed = person ? 15 : 4;
        Vector3 moves = body.Data.TryGet<RigidBodyData>(out RigidBodyData mine) ? mine.LinearVelocity : Vector3.Zero;
        foreach (Entity ship in session.GetEntitiesOfType<CubeGridComponent>())
        {
            if (ship == body || ship.Gone() || IsStatic(ship))
                continue;
            if (follows && ship.DEntity == locked.Target)
                return true;
            if (!ship.Data.TryGet<WorldTransform>(out WorldTransform at) || !ship.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid || !person && Volume(ship) <= own)
                continue;
            Vector3 with = ship.Data.TryGet<RigidBodyData>(out RigidBodyData other) ? other.LinearVelocity : Vector3.Zero;
            if (Vector3D.Dot((Vector3D)with, axis) < 0.2)
                continue;
            var room = new BoundingBoxD((Vector3D)box.BoundingBox.Min - new Vector3D(1), (Vector3D)box.BoundingBox.Max + new Vector3D(1));
            if ((moves - with).LengthSquared() < speed * speed && room.Contains(Vector3D.Transform(here.Position - at.Position, Quaternion.Inverse(at.Orientation))))
                return true;
        }
        return false;
    }

    private static double Volume(Entity e) => e.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0;

    /// <summary>Leaves out whoever is on another trip already. False when that is the leading one itself.</summary>
    public bool LeaveOut(ISet<Entity> busy)
    {
        bool InLane(Entity e) => busy.Contains(e) || e.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) >= 0;
        if (Root.Gone() || InLane(Root))
            return false;
        _members.RemoveAll(e => e.Gone() || InLane(e));
        return true;
    }

    /// <summary>Whether a ship hangs on something that can't move, by a connector or a landing gear.</summary>
    public static bool IsHeld(Session session, Entity ship) => ship.InWorld(session) && session.Get<IFindConnectedEntities>().IsConnectedToStaticEntity(ship);

    private static List<Entity> Connected(Session session, Entity root)
    {
        if (!root.InWorld(session))
            return [root];
        var found = new List<Entity>();
        using var buffer = Keen.VRage.Library.Memory.Buffer.Inline8<Entity>("Wormhole.Travellers");
        session.Get<IFindConnectedEntities>().FindConnectedEntities(root, buffer, new IFindConnectedEntities.SearchArguments
        {
            IncludeRoot = true,
            IncludeSeatable = true,
            IncludeSupported = new IFindConnectedEntities.IncludeSupportedArguments(enabled: true) { CharacterToStaticSupport = false },
            IncludeConstrained = true,
        });
        foreach (Entity entity in buffer)
            found.Add(entity);
        return found;
    }

    /// <summary>
    /// People afloat aboard brake against the ship from now on, not against space: otherwise, set moving again at the exit,
    /// they would stop where they are and the ship would fly on without them.
    /// </summary>
    public void SteadyTheFloating()
    {
        if (Root.Gone() || Root.TryGet<CubeGridComponent>() == null)
            return;
        foreach (Entity person in People.ToList())
            if (!person.Data.Has<EntityParentData>() && person.Data.Has<DampeningData>() && !person.Data.Has<RelativeDampeningData>())
                person.TryGet<CharacterMovementComponent>()?.RequestRelativeDampenerSetInternal(new SkipOnReplicationFail<Entity>(Root));
    }

    /// <summary>
    /// At the exit, people who were braking against the ship brake against space again, so they can fly off freely. Not those whose
    /// player has left the game: nobody is there to fly off, and braking against space they could be left behind as the ship flies
    /// on. They go on with the ship until they are back (<see cref="LetGo"/>).
    /// </summary>
    /// <returns>Those who still brake against the ship because they are out of the game.</returns>
    public List<Entity> ReleaseTheFloating()
    {
        var kept = new List<Entity>();
        foreach (Entity person in People.ToList())
            if (!person.Gone() && !person.Data.Has<EntityParentData>() && person.Data.Has<RelativeDampeningData>())
            {
                if (InGame(person))
                    LetGo(person);
                else
                    kept.Add(person);
            }
        return kept;
    }

    /// <summary>One who was carried on with the ship while out of the game brakes against space again, as the others did at the exit.</summary>
    public static void LetGo(Entity person) => person.TryGet<CharacterMovementComponent>()?.RequestRelativeDampenerClearInternal();

    /// <summary>Everyone else who is in a lane, so no one is left behind there when the trip ends.</summary>
    /// <param name="others">The leading ships of the other trips in the same tunnel, with everything that is theirs.</param>
    public void TakeAlong(Session session, int lane, IReadOnlyCollection<Travellers>? others = null)
    {
        var taken = new HashSet<Entity>(others == null ? [] : others.SelectMany(o => (IEnumerable<Entity>)o.Members));
        bool Nearer(Vector3D at)
        {
            if (others == null || Root.Gone())
                return true;
            double mine = (Root.Data.GetWorldTransform().Position - at).LengthSquared();
            foreach (Travellers o in others)
                if (!o.Root.Gone() && (o.Root.Data.GetWorldTransform().Position - at).LengthSquared() < mine)
                    return false;
            return true;
        }
        foreach (Entity e in session.GetEntitiesOfType<CharacterComponent>().Concat(session.GetEntitiesOfType<CubeGridComponent>()))
            if (!_members.Contains(e) && !taken.Contains(e) && e.Data.TryGet<WorldTransform>(out var at) && TransitLanes.LaneAt(at.Position) == lane && Nearer(at.Position))
                _members.Add(e);
    }

    public bool Alive => !Root.Gone() && Root.Data.TryGet<WorldTransform>(out _);

    public IEnumerable<Entity> Grids => _members.Where(e => !e.Gone() && e.TryGet<CubeGridComponent>() != null);
    public IEnumerable<Entity> People => _members.Where(e => !e.Gone() && e.TryGet<CharacterComponent>() != null);

    /// <summary>The outline of everything travelling, seen along <paramref name="forward"/>.</summary>
    /// <param name="turn">As if all of it had been turned so, about the leading ship.</param>
    public ShipProfile Measure(Vector3D forward, Quaternion? turn = null)
    {
        var corners = new List<Vector3D>();
        Vector3D about = turn != null && !Root.Gone() ? Root.Data.GetWorldTransform().Position : default;
        Span<Vector3> eight = stackalloc Vector3[8];
        foreach (Entity e in _members)
        {
            if (e.Gone() || Afloat.Contains(e) || !e.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            BoundingBox box = e.Data.TryGet<BoundingBoxData>(out var data) && data.BoundingBox.IsValid
                ? data.BoundingBox : BoundingBox.CreateFromHalfExtent(Vector3.Zero, 0.6f);
            box.GetCorners(eight);
            foreach (Vector3 corner in eight)
            {
                Vector3D spot = at.Position + Vector3D.Transform((Vector3D)corner, at.Orientation);
                corners.Add(turn is { } by ? about + Vector3D.Transform(spot - about, by) : spot);
            }
        }
        return ShipProfile.Measure(forward, corners);
    }

    /// <summary>
    /// Puts everything at the same place relative to <paramref name="to"/> as it was to <paramref name="from"/>, at once, and
    /// sets it moving. Marked as a teleport, so every player's game shows it there without sliding it across.
    /// </summary>
    /// <param name="adrift">Pieces that keep what speed they had against the ship.</param>
    public void Move(in WorldTransform from, in WorldTransform to, Vector3 velocity, IReadOnlyCollection<Entity>? adrift = null)
    {
        Vector3 led = (Vector3)Velocity;
        Quaternion turned = to.Orientation * Quaternion.Inverse(from.Orientation);
        foreach (Entity e in _members)
        {
            if (e.Gone() || !e.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            var relative = (RelativeTransform)WorldTransform.GetRelativeTransform(at, from);
            bool loose = adrift?.Contains(e) == true && e.Data.TryGet<RigidBodyData>(out _);
            RigidBodyData had = loose ? e.Data.Get<RigidBodyData>() : default;
            e.Data.Teleport(relative * to);
            e.Data.TryWrite(loose ? new RigidBodyData(velocity + Vector3.Transform(had.LinearVelocity - led, turned), Vector3.Transform(had.AngularVelocity, turned)) : new RigidBodyData(velocity, Vector3.Zero));
        }
    }

    /// <summary>How far a spot is from the ship's outline, in metres; 0 inside it.</summary>
    public double Distance(Vector3D spot)
    {
        double nearest = double.PositiveInfinity;
        foreach (Entity grid in Grids)
        {
            if (!grid.Data.TryGet<WorldTransform>(out WorldTransform at) || !grid.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
                continue;
            Vector3D local = Vector3D.Transform(spot - at.Position, Quaternion.Inverse(at.Orientation)), low = (Vector3D)box.BoundingBox.Min, high = (Vector3D)box.BoundingBox.Max;
            nearest = Math.Min(nearest, new Vector3D(Math.Max(0, Math.Max(low.X - local.X, local.X - high.X)), Math.Max(0, Math.Max(low.Y - local.Y, local.Y - high.Y)), Math.Max(0, Math.Max(low.Z - local.Z, local.Z - high.Z))).Length());
        }
        return nearest;
    }

    public void Add(Entity one)
    {
        if (!_members.Contains(one))
            _members.Add(one);
    }

    /// <summary>Those afloat come out beside the ship, not far behind it: out of the same opening, in the same moment.</summary>
    public void Gather(Vector3D middle, Vector3D axis, double halfLength)
    {
        foreach (Entity person in Afloat)
            if (!person.Gone() && person.Data.TryGet<WorldTransform>(out WorldTransform at))
            {
                double along = Vector3D.Dot(at.Position - middle, axis), to = Math.Clamp(along, -halfLength, halfLength);
                if (along != to)
                    person.Data.Teleport(new WorldTransform(at.Position + axis * (to - along), at.Orientation));
            }
        Afloat.Clear();
    }

    /// <summary>These go their own way from now on.</summary>
    public void Leave(IEnumerable<Entity> them) => _members.RemoveAll(new HashSet<Entity>(them).Contains);

    /// <summary>
    /// Only the throttle. In the tunnel a ship can't turn, so trying to (or moving the mouse) mustn't throw it out. And only
    /// while someone is at the controls: the game leaves the last throttle standing when a pilot gets up, or leaves the game. It is the leading
    /// ship's pilot who steers, and where that one has none, whoever flies them all from a ship docked to it.
    /// </summary>
    public bool Thrusting(float threshold) =>
        !Root.Gone() && (Piloted(Root) ? [Root] : Grids.Where(Piloted)).Any(g => g.Data.TryGet<ControlData>(out ControlData input) && input.Movement.LengthSquared() > threshold * threshold);

    private readonly Dictionary<Entity, List<ISeat>> _seats = new();

    /// <summary>
    /// Whether anyone sits in one of a ship's cockpits. A person is their own pilot. Someone who has left the game doesn't count: the
    /// game keeps their character in its seat for a while, but whatever key they held as they went stays held, and nobody is there to
    /// let go of it.
    /// </summary>
    private bool Piloted(Entity grid) => grid.TryGet<CubeGridComponent>() is { } ship ? Cockpits(ship).Any(s => s.Pilot is { } pilot && InGame(pilot)) : InGame(grid);

    /// <summary>Whether anyone sits in one of a ship's cockpits, in the game or not.</summary>
    public bool Seated(Entity grid) => grid.TryGet<CubeGridComponent>() is { } ship && Cockpits(ship).Any(s => s.Pilot != null);

    private List<ISeat> Cockpits(CubeGridComponent ship)
    {
        Entity grid = ship.Entity;
        if (!_seats.TryGetValue(grid, out List<ISeat>? seats))
        {
            seats = [];
            ship.VisitAllBlocksWithComponent<CockpitComponent>(c =>
            {
                if (c.Entity.AsInterface<ISeat>() is { } seat)
                    seats.Add(seat);
            });
            _seats[grid] = seats;
        }
        return seats;
    }

    private static bool _inGameUnknown;

    /// <summary>
    /// Whether the player whose character this is is still in the game. False only for one who has left it: their character stays where
    /// it was (the game's ConnectedStatusComponent says it is offline) until they come back. Anyone else, an NPC too, counts as there.
    /// </summary>
    public static bool InGame(Entity person)
    {
        try
        {
            return person.TryGet<ConnectedStatusComponent>() is not { Connected: false };
        }
        catch (Exception ex)
        {
            if (!_inGameUnknown)
                SE2Core.Log.Write($"Whether a pilot is still in the game can't be told, so every pilot counts as there: {ex.Message}");
            _inGameUnknown = true;
            return true;
        }
    }

    /// <summary>Lets go of the throttle of every ship nobody is flying (nobody in the game: see <see cref="Piloted"/>), or it would thrust on by itself.</summary>
    public void DropAbandonedControls()
    {
        foreach (Entity grid in Grids)
            if (grid.Data.TryGet<ControlData>(out ControlData input) && (input.Movement != Vector3.Zero || input.Rotation != Vector3.Zero) && !Piloted(grid))
                grid.Data.Set(default(ControlData));
    }

    /// <summary>How fast the leading ship (or the person) is going along a direction, in m/s.</summary>
    public double SpeedAlong(Vector3D axis) => !Root.Gone() && Root.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? Vector3D.Dot((Vector3D)body.LinearVelocity, Vector3D.Normalize(axis)) : 0;

    /// <summary>How fast the leading ship (or the person) is going, in m/s.</summary>
    public double Speed => !Root.Gone() && Root.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? body.LinearVelocity.Length() : 0;

    /// <summary>Undoes a move that failed part way: only what did reach the lane is put back.</summary>
    public void MoveBack(in WorldTransform from, in WorldTransform to, Vector3 velocity, int lane)
    {
        foreach (Entity e in _members)
        {
            try
            {
                if (e.Gone() || !e.Data.TryGet<WorldTransform>(out WorldTransform at) || TransitLanes.LaneAt(at.Position) != lane)
                    continue;
                var relative = (RelativeTransform)WorldTransform.GetRelativeTransform(at, from);
                e.Data.Teleport(relative * to);
                e.Data.TryWrite(new RigidBodyData(velocity, Vector3.Zero));
            }
            catch (Exception ex)
            {
                SE2Core.Log.Write($"Something was left in lane {lane}, it will be brought out at the exit: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Flies everything together as one rigid thing: the leading ship at <paramref name="velocity"/> and turning at
    /// <paramref name="turning"/>, what is docked or hinged to it round it. What turns on a rotor goes on turning. Whoever stands
    /// or floats aboard gets the push the floor where they are gets, its turning too, so nobody is thrown against a wall or left
    /// to drift across a room as the ship sways.
    /// </summary>
    public void Fly(Vector3D velocity, Vector3 turning)
    {
        if (Root.Gone() || !Root.Data.TryGet<WorldTransform>(out WorldTransform at))
            return;
        if (Root.TryGet<CubeGridComponent>() == null)
        {
            Root.Data.TryWrite(new RigidBodyData((Vector3)velocity, Vector3.Zero)); // a person on their own
            return;
        }
        // (How the leading ship went until now, before anything is written: the push is the change from that.)
        RigidBodyData led = Root.Data.TryGet<RigidBodyData>(out RigidBodyData was) ? was : default;
        Vector3D centre = CentreOf(Root, at), speed = velocity + Vector3D.Cross((Vector3D)turning, centre - at.Position);
        foreach (Entity e in _members)
        {
            if (e.Gone() || e.Data.Has<EntityParentData>() || !e.Data.TryGet<RigidBodyData>(out RigidBodyData body))
                continue;
            if (e.TryGet<CubeGridComponent>() == null)
            {
                if (!Afloat.Contains(e))
                    Carry(e, body, led, centre, speed, turning);
                continue;
            }
            WorldTransform here = e.Data.GetWorldTransform();
            Vector3D arm = CentreOf(e, here) - at.Position;
            Vector3 spin = e == Root ? turning : body.AngularVelocity - led.AngularVelocity + turning;
            e.Data.TryWrite(new RigidBodyData((Vector3)(velocity + Vector3D.Cross((Vector3D)turning, arm)), spin));
        }
    }

    /// <summary>One step of the world, in seconds.</summary>
    private const double Step = 1 / 60.0;

    /// <summary>Someone aboard gets what the floor where they are gets (<see cref="Footing.Carry"/>); what they do themselves they keep.</summary>
    /// <param name="led">How the leading ship went until now.</param>
    /// <param name="centre">Where its centre of mass is.</param>
    /// <param name="speed">How fast that centre goes from now on.</param>
    private static void Carry(Entity person, in RigidBodyData body, in RigidBodyData led, Vector3D centre, Vector3D speed, Vector3 turning)
    {
        if (!person.Data.TryGet<WorldTransform>(out WorldTransform here))
            return;
        Vector3D at = CentreOf(person, here);
        Vector3D push = Footing.Carry(Footing.FloorSpeed((Vector3D)led.LinearVelocity, (Vector3D)led.AngularVelocity, centre, at), speed, (Vector3D)turning, centre, at, Step);
        if (push.LengthSquared() > 1e-8)
            person.Data.TryWrite(new RigidBodyData(body.LinearVelocity + (Vector3)push, body.AngularVelocity));
    }

    /// <summary>Where something's centre of mass is in the world.</summary>
    private static Vector3D CentreOf(Entity e, in WorldTransform at) =>
        at.Position + Vector3D.Transform(e.Data.TryGet<RigidBodyMassProperties>(out var mass) ? (Vector3D)mass.CenterOfMass : Vector3D.Zero, at.Orientation);

    /// <summary>Its hull, block by block, for its <see cref="Bubble"/>: seen from <paramref name="middle"/>, with the way of travel as z.</summary>
    /// <param name="turn">As if it had been turned so about its middle.</param>
    public List<(Vector3D At, double Half)> Hull(Vector3D middle, Quaternion way, Quaternion? turn = null)
    {
        var cells = new Dictionary<Vector3I, (Vector3D At, double Half)>(); // one for each 2.5 m, or a great ship would take too long
        Quaternion back = Quaternion.Inverse(way) * (turn ?? Quaternion.Identity);
        foreach (Entity grid in Grids)
        {
            WorldTransform at = grid.Data.GetWorldTransform();
            foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            {
                if (block == null)
                    continue;
                BoundingBoxI box = block.AABB;
                var low = new Vector3D(box.Min.X, box.Min.Y, box.Min.Z) * 0.25;
                var high = new Vector3D(box.Max.X + 1, box.Max.Y + 1, box.Max.Z + 1) * 0.25;
                Vector3D local = Vector3D.Transform(at.Position + Vector3D.Transform((low + high) / 2, at.Orientation) - middle, back);
                var seen = new Vector3D(local.X, local.Y, -local.Z);
                var cell = new Vector3I((int)Math.Round(seen.X / 2.5), (int)Math.Round(seen.Y / 2.5), (int)Math.Round(seen.Z / 2.5));
                double half = (high - low).Length() / 2;
                if (!cells.TryGetValue(cell, out var there) || half > there.Half)
                    cells[cell] = (seen, half);
            }
        }
        return cells.Count > 0 ? cells.Values.ToList() : [(Vector3D.Zero, 1.2)];
    }

    /// <summary>
    /// Keeps everything at rest in the lane whatever the thrusters do, and eases it back to <paramref name="home"/> (where the
    /// leading one was put) if they push it off a little. With the gyros off nothing else would take off a spin either.
    /// </summary>
    public void HoldStill(Vector3D home)
    {
        if (Root.Gone() || !Root.Data.TryGet<WorldTransform>(out WorldTransform at))
            return;
        Vector3D off = home - at.Position;
        double far = off.Length();
        Vector3 back = far > 0.02 && far < 1000 ? (Vector3)(off * Math.Min(2, 5 / far)) : Vector3.Zero;
        if (Root.TryGet<CubeGridComponent>() == null)
        {
            Root.Data.TryWrite(new RigidBodyData(back, Vector3.Zero)); // a person on their own
            return;
        }
        foreach (Entity grid in Grids)
            if (grid.Data.TryGet<RigidBodyData>(out RigidBodyData body))
            {
                // What turns on a rotor or a hinge may go on turning: only the ship itself must not.
                Vector3 spin = grid == Root ? Vector3.Zero : body.AngularVelocity;
                if ((body.LinearVelocity - back).LengthSquared() > 1e-6f || (body.AngularVelocity - spin).LengthSquared() > 1e-6f)
                    grid.Data.TryWrite(new RigidBodyData(back, spin));
            }
    }

    /// <summary>Speeds everything up by the same amount, people afloat aboard too, so nobody is left behind or thrown about.</summary>
    public void Push(Vector3 more)
    {
        foreach (Entity e in _members)
            if (!e.Gone() && !e.Data.Has<EntityParentData>() && e.Data.TryGet<RigidBodyData>(out RigidBodyData body))
                e.Data.TryWrite(new RigidBodyData(body.LinearVelocity + more, body.AngularVelocity));
    }

    /// <summary>Whoever isn't seated aboard is slowed along with the ship: else a wall would do it.</summary>
    public void Restrain(Vector3D way, double most)
    {
        foreach (Entity person in People)
            if (!person.Gone() && !person.Data.Has<EntityParentData>() && person.Data.TryGet<RigidBodyData>(out RigidBodyData body)
                && Vector3D.Dot((Vector3D)body.LinearVelocity, way) - most is > 0 and var more)
                person.Data.TryWrite(new RigidBodyData(body.LinearVelocity - (Vector3)(way * more), body.AngularVelocity));
    }

    public Vector3D Velocity => !Root.Gone() && Root.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? (Vector3D)body.LinearVelocity : Vector3D.Zero;

    /// <param name="straight">Keeps it from turning as well.</param>
    public void HoldSpeed(Vector3 velocity, bool straight = false)
    {
        // Else only where it goes: which way it faces is the pilot's again.
        foreach (Entity grid in Grids)
            grid.Data.TryWrite(new RigidBodyData(velocity, !straight && grid.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? body.AngularVelocity : Vector3.Zero));
    }

    public static bool IsStatic(Entity entity) =>
        entity.AsInterface<IPhysicsMotionProvider>() is { } motion && motion.Motion == BodyArgs.Motion.Static;
}
