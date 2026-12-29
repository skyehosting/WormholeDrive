namespace WormholeDrive.Rules;

/// <summary>
/// One trip's place among a wormhole's riders. It is in one wormhole or in none, never in two, whatever is told twice; handed to another
/// one it is counted out of the old and into the new in the same moment, so that neither shuts too early nor stands for ever.
/// </summary>
public sealed class Seat
{
    private Riders? _in;

    /// <summary>It has gone in.</summary>
    public void Take(Riders riders)
    {
        Leave();
        riders.Add(this);
        _in = riders;
    }

    /// <summary>It goes on to another wormhole's exit. False, with nothing changed, if it is on its way out already, or was never in one.</summary>
    /// <param name="leaving">It is out, or comes out where it steered or was dropped: that goes on as it began. Whoever only waits for their turn at the exit isn't.</param>
    public bool HandTo(Riders riders, bool leaving)
    {
        if (leaving || _in == null)
            return false;
        Take(riders);
        return true;
    }

    /// <summary>It is wholly out, or gone. Said twice, it counts once.</summary>
    public void Leave()
    {
        _in?.Remove(this);
        _in = null;
    }
}
