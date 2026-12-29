namespace WormholeDrive.Rules;

/// <summary>How something near an opening that a ship is passing through is to be seen.</summary>
public enum PassRole
{
    /// <summary>Part of a station: it never goes through anything, and stands behind the opening as rock does (<see cref="RockFace"/>).</summary>
    Station,
    /// <summary>It goes through: what of it is behind the opening is in the tunnel, and seen through the opening only.</summary>
    Through,
    /// <summary>It only stands by: whoever looks into the opening sees nothing of it in there.</summary>
    Stands,
}

/// <summary>
/// Who of those about an opening goes through it while a ship passes, and who only stands there. The ship going through, all that is
/// joined to it and everyone aboard go through; so does anyone else who flies through the opening the way the ship goes. Whatever is
/// fixed never does, and whatever else is there merely stands by: the player's own ship too, while only somebody else goes through.
/// </summary>
public static class Passer
{
    /// <summary>Slower than this through the opening, in m/s, is standing still: the server lets nothing in that comes slower than 0.2.</summary>
    public const double Moving = 0.5;

    /// <param name="station">Fixed, or joined to something fixed.</param>
    /// <param name="own">The player's own ship, what is joined to it, or the player.</param>
    /// <param name="aboard">This is an opening the player's own trip goes through.</param>
    /// <param name="carried">It sits, or is held, in something that goes through.</param>
    /// <param name="behindAtFirst">It was wholly behind the opening already when it was first seen there.</param>
    /// <param name="through">How fast it moves through the opening the way the ship goes, in m/s; null where that isn't known.</param>
    /// <param name="movedThrough">It has been seen flying through already, while this passing lasts.</param>
    public static PassRole Of(bool station, bool own, bool aboard, bool carried, bool behindAtFirst, double? through, bool movedThrough)
    {
        if (station)
            return PassRole.Station;
        if (own && aboard || carried)
            return PassRole.Through;
        if (behindAtFirst)
            return PassRole.Stands;
        // (Where nobody can tell how it moves it is taken to go through, as it always was: better a ship seen in there than one gone.)
        return through is not { } speed || speed >= Moving || movedThrough ? PassRole.Through : PassRole.Stands;
    }
}
