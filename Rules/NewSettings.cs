using System.Text.Json;

namespace WormholeDrive.Rules;

/// <summary>Whether a settings file is from before there was as much to set.</summary>
public static class NewSettings
{
    /// <summary>True when the file lacks any of the settings there are: it should be written again with them, and all that is in it as it is.</summary>
    public static bool MissingFrom(string json, IReadOnlyList<SettingGroup> all)
    {
        using JsonDocument text = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (text.RootElement.ValueKind != JsonValueKind.Object)
            return false;
        var there = text.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return all.SelectMany(g => g.Notes).Any(n => !there.Contains(n.Name));
    }

    /// <summary>
    /// True when the file still carries the mod's own comments, but as another version wrote them: they may explain what is no longer so.
    /// A file whose comments the player took out (the first line of them too) is left without.
    /// </summary>
    /// <param name="written">The file as the mod writes it now.</param>
    public static bool OldNotesIn(string json, string written)
    {
        static List<string> Notes(string text) => text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
        List<string> now = Notes(written);
        var there = Notes(json).ToHashSet(StringComparer.Ordinal);
        return now.Count > 0 && there.Contains(now[0]) && now.Any(l => !there.Contains(l));
    }
}
