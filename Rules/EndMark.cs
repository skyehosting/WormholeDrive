namespace WormholeDrive.Rules;

/// <summary>What ends a wormhole. Closed: by hand, its time, a lost drive: whoever is inside arrives. Shut: switched off or shut down:
/// everybody drops out. Collapsed: by a warhead: everybody drops out, and it builds itself again.</summary>
public enum EndCause { Closed, Shut, Collapsed }

/// <summary>What is still to be done as it ends.</summary>
[Flags]
public enum EndStep { Nothing = 0, Close = 1, DropOut = 2, BuildAgain = 4 }

/// <summary>
/// The mark a wormhole gets as it ends. Several things may end it in one moment (a switch, a warhead, a critical core, somebody's
/// Close): the first decides, and nobody drops out twice. Only one that was merely closed can still be shut on those inside.
/// </summary>
public sealed class EndMark
{
    /// <summary>Nobody else gets in, and it is no longer what its drive holds.</summary>
    public bool Closing { get; private set; }
    /// <summary>Everybody in it has been dropped out, and whoever was only half in is not taken any more.</summary>
    public bool Dropped { get; private set; }

    /// <summary>Whether there is still something of it to shut: it stands, or somebody is in its tunnel or half in its opening.</summary>
    /// <param name="closed">Its openings have fallen shut.</param>
    public bool LeftToShut(bool closed, int inside, bool halfIn) => !Dropped && (inside > 0 || halfIn || !Closing && !closed);

    public EndStep Take(EndCause cause)
    {
        if (Dropped)
            return EndStep.Nothing;
        EndStep left = Closing ? EndStep.Nothing : EndStep.Close;
        if (cause != EndCause.Closed)
            left |= EndStep.DropOut;
        if (cause == EndCause.Collapsed && !Closing)
            left |= EndStep.BuildAgain; // (one that was on its way out already stays gone)
        (Closing, Dropped) = (true, cause != EndCause.Closed);
        return left;
    }
}
