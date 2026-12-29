using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Looks at the gates on players' stations, each every few seconds and a few at a time, and at one at once when somebody asks for it.
/// What anybody is told of what is seen here is up to <see cref="GateSights"/>.
/// </summary>
internal sealed class PlayersGates(GateSights sights, Space space, DriveAccess access, Func<WormholeConfig> config)
{
    private const double Round = 3, Loading = 30; // seconds; how long a world may take until all its drives are there
    private readonly Turns<WormholeDriveComponent> _turns = new(Round);
    private IReadOnlyCollection<WormholeDriveComponent> _drives = [];
    private List<(Vector3D Centre, double Radius)> _zones = [];
    private double _began = double.NaN;

    /// <summary>The wormhole a drive holds open; null: none.</summary>
    public Func<WormholeDriveComponent, Wormhole?> Holding { get; set; } = _ => null;
    /// <summary>Seconds until a gate that a warhead collapsed stands again; null: it waits for nothing.</summary>
    public Func<string, double?> ComesBack { get; set; } = _ => null;

    public void Tick(double now, IReadOnlyCollection<WormholeDriveComponent> drives)
    {
        _drives = drives;
        if (double.IsNaN(_began))
            _began = now;
        foreach (WormholeDriveComponent drive in _turns.Now(now, () => Begin(now)))
            Look(drive);
    }

    private IReadOnlyCollection<WormholeDriveComponent> Begin(double now)
    {
        sights.Surveyed |= now - _began > Loading; // (the rounds before this one have been through all of them)
        sights.Left(_drives.Where(d => !d.Entity.Gone()).Select(d => d.GateId).ToHashSet());
        _zones = _drives.Count > 0 ? space.Zones() : [];
        return _drives;
    }

    /// <summary>Looks at the gate of a place now.</summary>
    public void Look(string id)
    {
        if (sights.Gates.Of(id) is not { Drive: { Length: > 0 } drive })
            return;
        if (_drives.FirstOrDefault(d => d.GateId == drive) is { } there)
            Look(there);
        else
            sights.Lost(drive);
    }

    public void Look(WormholeDriveComponent drive)
    {
        if (drive.Entity.Gone() || drive.Grid.Entity.Gone() || !GateLinks.OnStation(drive) || !GateLinks.CanGate(drive, config()))
        {
            sights.Lost(drive.GateId);
            return;
        }
        // (After a restart a gate is linked again only a moment later, but it was open and will be. Later on what a drive remembers says nothing: one without power waits for it, linked but shut.)
        GateState state = Holding(drive) is { IsGate: true } || drive.GateOpen && !sights.Surveyed ? GateState.Open : ComesBack(drive.GateId) != null ? GateState.Down : GateState.Shut;
        Vector3D middle = MiddleOf(drive.Grid.Entity);
        double zone = StationSight.ZoneOf(middle, _zones) is { } own ? own.Radius + (own.Centre - middle).Length() : 0;
        sights.See(new GateSeen(drive.GateId, drive.Grid.DisplayName.EvaluateText(), access.OwnerOf(drive), drive.Entity.Data.GetWorldTransform().Position, middle, zone, state == GateState.Open), state, drive.PartnerId);
    }

    /// <summary>Where the opening of a place's gate stands; null: it stands nowhere now.</summary>
    public Vector3D? OpeningOf(string id) => sights.Stands(id) && sights.Gates.Of(id) is { } mark && _drives.FirstOrDefault(d => d.GateId == mark.Drive) is { } drive
        ? Holding(drive)?.Mouths.Where(m => m.Kind == MouthKind.Gate).Select(m => (Vector3D?)m.Door.Centre).MinBy(c => (c!.Value - (Vector3D)mark.At).LengthSquared()) : null;

    private static Vector3D MiddleOf(Entity grid)
    {
        WorldTransform at = grid.Data.GetWorldTransform();
        return grid.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid
            ? at.Position + Vector3D.Transform(((Vector3D)box.BoundingBox.Min + (Vector3D)box.BoundingBox.Max) / 2, at.Orientation) : at.Position;
    }
}
