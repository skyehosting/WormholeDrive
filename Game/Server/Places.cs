using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Everything about places in one world: which there are, who knows them, which drive goes where. Kept with the world's save.</summary>
internal sealed class Places
{
    private readonly Session _session;
    private readonly PlacesFile _file;
    private readonly PlaceBook _book;
    private readonly GoalBook _goals;
    private readonly Requests _requests;
    private readonly Func<WormholeConfig> _config;
    private readonly ServerNews _news;
    private readonly Discoveries _discoveries;
    private readonly PlaceDesk _desk;
    private readonly PlaceLists _lists;
    private readonly StationGates _gates;
    private readonly WhoIsWhere _people;
    private readonly SharedPlaces _shares;
    private readonly PlaceOffers _offers;
    private readonly GateSights _sights;
    private IReadOnlyCollection<WormholeDriveComponent> _drives = [];
    private double _now, _passedAt = double.NaN;

    public Stations Stations { get; }
    /// <summary>The gates on players' stations.</summary>
    public PlayersGates Gates { get; }
    public DriveGoals Goals { get; }
    /// <summary>The signatures players know of: they lie in the same file, and stand in the same list.</summary>
    public SignatureWatch Signatures { get; }
    /// <summary>The world is being saved, or a minute has gone by: every time is to be brought up to this moment.</summary>
    public event Action? Settling;

    /// <summary>What a drive's crew is to read.</summary>
    public event Action<WormholeDriveComponent, string>? Told;

    public Places(Session session, Func<WormholeConfig> config, StationGates gates, Space space, Planets planets, WhoIsWhere people, DriveAccess access, Requests requests, ServerNews news)
    {
        (_session, _config, _gates, _people, _requests, _news) = (session, config, gates, people, requests, news);
        _file = PlacesSave.Open(session, Pass);
        _book = new PlaceBook(_file);
        var factions = new Factions(session, requests.Player);
        _sights = new GateSights(new GateBook(_file, new Random(), factions.Together), _book, factions.Together, () => _now);
        _book.Given = _sights.Given;
        Gates = new PlayersGates(_sights, space, access, config);
        _goals = new GoalBook(_file);
        Signatures = new SignatureWatch(_file.Signatures, config, factions.Together);
        (_sights.Gates.OtherCodes, Signatures.Book.OtherCodes) = (() => Signatures.Book.Codes, () => _sights.Gates.Codes);
        _shares = new SharedPlaces(_file, _book, config, factions.Together, requests.Players) { MayKnow = (player, id) => !Aims.IsGate(id) || _sights.MayKnow(player, id) };
        _offers = new PlaceOffers(_file, _book, config, () => _now) { MayKnow = _shares.MayKnow };
        _shares.Ended += (player, many) => ToPlayer(player, ShareTexts.OtherFaction(many));
        Stations = new Stations(session, gates, space, _file);
        space.Remembered = Stations.Zones;
        var aims = new Aims(_goals, _book, () => Stations.All, Signatures) { Shares = _shares, Gps = new GpsGoals(new OwnGps(session, requests.Player).Read, config, () => _now) };
        Goals = new DriveGoals(_goals, aims, access, requests, planets, config) { LookAt = Gates.Look };
        aims.Gates = _sights;
        _discoveries = new Discoveries(_book, Stations, people, requests, config);
        _discoveries.Found += Found;
        _desk = new PlaceDesk(_book, _goals, aims, Signatures, Stations, people, news, config, () => _now) { Shares = _shares };
        _desk.Serve(requests);
        var rows = new PlaceRows(_book, _goals, aims, () => Stations.All, NameOf, Signatures) { Offers = _offers };
        new FavouriteKeys(_book, _goals, _desk, rows, people, access, requests, planets, news, config, () => _now).Serve();
        _lists = new PlaceLists(rows, aims, planets, news, config, () => _now) { Signatures = Signatures };
        _lists.Serve(requests);
        _desk.Changed += _lists.Changed;
        Signatures.Faded += Fade;
        var giving = new PlaceGiving(_offers, aims, news, config) { Online = Online, Say = _desk.Say };
        giving.Serve(requests);
        giving.Changed += _lists.Changed;
        _discoveries.Changed += _lists.Changed;
        _discoveries.Gates = _sights;
        _discoveries.FoundGate += FoundGate;
        _desk.GateAt = id => _sights.Gates.Of(id) is { } gate ? gate.At : null;
        _desk.TellsOthers = Goals.TellsOthers;
        var owners = new GateDesk(_sights, Gates, access, config);
        owners.Serve(requests);
        owners.Changed += _lists.Changed;
        _lists.Finds = owners.For;
        var debug = new ListDebug(_book, _sights, people, requests, config, () => _now) 
        {
            Say = _desk.Say,
            Forget = player =>
            {
                foreach (KnownTrace known in Signatures.Book.KnownBy(player).ToList())
                    Signatures.Forget(player, known.Trace.Id);
            },
        };
        debug.Serve();
        debug.Changed += _lists.Changed;
        _desk.Aimed += drive =>
        {
            drive.Changed = true;
            _lists.Aimed(drive);
        };
    }

    public void Tick(double now, IReadOnlyCollection<WormholeDriveComponent> drives)
    {
        (_now, _drives) = (now, drives);
        if (double.IsNaN(_passedAt))
            _passedAt = now;
        else if (now - _passedAt > 60)
            Pass();
        Stations.Tick(now);
        Gates.Tick(now, drives);
        _discoveries.Tick(now, drives);
        _lists.Tick();
    }

