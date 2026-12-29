namespace WormholeDrive.Game;

/// <summary>
/// Tells the log which blocks were replaced as a world, a stored ship or a blueprint was read: one line for each of them. Nobody says when
/// the last block has been read, so it is told once none has followed for a moment.
/// </summary>
internal sealed class SwapNews
{
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(3);
    private readonly Dictionary<(string Old, string New), int> _replaced = [];
    private Timer? _told;

    /// <summary>It is a whole world that is read, not a ship or a blueprint.</summary>
    public bool World { private get; set; }

    public void Replaced(string old, string now)
    {
        lock (_replaced)
        {
            (string, string) pair = (Plain(old), Plain(now));
            _replaced[pair] = _replaced.GetValueOrDefault(pair) + 1;
            (_told ??= new Timer(_ => Tell())).Change(Quiet, Timeout.InfiniteTimeSpan);
        }
    }

    private static string Plain(string name) => name.Replace("_ServerComposition", "");

    private void Tell()
    {
        string what;
        lock (_replaced)
        {
            if (_replaced.Count == 0)
                return;
            int all = _replaced.Values.Sum();
            what = $"{all} {(all == 1 ? "block was" : "blocks were")} replaced as {(World ? "the world" : "a blueprint or a stored ship")} was read: "
                + string.Join(", ", _replaced.Select(r => $"{r.Value} x {r.Key.Old} by {r.Key.New}"));
            _replaced.Clear();
        }
        WormholePlugin.Say(what + ".");
    }
}
