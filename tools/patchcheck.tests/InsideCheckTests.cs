using Xunit;

/// <summary>What the check says, from a first look at a version of the game to the one after it.</summary>
public sealed class InsideCheckTests : IDisposable
{
    private readonly string _known = Directory.CreateTempSubdirectory("wormhole-patchcheck-").FullName;

    private string Ask(SmallGame game, Action<InsideCheck, List<string>> ask, params string[] methods)
    {
        var said = new List<string>();
        using (var check = new InsideCheck(game.Folder, _known, game.Hooked(methods)))
            ask(check, said);
        return string.Join('\n', said);
    }

    private string Compare(SmallGame game, params string[] methods) => Ask(game, (check, said) => check.Compare(said.Add), methods);

    private void Write(SmallGame game, params string[] methods) => Ask(game, (check, said) => check.Write(said.Add), methods);

    [Fact]
    public void FirstThereIsNothingToCompareWith()
    {
        using var game = new SmallGame();
        Assert.Contains("--write", Compare(game, "Step"));
    }

    [Fact]
    public void TheSameVersion()
    {
        using var game = new SmallGame();
        Write(game, "Step", "Load");
        Assert.Equal("Nothing changed inside the 2 game methods we hook or count on since 1.0.0.0, the version we last looked at.", Compare(game, "Step", "Load"));
    }

    [Fact]
    public void ANewVersionWithNothingNewInside()
    {
        using SmallGame game = new(), next = new(SmallGame.Source.Replace("public float Speed;", "public int Seats; public float Speed;"), "1.0.1.0");
        Write(game, "Step", "Load");
        string said = Compare(next, "Step", "Load");
        Assert.StartsWith("Nothing changed inside the 2 game methods", said);
        Assert.Contains("the game is 1.0.1.0 now", said);
        Assert.Contains("--write", said);
    }

    [Fact]
    public void AChangeIsSaidWithTheHookOfOursAndGoesOnceItIsWrittenDown()
    {
        using SmallGame game = new(), next = new(SmallGame.Source.Replace("push * 0.5f", "push * 0.6f"), "1.0.1.0");
        Write(game, "Step", "Load");
        string said = Compare(next, "Step", "Load");
        Assert.StartsWith("KEEN CHANGED the inside of 1 of the 2 game methods we hook or count on since 1.0.0.0", said);
        Assert.Matches(@"\n  Ship\.Step in Small\.Ships \(\d+ instructions, as many as before\): Hooks\.AfterStep runs after it\n", said);
        Assert.DoesNotContain("Load", said);
        Write(next, "Step", "Load");
        Assert.Equal("Nothing changed inside the 2 game methods we hook or count on since 1.0.1.0, the version we last looked at.", Compare(next, "Step", "Load"));
    }

    [Fact]
    public void AHookThatIsNewIsNotCalledAChange()
    {
        using var game = new SmallGame();
        Write(game, "Step");
        string said = Compare(game, "Step", "Load");
        Assert.StartsWith("Nothing changed inside the 1 game methods", said);
        Assert.Contains("nothing can be said of: Ship.Small.Ships.ILoads", said);
    }

    /// <summary>One renamed in the game that is only looked up by name: the plugin comes without it then, and all the rest still fits.</summary>
    [Fact]
    public void OneThatIsNoLongerFoundIsSaid()
    {
        using SmallGame game = new(), next = new(SmallGame.Source.Replace("int[] Table()", "int[] Tables()").Replace("Table()[0]", "Tables()[0]"), "1.0.1.0");
        Write(game, "Step", "Table");
        string said = Compare(next, "Step");
        Assert.StartsWith("NO LONGER FOUND: 1 of the 2 game methods written down for 1.0.0.0: Small.Ships.Ship.Table. ", said);
        Assert.Contains("\nNothing changed inside the other 1 game methods", said);
        Assert.Contains("--write", said);
        var to = new StringWriter();
        Ask(next, (check, _) => check.Show(game.Folder, null, to), "Step");
        Assert.Contains("No longer found, or no longer used by us, of those written down for 1.0.0.0: Small.Ships.Ship.Table.", to.ToString());
        Write(next, "Step");
        Assert.StartsWith("Nothing changed inside the 1 game methods", Compare(next, "Step"));
    }

    [Fact]
    public void AFolderWithoutAGameIsSaid()
    {
        using var game = new SmallGame();
        Assert.Contains(_known, Assert.Throws<FileNotFoundException>(() => Ask(game, (check, _) => check.Show(_known, null, TextWriter.Null), "Step")).Message);
    }

    [Fact]
    public void WhatChangedIsShownFromTheOldFiles()
    {
        using SmallGame game = new(), next = new(SmallGame.Source.Replace("push * 0.5f", "push * 0.6f").Replace("label.Length + 1", "label.Length + 2"), "1.0.1.0");
        var to = new StringWriter();
        Ask(next, (check, _) => check.Show(game.Folder, null, to), "Step", "Load", "Read");
        string shown = to.ToString();
        Assert.Matches(@"  ~ ldc\.r4 0\.5 +\| ldc\.r4 0\.6", shown);
        Assert.Matches(@"  ~ ldc\.i4 1 +\| ldc\.i4 2", shown);
        Assert.Contains("2 changed inside between 1.0.0.0 and 1.0.1.0, 1 the same.", shown);
        to = new StringWriter();
        Ask(next, (check, _) => check.Show(game.Folder, "step", to), "Step", "Load", "Read");
        Assert.Contains("1 changed inside between 1.0.0.0 and 1.0.1.0, 0 the same", to.ToString());
    }

    public void Dispose() => Directory.Delete(_known, true);
}
