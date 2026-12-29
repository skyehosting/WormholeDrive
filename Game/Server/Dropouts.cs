using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Lets everybody out of a tunnel that was ended with them inside: gives each their place (<see cref="DropSpots"/>), outside of
/// planets' pull and safe zones, and lets two a tick go, so that a whole convoy doesn't make the server stumble. The trips themselves
/// stay TripRunner's.
/// </summary>
internal sealed class Dropouts(Planets planets, Space space, ServerNews news, Untold untold)
{
    private const int EachTick = 2, MostMoves = 6;
    private const double KeptAfter = 5; // seconds a place is kept once they are out
    private readonly DropSpots _spots = new();
    private double _tick;
    private int _left;

    /// <summary>Gives a trip the place where the middle of its ship comes out.</summary>
    public Vector3D Place(Trip trip, DropPlan plan, Vector3D at, double now) =>
        _spots.Keep(trip.Id, DropSpots.Outside(at, plan.Radius, Closed(now)), trip.OutAxis, plan.Back, plan.Radius);

    /// <summary>The nearest place to one where somebody may be let out: outside of planets' pull and safe zones.</summary>
    public Vector3D Outside(Vector3D at, double radius, double now) => DropSpots.Outside(at, radius, Closed(now));

    /// <summary>Whether it is this one's turn, to look for room or to come out.</summary>
    public bool Turn(double now)
    {
        if (now != _tick)
            (_tick, _left) = (now, EachTick);
        return _left-- > 0;
    }

    /// <summary>Room was found for one, perhaps some way off: another place to look at, if it can't be there. Null: it is good.</summary>
    public Vector3D? Elsewhere(Trip trip, DropPlan plan, Vector3D found, double now)
    {
        Vector3D outside = DropSpots.Outside(found, plan.Radius, Closed(now));
        if (outside == found && _spots.Clear(trip.Id, found, plan.Radius))
        {
            _spots.Hold(trip.Id, found, plan.Radius);
            return null;
        }
        plan.Moved++;
        return _spots.Keep(trip.Id, outside, trip.OutAxis, plan.Back, plan.Radius);
    }

    /// <summary>It has been sent elsewhere often enough: it comes out where its place is kept, and passes through whatever is there.</summary>
    public static bool Enough(DropPlan plan) => plan.Moved >= MostMoves;

    public void Out(Trip trip, double now) => _spots.Out(trip.Id, now + KeptAfter);

    public void Tick(double now) => _spots.Tick(now);

    /// <summary>Tells everybody aboard why they are out, and where. Whoever is out of the game reads it as they come back.</summary>
    public void Say(Trip trip, DropPlan plan, Vector3D at)
    {
        double from = (at - plan.From).Length() / 1000;
        double? left = plan.To is { } exit ? (exit - at).Length() / 1000 : null;
        List<Entity> aboard = trip.Group.People.ToList();
        news.ToPeople(aboard, new News { Notice = new Notice("Wormhole", ShutdownText.Out(plan.Why, from, left, away: false), Tone.Refused) });
        foreach (Entity person in aboard.Where(p => !Travellers.InGame(p)))
            if (person.TryGet<OwnershipComponent>() is { } owned)
                untold.Keep((long)owned.Owner, ShutdownText.Out(plan.Why, from, left, away: true));
    }

    /// <summary>Where nobody is let out: planets' pull, and safe zones.</summary>
    private List<(Vector3D Centre, double Radius)> Closed(double now)
    {
        var closed = planets.All(now).Select(p => (p.Centre, p.GravityRadius)).ToList();
        closed.AddRange(space.Guarded());
        return closed;
    }
}
