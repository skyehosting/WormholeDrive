using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Which seat ships that are docked together are flown from. The biggest of them leads in the tunnel, but its pilot may sit in any of them, and
/// what is ahead for that pilot is ahead for all.
/// </summary>
internal static class Helm
{
    /// <summary>How that seat is turned, against the leading ship. Null if there is none.</summary>
    public static Quaternion? Of(Travellers group)
    {
        Quaternion leads = group.Root.Data.GetWorldTransform().Orientation;
        // Where somebody sits in more than one: who has a hand on the controls right now, else whoever sits in the leading one. Where nobody does it is the leading
        // one's seat that counts, and no other: what is parked in a hangar may look anywhere.
        List<Entity> flown = group.Grids.Where(group.Seated).OrderByDescending(Steered).ThenByDescending(g => g == group.Root).ThenByDescending(Volume).ToList();
        foreach (Entity grid in flown.Count > 0 ? flown : group.Grids.Where(g => g == group.Root).ToList())
            if (ShipOpener.Seat(grid.Get<CubeGridComponent>(), grid.Data.GetWorldTransform().Orientation) is { } seat)
                return Quaternion.Normalize(Quaternion.Inverse(leads) * seat);
        return null;
    }

    private static bool Steered(Entity grid) => grid.Data.TryGet<ControlData>(out ControlData input) && (input.Movement != Vector3.Zero || input.Rotation != Vector3.Zero);

    private static double Volume(Entity grid) => grid.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0;
}
