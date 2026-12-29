using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WormholeDrive.Rules;

/// <summary>
/// What a player's game asks of the server (WormholeStories.Ask and Say): one word for what, and at most an id and a name with it. Never a
/// place: the server knows where things and players are, and believes nobody about it.
/// </summary>
/// <param name="Do">What is asked for: "hello", "shutdown" and so on (<see cref="ServerWords"/> says which a server knows).</param>
public sealed record Request(string Do)
{
    public const string Hello = "hello";
    public const int LongestId = 100, LongestName = 40;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Reads one that came over the network: held to its lengths, with nothing in it that isn't text. Null if it makes no sense.</summary>
    public static Request? Read(string? json)
    {
        if (json is not { Length: > 0 and < 2000 })
            return null;
        try
        {
            if (JsonSerializer.Deserialize<Request>(json) is not { Do: { } what } read || Plain(what, 20) is not { Length: > 0 } word)
                return null;
            return new Request(word.ToLowerInvariant()) { Id = Plain(read.Id, LongestId), Name = Plain(read.Name, LongestName) };
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>One line of text: no line breaks, no control signs, nothing that turns the direction of what follows, and not too long.</summary>
    private static string? Plain(string? text, int longest)
    {
        if (text == null)
            return null;
        var kept = new StringBuilder();
        foreach (Rune sign in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(sign) is System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator || sign == Rune.ReplacementChar)
                continue;
            if (kept.Length + sign.Utf16SequenceLength > longest)
                break;
            kept.Append(sign);
        }
        return kept.ToString().Trim();
    }
}
