namespace WormholeDrive.Rules;

/// <summary>
/// Lets go of whoever still belongs to a place in the world (a wreck, an outpost) before a wormhole takes them far away. The game puts
/// such a place away, with all that belongs to it, once nobody is near. Who flies out of it is let go at its edge; who is taken out of
/// it by a wormhole is over the edge and far away in one step, and could be put away with the place while in the tunnel.
/// </summary>
public static class AreaRelease
{
    /// <summary>One by one: one that can't be let go doesn't keep the others.</summary>
    /// <param name="travelling">Those who really go, and nobody else: what stays behind stays with its place.</param>
    /// <param name="belongs">Whether one belongs to a place.</param>
    /// <param name="letGo">Has the game let go of one; whether it did.</param>
    /// <param name="failed">Hears of one where that failed.</param>
    /// <returns>How many were let go, and how many still belong to their place.</returns>
    public static (int Free, int Held) LetGo<T>(IEnumerable<T> travelling, Func<T, bool> belongs, Func<T, bool> letGo, Action<Exception> failed)
    {
        int free = 0, held = 0;
        foreach (T one in travelling.ToList())
            try
            {
                if (!belongs(one))
                    continue;
                if (letGo(one))
                    free++;
                else
                    held++;
            }
            catch (Exception ex)
            {
                held++;
                failed(ex);
            }
        return (free, held);
    }
}
