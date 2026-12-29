using Xunit;

/// <summary>The versions of the game that were looked at, as they are kept in a folder.</summary>
public sealed class KnownTests : IDisposable
{
    private readonly string _folder = Path.Combine(Directory.CreateTempSubdirectory("wormhole-patchcheck-").FullName, "known");
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    private void Write(string version, params (string Method, string Does)[] methods)
    {
        var known = new Known(Version.Parse(version));
        foreach ((string method, string does) in methods)
            known.Add(method, Of(does), method.Contains("Read") ? "Small.Reading" : "Small");
        known.Write(_folder);
    }

    private static Inside Of(string does) => new([new Step(does), new Step("ret")]);

    [Fact]
    public void ComesBackAsItWasWritten()
    {
        Write("4.1.1.97", ("Small.Ship.Step(int, float) : bool", "ldarg"), ("Small.Ship.Read()", "ldstr"));
        Known back = Known.Latest(_folder, new Version(4, 1, 1, 97));
        Assert.Equal((2, new Version(4, 1, 1, 97)), (back.Count, back.Game));
        Assert.Equal((Of("ldarg").Fingerprint(), 2), back.Of("Small.Ship.Step(int, float) : bool", None));
        Assert.Null(back.Of("Small.Ship.Gone()", None));
    }

    [Fact]
    public void LineEndingsDoNotMatter()
    {
        Write("4.1.1.97", ("Small.Ship.Read()", "ldstr"));
        string file = Path.Combine(_folder, "4.1.1.97.txt");
        File.WriteAllText(file, File.ReadAllText(file).Replace("\n", "\r\n"));
        Assert.Equal((Of("ldstr").Fingerprint(), 2), Known.Latest(_folder, new Version(4, 1, 1, 97)).Of("Small.Ship.Read()", None));
    }

    [Theory]
    [InlineData("4.1.1.97", "4.1.1.97")]
    [InlineData("4.1.2.5", "4.1.1.97")] // (4.1.10.3 is newer than that, though it comes first by its letters)
    [InlineData("4.1.11.0", "4.1.10.3")]
    [InlineData("4.0.0.1", "4.1.0.80")] // (older than all: the nearest)
    public void TheVersionLastLookedAt(string game, string last)
    {
        foreach (string version in new[] { "4.1.0.80", "4.1.1.97", "4.1.10.3" })
            Write(version, ("Small.Ship.Read()", "ldstr"));
        Assert.Equal(Version.Parse(last), Known.Latest(_folder, Version.Parse(game)).Game);
    }

    [Fact]
    public void NoneLookedAtYet() => Assert.Null(Known.Latest(_folder, new Version(4, 1, 1, 97)));

    /// <summary>Fingerprints made another way can't be compared: that isn't a change of Keen's.</summary>
    [Fact]
    public void AnotherWayOfReadingIsSaid()
    {
        Write("4.1.1.97", ("Small.Ship.Read()", "ldstr"));
        string file = Path.Combine(_folder, "4.1.1.97.txt");
        File.WriteAllText(file, File.ReadAllText(file).Replace("# read by: ", "# read by: 9"));
        Assert.Contains("--write", Assert.Throws<InvalidDataException>(() => Known.Latest(_folder, new Version(4, 1, 1, 97))).Message);
    }

    /// <summary>As it can be left by joining branches that each wrote it anew, or by a cut.</summary>
    [Theory]
    [InlineData("<<<<<<< HEAD")]
    [InlineData("=======")]
    [InlineData(">>>>>>> 75ddb85 (The tunnel's material says which style it is in)")]
    [InlineData("3dfeb96cd4dbe15d    19 Small")]
    [InlineData("3dfeb96cd4dbe15d    19 Small Small.Ship.Read()")] // (it is in there already)
    public void ADamagedLineIsSaidWithItsPlaceAndTheWayOut(string line)
    {
        Write("4.1.1.97", ("Small.Ship.Read()", "ldstr"));
        string file = Path.Combine(_folder, "4.1.1.97.txt");
        File.AppendAllText(file, line + "\n");
        string said = Assert.Throws<InvalidDataException>(() => Known.Latest(_folder, new Version(4, 1, 1, 97))).Message;
        Assert.Contains($"{file} is damaged in line 6 (\"{line}\")", said);
        Assert.Contains("--write", said);
    }

    [Fact]
    public void WhatNothingOfOursWasIsGone()
    {
        Write("4.1.1.97", ("Small.Ship.Step(int)", "ldarg"), ("Small.Ship.Turn(int)", "ldarg"), ("Small.Ship.Read()", "ldstr"));
        Known known = Known.Latest(_folder, new Version(4, 1, 1, 97));
        Assert.Equal(["Small.Ship.Read()"], known.Gone(new HashSet<string> { "Small.Ship.Step(int, bool)", "Small.Ship.Turn(int)", "Small.Ship.New()" })); // (Step only takes something else)
        Assert.Empty(known.Gone(new HashSet<string> { "Small.Ship.Step(int)", "Small.Ship.Turn(int)", "Small.Ship.Read()" }));
    }

    [Fact]
    public void OneThatTakesSomethingElseNowIsKnownByItsName()
    {
        Write("4.1.1.97", ("Small.Ship.Step(int)", "ldarg"), ("Small.Ship.Turn(int)", "ldarg"), ("Small.Ship.Turn(float)", "ldstr"));
        Known known = Known.Latest(_folder, new Version(4, 1, 1, 97));
        Assert.NotNull(known.Of("Small.Ship.Step(int, bool)", new HashSet<string> { "Small.Ship.Step(int, bool)" }));
        Assert.Null(known.Of("Small.Ship.Turn(bool)", new HashSet<string> { "Small.Ship.Turn(bool)" })); // (which of the two was it?)
        Assert.Equal((Of("ldstr").Fingerprint(), 2), known.Of("Small.Ship.Turn(bool)", new HashSet<string> { "Small.Ship.Turn(bool)", "Small.Ship.Turn(int)" }));
    }

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_folder)!, true);
}
