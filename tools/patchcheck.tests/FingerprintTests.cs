using Xunit;

/// <summary>What makes another fingerprint of a method, and what doesn't: the same small program compiled twice, with one thing changed in its source.</summary>
public class FingerprintTests
{
    [Theory]
    [InlineData("another method called", "Step", "Log.Write(\"long step\")", "Log.Warn(\"long step\")")]
    [InlineData("another number", "Step", "push * 0.5f", "push * 0.6f")]
    [InlineData("another whole number", "Step", "ticks > 10", "ticks > 11")]
    [InlineData("another text", "Step", "\"long step\"", "\"a long step\"")]
    [InlineData("another order", "Step", "Speed += kept;\n        Speed -= lost;", "Speed -= lost;\n        Speed += kept;")]
    [InlineData("another way round", "Step", "ticks > 10", "ticks < 10")]
    [InlineData("another variable of the same kind", "Step", "Speed -= lost", "Speed -= kept")]
    [InlineData("one call less", "Step", "_speeds.Add(Near(Speed, lost, kept));", "")]
    [InlineData("in a lambda", "Step", "s < gained", "s > gained")]
    [InlineData("in a function of its own", "Step", "speed + low", "speed - low")]
    [InlineData("in what is caught", "Read", "catch (FormatException)", "catch (OverflowException)")]
    [InlineData("in what is done at last", "Read", "\"read\"", "\"tried\"")]
    [InlineData("no longer tried", "Read", "return -1;", "throw;")]
    [InlineData("in a table", "Table", "5, 9", "9, 5")]
    [InlineData("in an iterator", "Count", "i * 3", "i * 4")]
    [InlineData("in a lambda for any type", "Pick", "one != not", "one == not")]
    [InlineData("after an await in a lambda", "Later", "\"later\"", "\"much later\"")]
    [InlineData("after an await", "Load", "label.Length + 1", "label.Length + 2")]
    public void Finds(string what, string method, string old, string now)
    {
        Assert.True(SmallGame.Source.Contains(old), what);
        using SmallGame before = new(), after = new(SmallGame.Source.Replace(old, now));
        Assert.NotEqual(before.Inside(method).Fingerprint(), after.Inside(method).Fingerprint());
        Assert.NotEqual(0, SideBySide.Of(before.Inside(method), after.Inside(method)).Changes);
    }

    [Theory]
    [InlineData("only compiled again", "", "")]
    [InlineData("another name for a local", "kept", "held")]
    [InlineData("another name for a local that a lambda uses", "gained", "won")]
    [InlineData("another name for one that a lambda for any type uses", " not", " without")]
    [InlineData("another name for one that lasts over an await in a lambda", "half", "part")]
    [InlineData("another name for one that an iterator is given", "limit", "most")]
    [InlineData("another name for a local that lasts over an await", "had", "got")]
    [InlineData("another name for what it takes", "label", "title")]
    [InlineData("a name for its lambda's", "s => s < gained", "speed => speed < gained")]
    [InlineData("lines and words between", "float gained = 0", "\n\n\n// how much faster\n\nfloat gained = 0")]
    [InlineData("another method further up", "public void Step", "public void Before() { _speeds.RemoveAll(s => s > 3); Log.Warn(\"other texts\"); }\n\npublic void Step")]
    [InlineData("another function of the same name in another method", "public void Step", "public float Before(float far) { return Near(3); float Near(float speed) => speed * far; }\n\npublic void Step")]
    [InlineData("other classes further up", "public class Ship", "public class Boat { public float Speed; public System.Func<int> Far(int by) => () => by; }\n\npublic class Ship")]
    [InlineData("more fields", "public float Speed;", "public int Seats; public string Name = \"none\"; public float Speed;")]
    public void PassesOver(string what, string old, string now)
    {
        using SmallGame before = new(), after = new(old.Length == 0 ? SmallGame.Source : SmallGame.Source.Replace(old, now), at: "D:\\another\\pc\\Ship.cs");
        foreach (string method in new[] { "Step", "Read", "Table", "Count", "Pick", "Later", "Load" })
        {
            Assert.True(before.Inside(method).Fingerprint() == after.Inside(method).Fingerprint(), $"{what}: {method}");
            Assert.Equal(0, SideBySide.Of(before.Inside(method), after.Inside(method)).Changes);
        }
    }

    /// <summary>(So that what is passed over above isn't simply the same to the letter.)</summary>
    [Fact]
    public void TheFileItselfIsAnother()
    {
        using SmallGame before = new(), after = new(SmallGame.Source.Replace("public void Step", "public void Before() { _speeds.RemoveAll(s => s > 3); Log.Warn(\"other texts\"); }\n\npublic void Step"));
        Assert.NotEqual(before.Raw("Step"), after.Raw("Step"));
        Assert.NotEqual(before.Raw("Read"), after.Raw("Read"));
    }

    [Fact]
    public void NothingIsAnotherInTheSameProgram()
    {
        using SmallGame once = new(), again = new();
        Assert.Equal(once.All.Select(i => i.Fingerprint()), again.All.Select(i => i.Fingerprint()));
        Assert.All(once.All.Zip(again.All), pair => Assert.Equal(0, SideBySide.Of(pair.First, pair.Second).Changes));
    }
}
