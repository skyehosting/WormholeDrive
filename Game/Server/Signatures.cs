using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Signatures in the running world: tells the <see cref="SignatureWatch"/> what opens and who comes out, asks the drives who notices it,
/// and hands on to each player's game what is theirs to know. It only looks: whatever fails in here is written down, and the
/// wormhole opens all the same.
/// </summary>
internal sealed class Signatures
{
    private readonly Session _session;
    private readonly Func<WormholeConfig> _config;
    private readonly WhoIsWhere _people;
    private readonly Requests _requests;
    private readonly ServerNews _news;
    private readonly SignatureWatch _watch;
    private readonly Ears<WormholeDriveComponent> _ears = new();
    private HashSet<Entity> _antennas = new();
    private readonly Dictionary<string, ClientId> _here = new();
    private readonly HashSet<string> _failed = new();
    private double _now, _passedAt = double.NaN, _antennasAt = double.NegativeInfinity;

    public required Func<IReadOnlyList<WormholeDriveComponent>> Drives { get; init; }
    public required Func<IReadOnlyList<Wormhole>> Holes { get; init; }

    /// <summary>A player's list of signatures has changed.</summary>
    public event Action<Asker>? Changed;

    public Signatures(Session session, SignatureWatch watch, Func<WormholeConfig> config, WhoIsWhere people, Requests requests, ServerNews news)
    {
        (_session, _watch, _config, _people, _requests, _news) = (session, watch, config, people, requests, news);
        _watch.Listen += opening => _ears.Ask(opening, Drives!());
        _watch.Show += (player, mark) =>
        {
            // (Whoever left the game a moment ago may have left their number to somebody else, who is to see nothing of theirs.)
            if (_here.TryGetValue(player, out ClientId client) && _requests.WhoIs(client)?.Key == player)
                _news.To(client, new News { Signature = mark });
        };
        requests.On(ServerWords.Help, Help);
        requests.On("tell", TellMates);
    }

    /// <summary>A ship's wormhole stands: its entrance is opening, its exit has its place.</summary>
    public void Stood(Wormhole hole) => Safely("an entrance", () =>
    {
        if (hole.Drive is not { } drive || hole.Mouths is not [{ } entrance, { } exit])
            return;
        _watch.Entrance(entrance.Id, WhoseOf(drive), entrance.Door.Centre, 2 * entrance.Cycle.Radius, exit.Id, exit.Door.Centre, Aboard(drive));
    });

    /// <summary>An exit begins to open. (One without an entrance lets out who was dropped out of a tunnel: nobody notices that.)</summary>
    public void ExitOpens(Mouth exit) => Safely("an exit", () =>
    {
        Wormhole hole = exit.Hole;
        if (hole.Mouths.Count != 2 || hole.DarkSeconds == null && (hole.OwnersGate || hole.Owners.Count == 0))
            return; // (behind a gate, or from a save that doesn't say whose it is; by its name, as the drive itself may be gone by now)
        _watch.Exit(exit.Id, hole.DarkSeconds != null ? null : WhoseOf(hole.Owners[0]), exit.Door.Centre, 2 * exit.Cycle.Radius);
    });

    /// <summary>Two stations are linked by their players, now and not before the world was loaded.</summary>
    public void Linked(Wormhole gate) => Safely("a gate", () =>
    {
        List<string> crew = Aboard(gate.Drive!).Concat(Aboard(gate.Partner!)).Distinct().ToList();
        _watch.Gate(gate.Mouths[0].Id, WhoseOf(gate.Drive!), gate.Mouths[0].Door.Centre, 2 * gate.Mouths[0].Cycle.Radius, crew);
        _watch.Gate(gate.Mouths[1].Id, WhoseOf(gate.Partner!), gate.Mouths[1].Door.Centre, 2 * gate.Mouths[1].Cycle.Radius, crew);
    });

    /// <summary>A gate that stood before opens again by itself: nobody is told of it a second time.</summary>
    public void LinkedAgain(Wormhole gate) => Safely("a gate that opens again", () =>
    {
        _watch.GateAgain(gate.Mouths[0].Id, gate.Drive!.GateId, gate.Mouths[0].Door.Centre);
        _watch.GateAgain(gate.Mouths[1].Id, gate.Partner!.GateId, gate.Mouths[1].Door.Centre);
    });

    /// <summary>A tunnel a save caught people in stands again.</summary>
    public void Again(Wormhole hole) => Safely("a saved tunnel", () =>
    {
        if (hole.DarkSeconds != null || hole.Owners.Count > 0 && !hole.OwnersGate)
            _watch.Again(hole.Mouths[0].Id, hole.Mouths[0].Door.Centre, hole.Mouths[1].Id, hole.Mouths[1].Door.Centre, hole.DarkSeconds != null ? null : hole.Owners[0]);
    });

