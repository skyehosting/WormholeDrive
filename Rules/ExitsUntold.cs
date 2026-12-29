using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Exits that some have noticed as they opened, and are told of a while after the first ship has come out, so that whoever flees has a
/// head start. An exit that nobody comes out of is never told. Saved with the world: after a restart the wait goes on.
/// </summary>
public sealed class ExitsUntold(SignatureShelf shelf)
{
    /// <summary>One whose wormhole is not seen again after the world was loaded goes after so many seconds.</summary>
    private const double Unclaimed = 4 * 3600;
    private readonly HashSet<long> _claimed = new();

    /// <summary>An exit opens. One that was open already before the world was loaded goes on where it was.</summary>
    public UntoldExit Open(OpeningMark opening, string drive)
    {
        _claimed.Add(opening.Number);
        if (shelf.Untold.FirstOrDefault(u => u.Opening!.Number == opening.Number) is { } same)
            return same;
        var exit = new UntoldExit { Opening = opening, Drive = drive };
        shelf.Untold.Add(exit);
        return exit;
    }

    /// <summary>Somebody noticed it as it opened.</summary>
    public void Hear(long opening, string player)
    {
        if (Of(opening) is { } exit && !exit.Heard.Contains(player))
            exit.Heard.Add(player);
    }

    /// <summary>A ship has come out: the wait begins with the first.</summary>
    /// <param name="at">Where the exit stands.</param>
    public void CameOut(long opening, Vector3D at, double delay)
    {
        if (Of(opening) is { TellIn: null } exit)
            (exit.TellIn, exit.Opening) = (delay, exit.Opening! with { At = at });
    }

    /// <summary>Its wormhole is gone. If nobody came out of it, nobody is ever told.</summary>
    public void Gone(long opening)
    {
        _claimed.Remove(opening);
        shelf.Untold.RemoveAll(u => u.Opening!.Number == opening && u.TellIn == null);
    }

    /// <summary>So many seconds have gone by.</summary>
    /// <returns>The exits that are told now.</returns>
    public List<UntoldExit> Pass(double seconds)
    {
        List<UntoldExit>? due = null;
        foreach (UntoldExit exit in shelf.Untold)
        {
            exit.Age += seconds;
            if (exit.TellIn is { } left && (exit.TellIn = left - seconds) <= 0)
                (due ??= []).Add(exit);
        }
        if (due != null)
            shelf.Untold.RemoveAll(due.Contains);
        shelf.Untold.RemoveAll(u => u.TellIn == null && u.Age > Unclaimed && !_claimed.Contains(u.Opening!.Number));
        return due ?? [];
    }

    private UntoldExit? Of(long opening) => shelf.Untold.FirstOrDefault(u => u.Opening!.Number == opening);
}
