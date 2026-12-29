using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Sends players their list of places while they look at a drive's panel: all of it once, then what changes, every three seconds, and
/// at once when they or a crew mate have changed something. Their games say every few seconds that they still look.
/// </summary>
internal sealed class PlaceLists(PlaceRows rows, Aims aims, Planets planets, ServerNews news, Func<WormholeConfig> config, Func<double> now)
{
    private const double Every = 3, Forgotten = 12; // seconds; the games say every four that somebody still looks

    private sealed class Watcher(Asker who, WormholeDriveComponent drive, RowChanges has)
    {
        public Asker Who => who;
        public WormholeDriveComponent Drive => drive;
        public RowChanges Has => has;
        public double SeenAt { get; set; }
        public double NextAt { get; set; }
        public bool Whole { get; set; } = true;
    }

    /// <summary>Who can find a station's gate, for those who have a say in it.</summary>
    public Func<Asker, WormholeDriveComponent, GateFinds?> Finds { get; set; } = (_, _) => null;

    private readonly Dictionary<ClientId, Watcher> _watchers = new();

    public required SignatureWatch Signatures { get; init; }
    private int _round;
    private Requests? _requests;

    public void Serve(Requests requests)
    {
        _requests = requests;
        requests.On("watch", (asker, drive, request) => Watch(asker, drive, request.Id));
        requests.On("way", (asker, _, request) => ShowWay(asker, request.Id ?? ""));
    }

    /// <summary>A player's places, or a drive's goal, have changed: whoever looks at them sees it at once.</summary>
    public void Changed(Asker who) => Hurry(w => w.Who.Client.Equals(who.Client));
    public void Aimed(WormholeDriveComponent drive) => Hurry(w => w.Drive == drive);

    /// <summary>One list a tick at most: the first is owed the longest.</summary>
    public void Tick()
    {
        if (_watchers.Count == 0)
            return;
        foreach ((ClientId client, Watcher gone) in _watchers.Where(w => now() - w.Value.SeenAt > Forgotten || w.Value.Drive.Entity.Gone()).ToList())
            _watchers.Remove(client);
        if (_watchers.Values.MinBy(w => w.NextAt) is not { } watcher || watcher.NextAt > now())
            return;
        watcher.NextAt = now() + Every;
        // (Whoever left the game a moment ago may have left their number to somebody else, who is to see nothing of theirs.)
        if (_requests?.WhoIs(watcher.Who.Client)?.Key == watcher.Who.Key)
            Send(watcher);
        else
            _watchers.Remove(watcher.Who.Client);
    }

    private void Hurry(Func<Watcher, bool> which)
    {
        foreach (Watcher watcher in _watchers.Values.Where(which))
            watcher.NextAt = Math.Min(watcher.NextAt, now());
    }

    /// <param name="has">The number of the list this player's game has already; null: none.</param>
    private void Watch(Asker? asker, WormholeDriveComponent drive, string? has)
    {
        if (asker == null)
            return;
        if (!_watchers.TryGetValue(asker.Client, out Watcher? watcher) || watcher.Drive != drive || watcher.Who.Key != asker.Key || watcher.Has.Round.ToString() != has && !watcher.Whole)
            _watchers[asker.Client] = watcher = new Watcher(asker, drive, new RowChanges(++_round, drive.GateId)) { NextAt = now() };
        watcher.SeenAt = now();
    }

    private void Send(Watcher watcher)
    {
        WormholeDriveComponent drive = watcher.Drive;
        WormholeConfig rules = config().For(drive.Size);
        Vector3D at = drive.Entity.Data.GetWorldTransform().Position;
        string? only = GateLinks.OnStation(drive) ? PlaceTexts.StationDrive : rules.JumpToPlaces ? null : PlaceTexts.OnlyAhead;
        bool antenna = Discoveries.HasAntenna(drive), station = GateLinks.OnStation(drive);
        IReadOnlyList<PlaceRow> list = rows.For(watcher.Who.Key, drive.GateId, TransitLanes.LaneAt(at) >= 0 ? null : at, only == null, rules, planets.All(now()), out int more, antenna);
        var head = new PlacesHead(only == null ? rows.Goal(drive.GateId) : null)
        {
            Only = only, Marks = rules.SetPointsPerPlayer >= 1, More = more, Empty = list.Any(r => r.Own || r.Theirs == true) ? null : PlaceTexts.Empty(rules.DiscoverKm, rules.SetPointsPerPlayer >= 1),
            Antenna = PlaceTexts.Antenna(station ? 0 : rules.DiscoverKm, drive.Working, antenna, rules.Signatures ? Game.Server.Signatures.Reach(drive, config()) : 0),
            Help = Signatures.HelpOf(watcher.Who.Key),
            NoWormholes = only == null && rules.Signatures ? PlaceTexts.NoWormholes : null, NoGps = only == null && rules.OwnGpsAsGoals ? PlaceTexts.NoGps : null,
        };
        if (aims.Gates is { } gates)
            head = head with { Goal = gates.GoalFor(watcher.Who.Key, head.Goal), Finds = Finds(watcher.Who, drive) };
        if (watcher.Whole)
            news.To(watcher.Who.Client, new News { Places = watcher.Has.Whole(head, list) });
        else if (watcher.Has.Next(head, list) is { } changes)
            news.To(watcher.Who.Client, new News { PlaceChanges = changes });
        watcher.Whole = false;
    }

    /// <summary>Only of what stands in their own list: a place somebody else picked or shares is not told exactly.</summary>
    private void ShowWay(Asker? asker, string id)
    {
        if (asker != null && aims.Find(asker.Key, id) is { State: not (PlaceState.Gone or PlaceState.Silent), From: null } place && (place.Left == null || config().EmitSignal))
            news.To(asker.Client, new News { Way = new WayNews(id, place.Name, place.Where.Middle) { Seconds = place.Left } });
    }
}
