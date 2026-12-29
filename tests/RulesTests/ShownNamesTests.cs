using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a player reads calls the blocks wormhole generators. Drive is what they were called up to 0.13.11, and what the code, the ids and the settings go on calling them.</summary>
public partial class ShownNamesTests
{
    private static readonly string Root = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0];
    private static readonly Dictionary<string, string> Texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Root, "WormholeContent", "Content", "Texts", "WormholeDrive.loc-texts")))!;

    [GeneratedRegex(@"\bdrives?\b", RegexOptions.IgnoreCase)]
    private static partial Regex OldName();

    // (In a text that is put together, by the word before it: a variable of that name has none.)
    [GeneratedRegex(@"\b(a|an|the|this|that|its|one|each|every|another|your|their|station|ship|ship's|new|wormhole) drives?\b", RegexOptions.IgnoreCase)]
    private static partial Regex OldNameInASentence();

    /// <summary>A block in a world or a blueprint goes by these: whichever is missing would show its key in place of a name.</summary>
    [Theory]
    [InlineData("WormholeDrive"), InlineData("WormholeDriveSmall"), InlineData("WormholeDriveStation"), InlineData("WormholeStation")]
    [InlineData("WormholeDrivePerformance"), InlineData("WormholeDriveIndustrial"), InlineData("WormholeDriveMilitary")]
    [InlineData("WormholeDrivePrototechPerformance"), InlineData("WormholeDrivePrototechIndustrial"), InlineData("WormholeDrivePrototechMilitary")]
    [InlineData("WormholeDriveStationCage"), InlineData("WormholeDriveStationVessel"), InlineData("WormholeDriveStationWall")]
    public void Every_block_keeps_its_key_and_is_called_a_generator(string key)
    {
        Assert.Matches("^Wormhole (Station )?Generator( - | \\(small\\)$|$)", Texts[key]);
        Assert.DoesNotMatch(OldName(), Texts[key]);
        if (Texts.TryGetValue(key + "Description", out string? about))
            Assert.DoesNotMatch(OldName(), about);
    }

    /// <summary>The G menu finds a tile by the words of its name. (That the game's own search does, tools/contentcheck tries out.)</summary>
    [Theory]
    [InlineData("WormholeDriveTile", "performance industrial military"), InlineData("WormholePrototechTile", "prototech performance industrial military"), InlineData("WormholeStationTile", "station cage vessel")]
    public void A_tile_is_found_by_its_new_name_and_its_old_ones(string tile, string own)
    {
        foreach (string word in $"wormhole generator jump drive {own}".Split(' '))
            Assert.Contains(word, Texts[tile], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, Texts[tile].Split('\n').Length); // (a third line has no room over the hotbar)
    }

    [Fact]
    public void The_settings_are_explained_with_the_name_the_blocks_have()
    {
        foreach (SettingGroup group in SettingNotes.Config.Concat(SettingNotes.Effects))
        {
            Assert.DoesNotMatch(OldName(), group.Title + " " + group.About);
            foreach (SettingNote note in group.Notes)
                Assert.False(OldName().IsMatch(note.Text), $"{note.Name}: {note.Text}");
        }
    }

    [Fact]
    public void Nothing_that_is_told_calls_them_drives()
    {
        foreach (FieldInfo text in typeof(PlaceTexts).Assembly.GetTypes().Where(t => t.Namespace == typeof(PlaceTexts).Namespace)
                     .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)).Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string)))
            Assert.False(OldNameInASentence().IsMatch((string)text.GetRawConstantValue()!), $"{text.DeclaringType!.Name}.{text.Name}");
        string[] told = ["Tell(", "AppendLine(", "Fail(", "Close(", "why = ", "return \"", "return $\"", "new Notice(", "Label(\"", " => \"", " => $\"", " ? \"", " : \"", " ? $\"", " : $\""];
        foreach (string file in new[] { "Rules", "Game" }.SelectMany(f => Directory.EnumerateFiles(Path.Combine(Root, f), "*.cs", SearchOption.AllDirectories)))
        {
            if (Path.GetFileName(file) == "MovedSettings.cs") // (what it says goes to the log)
                continue;
            foreach (string line in File.ReadLines(file).Where(l => told.Any(l.Contains) && !l.TrimStart().StartsWith("//") && !l.Contains("Log.Write")))
                Assert.False(OldNameInASentence().IsMatch(line.Split(" // ")[0]), $"{Path.GetFileName(file)}: {line.Trim()}");
        }
    }
}
