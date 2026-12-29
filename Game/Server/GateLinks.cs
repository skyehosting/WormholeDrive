using Keen.Game2.Simulation.GameSystems.Factions;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Permissions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Station gates: a wormhole held open between two stations' drives, for as long as both can pay for it. Each drive's mouth
/// stands in front of it, clear of its station; ships go in on the station's side and come out on the far side of the other.
/// </summary>
internal sealed class GateLinks(Session session, Func<WormholeConfig> config, Planets planets)
{
    /// <summary>The openings that stand already: none may open in another.</summary>
    public Func<IReadOnlyCollection<(Vector3D Centre, double Radius)>> Standing { get; set; } = () => [];

    /// <summary>Whether this kind of drive may hold a gate at all.</summary>
    public static bool CanGate(WormholeDriveComponent drive, WormholeConfig rules) => drive.Size.IsStation() || rules.ShipDrivesMakeGates;

    public static bool OnStation(WormholeDriveComponent drive) => Travellers.IsStatic(drive.Grid.Entity);

    /// <summary>Whether two drives stand on one station, or on parts of one that hang together (by a rotor, a piston, a connector): a gate leads to another station.</summary>
    public static bool SameStation(WormholeDriveComponent a, WormholeDriveComponent b) =>
        a.Grid == b.Grid || WhoIsWhere.PartsOf(a.Grid).Contains(b.Grid.Entity);

    /// <summary>Drives another can link to: on other stations, near enough, and its owner's to use.</summary>
    public IEnumerable<(WormholeDriveComponent Drive, double Km)> Reachable(WormholeDriveComponent from, IEnumerable<WormholeDriveComponent> drives)
    {
        Vector3D here = from.Entity.Data.GetWorldTransform().Position;
        HashSet<Entity> own = WhoIsWhere.PartsOf(from.Grid);
        foreach (WormholeDriveComponent other in drives)
        {
            if (other == from || own.Contains(other.Grid.Entity) || !OnStation(other) || !CanGate(other, config()) || other.GateId == from.GateId || !MayUse(from, other))
                continue;
            double km = (other.Entity.Data.GetWorldTransform().Position - here).Length() / 1000;
            if (km <= config().GateReachKm)
                yield return (other, km);
        }
    }

    /// <summary>Checks a link. The two mouths' places, or the reason it can't be made.</summary>
    public bool TryPlan(WormholeDriveComponent from, WormholeDriveComponent to, double km, double now, out (Vector3D Centre, Vector3D Axis) a, out (Vector3D Centre, Vector3D Axis) b, out string why)
    {
        WormholeConfig rules = config();
        a = Place(from);
        b = Place(to);
        why = "";
        if (!to.Working)
            why = $"{to.Name} isn't working (no power, damaged or turned off).";
        else if (to.GateOpen)
            why = $"{to.Name} is already linked to another station.";
        else if (to.Heat.Hot)
            why = $"The core of {to.Name} is still hot: {to.Heat.Degrees:N0}°.";
        else if (Standing() is var standing && (!Apart.Clear(a.Centre, from.GateMetres / 2, standing) || !Apart.Clear(b.Centre, to.GateMetres / 2, standing)))
            why = "Another wormhole stands where this gate would open, here or at the other station.";
        else if (!Apart.Clear(a.Centre, from.GateMetres / 2, [(b.Centre, to.GateMetres / 2)]))
            why = $"The two ends of this gate would stand in each other: {to.Name} is too near.";
        else if (km > rules.GateReachKm)
            why = $"Too far: {km:N0} km, and this server allows {rules.StationMaxKm:N0} km.";
        else if ((InPull(from, a.Centre, now) ?? InPull(to, b.Centre, now)) is { } pull)
            why = pull;
        else if (Way(from, a.Centre, to, b.Centre, now) == null)
            why = "There is no way round the planets between the two stations.";
        return why.Length == 0;
    }

