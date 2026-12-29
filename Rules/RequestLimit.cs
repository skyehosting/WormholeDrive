namespace WormholeDrive.Rules;

/// <summary>How often each player may ask something of the server: so many times within any second.</summary>
public sealed class RequestLimit(int most = 10)
{
    private readonly Dictionary<long, Queue<double>> _asked = new();

    public bool Allows(long player, double now)
    {
        if (!_asked.TryGetValue(player, out Queue<double>? times))
            _asked[player] = times = new Queue<double>();
        while (times.TryPeek(out double first) && (now - first >= 1 || now < first)) // (the clock begins again with another world)
            times.Dequeue();
        if (times.Count >= most)
            return false;
        times.Enqueue(now);
        return true;
    }
}
