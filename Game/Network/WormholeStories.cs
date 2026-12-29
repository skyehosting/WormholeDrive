using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Multiplayer;
using Keen.VRage.Multiplayer.NetworkStories;
using Keen.VRage.Multiplayer.Replications.FailureStrategies;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Network;

/// <summary>
/// The plugin's messages, carried by the game's own networking (and so by SE2 Online's). News is one JSON string of
/// <see cref="Rules.News"/>, which keeps the network contract to strings and numbers: nothing that has to exist first on
/// the other side. New ones go at the end: their order stays as it is.
/// </summary>
public static class WormholeStories
{
    /// <summary>Server to one player.</summary>
    public static async NetworkStory Tell(Session session, ClientId client, string news)
    {
        await MoveTo.Client(client);
        ClientInbox.Post(session, news);
    }

    /// <summary>A player's game, when its world starts: asks for every mouth already open.</summary>
    public static async NetworkStory Hello(Session session, int newsVersion)
    {
        ReplicationEventContext context = await MoveTo.Server(null);
        Server.WormholeServer.For(session)?.Greet(context.ClientId, newsVersion);
    }

    /// <summary>A player's game whose view is in a lane, but which wasn't there when the trip began: asks what trip it is.</summary>
    public static async NetworkStory AskRide(Session session, int lane)
    {
        ReplicationEventContext context = await MoveTo.Server(null);
        Server.WormholeServer.For(session)?.TellRide(context.ClientId, lane);
    }

    /// <summary>
    /// A player asks something of a drive in its panel (<see cref="Rules.Request"/>). The panel itself says which drive: that is how the
    /// game's own panels do it, and it names nothing the player's game doesn't have anyway. Since 0.9.0; only for a server that has said
    /// what it knows (<see cref="Rules.RulesNews.Knows"/>).
    /// </summary>
    public static async NetworkStory Ask(Session session, SkipOnReplicationFail<WormholeDriveDetailModel> panel, string request)
    {
        ReplicationEventContext context = await MoveTo.Server(null);
        if (panel.Value is WormholeDriveDetailModelServer about)
            Server.WormholeServer.For(session)?.Asked(context.ClientId, about.TheDrive(), request);
    }

    /// <summary>The same for what isn't about a drive: saying hello, with this game's version. Since 0.9.0.</summary>
    public static async NetworkStory Say(Session session, string request)
    {
        ReplicationEventContext context = await MoveTo.Server(null);
        Server.WormholeServer.For(session)?.Said(context.ClientId, request);
    }
}
