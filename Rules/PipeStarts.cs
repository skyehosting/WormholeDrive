namespace WormholeDrive.Rules;

/// <summary>
/// Where to begin looking through the conveyors round a drive. Dozens of pipes may stand against it and all be one network: going
/// through that once is enough. Only a sorter lets things through one way and not the other, so what lies behind one is begun by itself.
/// </summary>
public static class PipeStarts
{
    /// <summary>One of the touching pieces for each part of the network that has no sorter in it, and each sorter that touches.</summary>
    /// <param name="next">What a piece is joined to.</param>
    public static List<T> Of<T>(IEnumerable<T> touching, Func<T, IEnumerable<T>> next, Func<T, bool> sorts) where T : notnull
    {
        var seen = new HashSet<T>();
        var starts = new List<T>();
        var open = new Stack<T>();
        foreach (T one in touching)
        {
            if (!seen.Add(one))
                continue;
            starts.Add(one);
            if (!sorts(one))
                open.Push(one);
            while (open.TryPop(out T? at))
                foreach (T beyond in next(at))
                    if (!sorts(beyond) && seen.Add(beyond))
                        open.Push(beyond);
        }
        return starts;
    }
}
