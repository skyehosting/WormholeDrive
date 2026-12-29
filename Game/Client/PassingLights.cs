using Keen.Game2.Client.WorldObjects.Shared.Render.Lights;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The lamps on a ship that goes through an opening, and on the suits of those aboard. The glare of a lamp is laid over the finished
/// picture, so the shroud can't cover it, and the light it throws falls on whatever stands near: one that had gone in still showed past
/// the edge of the opening, and lit the hull that was still outside. Which of them are out of sight there for this viewer goes by the
/// rule that hides the flames (<see cref="GoneIn"/>); those are put out on this screen (<see cref="ShipLights.PutOut"/>).
/// </summary>
internal sealed class PassingLights(ShipLights lights, DrawnPlaces places)
{
    private const double LookEvery = 1; // s between looks for the lamps on somebody
    private const double Slack = 1;     // metres: once out, how far one may be back outside before it is lit again (as the flames: PassingEffects)

    private readonly Dictionary<Entity, (List<LightRenderComponent> Lamps, double LookedAt)> _passers = new();
    /// <summary>Those that are out of sight this frame, as far as it has been worked out, and those that were last frame.</summary>
    private HashSet<LightRenderComponent> _gone = new(), _were = new();
    private bool _broken;

    /// <summary>For every mouth a ship goes through, each frame, wherever the shroud is drawn.</summary>
    /// <param name="way">From the opening to where the ship is hidden.</param>
    /// <param name="room">How deep and how wide all in there is theirs, in radii (<see cref="WhoPasses.Room"/>); nothing of it while nobody is.</param>
    /// <param name="passers">Who is in there by now (<see cref="WhoPasses.Within"/>).</param>
    public void Passes(Vector3D centre, Vector3D way, double radius, (double Deep, double Wide) room, Vector3D eye, IEnumerable<Entity> passers, double now)
    {
        if (_broken || room.Deep <= 0)
            return; // (nobody in there yet: nothing is hidden)
        try
        {
            foreach (Entity who in passers)
                foreach (LightRenderComponent lamp in On(who, now))
                    if (!lamp.Entity.Gone() && GoneIn.Hidden(eye - centre, places.Of(who, lamp.Entity.Data.GetWorldTransform().Position) - centre, way, radius, room.Deep, room.Wide, aboard: false, _were.Contains(lamp) ? Slack : 0))
                        _gone.Add(lamp);
        }
        catch (Exception ex)
        {
            // The old look, a glare in empty space, is better than a wormhole that fails every frame: said once, and all stay lit.
            _broken = true;
            _gone.Clear();
            Log.Write($"The lamps of ships going through wormholes can't be put out in this game, so their glare may show past the opening: {ex.Message}");
        }
    }

    /// <summary>Once a frame, after every mouth and before <see cref="ShipLights.Tick"/>.</summary>
    public void Settle(double now)
    {
        lights.PutOut(_gone, now);
        (_gone, _were) = (_were, _gone);
        _gone.Clear();
        foreach (Entity through in _passers.Where(p => now - p.Value.LookedAt > 2 * LookEvery).Select(p => p.Key).ToList())
            _passers.Remove(through);
    }

    private List<LightRenderComponent> On(Entity who, double now)
    {
        if (_passers.TryGetValue(who, out var known) && now - known.LookedAt < LookEvery)
            return known.Lamps;
        var lamps = new List<LightRenderComponent>();
        if (who.TryGet<CubeGridComponent>() is { } ship)
            ship.VisitAllBlocksWithComponent<LightRenderComponent>(lamps.Add, includeSubgrids: false);
        else
            foreach (Entity part in who.TryGetDirectChilds()) // (a suit's lamp hangs on the person)
                if (part.TryGet<LightRenderComponent>() is { } lamp)
                    lamps.Add(lamp);
        _passers[who] = (lamps, now);
        return lamps;
    }
}
