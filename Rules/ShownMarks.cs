using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Which signatures show on this player's HUD: those the server has sent whose time isn't up, and of them the nearest few. It knows
/// nothing of how they are drawn.
/// </summary>
public sealed class ShownMarks
{
    private readonly Dictionary<string, (SignatureNews News, double Until)> _known = new();
    private List<SignatureNews> _shown = [];
    private bool _changed;

    /// <summary>What shows now, the nearest first.</summary>
    public IReadOnlyList<SignatureNews> Shown => _shown;

    /// <param name="now">Seconds, by this player's own clock.</param>
    public void Take(SignatureNews news, double now)
    {
        foreach (string old in news.Instead ?? [])
            _known.Remove(old);
        if (news.Left > 0)
            _known[news.Id] = (news, now + news.Left);
        else
            _known.Remove(news.Id);
        _changed = true;
    }

    /// <param name="most">So many show at a time.</param>
    /// <returns>Whether what shows isn't what showed before.</returns>
    public bool Pass(Vector3D eye, int most, double now)
    {
        if (_known.Count == 0 && !_changed)
            return false;
        foreach (string over in _known.Where(k => k.Value.Until <= now).Select(k => k.Key).ToList())
            _known.Remove(over);
        List<SignatureNews> nearest = _known.Values.Select(k => k.News).OrderBy(n => ((Vector3D)n.At - eye).LengthSquared()).Take(most).ToList();
        _changed = false;
        if (nearest.Count == _shown.Count && nearest.All(_shown.Contains))
            return false;
        _shown = nearest;
        return true;
    }
}
