using System.Globalization;

namespace WormholeDrive.Rules;

/// <summary>
/// The name a drive is saved under (<c>GateId</c>), with the settings behind it that 0.8.32 has no field for. A world with a field that the game
/// doesn't find in the plugin doesn't load at all, so there can't be new ones; but any name does: "3f2a...;failsafe=off;size=3.5" is only a
/// name to 0.8.32, which keeps it as it is. Outside of what is saved, a drive goes by its <paramref name="Id"/> alone.
/// </summary>
/// <param name="WormholeScale">0: as the server's rules have it.</param>
public readonly record struct SavedName(string Id, bool Failsafe = true, float WormholeScale = 0)
{
    private const char Next = ';';
    private const string NoFailsafe = "failsafe=off", Size = "size=";
    /// <summary>No more pieces than this are looked at, whatever somebody has written there.</summary>
    private const int Most = 16;

    /// <summary>With nothing set it is the name alone, as every version before wrote it.</summary>
    public string Write() => Id + (Failsafe ? "" : Next + NoFailsafe) + (Sane(WormholeScale) ? Next + Size + WormholeScale.ToString("R", CultureInfo.InvariantCulture) : "");

    /// <summary>Whatever stands there: a piece that this version doesn't know, or that makes no sense, is as if it weren't there.</summary>
    public static SavedName Read(string? saved)
    {
        string[] pieces = (saved ?? "").Split(Next, Most);
        var read = new SavedName(pieces[0]);
        foreach (string piece in pieces.Skip(1))
            if (piece == NoFailsafe)
                read = read with { Failsafe = false };
            else if (piece.StartsWith(Size, StringComparison.Ordinal) && float.TryParse(piece.AsSpan(Size.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float size) && Sane(size))
                read = read with { WormholeScale = size };
        return read;
    }

    private static bool Sane(float size) => float.IsFinite(size) && size > 0;
}
