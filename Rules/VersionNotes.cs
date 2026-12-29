namespace WormholeDrive.Rules;

/// <summary>
/// What a player reads when their game and the server don't have the same blocks. A game can't show a block it doesn't know (its own code fails at
/// it), and a server can't build one. Nobody is kept out for it. A version that can't be read is left alone.
/// </summary>
public static class VersionNotes
{
    /// <summary>The last version that brought new blocks: the six ship drives with models of their own.</summary>
    public static readonly Version Blocks = new(0, 10, 0);

    /// <param name="version">As it is told ("0.9.9"); null from one that doesn't tell yet, which is an old one.</param>
    public static bool Lacks(string? version) => version == null || ReleaseVersion.Parse(version) is { } v && v < Blocks;

    /// <summary>For a player who <see cref="Lacks"/> them.</summary>
    /// <param name="theirs">Null: from before 0.9.0, when a game didn't tell.</param>
    /// <remarks>It says where, for the loader's catalog and the latest release may both have the player's own version: a test version is in neither.</remarks>
    public static Notice ToPlayer(string? theirs, string? servers) =>
        new("Update WormholeDrive", $"This server has blocks your version doesn't know. You have {(theirs == null ? "one from before 0.9.0" : PlaceBook.Clean(theirs))}, the server has {servers ?? "a newer one"}. Get that one on GitHub, under Releases.", Tone.Info);

    /// <summary>For a player on a server that <see cref="Lacks"/> them.</summary>
    public static Notice OfServer(string? servers) =>
        new("This server has an older WormholeDrive", $"The six new ship generators don't work here until the server is updated to {Blocks} or later{(servers == null ? "" : $" (it has {PlaceBook.Clean(servers)})")}.", Tone.Info);
}
