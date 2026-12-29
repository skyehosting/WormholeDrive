namespace WormholeDrive.Rules;

/// <summary>One text that waits for a player.</summary>
/// <param name="Who">The game's number for them.</param>
/// <param name="Left">Seconds of the server running it still waits.</param>
public sealed record Waiting(long Who, string Text, double Left);

/// <summary>
/// What happened to players while they were out of the game: told as they come back. One text each, the newest, for thirty days of the
/// server running. Saved with the trips.
/// </summary>
public sealed class Untold
{
    public const double Days = 30;
    private readonly Dictionary<long, Waiting> _waiting = new();

    public IReadOnlyCollection<Waiting> All => _waiting.Values;

    public void Keep(long who, string text) => _waiting[who] = new Waiting(who, text, Days * 86400);

    /// <summary>What there is to tell a player who is back; they are told once.</summary>
    public string? Take(long who) => _waiting.Remove(who, out Waiting? one) ? one.Text : null;

    public void Tick(double seconds)
    {
        if (_waiting.Count > 0)
            foreach (Waiting one in _waiting.Values.ToList())
                if (one.Left <= seconds)
                    _waiting.Remove(one.Who);
                else
                    _waiting[one.Who] = one with { Left = one.Left - seconds };
    }

    /// <summary>What a save held of it.</summary>
    public void Load(IEnumerable<Waiting>? saved)
    {
        _waiting.Clear();
        foreach (Waiting one in saved ?? [])
            if (one is { Text.Length: > 0, Left: > 0 })
                _waiting[one.Who] = one;
    }
}