    /// <summary>Somebody is out of a tunnel: at its exit, or before it.</summary>
    public void Out(Trip trip, Vector3D at) => Safely("a trip's end", () =>
    {
        if (!trip.Early && trip.Before == null && trip.ExitMouth is { } exit)
            _watch.CameOut(exit.Id, exit.Door.Centre);
        List<(string Key, string Name)> party = trip.Group.People.Where(p => !p.Gone() && KeyOf(p) != null).DistinctBy(KeyOf).Select(p => (KeyOf(p)!, NameOf(p))).ToList();
        Wormhole? tunnel = trip.Before ?? trip.Hole;
        if (tunnel is { } hole)
            _watch.Rode(party.Select(p => p.Key), hole.Mouths.Select(EndOf).ToArray());
        else if (trip.Drop is { } saved)
            _watch.RodeSaved(party.Select(p => p.Key), saved.From, saved.To);
        if (trip.Drop == null && trip.Before == null)
            return;
        List<string> crew = tunnel is { } shut ? Drives().Where(d => shut.Owners.Contains(d.GateId) && !d.Entity.Gone()).SelectMany(Aboard).Distinct().ToList() : [];
        _watch.DroppedOut(tunnel?.Id ?? -1 - trip.Lane, party, at, crew);
    });

    public void Tick(double now)
    {
        _now = now;
        foreach ((OpeningMark opening, WormholeDriveComponent drive) in _ears.Turn())
            if (!drive.Entity.Gone() && Ear.Hears(drive.Working, Reach(drive, _config()), At(drive), opening.At, () => Antenna(drive)))
                _watch.Noticed(opening, Aboard(drive));
        if (double.IsNaN(_passedAt) || now < _passedAt)
            _passedAt = now;
        else if (now - _passedAt >= 1)
        {
            FindPlayers();
            double seconds = now - _passedAt;
            _passedAt = now;
            _watch.Pass(seconds, _here.Keys.ToHashSet(), Holes().SelectMany(h => h.Mouths).Select(m => m.Id).ToHashSet());
        }
    }

    /// <summary>Brings the times up to this moment: the world is being saved.</summary>
    public void Settle() => _watch.Age(_here.Keys.ToHashSet());

    /// <summary>Somebody has come into the game: what still shows for them.</summary>
    public void Greet(ClientId client)
    {
        FindPlayers();
        if (_requests.WhoIs(client) is { } who)
            foreach (SignatureNews mark in _watch.Marks(who.Key))
                _news.To(client, new News { Signature = mark });
    }

    /// <summary>How far a drive notices openings: as far as it opens them itself (a station's gates may reach without end, its ears don't). A station drive that isn't on a station opens none.</summary>
    public static double Reach(WormholeDriveComponent drive, WormholeConfig rules)
    {
        bool station = GateLinks.OnStation(drive);
        return drive.Size.IsStation() ? station ? rules.GateHearsKm : 0 : rules.For(drive.Size).Drive.MaxKm;
    }

    /// <summary>Whether an antenna works aboard. The world's antennas are looked over once a second at most, and only while something opens.</summary>
    private bool Antenna(WormholeDriveComponent drive)
    {
        if (_now - _antennasAt > 1 || _now < _antennasAt)
            (_antennas, _antennasAt) = (Discoveries.WithAntenna(_session), _now);
        return WhoIsWhere.PartsOf(drive.Grid).Overlaps(_antennas);
    }

    private void Help(Asker? asker, WormholeDriveComponent drive, Request request)
    {
        if (asker == null)
            return; // (a hotbar doesn't say who is in need)
        string text;
        bool good = true;
        if (request.Id == "back")
        {
            if (!_watch.NoHelp(asker.Key))
                return;
            text = SignatureTexts.HelpBack;
        }
        else if (_people.All(_now).FirstOrDefault(p => p.Client.Equals(asker.Client))?.At is not { } here)
            return;
        else
        {
            string? why = _watch.Help(asker.Key, asker.Name, here);
            (good, text) = (why == null, why ?? SignatureTexts.HelpCalled);
            if (good)
                Log.Write($"{asker.Name} calls for help at ({here.X:0}, {here.Y:0}, {here.Z:0}).");
        }
        _news.To(asker.Client, new News { Notice = new Notice("Wormhole", text, good ? Tone.Info : Tone.Refused) });
        Changed?.Invoke(asker);
    }

