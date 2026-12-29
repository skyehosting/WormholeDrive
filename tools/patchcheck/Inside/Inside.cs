using System.Security.Cryptography;
using System.Text;

/// <summary>What a method of the game does, instruction by instruction, with the lambdas and local functions in it and what an async or iterator method is split into.</summary>
internal sealed class Inside(IReadOnlyList<Step> steps)
{
    public IReadOnlyList<Step> Steps => steps;

    /// <summary>The same for the same code in any build, another for any other: all that is kept of a version of the game.</summary>
    public string Fingerprint()
    {
        var numbers = new Numbering();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', steps.Select(s => numbers.Fill(s.Text))))))[..16];
    }
}
