using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DriveFixTests
{
    [Fact]
    public void TankUsesTheActualGameKey()
    {
        var id = StringId.Get("ResourceHydrogen");
        var key = LocKey.FromStringId(id);
        Assert.False(key.Equals((object)id));
        Assert.True(TankResource.IsHydrogen(key));
        Assert.False(TankResource.IsHydrogen(LocKey.FromStringId(StringId.Get("ResourceElectricity"))));
        Assert.False(TankResource.IsHydrogen(LocKey.FromStringId(StringId.Get("ResourceOxygen"))));
    }

    [Fact]
    public void ReadableChoicesFollowReplicatedStrings()
    {
        System.Collections.ObjectModel.ObservableCollection<string> choices = [];
        var result = PanelChoice.Mirror(choices);
        choices.Add("Auto-detect");
        choices.Add("Ice");
        choices.Add("Hydrogen");
        Assert.Equal("Auto-detect", result[0].Name);
        Assert.Equal("Ice", result[1].Name);
        Assert.Equal("Hydrogen", result[2].Name);
        choices.Clear();
        choices.Add("No backup");
        Assert.Equal("No backup", Assert.Single(result).Name);
        choices.Clear();
        foreach (var alarm in AlarmSounds.All) choices.Add(alarm.Name);
        Assert.Equal(AlarmSounds.All.Select(a => a.Name), result.Select(c => c.Name));
        Assert.Same(result[0], PanelChoice.Named(result, result[0].Name));
    }

    [Fact]
    public void BasePlusDeliveredPower()
    {
        Assert.Contains("4 MW (base 50 kW", DriveMeter.Describe(true, 50, 3950));
        Assert.Contains("50 kW (base 50 kW", DriveMeter.Describe(true, 50, 0));
        Assert.Contains("0 kW (base 0 kW", DriveMeter.Describe(false, 50, 3950));
        Assert.Contains("750 kW (base 50 kW", DriveMeter.Describe(true, 50, 700));
    }

    [Fact]
    public void HydrogenAloneOrAsBackup()
    {
        Assert.Equal(CoolantKind.Hydrogen, CoolantPlan.Found(false, true));
        Assert.Equal(CoolantKind.Ice, CoolantPlan.Found(true, true));
        Assert.Null(CoolantPlan.Found(false, false));
        Assert.True(CoolantPlan.For("either", CoolantKind.Ice, true).Uses(CoolantKind.Hydrogen));
        Assert.False(CoolantPlan.For("ice", CoolantKind.Ice, true).Uses(CoolantKind.Hydrogen));
    }
}