    /// <summary>The slider of a drive has been moved: whoever moves it wants it to count.</summary>
    public void SliderMoved(WormholeDriveComponent drive) => _desk.Ahead(drive);

    /// <summary>What a player's list says has changed.</summary>
    public void Changed(Asker who) => _lists.Changed(who);

    public void WentIn(Travellers ship, Mouth entrance) => Goals.Left(ship, entrance.Door.Centre, _drives);

    public void CameOut(Trip trip)
    {
        if (Goals.Arrived(trip, _drives, _now) is not { } arrived)
            return;
        Told?.Invoke(arrived.Drive, arrived.Text);
        _lists.Aimed(arrived.Drive);
        if (!arrived.There)
            return; // (Still far away: which gates stand there, and where, isn't to be seen from here.)
        if (trip.Hole!.Goal!.Where.Kind == GoalKind.Station && Stations.All.TryGetValue(trip.Hole.Goal.Id, out StationPlace? station))
            ShowGates(arrived.Drive, station);
        else if (Aims.IsGate(trip.Hole.Goal.Id))
            ShowGates(arrived.Drive, trip.Hole.Goal.Where.Middle);
    }

    /// <summary>Whoever comes out at a station sees for a minute which of its gates leads where.</summary>
    private void ShowGates(WormholeDriveComponent drive, StationPlace station)
    {
        List<ClientId> aboard = _people.Aboard(drive.Grid, _now).Select(p => p.Client).Distinct().ToList();
        foreach (StationGates.End gate in _gates.Ends().Where(e => e.Stands && string.Equals(e.Station, station.Name, StringComparison.OrdinalIgnoreCase)))
            _news.ToPlayers(aboard, new News { Way = new WayNews($"gate:{gate.To}", PlaceTexts.GateMark(gate.To), gate.Centre) { Seconds = 60 } });
    }

    /// <summary>The same at a player's station: each reads where a gate leads only if they may know that.</summary>
    private void ShowGates(WormholeDriveComponent drive, Vector3D middle)
    {
        const double beside = 2000;
        List<(string Id, Vector3D At)> gates = _sights.Near(middle, beside).Select(id => (Id: id, At: Gates.OpeningOf(id))).Where(g => g.At != null).Select(g => (g.Id, g.At!.Value)).ToList();
        foreach (Asker who in _people.Aboard(drive.Grid, _now).Select(p => p.Client).Distinct().Select(_requests.WhoIs).OfType<Asker>())
            foreach ((string id, Vector3D at) in gates.Where(g => _sights.MayKnow(who.Key, g.Id)))
                _news.To(who.Client, new News { Way = new WayNews($"gate:{id}", _sights.LeadsTo(who.Key, id) is { } to ? PlaceTexts.GateMark(to) : "gate", at) { Seconds = 60 } });
    }

    private void FoundGate(Asker who, string id) => _news.To(who.Client, new News
    {
        Notice = new Notice("Wormhole generator", PlaceTexts.DiscoveredGate(_sights.NameFor(who.Key, id)), Tone.Info) { Sound = "event:/UI/jingle_objective_update" },
    });

    private string? NameOf(string player) => _requests.Player(player) is { } known ? _requests.NameOf(known) : null;

    /// <summary>Everybody who is in the game now.</summary>
    private List<Asker> Online() => _session.Get<IdentitiesSessionComponent>().GetClientIds().Select(_requests.WhoIs).OfType<Asker>().ToList();

    /// <summary>Says something to a player who may be away: then nobody hears it.</summary>
    private void ToPlayer(string player, string text)
    {
        foreach (Asker who in Online().Where(a => a.Key == player))
            _news.To(who.Client, new News { Notice = new Notice("Wormhole generator", text, Tone.Info) });
    }

    private void Found(Asker who, StationPlace station) => _news.To(who.Client, new News
    {
        Notice = new Notice("Wormhole generator", PlaceTexts.Discovered(station.Name, _book.Known(who.Key).Count(Stations.All.ContainsKey), Stations.All.Count), Tone.Info) { Sound = "event:/UI/jingle_objective_update" },
    });

    /// <summary>The time of a signature is up: a drive that was set to go there goes straight ahead again. (A wormhole already opened to it leads there all the same.)</summary>
    private void Fade(Faded gone)
    {
        foreach (WormholeDriveComponent drive in _drives.Where(d => !d.Entity.Gone() && _goals.Picked(d.GateId) is { } goal && goal.Goal == gone.Trace.Id && goal.By == gone.Player).ToList())
        {
            string name = _goals.Picked(drive.GateId)!.Name;
            _goals.Ahead(drive.GateId);
            drive.Changed = true;
            _lists.Aimed(drive);
            Told?.Invoke(drive, SignatureTexts.Faded(name));
        }
    }

    /// <summary>Lets the time that has gone by count for who has been away, and for drives that are gone.</summary>
    private void Pass()
    {
        double seconds = double.IsNaN(_passedAt) ? 0 : Math.Clamp(_now - _passedAt, 0, 3600);
        _passedAt = _now;
        HashSet<string> here = Online().Select(a => a.Key).ToHashSet();
        _sights.Pass(seconds);
        _book.Pass(seconds, here, _config().ForgetPlayersDays);
        foreach (string player in _shares.Sharers())
            _shares.Look(player);
        _shares.Tidy();
        _offers.Pass(seconds, id => Aims.IsGate(id) ? _sights.Gates.Of(id) != null : Stations.All.Count == 0 || Stations.All.ContainsKey(id));
        _goals.Pass(seconds, _drives.Select(d => d.GateId).ToHashSet());
        Settling?.Invoke();
    }
}
