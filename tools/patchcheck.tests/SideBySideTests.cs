using Xunit;

/// <summary>What of a changed method is shown as changed, and what as the same.</summary>
public class SideBySideTests
{
    /// <param name="place">What stands there in the small program's source; the old has <paramref name="old"/> there if that is given.</param>
    private static (SideBySide Shown, string Text) Of(string method, string place, string now, string old = null)
    {
        using SmallGame before = new(SmallGame.Source.Replace(place, old ?? place)), after = new(SmallGame.Source.Replace(place, now));
        var shown = SideBySide.Of(before.Inside(method), after.Inside(method));
        var text = new StringWriter { NewLine = "\n" };
        shown.Print(text, "1.0", "1.1");
        return (shown, text.ToString());
    }

    private static string[] Marked(string text, char mark) => [.. text.Split('\n').Where(l => l.StartsWith($"  {mark} "))];

    [Fact]
    public void ANumber()
    {
        (SideBySide shown, string text) = Of("Step", "push * 0.5f", "push * 0.6f");
        Assert.Equal(1, shown.Changes);
        Assert.Matches(@"^  ~ ldc\.r4 0\.5 +\| ldc\.r4 0\.6$", Assert.Single(Marked(text, '~')));
        Assert.Matches(@"\n      \.\.\. \d+ the same\n", text);
    }

    [Fact]
    public void WhatComesInBetweenDoesNotMarkTheRest()
    {
        (SideBySide shown, string text) = Of("Step", "for (int i = 0; i < ticks", "int half = ticks / 2; if (half > 3) Log.Warn(half.ToString()); for (int i = 0; i < ticks");
        Assert.Equal(shown.Changes, Marked(text, '+').Length);
        Assert.Contains(Marked(text, '+'), l => l.Contains("Log.Warn(string, int, string)"));
    }

    [Fact]
    public void WhatIsGone()
    {
        (SideBySide shown, string text) = Of("Load", "Log.Write(\"loading \" + label);", "");
        Assert.Equal(shown.Changes, Marked(text, '-').Length);
        Assert.Contains(Marked(text, '-'), l => l.Contains("ldstr \"loading \""));
    }

    [Fact]
    public void AnotherLocalOfTheSameKind()
    {
        (SideBySide shown, string text) = Of("Step", "Speed -= lost", "Speed -= kept");
        Assert.Equal(1, shown.Changes);
        Assert.Matches(@"^  ~ ldloc local (\d+) : float +\| ldloc local (?!\1)\d+ : float$", Assert.Single(Marked(text, '~')));
    }

    [Fact]
    public void ALambdaSaysWhereItIs()
    {
        (_, string text) = Of("Step", "s < gained", "s > gained");
        Assert.Single(Marked(text, '~'));
        Assert.InRange(text.IndexOf("in Ship.<>c__DisplayClass1.<Step>b__1(float)"), 0, text.IndexOf("  ~ "));
        Assert.Contains("ldfld Ship.<>c__DisplayClass1.gained : float", text); // (a local that is kept in a field goes by its name)
    }

    [Fact]
    public void ALongLineIsWrittenOutInFull()
    {
        string old = new('a', 250), now = new('b', 250);
        (_, string text) = Of("Step", "long step", now, old);
        IEnumerable<string> left = text.Split('\n').SkipWhile(l => !l.StartsWith("  ~ ")).TakeWhile((l, i) => i == 0 || l.EndsWith(" |")).Select(l => l.Split('|')[0][4..].Trim());
        Assert.Equal($"ldstr \"{old}\"", string.Concat(left));
        Assert.Contains($"| ldstr \"{now}\"", text);
    }
}
