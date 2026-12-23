using System.Runtime.CompilerServices;
using System.Text;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Everything wormholes do in one running world, on the game that simulates it: single player, the host, or a dedicated
/// server. Updated once a frame, after the world's own update.
/// </summary>
internal sealed class WormholeServer
{
    private static readonly ConditionalWeakTable<Session, WormholeServer> Running = new();
    private const double ShipExitLinger = 3;
    /// <summary>Picks each mouth's tear pattern.</summary>
    private static readonly Random Seeds = new();

    private readonly Session _session;
    private readonly ConfigFile _config = new();
    private readonly ServerNews _news;
    private readonly Planets _planets;
    private readonly MouthWatch _watch;
    private readonly Boarding _boarding;
    private readonly TripRunner _trips;
    private readonly DampenerRestore _dampenerRestore;
    private readonly Untouched _untouched;
    private readonly GearLocks _gearLocks = new();
    private readonly ShipOpener _opener;
    private readonly GateLinks _gates;
    private readonly GateRestore _restore;
    private readonly GateUpkeep _upkeep;
    private readonly Escorts _escorts;
    private readonly StationGates _stationGates;
    // Ship wormholes waiting to build themselves again after a warhead collapsed them (station gates rebuild through StationGates).
    private readonly List<(double At, JumpPath Path, double Radius, JumpQuote Quote, bool CloseBehind, WormholeDriveComponent Drive)> _rebuilding = new();
    private readonly Coolant _coolant = new();
    private readonly Blasts _blasts;
    private readonly RingEdge _edge;
    private readonly Warheads _warheads;
    private readonly List<Wormhole> _holes = new();
    private readonly Dictionary<WormholeDriveComponent, PanelView> _panels = new();
    private readonly Dictionary<WormholeDriveComponent, string> _lastWord = new();
    private List<WormholeDriveComponent> _drives = [];
    private double _now, _drivesAt = double.NegativeInfinity;
    private long _nextId = 1;
    private long _updateTold;
    private readonly NegativeExits _negative;
    private TickMeter? _meter;

    private WormholeServer(Session session)
    {
        FirstRun.Prepare("WormholeDrive.Rules", "WormholeDrive.Game.Server", "WormholeDrive.Game.Network");
        _session = session;
        _news = new ServerNews(session);
        _planets = new Planets(session);
        _negative = new NegativeExits(session, Seeds);
        _watch = new MouthWatch(session);
        var journal = new TripJournal(Path.Combine(PluginPaths.Data, "trips.json"), eager: !WormholeDrive.Game.Hooks.SaveTrips.On);
        if (WormholeDrive.Game.Hooks.SaveTrips.On)
        {
            // (Read when the game saves: the journal, and the dampeners held off just then for ships outside the lanes.)
            (bool loaded, string? json) = TripSave.Register(session, () => journal.Dump(HeldOffNow()));
            if (loaded && json is { Length: > 0 })
            {
                // The world save held the journal: it stays in sync with this world, rollbacks included.
                if (!journal.LoadFrom(json))
                    Log.Write("The trips under way in this save couldn't be read: a ship it caught in a tunnel can't be brought out (the log names its lane).");
            }
            else if (loaded)
                journal.LoadLegacyFile();      // a save made before the journal lived in the save: carry its trips across once
            // loaded == false: a brand-new world; start empty
        }
        else
            journal.LoadLegacyFile();          // the in-save store is unavailable: read and write the side file as before
        _dampenerRestore = new DampenerRestore(session, journal.TakeHeld());
        _untouched = new Untouched(session, people: true);
        _trips = new TripRunner(session, () => Rules, _news, _watch, journal, _untouched);
        _trips.Reopen = Reopen;
        _opener = new ShipOpener(session, () => Rules, _planets) { Standing = Standing };
        _gates = new GateLinks(session, () => Rules, _planets) { Standing = Standing };
        _restore = new GateRestore(_gates);
        _blasts = new Blasts(session);
        _escorts = new Escorts(session, () => Rules, _news);
        _stationGates = new StationGates(session, () => Rules)
        {
            Open = (a, b, radius, km) => OpenStandingGate(a.Centre, a.Axis, b.Centre, b.Axis, radius, km),
            Close = id => { if (_holes.FirstOrDefault(h => h.Id == id) is { } hole) Close(hole, "The station gate network was turned off."); },
            Announce = WormholeDrive.WormholePlugin.Say,
        };
        _boarding = new Boarding(session, () => Rules, _news, _untouched) { ComingOut = mouth => _trips.ComingOut(mouth, _now) };
        _trips.GoingIn = _boarding.GoingIn;
        _trips.Nearing += OpenExit;
        _watch.Near += (mouth, body, crossed) => _boarding.Near(mouth, body, _now, crossed);
        _boarding.Begins += Entering;
        _boarding.Through += TakeIn;
        _boarding.Refused += TurnAway;
        _boarding.Torn += TakeInWreck;
        _edge = new RingEdge(session, () => Rules, _blasts);
        _edge.Severing += (mouth, cut) => _boarding.Severing(mouth, cut, _now);
        _warheads = new Warheads(session, _blasts);
        _warheads.Collapse += Collapse;
        _watch.Touched += (mouth, at) => _news.ToAll(new News { Touched = new MouthTouched(mouth.Id, at) });
        _opener.Refused += Tell;
        _config.Problem += Complain;
        _upkeep = new GateUpkeep(() => Rules);
    }

    /// <summary>
    /// The dampeners held off at this moment outside the lanes, for ships being drawn into an opening or coasting clear of an exit: the
    /// save notes them with the trip journal. Never in the way of the journal itself: on any trouble it notes none, and says so.
    /// </summary>
    private IReadOnlyCollection<HeldOff> HeldOffNow()
    {
        try
        {
            return [.. _trips.HeldOffNow(), .. _boarding.HeldOffNow()];
        }
        catch (Exception ex)
        {
            Log.Write($"The dampeners held off for ships going in or out couldn't be noted in this save; a world loaded from it has them off: {ex.Message}");
            return [];
        }
    }

    /// <summary>Something is wrong with the rules file: in the server's console, in the log and, where the one who plays is the one who wrote it, on screen.</summary>
    private void Complain(string problem)
    {
        WormholeDrive.WormholePlugin.Say("PROBLEM: " + problem);
        Console.WriteLine("[WormholeDrive] PROBLEM: " + problem);
        if (!PluginPaths.DedicatedServer)
            _news.ToAll(new News { Notice = new Notice("WormholeDrive", problem, Tone.Refused) });
    }

    private WormholeConfig Rules => _config.Current;

    /// <summary>Every opening there is now, wherever: a new one keeps clear of them all.</summary>
    private IReadOnlyCollection<(Vector3D Centre, double Radius)> Standing() =>
        _holes.SelectMany(h => h.Mouths).Where(m => !m.Dark && m.Cycle.PhaseAt(m.Age(_now)) != MouthPhase.Closed).Select(m => (m.Door.Centre, m.Cycle.Radius)).ToList();

    public static WormholeServer? For(Session? session) => session != null && Running.TryGetValue(session, out var server) ? server : null;

    /// <summary>Once a frame, for the world session that simulates.</summary>
    public static void Update(Session session)
    {
        if (session.IsUnloading)
            return;
        // Nothing that goes wrong in here may reach the hook: it would be switched off for good, with people in the tunnel.
        try
        {
            WormholeServer server = Running.GetValue(session, s =>
            {
                var made = new WormholeServer(s);
                WormholeDrive.WormholePlugin.Say("Wormholes running in this world.");
                return made;
            });
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            server.Tick();
            if (!server.Rules.Benchmark)
                server._meter = null;
            else if ((server._meter ??= new TickMeter()).Add(server._now, System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds, server._trips.Trips.Count) is { } told)
                WormholeDrive.WormholePlugin.Say($"{told} {server._holes.Count} wormholes open.");
        }
        catch (Exception ex)
        {
            if (DateTime.UtcNow - _failedAt > TimeSpan.FromMinutes(1))
                Log.Write($"Wormholes: this frame failed: {ex}");
            else
                return;
            _failedAt = DateTime.UtcNow;
        }
    }

    private static DateTime _failedAt;

