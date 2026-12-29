using System.Text.RegularExpressions;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>How a wormhole that has shut is drawn (Shaders/Wormhole/WormholeField.hlsli). What it looks like only an eye can judge; that nothing flat or misplaced comes back, the source tells.</summary>
public class CollapseLookTests
{
    private static readonly string Shaders = Path.Combine(AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0], "Shaders", "Wormhole");
    private static readonly string Field = File.ReadAllText(Path.Combine(Shaders, "WormholeField.hlsli")).ReplaceLineEndings("\n");

    private static string Function(string head) => Regex.Match(Field, $@"^\w+ {head}\([^;]*?\)\n\{{\n.*?^\}}", RegexOptions.Singleline | RegexOptions.Multiline).Value;

    /// <summary>The shock wave once shone through hulls, and from behind the eye.</summary>
    [Fact]
    public void The_shock_wave_is_only_gathered_where_the_eye_sees()
    {
        string wave = Function("ShockVolume3");
        int step = wave.IndexOf("float t = ", StringComparison.Ordinal), seen = wave.IndexOf("if (t < look.sees.x || t > look.sees.y) continue;", StringComparison.Ordinal), point = wave.IndexOf("float3 p = p0 + ray * t;", StringComparison.Ordinal);
        Assert.True(0 < step && step < seen && seen < point, "each step asks first whether it can be seen");
        Assert.Matches(@"look\.sees = float2\(", File.ReadAllText(Path.Combine(Shaders, "WormholePixel.hlsl"))); // (or it would see nothing at all)
    }

    /// <summary>The flash stood there as a white board, seen from the side: it goes by the line of sight, not by the place on the surface.</summary>
    [Fact]
    public void The_flash_is_round_from_every_side_and_the_glow_ends_softly()
    {
        string mouth = Function("MouthCore");
        string flash = Regex.Match(mouth, @"float flash = [^;]*;").Value;
        Assert.Contains("past * past", flash);
        Assert.DoesNotMatch(@"\br\b", flash);
        Assert.Contains("float left = look.stage > 1.0 ?", mouth);
        Assert.Contains("broken *= smoothstep(12.0, 5.0, length(xy)) * smoothstep(0.04, 0.30, abs(ray.z));", Function("BangGlow"));
    }

    /// <summary>What is packaged is made from the source (tools/inline_shader.js): it must not be behind.</summary>
    [Fact]
    public void The_packaged_shader_has_it_too()
    {
        string packaged = File.ReadAllText(Path.Combine(Shaders, "..", "..", "WormholeContent", "Shaders", "Wormhole", "WormholePixel.hlsl")).ReplaceLineEndings("\n");
        foreach (string function in new[] { "ShockVolume3", "BangGlow", "MouthCore" })
        {
            Assert.NotEmpty(Function(function));
            Assert.Contains(Function(function), packaged);
        }
    }
}
