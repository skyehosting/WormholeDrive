using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Who asks: a player from a drive's panel. Null in its place: a hotbar or a switch, where the game doesn't say who pressed.</summary>
internal sealed record Asker(ClientId Client, IdentityId Identity, string Name)
{
    /// <summary>The game's lasting id of this player, as it is kept in files.</summary>
    public string Key => ((long)Identity).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// What the players' games ask of the server about a drive. Each request is checked here, once for all of them: this player may use the
/// drive, is really there, and doesn't ask too often. Whoever does something for them (shutting a tunnel, a drive's list) says so with
/// <see cref="On"/> and only sees requests that have passed.
/// </summary>
internal sealed class Requests(Session session, WhoIsWhere people, DriveAccess access, ServerNews news)
{
    private const double Near = 50; // metres from the drive; or anywhere aboard
    private readonly Dictionary<string, Action<Asker?, WormholeDriveComponent, Request>> _does = new();
    private readonly RequestLimit _limit = new();
    private readonly OlderGames _older = new();
    private readonly HashSet<string> _logged = new();
    private double _lookedAt;

    private IdentitiesSessionComponent Identities => session.Get<IdentitiesSessionComponent>();

    /// <summary>Says who sees to one kind of request. The asker is null where nobody knows who pressed (a hotbar).</summary>
    public void On(string what, Action<Asker?, WormholeDriveComponent, Request> does) => _does[what] = does;

    /// <summary>From a panel, over the network.</summary>
    public void Asked(ClientId client, WormholeDriveComponent drive, string text, double now)
    {
        if (!_limit.Allows(client.Id, now))
        {
            Refuse(client, "asks more often than ten times a second");
            return;
        }
        if (Request.Read(text) is not { } request || !_does.TryGetValue(request.Do, out var does))
        {
            Refuse(client, "asked for something this server doesn't know");
            return;
        }
        if (WhoIs(client) is not { } asker)
            return;
        if (!access.MayUse(drive, asker.Identity))
        {
            Refuse(client, $"asked for \"{request.Do}\" at {drive.Name}, which isn't theirs to use");
            return;
        }
        if (!people.IsAt(client, drive, Near, now))
        {
            Refuse(client, $"asked for \"{request.Do}\" at {drive.Name} without being there");
            return;
        }
        does(asker, drive, request);
    }

    /// <summary>Whether a player may use a drive now; null: nobody knows this player (yet).</summary>
    public bool? MayUse(ClientId client, WormholeDriveComponent drive) => WhoIs(client) is { } asker ? access.MayUse(drive, asker.Identity) : null;

    /// <summary>From a hotbar: the game runs it on the server, and has asked already whether they may use that hotbar.</summary>
    public void Pressed(WormholeDriveComponent drive, Request request)
    {
        if (_logged.Add("hotbar"))
            Log.Write($"A hotbar's \"{request.Do}\" has reached the server."); // (whether it does can't be tried outside the game)
        if (_does.TryGetValue(request.Do, out var does))
            does(null, drive, request);
    }

    /// <summary>What isn't about a drive: a player's game says hello, with its version.</summary>
    public void Said(ClientId client, string text, double now)
    {
        if (!_limit.Allows(client.Id, now) || Request.Read(text) is not { Do: Request.Hello } hello)
            return;
        string version = hello.Name ?? "?"; // (a build that doesn't know its own: it is new enough to say hello)
        _older.SaidHello(client.Id, version);
        if (!VersionNotes.StoresIce(version))
            news.To(client, new News { Notice = VersionNotes.ToPlayer(version, PluginVersion.Text) });
        if (_logged.Count < 500 && _logged.Add($"hello {client.Id} {PlaceBook.Clean(hello.Name)}"))
            Log.Write($"{NameOf(client)} plays with WormholeDrive {PlaceBook.Clean(hello.Name)}.");
    }

    /// <summary>A player's game has just been told what this server knows. One that can say hello does so now.</summary>
    public void Greeted(ClientId client, double now) => _older.Greeted(client.Id, now);

    /// <summary>Whether a player's game is known to be older than 0.9.0.</summary>
    public bool Older(ClientId client) => _older.Silent(client.Id);

    /// <summary>Every second: tells whoever plays with a version that lacks something of the blocks this server has, once.</summary>
    public void Tick(double now)
    {
        if (now - _lookedAt < 1 && now >= _lookedAt)
            return;
        _lookedAt = now;
        HashSet<int> here = Identities.GetClientIds().Select(c => c.Id).ToHashSet();
        _older.Forget(p => here.Contains((int)p));
        foreach ((long player, string? version) in _older.Due(now))
        {
            var client = new ClientId((int)player);
            if (version == null)
                Log.Write($"{NameOf(client)} plays with an older WormholeDrive (before 0.9.0).");
            news.To(client, new News { Notice = VersionNotes.ToPlayer(version, PluginVersion.Text) });
        }
    }

    /// <summary>The player behind a connection; null if the game doesn't know them (yet).</summary>
    public Asker? WhoIs(ClientId client)
    {
        try
        {
            IdentityId identity = Identities.GetIdentityFromClient(client);
            return new Asker(client, identity, NameOf(identity) ?? $"player {client.Id}");
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    private string NameOf(ClientId client) => WhoIs(client)?.Name ?? $"Player {client.Id}";

    /// <summary>The player kept under an id in files (<see cref="Asker.Key"/>), also one who is away; null: this world has none such.</summary>
    public IdentityId? Player(string key)
    {
        // (Numbers are compared, not texts: one list of places can ask for the names of hundreds.)
        if (!long.TryParse(key, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out long wanted))
            return null;
        foreach (IdentityId known in Identities.GetPlayerIdentityIds())
            if (known == wanted)
                return known;
        return null;
    }

    /// <summary>Everybody this world knows, also those who are away, by the ids they are kept under.</summary>
    public IEnumerable<string> Players() => Identities.GetPlayerIdentityIds().Select(i => ((long)i).ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>What a player is called, also one who is away; null if nobody knows.</summary>
    public string? NameOf(IdentityId identity)
    {
        try
        {
            return session.TryGet<InProcessPerPlayerDataSessionComponent>()?.GetPerPlayerData<PlayerCharacterData>(identity).PlayerName is { Length: > 0 } name ? name : null;
        }
        catch (Exception)
        {
            return null; // (only a name for the log)
        }
    }

    /// <summary>Dropped, and noted once for each player and reason: a normal game never causes these.</summary>
    private void Refuse(ClientId client, string why)
    {
        if (_logged.Count < 500 && _logged.Add($"{client.Id} {why}"))
            Log.Write($"{NameOf(client)} {why}: ignored.");
    }
}
