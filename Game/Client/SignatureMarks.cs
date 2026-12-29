using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The signatures on this player's HUD, for as long as the server has said: in amber, those of their own faction in blue. In a tunnel
/// they fade out with all other marks (<see cref="Markers"/>).
/// </summary>
internal sealed class SignatureMarks(Session session) : IDisposable
{
    private const double Every = 1; // seconds
    private static readonly ColorSRGB Amber = new(255, 190, 90, 255), Blue = new(120, 190, 255, 255);
    private readonly ShownMarks _which = new();
    private readonly Dictionary<string, (SignatureNews News, OwnMark Mark)> _marks = new();
    private double _nextAt = double.NegativeInfinity;

    public void Take(SignatureNews news, double now)
    {
        _which.Take(news, now);
        _nextAt = double.NegativeInfinity;
    }

    /// <param name="eye">Where the player is.</param>
    /// <param name="most">So many at a time.</param>
    public void Tick(Vector3D eye, int most, double now)
    {
        if (now < _nextAt && now > _nextAt - 2 * Every)
            return;
        _nextAt = now + Every;
        if (!_which.Pass(eye, most, now))
            return;
        foreach ((string id, (SignatureNews news, OwnMark mark)) in _marks.ToList())
            if (!_which.Shown.Contains(news))
            {
                mark.Dispose();
                _marks.Remove(id);
            }
        foreach (SignatureNews news in _which.Shown)
            if (!_marks.ContainsKey(news.Id) && OwnMark.Put(session, news.Name, news.At, news.Own ? Blue : Amber) is { } mark)
                _marks[news.Id] = (news, mark);
    }

    public void Dispose()
    {
        foreach ((_, OwnMark mark) in _marks.Values)
            mark.Dispose();
        _marks.Clear();
    }
}
