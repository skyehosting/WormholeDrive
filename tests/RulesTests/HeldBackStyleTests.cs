using System.Text.Json;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The Citizen style is held back in this release (<see cref="TunnelRoute.CitizenReleased"/>): everybody sees Classic, whatever a file or a
/// server says, and what the files say stays in them for when it comes.
/// </summary>
public class HeldBackStyleTests
{
    private static readonly string?[] Written = ["Server", "server", " Server ", "Classic", "Citizen", "citizen", " Citizen ", "Abyss", "", null];

    public static TheoryData<string?, string?> Every()
    {
        var all = new TheoryData<string?, string?>();
        foreach (string? own in Written)
            foreach (string? server in Written)
                all.Add(own, server);
        return all;
    }

    /// <summary>Goes with the switch: whoever lets the style out changes both, and does so on purpose.</summary>
    [Fact]
    public void It_is_held_back() => Assert.False(TunnelRoute.CitizenReleased);

    [Theory, MemberData(nameof(Every))]
    public void Held_back_the_tunnel_is_Classic_whatever_is_set(string? own, string? server) =>
        Assert.Equal(TunnelRoute.Classic, TunnelRoute.Shown(own, server, citizen: false));

    [Theory, MemberData(nameof(Every))]
    public void Let_out_the_players_own_counts_or_else_the_servers(string? own, string? server)
    {
        bool asServer = own?.Trim().ToLowerInvariant() == "server";
        bool citizen = (asServer ? server : own)?.Trim().ToLowerInvariant() == "citizen";
        Assert.Equal(citizen ? TunnelRoute.Citizen : TunnelRoute.Classic, TunnelRoute.Shown(own, server, citizen: true));
    }

    /// <summary>A server on a build that has the style, or whose config.json still says so from one that had it.</summary>
    [Fact]
    public void A_server_that_says_Citizen_gets_nobody_a_mix_of_the_two()
    {
        string? told = News.Parse(new News { Rules = new RulesNews(true) { Web = 1, Style = "Citizen" } }.ToJson())!.Rules!.Style;
        Assert.Equal("Citizen", told);
        bool citizen = TunnelRoute.Shown(new EffectSettings().TunnelStyle, told) == TunnelRoute.Citizen;
        Assert.Equal(TunnelRoute.Told(1, citizen: false), TunnelRoute.Told(1, citizen, leftOut: TunnelDetail.Most, sways: true));
    }

    [Fact]
    public void What_the_files_say_stays_in_them()
    {
        WormholeConfig rules = WormholeConfig.Parse("""{ "TunnelStyle": "Citizen" }""");
        Assert.Contains("\"TunnelStyle\": \"Citizen\"", rules.ToJson());
        var format = new JsonSerializerOptions { WriteIndented = true };
        EffectSettings mine = JsonSerializer.Deserialize<EffectSettings>("""{ "TunnelStyle": "Citizen", "TunnelDetail": "Low", "TunnelShading": "Half" }""")!.Sane();
        string again = mine.ToJson(format);
        Assert.Contains("\"TunnelStyle\": \"Citizen\"", again);
        Assert.Contains("\"TunnelDetail\": \"Low\"", again);
        Assert.Contains("\"TunnelShading\": \"Half\"", again);
    }

    /// <summary>Nor do the notes, in the files and in the wiki, promise what isn't there.</summary>
    [Fact]
    public void The_notes_do_not_offer_it() =>
        Assert.All(SettingNotes.Config.Concat(SettingNotes.Effects).SelectMany(g => g.Notes), n => Assert.DoesNotContain("Citizen", n.Text));
}
