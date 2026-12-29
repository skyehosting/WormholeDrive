using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What the game said about a place once it had loaded it: clear (moved a little, at most), full of rock or ships, or nothing in time.</summary>
public enum LookAnswer { Clear, NoRoom, Silent }

/// <summary>
/// The search for a place to come out near a goal, look by look. Each place <see cref="Arrival"/> finds is loaded and looked at by the
/// game. One that doesn't answer is not taken for clear: it is looked at once more, and then one further out. After five looks round
/// the goal, two above it, or twenty seconds, there is none, and nothing has been paid.
/// </summary>
public sealed class ExitSearch(Arrival arrival, double now)
{
    public const double Seconds = 20;
    /// <summary>A place has this long to answer.</summary>
    public const double Patience = 6;
    private const int LooksAround = 5, LooksAbove = 2;
    private const double Step = 500; // metres further out after silence

    private int _around, _above, _silent;
    private bool _again;

    /// <summary>The place being looked at. Kept for this ship meanwhile.</summary>
    public ExitPlace? Place { get; private set; }
    /// <summary>It is over, and there is none.</summary>
    public bool Failed { get; private set; }

    /// <summary>The next place to look at. Null, and <see cref="Failed"/>, if there is none.</summary>
    /// <param name="entrance">Where the way would begin now.</param>
    public ExitPlace? Next(Vector3D entrance, Surroundings around, double time)
    {
        if (_again && Place is { } same)
        {
            _again = false;
            _around++;
            if (time - now < Seconds && arrival.Fine(same.Centre, same.Axis, around))
                return same;
        }
        Place = null;
        if (time - now < Seconds)
        {
            if (_around < LooksAround && _above == 0 && (Place = arrival.Around(entrance, around, Step * (_silent / 2))) != null)
                _around++;
            else if (_above < LooksAbove && (Place = arrival.Above(entrance, around)) != null)
                _above++;
        }
        Failed = Place == null;
        return Place;
    }

    /// <summary>What the look at <see cref="Place"/> came to. True: it is the one, moved by <paramref name="shift"/>.</summary>
    public bool Take(LookAnswer answer, Vector3D shift, Surroundings around)
    {
        if (Place is not { } looked)
            return false;
        if (answer == LookAnswer.Silent)
        {
            _again = ++_silent % 2 == 1;
            return false;
        }
        // (Only now that it is loaded are its zones and what was built there known: everything is asked again.)
        if (answer != LookAnswer.Clear || !arrival.Fine(looked.Centre + shift, looked.Axis, around))
            return false;
        Place = looked with { Centre = looked.Centre + shift };
        return true;
    }

    /// <summary>The way there from where the entrance stands in the end; null if none leads there any more.</summary>
    public WayRound? Way(Vector3D entrance, Surroundings around) => Place is { } place ? WayRound.Find(entrance, place.Centre, arrival.Room, around.Planets) : null;
}