    /// <summary>The way between two gates, led round planets as a ship's wormhole is. Null if one stands in a planet's pull, or there is none.</summary>
    public WayRound? Way(WormholeDriveComponent from, Vector3D a, WormholeDriveComponent to, Vector3D b, double now) =>
        WayRound.Find(a, b, Arrival.PullRoom(config(), Math.Max(from.GateMetres, to.GateMetres) / 2), planets.All(now));

    /// <summary>Why no gate can stand there: it is too near a planet. Null: it can.</summary>
    private string? InPull(WormholeDriveComponent drive, Vector3D place, double now)
    {
        double room = Arrival.PullRoom(config(), drive.GateMetres / 2);
        return planets.All(now).FirstOrDefault(p => (place - p.Centre).Length() < p.GravityRadius + room) is { Name: { } name }
            ? $"The gate of {drive.Name} would open in {name}'s gravity, or right at its edge." : null;
    }

    /// <summary>In front of the drive, past the edge of its station.</summary>
    public (Vector3D Centre, Vector3D Axis) Place(WormholeDriveComponent drive)
    {
        WorldTransform at = drive.Entity.Data.GetWorldTransform();
        if (!drive.GatePlace.Untouched)
            return drive.GatePlace.From(at.Position, at.Orientation);
        var forward = Vector3D.Normalize((Vector3D)at.Orientation.GetForward());
        double past = 0;
        if (drive.Grid.Entity.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid)
        {
            WorldTransform station = drive.Grid.Entity.Data.GetWorldTransform();
            Span<Vector3> corners = stackalloc Vector3[8];
            box.BoundingBox.GetCorners(corners);
            foreach (Vector3 corner in corners)
                past = Math.Max(past, Vector3D.Dot(station.Position + Vector3D.Transform((Vector3D)corner, station.Orientation) - at.Position, forward));
        }
        double radius = drive.GateMetres / 2;
        return (at.Position + forward * Math.Max(config().MetresAhead, past + radius + 20), forward);
    }

    private static readonly StringId FullUse = StringId.Get("Unrestricted");

    /// <summary>
    /// Whether the owner of one station may use the drive on another, by the game's own rule: it is theirs, or their faction's, or the
    /// block itself is shared with everyone. A link takes that station's power and coolant, so nothing less than full use will do.
    /// </summary>
    private bool MayUse(WormholeDriveComponent from, WormholeDriveComponent other)
    {
        if (Allied(session, from.Grid.Entity, other.Grid.Entity))
            return true;
        try
        {
            return from.Grid.Entity.TryGet<OwnershipComponent>() is { } owned && other.Entity.TryGet<BlockPermissionsComponent>() != null
                && session.TryGet<PermissionsSessionComponent>()?.CanUseBlockAction(other.Entity, other.Grid.Entity, owned.Owner, FullUse) == true;
        }
        catch (Exception ex)
        {
            if (!_toldAccess)
                Log.Write($"Whether {from.Name} may use {other.Name} couldn't be told, so it may not: {ex.Message}");
            _toldAccess = true;
            return false;
        }
    }

    private bool _toldAccess;

    /// <summary>Whether two drives that are linked still may be: either one's owner may use the other.</summary>
    public bool StillShared(WormholeDriveComponent a, WormholeDriveComponent b) => MayUse(a, b) || MayUse(b, a);

    /// <summary>Whether two grids belong to one player, or to two in the same faction.</summary>
    public static bool Allied(Session session, Entity a, Entity b)
    {
        try
        {
            if (a.TryGet<OwnershipComponent>() is not { } first || b.TryGet<OwnershipComponent>() is not { } second)
                return a == b; // someone on foot belongs to no one
            IdentityId one = first.Owner, two = second.Owner;
            return one == two || session.Get<IFactions>().InSameFaction(one, two);
        }
        catch (Exception ex)
        {
            Log.Write($"Ownership couldn't be read: {ex.Message}");
            return false;
        }
    }
}
