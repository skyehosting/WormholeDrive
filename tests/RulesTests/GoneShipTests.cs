using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// Two faults the self-test found in 0.12.1 that only show in the running game, held here by what the source says: the physics must never
/// be asked about a ship on its way out of the world (that takes the whole game down), and a warhead's place is its ship's to tell.
/// </summary>
public class GoneShipTests
{
    [Fact]
    public void Only_one_place_asks_what_a_ship_is_joined_to_and_only_of_ships_in_the_world()
    {
        string asks = Path.Combine("Server", "Travellers.cs");
        foreach (string file in Directory.GetFiles(Game, "*.cs", SearchOption.AllDirectories).Where(f => !f.EndsWith(asks)))
            Assert.DoesNotMatch(@"\.(FindConnectedEntities|IsConnectedToStaticEntity)\(", File.ReadAllText(file));
        string there = File.ReadAllText(Path.Combine(Game, asks));
        Assert.Matches(@"IsHeld\(Session session, Entity ship\) => ship\.InWorld\(session\) && ", there);
        Assert.Matches(new Regex(@"if \(!root\.InWorld\(session\)\)\s+return \[root\];.*\.FindConnectedEntities\(", RegexOptions.Singleline), there);
        Assert.Single(Regex.Matches(there, @"\.FindConnectedEntities\("));
        Assert.Single(Regex.Matches(there, @"\.IsConnectedToStaticEntity\("));
    }

    [Fact]
    public void A_drive_whose_ship_is_taken_away_is_let_go_before_anything_is_asked_of_it()
    {
        string server = File.ReadAllText(Path.Combine(Game, "Server", "WormholeServer.cs"));
        Assert.Matches(@"_drives\.Exists\(d => !Present\(d\)\)\)\s+Guard\(""drives""", server);
        Assert.Matches(@"Present\(WormholeDriveComponent drive\) => drive\.Entity\.InWorld\(_session\) && drive\.Grid\?\.Entity\.InWorld\(_session\)", server);
    }

    [Fact]
    public void A_warhead_is_where_its_ship_has_it()
    {
        // (A block's own data holds no place in the world: asked for it, every armed warhead was let go at once and no wormhole ever collapsed.)
        string warheads = File.ReadAllText(Path.Combine(Game, "Server", "Warheads.cs"));
        Assert.DoesNotContain("TryGet<WorldTransform>", warheads);
        Assert.Matches(@"PlaceOf\(Entity warhead\) =>\s+warhead\.TryGet<CubeBlockComponent>\(\)", warheads);
    }

    [Fact]
    public void The_self_test_stays_out_of_what_players_get()
    {
        string project = File.ReadAllText(Path.Combine(Game, "..", "WormholeDrive.csproj"));
        if (!project.Contains("selftest"))
            return; // (the public source has none)
        Assert.Matches(@"<ItemGroup Condition=""'\$\(SelfTest\)' == 'true'"">\s+<Compile Include=""tools\\selftest\\\*\.cs"" />", project);
        Assert.Contains("NOT RELEASED: the self-test is in the DLL", File.ReadAllText(Path.Combine(Game, "..", "tools", "package.sh")));
    }

    private static string Game { get; } = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "Game"));

    private static string Here([CallerFilePath] string here = "") => here;
}
