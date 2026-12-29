using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ShutdownRightTests
{
    [Theory]
    // Not shared with everyone: whoever got at it is one of its people.
    [InlineData(Press.Switch, false, false, true), InlineData(Press.Hotbar, false, false, true), InlineData(Press.Button, false, true, true), InlineData(Press.Button, false, false, true)]
    // Shared with everyone: only its owner and their faction, and only where it is known who they are.
    [InlineData(Press.Switch, true, false, false), InlineData(Press.Hotbar, true, false, false), InlineData(Press.Button, true, false, false), InlineData(Press.Button, true, true, true)]
    public void Who_may_drop_the_others_out(Press press, bool openToAll, bool own, bool drops)
    {
        Assert.Equal(drops, ShutdownRight.DropsOut(press, openToAll, own));
        Assert.False(ShutdownRight.DropsOut(press, openToAll, own, oneOwner: false));   // a gate of two factions: nobody strands the other's guests
    }

    [Fact]
    public void A_gate_stands_while_its_other_drive_carries_it()
    {
        Assert.False(ShutdownRight.Shuts(Press.Switch, gate: true, otherWorks: true));
        Assert.True(ShutdownRight.Shuts(Press.Switch, gate: true, otherWorks: false));   // both off, or the other without power
        Assert.True(ShutdownRight.Shuts(Press.Switch, gate: false, otherWorks: false));
        Assert.True(ShutdownRight.Shuts(Press.Button, gate: true, otherWorks: true));    // outright, from either end
        Assert.True(ShutdownRight.Shuts(Press.Hotbar, gate: true, otherWorks: true));
    }

    [Theory]
    [InlineData("switch", true, true), InlineData("button", false, true), InlineData("off", false, false), InlineData(" OFF ", false, false), InlineData("false", false, false)]
    [InlineData("Button", false, true), InlineData("nonsense", true, true), InlineData(null, true, true)]
    public void What_the_setting_allows(string? asked, bool bySwitch, bool byButton)
    {
        string setting = new WormholeConfig { TunnelShutdown = asked! }.Sane().TunnelShutdown;
        Assert.Equal(bySwitch, ShutdownRight.Allowed(setting, Press.Switch));
        Assert.Equal(byButton, ShutdownRight.Allowed(setting, Press.Button));
        Assert.Equal(byButton, ShutdownRight.Allowed(setting, Press.Hotbar));
    }

    [Fact]
    public void What_the_crew_reads()
    {
        Assert.Equal("The generator was switched off. 3 ships dropped out on the way.", ShutdownText.Crew(Press.Switch, new(3, 0)));
        Assert.Equal("The generator was switched off. Nobody was inside.", ShutdownText.Crew(Press.Switch, new(0, 0)));
        Assert.Equal("Tunnel shut down. 1 ship and 2 people dropped out on the way.", ShutdownText.Crew(Press.Button, new(1, 2)));
        Assert.Equal("Tunnel shut down. Those inside were all but there, and arrive.", ShutdownText.Crew(Press.Hotbar, new(0, 0, 1)));
        Assert.Equal("Alpha Base has shut the gate down. 1 person dropped out on the way.", ShutdownText.OtherEnd("Alpha Base", true, new(0, 1)));
        Assert.Equal("Wormhole open. 3 ships inside.", ShutdownText.Inside(open: true, 3, 0));
        Assert.Equal("Wormhole open.", ShutdownText.Inside(open: true, 0, 0));
        Assert.Equal("Its wormhole has closed. 1 ship still on the way.", ShutdownText.Inside(open: false, 1, 0));
    }
}
