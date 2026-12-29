namespace WormholeDrive.Rules;

/// <summary>How a tunnel is shut: by the drive's own switch, by a hotbar (in neither does the game say who pressed), or in the panel.</summary>
public enum Press { Switch, Hotbar, Button }

/// <summary>
/// Who may shut a tunnel on the people in it. A drive that isn't shared with everyone is only within reach of its own people, so
/// whoever pressed is one of them. At one that is, strangers can press as well: there only its owner and their faction may drop others
/// out, and only the panel can tell who they are. Anybody else closes it: nobody else gets in, and those inside arrive.
/// </summary>
public static class ShutdownRight
{
    /// <summary>What TunnelShutdown can be.</summary>
    public const string BySwitch = "switch", ByButton = "button", Off = "off";

    public static string Setting(string? asked) => asked?.Trim().ToLowerInvariant() switch
    {
        ByButton => ByButton,
        Off or "false" or "none" or "no" => Off,
        _ => BySwitch,
    };

    /// <summary>Whether the server's rules let this shut a tunnel at all.</summary>
    public static bool Allowed(string setting, Press press) => setting == BySwitch || setting == ByButton && press != Press.Switch;

    /// <summary>Whether everybody inside drops out; else they arrive.</summary>
    /// <param name="openToAll">The drive is shared with everyone, strangers too.</param>
    /// <param name="own">The one who pressed is known, and is its owner or in their faction.</param>
    /// <param name="oneOwner">False for a gate whose two drives belong to different factions: neither can strand the other's guests.</param>
    public static bool DropsOut(Press press, bool openToAll, bool own, bool oneOwner = true) => oneOwner && (!openToAll || press == Press.Button && own);

    /// <summary>Whether it shuts the tunnel at all: a gate stands for as long as its other drive carries it, unless it is shut down outright.</summary>
    public static bool Shuts(Press press, bool gate, bool otherWorks) => press != Press.Switch || !gate || !otherWorks;
}
