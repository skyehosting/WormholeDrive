using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks.Wheels;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Who is about on this player's way through a wormhole: near the opening, near the exit, or in a lane. Looked for four times a second, and
/// told apart as the server does as it takes one in (Server/Travellers.cs), so that what goes together is drawn together. Never a station.
/// </summary>
internal sealed class ShipsAbout(Session session, Solids solids)
{
    private const double Every = 0.25;                   // seconds between looks
    private const double Near = 2_000;                   // metres from an opening
    private const double Room = 2, Person = 15, Craft = 4; // metres round a ship's outline, m/s against it: who counts as aboard (Travellers.AddLoose)

    private List<Party> _all = [];
    private double _lookedAt = double.NegativeInfinity;

    public IReadOnlyList<Party> All => _all;
    public Party? Of(Entity e) => _all.FirstOrDefault(p => p.Parts.Contains(e));

    public void Forget() => (_all, _lookedAt) = ([], double.NegativeInfinity);

    /// <param name="drawn">Whether one is drawn away from its place: whatever belonged to it as that began stays with it until it is over, even if it comes off.</param>
    public void Look(double now, Way entrance, Way? exit, Func<Party, bool> drawn)
    {
        if (now >= _lookedAt && now - _lookedAt < Every)
            return;
        _lookedAt = now;
        var known = new Dictionary<DEntity, Entity>();
        var grids = new List<Entity>();
        var people = new List<Entity>();
        var hanging = new List<(Entity It, Entity On)>();
        var free = new HashSet<Entity>();
        foreach (Entity e in session.GetEntitiesOfType<RootEntityRenderComponent>())
        {
            if (e.Gone() || e.GetTopLevelParent() is not { } top || !About(top.Data.GetWorldTransform().Position, entrance, exit))
                continue;
            known[e.DEntity] = e;
            free.Add(e);
            if (top != e)
                hanging.Add((e, top));
            else if (e.TryGet<CharacterComponent>() != null)
                people.Add(e);
            else if (e.TryGet<CubeGridComponent>() != null && !solids.IsStation(e, now))
                grids.Add(e);
        }
        // (Looked up once: in a field of wrecks every one of them is asked for by every other.)
        Dictionary<Entity, Loose> loose = grids.Concat(people).ToDictionary(e => e, Loose.Of);
        grids = grids.OrderByDescending(Volume).ToList();
        Dictionary<Entity, Outline?> shapes = people.Count == 0 ? [] : grids.ToDictionary(g => g, Outline.Of);
        ILookup<Entity, Entity> locked = grids.SelectMany(g => LockedTo(g).SelectMany(on => new[] { (It: g, On: on), (It: on, On: g) })).ToLookup(l => l.It, l => l.On);
        Dictionary<Entity, Entity?> with = people.ToDictionary(p => p, GoesWith);

        var all = new List<Party>();
        foreach (Party party in _all.Where(p => p.Lives()).OrderByDescending(drawn).ThenByDescending(p => Volume(p.Main)))
        {
            // (One that is drawn elsewhere keeps all it had; any other is put together anew, and keeps only what it goes by.)
            party.Forget(drawn(party) ? e => e.Gone() : _ => true);
            free.ExceptWith(party.Parts);
            if (free.Contains(party.Main) || party.Parts.Contains(party.Main))
                Gather(party);
        }
        foreach (Entity grid in grids.Where(free.Contains).Concat(people.Where(free.Contains)))
            if (free.Contains(grid))
                Gather(new Party(grid));
        foreach (Party party in all)
        {
            Vector3D at = party.Main.Data.GetWorldTransform().Position;
            party.Measure(exit is { } e && TransitLanes.LaneAt(at) < 0 && (at - e.Middle).LengthSquared() < (at - entrance.Middle).LengthSquared() ? e.Axis : entrance.Axis);
        }
        _all = all;

        void Gather(Party party)
        {
            all.Add(party);
            if (party.Main.TryGet<CubeGridComponent>() == null)
                Take(party.Main, grid: false);
            else
            {
                Join(party.Main);
                IReadOnlyList<Outline> outlines = party.Outlines();
                foreach (Entity craft in grids.Where(g => free.Contains(g) && outlines.Any(o => o.Holds(loose[g], Room, Craft))).ToList())
                    Join(craft);
                foreach (Entity grid in party.Grids)
                    if (!grid.Gone())
                        foreach (DEntity wheel in GridWheelsAttachmentKey.GetWheelsAttachedToGrid(grid.Data))
                            if (known.TryGetValue(wheel, out Entity? found))
                                Take(found, grid: false);
                foreach (Entity person in people)
                    if (with[person] is { } on && party.Parts.Contains(on))
                        Take(person, grid: false);
            }
            // What hangs on any of these and yet has a picture of its own: a tool in the hand, a turning magazine.
            foreach ((Entity it, Entity on) in hanging)
                if (party.Parts.Contains(on))
                    Take(it, grid: false);

            // (With all that is hinged, docked or locked to it, and to that again: the server takes it all in at once.)
            void Join(Entity grid)
            {
                var met = new HashSet<Entity> { grid };
                var next = new Queue<Entity>(met);
                while (next.TryDequeue(out Entity? it))
                {
                    Take(it, grid: true);
                    foreach (Entity on in it.Get<CubeGridComponent>().GetAllGridsInShip().Concat(locked[it]))
                        if (loose.ContainsKey(on) && on.TryGet<CubeGridComponent>() != null && met.Add(on)) // (never by way of a station)
                            next.Enqueue(on);
                }
            }
            void Take(Entity e, bool grid)
            {
                if (free.Remove(e))
                    party.Add(e, grid);
            }
        }

        // What somebody sits in, stands on or is dampened to, as far as this game knows; else the smallest ship about them: where the outlines of two
        // ships reach into each other, the one they are in must never be drawn away from under them for the other's sake.
        Entity? GoesWith(Entity person)
        {
            if (person.Data.TryGet(out EntityParentData seat))
                return known.GetValueOrDefault(seat.ParentEntity);
            if (person.TryGet<CharacterSupportTrackerComponent>()?.SupportingEntities.FirstOrDefault(on => free.Contains(on) && on.TryGet<CharacterComponent>() == null) is { } under)
                return under;
            if (person.Data.TryGet(out RelativeDampeningData locked) && known.TryGetValue(locked.Target, out Entity? target))
                return target;
            return grids.LastOrDefault(g => shapes[g]?.Holds(loose[person], Room, Person) == true); // (the biggest come first)
        }
    }

    /// <summary>What a grid holds on to with its magnets: the game doesn't count that as one ship (GetAllGridsInShip), as it does what hangs on a connector or a hinge.</summary>
    internal static List<Entity> LockedTo(Entity grid)
    {
        var all = new List<Entity>();
        foreach (IParkingBrake brake in grid.Get<CubeGridComponent>().ParkingBrakes)
        {
            try
            {
                if (brake is { IsParked: true, EntityParkedOn: { } on })
                    all.Add(on);
            }
            catch (Exception)
            {
                // (what it held on to is just going)
            }
        }
        return all;
    }

    private static bool About(Vector3D at, Way entrance, Way? exit) =>
        TransitLanes.LaneAt(at) >= 0 || (at - entrance.Middle).LengthSquared() < Near * Near || exit is { } e && (at - e.Middle).LengthSquared() < Near * Near;

    public static double Volume(Entity grid) => grid.Data.TryGet<BoundingBoxData>(out BoundingBoxData box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0;
}
