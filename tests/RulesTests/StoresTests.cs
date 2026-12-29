using System.Reflection;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Library.Utils;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Where a drive gets its power from, tried on the game's own sharing out of it.</summary>
public class StoresTests
{
    private static readonly StringId Power = StringId.Get("ResourceElectricity");

    [Fact]
    public void Batteries_are_known_by_their_resource()
    {
        Assert.True(TankResource.Is(LocKey.FromStringId(Power), Power));
        Assert.False(TankResource.Is(LocKey.FromStringId(StringId.Get("ResourceHydrogen")), Power));
    }

    [Theory]
    [InlineData(new double[] { 100, 100, 100, 100 }, 60, new double[] { 100, 100, 100, 40 })]
    [InlineData(new double[] { 100, 100, 100, 100 }, 250, new double[] { 100, 50, 0, 0 })]
    [InlineData(new double[] { 100, 100, 100, 100 }, 400, new double[] { 0, 0, 0, 0 })]
    [InlineData(new double[] { 100, 80, 0 }, 90, new double[] { 90, 0, 0 })]
    [InlineData(new double[] { 70 }, 70, new double[] { 0 })]
    public void Cells_lose_just_what_was_taken(double[] cells, double take, double[] expected)
    {
        double[] left = CellDrain.Before(cells, take);
        left[^1] = Math.Max(0, left[^1] - take); // what the game does then: all of it from the last one, and never below nothing
        Assert.Equal(expected, left);
    }

    [Fact]
    public void A_battery_without_cells_is_no_trouble() => Assert.Empty(CellDrain.Before([], 5));

    // In kW, as the drive asks for it: 20 MW, last in line.
    [Theory]
    [InlineData(20_000, 0, 0, 0, 20_000)]      // a reactor alone fills it
    [InlineData(0, 9_600, 0, 0, 9_600)]        // so does a battery
    [InlineData(12_000, 9_600, 0, 0, 20_000)]  // both together, as much as it asks for
    [InlineData(4_000, 0, 3_000, 0, 7_000)]    // two sources of different kinds
    [InlineData(12_000, 0, 0, 8_000, 4_000)]   // thrusters and life support first: it gets what they leave
    [InlineData(5_000, 0, 0, 5_000, 0)]
    public void It_charges_from_whatever_gives_power(int reactor, int battery, int solar, int thrusters, int gets)
    {
        var nodes = new List<ResourceNode> { ResourceNode.CreateConsumer(Power, 20_000, 0, ResourceFlowType.Adaptive) };
        if (thrusters > 0) nodes.Add(ResourceNode.CreateConsumer(Power, thrusters, 5, ResourceFlowType.Adaptive));
        if (battery > 0) nodes.Add(ResourceNode.CreateStorage(Power, 0, battery, 0));
        if (reactor > 0) nodes.Add(ResourceNode.CreateProducer(Power, reactor, 1));
        if (solar > 0) nodes.Add(ResourceNode.CreateProducer(Power, solar, 2));
        Assert.Equal((FixedPoint)gets, Share(nodes)[0]);
    }

    /// <summary>The flow the game works out for each. The key that sorts them is the game's own as well.</summary>
    private static FixedPoint[] Share(List<ResourceNode> nodes)
    {
        MethodInfo key = typeof(ResourceDistributorComponent).GetMethod("GetGroupKeySortedByDistributionPriority", BindingFlags.NonPublic | BindingFlags.Static)!;
        using Buffer<ResourceFlowDistribution<int>.Node> all = default;
        foreach (var node in nodes.Select((n, i) => new ResourceFlowDistribution<int>.Node
                 { Data = i, GroupKey = (int)key.Invoke(null, [n])!, MinFlow = -n.MaxResourcesOut, MaxFlow = n.MaxResourcesIn, Features = n.SupportedFeatures }).OrderBy(n => n.GroupKey))
            all.Add(node);
        ResourceFlowDistribution<int>.RedistributeResources(all);
        var flows = new FixedPoint[nodes.Count];
        foreach (ref var node in all.Data)
            flows[node.Data] = node.CurrentFlow;
        return flows;
    }
}