    /// <summary>A player tells their faction of a signature.</summary>
    private void TellMates(Asker? asker, WormholeDriveComponent drive, Request request)
    {
        if (asker == null || _watch.Book.Known(asker.Key, request.Id ?? "") is not { } known)
            return;
        FindPlayers();
        if (_watch.TellMates(asker.Key, known.Trace.Id, _here.Keys) is not { } told)
            return;
        foreach (KnownTold mate in told)
            if (_here.TryGetValue(mate.Player, out ClientId client) && _requests.WhoIs(client) is { } who && who.Key == mate.Player)
            {
                _news.To(client, new News { Notice = new Notice("Wormhole", ShareTexts.Tells(asker.Name, mate.Name), Tone.Info) });
                Changed?.Invoke(who);
            }
        _news.To(asker.Client, new News { Notice = new Notice("Wormhole", ShareTexts.Told(_watch.NameFor(known, asker.Key), told.Count), Tone.Info) });
    }

    /// <summary>Everybody aboard a drive's ship or station, whoever has left the game there too.</summary>
    private List<string> Aboard(WormholeDriveComponent drive) => _people.BodiesAboard(drive.Grid, _now).Select(KeyOf).OfType<string>().Distinct().ToList();

    private TunnelEnd? EndOf(Mouth mouth)
    {
        Wormhole hole = mouth.Hole;
        // (Through the back of an opening: that has the number of its front, by which it is known already, or it is the server's own.)
        if (mouth.Dark && _watch.Knows(mouth.Id))
            return new TunnelEnd(mouth.Id, SignatureEnd.In, new Whose("", "", ""), mouth.Door.Centre, 2 * mouth.Cycle.Radius);
        if (mouth.Dark)
            return Holes().SelectMany(h => h.Mouths.Select(m => (Hole: h, Mouth: m))).FirstOrDefault(m => !m.Mouth.Dark && m.Mouth.Id == mouth.Id) is { Mouth: { } front } ? EndOf(front) : null;
        if (hole.Standing || hole.DarkSeconds != null && (mouth.Waiting || mouth.Kind == MouthKind.Entrance) || hole.DarkSeconds == null && hole.Owners.Count == 0)
            return null;
        bool gate = mouth.Kind == MouthKind.Gate || hole.OwnersGate;
        Whose whose = hole.DarkSeconds != null ? new Whose($"dark {mouth.Id}", "", "") : WhoseOf(gate ? Nearest(hole.Owners, mouth.Door.Centre) : hole.Owners[0]);
        return new TunnelEnd(mouth.Id, gate && hole.DarkSeconds == null ? SignatureEnd.Gate : mouth.Kind == MouthKind.Exit ? SignatureEnd.Out : SignatureEnd.In, whose, mouth.Door.Centre, 2 * mouth.Cycle.Radius);
    }

    /// <summary>Which of a gate's two drives stands at one end of it.</summary>
    private string Nearest(IReadOnlyList<string> owners, Vector3D end) =>
        Drives().Where(d => owners.Contains(d.GateId) && !d.Entity.Gone()).MinBy(d => (At(d) - end).LengthSquared())?.GateId ?? owners[0];

    private Whose WhoseOf(string gateId) => Drives().FirstOrDefault(d => d.GateId == gateId && !d.Entity.Gone()) is { } drive ? WhoseOf(drive) : new Whose(gateId, "", "");

    private Whose WhoseOf(WormholeDriveComponent drive) => new(drive.GateId, OwnerOf(drive.Grid.Entity) is { } owner ? Key(owner) : "", PlaceBook.Clean(drive.Grid.DisplayName.EvaluateText()));

    /// <summary>The player a body or a ship belongs to; null: nobody, or no player.</summary>
    private IdentityId? OwnerOf(Entity thing) =>
        thing.TryGet<OwnershipComponent>() is { } owned && owned.Owner != default && _session.Get<IdentitiesSessionComponent>().IsPlayerIdentity(owned.Owner) ? owned.Owner : null;

    private string? KeyOf(Entity body) => OwnerOf(body) is { } owner ? Key(owner) : null;
    private string NameOf(Entity body) => (OwnerOf(body) is { } owner ? _requests.NameOf(owner) : null) ?? "Somebody";
    private static string Key(IdentityId identity) => ((long)identity).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static Vector3D At(WormholeDriveComponent drive) => drive.Entity.Data.GetWorldTransform().Position;

    private void FindPlayers()
    {
        _here.Clear();
        foreach (ClientId client in _session.Get<IdentitiesSessionComponent>().GetClientIds())
            if (_requests.WhoIs(client) is { } who)
                _here[who.Key] = client;
    }

    private void Safely(string what, Action does)
    {
        try
        {
            does();
        }
        catch (Exception ex)
        {
            Note(what, ex);
        }
    }

    private void Note(string what, Exception ex)
    {
        if (_failed.Add(what))
            Log.Write($"Signatures: {what} couldn't be noticed: {ex}");
    }
}
