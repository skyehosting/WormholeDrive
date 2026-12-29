using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>
/// How a server's word comes to a player's game: so long after, more or less, some of it lost, and of small far ships only every second or
/// fourth sample (SceneSubsetServerSessionComponent: by half the ship's diagonal against its distance, 0.05 and 0.015; what isn't in the same
/// world at all comes at the full rate).
/// </summary>
/// <param name="Drifts">Until it hears more, the game lets every ship fly on by its own physics at the speed it had (believed); else it stands where it was last.</param>
/// <param name="Sees">Ships further off than this leave the player's game altogether, and are built up anew once they are near again (EnforceSceneSubset, as another plugin for servers has it).</param>
/// <param name="News">How much later than their ship is moved the player's game is told of their trip; infinite: never.</param>
sealed record Net(string Name, double Delay = 0, double Jitter = 0, bool Thinned = false, double Lost = 0, bool Drifts = true, double News = 0, double Sees = double.PositiveInfinity)
{
    /// <summary>Single player, or the host: one step of the server a frame, each as long as the frame.</summary>
    public static readonly Net Here = new("single player");
    public static readonly Net Near = new("server, 50 ms", 0.05, 0.004, true);
    public static readonly Net Far = new("server, 200 ms, uneven", 0.2, 0.03, true, 0.02);
    /// <summary>The same if ships stand still between two samples.</summary>
    public static readonly Net Stiff = new("server, 100 ms, no drift", 0.1, 0.01, true, 0.01, false);
    /// <summary>The words about the trip come on another way than the ships' places, and may be late, or lost.</summary>
    public static readonly Net LateNews = new("50 ms, news 0.4 s later", 0.05, 0.004, true, News: 0.4);
    public static readonly Net NoNews = new("50 ms, never told", 0.05, 0.004, true, News: double.PositiveInfinity);
    public static readonly Net Streams = new("50 ms, far ships leave the game", 0.05, 0.004, true, Sees: 1e6);
    public bool Local => this == Here;
}

/// <summary>One player's line to the server: what was sent, and what has come.</summary>
sealed class Wire(Net net, int seed)
{
    private readonly Random _chance = new(seed);
    private readonly Queue<(double Comes, Traveller Ship, Sighted? Seen)> _way = new();
    private readonly Dictionary<Traveller, Vector3D> _sent = [];
    private readonly Dictionary<Traveller, (Sighted Seen, double Since)> _has = [];
    private readonly Dictionary<Traveller, double> _nearSince = [];
    private const double Built = 0.7; // seconds
    private readonly HashSet<Traveller> _quiet = []; // told that it stands
    private double _last;
    private int _step;

    /// <summary>Everyone as this game draws them this frame.</summary>
    public Dictionary<Traveller, Sighted> Newest { get; } = [];

    /// <summary>Those that have left this game since the last frame.</summary>
    public List<Traveller> Gone { get; } = [];

    /// <summary>After a step of the server.</summary>
    public void Send(Crossing world, Traveller me, IEnumerable<Traveller> ships)
    {
        _step++;
        double comes = Math.Max(_last, world.Now + net.Delay + net.Jitter * _chance.NextDouble());
        bool lost = _chance.NextDouble() < net.Lost;
        _last = comes;
        Vector3D mine = world.Place(me).At;
        int nth = 0;
        foreach (Traveller s in ships)
        {
            nth++;
            (Vector3D at, Vector3D speed) = world.Place(s);
            bool moved = _sent.TryGetValue(s, out Vector3D before) && (at - before).Length() > 5000;
            if ((at - mine).Length() > net.Sees)
            {
                if (_nearSince.Remove(s))
                    _way.Enqueue((comes, s, null));
                continue;
            }
            if (_nearSince.TryAdd(s, _sent.ContainsKey(s) ? world.Now : double.NegativeInfinity) || world.Now - _nearSince[s] < Built)
                if (world.Now - _nearSince[s] < Built)
                    continue;
            double far = (at - mine).Length(), looks = far > 1e5 ? 1 : 0.5 * s.Hull.Extent / Math.Max(far, 1);
            int every = !net.Thinned || s == me || looks >= 0.05 ? 1 : looks >= 0.015 ? 2 : 4;
            if (!moved && (lost || (_step + nth) % every != 0))
                continue;
            // (The server tells of a ship only when its place or its speed changes: ServerSessionComponent.SyncMotionState, OnChanged.)
            if (speed.LengthSquared() == 0 && _sent.TryGetValue(s, out Vector3D stood) && stood == at && !_quiet.Add(s))
                continue;
            if (speed.LengthSquared() > 0)
                _quiet.Remove(s);
            _sent[s] = at;
            _way.Enqueue((comes, s, new Sighted(at, speed, world.Now, s.Hull.HalfLength, s.Hull.Width / 2) { Turn = world.Turned(s) }));
        }
    }

    /// <summary>All that has come by now.</summary>
    public void Take(double now)
    {
        Gone.Clear();
        while (_way.Count > 0 && _way.Peek().Comes <= now)
        {
            (_, Traveller ship, Sighted? word) = _way.Dequeue();
            if (word is { } seen)
                _has[ship] = (seen, now);
            else if (_has.Remove(ship) && Newest.Remove(ship))
                Gone.Add(ship);
        }
        foreach ((Traveller ship, (Sighted last, double since)) in _has)
        {
            double on = net.Drifts ? now - since : 0;
            Newest[ship] = last with { At = last.At + last.Speed * on, Time = last.Speed.LengthSquared() == 0 ? last.Time : last.Time + on };
        }
    }
}
