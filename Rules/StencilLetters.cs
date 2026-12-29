namespace WormholeDrive.Rules;

/// <summary>
/// The word on the warning, in letters cut like a stencil's for a caution sign. Their gaps leave no letter with a hole in it, so each is
/// a few plain pieces (<see cref="SignShape"/>).
/// </summary>
public static class StencilLetters
{
    private const double High = 10, Apart = 1.5; // on the grid the letters are cut on

    private static readonly double[] Bar = [0, 0, 2, 0, 2, 10, 0, 10];

    private static readonly Dictionary<char, (double Wide, double[][] Pieces)> Letters = new()
    {
        ['D'] = (7, [Bar, [2.7, 0, 5, 0, 7, 2, 7, 8, 5, 10, 2.7, 10, 2.7, 8, 4.2, 8, 5, 7.2, 5, 2.8, 4.2, 2, 2.7, 2]]),
        ['A'] = (7, [[0, 10, 0, 2, 2, 0, 5, 0, 7, 2, 7, 10, 5, 10, 5, 2.8, 4.2, 2, 2.8, 2, 2, 2.8, 2, 10], [2.7, 5.2, 4.3, 5.2, 4.3, 7.2, 2.7, 7.2]]),
        ['N'] = (7, [Bar, [5, 0, 7, 0, 7, 10, 5, 10], [2.6, 0, 4.4, 5.2, 4.4, 10, 2.6, 4.8]]),
        ['G'] = (7, [[7, 0, 7, 2, 2.8, 2, 2, 2.8, 2, 7.2, 2.8, 8, 4.3, 8, 4.3, 10, 2, 10, 0, 8, 0, 2, 2, 0], [3.6, 4.6, 7, 4.6, 7, 8, 5, 10, 5, 6.4, 3.6, 6.4]]),
        ['E'] = (6, [Bar, [2.7, 0, 6, 0, 6, 2, 2.7, 2], [2.7, 4, 5.4, 4, 5.4, 6, 2.7, 6], [2.7, 8, 6, 8, 6, 10, 2.7, 10]]),
        ['R'] = (7, [Bar, [2.7, 0, 5, 0, 7, 2, 7, 4.4, 5, 6.4, 2.7, 6.4, 2.7, 4.4, 4.2, 4.4, 5, 3.6, 5, 2.8, 4.2, 2, 2.7, 2], [3.4, 7.1, 5.4, 7.1, 7, 10, 4.9, 10]]),
        ['!'] = (2, [[0, 0, 2, 0, 2, 6.6, 0, 6.6], [0, 8, 2, 8, 2, 10, 0, 10]]),
    };

    /// <summary>A word, with (0, 0) in its middle.</summary>
    /// <param name="high">How high its letters are.</param>
    public static SignShape Write(string word, double high)
    {
        double scale = high / High, x = -0.5 * (word.Sum(c => Letters[c].Wide) + Apart * (word.Length - 1));
        var pieces = new List<(double, double)[]>();
        foreach (char letter in word)
        {
            (double wide, double[][] cut) = Letters[letter];
            foreach (double[] piece in cut)
                pieces.Add(Enumerable.Range(0, piece.Length / 2).Select(i => ((x + piece[2 * i]) * scale, (piece[2 * i + 1] - High / 2) * scale)).ToArray());
            x += wide + Apart;
        }
        return new SignShape(pieces);
    }
}
