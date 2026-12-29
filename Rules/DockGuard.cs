namespace WormholeDrive.Rules;

/// <summary>
/// Watches whether what is docked to a ship in a tunnel still sits where it sat as they went in. It only looks and never moves
/// anything: ships docked to each other are one body to the game, and setting one of them right could shift them all, or tear it from
/// its own hinges and from the people in it. It measures against the places noted at the entrance, so small errors never add up.
/// </summary>
public sealed class DockGuard
{
    /// <summary>Off by less than this is only how exactly the game reckons.</summary>
    public const double Metres = 0.05, Degrees = 0.5;
    /// <summary>Further off than this it isn't drift: it undocked and flew away.</summary>
    public const double Lost = 25;
    /// <summary>So many looks in a row (one in each step of the world) before it counts.</summary>
    public const int Patience = 6;

    private int _off;

    /// <summary>Something drifted: said once for each trip.</summary>
    public bool Told { get; private set; }
    /// <summary>The furthest anything docked was off on this trip, in metres.</summary>
    public double Furthest { get; private set; }

    /// <summary>One look.</summary>
    /// <param name="metres">How far the one that is furthest off is from its place.</param>
    /// <returns>Whether it is to be told now that something has drifted.</returns>
    public bool Look(double metres, double degrees)
    {
        if (!double.IsFinite(metres) || !double.IsFinite(degrees) || metres > Lost)
            return false;
        Furthest = Math.Max(Furthest, metres);
        _off = metres > Metres || degrees > Degrees ? _off + 1 : 0;
        if (Told || _off < Patience)
            return false;
        return Told = true;
    }
}
