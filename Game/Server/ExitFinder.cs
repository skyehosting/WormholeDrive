using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Finds one ship its exit near its goal: has the game load and look at one place after another (<see cref="ExitSearch"/>), until one is clear.</summary>
/// <param name="around">What there is round the goal now, all but the place kept for this ship itself.</param>
internal sealed class ExitFinder(Session session, ExitSearch search, double radius, double halfLength, Func<Surroundings> around) : IDisposable
{
    private Landing? _look;

    /// <summary>The place it is after, or has found: nobody else's exit goes there meanwhile.</summary>
    public ExitWay? Kept => search.Place is { } place ? new ExitWay(place.Centre, place.Axis, radius) : null;

    /// <summary>The place that was found to be clear; null as long as there is none.</summary>
    public ExitPlace? Found { get; private set; }

    /// <summary>Moves things along. True once it is over: <see cref="Found"/>, or there is none.</summary>
    /// <param name="entrance">Where the wormhole would open now.</param>
    public bool Poll(double now, Func<Vector3D> entrance)
    {
        if (Found != null || search.Failed)
            return true;
        if (_look != null)
        {
            if (!_look.Poll(now))
                return false;
            LookAnswer answer = !_look.Answered ? LookAnswer.Silent : _look.NoRoom ? LookAnswer.NoRoom : LookAnswer.Clear;
            bool taken = search.Take(answer, _look.Shift, around());
            _look.Dispose();
            _look = null;
            if (taken)
            {
                Found = search.Place;
                return true;
            }
            Log.Write($"A place to come out was no good ({answer}): looking for another.");
        }
        if (search.Next(entrance(), around(), now) is not { } next)
            return true;
        _look = At(session, next.Centre, next.Axis, radius, halfLength, now);
        return false;
    }

    /// <summary>The way there from where it opens in the end. Null: none leads there from there.</summary>
    public WayRound? Way(Vector3D entrance) => search.Way(entrance, around());

    /// <summary>A look at the room in front of an exit, as wide as the opening and as long as the ship: silence is not taken for clear.</summary>
    internal static Landing At(Session session, Vector3D centre, Vector3D axis, double radius, double halfLength, double now) =>
        new(session, centre + axis * (halfLength + radius), Quaternion.CreateFromForwardUp((Vector3)axis, Math.Abs(axis.Y) < 0.9 ? Vector3.Up : Vector3.Right),
            new Vector3D(radius, radius, halfLength + radius), 300, now) { Sure = ExitSearch.Patience };

    public void Dispose()
    {
        _look?.Dispose();
        _look = null;
    }
}
