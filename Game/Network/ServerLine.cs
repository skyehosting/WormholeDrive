using Keen.VRage.Core.Game.Systems;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Network;

/// <summary>
/// The player's game asking the server for something (<see cref="Request"/>). A dedicated server never asks: there no world is set. Only
/// what the server says it knows is worth asking for (<see cref="ServerRules.Knows"/>); an older one doesn't have these calls at all.
/// </summary>
internal static class ServerLine
{
    /// <summary>The world this player's game shows, from when the server has answered until it closes.</summary>
    public static Session? World { get; set; }

    /// <param name="panel">The drive's panel, as this player's game has it: the server finds the drive by it.</param>
    public static void Ask(WormholeDriveDetailModel panel, Request request) => Send(request, world => WormholeStories.Ask(world, panel, request.ToJson()).SkipWait());

    /// <summary>What isn't about a drive.</summary>
    public static void Say(Request request) => Send(request, world => WormholeStories.Say(world, request.ToJson()).SkipWait());

    private static void Send(Request request, Action<Session> send)
    {
        if (World is not { IsUnloading: false } world)
            return;
        try
        {
            send(world);
        }
        catch (Exception ex)
        {
            Log.Write($"The server couldn't be asked for \"{request.Do}\": {ex.Message}");
        }
    }
}
