using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>What a drive's control panel shows. Worked out by the server twice a second.</summary>
internal sealed record PanelView(string Status, bool IsStation, float MaxJumpKm, float MaxGateMetres, bool CanOpen, bool CanClose, WormholeConfig Rules, string[] Destinations)
{
    /// <summary>What the lines in <see cref="Needs"/> are about.</summary>
    public string NeedsFor { get; init; } = "";
    /// <summary>What it needs and what there is, for the details beside the panel.</summary>
    public IReadOnlyList<Need> Needs { get; init; } = [];

    public static readonly PanelView Waiting = new("Waiting for the world to start...", false, 2000, 200, false, false, new WormholeConfig(), []);

    public static PanelView Of(WormholeDriveComponent drive) =>
        OurHarmony.Missing ? Waiting with { Status = HarmonyClash.InPanel } : WormholeServer.For(drive.World)?.Panel(drive) ?? Waiting;
}
