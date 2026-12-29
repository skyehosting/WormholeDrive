namespace WormholeDrive.Rules;

/// <summary>Goes through a number of things so that one that fails doesn't keep the rest from their turn.</summary>
/// <param name="failed">What to do about one that did; and whether to say so: once a minute for each, however often it fails.</param>
public sealed class EachInTurn<TKey, TValue>(Action<TKey, TValue, Exception, bool> failed) where TKey : notnull
{
    private readonly Dictionary<TKey, double> _said = new();

    /// <param name="now">The time, in seconds from whenever.</param>
    public void Do(IReadOnlyCollection<KeyValuePair<TKey, TValue>> all, double now, Action<TKey, TValue> does)
    {
        foreach ((TKey key, TValue value) in all)
            try
            {
                does(key, value);
            }
            catch (Exception ex)
            {
                failed(key, value, ex, Says(key, now));
            }
    }

    private bool Says(TKey key, double now)
    {
        if (_said.TryGetValue(key, out double at) && now - at < 60 && now >= at) // (the clock begins again with another world)
            return false;
        foreach (TKey over in _said.Where(s => now - s.Value >= 60).Select(s => s.Key).ToList())
            _said.Remove(over);
        _said[key] = now;
        return true;
    }
}
