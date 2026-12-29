namespace WormholeDrive.Rules;

/// <summary>
/// Work that has to be done for everybody once in a while, spread over time: each gets a turn about every so many seconds, a few at a
/// time, so that no single moment has to carry them all.
/// </summary>
/// <param name="every">Seconds for one round.</param>
public sealed class Turns<T>(double every)
{
    private readonly Queue<T> _waiting = new();
    private double _round = double.NegativeInfinity, _last = double.NegativeInfinity;
    private int _of;

    /// <summary>Whose turn it is now.</summary>
    /// <param name="all">Asked only as a round begins.</param>
    public List<T> Now(double now, Func<IReadOnlyCollection<T>> all)
    {
        double since = double.IsFinite(_last) ? Math.Clamp(now - _last, 0, every) : 0; // (the first time: one only)
        _last = now;
        if (_waiting.Count == 0 && (now - _round >= every || now < _round))
        {
            _round = now;
            foreach (T one in all())
                _waiting.Enqueue(one);
            _of = _waiting.Count;
        }
        // (A round is done after four fifths of its time, however the frames fall.)
        int most = (int)Math.Ceiling(_of * since / (0.8 * every));
        var turn = new List<T>();
        for (int i = 0; i < Math.Max(1, most) && _waiting.TryDequeue(out T? next); i++)
            turn.Add(next);
        return turn;
    }
}
