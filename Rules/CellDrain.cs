namespace WormholeDrive.Rules;

/// <summary>
/// Power taken out of a battery at once has to come out of its cells too. The game does that by itself, but for one cell only: it
/// takes all of it from the last one, and what that one hasn't got is forgotten. The other cells would stay full, and give the
/// power back as soon as somebody moved one.
/// </summary>
public static class CellDrain
{
    /// <summary>What every cell is left with once the game has taken its part from the last one.</summary>
    /// <param name="cells">What each holds, in the order the game goes through them.</param>
    /// <returns>The last one as it was: that is the game's to empty.</returns>
    public static double[] Before(IReadOnlyList<double> cells, double take)
    {
        double[] left = cells.ToArray();
        if (left.Length == 0)
            return left;
        double more = take - left[^1];
        for (int i = left.Length - 2; i >= 0 && more > 0; i--)
        {
            double from = Math.Min(more, left[i]);
            left[i] -= from;
            more -= from;
        }
        return left;
    }
}