    /// <summary>
    /// Every part runs on its own guard: one failing drive, wormhole or trip is logged and skipped, and never stops the rest,
    /// least of all the trips of people already travelling.
    /// </summary>
    private void Tick()
    {
        double now = _session.Get<IGameTime>().FrameTime.TotalSeconds;
        double seconds = Math.Clamp(now - _now, 0, 0.5);
        _now = now;
        Guard("dampeners after a load", () => _dampenerRestore.Tick(now));
        if (Rules.CheckForUpdates)
            Guard("updates", () =>
            {
                if (UpdateChecker.Shared.Poll(ref _updateTold) is { } tag)
                {
                    string line = $"Update available: WormholeDrive {tag} (this server runs {UpdateChecker.Shared.Running?.ToString(3)}). Players need the same version. {UpdateChecker.ReleasePage}";
                    WormholeDrive.WormholePlugin.Say(line);
                    Console.WriteLine("[WormholeDrive] " + line);
                }
            });
        Guard("rules", () =>
        {
            if (!_config.Refresh(now))
                return;
            BlockCosts.Apply(Rules.Recipes);
            foreach (Wormhole gate in _holes.Where(h => h is { IsGate: true, Drive: not null, Partner: not null }))
                gate.HoldKw = HoldOf(gate.Kilometres, gate.Drive!, gate.Partner!);
            _news.ToAll(new News { Rules = new RulesNews(Rules.ReplaceFastTravel) { Recipes = Rules.Recipes, Untouched = true, Web = TunnelRoute.Web(Rules.TunnelWeb, (float)Rules.TunnelWebDensity), Style = Rules.TunnelStyle } });
        });
        if (now - _drivesAt > 1)
            Guard("drives", () => FindDrives(now));
        foreach (WormholeDriveComponent drive in _drives)
            Guard("drive", () => UpdateDrive(drive, seconds));
        Guard("opening", () =>
        {
            foreach ((Plot plot, JumpPath path) in _opener.Ready(now)) // (one by one: each keeps clear of the one before)
                Guard("opening", () => OpenShipWormhole(plot, path));
        });
        Guard("gates", () => _restore.Tick(_drives, now, this));
        if (WormholeDrive.Game.Hooks.StationNetwork.On)
            Guard("station gates", () => _stationGates.Tick(now));
        Guard("escorts", () => _escorts.Tick(now, seconds, _holes));
        Guard("mouths", () => _watch.Tick(_holes.SelectMany(h => h.Mouths).Where(m => !m.Dark && !m.Waiting).SelectMany(m => m.Back is { } back ? new[] { m, back } : [m]).ToList(), now));
        Guard("ring edge", () => _edge.Tick(_holes.SelectMany(h => h.Mouths).Where(m => !m.Dark && !m.Waiting).ToList(), now));
        Guard("boarding", () => _boarding.Tick(now, seconds));
        if (Rules.WarheadsCollapse)
            Guard("warheads", () => _warheads.Tick(_holes, _trips.HoleOf, now));
        else
            _blasts.Great.Clear(); // (what went off meanwhile is no concern of a wormhole's later on)
        if (_rebuilding.Count > 0)
            Guard("rebuild", () => Rebuild(now));
        Guard("close behind", CloseBehind);
        Guard("idle gates", WatchUse);
        foreach (Wormhole gate in _holes.Where(h => h is { IsGate: true, Standing: false, Closing: false }).ToList())
            Guard("gate", () => Carry(gate, seconds));
        Guard("trips", () => _trips.Tick(now, seconds));
        // (After them all: whoever goes in or comes out has been spoken for by now.)
        Guard("passing", () =>
        {
            _untouched.Tick(now);
            _gearLocks.Hold(_untouched.All);
        });
        Guard("closing", () => CloseFinished(now));
        // Once a second (PanelCheckSeconds) for a drive somebody looks at, at once when something is changed in its panel, now and then for all the others.
        foreach (WormholeDriveComponent drive in _drives)
            if (!_paneled.TryGetValue(drive, out double at) || drive.Changed || now - at > (drive.Watched ? Rules.PanelCheckSeconds : 5))
                Guard("panel", () =>
                {
                    // (The first time at a random moment of the next five seconds: not all of them in the same frame, every time.)
                    _paneled[drive] = _paneled.ContainsKey(drive) ? now : now - 5 * Seeds.NextDouble();
                    if (drive.Changed || drive.Watched)
                        drive.NeededKwh = Needed(drive);
                    drive.Changed = false;
                    _panels[drive] = BuildPanel(drive);
                });
    }

    /// <summary>When each drive's panel was last worked out.</summary>
    private readonly Dictionary<WormholeDriveComponent, double> _paneled = new();
    private readonly Dictionary<string, double> _lastFailure = new();

