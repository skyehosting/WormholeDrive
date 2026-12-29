using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Who notices an opening: everybody aboard a ship or station whose wormhole drive works and reaches that far, with a working antenna
/// aboard. Each opening is put to every drive once, so many in a tick for all openings together: with ten at once the last answers come
/// a fraction of a second later, and no tick has to carry them all.
/// </summary>
/// <typeparam name="T">A drive.</typeparam>
public sealed class Ears<T>(int eachTick = Ears<T>.EachTick)
{
    public const int EachTick = 25;
    private sealed record Question(OpeningMark Opening, IReadOnlyList<T> Drives)
    {
        public int Asked { get; set; }
    }

    private readonly Queue<Question> _questions = new();

    public bool Idle => _questions.Count == 0;

    public void Ask(OpeningMark opening, IReadOnlyList<T> drives)
    {
        if (drives.Count > 0)
            _questions.Enqueue(new Question(opening, drives));
    }

    /// <summary>The drives whose turn it is in this tick, and the opening each is asked about.</summary>
    public IEnumerable<(OpeningMark Opening, T Drive)> Turn()
    {
        for (int i = 0; i < eachTick && _questions.TryPeek(out Question? question); i++)
        {
            // (Counted before it is asked: one that fails must not be asked for ever.)
            T drive = question.Drives[question.Asked++];
            if (question.Asked >= question.Drives.Count)
                _questions.Dequeue();
            yield return (question.Opening, drive);
        }
    }
}

/// <summary>The three questions to one drive.</summary>
public static class Ear
{
    /// <summary>Whether a drive notices an opening. What costs the least is asked first.</summary>
    /// <param name="works">It is on and works.</param>
    /// <param name="reachKm">How far it opens wormholes itself.</param>
    /// <param name="at">Where it is. Travelling ships fly far out in lanes of their own, and notice nothing there, however far they reach.</param>
    /// <param name="antenna">Whether an antenna works aboard, or on what is docked.</param>
    public static bool Hears(bool works, double reachKm, Vector3D at, Vector3D opening, Func<bool> antenna) =>
        works && (opening - at).LengthSquared() <= reachKm * reachKm * 1e6 && TransitLanes.LaneAt(at) < 0 && antenna();
}
