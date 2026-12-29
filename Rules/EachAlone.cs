namespace WormholeDrive.Rules;

/// <summary>Works through things that go on for a while, each on its own: one that fails is given up, and never keeps those behind it, or what comes after them all, waiting.</summary>
public static class EachAlone
{
    /// <param name="under">What is going on. Whatever is over leaves it, and whatever fails.</param>
    /// <param name="over">Takes one a step further; whether it is over.</param>
    /// <param name="failed">Hears of one that failed, once it is out of the list.</param>
    public static void Step<T>(List<T> under, Func<T, bool> over, Action<T, Exception> failed)
    {
        foreach (T one in under.ToList())
            try
            {
                if (over(one))
                    under.Remove(one);
            }
            catch (Exception ex)
            {
                under.Remove(one);
                failed(one, ex);
            }
    }
}
