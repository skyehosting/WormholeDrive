namespace WormholeDrive.Rules;

/// <summary>
/// What of errors that may come again with every step is worth a line in the log: each one whole the first time, then only how often it has
/// come, whenever that has grown tenfold; and never more than a few lines a minute, whatever comes. Any thread may ask.
/// </summary>
public sealed class ErrorTally
{
    /// <summary>The most a minute gets of either kind of line. They don't share, so that a new error finds room beside one that rages.</summary>
    public const int WholeAMinute = 4, CountsAMinute = 3;
    private const int Most = 256; // errors that it remembers; any more count as one

    private readonly Dictionary<int, (long Times, long Written)> _errors = new();
    private readonly Queue<double> _whole = new(), _counts = new(); // when the last lines were written

    /// <summary>
    /// Another error. If it is to be written: how often it has come by now, and whether whole, as it hasn't been before. One there was no
    /// room for is written whole when it comes again.
    /// </summary>
    /// <param name="kind">What makes it the same error as one before.</param>
    /// <param name="now">The time, in seconds from whenever.</param>
    public (long Times, bool Whole)? Hear(int kind, double now)
    {
        lock (_errors)
        {
            if (_errors.Count >= Most && !_errors.ContainsKey(kind))
                kind = 0;
            (long times, long written) = _errors.GetValueOrDefault(kind);
            times++;
            bool says = written == 0 ? Room(_whole, WholeAMinute, now) : times >= 10 * written && Room(_counts, CountsAMinute, now);
            _errors[kind] = (times, says ? times : written);
            return says ? (times, written == 0) : null;
        }
    }

    /// <summary>Takes one of the lines the minute has, if any is left.</summary>
    private static bool Room(Queue<double> lines, int most, double now)
    {
        while (lines.TryPeek(out double at) && now - at >= 60)
            lines.Dequeue();
        if (lines.Count >= most)
            return false;
        lines.Enqueue(now);
        return true;
    }
}
