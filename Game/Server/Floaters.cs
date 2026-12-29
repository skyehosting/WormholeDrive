using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.Replications.FailureStrategies;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// People on their jetpacks in a tunnel. They fly freely between the ships in it, and travel with whichever ship they are
/// aboard, or else stay in the tunnel until the last ship leaves: they are never pulled along by one they have left.
/// </summary>
internal sealed class Floaters(ServerNews news)
{
    /// <summary>Whose dampeners we switched off, and since when they are out of the tunnel again.</summary>
    private readonly Dictionary<Entity, double?> _loose = new();

    public void Tick(IReadOnlyCollection<Trip> trips, double now, double seconds)
    {
        foreach (var lane in trips.Where(t => t.Crossing == null && t.Voyage != null && t.Stage != TripStage.Done && t.Group.Alive).GroupBy(t => t.Lane).ToList())
        {
            List<Trip> here = lane.ToList();
            List<Trip> ships = here.Where(t => t.IsShip).ToList();
            foreach (Trip trip in here)
                foreach (Entity person in trip.Group.People.ToList())
                    Look(person, trip, ships, now, seconds);
        }
        GiveBack(now);
    }

    private void Look(Entity person, Trip trip, List<Trip> ships, double now, double seconds)
    {
        if (person.Data.Has<EntityParentData>() || !person.Data.TryGet<WorldTransform>(out WorldTransform at) || TransitLanes.LaneAt(at.Position) != trip.Lane)
        {
            trip.Group.Afloat.Remove(person); // seated: part of the ship
            return;
        }
        // Just taken in, everyone is held where they are; and one alone is first flown up to the others.
        double t = now - trip.StartedAt;
        if (t < 1 || !trip.IsShip && t < trip.Course.Gliding)
            return;
        Vector3D axis = Vector3D.Normalize(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame));
        (Trip Ship, double Far)? near = null;
        foreach (Trip ship in ships)
            if (ship.Group.Distance(at.Position) is var far && (near == null || far < near.Value.Far))
                near = (ship, far);

        if (near is { Far: <= 2.5 } aboard)
        {
            trip.Group.Afloat.Remove(person);
            if (aboard.Ship != trip)
                Join(person, trip, aboard.Ship, now);
            Lock(person, aboard.Ship);
            return;
        }
        // Theirs is leaving and they aren't by it: they stay, with the next that is still some way from the exit.
        if (trip.IsShip && Drift.LeftBehind(trip.Voyage!.Remaining(now), trip.Course.Running, trip.Group.Distance(at.Position), shut: trip.Drop != null)
            && ships.Where(s => s != trip && s.Drop == null && s.Voyage!.Remaining(now) > trip.Voyage.Remaining(now) + 0.2).OrderBy(s => s.Group.Distance(at.Position)).FirstOrDefault() is { } next)
        {
            trip.Group.Afloat.Remove(person);
            Join(person, trip, next, now);
            trip = next;
        }
        if (trip.IsShip)
            trip.Group.Afloat.Add(person); // (someone alone is their own trip)

        Vector3D middle = TransitLanes.PositionOf(trip.Lane), out1 = at.Position - middle;
        Vector3D aside = out1 - axis * Vector3D.Dot(out1, axis), tunnel = axis * trip.Cruise;
        double along = Vector3D.Dot(out1, axis), beyond = 0;
        if (ships.Count > 0)
        {
            double first = ships.Max(s => Vector3D.Dot(s.Group.Root.Data.GetWorldTransform().Position - middle, axis)), last = ships.Min(s => Vector3D.Dot(s.Group.Root.Data.GetWorldTransform().Position - middle, axis));
            beyond = along > first ? along - first : along < last ? along - last : 0;
        }
        bool byShip = near is { Far: < Drift.Lock };
        if (byShip)
            Lock(person, near!.Value.Ship);
        else if (person.Data.Has<DampeningData>())
        {
            // The game would brake them against space, and the tunnel would leave them behind.
            person.Data.ToggleDampeners(clearRelativeDampeners: false);
            person.TryGet<CharacterMovementComponent>()?.RequestRelativeDampenerClearInternal();
            _loose[person] = null;
        }
        if (!person.Data.TryGet<RigidBodyData>(out RigidBodyData body))
            return;
        bool thrusting = person.Data.TryGet<ControlData>(out ControlData input) && input.Movement.LengthSquared() > 0.01f;
        Vector3D against = (Vector3D)body.LinearVelocity - tunnel;
        Vector3D wanted = Drift.Speed(against, aside, trip.TunnelRadius, axis, beyond, braking: _loose.ContainsKey(person) && !byShip && !thrusting, seconds);
        if ((wanted - against).LengthSquared() > 1e-6)
            person.Data.TryWrite(new RigidBodyData((Vector3)(tunnel + wanted), body.AngularVelocity));
    }

    /// <summary>They travel with another ship from now on, and their game shows them its way to the exit.</summary>
    private void Join(Entity person, Trip from, Trip to, double now)
    {
        from.Group.Leave([person]);
        to.Group.Add(person);
        if (to.News is { } ride)
            news.ToPeople([person], new News { Ride = ride with { Age = now - to.StartedAt, Changed = true } });
        Log.Write($"Trip {from.Id}: someone crossed over to the ship of trip {to.Id}.");
    }

    /// <summary>By a ship the game's own dampeners do it, against that ship. Set only if they are on (or were before we switched them off).</summary>
    private void Lock(Entity person, Trip ship)
    {
        bool ours = _loose.Remove(person);
        bool locked = person.Data.TryGet<RelativeDampeningData>(out var to) && ship.Group.Grids.Any(g => g.DEntity == to.Target);
        if (locked || !ours && (!person.Data.Has<DampeningData>() || person.Data.Has<RelativeDampeningData>()))
            return; // theirs to choose
        person.TryGet<CharacterMovementComponent>()?.RequestRelativeDampenerSetInternal(new SkipOnReplicationFail<Entity>(ship.Group.Root));
    }

    /// <summary>Once out in the world, and clear of the exit, their dampeners are as they were.</summary>
    private void GiveBack(double now)
    {
        foreach ((Entity person, double? since) in _loose.ToList())
        {
            if (person.Gone())
                _loose.Remove(person);
            else if (!person.Data.TryGet<WorldTransform>(out WorldTransform at) || TransitLanes.LaneAt(at.Position) < 0)
            {
                if (since == null)
                    _loose[person] = now;
                else if (now - since > 5)
                {
                    _loose.Remove(person);
                    if (!person.Data.Has<DampeningData>())
                        person.Data.Set(default(DampeningData));
                }
            }
        }
    }
}
