namespace WormholeDrive.Rules;

/// <summary>
/// What a player reads when their game and the server don't have the same blocks. A game can't show a block it doesn't know (its own code fails at
/// it), and a server can't build one. One that only has a part more here can go both ways (Game/OtherVersions.cs), but a game without that part
/// can't show what is in it. Nobody is kept out for any of it. A version that can't be read is left alone.
/// </summary>
public static class VersionNotes
{
    /// <summary>The last version that brought new blocks: the two station generators.</summary>
    public static readonly Version Blocks = new(0, 11, 0);

    /// <summary>Since then every generator of the build menu has a storage for ice.</summary>
    public static readonly Version Storage = new(0, 14, 0);

    /// <param name="version">As it is told ("0.9.9"); null from one that doesn't tell yet, which is an old one.</param>
    public static bool Lacks(string? version) => Before(Blocks, version);

    /// <summary>Whether its generators have a storage for ice.</summary>
    public static bool StoresIce(string? version) => !Before(Storage, version);

    private static bool Before(Version since, string? version) => version == null || ReleaseVersion.Parse(version) is { } v && v < since;

    /// <summary>For a player whose game doesn't have all that this server's blocks have (not <see cref="StoresIce"/>).</summary>
    /// <param name="theirs">Null: from before 0.9.0, when a game didn't tell.</param>
    /// <remarks>It says where, for the loader's catalog and the latest release may both have the player's own version: a test version is in neither.</remarks>
    public static Notice ToPlayer(string? theirs, string? servers) =>
        new("Update WormholeDrive", $"{(Lacks(theirs) ? "This server has wormhole generators that your version can't build or paste." : "The wormhole generators here have a storage for ice that your version doesn't know. The inventory of a ship or station with one may not open for you.")} You have {(theirs == null ? "one from before 0.9.0" : PlaceBook.Clean(theirs))}, the server has {servers ?? "a newer one"}. Get that one on GitHub, under Releases.", Tone.Info);

    /// <summary>For a player on a server that <see cref="Lacks"/> them.</summary>
    public static Notice OfServer(string? servers) =>
        new("This server has an older WormholeDrive", $"Not all wormhole generators of the build menu can be built or pasted here until the server is updated to {Blocks} or later{(servers == null ? "" : $" (it has {PlaceBook.Clean(servers)})")}.", Tone.Info);
}
