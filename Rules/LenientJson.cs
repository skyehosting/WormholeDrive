using System.Text.Json;
using System.Text.Json.Nodes;

namespace WormholeDrive.Rules;

/// <summary>Reads a settings file a person has edited: one value that makes no sense costs that setting only, not the whole file, and in a section not the rest of it.</summary>
public static class LenientJson
{
    /// <param name="wrong">What was left out, in words for whoever wrote it.</param>
    /// <exception cref="JsonException">It isn't JSON at all: the message says where.</exception>
    public static T Read<T>(string json, JsonSerializerOptions format, out IReadOnlyList<string> wrong) where T : class, new()
    {
        var left = new List<string>();
        wrong = left;
        var reading = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        JsonNode? all = JsonNode.Parse(json, documentOptions: reading);
        if (all is not JsonObject settings)
            throw new JsonException("It has to be one object: { \"Setting\": value, ... }");
        while (true)
        {
            try
            {
                return settings.Deserialize<T>(format) ?? new T();
            }
            catch (JsonException ex) when (Culprit(settings, ex.Path) is { } wrongOne)
            {
                (JsonObject of, string name, string? section) = wrongOne;
                string value = of[name]?.ToJsonString() ?? "null";
                left.Add($"\"{name}\": {(value.Length > 60 ? value[..60] + "..." : value)}{(section == null ? "" : $" in \"{section}\"")} is not what that setting takes, so it is at its default");
                of.Remove(name);
            }
        }
    }

    /// <summary>The setting an error is about: the first name in its path ($.CruiseSpeed), or the one after it where that is a section ($.IndustrialDrive.ChargeMW).
    /// What stands deeper belongs together: a drive's recipe counts as it is written, or not at all ($.Recipes.Large.Needed).</summary>
    private static (JsonObject Of, string Name, string? Section)? Culprit(JsonObject settings, string? path)
    {
        if (path is not ['$', .. string rest] || Next(settings, ref rest) is not { } first)
            return null;
        return settings[first] is JsonObject section && Next(section, ref rest) is { } inside ? (section, inside, first) : (settings, first, null);
    }

    /// <summary>The name a path goes on with, taken off its front. Null if it doesn't go on with one of these.</summary>
    private static string? Next(JsonObject names, ref string path)
    {
        string left = path;
        var found = names.SelectMany(p => new[] { (p.Key, Step: "." + p.Key), (p.Key, Step: $"['{p.Key}']") }).Where(p => left.StartsWith(p.Step, StringComparison.OrdinalIgnoreCase))
            .Where(p => left.Length == p.Step.Length || left[p.Step.Length] is '.' or '[').Select(p => ((string Key, string Step)?)p).FirstOrDefault();
        if (found is { } step)
            path = left[step.Step.Length..];
        return found?.Key;
    }

    /// <summary>In words for a person: where the file stops making sense.</summary>
    public static string Where(JsonException ex) => ex.LineNumber is { } line ? $"line {line + 1}, place {ex.BytePositionInLine + 1}: {Bare(ex.Message)}" : Bare(ex.Message);

    private static string Bare(string message) => message.IndexOf(" LineNumber:", StringComparison.Ordinal) is > 0 and var cut ? message[..cut] : message;
}
