namespace WormholeDrive.Rules;

/// <summary>
/// The codes strangers read instead of a ship's name: two consonants and two digits, "KV-12". Drawn, not counted, so that they tell
/// nothing; no two that are in use are the same.
/// </summary>
public static class SignatureCodes
{
    private const string Letters = "BCDFGHJKLMNPRSTVWXZ";
    private const int Tries = 200;
    /// <summary>Pairs nobody wants to read on a ship.</summary>
    private static readonly HashSet<string> Never = ["SS", "HH", "KZ", "NS", "SD"];

    /// <param name="taken">The codes in use.</param>
    public static string New(Random chance, IReadOnlySet<string> taken)
    {
        for (int digits = 2; ; digits++)
            for (int i = 0; i < Tries; i++)
            {
                string pair = $"{Letters[chance.Next(Letters.Length)]}{Letters[chance.Next(Letters.Length)]}";
                string code = $"{pair}-{chance.Next((int)Math.Pow(10, digits)).ToString(new string('0', digits))}";
                if (!Never.Contains(pair) && !taken.Contains(code))
                    return code;
            }
    }
}
