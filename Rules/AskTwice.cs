namespace WormholeDrive.Rules;

/// <summary>
/// What needs a second press to go ahead, and what exactly was asked about: a second press counts only for that. If the distance or the
/// goal has been changed in between, it is asked anew, so that a "yes" never turns into another kind of jump.
/// </summary>
public sealed class AskTwice<T>(double within) where T : notnull
{
    private readonly Dictionary<T, (string What, double At)> _asked = new();

    /// <summary>True if <paramref name="who"/> was asked about just this a moment ago. If not, this counts as asking.</summary>
    public bool Confirms(T who, string what, double now)
    {
        if (_asked.Remove(who, out var asked) && asked.What == what && now - asked.At < within)
            return true;
        _asked[who] = (what, now);
        return false;
    }

    public void Forget(T who) => _asked.Remove(who);
}
