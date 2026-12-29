namespace WormholeDrive.Game;

/// <summary>The server's rules a player's game needs to know. Where this game runs the world, its own config decides.</summary>
internal static class ServerRules
{
    private static bool? _told;

    /// <summary>Whether the server lets those who go through an opening pass through rock (<see cref="Rules.RulesNews.Untouched"/>).</summary>
    public static bool Untouched { get; set; }

    /// <summary>
    /// Set from the server's greeting in a joined game; read by the map's fast travel hook. Until a WormholeDrive has said so (a server
    /// without it, or one that hasn't answered yet), the game's fast travel is left alone.
    /// </summary>
    public static bool ReplaceFastTravel
    {
        get => _told ?? (Server.ConfigFile.Here && Server.ConfigFile.Live.ReplaceFastTravel);
        set => _told = value;
    }

    /// <summary>The links between stations that the server's own gates serve; null while it stands none. There the game's fast travel is replaced, elsewhere it stays.</summary>
    public static IReadOnlyCollection<Rules.GateLink>? Gated { get; set; }

    /// <summary>Whether the game's fast travel from one station to another is turned off.</summary>
    public static bool NoFastTravel(string? from, string? to) => Rules.FastTravelRule.Refused(ReplaceFastTravel, Gated, from, to);

    private static float? _web;

    /// <summary>
    /// How much of the web the tunnel is a strand of, as the server sets it (0 to 5, 0: none); where this game runs the world, as its
    /// own config does. Null where nothing says so (a server older than 0.8.27): then the player's own counts.
    /// </summary>
    public static float? Web
    {
        get => _web ?? (Server.ConfigFile.Here ? Rules.TunnelRoute.Web(Server.ConfigFile.Live.TunnelWeb, (float)Server.ConfigFile.Live.TunnelWebDensity) : null);
        set => _web = value;
    }

    private static string? _style;

    /// <summary>How the tunnel looks as the server sets it (TunnelRoute.Classic or Citizen); where this game runs the world, as its own config does.
    /// What is shown of it is up to TunnelRoute.Shown.</summary>
    public static string Style
    {
        get => _style ?? (Server.ConfigFile.Here ? Rules.TunnelRoute.Style(Server.ConfigFile.Live.TunnelStyle) : Rules.TunnelRoute.Classic);
        set => _style = Rules.TunnelRoute.Style(value);
    }

    /// <summary>
    /// Whether the ship of the player's trip sways and leans of itself, as the ride's news has it (<see cref="Rules.RideNews.Still"/>): where the server's
    /// ShipsSway is on, and for a wreck. The Citizen tunnel's way then goes round its bridges, as that ship does; else straight on past them.
    /// </summary>
    public static bool ShipSways { get; set; }

    private static bool? _backs;

    /// <summary>Whether an opening can be gone into from behind here, so that a pilot is to be warned of it (<see cref="Client.BackWarning"/>).</summary>
    public static bool Backs
    {
        get => _backs ?? (!Server.ConfigFile.Here || Server.ConfigFile.Live.DarkPassage);
        set => _backs = value;
    }

    /// <summary>What the server says it can be asked for (<see cref="Rules.ServerWords"/>); nothing until it has, or if it is older than 0.9.0.</summary>
    public static IReadOnlyCollection<string> Knows { get; set; } = [];

    /// <summary>Whether the server's drives have a storage for ice (<see cref="Rules.VersionNotes.StoresIce"/>). Not until it has said which version it is.</summary>
    public static bool StoresIce { get; set; }

    /// <summary>As a world closes: what its server said doesn't hold for the next one.</summary>
    public static void Forget()
    {
        ShipSways = false;
        _told = null;
        Gated = null;
        _web = null;
        _style = null;
        _backs = null;
        Untouched = false;
        Knows = [];
        StoresIce = false;
        Server.ConfigFile.Gone();
    }
}
