using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;

namespace WormholeDrive.Game.Server;

internal static class TankResource
{
    // LocKey.Equals(object) rejects a boxed StringId even for identical keys.
    internal static readonly StringId Hydrogen = StringId.Get("ResourceHydrogen");
    internal static bool IsHydrogen(LocKey name) => Is(name, Hydrogen);
    internal static bool Is(LocKey name, StringId resource) => ((StringId)name).Equals(resource);

    // A full tank can have no ResourceFlow, so its ordinary AdjustCharge job
    // cannot be relied upon to advertise free capacity after an external draw.
    // Only raise demand: the distributor may have already allocated this tick.
    internal static FixedPoint RefillDemand(ContainerMode mode, FixedPoint capacity,
        FixedPoint remaining, FixedPoint limit, FixedPoint advertised)
    {
        if (mode != ContainerMode.Auto || capacity <= remaining || capacity <= 0 || limit <= 0)
            return advertised;
        FixedPoint rate = FixedPoint.Clamp(ResourceUnit.FrameValueToFlowValue(capacity - remaining), 0, limit);
        return rate > advertised ? rate : advertised;
    }
}
