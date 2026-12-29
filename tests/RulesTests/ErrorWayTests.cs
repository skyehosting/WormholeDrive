using System.Diagnostics;
using System.Runtime.CompilerServices;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Two hooked methods, one in the other, each throwing on anew what comes through it, as Harmony has them do.</summary>
public class ErrorWayTests
{
    private readonly ErrorWay _way = new(frame => frame.GetMethod());
    private readonly List<string> _begun = [];

#pragma warning disable CA2200 // (that it begins anew is what this is about)
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Outer(Action does)
    {
        try { Between(does); }
        catch (Exception ex) { Note(ex, "outer"); throw ex; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Between(Action does)
    {
        try { Inner(does); }
        catch (NotSupportedException ex) { throw new InvalidOperationException("put into another", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Inner(Action does)
    {
        try
        {
            does();
            throw Own;
        }
        catch (Exception ex) { Note(ex, "inner"); throw ex; }
    }

#pragma warning restore CA2200

    private static readonly Exception Kept = new("kept"), Own = new("kept, and thrown in the hooked method itself");

    private void Note(Exception ex, string at)
    {
        if (_way.Begins(ex, new StackTrace(ex, false).GetFrames()))
            _begun.Add(at);
    }

    private string[] Begun(int times, Action<Action> through, Action does)
    {
        _begun.Clear();
        for (int i = 0; i < times; i++)
            Assert.ThrowsAny<Exception>(() => through(does));
        return [.. _begun];
    }

    [Fact]
    public void On_its_way_up_it_is_met_once() => Assert.Equal(["inner"], Begun(1, Outer, () => throw new Exception("new")));

    [Fact]
    public void Also_when_it_is_put_into_another_on_the_way() => Assert.Equal(["inner"], Begun(1, Outer, () => throw new NotSupportedException()));

    [Fact]
    public void One_that_is_kept_and_thrown_again_counts_every_time()
    {
        Assert.Equal(["inner", "inner", "inner"], Begun(3, Outer, () => throw Kept));
        Assert.Equal(["inner", "inner", "inner"], Begun(3, Inner, () => throw Kept));
    }

    [Fact]
    public void Also_one_that_the_hooked_method_throws_itself()
    {
        Assert.Equal(["inner", "inner", "inner"], Begun(3, Inner, () => { }));
        Assert.Equal(["inner", "inner", "inner"], Begun(3, Outer, () => { }));
    }

    private static class Broken
    {
        public static readonly int Number = int.Parse("none");
    }

    [Fact]
    public void Also_a_class_that_could_not_start() => Assert.Equal(["inner", "inner", "inner"], Begun(3, Outer, () => GC.KeepAlive(Broken.Number)));

    [Fact]
    public void One_kept_by_a_task_or_the_like_comes_with_the_way_it_had()
    {
        var kept = new Lazy<int>(() => throw new Exception("kept with its way"));
        Assert.Equal(["inner", "inner", "inner"], Begun(3, Outer, () => GC.KeepAlive(kept.Value)));
    }
}
