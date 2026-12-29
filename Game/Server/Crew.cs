using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Character;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Keeps whoever isn't seated in their place aboard while their ship is moved and flown. In the step after a move the game's
/// walking still goes by the floor as it was before, and slides them across the deck: whoever stood still is put back exactly
/// where they stood, whoever walks keeps what they walked (<see cref="Foothold"/>). Later on only a throw is undone. Each one's
/// place is seen from the grid they stand on (else the leading ship), and they are given the speed that floor has where they
/// are, its turning too.
/// </summary>
internal sealed class Crew(Travellers group)
{
    /// <summary>Someone's place: the grid it is seen from, and whether they stood on their feet as the ship was moved (only then are they held).</summary>
    private sealed record Place(Entity Floor, Foothold Hold, bool Stood);

    private readonly Dictionary<Entity, Place> _places = new();
    private double _movedAt = double.NegativeInfinity;
    private bool _failed;

    public Travellers Group { get; } = group;
    /// <summary>For the log: how often someone was put back, and the furthest anyone had got.</summary>
    public int PutBack { get; private set; }
    public double Furthest { get; private set; }

    /// <summary>The ship has just been moved, everyone with it: this is where they belong.</summary>
    public void Moved(double now)
    {
        _movedAt = now;
        _places.Clear();
        Keep(now, 0);
    }

    /// <summary>It is only now that they were moved (docked ships go in the game's own step): they belong where they stood before it.</summary>
    public void Landed(double now)
    {
        _movedAt = now;
        foreach ((Entity person, Place place) in _places.ToList())
            _places[person] = place with { Hold = new Foothold(place.Hold.Place, now) };
        Keep(now, 0);
    }

    /// <summary>After each step of the world. Never throws: whoever can't be looked after is left as they are.</summary>
    public void Keep(double now, double seconds)
    {
        Entity ship = Group.Root;
        if (ship.Gone() || ship.TryGet<CubeGridComponent>() == null)
            return; // (someone on their own is their own ship)
        foreach (Entity person in Group.People.ToList())
        {
            try
            {
                Look(person, now, seconds);
            }
            catch (Exception ex)
            {
                _places.Remove(person);
                if (!_failed)
                    SE2Core.Log.Write($"Someone aboard couldn't be kept in their place, they go on as the game has them: {ex.Message}");
                _failed = true;
            }
        }
    }

    private void Look(Entity person, double now, double seconds)
    {
        if (person.Data.Has<EntityParentData>() || Group.Afloat.Contains(person) || !person.Data.TryGet<WorldTransform>(out WorldTransform here))
        {
            _places.Remove(person); // seated, part of the ship; or flying about, as they please
            return;
        }
        if (!_places.TryGetValue(person, out Place? place) || place.Floor.Gone() || !place.Floor.Data.TryGet<WorldTransform>(out _))
        {
            Entity floor = FloorOf(person);
            _places[person] = new Place(floor, new Foothold(Seen(floor.Data.GetWorldTransform(), here.Position), _movedAt), OnFeet(person));
            return;
        }
        WorldTransform at = place.Floor.Data.GetWorldTransform();
        RigidBodyData moves = place.Floor.Data.TryGet(out RigidBodyData body) ? body : default;
        Vector3D spot = Seen(at, here.Position);
        bool footed = place.Stood && OnFeet(person);
        (Footfall what, Vector3D to) = place.Hold.Step(spot, now, seconds, footed, Walking(person), moves.LinearVelocity.Length());
        if (what != Footfall.Stay)
        {
            PutBack++;
            Furthest = Math.Max(Furthest, (spot - to).Length());
            var back = new WorldTransform(at.Position + Vector3D.Transform(to, at.Orientation), here.Orientation);
            // A small put-back is written in place, so the player's game corrects smoothly; a teleport makes it drop what it
            // predicted and wait, which is only worth it for someone metres out.
            if (what == Footfall.Nudge)
                person.Data.SetWorldTransform(in back);
            else
                person.Data.Teleport(in back);
            person.Data.TryWrite(new RigidBodyData(FloorSpeed(place.Floor, at, moves, person, back), Vector3.Zero));
            return;
        }
        // Whoever isn't held, and goes faster against the floor than anyone does by themselves, gets the floor's speed back.
        if (!(footed && place.Hold.Watching(now)) && person.Data.TryGet<RigidBodyData>(out RigidBodyData own)
            && FloorSpeed(place.Floor, at, moves, person, here) is var along && Footing.Flung(own.LinearVelocity - along, now - _movedAt))
            person.Data.TryWrite(new RigidBodyData(along, Vector3.Zero));
    }

    /// <summary>The grid someone stands on, if it travels with them; else the leading ship.</summary>
    private Entity FloorOf(Entity person)
    {
        if (person.TryGet<CharacterSupportTrackerComponent>()?.SupportingEntities is { Count: > 0 } under)
            foreach (Entity grid in under)
                if (!grid.Gone() && grid.TryGet<CubeGridComponent>() != null && Group.Members.Contains(grid))
                    return grid;
        return Group.Root;
    }

    /// <summary>Whether they stand on their feet (or hold a ladder), rather than being in the air or flying.</summary>
    private static bool OnFeet(Entity person) => person.Data.TryGet(out CharacterPhysicsState state)
        ? state.State is CharacterState.OnGround or CharacterState.Climbing
        : person.TryGet<CharacterSupportTrackerComponent>() is { SupportingEntities.Count: > 0 };

    /// <summary>Whether they walk, run or jump by themselves this moment: by what the player asks for, or by what the game's walking was given of it.</summary>
    private static bool Walking(Entity person) =>
        person.Data.TryGet(out ControlData input) && input.Movement.LengthSquared() > 1e-4f
        || person.Data.TryGet(out CharacterPhysicsData legs) && (Math.Abs(legs.InputFB) > 1e-3f || Math.Abs(legs.InputLR) > 1e-3f)
        || person.Data.TryGet(out AdvancedCharacterControlData more) && more.IsJumping;

    /// <summary>Where a spot is, seen from a grid: from its own origin, in its own directions.</summary>
    private static Vector3D Seen(in WorldTransform at, Vector3D spot) => Vector3D.Transform(spot - at.Position, Quaternion.Inverse(at.Orientation));

    /// <summary>How fast the floor goes where someone stands at <paramref name="where"/>: the grid's own speed (that of its centre of
    /// mass) and its turning round that centre, taken at the person's own centre of mass.</summary>
    private static Vector3 FloorSpeed(Entity floor, in WorldTransform at, in RigidBodyData moves, Entity person, in WorldTransform where)
    {
        Vector3D centre = at.Position + Vector3D.Transform(floor.Data.TryGet(out RigidBodyMassProperties heavy) ? (Vector3D)heavy.CenterOfMass : Vector3D.Zero, at.Orientation);
        Vector3D body = where.Position + Vector3D.Transform(person.Data.TryGet(out RigidBodyMassProperties own) ? (Vector3D)own.CenterOfMass : Vector3D.Zero, where.Orientation);
        return (Vector3)Footing.FloorSpeed((Vector3D)moves.LinearVelocity, (Vector3D)moves.AngularVelocity, centre, body);
    }
}
