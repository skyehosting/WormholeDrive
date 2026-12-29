namespace WormholeDrive.Rules;

/// <summary>
/// How often something may be done: at once, and then again only after so many seconds. Whoever is told "not yet" keeps what they want done
/// and asks again, so the last wish is always carried out.
/// </summary>
public sealed class Pace(double every)
{
    private double _last = double.NegativeInfinity;

    public bool Allows(double now)
    {
        if (now - _last < every && now >= _last) // (the clock begins again with another world)
            return false;
        _last = now;
        return true;
    }
}
