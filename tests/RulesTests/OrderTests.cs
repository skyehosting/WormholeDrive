using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// What a server and a player's game exchange is told apart by its place in the list alone. From 0.9.0 on the panel's list stays as it is:
/// a field more, less or elsewhere, and a press on one button arrives as another in every game of another version. New things are asked
/// for with <see cref="Rules.Request"/>.
/// </summary>
public class OrderTests
{
    private const string Panel = """
        Status DetailTitle Detail1 Level1 Detail2 Level2 Detail3 Level3 Detail4 Level4 IsStation MaxJumpKm MaxGateMetres JumpKm MaxOpenSeconds OpenSeconds
        CloseBehind LightFlicker GateMetres GateRight GateUp GateAhead GateTurn Destinations Destination PicksCoolant CoolantChoices Coolant BackupChoices
        BackupCoolant AlarmChoices Alarm CriticalExplodes Cooling StationCooling RingBlast RingCuts WarheadsCollapse PassThroughBystanders WaitsForShips
        DarkPassage OneDrivePerShip QuickTrips CanOpen CanClose OpenPresses ClosePresses DebugOn CanOpenBackwards ChargePresses EscortPresses BlockPresses
        BackwardsPresses ShowPresses HeatPresses IcePresses HydrogenPresses DrainPresses AlarmPresses
        MinWormholeScale MaxWormholeScale WormholeScale HasFailsafe Failsafe
        """;

    [Fact]
    public void The_panels_exchanged_fields_stay_as_they_are()
    {
        List<string> fields = [];
        bool exchanged = false;
        foreach (string line in Source("Game/Drive/WormholeDriveDetailModel.cs"))
            if (Regex.IsMatch(line, @"^\s*\[(.*\W)?Notify\W"))
                exchanged = true;
            else if (Regex.Match(line, @"^    public ObservableCollection<string> (\w+)") is { Success: true } choices)
                fields.Add(choices.Groups[1].Value);
            else if (exchanged && Regex.Match(line, @"^    private [\w?<>]+ _(\w+)( =.*)?;") is { Success: true } field)
            {
                fields.Add(char.ToUpperInvariant(field.Groups[1].Value[0]) + field.Groups[1].Value[1..]);
                exchanged = false;
            }
        Assert.Equal(Panel.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), fields);
        Assert.Equal(64, fields.Count);
    }

    /// <summary>A press is a counter the server takes for an order: pasted onto another drive with the settings, it would open a wormhole there.</summary>
    [Fact]
    public void Presses_are_not_copied_with_a_drives_settings()
    {
        string[] lines = Source("Game/Drive/WormholeDriveDetailModel.cs").ToArray();
        int presses = 0;
        for (int i = 1; i < lines.Length; i++)
            if (Regex.IsMatch(lines[i], @"^    private int _\w+Presses;"))
            {
                presses++;
                Assert.Contains("NoCopyPaste", lines[i - 1]);
            }
        Assert.Equal(12, presses);
    }

    [Fact]
    public void Messages_keep_their_order_and_what_they_carry()
    {
        string all = string.Join("\n", Source("Game/Network/WormholeStories.cs"));
        Assert.Equal(["Tell(Session session, ClientId client, string news)", "Hello(Session session, int newsVersion)", "AskRide(Session session, int lane)",
                "Ask(Session session, SkipOnReplicationFail<WormholeDriveDetailModel> panel, string request)", "Say(Session session, string request)"],
            Regex.Matches(all, @"NetworkStory (\w+\(.*\))").Select(m => m.Groups[1].Value));
    }

    [Fact]
    public void Every_version_reads_the_messages_of_every_other()
    {
        // (the game names the plugin's assembly version in each message, and a lower one loaded can't take it)
        Assert.Contains("<AssemblyVersion>0.8.0.0</AssemblyVersion>", string.Join("\n", Source("WormholeDrive.csproj")));
        Assert.Contains("<FileVersion>$(Version).0</FileVersion>", string.Join("\n", Source("WormholeDrive.csproj"))); // (else it follows the fixed one)
        string root = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..");
        foreach (string file in Directory.GetFiles(Path.Combine(root, "Game"), "*.cs", SearchOption.AllDirectories).Append(Path.Combine(root, "WormholePlugin.cs")))
            Assert.DoesNotContain("GetName().Version", File.ReadAllText(file)); // (Game/PluginVersion.cs says which version this really is)
    }

    private static string Here([CallerFilePath] string here = "") => here;

    private static string[] Source(string file, [CallerFilePath] string here = "") => File.ReadAllLines(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", file));
}
