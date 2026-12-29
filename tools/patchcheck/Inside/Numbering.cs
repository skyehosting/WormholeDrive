using System.Text.RegularExpressions;

/// <summary>
/// What has no name that lasts from one build to the next (a place in the code to jump to, a local, a lambda) is written as a mark, and
/// numbered by when it is first met: the same code then reads the same, whatever else its class has gained or lost.
/// </summary>
internal sealed class Numbering
{
    private static readonly Regex Mark = new("\u0001([^\u0002]*)\u0002([^\u0002]*)\u0002([^\u0003]*)\u0003"), Edges = new("[\u0001-\u0003]");
    private readonly Dictionary<string, int> _numbers = new(), _last = new();

    public Numbering()
    {
    }

    /// <summary>For the same code in another version: what is the same thing in both goes by the same number.</summary>
    /// <param name="same">Each mark here, and what it is there.</param>
    public Numbering(Numbering there, IEnumerable<KeyValuePair<string, string>> same)
    {
        foreach ((string mark, string other) in same)
            _numbers[mark] = there._numbers[other];
        foreach ((string kind, int last) in there._last)
            _last[kind] = last;
    }

    /// <param name="kind">What it is: "local ", "&lt;Update&gt;b__".</param>
    /// <param name="which">Which one it is, in this build.</param>
    /// <param name="called">What to call it when it is read, where it has a name after all: one that doesn't count.</param>
    public static string Of(string kind, string which, string called = "") => $"\u0001{kind}\u0002{Edges.Replace(which, " ")}\u0002{called}\u0003";

    /// <summary>The text with its number in the place of each mark.</summary>
    /// <param name="called">With what it is called instead, where it is.</param>
    public string Fill(string text, bool called = false) => Mark.Replace(text, m =>
    {
        string kind = m.Groups[1].Value;
        if (!_numbers.TryGetValue(m.Value, out int number))
            _numbers[m.Value] = number = _last[kind] = _last.GetValueOrDefault(kind) + 1;
        return called && m.Groups[3].Length > 0 ? m.Groups[3].Value : kind + number;
    });

    /// <summary>The text without the numbers: what can be compared whatever came before it.</summary>
    public static string Without(string text) => Mark.Replace(text, "$1");

    public static IEnumerable<string> In(string text) => Mark.Matches(text).Select(m => m.Value);
}