    private void Guard(string part, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            // Logged at most once a minute per part, so a broken drive doesn't flood the log.
            if (!_lastFailure.TryGetValue(part, out double at) || _now - at > 60)
            {
                _lastFailure[part] = _now;
                Log.Write($"Wormholes: {part} failed and was skipped: {ex}");
            }
        }
    }

    private void FindDrives(double now)
    {
        _drivesAt = now;
        _drives = _session.GetEntitiesOfType<WormholeDriveComponent>().Select(e => e.Get<WormholeDriveComponent>()).Where(d => d.IsServerCopy && !d.Entity.Gone()).ToList();
        // A pasted or blueprinted copy carries the original's name. The one that holds a gate keeps it; the others are renamed
        // and start empty, so a copy can't double a gate or bring free charge.
        foreach (var same in _drives.GroupBy(d => d.GateId).Where(g => g.Count() > 1))
        {
            WormholeDriveComponent keeper = same.FirstOrDefault(d => _holes.Any(h => !h.Closing && (h.Drive == d || h.Partner == d))) ?? same.FirstOrDefault(_panels.ContainsKey) ?? same.First();
            foreach (WormholeDriveComponent copy in same.Where(d => d != keeper))
            {
                copy.Rename();
                (copy.GateOpen, copy.PartnerId, copy.StoredKj, copy.CooldownLeft) = (false, "", 0, 0);
            }
        }
        Guard("one drive", OneEach);
        Guard("shared gates", CloseUnshared);
        foreach (WormholeDriveComponent drive in _drives)
            if (!_priced.TryGetValue(drive, out var last) || last.Km != drive.JumpKm || last.Open != drive.OpenSeconds || GateLinks.OnStation(drive) || now - last.At > PriceEvery)
            {
                _priced[drive] = (drive.JumpKm, drive.OpenSeconds, now - PriceEvery * 0.5 * Seeds.NextDouble()); // (not all of them in the same frame)
                Guard("price", () => drive.NeededKwh = Needed(drive));
            }
        // A gate whose drive was unloaded, ground down or replaced is closed; ships already inside still come out.
        var present = _drives.ToHashSet();
        foreach (Wormhole hole in _holes.Where(h => h.IsGate && !h.Standing && !h.Closing && (!present.Contains(h.Drive!) || !present.Contains(h.Partner!))).ToList())
            Close(hole, "The gate collapsed: one of its drives is gone.");
        foreach (WormholeDriveComponent gone in _panels.Keys.Except(_drives).ToList())
        {
            _panels.Remove(gone);
            _lastWord.Remove(gone);
            if (_cooling.Remove(gone, out var hot) && hot.Warned)
                _news.ToAll(new News { Alarm = new AlarmNews(gone.GateId, default, null) });
            _opener.Cancel(gone);
            _coolant.Forget(gone);
            _priced.Remove(gone);
            _quotes.Remove(gone);
            _warned.Remove(gone);
            _lookedFor.Remove(gone);
            _paneled.Remove(gone);
            _upkeep.Forget(gone);
        }
    }

    /// <summary>When each drive's jump was last priced, and for how far. Measuring a ship goes through all that is docked to it.</summary>
    private readonly Dictionary<WormholeDriveComponent, (float Km, float Open, double At)> _priced = new();
    /// <summary>What the wormhole each ship's drive is set to costs.</summary>
    private readonly Dictionary<WormholeDriveComponent, JumpQuote> _quotes = new();
    private const double PriceEvery = 5;

    /// <summary>What a drive is set to do costs this much, in kWh.</summary>
    private double Needed(WormholeDriveComponent drive)
    {
        if (!GateLinks.OnStation(drive))
        {
            if (TransitLanes.LaneAt(drive.Grid.Entity.Data.GetWorldTransform().Position) < 0)
                _quotes[drive] = _opener.Quote(drive);
            return _quotes.GetValueOrDefault(drive)?.TotalKwh ?? drive.NeededKwh;
        }
        var pick = _gates.Reachable(drive, _drives).FirstOrDefault(r => Label(r.Drive, r.Km) == drive.Destination);
        return pick.Drive == null ? 0 : new PowerPrice(Rules).ToOpenGate(pick.Km, Math.Max(drive.GateMetres, pick.Drive.GateMetres));
    }

    /// <summary>For a drive that has to stand by: the name of the one its ship uses.</summary>
    private readonly Dictionary<WormholeDriveComponent, string> _otherDrive = new();

    /// <summary>Which drive counts on each ship that has several. Looked over once a second.</summary>
    private void OneEach()
    {
        _otherDrive.Clear();
        if (!Rules.OneDrivePerShip)
            return;
        var left = _drives.Where(d => !GateLinks.OnStation(d)).ToList();
        while (left.Count > 1)
        {
            WormholeDriveComponent one = left[0];
            var parts = one.Grid.GetAllGridsInShip().Append(one.Grid.Entity).ToHashSet();
            List<WormholeDriveComponent> ship = left.Where(d => parts.Contains(d.Grid.Entity)).ToList();
            left.RemoveAll(ship.Contains);
            left.Remove(one);
            if (ship.Count < 2)
                continue;
            string? active = OneDrive.Active(ship.Select(d => new OneDrive.Candidate(d.GateId, d.Working, Holding(d) != null || _opener.Plotting(d) || d.Heat.Hot || d.CooldownLeft > 0, d.StoredKj)).ToList());
            if (ship.FirstOrDefault(d => d.GateId == active) is not { } used)
                continue;
            foreach (WormholeDriveComponent d in ship.Where(d => d != used))
                _otherDrive[d] = used.Name;
        }
    }

    private readonly Dictionary<WormholeDriveComponent, (string With, double SaidAt, bool Warned)> _cooling = new();

    /// <summary>Takes the heat of the last wormhole away with what coolant the ship has, or lets it run away.</summary>
    private void Cool(WormholeDriveComponent drive, double seconds)
    {
        Wormhole? gate = Holding(drive) is { IsGate: true, Standing: false } linked && (linked.Drive == drive || linked.Partner == drive) ? linked : null;
        if (gate != null && _upkeep.Resumes(drive, _now, () => _coolant.Holds(drive, Plan(drive), Rules, _now), () => 600 * 0.5 * new CoreHeat(Rules).HoldingGate(gate.Kilometres) * new CoreHeat(Rules).Load(2 * gate.Mouths.Max(m => m.Cycle.Radius)) * Thrift.Coolant))
            Tell(drive, $"{drive.Name} has coolant again and takes its half of the gate...");
        double running = HeatingBy(drive, out double load);
        if (running > 0)
            drive.Heat = drive.Heat with { Load = load };
        if (!drive.Heat.Hot && running <= 0)
        {
            if (_cooling.Remove(drive, out var last) && last.Warned)
                _news.ToAll(new News { Alarm = new AlarmNews(drive.GateId, drive.Entity.Data.GetWorldTransform().Position, null) });
            return;
        }
        if (!Rules.NeedsCooling(GateLinks.OnStation(drive)))
        {
            drive.Heat = default; // the rules have changed
            return;
        }
        var core = new CoreHeat(Rules);
        double wanted = core.Wanted(drive.Heat, seconds, running), taken = wanted > 0 ? _coolant.Take(drive, wanted, drive.Heat.Load, Plan(drive), Rules, _now, out string with) is var got ? got : 0 : Nothing(out with);
        bool was = drive.Heat.Overloading;
        drive.Heat = core.Step(drive.Heat, taken, seconds, out bool critical, running);
        if (!critical && gate != null && drive.Heat.Overloading && _upkeep.HandOver(gate, drive, _now))
        {
            // Out of coolant, and the other station has some: its core takes all of the heat from now on, and this one cools off by itself.
            drive.Heat = drive.Heat with { Climb = 0, Tripped = true };
            WormholeDriveComponent other = GateUpkeep.OtherOf(gate, drive);
            Tell(drive, $"Out of coolant: {other.Name} cools the gate alone now.");
            Tell(other, $"{drive.Name} is out of coolant: this drive cools the gate alone now.");
        }
        else if (!critical && GateLinks.OnStation(drive) && core.MustShut(drive.Heat))
        {
            // Nobody may be about for days: a gate that isn't cooled any more goes out by itself, and takes nobody's station with it.
            drive.Heat = drive.Heat with { Climb = 0, Tripped = true };
            if (Holding(drive) is { } dying)
                Close(dying, $"{drive.Name} ran out of coolant and shut itself down.");
            else
                Tell(drive, "Out of coolant: the core has shut itself down.");
            Log.Write($"{drive.Name} on {drive.Grid.DisplayName.EvaluateText()} ran out of coolant and shut itself down.");
        }
        var state = _cooling.GetValueOrDefault(drive);
        state.With = with;
        if (drive.Heat.Overloading && !was)
            Tell(drive, $"The core isn't being cooled! Critical in {core.Left(drive.Heat):0} s. {CoolantWanted(drive)}");
        else if (was && drive.Heat is { Hot: true, Overloading: false, Tripped: false } && !critical)
            Tell(drive, "Coolant is flowing again...");
        if (drive.Heat.Overloading && _now - state.SaidAt > 0.5)
        {
            (state.SaidAt, state.Warned) = (_now, true);
            _news.ToAll(new News { Alarm = new AlarmNews(drive.GateId, drive.Entity.Data.GetWorldTransform().Position, core.Left(drive.Heat)) { Sound = drive.Alarm } });
        }
        else if (state.Warned && !drive.Heat.Overloading)
        {
            state.Warned = false;
            _news.ToAll(new News { Alarm = new AlarmNews(drive.GateId, drive.Entity.Data.GetWorldTransform().Position, null) });
        }
        _cooling[drive] = state;
        if (!critical)
            return;
        Log.Write($"The core of {drive.Name} on {drive.Grid.DisplayName.EvaluateText()} went critical{(Rules.CriticalExplodes ? " and blew up" : " and shut down")}.");
        if (Holding(drive) is { } falling)
            Close(falling, "The core of its drive went critical: the wormhole falls shut.");
        if (Rules.CriticalExplodes)
            _blasts.Large(drive.Entity.Data.GetWorldTransform().Position, Rules.CriticalBlast);
        else
            Tell(drive, "The core went critical and has shut down.");
    }

    /// <summary>What an open wormhole goes on adding to its drive's core, in degrees a second; 0 while there is none.</summary>
    /// <param name="load">How much coolant each of them takes: by its width.</param>
    private double HeatingBy(WormholeDriveComponent drive, out double load)
    {
        load = 1;
        bool station = GateLinks.OnStation(drive);
        if (!Rules.NeedsCooling(station) || Holding(drive) is not { DarkSeconds: null } hole || hole.Drive != drive && hole.Partner != drive)
            return 0;
        var core = new CoreHeat(Rules.For(drive.Size));
        load = core.Load(2 * hole.Mouths.Max(m => m.Cycle.Radius));
        if (hole.IsGate)
        {
            load *= Thrift.Coolant;
            return core.HoldingGate(hole.Kilometres) * Thrift.Resting(Idle(hole)) * _upkeep.ShareOfHeat(hole, drive);
        }
        Mouth entrance = hole.Mouths[0];
        return entrance.Cycle.PhaseAt(entrance.Age(_now)) == MouthPhase.Open ? core.Holding(hole.Kilometres) : 0;
    }

    /// <summary>What cools a drive: as the server's rules have it, else as its panel does.</summary>
    private CoolantPlan Plan(WormholeDriveComponent drive) => CoolantPlan.For(Rules.Cooling, drive.Coolant, drive.BackupCoolant);

    private readonly Dictionary<WormholeDriveComponent, double> _lookedFor = new();

    /// <summary>A drive nobody has set up takes the first coolant there is aboard, and keeps to that.</summary>
    private void PickCoolant(WormholeDriveComponent drive)
    {
        if (drive.Coolant != null || !CoolantPlan.Chosen(Rules.Cooling) || !Rules.NeedsCooling(GateLinks.OnStation(drive)) || _lookedFor.TryGetValue(drive, out double at) && _now - at < 5)
            return;
        _lookedFor[drive] = _now;
        drive.Coolant = _coolant.Detect(drive, _now);
    }

    private static double Nothing(out string with)
    {
        with = "";
        return 0;
    }

    private string CoolantWanted(WormholeDriveComponent drive) => Plan(drive) switch
    {
        { Backup: not null } => "It needs ice in a container joined to the drive, or hydrogen in the tanks.",
        { First: CoolantKind.Ice } => "It needs ice in a container joined to the drive.",
        _ => "It needs hydrogen in the tanks.",
    };

    private string HeatLine(WormholeDriveComponent drive)
    {
        var core = new CoreHeat(Rules);
        string how = drive.Heat.Tripped ? "shut down, cooling off by itself"
            : core.Left(drive.Heat) is { } left ? $"NOT COOLED, critical in {left:0} s. {CoolantWanted(drive)}"
            : HeatingBy(drive, out _) is var running and > 0 ? $"the open wormhole adds {running:0.0}° a second, cooled with {With(drive)}"
            : $"cooling with {With(drive)}, {drive.Heat.Degrees / Rules.CoolingPerSecond:0} s left";
        return $"Core: {drive.Heat.Degrees:N0}° of {Rules.CriticalHeat:N0}°, {how}";
    }

    private string With(WormholeDriveComponent drive) => _cooling.GetValueOrDefault(drive).With is { Length: > 0 } with ? with : "coolant";

    private void UpdateDrive(WormholeDriveComponent drive, double seconds)
    {
        WormholeConfig rules = Rules.For(drive.Size);
        var power = new DrivePower(drive, rules);
        drive.CooldownLeft = (float)Math.Max(0, drive.CooldownLeft - seconds);
        PickCoolant(drive);
        Cool(drive, seconds);
        bool counts = _otherDrive.GetValueOrDefault(drive) == null;
        Wormhole? hole = Holding(drive);
        bool holds = hole is { IsGate: true } && (hole.Drive == drive || hole.Partner == drive);
        if (drive.Working && counts)
            power.Charge(holds ? _upkeep.Asks(hole!, drive, Drawn(hole!)) : 0);
        else
            drive.SetChargeRate(0); // switched off, broken, half built, or not the one that counts on this ship: it takes nothing

        if (drive.ShowGate)
        {
            drive.ShowGate = false;
            if (GateLinks.OnStation(drive))
            {
                (Vector3D centre, Vector3D axis) = _gates.Place(drive);
                _news.ToNear(centre, 1500, new News { Gate = new GateShown(drive.GateId, drive.Entity.Data.GetWorldTransform().Position, centre, axis, drive.GateMetres / 2, 30) });
            }
        }
        DriveOrder order = drive.Order;
        drive.Order = DriveOrder.None;
        if (order == DriveOrder.Open)
            Open(drive, power);
        else if (order == DriveOrder.OpenBackwards)
            OpenBackwards(drive, power);
        else if (order == DriveOrder.Close && hole != null)
            Close(hole, "Closed.");
        else if (order == DriveOrder.ChargeNow)
            ChargeNow(drive, power);
        else if (order == DriveOrder.TryAlarm)
            _news.ToNear(drive.Entity.Data.GetWorldTransform().Position, 400, new News { Alarm = new AlarmNews(drive.GateId, drive.Entity.Data.GetWorldTransform().Position, 20) { Sound = drive.Alarm } });
        else if (order != DriveOrder.None && order != DriveOrder.Close)
            Tell(drive, Rules.Debug ? Test(drive, order) : DebugOff);
        while (drive.Switched.TryDequeue(out var change))
            if (Rules.Debug && DebugRules.Set(Rules, change.Rule, change.On) is var changed && changed != Rules)
            {
                _config.Change(changed);
                Log.Write($"Debug: {change.Rule} switched {(change.On ? "on" : "off")} at {drive.Name}.");
            }
    }

    private const string DebugOff = "Debug is off in this server's config.json.";

    /// <summary>What the debug buttons do.</summary>
    private string Test(WormholeDriveComponent drive, DriveOrder order)
    {
        switch (order)
        {
            case DriveOrder.Block:
                return _escorts.Block(drive);
            case DriveOrder.Escorts:
                return _escorts.Call(drive);
            case DriveOrder.Heat:
                if (!Rules.NeedsCooling(GateLinks.OnStation(drive)))
                    return "This drive needs no cooling by the rules as they are.";
                drive.Heat = new HeatState(Math.Max(1, Math.Min(Rules.CriticalHeat * 0.6, drive.Heat.Degrees + Rules.HeatBase + Rules.HeatPer1000Km)));
                return $"The core is at {drive.Heat.Degrees:N0}° now...";
            case DriveOrder.Ice:
                (double ice, int boxes) = _coolant.StockIce(drive, 10_000);
                _coolant.Forget(drive);
                return boxes == 0 ? "No container touches the drive. Put one against any of its walls." : ice > 0 ? $"Put {ice:N0} ice in {Count(boxes, "container")}..." : "The container beside the drive is full, or doesn't take ice.";
            case DriveOrder.Hydrogen:
                (double litres, int tanks) = _coolant.StockHydrogen(drive);
                _coolant.Forget(drive);
                return tanks == 0 ? "This ship has no hydrogen tank." : $"Filled {Count(tanks, "hydrogen tank")}: {litres:N0} L...";
            case DriveOrder.Drain:
                _coolant.Drain(drive);
                return "No hydrogen or ice left for the drive...";
            default:
                return "";
        }
    }

    private static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number} {thing}s";

    /// <summary>For testing: full at once and free, without the wait after the last wormhole. Servers have it off unless their rules allow it.</summary>
    private void ChargeNow(WormholeDriveComponent drive, DrivePower power)
    {
        if (!Rules.Debug)
        {
            Tell(drive, DebugOff);
            return;
        }
        drive.NeededKwh = Needed(drive); // the distance may have been changed this very moment
        power.FillUp();
        (drive.CooldownLeft, drive.Heat) = (0, default);
        Tell(drive, $"Fully charged: {ShipOpener.Energy(power.OwnKwh)}.");
        Log.Write($"{drive.Name} charged at once ({ShipOpener.Energy(power.OwnKwh)}).");
    }

    /// <summary>A wormhole ahead of the ship with its back to it, so that flying straight on goes in from behind: the dark passage.</summary>
    private void OpenBackwards(WormholeDriveComponent drive, DrivePower power)
    {
        if (GateLinks.OnStation(drive))
            Tell(drive, "Only a ship's drive opens backwards. A gate has both sides already: fly round it.");
        else
        {
            if (!Rules.DarkPassage)
                Tell(drive, "This server has the dark passage off: nothing happens behind a wormhole.");
            Open(drive, power, backwards: true);
        }
    }

    private void Open(WormholeDriveComponent drive, DrivePower power, bool backwards = false)
    {
        string why;
        if (!drive.Working)
            why = "The drive isn't working (no power, damaged or turned off).";
        else if (_otherDrive.GetValueOrDefault(drive) is { } other)
            why = $"Only one drive works on a ship. {other} is the one in use.";
        else if (drive.Heat.Tripped)
            why = "The core has shut down and has to cool off by itself.";
        else if (drive.Heat.Hot)
            why = $"The core is still hot: {drive.Heat.Degrees:N0}°.";
        else if (Holding(drive) != null || _opener.Plotting(drive))
            why = "Already open.";
        else if (drive.Size == DriveSize.Station && !GateLinks.OnStation(drive))
            why = "This is a station drive. It only works on a station.";
        else if (GateLinks.OnStation(drive) && !GateLinks.CanGate(drive, Rules))
            why = "A station gate takes a station drive.";
        else if (drive.CooldownLeft > 0)
            why = $"Recharging the field: {drive.CooldownLeft:0} s.";
        else if (GateLinks.OnStation(drive))
            OpenGate(drive, power, out why);
        else if (_opener.TryPlot(drive, power, _now, backwards, () => Uncooled(drive), out why))
            why = backwards ? "Plotting the wormhole backwards..." : "Plotting the wormhole...";
        Tell(drive, why);
    }

    private const double OverrideWithin = 15;
    /// <summary>When each drive's pilot was told that there isn't enough coolant.</summary>
    private readonly Dictionary<WormholeDriveComponent, double> _warned = new();

    /// <summary>Says that the ship hasn't the coolant for its jump. Null if it has, or if its pilot was told a moment ago and wants to go all the same.</summary>
    private string? Uncooled(WormholeDriveComponent drive)
    {
        if (!Rules.CoolantWarning || !Rules.NeedsCooling(station: false))
            return null;
        JumpQuote quote = _opener.Quote(drive);
        double needs = quote.Heat.Degrees * quote.Heat.Load, has = _coolant.Holds(drive, Plan(drive), Rules, _now, refresh: true);
        if (has >= needs || _warned.Remove(drive, out double told) && _now - told < OverrideWithin)
            return null;
        _warned[drive] = _now;
        return $"NOT ENOUGH COOLANT: this jump takes {CoolantFor(drive, quote)}, and the ship has {Math.Floor(100 * has / needs):0}% of it. {(Rules.CriticalExplodes ? "The core will overheat and may blow up" : "The core will overheat and shut down")}. Open again within {OverrideWithin:0} s to go anyway.";
    }

    private string CoolantFor(WormholeDriveComponent drive, JumpQuote quote)
    {
        string Of(CoolantKind kind) => kind == CoolantKind.Ice ? $"{quote.Ice:N0} ice" : $"{quote.Hydrogen:N0} L of hydrogen";
        CoolantPlan plan = Plan(drive);
        return plan.Backup is { } backup ? $"{Of(plan.First)} or {Of(backup)}" : Of(plan.First);
    }

    private void OpenShipWormhole(Plot plot, JumpPath path)
    {
        var power = new DrivePower(plot.Drive, Rules.For(plot.Drive.Size));
        if (!plot.Drive.Working)
        {
            Tell(plot.Drive, "The drive stopped working: the wormhole wasn't opened.");
            return;
        }
        if (!power.TryTake(plot.Quote.TotalKwh))
        {
            Tell(plot.Drive, "Not enough charge any more: the wormhole wasn't opened.");
            return;
        }
        Wormhole hole = Stand(plot.Drive, path, plot.Radius, plot.Quote, plot.Drive.CloseBehind);
        if (Rules.NeedsCooling(station: false))
            plot.Drive.Heat = new CoreHeat(Rules.For(plot.Drive.Size)).Opened(path.Distance / 1000, 2 * plot.Radius);
        else
            plot.Drive.CooldownLeft = (float)Rules.CooldownSeconds;
        Tell(plot.Drive, $"Wormhole open for {plot.Quote.OpenSeconds:0} s{(hole.CloseBehind ? ", or until a ship is through" : "")}: {path.Distance / 1000:N0} km.");
        Log.Write($"Wormhole {hole.Id} opened {(plot.Ahead == plot.Forward ? "" : "backwards ")}by {plot.Drive.Name}: {path.Distance / 1000:0} km, {plot.Radius * 2:0} m wide, {plot.Quote.OpenSeconds:0} s, {ShipOpener.Energy(plot.Quote.TotalKwh)}.");
    }

    /// <summary>Stands a ship's wormhole: its entrance at once, its exit as soon as the rules have it.</summary>
    private Wormhole Stand(WormholeDriveComponent drive, JumpPath path, double radius, JumpQuote quote, bool closeBehind)
    {
        var hole = new Wormhole(_nextId++, drive, null, path.Distance / 1000) { Quote = quote, CloseBehind = closeBehind };
        Broadcast(hole.Add(_nextId++, path.Entrance, path.Direction, MouthCycle.Standard(radius, MouthCycle.ShipOpeningSeconds + quote.OpenSeconds, Seeds.Next(64)), MouthKind.Entrance, _now));
        Mouth exit = hole.Add(_nextId++, path.Exit, path.Direction, MouthCycle.Standard(radius, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Exit, _now);
        ShowOrWait(exit);
        AddBacks(hole);
        _holes.Add(hole);
        return hole;
    }

    private ExitCue Cue => new(MouthCycle.ShipOpeningSeconds, Rules.ExitSpareSeconds);

    /// <summary>An exit opens now, or when a ship nears it, as the rules have it.</summary>
    private void ShowOrWait(Mouth exit)
    {
        if (Rules.ExitOpensLate)
            exit.Wait();
        else
            Broadcast(exit);
    }

    /// <summary>The exit of a wormhole tears open: a ship is on its way to it.</summary>
    private void OpenExit(Mouth exit)
    {
        if (!exit.Waiting)
            return;
        exit.Open(_now);
        if (Rules.DarkPassage && exit.Hole.DarkSeconds == null)
            exit.AddBack();
        Broadcast(exit);
    }

    /// <summary>A ship begins to go in. Where the trip is too short for its exit to wait until the ship nears it, that begins to open now.</summary>
    private void Entering(Mouth mouth)
    {
        if (!mouth.Dark && !mouth.Hole.IsGate && mouth.Hole.Mouths.Count == 2 && Cue.AtOnce(Rules.TripSeconds(mouth.Hole.Kilometres)))
            OpenExit(mouth.Hole.OtherEnd(mouth));
    }

    /// <summary>Entrances that were to close behind the first ship through do, as soon as nobody else is on their way in.</summary>
    private void CloseBehind()
    {
        foreach (Wormhole hole in _holes.Where(h => h.Through && !_boarding.GoingIn(h.Mouths[0].Id)))
        {
            hole.Through = false;
            Shut(hole.Mouths[0]);
        }
    }

    /// <summary>Starts to close a mouth now, and gives back what was put by to hold it for longer.</summary>
    /// <param name="spared">Whether what was put by comes back: not where the wormhole was blown shut.</param>
    private void Shut(Mouth mouth, bool spared = true)
    {
        double age = mouth.Age(_now);
        if (mouth.Cycle.ClosesAt <= age)
            return;
        if (spared && mouth.Kind == MouthKind.Entrance && mouth.Hole is { Quote: { } quote, Drive: { } drive } && !drive.Entity.Gone())
        {
            new DrivePower(drive, Rules.For(drive.Size)).Return(quote.Unused(age - mouth.Cycle.OpeningSeconds));
            drive.Changed = true;
        }
        mouth.Cycle.CloseAt(age);
        _news.ToAll(new News { Closing = new MouthClosing(mouth.Id, mouth.Cycle.ClosesAt) });
    }

    /// <summary>What opening a gate does to the cores of its two drives: half of this to each.</summary>
    private HeatState OpenedGate(double km, double metres)
    {
        HeatState heat = new CoreHeat(Rules).Opened(km, metres);
        return heat with { Load = heat.Load * Thrift.Coolant };
    }

    /// <summary>An hour of a gate's coolant, of either kind alone: the share of the whole that one end carries.</summary>
    private (double Ice, double Hydrogen) HourOf(double km, double metres, double share)
    {
        var core = new CoreHeat(Rules);
        double degrees = 3600 * share * core.HoldingGate(km) * core.Load(metres) * Thrift.Coolant;
        return (degrees * Rules.IcePerDegree, degrees * Rules.HydrogenPerDegree);
    }

    /// <summary>Says that the two stations together haven't the coolant to open a gate and hold it for a while. Null if they have, or if its builder was told a moment ago and wants it all the same.</summary>
    private string? UncooledGate(WormholeDriveComponent drive, WormholeDriveComponent partner, double km)
    {
        if (!Rules.CoolantWarning || !Rules.NeedsCooling(station: true))
            return null;
        double metres = Math.Max(drive.GateMetres, partner.GateMetres);
        HeatState heat = OpenedGate(km, metres);
        var core = new CoreHeat(Rules);
        double while1 = 600 * core.HoldingGate(km) * heat.Load; // ten minutes of it
        double has = _coolant.Holds(drive, Plan(drive), Rules, _now, refresh: true) + _coolant.Holds(partner, Plan(partner), Rules, _now, refresh: true);
        if (has >= heat.Degrees * heat.Load + while1 || _warned.Remove(drive, out double told) && _now - told < OverrideWithin)
            return null;
        _warned[drive] = _now;
        return $"NOT ENOUGH COOLANT at the two stations together to open this gate and hold it. {(Rules.GateFailsafe ? "It will soon shut itself down" : "The core will overheat")}. Open again within {OverrideWithin:0} s to go anyway.";
    }

    private void OpenGate(WormholeDriveComponent drive, DrivePower power, out string why)
    {
        var target = _gates.Reachable(drive, _drives).FirstOrDefault(r => Label(r.Drive, r.Km) == drive.Destination);
        if (target.Drive == null)
        {
            why = string.IsNullOrEmpty(drive.Destination) ? "Pick a station to link to." : "That station can't be reached any more.";
            return;
        }
        if (!_gates.TryPlan(drive, target.Drive, target.Km, _now, out var a, out var b, out why))
            return;
        double cost = new PowerPrice(Rules).ToOpenGate(target.Km, Math.Max(drive.GateMetres, target.Drive.GateMetres));
        double has = power.AvailableKwh + new DrivePower(target.Drive, Rules.For(target.Drive.Size)).AvailableKwh;
        if (has >= cost && UncooledGate(drive, target.Drive, target.Km) is { } warning)
        {
            why = warning;
            return;
        }
        if (!_upkeep.PayToOpen(drive, target.Drive, cost, out has))
        {
            why = $"Not enough charge: it takes {ShipOpener.Energy(cost)}, and the two stations together have {ShipOpener.Energy(has)}.";
            return;
        }
        Link(drive, target.Drive, target.Km, a, b);
        if (Rules.NeedsCooling(station: true))
        {
            HeatState heat = OpenedGate(target.Km, Math.Max(drive.GateMetres, target.Drive.GateMetres));
            drive.Heat = target.Drive.Heat = heat with { Degrees = heat.Degrees / 2 };
        }
        else
            drive.CooldownLeft = (float)Rules.CooldownSeconds;
        why = $"Linked to {target.Drive.Name}.";
    }

    /// <summary>Stands a prebuilt station gate with no drive: two gate mouths that never close by themselves.</summary>
    private long OpenStandingGate(Vector3D aCentre, Vector3D aAxis, Vector3D bCentre, Vector3D bAxis, double radius, double km)
    {
        var hole = new Wormhole(_nextId++, null, null, km) { Standing = true };
        Broadcast(hole.Add(_nextId++, aCentre, aAxis, MouthCycle.Standard(radius, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Gate, _now));
        Broadcast(hole.Add(_nextId++, bCentre, bAxis, MouthCycle.Standard(radius, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Gate, _now));
        AddBacks(hole);
        _holes.Add(hole);
        return hole.Id;
    }

    private double HoldOf(double km, WormholeDriveComponent a, WormholeDriveComponent b) => new PowerPrice(Rules).ToHoldGate(km, Math.Max(a.GateMetres, b.GateMetres));

    /// <summary>What a gate between players' stations draws at each end now: less while nobody uses it, where the rules have it so.</summary>
    private double Drawn(Wormhole gate) => gate.HoldKw * Thrift.Resting(Idle(gate));

    private GateThrift Thrift => new(Rules);

    private bool Idle(Wormhole gate) => gate.IsGate && Thrift.Idle(_now - gate.UsedAt);

    /// <summary>A gate is carried by its two drives together. It goes out when neither works, or both together can't give what it takes.</summary>
    private void Carry(Wormhole gate, double seconds)
    {
        WormholeDriveComponent a = gate.Drive!, b = gate.Partner!;
        if (a.Entity.Gone() || b.Entity.Gone())
            return; // (FindDrives sees to that)
        if (!GateLinks.OnStation(a) || !GateLinks.OnStation(b))
            Close(gate, "The gate collapsed: one of its drives is no longer on a station.");
        else if (!a.Working && !b.Working)
            Close(gate, "The gate collapsed: neither of its drives works.");
        else if (Rules.NeedsCooling(station: true) && !GateUpkeep.AnyCoreRuns(gate))
            Close(gate, "The gate collapsed: one station is out of coolant, and the drive on the other has stopped.");
        else if (!_upkeep.Pay(gate, Drawn(gate), seconds, _now))
            Close(gate, "The gate collapsed: its two stations together haven't the power for it.");
    }

    /// <summary>A gate between two stations that no longer share their drives (someone left the faction, a block was made private) is closed, after a while in which that may be mended.</summary>
    private void CloseUnshared()
    {
        foreach (Wormhole gate in _holes.Where(h => h is { IsGate: true, Standing: false, Closing: false }).ToList())
        {
            if (_gates.StillShared(gate.Drive!, gate.Partner!))
                gate.UnsharedSince = null;
            else if (_now - (gate.UnsharedSince ??= _now) > 30)
                Close(gate, "The gate was closed: its two stations are no longer shared with each other.");
        }
    }

    /// <summary>Keeps in mind when each gate was last in use: someone in its tunnel, or on their way in or out.</summary>
    private void WatchUse()
    {
        foreach (Wormhole gate in _holes.Where(h => h is { IsGate: true, Standing: false }))
            if (gate.Riding > 0 || _boarding.Any(gate))
                gate.UsedAt = _now;
    }

    /// <summary>Opens a gate between two station drives, paid for or restored.</summary>
    /// <param name="again">It stood before the world was loaded, and opens again.</param>
    internal void Link(WormholeDriveComponent a, WormholeDriveComponent b, double km, (Vector3D Centre, Vector3D Axis) atA, (Vector3D Centre, Vector3D Axis) atB, bool again = false)
    {
        var hole = new Wormhole(_nextId++, a, b, km) { HoldKw = HoldOf(km, a, b), UsedAt = _now, Again = again };
        Broadcast(hole.Add(_nextId++, atA.Centre, atA.Axis, MouthCycle.Standard(a.GateMetres / 2, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Gate, _now));
        Broadcast(hole.Add(_nextId++, atB.Centre, atB.Axis, MouthCycle.Standard(b.GateMetres / 2, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Gate, _now));
        AddBacks(hole);
        _holes.Add(hole);
        _upkeep.Forget(a);
        _upkeep.Forget(b);
        (a.GateOpen, a.PartnerId, b.GateOpen, b.PartnerId) = (true, b.GateId, true, a.GateId);
        Log.Write($"Gate {hole.Id} between {a.Name} and {b.Name}: {km:0} km, drawing {hole.HoldKw / 1000:0.0} MW, shared by both.");
    }

    private void Close(Wormhole hole, string why, bool spared = true)
    {
        if (hole.Closing)
            return;
        hole.Closing = true;
        // The way out stays for whoever is still inside: it shuts behind the last of them (CloseFinished).
        bool awaited = !hole.IsGate && (hole.Riding > 0 || _boarding.Any(hole));
        foreach (Mouth mouth in hole.Mouths)
            if (awaited && mouth.Kind == MouthKind.Exit)
                continue;
            else if (mouth.Waiting)
                mouth.CallOff();
            else
                Shut(mouth, spared);
        foreach (WormholeDriveComponent drive in new[] { hole.Drive, hole.Partner }.OfType<WormholeDriveComponent>())
        {
            (drive.GateOpen, drive.PartnerId) = (false, "");
            if (!drive.Entity.Gone())
                Tell(drive, why);
        }
    }

    /// <summary>
    /// Something has broken it: everyone riding is dropped where they had got to, out in open space, and the wormhole (and any
    /// that shares an opening with it) collapses. If its generator is intact it builds itself again after a short wait.
    /// </summary>
    private void Collapse(Wormhole broken, string why)
    {
        foreach (Wormhole hole in _holes.Where(h => (h == broken || h.Mouths.Any(m => broken.Mouths.Any(o => o.Id == m.Id))) && !h.Closing).Distinct().ToList())
        {
            _trips.LoseInSpace(hole, _now);
            if (Rules.WarheadsRebuild && !hole.DarkSeconds.HasValue && hole.Mouths.Count >= 2)
            {
                Mouth a = hole.Mouths[0], b = hole.Mouths[1];
                if (hole.Standing)
                    _stationGates.Collapsed(hole.Id, _now);
                else if (hole.Drive is { } drive && !drive.Entity.Gone())
                    _rebuilding.Add((_now + Rules.RebuildSeconds, JumpPath.Between(a.Door.Centre, b.Door.Centre), a.Cycle.Radius, hole.Quote ?? JumpQuote.For(Rules, hole.Kilometres, 2 * a.Cycle.Radius, 0), hole.CloseBehind, drive));
            }
            Close(hole, why, spared: false);
        }
    }

    /// <summary>Builds ship wormholes again that a warhead collapsed, once their wait is up and their drive is still there.</summary>
    private void Rebuild(double now)
    {
        foreach (var r in _rebuilding.Where(r => r.At <= now).ToList())
        {
            _rebuilding.Remove(r);
            if (r.Drive.Entity.Gone() || Holding(r.Drive) != null || _opener.Plotting(r.Drive))
                continue; // (its drive has gone, or has opened another meanwhile)
            if (!Apart.Clear(r.Path.Entrance, r.Radius, Standing()) || !Apart.Clear(r.Path.Exit, r.Radius, Standing()))
            {
                Tell(r.Drive, "The wormhole can't build itself again: another stands in its place now.");
                continue;
            }
            // (It was paid for once, so it stands again for nothing; and nothing of that comes back.)
            Wormhole hole = Stand(r.Drive, r.Path, r.Radius, r.Quote with { HoldKwh = 0 }, r.CloseBehind);
            Log.Write($"Wormhole {hole.Id} built itself again after a warhead: {hole.Kilometres:N0} km.");
        }
    }

    /// <summary>An exit stays open while anyone is still on the way to it; a wormhole goes away once all its mouths have shut.</summary>
    private void CloseFinished(double now)
    {
        foreach (Wormhole hole in _holes.ToList())
        {
            // A dark way is its own party's alone: its exit shuts once they are out, though the back they went in by stays (a
            // station gate's never closes), so it goes by its exit alone.
            bool dark = hole.DarkSeconds != null && hole.Mouths.Count == 2;
            if (!hole.IsGate && hole.Mouths.Count == 2 && hole.Riding == 0)
            {
                Mouth entrance = hole.Mouths[0], exit = hole.Mouths[1];
                bool done = dark || entrance.Cycle.PhaseAt(entrance.Age(now)) == MouthPhase.Closed;
                if (done && exit.Waiting)
                    exit.CallOff();
                else if (done && double.IsPositiveInfinity(exit.Cycle.ClosesAt))
                {
                    exit.Cycle.CloseAt(exit.Age(now) + ShipExitLinger);
                    _news.ToAll(new News { Closing = new MouthClosing(exit.Id, exit.Cycle.ClosesAt) });
                }
            }
            bool gone = dark ? hole.Mouths[1].Cycle.PhaseAt(hole.Mouths[1].Age(now)) == MouthPhase.Closed : hole.Closed(now);
            if (gone && hole.Riding == 0)
                _holes.Remove(hole);
        }
    }

    /// <summary>A ship's stern is through an entrance: it goes into its lane.</summary>
    private void TakeIn(Mouth mouth, Travellers boarded, Dampeners? dampers)
    {
        if (mouth.Dark)
        {
            if (Beyond(mouth) is not { } into)
            {
                dampers?.Release();
                return; // nowhere to send them: it stays a hole in space that does nothing from behind
            }
            mouth = into.Mouths[0];
        }
        // Looked over again: someone may have got in, docked or let go since it was first seen coming.
        Travellers group = Travellers.Gather(_session, boarded.Root, _boarding.Besides(boarded));
        string why = "";
        if (!group.HasStatic && (group.Grids.Any() || Rules.PeopleAlone) && _trips.Start(group, mouth, group.Measure(mouth.Door.Axis), dampers, _now, out why))
        {
            mouth.Hole.Through |= mouth.Hole.CloseBehind && group.Grids.Any(); // (a ship, not someone on a jetpack)
            return;
        }
        dampers?.Release();
        // Not taken after all: those aboard must not go on seeing a tunnel.
        _news.ToPeople(group.People, new News { Boarding = new BoardingNews(mouth.Id, 0, On: false) });
        if (why.Length > 0)
            TurnAway(group, why);
    }

    /// <summary>The wormhole shut on a ship: what is inside goes the whole way as it is, and comes out as a wreck.</summary>
    private void TakeInWreck(Mouth mouth, Travellers rest)
    {
        if (mouth.Dark)
        {
            if (Beyond(mouth) is not { } into)
                return;
            mouth = into.Mouths[0];
        }
        if (_trips.Start(rest, mouth, rest.Measure(mouth.Door.Axis), null, _now, out string why, wreck: true))
            return;
        _news.ToPeople(rest.People, new News { Boarding = new BoardingNews(mouth.Id, 0, On: false) });
        if (why.Length > 0)
            TurnAway(rest, why);
    }

    /// <summary>Every mouth of a wormhole gets a back that leads into the dark, if the rules allow the dark passage.</summary>
    private void AddBacks(Wormhole hole)
    {
        if (Rules.DarkPassage)
            foreach (Mouth mouth in hole.Mouths.Where(m => !m.Waiting)) // (one that opens later gets its own then)
                mouth.AddBack();
    }

    /// <summary>
    /// Where the back of a mouth leads, rolled afresh for every party that goes in (NegativeExits says where): nobody can follow
    /// anyone through a back, only ride along on the same grid. It always ends at a mouth of its own, which shuts behind them.
    /// </summary>
    private Wormhole? Beyond(Mouth back)
    {
        if (_negative.For(back, _holes, Rules, _planets.All(_now).ToList(), Standing()) is not { } way)
        {
            Log.Write($"The back of wormhole {back.Hole.Id} found nowhere clear to lead to.");
            return null;
        }
        double km = (way.Spot - back.Door.Centre).Length() / 1000, usual = Rules.TripSeconds(back.Hole.Kilometres);
        double seconds = Math.Max(usual * Rules.DarkTimeFactor, Cue.Lead); // (never so short that its exit couldn't have formed by the end of it)
        Wormhole hole = Wormhole.Beneath(_nextId++, back.Hole, back, km, seconds);
        ShowOrWait(hole.Add(_nextId++, way.Spot, way.Axis, MouthCycle.Standard(back.Cycle.Radius, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Exit, _now));
        _holes.Add(hole);
        WormholeDrive.WormholePlugin.Say($"Into the back of wormhole {back.Hole.Id}: out {way.Where}, {km:N0} km, {seconds:0} s.");
        return hole;
    }

    /// <summary>A trip goes on that a save caught: its wormhole stands again, shut behind it and open at the far end.</summary>
    private (Mouth Entrance, Mouth Exit) Reopen(TripNote note, TripEnd end)
    {
        var hole = Wormhole.Restored(_nextId++, note.Kilometres, note.Dark ? note.Seconds : null);
        Mouth entrance = hole.Add(_nextId++, note.Entrance, end.Axis, MouthCycle.Standard(note.Radius, 1, 0), MouthKind.Entrance, _now - 1000);
        Mouth exit = hole.Add(_nextId++, end.Exit, end.Axis, MouthCycle.Standard(note.Radius, double.PositiveInfinity, Seeds.Next(64)), MouthKind.Exit, _now);
        ShowOrWait(exit);
        _holes.Add(hole);
        return (entrance, exit);
    }

    private void TurnAway(Travellers group, string why) =>
        _news.ToPeople(group.People, new News { Notice = new Notice("Wormhole", why, Tone.Refused) });

    /// <summary>A player's game finds itself in a lane without knowing why (it rejoined, or came back to life aboard): tells it of the trip there.</summary>
    public void TellRide(ClientId client, int lane)
    {
        if (_trips.RideIn(lane, _now, group => _news.Aboard(client, group.People)) is { } ride)
            _news.To(client, new News { Ride = ride });
    }

    /// <summary>A player's game started: it gets every open mouth, and its own trip if it is on one.</summary>
    public void Greet(ClientId client, int newsVersion)
    {
        if (newsVersion != News.Version)
            Log.Write($"Player {client.Id} runs a different version of WormholeDrive (news {newsVersion}, server {News.Version}): wormholes may look wrong for them.");
        _news.To(client, new News { Rules = new RulesNews(Rules.ReplaceFastTravel) { Recipes = Rules.Recipes, Untouched = true, Web = TunnelRoute.Web(Rules.TunnelWeb, (float)Rules.TunnelWebDensity), Style = Rules.TunnelStyle } });
        if (!PluginPaths.DedicatedServer && _config.Wrong is { } problem)
            _news.To(client, new News { Notice = new Notice("WormholeDrive", problem, Tone.Refused) });
        foreach (Mouth mouth in _holes.SelectMany(h => h.Mouths).Where(m => !m.Dark && !m.Waiting && m.Cycle.PhaseAt(m.Age(_now)) != MouthPhase.Closed))
            _news.To(client, new News { Mouth = mouth.News(_now) });
        // A player rejoining mid-tunnel gets their ride back at once, not only once their camera has drifted back into the lane.
        if (_trips.RideFor(_now, group => _news.Aboard(client, group.People)) is { } ride)
            _news.To(client, new News { Ride = ride });
    }

    private void Broadcast(Mouth mouth) => _news.ToAll(new News { Mouth = mouth.News(_now) });

    internal Wormhole? Holding(WormholeDriveComponent drive) =>
        _holes.FirstOrDefault(h => h.DarkSeconds == null && (h.Drive == drive || h.Partner == drive || h.IsGate && h.Drive != null && h.Partner != null && (h.Drive.GateId == drive.GateId || h.Partner.GateId == drive.GateId))
            && !h.Closing && !h.Closed(_now) && h.Mouths.Any(m => double.IsPositiveInfinity(m.Cycle.ClosesAt) || m.Cycle.PhaseAt(m.Age(_now)) <= MouthPhase.Open));

    /// <summary>Tells whoever uses the drive: in its panel, and on screen for the players aboard.</summary>
    private void Tell(WormholeDriveComponent drive, string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        _lastWord[drive] = message;
        drive.Changed = true;
        if (drive.Entity.Gone())
            return;
        var aboard = Travellers.Gather(_session, drive.Grid.Entity).People;
        bool refused = !message.EndsWith("...", StringComparison.Ordinal) && !message.StartsWith("Wormhole open", StringComparison.Ordinal) && !message.StartsWith("Linked", StringComparison.Ordinal) && !message.StartsWith("Fully charged", StringComparison.Ordinal) && !message.StartsWith("Escorts sent", StringComparison.Ordinal);
        _news.ToPeople(aboard, new News { Notice = new Notice(drive.Name, message, refused ? Tone.Refused : Tone.Info) });
    }

    public PanelView Panel(WormholeDriveComponent drive) => _panels.GetValueOrDefault(drive) ?? PanelView.Waiting;

    private PanelView BuildPanel(WormholeDriveComponent drive)
    {
        WormholeConfig rules = Rules.For(drive.Size);
        var power = new DrivePower(drive, rules);
        bool station = GateLinks.OnStation(drive);
        Wormhole? hole = Holding(drive);
        var text = new StringBuilder();
        text.Append($"Charge: {ShipOpener.Energy(power.OwnKwh)} of {ShipOpener.Energy(power.CapacityKj / PowerPrice.KilojoulesPerKwh)}");
        if (Rules.DrainBatteries && power.BatteryKwh > 0.5)
            text.Append($" (+ {ShipOpener.Energy(power.BatteryKwh)} in batteries)");
        text.AppendLine();
        if (Rules.NeedsCooling(station) && drive.Watched)
        {
            var aboard = _coolant.Aboard(drive, _now, Rules.PanelCheckSeconds);
            text.AppendLine($"Available coolant: {aboard.Ice:N0} kg ice / {aboard.Hydrogen:N0} L hydrogen");
        }
        string[] destinations = [];
        if (station)
        {
            var reachable = _gates.Reachable(drive, _drives).OrderBy(r => r.Km).ToList();
            destinations = reachable.Select(r => Label(r.Drive, r.Km)).ToArray();
            if (hole is { IsGate: true })
            {
                WormholeDriveComponent other = hole.Drive == drive ? hole.Partner! : hole.Drive!;
                text.AppendLine($"Linked to {other.Name}, {hole.Kilometres:N0} km. Holding it open draws {Drawn(hole) / 1000:0.0} MW{(Idle(hole) ? $" while nobody uses it ({hole.HoldKw / 1000:0.0} MW in use)" : "")}, {_upkeep.Asks(hole, drive, Drawn(hole)) / 1000:0.0} MW of it from here.");
                if (!other.Working)
                    text.AppendLine($"{other.Name} isn't working: this drive carries the gate alone.");
                else if (_upkeep.Resting(other))
                    text.AppendLine($"{other.Name} is out of coolant: this drive cools the gate alone.");
                if (_upkeep.Resting(drive))
                    text.AppendLine($"Out of coolant here: {other.Name} cools the gate alone until there is some.");
            }
            else if (reachable.Count == 0)
                text.AppendLine($"No other station drive you share within {Rules.StationMaxKm:N0} km.");
            else if (reachable.FirstOrDefault(r => Label(r.Drive, r.Km) == drive.Destination) is { Drive: not null } pick)
            {
                double size = Math.Max(drive.GateMetres, pick.Drive.GateMetres);
                var price = new PowerPrice(Rules);
                text.AppendLine($"Opening costs {ShipOpener.Energy(price.ToOpenGate(pick.Km, size))}, then {price.ToHoldGate(pick.Km, size) / 1000:0.0} MW, half of it from each station.");
            }
            else
                text.AppendLine("Pick a station to link to.");
        }
        else
        {
            double km = Math.Clamp(drive.JumpKm, rules.ShipMinKm, rules.ShipMaxKm);
            text.AppendLine($"Jump {km:N0} km, about {Rules.TripSeconds(km):0} s inside.");
            if (_quotes.GetValueOrDefault(drive) is { } quote)
            {
                text.AppendLine($"A wormhole {quote.Metres:0} m wide for this ship: {ShipOpener.Energy(quote.OpenKwh)} to open + {ShipOpener.Energy(quote.HoldKwh)} to hold for {quote.OpenSeconds:0} s = {ShipOpener.Energy(quote.TotalKwh)}.");
                if (quote.Heat.Hot)
                    text.AppendLine($"Cooling it: {CoolantFor(drive, quote)}. This ship has {Math.Min(999, Math.Floor(100 * _coolant.Holds(drive, Plan(drive), Rules, _now, roughly: !drive.Watched) / Math.Max(1e-6, quote.Heat.Degrees * quote.Heat.Load))):0}% of that.{(CoolantPlan.Chosen(Rules.Cooling) ? "" : " (This server allows nothing else.)")}");
            }
            if (hole != null)
                text.AppendLine("Wormhole open.");
        }
        if (_otherDrive.GetValueOrDefault(drive) is { } used)
            text.AppendLine($"Standing by: only one drive works on a ship, and {used} is the one in use.");
        if (drive.Heat.Hot || HeatingBy(drive, out _) > 0)
            text.AppendLine(HeatLine(drive));
        if (drive.CooldownLeft > 0)
            text.AppendLine($"Field recharging: {drive.CooldownLeft:0} s.");
        if (_lastWord.TryGetValue(drive, out string? word))
            text.Append(word);
        bool busy = hole != null || _opener.Plotting(drive);
        return new PanelView(text.ToString().TrimEnd(), station, (float)rules.ShipMaxKm, (float)Rules.GateMaxMetres,
            drive.Working && !busy && drive.CooldownLeft <= 0 && !drive.Heat.Hot && _otherDrive.GetValueOrDefault(drive) == null, hole != null, Rules, destinations)
        {
            NeedsFor = NeedsOf(drive, power, hole, out List<Need> needs), Needs = needs,
        };
    }

    /// <summary>For how many hours the coolant of both stations keeps a gate, one taking over as the other runs out.</summary>
    private double Together(WormholeDriveComponent a, WormholeDriveComponent b, double km, double metres, double share)
    {
        (double, double) whole = HourOf(km, metres, share);
        double Alone(WormholeDriveComponent drive) => Need.Hours(Plan(drive), whole, _coolant.Aboard(drive, _now, a.Watched ? Rules.PanelCheckSeconds : 10));
        return SharedLoad.Hours(Alone(a), Alone(b));
    }

    /// <summary>What a drive needs for what it is set to, or is doing, and what there is: the details beside its panel.</summary>
    /// <returns>What they are about; empty with none.</returns>
    private string NeedsOf(WormholeDriveComponent drive, DrivePower power, Wormhole? hole, out List<Need> needs)
    {
        needs = [];
        bool station = GateLinks.OnStation(drive), cooled = Rules.NeedsCooling(station);
        var core = new CoreHeat(Rules.For(drive.Size));
        CoolantPlan plan = Plan(drive);
        (double Ice, double Hydrogen) aboard = cooled ? _coolant.Aboard(drive, _now, drive.Watched ? Rules.PanelCheckSeconds : 10) : default;
        (double, double) Amounts(double degrees) => (degrees * Rules.IcePerDegree, degrees * Rules.HydrogenPerDegree);

        if (hole is { IsGate: true })
        {
            bool idle = Idle(hole);
            WormholeDriveComponent other = GateUpkeep.OtherOf(hole, hole.Partner == drive ? drive : hole.Drive!);
            double here = _upkeep.Asks(hole, drive, Drawn(hole)), both = power.OwnKwh + other.StoredKj / PowerPrice.KilojoulesPerKwh; // (what the two hold is what it would go on with)
            needs.Add(new Need($"Power: {here / 1000:0.0} MW from here of {Drawn(hole) / 1000:0.0} MW{(idle ? ", idle" : "")}, {ShipOpener.Energy(power.OwnKwh)} in reserve",
                both * 60 < Drawn(hole) ? NeedLevel.Short : both * 12 < Drawn(hole) || power.OwnKwh * 60 < here ? NeedLevel.Tight : NeedLevel.Fine));
            if (cooled)
            {
                double metres = 2 * hole.Mouths.Max(m => m.Cycle.Radius), together = Together(drive, other, hole.Kilometres, metres, Thrift.Resting(idle));
                needs.Add(Need.Lasting(plan, HourOf(hole.Kilometres, metres, Thrift.Resting(idle) * Math.Max(0.5, _upkeep.ShareOfHeat(hole, drive))), aboard, together));
                needs.Add(Need.LastingTogether(together));
            }
            return "This gate, for as long as it stands";
        }
        if (drive.Heat.Hot)
        {
            double running = HeatingBy(drive, out _), left = hole?.Mouths[0] is { } entrance ? entrance.Cycle.ClosesAt - entrance.Age(_now) : 0;
            needs.AddRange(Need.Coolant(plan, Amounts(CoreHeat.ToCome(drive.Heat, running, left) * drive.Heat.Load), aboard, drive.Heat.Tripped ? "(it cools off by itself)" : "to cool it down"));
            return running > 0 ? "The open wormhole" : "Cooling down";
        }
        if (station)
        {
            if (_gates.Reachable(drive, _drives).FirstOrDefault(r => Label(r.Drive, r.Km) == drive.Destination) is not { Drive: { } to, Km: var far })
                return "";
            double metres = Math.Max(drive.GateMetres, to.GateMetres);
            var price = new PowerPrice(Rules);
            needs.Add(Need.PowerOfBoth(price.ToOpenGate(far, metres), power.AvailableKwh, new DrivePower(to, Rules.For(to.Size)).AvailableKwh));
            needs.Add(new Need($"Then {price.ToHoldGate(far, metres) / 2000:0.0} MW from each station, all the time"));
            if (cooled)
            {
                double together = Together(drive, to, far, metres, 1);
                needs.Add(Need.Lasting(plan, HourOf(far, metres, 0.5), aboard, together));
                needs.Add(Need.LastingTogether(together));
            }
            return $"Needed for this gate ({far:N0} km, {metres:0} m)";
        }
        if (_quotes.GetValueOrDefault(drive) is not { } quote)
            return "";
        needs.Add(Need.Power(quote.TotalKwh, power.OwnKwh, power.BatteryKwh));
        if (quote.Heat.Hot)
            needs.AddRange(Need.Coolant(plan, Amounts(quote.Heat.Degrees * quote.Heat.Load), aboard, "to cool it fully"));
        return $"Needed for this jump ({quote.Kilometres:N0} km, {quote.Metres:0} m wide, {quote.OpenSeconds:0} s open)";
    }

    internal static string Label(WormholeDriveComponent drive, double km) => $"{drive.Name} on {drive.Grid.DisplayName.EvaluateText()} ({km:N0} km)";
}
