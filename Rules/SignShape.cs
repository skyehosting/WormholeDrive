namespace WormholeDrive.Rules;

/// <summary>
/// A flat shape made of pieces that neither overlap nor have holes, all told the same way round (clockwise on the screen): whatever draws the
/// screen can fill it as it is, by any rule.
/// </summary>
public sealed class SignShape(IEnumerable<(double X, double Y)[]> pieces)
{
    public IReadOnlyList<(double X, double Y)[]> Pieces { get; } = pieces.Select(p => Area(p) < 0 ? Enumerable.Reverse(p).ToArray() : p).ToArray();

    /// <summary>Of a piece: above 0 for one told clockwise.</summary>
    public static double Area((double X, double Y)[] piece)
    {
        double twice = 0;
        for (int i = 0; i < piece.Length; i++)
        {
            (double X, double Y) a = piece[i], b = piece[(i + 1) % piece.Length];
            twice += a.X * b.Y - b.X * a.Y;
        }
        return twice / 2;
    }

    /// <summary>What of it lies between two heights.</summary>
    public SignShape Between(double top, double bottom) =>
        new(Pieces.Select(p => Cut(Cut(p, top, below: true), bottom, below: false)).Where(p => p.Length > 2 && Math.Abs(Area(p)) > 1e-9));

    /// <summary>The part of a piece on one side of a level line.</summary>
    private static (double X, double Y)[] Cut((double X, double Y)[] piece, double at, bool below)
    {
        var kept = new List<(double, double)>();
        for (int i = 0; i < piece.Length; i++)
        {
            (double X, double Y) a = piece[i], b = piece[(i + 1) % piece.Length];
            bool aIn = below ? a.Y >= at : a.Y <= at, bIn = below ? b.Y >= at : b.Y <= at;
            if (aIn)
                kept.Add(a);
            if (aIn != bIn)
                kept.Add((a.X + (b.X - a.X) * (at - a.Y) / (b.Y - a.Y), at));
        }
        return kept.ToArray();
    }
}
