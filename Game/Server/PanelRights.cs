using System.Runtime.CompilerServices;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Whether the player who has a drive's panel open may still use the drive. The game asks that as a panel is opened and never again, so
/// a panel somebody leaves open would go on working after the drive's owner has taken the share back. Whoever had no right to the drive
/// and got its panel all the same, as in a world of one's own, is left alone: that is for the game to say.
/// </summary>
internal sealed class PanelRights
{
    // (Beside the panels and not in them: the game makes copies of all a panel holds, and can't of this.)
    private static readonly ConditionalWeakTable<WormholeDriveDetailModelServer, PanelRights> Panels = new();

    private readonly WormholeDriveComponent _drive;
    private readonly ClientId _client;
    private readonly bool _had;
    private bool _told;

    private PanelRights(WormholeDriveComponent drive, ClientId client) =>
        (_drive, _client, _had) = (drive, client, WormholeServer.For(drive.World)?.MayUse(client, drive) == true);

    /// <summary>The game has given a panel to a player who opened it.</summary>
    public static void Opened(WormholeDriveDetailModelServer panel, ClientId client) => Panels.AddOrUpdate(panel, new PanelRights(panel.TheDrive(), client));

    /// <summary>Whoever has it open could use the drive as they opened it, and can't any more. Says so to them, once.</summary>
    public static bool Lost(WormholeDriveDetailModelServer panel) => Panels.TryGetValue(panel, out PanelRights? rights) && rights.Lost();

    private bool Lost()
    {
        if (!_had || WormholeServer.For(_drive.World) is not { } server || server.MayUse(_client, _drive) != false)
            return _told = false;
        if (!_told)
            server.Tell(_client, new News { Notice = new Notice("Wormhole generator", ShareTexts.NotAnyMore(_drive.Name), Tone.Refused) });
        return _told = true;
    }
}
