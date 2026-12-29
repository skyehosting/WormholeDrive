namespace WormholeDrive.Rules;

/// <summary>A name players typed, as it may stand in the log and in messages: on one line, so that nobody can write lines of their own into the log.</summary>
public static class OneLine
{
    public static string Of(string? name) =>
        name == null ? "" : name.Any(Breaks) ? new string(name.Select(c => Breaks(c) ? ' ' : c).ToArray()) : name;

    private static bool Breaks(char c) => char.IsControl(c) || c is '\u2028' or '\u2029';
}
