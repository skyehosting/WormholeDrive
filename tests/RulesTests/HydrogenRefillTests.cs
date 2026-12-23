using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;
using Xunit;

namespace WormholeDrive.Tests;

public class HydrogenRefillTests
{
    [Fact]
    public void FirstDrawFromIdleFullTankRequestsReplacement()
    {
        FixedPoint removed = (FixedPoint)0.25;
        var rate = TankResource.RefillDemand(ContainerMode.Auto, 8000, (FixedPoint)8000 - removed, 1000, 0);
        Assert.True(rate > 0);
        Assert.Equal(ResourceUnit.FrameValueToFlowValue(removed), rate);
    }

    [Fact]
    public void DemandCappedAndIdempotent()
    {
        var rate = TankResource.RefillDemand(ContainerMode.Auto, 8000, 0, 1200, 0);
        Assert.Equal((FixedPoint)1200, rate);
        Assert.Equal(rate, TankResource.RefillDemand(ContainerMode.Auto, 8000, 0, 1200, rate));
    }

    [Theory]
    [InlineData(ContainerMode.Auto, 8000, 8000, 500, 0)]
    [InlineData(ContainerMode.Auto, 0, 0, 500, 0)]
    [InlineData(ContainerMode.Auto, 8000, 7999, 500, 200)]
    [InlineData(ContainerMode.Auto, 8000, 7000, 0, 0)]
    [InlineData(ContainerMode.Discharge, 8000, 0, 500, 0)]
    [InlineData(ContainerMode.Charge, 8000, 7000, 500, 0)]
    public void DoesNotOverrideExistingFlowOrManualModes(ContainerMode mode, int capacity, int current, int limit, int before)
    {
        Assert.Equal((FixedPoint)before, TankResource.RefillDemand(mode, capacity, current, limit, before));
    }
}
