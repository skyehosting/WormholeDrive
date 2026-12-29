namespace WormholeDrive.Rules;

/// <summary>
/// Why nothing of ours can be hooked into a game, so that it has no wormholes, and what its player does about it. All plugins of a game share
/// one Harmony, that of whichever is loaded first, and .NET doesn't give us one that is older than what we were compiled against. A newer one may
/// lack something we use.
/// </summary>
/// <param name="Needs">The oldest one we can use.</param>
/// <param name="Has">The one that is loaded; null if there is none.</param>
/// <param name="From">The file that one is; null if that can't be told.</param>
/// <param name="By">The plugin it came with; null if that can't be told.</param>
/// <param name="Ours">Where the one that ships with us lies, or should.</param>
/// <param name="OursThere">Whether it does.</param>
/// <param name="Error">What .NET said.</param>
public sealed record HarmonyClash(Version Needs, Version? Has, string? From, string? By, string Ours, bool OursThere, string Error)
{
    /// <summary>
    /// What is left of us in such a game. (Without our blocks a world would lose them for good at its next save, so those stay. Our own texts in a save
    /// stay too where the world is saved over itself; a save that begins empty has nobody to write them.)
    /// </summary>
    public const string Kept = "The Wormhole Generators in your worlds are kept, with their settings, and do nothing until then. Ships in a tunnel stay in there. "
        + "Don't save under a new name, and don't go on from an autosave made now: it wouldn't hold where those ships are going, nor everybody's lists of places.";

    /// <summary>In a generator's panel. (On a server others read it too: whose files lie where is only for the log.)</summary>
    public const string InPanel = "There are no wormholes in this game. The log of WormholeDrive says why, and what to do.";

    private const string Off = "There are no wormholes in this game: ", Again = " Then start the game again.";

    public string Says() => Off + (Has, OursThere) switch
    {
        ({ } has, _) when has < Needs || Theirs => $"{By ?? "another plugin"} was loaded before WormholeDrive and brought Harmony {Short(has)}{(From == null ? "" : $" ({From})")}. "
            + $"All plugins share the first one that is loaded, and WormholeDrive {(has < Needs ? $"needs {Short(Needs)} or newer" : $"can't use that one ({Error})")}. "
            + $"Put WormholeDrive above {(By == null ? "the others" : "it")} in the plugin list, or update {(By == null ? "them" : "it")}." + Again,
        (null, false) => $"{Ours} is missing. Unpack the whole WormholeDrive folder anew." + Again,
        _ => $"Harmony, which WormholeDrive needs, can't be used ({Error}). Unpack the whole WormholeDrive folder anew." + Again,
    };

    /// <summary>Whether it came with another plugin, as far as that can be told.</summary>
    private bool Theirs => From != null && !From.Equals(Ours, StringComparison.OrdinalIgnoreCase);

    /// <summary>"2.4.2": the way a version of Harmony is known.</summary>
    private static string Short(Version version) => version.ToString(Math.Clamp(version.Build < 0 ? 2 : 3, 2, 3));
}
