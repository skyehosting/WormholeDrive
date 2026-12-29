using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Network;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Tells the players' games what happens. In single player the one player's game hears it the same way.</summary>
internal sealed class ServerNews(Session session)
{
    private IdentitiesSessionComponent Identities => session.Get<IdentitiesSessionComponent>();

    public void ToAll(News news)
    {
        string json = news.ToJson();
        foreach (ClientId client in Identities.GetClientIds())
            Send(client, json);
    }

    public void To(ClientId client, News news) => Send(client, news.ToJson());

    /// <summary>To the players whose characters are among <paramref name="people"/>.</summary>
    public void ToPeople(IEnumerable<Entity> people, News news) => ToPlayers(Players(people), news);

    /// <summary>The players whose characters these are.</summary>
    public IReadOnlyList<ClientId> Players(IEnumerable<Entity> people) => people.Select(p => Identities.TryGetClientFromEntity(p)).OfType<ClientId>().Distinct().ToList();

    /// <summary>To these players, whatever has become of their characters.</summary>
    public void ToPlayers(IEnumerable<ClientId> players, News news)
    {
        string json = news.ToJson();
        foreach (ClientId client in players)
            Send(client, json);
    }

    /// <summary>Where all characters are now.</summary>
    public IReadOnlyList<Vector3D> Whereabouts() => session.GetEntitiesOfType<CharacterComponent>().Where(p => !p.Gone()).Select(p => p.Data.GetWorldTransform().Position).ToList();

    /// <summary>To the players whose characters are within so many metres of a spot.</summary>
    public void ToNear(Vector3D spot, double metres, News news) => ToPeople(session.GetEntitiesOfType<CharacterComponent>()
        .Where(p => !p.Gone() && (p.Data.GetWorldTransform().Position - spot).LengthSquared() < metres * metres).ToList(), news);

    /// <summary>Whether a player's character is among these.</summary>
    public bool Aboard(ClientId client, IEnumerable<Entity> people) => people.Any(p => Identities.TryGetClientFromEntity(p) is { } who && who.Equals(client));

    private void Send(ClientId client, string json)
    {
        try
        {
            WormholeStories.Tell(session, client, json).SkipWait();
        }
        catch (Exception ex)
        {
            Log.Write($"News to player {client.Id} not sent: {ex.Message}");
        }
    }
}
