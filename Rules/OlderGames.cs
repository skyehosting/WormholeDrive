namespace WormholeDrive.Rules;

/// <summary>
/// Tells which players have an older plugin. A game from 0.9.0 on says hello, with its version, as soon as the server has said what it
/// knows; one before that can't. Whoever hasn't said it after a while plays with one of those. Whoever said a version that lacks something
/// of this server's blocks (<see cref="VersionNotes.StoresIce"/>) is due after the same while: they were told at once, but perhaps behind the loading screen.
/// </summary>
public sealed class OlderGames(double wait = 30)
{
    private readonly Dictionary<long, double> _greeted = new();
    private readonly Dictionary<long, string> _versions = new();
    private readonly HashSet<long> _told = new();

    public void Greeted(long player, double now)
    {
        if (!_told.Contains(player) && (!_versions.TryGetValue(player, out string? version) || !VersionNotes.StoresIce(version)))
            _greeted[player] = now;
    }

    public void SaidHello(long player, string version)
    {
        _versions[player] = version;
        if (VersionNotes.StoresIce(version))
            _greeted.Remove(player);
    }

    /// <summary>Whether a player is known to play with one from before 0.9.0.</summary>
    public bool Silent(long player) => _told.Contains(player) && !_versions.ContainsKey(player);

    /// <summary>Those whose time is up now, each once, with the version they said (null: none).</summary>
    public IReadOnlyList<(long Player, string? Version)> Due(double now)
    {
        if (_greeted.Count == 0)
            return [];
        List<long> due = _greeted.Where(g => now - g.Value > wait).Select(g => g.Key).ToList();
        foreach (long player in due)
        {
            _greeted.Remove(player);
            _told.Add(player);
        }
        return [.. due.Select(p => (p, _versions.GetValueOrDefault(p)))];
    }

    /// <summary>They have left: if they come back, perhaps with another version, it is looked at afresh.</summary>
    public void Forget(Func<long, bool> stillHere)
    {
        foreach (long gone in _greeted.Keys.Concat(_versions.Keys).Where(p => !stillHere(p)).ToList())
        {
            _greeted.Remove(gone);
            _versions.Remove(gone);
        }
        _told.RemoveWhere(p => !stillHere(p));
    }
}
