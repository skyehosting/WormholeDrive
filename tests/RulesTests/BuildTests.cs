using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What the build of the plugin may do, and where the game's own code may be named. The plugin catalog builds the DLL from this source on a machine of its own, where a build may run
/// no program: it refused 0.14.0 for a check that asked PowerShell. That check is <see cref="Only_the_Game_folder_names_the_games_code"/> now.</summary>
public class BuildTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));
    /// <summary>Folders at the top that are no part of the plugin's build (DefaultItemExcludes in WormholeDrive.csproj, and what a build writes).</summary>
    private static readonly string[] Apart = ["tests", "tools", "release", "bin", "obj", ".git"];

    [Fact]
    public void The_build_runs_no_program()
    {
        string[] files = [.. Built("*.csproj"), .. Built("*.props"), .. Built("*.targets"), .. Built("*.proj"), .. Built("*.rsp")];
        Assert.Contains(Path.Combine(Root, "WormholeDrive.csproj"), files);
        foreach (string file in files)
            Assert.DoesNotMatch(new Regex(@"<Exec\b|<UsingTask\b|<Code\b|<(Pre|Post)BuildEvent\b|<(MSBuild|CallTarget|DownloadFile)\b|powershell|pwsh|cmd(\.exe)?\s*/c|\bbash\b", RegexOptions.IgnoreCase), File.ReadAllText(file));
    }

    [Fact]
    public void The_build_takes_in_no_other_file()
    {
        // (Game2Dir.local.props says where the game lies on a developer's PC; it is not in git)
        string project = File.ReadAllText(Path.Combine(Root, "WormholeDrive.csproj"));
        Assert.Equal(["Game2Dir.local.props"], Regex.Matches(project, @"<Import\s[^>]*Project=""([^""]+)""").Select(m => m.Groups[1].Value));
        // (.NET takes these in without being asked)
        Assert.Empty(Directory.GetFiles(Root, "Directory.*.*"));
        // (scripts\update-core.ps1 of the shared core brings its SE2Core.targets along: it doesn't belong here)
        Assert.Empty(Built("*.targets"));
    }

    [Fact]
    public void Only_the_Game_folder_names_the_games_code()
    {
        // An update of the game then means mending the Game folder, not every file. Only the game's vectors and the like are for all.
        var named = new Regex(@"^\s*(global\s+)?using\s+(static\s+)?(\w+\s*=\s*)?Keen\.(?!VRage\.Library\.Mathematics\b)", RegexOptions.Multiline);
        string[] outside = [.. Built("*.cs").Where(file => !Path.GetRelativePath(Root, file).StartsWith("Game" + Path.DirectorySeparatorChar) && !Path.GetRelativePath(Root, file).StartsWith("SE2Core" + Path.DirectorySeparatorChar)
            && !Path.GetFileName(file).EndsWith("Plugin.cs"))];
        Assert.True(outside.Length > 50, $"only {outside.Length} files looked at");
        Assert.Empty(outside.Where(file => named.IsMatch(File.ReadAllText(file))).Select(file => Path.GetRelativePath(Root, file)));
        Assert.Matches(named, "using Keen.Game2.Simulation;"); Assert.DoesNotMatch(named, "using Keen.VRage.Library.Mathematics;");
    }

    /// <summary>The files of a kind that the plugin is built from.</summary>
    private static string[] Built(string kind) => [.. Directory.GetFiles(Root, kind), .. Directory.GetDirectories(Root).Where(folder => !Apart.Contains(Path.GetFileName(folder))).SelectMany(folder => Directory.GetFiles(folder, kind, SearchOption.AllDirectories))];

    private static string Here([CallerFilePath] string here = "") => here;
}
