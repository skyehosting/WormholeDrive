using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Runs every trip. Going in moves the travellers to their own lane, far from everything, where they wait while the tunnel
/// plays and the clock counts their way along the path; coming out moves them to the exit (or, if they steered, to where
/// they had got to) and sets them flying as fast as they went in. Their gyros and dampeners are off all the while. Two moves in all, the way the game's own fast travel works,
/// so nothing ever has to fly faster than the game allows.
/// </summary>
internal sealed class TripRunner(Session session, Func<WormholeConfig> config, ServerNews news, MouthWatch watch, TripJournal journal, Untouched untouched, TeleportMarks marks, Dropouts drops)
{
    private const float SteerThreshold = 0.2f;
    private const float CoastBreak = 0.03f;
    private const double StuckSeconds = 45; // a trip that can't find room is forced out
    private const double Settled = 1; // a ship that went in askew begins to turn so long after it went in, and faces forward so long before it comes out
    private const double PreloadAhead = 6, StrandedCheckEvery = 5;

    private readonly List<Trip> _trips = new();
    private readonly List<DockReport> _dockChecks = new();
    private readonly List<Coasting> _coasting = new();
    private readonly List<Emerging> _emerging = new();
    private readonly DarkPassage _dark = new(session, news);
    private readonly Random _chance = new();
    private readonly Floaters _floaters = new(news);
    /// <summary>Those just out, kept on their feet for a moment longer.</summary>
    private readonly List<(Crew Crew, long Trip, double Until)> _landing = new();
    /// <summary>People out of the game who came out afloat aboard: still braking against their ship until their player is back.</summary>
    private readonly HashSet<Entity> _carried = new();
    private double _carriedAt;
    private const double SeekSeconds = 2.5; // so long room is looked for before an opening forms there; then they are out at once
    private const double ClearFirst = 8, TellFirst = 1.2; // seconds before a ship comes out: nobody goes in there any more, and everyone is told
    private readonly TransitLanes _lanes = new(journal.NextLane);
    private readonly LaneCheck _laneCheck = new(session, marks);
    private readonly WorldAreas _areas = new(session);
    /// <summary>Lanes something stood in when they were taken: those in them pass through it (TransitLanes.PassageOf).</summary>
    private readonly HashSet<int> _blocked = new();
    private bool _spawnsPrevented;
    private readonly List<(Landing Landing, double Until)> _releasing = new();
    private readonly HashSet<int> _unknownLanes = new();
    private readonly ExitQueue _exits = new();
    private long _nextId = 1;

    /// <summary>Opens the wormhole of a saved trip again: its entrance, long shut, and its exit.</summary>
    public Func<TripNote, TripEnd, (Mouth Entrance, Mouth Exit)>? Reopen { get; set; }
    /// <summary>An opening begins to form for one party alone, whose tunnel was shut: where, the way they come out, its radius, and in how many seconds. Null: none can stand there.</summary>
    public Func<Wormhole, Vector3D, Vector3D, double, double, Mouth?>? OpenOut { get; set; }
    /// <summary>Says whether a ship is on its way in through a mouth: at a station gate nobody comes out meanwhile.</summary>
    public Func<long, bool> GoingIn { get; set; } = _ => false;
    /// <summary>What a ship just out is slowed to, in m/s; 0: it goes on as it came.</summary>
    public Func<Trip, double> SlowTo { get; set; } = _ => 0;
    /// <summary>Whether somebody aboard plays with an older version, whose game expects to come out through the middle of the exit.</summary>
    public Func<Travellers, bool> OlderAboard { get; set; } = _ => false;
    /// <summary>The first ship on its way to an exit that isn't open yet is near enough to it.</summary>
    public event Action<Mouth>? Nearing;
    /// <summary>A ship has come out of the exit of its wormhole: not one that steered out or was dropped.</summary>
    public event Action<Trip>? CameOut;
    /// <summary>A ship is out of its tunnel here, at the exit or wherever else.</summary>
    public event Action<Trip, Vector3D>? IsOut;
    private double _checkedStrandedAt, _floatersFailed = double.NegativeInfinity;

    public IReadOnlyList<Trip> Trips => _trips;

    /// <summary>Everything on a trip now: a second trip must never take any of it.</summary>
    private HashSet<Entity> Busy() => _trips.SelectMany(t => t.Group.Members).ToHashSet();

    /// <summary>Takes <paramref name="group"/> in through <paramref name="mouth"/>. False, with the reason, if it can't go.</summary>
    /// <param name="held">Its dampeners, if the wormhole has held them off already.</param>
    /// <param name="wreck">It is what is left of a ship the wormhole shut on.</param>
    public bool Start(Travellers group, Mouth mouth, ShipProfile profile, Dampeners? held, double now, out string why, bool wreck = false)
    {
        why = "";
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!group.LeaveOut(Busy()))
            return false; // already on its way, or in a lane
        WormholeConfig rules = config();
        Mouth exit = mouth.Hole.OtherEnd(mouth);
        WayRound path = mouth.Hole.Way(mouth, exit);
        bool dark = mouth.Hole.DarkSeconds != null;
        double grace = dark && !rules.DarkSteering ? double.PositiveInfinity : rules.GraceSeconds;
        Voyage voyage = mouth.Hole.DarkSeconds is { } dread
            ? new Voyage(path, now, double.MaxValue, dread, grace, rules.SteerHoldSeconds)
            // (Not so short that its exit, only now opening, couldn't have formed by the end of it.)
            : new Voyage(path, now, double.MaxValue, rules.CueFor(exit.Cycle.OpeningSeconds).Inside(rules.For(mouth.Hole.Kind).TripSeconds(path.Distance / 1000), exit.Age(now)), grace, rules.SteerHoldSeconds);
        int lane = -1;
        List<Trip> shared = InTunnel(group, mouth, rules, voyage.Seconds, now);
        double speed = rules.ExitSpeedFor(group.Speed, exit.Kind == MouthKind.Gate);
        // Straight from one wormhole into the next: what the last one still held is let go first, so it is logged as it was.
        foreach (Coasting last in _coasting.Where(c => c.Group.Members.Any(group.Members.Contains)).ToList())
        {
            _coasting.Remove(last);
            last.Dampers?.Release();
        }
        SwitchLock<PowerableBlockComponent> gyros;
        Dampeners? dampers = null;
        try
        {
            gyros = Gyros.Log(group);
            dampers = Dampeners.Log(group);
            if (held != null)
                dampers.Join(held, group);
            if (shared.Count > 0)
                lane = shared[0].Lane;
            else
            {
                HashSet<Entity> busy = [.. Busy(), .. group.Members];
                lane = _lanes.Take(l => _laneCheck.Clear(l, busy), out bool blocked);
                if (blocked)
                {
                    _blocked.Add(lane);
                    Log.Write($"The next {TransitLanes.Looked} free wormhole lanes all have rock or a ship in them: lane {lane} is used all the same, and those in it pass through what is there.");
                }
            }
            // (One note for the whole tunnel: whoever is found in it after a crash comes out at the same exit.)
            journal.Record(lane, new TripEnd(exit.Door.Centre, exit.Door.Axis, speed, [.. shared.SelectMany(t => t.Gyros?.OffSpots ?? []), .. gyros.OffSpots],
                [.. shared.SelectMany(t => t.Dampers?.Names ?? []), .. dampers.Names]) { Notes = shared.Count > 0 ? journal.EndOf(lane)?.Notes : null }, _lanes.Next);
        }
        catch (Exception ex)
        {
            if (lane >= 0 && shared.Count == 0)
                ReleaseLane(lane);
            dampers?.Release();
            Log.Write($"Trip not started, its way back couldn't be written down: {ex.Message}");
            why = Unstable;
            return false;
        }

        Quaternion frame = Frame(mouth.Door.Axis, group.Root);
        var from = new WorldTransform(profile.Centre, frame);
        WorldTransform to = from;
        Trip? trip = null;
        DockedMove? entry = null;
        int letGo = 0;
        double speedIn = Math.Max(1, group.SpeedAlong(mouth.Door.Axis));
        Vector3 was = (Vector3)(mouth.Door.Axis * speedIn);
        try
        {
            // (Slow in the dark, so that blasts stay where they went off. And everyone in a tunnel flies on alike, whatever the rules say by now.)
            double cruise = shared.Count > 0 ? shared[0].Cruise : TransitLanes.Cruise(dark ? Math.Min(15, rules.CruiseSpeed) : rules.CruiseSpeed, voyage.Seconds);
            // Held steady in there, or swaying and leaning: the whole tunnel alike, as the first one in had it.
            bool still = shared.Count > 0 ? shared[0].Still : !rules.ShipsSway && !rules.TunnelFlight;
            long id = _nextId++;
            Vector3D axis = Vector3D.Normalize(mouth.Door.Axis);
            Quaternion way = Flying.Frame(axis), turned = group.Root.Data.GetWorldTransform().Orientation;
            bool ship = group.Root.TryGet<CubeGridComponent>() != null;
            // As it will fly, once the tunnel has righted it: its room there, and how it fits past things, go by that.
            Righting righting = ship && !wreck ? Righted(id, group, turned, way, Settled, voyage.Seconds, 2 * Math.Min(mouth.Cycle.Radius, exit.Cycle.Radius)) : Righting.None(turned);
            ShipProfile flown = group.Measure(axis, Straighten.Turn(turned, righting.Straight));
            // Its place among the others in there: behind them all, out of sight in the mist at first, and then it catches up.
            Bubble bubble = Bubble.Round(righting.Swept(group.Hull(profile.Centre, way), way)); // (room for it as it came, as it goes, and while it turns)
            Course course = Course.Join(shared.Where(t => t.Bubble != null).Select(t => (t.Course, t.Bubble!)).ToList(), bubble, voyage.Seconds, mouth.Cycle.Radius, flown.HalfLength, (int)(id * 7 % 64),
                speedIn - cruise, speed - cruise);
            double since = shared.Count > 0 ? shared[0].TunnelSince : now;
            // One way for all in there: the same bends and bridges, each ship as far along as it is ahead or behind. (A ship with a game older than 0.9.0 aboard has one of its own, as that game draws it.)
            SharedWay dug = shared.Select(t => t.Way).FirstOrDefault(w => w != null) ?? SharedWay.Dug(_chance, now, mouth.Cycle.Radius, voyage.Seconds);
            double? begins = OlderAboard(group) ? null : dug.Begins(now, course.Home);
            double start = cruise * (now - since) + course.Along(0, false);
            Vector3D aside = new Way(mouth.Door.Centre, axis).Aside(profile.Centre);
            Vector3D? place = PlaceIn(group, aside, mouth.Cycle.Radius, exit, flown.Width);
            to = new WorldTransform(TransitLanes.PositionOf(lane) + axis * start, frame);
            try
            {
                group.SteadyTheFloating();
            }
            catch (Exception ex)
            {
                Log.Write($"Someone afloat aboard couldn't be steadied, they come along all the same: {ex.Message}");
            }
            var initialVelocity = (Vector3)(axis * (cruise + 60 * (course.Along(1 / 60.0, false) - course.Along(0, false))));
            _dockChecks.RemoveAll(c => c.Root == group.Root);
            bool together = group.Grids.Skip(1).Any() && DockedMove.Possible(session);
            var dock = together ? DockedGrids.Capture(session, group.Root, group.Grids) : null;
            WorldTransform led;
            letGo = _areas.LetGo(group); // (both ways in, and at the last moment: who doesn't go stays with its place)
            if (together)
            {
                entry = new DockedMove(dock, now, null);
                led = entry.Queue(session, group, from, to, initialVelocity, null);
                gyros.Hold();
                dampers.Hold();
            }
            else
            {
                group.Move(from, to, initialVelocity);
                led = group.Root.Data.GetWorldTransform();
            }
            marks.Keep(group.Grids, now);
            if (_blocked.Contains(lane))
                untouched.Let(TransitLanes.PassageOf(lane), group.Members, now); // (in the same moment: not one step of the world in there as something solid)
            var crew = new Crew(group);
            crew.Moved(now);
            TripNote? noted = null;
            try
            {
                // (Again, now that its course is known: so that a save made on the way can be flown on from.)
                TripEnd known = journal.EndOf(lane)!;
                var note = new TripNote(now - since, voyage.Seconds, cruise, course.Home, course.Behind, course.Wide, course.Size, course.Seed, course.SpeedIn, course.SpeedOut, dark,
                    mouth.Door.Centre, mouth.Cycle.Radius, speed, path.Distance / 1000, gyros.OffSpots.ToArray(), dampers.Names)
                {
                    Wreck = wreck, Still = still, Round = path.Bends is { Count: > 0 } bends ? [.. bends] : null, Way = mouth.Door.Axis, Owners = mouth.Hole.Owners is { Count: > 0 } owners ? owners.ToArray() : null, OwnersGate = mouth.Hole.OwnersGate, Kind = mouth.Hole.Kind,
                    Goal = mouth.Hole.Goal?.Note, Aside = aside, Begins = begins, Route = begins == null ? null : dug.Route,
                };
                journal.Record(lane, known with { Notes = [.. shared.Count > 0 ? known.Notes ?? [] : [], note] }, _lanes.Next);
                noted = note;
            }
            catch (Exception ex)
            {
                Log.Write($"A save made during this trip will bring the ship straight out at its exit: {ex.Message}");
            }
            var ride = new RideNews(id, lane, mouth.Door.Axis, mouth.Id, exit.Id, mouth.Door.Centre - profile.Centre, Emerges(mouth.Hole, early: false) ? Inside(flown.HalfLength, exit) : -Clear(flown.HalfLength),
                mouth.Cycle.Radius, exit.Cycle.Radius, speedIn, speed, path.Distance / 1000, voyage.Seconds, 0)
            {
                Middle = Vector3D.Transform(to.Position - led.Position, Quaternion.Inverse(led.Orientation)), Start = start, Dark = dark, Alone = !ship, ExitAt = exit.Door.Centre, Place = place is { } told ? told : null, Steers = !double.IsPositiveInfinity(grace),
                Flies = !still && rules.TunnelFlight && !wreck && ship && TunnelFlight.Flies(voyage.Seconds),
                Wide = TunnelFlight.TooWide(Math.Min(mouth.Cycle.Radius, exit.Cycle.Radius), flown.Width / 2), Begins = begins, Route = begins == null ? null : dug.Route,
                Still = still && ship && !wreck ? course : null, // (someone alone flies freely once up with the others; a wreck rolls its own way)
            };
            trip = new Trip(id, group, lane, frame)
            {
                Dock = dock, Crossing = entry,
                Note = noted, News = ride, Crew = crew, StartedAt = now, Wreck = wreck, Dampers = dampers, Cruise = cruise, Still = still, TunnelRadius = mouth.Cycle.Radius,
                Storm = dark && rules.DarkDamage > 0 ? _dark.Gather(group, 2 * flown.HalfLength, voyage.Seconds, DarkShare(rules)) : null, EntranceId = mouth.Key, Course = course, Bubble = bubble, TunnelSince = since, Way = dug,
                Righting = righting with { Entered = led.Orientation }, FromMiddle = led.Position - to.Position, ExitSpeed = speed, Gyros = gyros, Voyage = voyage, Hole = mouth.Hole, ExitMouth = exit, HalfLength = flown.HalfLength, Width = flown.Width, Place = place ?? default,
            };
        }
        catch (Exception ex)
        {
            // All or none: whoever was moved already goes back to the others.
            Log.Write($"Trip not started, the ship couldn't be taken in whole{(letGo > 0 ? $" (it stays before the entrance; {letGo} of it no longer belong to a place in the world, as if flown out of it)" : "")}: {ex}");
            if (entry == null)
                group.MoveBack(to, from, was, lane);
            else
                entry.Cancel();
            if (shared.Count == 0)
                ReleaseLane(lane);
            gyros.Release();
            dampers.Release();
            why = Unstable;
            return false;
        }
        trip.Seat.Take(mouth.Hole.Riders);
        _trips.Add(trip);
        WormholeDrive.WormholePlugin.Say($"Trip {trip.Id} begins: {group.Members.Count} travelling {path.Distance / 1000:0} km, {voyage.Seconds:0} s.");
        Log.Write($"Trip {trip.Id}{(dark ? " (dark)" : "")}{(trip.Still ? " (held steady)" : "")}: {group.Members.Count} travelling {path.Distance / 1000:0} km in lane {lane}{(shared.Count > 0 ? $" behind {shared.Count} more ({-trip.Course.Home:0} m back)" : "")}, {voyage.Seconds:0.0} s, in at {speedIn:0} m/s, out at {speed:0}, {gyros.Count} gyros off, set up in {System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0.0} ms.");
        if (entry == null)
            Fly(trip, rules, now, 1 / 60.0);
        news.ToPeople(group.People, new News { Ride = trip.News });
        return true;
    }

    /// <summary>Where across its exit a ship comes out: where it went in. Null: through the middle, for a game aboard that knows of nothing else.</summary>
    private Vector3D? PlaceIn(Travellers group, Vector3D aside, double entranceRadius, Mouth exit, double width) =>
        OlderAboard(group) ? null : PlaceAcross.AtExit(aside, entranceRadius, exit.Cycle.Radius, width);

    private const string Unstable = "The wormhole is unstable (see the plugin's log).";

    /// <summary>How much of a ship this trip through the dark passage costs, picked now (Rules: between DarkDamageLeast and DarkDamageMost).</summary>
    private double DarkShare(WormholeConfig rules)
    {
        double share = rules.DarkShare(_chance);
        Log.Write($"Dark passage: this trip costs about {share:P0} of the ship (between {rules.DarkDamageLeast:P0} and {rules.DarkDamageMost:P0}).");
        return share;
    }

    private void ReleaseLane(int lane)
    {
        _lanes.Release(lane);
        _blocked.Remove(lane);
    }

    /// <summary>A lane taken up again from a saved game: if something stands in it, those in it pass through it as before.</summary>
    private void Reblock(int lane)
    {
        try
        {
            if (!_laneCheck.Clear(lane, Busy()))
                _blocked.Add(lane);
        }
        catch (Exception ex)
        {
            _blocked.Add(lane);
            Log.Write($"Lane {lane} couldn't be looked into, so those in it pass through whatever is there: {ex.Message}");
        }
    }

    /// <summary>In a lane something stood in when it was taken, those in it touch nothing out there, every moment they are in it.</summary>
    private void PassThroughLane(Trip trip, double now)
    {
        if (_blocked.Contains(trip.Lane) && trip.Group.Root.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) == trip.Lane)
            untouched.Let(TransitLanes.PassageOf(trip.Lane), trip.Group.Members, now);
    }

    /// <summary>Those whose tunnel a newcomer shares. Nobody, if it is their own: the first one in, or the tunnel has flown on for so long that another is dug.</summary>
    private List<Trip> InTunnel(Travellers group, Mouth mouth, WormholeConfig rules, double seconds, double now) =>
        _trips.Where(t => t.Hole == mouth.Hole && t.EntranceId == mouth.Key && t.Stage != TripStage.Done && TransitLanes.MayJoin(t.Cruise, now - t.TunnelSince, seconds) && t.Way?.RunsOut(now, seconds) != true)
            .GroupBy(t => t.Lane)
            // Only a tunnel every ship in which it may share: one that is no longer allied (it changed hands on the way) would be left out
            // of where the newcomer is placed, and the two would stand in the same spot.
            .Where(l => _trips.Where(o => o.Lane == l.Key && o.Stage != TripStage.Done).All(o => Sharing.Together(rules.TunnelSharing, GateLinks.Allied(session, o.Group.Root, group.Root))))
            .OrderByDescending(l => l.First().TunnelSince).FirstOrDefault()?.ToList() ?? []; // (two who may not share, each with friends of their own: then one lane of them)

    public void Tick(double now, double seconds)
    {
        WormholeConfig rules = config();
        drops.Tick(now);
        _dockChecks.RemoveAll(c => c.Finished(session, now, untouched.All, _emerging.Any(e => e.Trip?.Id == c.Trip)));
        foreach (Trip trip in _trips.ToList())
        {
            try
            {
                Advance(trip, rules, now, seconds);
            }
            catch (Exception ex)
            {
                Log.Write($"Trip {trip.Id} failed, taking it out where it was going: {ex}");
                try
                {
                    if (trip.Seeks)
                        LetOutAtOnce(trip, now); // (never to its old exit: that is shut, or never opened)
                    else if (trip.Stage == TripStage.Riding)
                        BeginLeaving(trip, rules, now, early: false);
                    else
                        Finish(trip, now);
                }
                catch (Exception again)
                {
                    Log.Write($"Trip {trip.Id} couldn't be ended cleanly: {again.Message}. Its lane will be checked for strays.");
                    Drop(trip, now);
                    trip.Landing?.Dispose();
                }
            }
        }
        try
        {
            _floaters.Tick(_trips, now, seconds);
        }
        catch (Exception ex)
        {
            if (now - _floatersFailed > 60)
                Log.Write($"People afloat in a tunnel couldn't be looked after: {ex}");
            _floatersFailed = now;
        }
        // Someone on their own who got aboard another's ship: theirs is no trip any more.
        foreach (Trip empty in _trips.Where(t => t.Voyage != null && t.Group.Members.Count == 0).ToList())
            Finish(empty, now);
        Coast(now);
        Emerge(now);
        EachAlone.Step(_landing, item =>
        {
            item.Crew.Keep(now, seconds);
            if (now < item.Until && item.Crew.Group.Alive)
                return false;
            if (item.Crew.PutBack > 0)
                Log.Write($"Trip {item.Trip}: after the exit, someone aboard was put back in their place {item.Crew.PutBack} times (the furthest from {item.Crew.Furthest:0.00} m).");
            return true;
        }, (item, ex) => Log.Write($"Trip {item.Trip}: after the exit, those aboard couldn't be kept on their feet: {ex}"));
        EachAlone.Step(_releasing, item =>
        {
            if (item.Until > now)
                return false;
            item.Landing.Dispose();
            return true;
        }, (_, ex) => Log.Write($"The place where a ship came out couldn't be let go of: {ex.Message}"));
        if (_carried.Count > 0 && now - _carriedAt > 1)
        {
            _carriedAt = now;
            LetGoOfThoseBack();
        }
        if (now - _checkedStrandedAt > StrandedCheckEvery)
        {
            _checkedStrandedAt = now;
            _exits.Forget(now);
            try
            {
                Rescue(rules, now);
            }
            catch (Exception ex)
            {
                Log.Write($"Looking for stranded ships failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Once a second: whoever came out afloat aboard while out of the game, and is back now, brakes against space again as the others
    /// did at the exit. Whoever is gone (the game takes a character that stays away too long) is forgotten.
    /// </summary>
    private void LetGoOfThoseBack()
    {
        foreach (Entity person in _carried.ToList())
        {
            if (person.Gone())
                _carried.Remove(person);
            else if (Travellers.InGame(person))
            {
                _carried.Remove(person);
                try
                {
                    Travellers.LetGo(person);
                }
                catch (Exception ex)
                {
                    Log.Write($"Someone back in the game still brakes against the ship they came out with: {ex.Message}");
                }
            }
        }
    }

    /// <summary>The trip in a lane as news for someone who turns up in it (a player who rejoined), or null.</summary>
    /// <param name="mine">Says whose trip it is, where several share the lane.</param>
    public RideNews? RideIn(int lane, double now, Func<Travellers, bool> mine) =>
        (_trips.FirstOrDefault(t => t.Lane == lane && mine(t.Group)) ?? _trips.FirstOrDefault(t => t.Lane == lane)) is { News: { } ride } trip ? ride with { Age = now - trip.StartedAt } : null;

    /// <summary>The ride of the trip a player is aboard, whatever its lane: for someone who (re)joins while already travelling.</summary>
    public RideNews? RideFor(double now, Func<Travellers, bool> mine) =>
        _trips.FirstOrDefault(t => mine(t.Group)) is { News: { } ride } trip ? ride with { Age = now - trip.StartedAt } : null;

    /// <summary>
    /// What is held off now of ships outside the journal's lanes, for a save to note (<see cref="DampenerRestore"/>): the dampeners of
    /// those just out and coasting clear of their exit, their trip being over; and the dampeners and gyros of those whose trip has begun
    /// but that still stand at the entrance, waiting for the game's own step to move them.
    /// </summary>
    public List<HeldOff> HeldOffNow() =>
    [
        .. _coasting.SelectMany(c => c.Dampers?.HeldNow() ?? []),
        .. _trips.Where(t => t.Crossing is { Landed: null } && !t.Group.Root.Gone() && t.Group.Root.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) < 0)
            .SelectMany(t => HeldOff.GoingIn(t.Group.Grids.Where(g => !g.Gone() && g.Data.TryGet<WorldTransform>(out _))
                .Select(g => (Dampeners.Name(g), (Spot)g.Data.GetWorldTransform().Position, t.Dampers?.Holds(g) == true)), t.Gyros?.OffSpots ?? [])),
    ];

    /// <summary>
    /// Flies a travelling ship along its course: gyros and dampeners off, whoever switches them on, and moved by the wormhole
    /// alone, swaying and leaning as if it flew the tunnel itself; or, held steady (<see cref="Trip.Still"/>), gliding straight down its lane.
    /// </summary>
    private void Fly(Trip trip, WormholeConfig rules, double now, double seconds)
    {
        try
        {
            trip.Gyros?.Hold();
            trip.Dampers?.Hold();
            trip.Group.DropAbandonedControls();
            if (trip.Voyage == null || trip.Group.Root.Gone() || !trip.Group.Root.Data.TryGet<WorldTransform>(out WorldTransform here))
                return;
            double t = Math.Min(now - trip.StartedAt, trip.Voyage.Seconds);
            if (t > trip.Voyage.Seconds - trip.Course.Running)
                trip.Runs ??= !_trips.Any(o => o != trip && o.Lane == trip.Lane && o.Course.Home > trip.Course.Home) && _trips.Any(o => o != trip && o.Lane == trip.Lane);
            if (!trip.IsShip && t > Math.Max(1, trip.Course.Gliding))
                return; // on their own, and up with the others: free to fly about (Floaters)
            const double soon = 1 / 60.0;
            (Vector3D at, Quaternion turn) = Place(trip, rules, now, t);
            (Vector3D next, Quaternion turnNext) = Place(trip, rules, now + soon, Math.Min(t + soon, trip.Voyage.Seconds)); // (one that waits for its turn at the exit waits in its place)
            Vector3D off = at - here.Position;
            double far = off.Length();
            // Gently back onto its course if something pushed it off.
            Vector3D velocity = (next - at) / soon + (far is > 0.01 and < 1000 ? off * Math.Min(3, 20 / far) : Vector3D.Zero);
            if (now + soon > trip.StartedAt + trip.Voyage.Seconds)
            {
                // At the end of its way: out at once, or it waits for its turn.
                double share = (trip.Wait ??= new ExitWait()).Step(now, TurnIn(trip, now));
                velocity = Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame) * (trip.Cruise + trip.Course.SpeedOut * share);
            }
            Vector3 turning = trip.Wreck ? (Vector3)(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame) * 0.3) // (round the way it goes, so it still fits through its exit)
                : Flying.Turn(turn, turnNext) * (float)(1 / soon) + Flying.Turn(here.Orientation, turn) * 4f;
            trip.Group.Fly(velocity, turning);
        }
        catch (Exception ex)
        {
            if (!trip.HoldFailed)
                Log.Write($"Trip {trip.Id}: it could not be flown as it should: {ex.Message}");
            trip.HoldFailed = true; // said once; the trip goes on
        }
    }

    /// <summary>
    /// Looks whether what is docked keeps its place on the way (<see cref="DockGuard"/>), and says so in the log if it doesn't. It moves
    /// nothing: <see cref="Travellers.Fly"/> gives every part the speed it needs to go with the ship.
    /// </summary>
    private void Guard(Trip trip)
    {
        if (trip.Dock is not { } dock || trip.GuardFailed)
            return;
        try
        {
            (double metres, double degrees) = dock.Off();
            if (trip.Guard.Look(metres, degrees))
                Log.Write(dock.Connected(session, exact: true)
                    ? $"Trip {trip.Id}: DRIFT, a docked ship is {metres:0.00} m and {degrees:0.0} degrees off its place on the server."
                    : $"Trip {trip.Id}: something undocked on the way.");
        }
        catch (Exception ex)
        {
            trip.GuardFailed = true;
            Log.Write($"Trip {trip.Id}: docked ships aren't watched any more: {ex.Message}");
        }
    }

    /// <summary>How a ship is brought to face the way it travels, with all that is docked to it: as its pilot looks, whichever of them they fly it from.</summary>
    private static Righting Righted(long id, Travellers group, Quaternion turned, Quaternion way, double from, double seconds, double open)
    {
        Vector3D axis = Vector3D.Transform(new Vector3D(0, 0, -1), way);
        Quaternion? seat = Helm.Of(group);
        Righting plan = Righting.Plan(turned, way, seat, from, seconds - Settled, to => group.Measure(axis, Straighten.Turn(turned, to)).Width, open);
        Log.Write(seat is { } helm
            ? $"Trip {id}: whoever flies it looks {Straighten.Past(turned * helm, way):0}° past the way it goes; turned {plan.Angle:0}° in {plan.Seconds:0} s, it is {Straighten.Past(plan.Straight * helm, way):0}°."
            : $"Trip {id}: no seat to fly it from; its nearest side is brought to face the way it goes, {plan.Angle:0}° in {plan.Seconds:0} s.");
        return plan;
    }

    /// <summary>Where the leading ship should be at a moment, and how it should be turned.</summary>
    private static (Vector3D At, Quaternion Turn) Place(Trip trip, WormholeConfig rules, double now, double t)
    {
        Quaternion way = Flying.Frame(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame));
        double along = trip.Cruise * (now - trip.TunnelSince) + trip.Course.Along(t, trip.Runs == true);
        // A ship that went in at an angle (a knock on the way in) turns gently, about its middle, to face the way it travels.
        Quaternion turned = trip.Turned;
        Vector3D from = trip.FromMiddle;
        if (trip.IsShip && !trip.Wreck)
        {
            turned = trip.Righting.At(t);
            from = Vector3D.Transform(from, Straighten.Turn(trip.Turned, turned));
        }
        Pose p = Flying.At(trip.Course, t, along, way, new Pose(from, turned), Plan(trip)?.At(t), still: trip.Still);
        return (TransitLanes.PositionOf(trip.Lane) + p.At, p.Turn);
    }

    /// <summary>How the ship flies the tunnel itself, the same sums the players' games draw it with; null if it goes straight.</summary>
    private static TunnelFlight? Plan(Trip trip)
    {
        if (trip.Plan != null || trip.News is not { Flies: true } n || !trip.IsShip || trip.Wreck)
            return trip.Plan;
        double depthIn = n.From is var f ? -Vector3D.Dot(f, Vector3D.Normalize(n.Axis)) : 0;   // as the player's game has it (RideView)
        var flight = new Flight(n.Seconds, n.Radius, depthIn, n.Ahead, n.SpeedIn, n.SpeedOut);
        trip.Plan = new TunnelFlight(flight, n.Radius, n.ExitRadius, n.Way, trip.Width / 2, trip.HalfLength, n.Begins ?? 0);
        Log.Write($"Trip {trip.Id}: flies the tunnel itself ({trip.Width:0} m wide, {2 * trip.HalfLength:0} m long, in one {2 * Math.Min(n.Radius, n.ExitRadius):0} m wide{(n.Wide ? ": too wide for bridges, so there are none" : "")}).");
        return trip.Plan;
    }

    private void Advance(Trip trip, WormholeConfig rules, double now, double seconds)
    {
        if (!trip.Group.Alive)
        {
            Log.Write($"Trip {trip.Id}: the ship is gone.");
            Finish(trip, now);
            return;
        }
        if (trip.Crossing is { } move)
        {
            // This can still be the update that queued the move.
            if (move.Waiting(now))
                return;
            trip.Crossing = null;
            if (move.Failure != null)
            {
                Log.Write($"Trip {trip.Id}: the ship couldn't be moved with all that is docked to it in the game's own step, so it goes the simple way: {move.Failure}");
                if (!move.Simply(trip.Group))
                {
                    Finish(trip, now);
                    return;
                }
                if (move.Landed != null)
                    PassOut(trip, now); // (what it was given as the move was queued has long run out)
            }
            if (move.Landed is { } landed)
            {
                landed(now);
                try
                {
                    if (move.Assembly is { } rigid && new DockReport(trip.Id, rigid, trip.Group.People, now) is var check && !check.Finished(session, now, untouched.All, _emerging.Any(e => e.Trip == trip)))
                        _dockChecks.Add(check);
                }
                catch (Exception ex) { Log.Write($"Trip {trip.Id} dock report unavailable: {ex.Message}"); }
                return;
            }
            trip.Crew?.Landed(now);
            Log.Write($"Trip {trip.Id}: {trip.Group.Grids.Count()} grids went in as one, {trip.Dock?.Count - 1 ?? 0} of them docked fast to the ship.");
        }
        trip.Crew?.Keep(now, seconds);
        PassThroughLane(trip, now);
        Fly(trip, rules, now, 0);
        Guard(trip);
        if (trip.ExitMouth is { Waiting: true } shut && !trip.Early && trip.Drop == null && trip.Voyage is { } bound && rules.CueFor(shut.Cycle.OpeningSeconds).Due(bound.Remaining(now)))
            Nearing?.Invoke(shut);
        if (trip.Storm is { } storm && trip.Stage == TripStage.Riding)
            try
            {
                _dark.Tick(trip, storm, now - trip.StartedAt, _trips.Where(o => o.Lane == trip.Lane).SelectMany(o => o.Group.People).ToList());
            }
            catch (Exception ex)
            {
                storm.Next = int.MaxValue; // the trip goes on without it
                Log.Write($"Trip {trip.Id}: its storm broke off: {ex}");
            }
        if (trip.Seeks)
        {
            SeekWayOut(trip, trip.Drop!, now);
            return;
        }
        if (trip.Stage == TripStage.Riding && trip.Voyage is { } voyage)
        {
            switch (voyage.Step(now, trip.Group.Thrusting(SteerThreshold)))
            {
                case VoyageEnd.Arrived:
                    BeginLeaving(trip, rules, now, early: false);
                    break;
                case VoyageEnd.LeftEarly:
                    BeginLeaving(trip, rules, now, early: true);
                    break;
                default:
                    if (trip.Landing == null && voyage.Remaining(now) < PreloadAhead && trip.ExitMouth != null)
                        trip.Landing = Prepare(trip, ArrivalCentre(trip, trip.ExitMouth.Door.Centre, trip.ExitMouth.Door.Axis), trip.ExitMouth.Door.Axis, now, SearchFor(trip));
                    else
                        trip.Landing?.Poll(now, search: Emerges(trip)); // (out of an opening only what never moves is in its way: that can be known before, and it needn't wait there)
                    break;
            }
        }
        if (trip.ExitMouth is { } out1 && Emerges(trip) && trip.Voyage is { } way1)
        {
            // Told before it is there, or it would be seen standing behind the opening for a moment.
            if (way1.Remaining(now) < TellFirst && !trip.Announced)
            {
                trip.Announced = true;
                news.ToAll(new News { Passing = Leaving(out1) });
            }
        }
        if (trip.Stage == TripStage.Leaving && Stuck(trip, now) > StuckSeconds)
        {
            Log.Write($"Trip {trip.Id}: no room to come out after {StuckSeconds:0} s, brought out where it is.");
            trip.Landing?.Dispose();
            trip.Landing = null;
            Arrive(trip, rules, now);
            Leaves(trip, now);
            return;
        }
        if (trip.Drop is { Looking: false } waiting)
        {
            if (drops.Turn(now))
                LookForRoom(trip, waiting, now);
            return;
        }
        if (trip.Stage != TripStage.Leaving || !RoomFound(trip, now))
            return;
        // Never out of one that is still forming (the world was saved and loaded just before it, or the rules were changed): the ship waits in the tunnel.
        if (trip.ExitMouth is { } forming && !trip.Early && forming.Cycle.PhaseAt(forming.Age(now)) == MouthPhase.Opening)
            return;
        // Those who would touch come out one at a time: the next waits in the tunnel until the last has cleared the mouth. Those who fit beside each other needn't, but nobody gets ahead of who went in before.
        if (trip.ExitMouth is { } way && !trip.Early && (!_exits.Turn(way.Id, trip.Id, Outward(trip), now) || way.Kind == MouthKind.Gate && GoingIn(way.Id)))
            return;
        Arrive(trip, rules, now);
        Leaves(trip, now);
    }

    /// <summary>Whether it is known by now where there is room for it, or that there is none.</summary>
    private bool RoomFound(Trip trip, double now)
    {
        if (trip.Landing != null && !trip.Landing.Poll(now))
            return false;
        if (trip.Landing is { NoRoom: true } full && trip.Looked < 3)
        {
            // Never into something solid: looked for further and further out, while the ship waits in the tunnel.
            trip.Looked++;
            full.Dispose();
            Log.Write($"Trip {trip.Id}: no room at the far end, looking further out.");
            trip.Landing = Prepare(trip, ArrivalCentre(trip, trip.ComeOut, trip.OutAxis), trip.OutAxis, now, RoomSearch * (1 + trip.Looked));
            return false;
        }
        if (trip.Drop is { } drop && trip.Before == null && trip.Landing is { } looked)
        {
            // Never in somebody else who drops out, nor in a pull or a safe zone, wherever room was found.
            if (!Dropouts.Enough(drop) && drops.Elsewhere(trip, drop, looked.Spot, now) is { } better)
            {
                trip.ComeOut = better - Vector3D.Normalize(trip.OutAxis) * Clear(trip.HalfLength);
                looked.Dispose();
                trip.Landing = null;
                trip.Looked = 0; // (there too it is looked for further and further out before it goes into something solid)
                if (!Dropouts.Enough(drop))
                    LookForRoom(trip, drop, now);
                return false;
            }
            return drops.Turn(now);
        }
        return true;
    }

    /// <summary>
    /// Its tunnel was shut, and it rides on in there while room is looked for where it was then. There an opening forms, and it is handed to
    /// that one (<see cref="GiveWayOut"/>). Where that takes too long, or none can stand there, it is let out at once, in a flash.
    /// </summary>
    private void SeekWayOut(Trip trip, DropPlan plan, double now)
    {
        try
        {
            if (now - plan.Since < SeekSeconds && trip.Voyage!.Remaining(now) > 1)
            {
                if (!plan.Looking)
                {
                    if (drops.Turn(now))
                        LookForRoom(trip, plan, now);
                    return;
                }
                if (!RoomFound(trip, now))
                    return;
                // No opening in rock or in a ship: only where room was really found.
                if (trip.Landing is { Answered: true, NoRoom: false } && GiveWayOut(trip, plan, now))
                    return;
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Trip {trip.Id}: no opening could form for it: {ex}");
        }
        LetOutAtOnce(trip, now);
    }

    /// <summary>No opening of its own for one whose tunnel was shut: it comes out in a flash, where there is room.</summary>
    private static void LetOutAtOnce(Trip trip, double now)
    {
        Log.Write($"Trip {trip.Id}: no opening of its own, it is let out at once.");
        (trip.Stage, trip.Early, trip.LeavingSince, trip.Drop) = (TripStage.Leaving, true, now, trip.Drop! with { Opens = 0 }); // (room is looked for on, from where that has got to)
    }

    /// <summary>It is on its way out of its exit: whoever would touch it waits until it is clear.</summary>
    private void Leaves(Trip trip, double now)
    {
        if (trip.ExitMouth != null && !trip.Early)
            _exits.Leaves(trip.ExitMouth.Id, trip.Id, Outward(trip), now);
    }

    /// <summary>In how many seconds a ship at the end of its way comes out, as far as that is known.</summary>
    private double TurnIn(Trip trip, double now)
    {
        if (trip.ExitMouth is not { } way || trip.Early || way.Waiting || way.Cycle.PhaseAt(way.Age(now)) == MouthPhase.Opening || way.Kind == MouthKind.Gate && GoingIn(way.Id))
            return double.PositiveInfinity;
        return _exits.Until(way.Id, trip.Id, Outward(trip), now);
    }

    private Outbound Outward(Trip trip) => new(trip.Place, trip.Width / 2, 2 * trip.HalfLength, WayOut(trip), trip.ExitSpeed, SlowTo(trip)) { TakenIn = trip.StartedAt };

    /// <summary>For how many seconds a trip should have been out. At an exit only while it is its turn: ten ships behind each other are no jam, and none is pushed out into the one ahead.</summary>
    private double Stuck(Trip trip, double now) => trip.ExitMouth is { } exit && !trip.Early
        ? _exits.Waited(exit.Id, trip.Id, Outward(trip), now) : now - trip.LeavingSince;

    /// <summary>
    /// A wormhole was ended with people inside: everyone riding it is dropped where they had got to, out in open space. Each one's place is
    /// settled, and written into their note, now; they come out there over the next few ticks.
    /// </summary>
    /// <param name="why">One of <see cref="DropWhy"/>.</param>
    /// <param name="spareTheLast">Whoever is all but there comes out of the exit as planned.</param>
    public List<Fallen> DropOut(Wormhole hole, string why, bool spareTheLast, double now)
    {
        var fallen = new List<Fallen>();
        double opens = why == DropWhy.Collapse || OpenOut == null ? 0 : config().ShutdownExitSeconds;
        foreach (Trip trip in _trips.Where(t => t.Hole == hole && t.Stage == TripStage.Riding && t.Voyage is { } way && (!spareTheLast || DropSpots.Drops(riding: true, way.Remaining(now), opens)))
                     .OrderByDescending(t => t.Voyage!.Progress(now)).ToList())
            try
            {
                Vector3D at = WhereItIs(trip, now), axis = Vector3D.Normalize(trip.Voyage!.DirectionAt(now));
                string told = why == DropWhy.Switch && !(hole.Drive is { } drive && !drive.Entity.Gone() && GateLinks.Allied(session, drive.Grid.Entity, trip.Group.Root)) ? DropWhy.Shut : why; // (strangers don't read whose switch it was)
                // (With an opening of its own it needs room for that as well, and goes beside whoever is too near: behind them it would fly through theirs.)
                double ball = opens > 0 ? DropSpots.Ball(Clear(trip.HalfLength), DropSpots.Opening(trip.Width, trip.TunnelRadius)) : DropSpots.Ball(trip.HalfLength, trip.Width / 2);
                Fall(trip, new DropPlan(told, ball, hole.DarkSeconds == null && opens == 0 ? trip.Voyage.MetresTravelled(now) : 0, trip.Voyage.Path.Entrance, hole.DarkSeconds == null ? trip.Voyage.Path.Exit : null) { Opens = opens, Since = now }, at, axis, now);
                fallen.Add(new Fallen(trip.Id, trip.IsShip, trip.Voyage.Progress(now), trip.ComeOut));
                Log.Write($"Trip {trip.Id}: dropped out {trip.Voyage.Progress(now) * 100:0}% of the way ({why}).");
            }
            catch (Exception ex)
            {
                Log.Write($"Trip {trip.Id} couldn't be dropped out, it goes on to the exit: {ex}"); // (one that fails must not keep the others in there, nor the wormhole open)
                (trip.Stage, trip.Early, trip.Drop) = (TripStage.Riding, false, null);
            }
        return fallen;
    }

    /// <summary>
    /// Lets an opening form where room was found for a trip whose tunnel was shut, and hands it over to that one (<see cref="Trip.HandOver"/>):
    /// it comes out there as soon as that has formed, and a save made meanwhile brings it out there as well. False if none can stand there.
    /// </summary>
    private bool GiveWayOut(Trip trip, DropPlan plan, double now)
    {
        Vector3D axis = Vector3D.Normalize(trip.OutAxis), at = trip.ComeOut + (trip.Landing?.Shift ?? Vector3D.Zero);
        if (OpenOut!(trip.Hole!, at, axis, DropSpots.Opening(trip.Width, trip.TunnelRadius), plan.Opens) is not { } exit)
            return false;
        Voyage was = trip.Voyage!;
        double flown = now - trip.StartedAt, seconds = flown + plan.Opens, kilometres = was.MetresTravelled(plan.Since) / 1000;
        var voyage = new Voyage(WayRound.Straight(was.Path.Entrance, at), trip.StartedAt, double.MaxValue, seconds, double.PositiveInfinity, config().SteerHoldSeconds);
        RideNews? told = trip.News is not { } ride ? null : ride with
        {
            Id = RideNews.Again(ride.Id), Exit = exit.Id, ExitAt = at, ExitRadius = exit.Cycle.Radius, Ahead = Inside(trip.HalfLength, exit), Place = null, Seconds = seconds, Kilometres = kilometres,
            Still = ride.Still is { } course ? course with { Seconds = seconds } : null, Wide = TunnelFlight.TooWide(Math.Min(ride.Radius, exit.Cycle.Radius), trip.Width / 2), Steers = false, Changed = true, Shut = true,
            Flies = ride.Flies && TunnelFlight.Flies(seconds),
        };
        if (trip.Landing is { } looked)
            _releasing.Add((looked, now + plan.Opens + 10)); // (what is there stays loaded until they are out)
        (trip.Landing, trip.ComeOut) = (null, at); // (should the handover fail, it is still let out where the room is)
        if (!trip.HandOver(exit.Hole, exit, voyage, plan.Opens, told))
            return false;
        Settle(trip, at, axis, plan.Why);
        if (told != null)
            news.ToPeople(trip.Group.People, new News { Ride = told with { Age = flown } });
        Log.Write($"Trip {trip.Id}: comes out through an opening of its own in {plan.Opens:0.#} s, {2 * exit.Cycle.Radius:0} m wide (wormhole {exit.Hole.Id}).");
        return true;
    }

    /// <summary>How many are in a wormhole's tunnel, ships and people without one alike.</summary>
    public int Inside(Wormhole hole) => _trips.Count(t => t.Hole == hole && t.Stage != TripStage.Done);

    private void Fall(Trip trip, DropPlan plan, Vector3D at, Vector3D axis, double now)
    {
        bool rides = plan.Opens > 0; // (until its opening stands)
        (trip.Stage, trip.Early, trip.LeavingSince, trip.OutAxis, trip.Drop) = (rides ? TripStage.Riding : TripStage.Leaving, !rides, now, axis, plan);
        double ahead = Clear(trip.HalfLength);
        trip.ComeOut = drops.Place(trip, plan, at + axis * ahead, now) - axis * ahead;
        trip.Landing?.Dispose();
        trip.Landing = null;
        Settle(trip, trip.ComeOut, axis, plan.Why);
    }

    /// <summary>Writes into its note where a trip comes out instead of at its exit.</summary>
    private void Settle(Trip trip, Vector3D at, Vector3D axis, string why)
    {
        if (trip.Note is not { } note)
            return;
        try
        {
            TripNote told = note with { DropAt = at, DropAxis = axis, DropWhy = why };
            trip.Note = told;
            journal.Revise(trip.Lane, note, told);
        }
        catch (Exception ex)
        {
            Log.Write($"Trip {trip.Id}: where it drops out couldn't be written down, a save made this second brings it out at its exit: {ex.Message}");
        }
    }

    private void LookForRoom(Trip trip, DropPlan plan, double now)
    {
        plan.Looking = true;
        trip.Landing = Prepare(trip, ArrivalCentre(trip, trip.ComeOut, trip.OutAxis), trip.OutAxis, now);
    }

    /// <summary>Whose tunnel a lane is.</summary>
    public Wormhole? HoleOf(int lane) => _trips.FirstOrDefault(t => t.Lane == lane)?.Hole;

    /// <summary>Whether a ship is coming out of a mouth, or just about to.</summary>
    public bool ComingOut(Mouth mouth, double now) => _emerging.Any(e => e.Mouth.Id == mouth.Id)
        || _trips.Any(t => t.ExitMouth?.Id == mouth.Id && Emerges(t) && (mouth.Kind == MouthKind.Gate ? t.Announced : t.Voyage?.Remaining(now) < ClearFirst));

    /// <summary>For everyone's game: a ship is about to come out of this one.</summary>
    private static MouthPassing Leaving(Mouth mouth) => new(mouth.Id, On: true) { Out = mouth.Kind == MouthKind.Gate };

    private void BeginLeaving(Trip trip, WormholeConfig rules, double now, bool early)
    {
        trip.Stage = TripStage.Leaving;
        trip.Early = early;
        trip.LeavingSince = now;
        if (early && trip.Voyage != null)
        {
            // (The dark passage leads straight on, through a planet if one lies there. In solid rock no search for room finds a wall.)
            trip.ComeOut = drops.Outside(WhereItIs(trip, now), DropSpots.Ball(trip.HalfLength, trip.Width / 2), now);
            trip.OutAxis = trip.Voyage.DirectionAt(now);
            trip.Landing?.Dispose();
            trip.Landing = Prepare(trip, ArrivalCentre(trip, trip.ComeOut, trip.OutAxis), trip.OutAxis, now);
            Log.Write($"Trip {trip.Id}: steered out after {trip.Voyage.MetresTravelled(now) / 1000:0} km.");
        }
        else if (trip.ExitMouth != null)
        {
            trip.ComeOut = trip.ExitMouth.Door.Centre;
            trip.OutAxis = trip.ExitMouth.Door.Axis;
            trip.Landing ??= Prepare(trip, ArrivalCentre(trip, trip.ComeOut, trip.OutAxis), trip.OutAxis, now, SearchFor(trip));
        }
    }

    /// <summary>Where on its way a trip is now, out there.</summary>
    private Vector3D WhereItIs(Trip trip, double now)
    {
        Vector3D at = trip.Voyage!.PositionAt(now);
        if (trip.Hole?.DarkSeconds == null)
            return at;
        // The dark passage never lets out where you aimed: it throws you out somewhere near, further the longer you were in.
        double spread = Math.Clamp(trip.Voyage.MetresTravelled(now) * 0.08, 250, 8000) * _chance.NextDouble();
        double z = 2 * _chance.NextDouble() - 1, a = 2 * Math.PI * _chance.NextDouble(), r = Math.Sqrt(1 - z * z);
        return at + new Vector3D(r * Math.Cos(a), r * Math.Sin(a), z) * spread;
    }

    /// <summary>
    /// Where the middle of the ship goes. It starts behind the opening, still out of sight in the mist inside, so it is seen to come
    /// flying out of it, and those aboard see through the ring what they are flying into: at the place across it where they went in.
    /// Where it steered out, it starts wholly in front.
    /// </summary>
    private static Vector3D ArrivalCentre(Trip trip, Vector3D mouth, Vector3D axis)
    {
        axis = Vector3D.Normalize(axis);
        return Emerges(trip) && trip.ExitMouth is { } exit
            ? mouth - axis * Inside(trip.HalfLength, exit) + PlaceAcross.InWorld(trip.Place, Entered(trip), axis)
            : mouth + axis * Clear(trip.HalfLength);
    }

    /// <summary>The way it went in, along which its lane lies.</summary>
    private static Vector3D Entered(Trip trip) => Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame);

    /// <summary>How far behind the opening the middle of a ship is as it starts to come out.</summary>
    private static double Inside(double halfLength, Mouth exit) => halfLength + Doorway.Deep(exit.Cycle.Radius);
    /// <summary>How far a ship flies from where it is let out until its stern is out of the opening.</summary>
    private static double WayOut(Trip trip) => Emerges(trip) && trip.ExitMouth is { } exit ? Inside(trip.HalfLength, exit) + trip.HalfLength : 0;
    private static bool Emerges(Wormhole? hole, bool early) => !early && hole != null;
    private static bool Emerges(Trip trip) => Emerges(trip.Hole, trip.Early) && !trip.Seeks;
    private static double Clear(double halfLength) => halfLength + 10;

    // How far the free-space search may look. Small on purpose: its probe box is inflated by this and wakes every voxel
    // chunk it touches, so a wide search near a planet stalls the server. Widened in small steps only when there is no room.
    private const float RoomSearch = 300;
    /// <summary>Behind an opening there is nothing to look for: whoever comes out of it goes right through whatever stands there.</summary>
    private static float SearchFor(Trip trip) => Emerges(trip) ? 0 : RoomSearch;

    /// <summary>Gets the far end loaded and checks for room exactly where the ship will be put.</summary>
    private Landing Prepare(Trip trip, Vector3D centre, Vector3D axis, double now, float within = RoomSearch)
    {
        double half = Math.Max(trip.HalfLength, 1), across = Math.Max(trip.Width, 2) / 2 + 2;
        return new Landing(session, centre, Quaternion.CreateFromForwardUp((Vector3)axis, Perpendicular((Vector3)axis)), new Vector3D(across, across, half + 5), within, now);
    }

    private void Arrive(Trip trip, WormholeConfig rules, double now)
    {
        // Measured before strays are taken along: a jetpacker drifting far off in the lane mustn't move where the ship lands.
        Vector3D entered = Entered(trip);
        ShipProfile here = trip.Group.Measure(entered);
        trip.Group.Gather(here.Centre, entered, here.HalfLength);
        int own = trip.Group.Members.Count;
        trip.Group.TakeAlong(session, trip.Lane, _trips.Where(t => t != trip && t.Lane == trip.Lane).Select(t => t.Group).ToList());
        Vector3D axis = Vector3D.Normalize(trip.OutAxis);
        Vector3D shift = trip.Landing is { } looked && !Emerges(trip) ? looked.Shift : Vector3D.Zero; // out of an opening it comes where it went in
        Vector3D centre = ArrivalCentre(trip, trip.ComeOut, axis) + shift;

        // (The players' games draw the sky in the exit by the same rule before the ship is out: Rules/FarSky.cs.)
        Quaternion outFrame = (trip.ExitMouth != null || trip.Drop != null) && Flying.Turns(entered, axis)
            ? Flying.Out(entered, axis, trip.Frame) : trip.Frame;
        var velocity = (Vector3)(FliesOn(trip, entered, axis, now) * trip.ExitSpeed);
        // What was blown off it comes out with it and drifts on as it did; only the ship and its crew are flown out.
        List<Entity> adrift = trip.Group.Members.Skip(own).ToList();
        var from = new WorldTransform(here.Centre, trip.Frame);
        var to = new WorldTransform(centre, outFrame);
        bool together = trip.Group.Grids.Skip(1).Any() && DockedMove.Possible(session);
        var dock = together ? DockedGrids.Capture(session, trip.Group.Root, trip.Group.Grids) : null;
        if (!together)
            trip.Group.Move(from, to, velocity, adrift);
        else
        {
            Log.Write($"Trip {trip.Id}: {trip.Group.Grids.Count()} grids come out as one{(trip.Dock != null ? $"; what is docked was at most {trip.Guard.Furthest:0.000} m off on the way" : "")}.");
            var exit = new DockedMove(dock, now, arrived => Landed(trip, rules, arrived, here, axis, shift, centre, velocity, adrift));
            exit.Queue(session, trip.Group, from, to, velocity, adrift);
            trip.Crossing = exit;
        }
        marks.Keep(trip.Group.Grids, now);
        PassOut(trip, now); // (in the same moment: a single step of the world in there as something solid would cost it most of its speed)
        if (trip.Crossing == null)
            Landed(trip, rules, now, here, axis, shift, centre, velocity, adrift);
    }

    /// <summary>The way it flies as it comes out: the way its exit leads, and let out in the middle of the tunnel on where its nose points just then.</summary>
    private static Vector3D FliesOn(Trip trip, Vector3D entered, Vector3D axis, double now)
    {
        if (!trip.Early || trip.Voyage == null || !trip.IsShip || trip.Wreck)
            return axis;
        double t = Math.Min(now - trip.StartedAt, trip.Voyage.Seconds);
        return Flying.LetOut(trip.Course, t, entered, axis, Plan(trip)?.At(t).Turn, trip.Still);
    }

    /// <summary>
    /// Those who come out touch nothing as they are put down: out of an opening, nor anywhere else (steered out, thrown out of the dark
    /// passage, rescued). Where no room was found they may stand in rock or a ship, and pass through it until they are clear, never
    /// shoved out of it by the game.
    /// </summary>
    private void PassOut(Trip trip, double now) =>
        untouched.Let(trip.ExitMouth is { } through && Emerges(trip) ? through.Key : TransitLanes.PassageOf(trip.Lane), trip.Group.Members, now);

    private void Landed(Trip trip, WormholeConfig rules, double now, ShipProfile here, Vector3D axis,
        Vector3D shift, Vector3D centre, Vector3 velocity, List<Entity> adrift)
    {
        trip.Group.Leave(adrift);
        _carried.UnionWith(trip.Group.ReleaseTheFloating());   // no tether to the ship once they are out (but for those out of the game)
        if (trip.Wreck && trip.Group.Root.Data.TryGet<RigidBodyData>(out RigidBodyData rolls))
            trip.Group.Root.Data.TryWrite(new RigidBodyData(rolls.LinearVelocity, (Vector3)(axis * 0.3) + new Vector3(0.03f, 0.05f, 0.02f)));
        if (trip.ExitMouth != null)
            watch.Spare(trip.ExitMouth, trip.Group.Members.Concat(adrift), now + 30);
        // Held from the moment its stern is out: never braked while it is still in the opening.
        double wayOut = Math.Min(20, WayOut(trip) / Math.Max(trip.ExitSpeed, 1));
        double slowTo = trip.IsShip && !trip.Early && SlowTo(trip) is var most && most < trip.ExitSpeed ? most : 0, slows = slowTo > 0 ? ArrivalSpeed.Within : 0;
        Crew? crew = trip.Crew != null || trip.Group.People.Any() ? new Crew(trip.Group) : null;
        if (rules.ExitHoldSeconds + wayOut > 0)
            _coasting.Add(new Coasting(trip.Group, velocity, now + wayOut + Math.Max(slows, rules.ExitHoldSeconds), trip.Dampers) { Dock = trip.Dock, TripId = trip.Id, NoSteeringBefore = now + wayOut, Straight = !trip.Wreck, SlowTo = slowTo, Crew = crew });
        else
            trip.Dampers?.Release();
        trip.Arrived = true;
        if (crew != null)
        {
            crew.Moved(now);
            _landing.Add((crew, trip.Id, now + Math.Max(Foothold.Holding, slows > 0 ? wayOut + slows + 1 : 0)));
            if (trip.Crew is { PutBack: > 0 } thrown)
                Log.Write($"Trip {trip.Id}: on the way someone aboard was put back in their place {thrown.PutBack} times (the furthest from {thrown.Furthest:0.00} m).");
        }
        if (trip.Early)
            news.ToAll(new News { Mouth = new MouthNews(-trip.Id, centre - axis * (here.HalfLength + 5), axis, Math.Max(10, here.Width * 0.8), MouthKind.Exit, 0, 0.5) });
        else if (trip.ExitMouth is { } mouth)
        {
            if (Emerges(trip))
            {
                news.ToAll(new News { Passing = Leaving(mouth) });
                _emerging.Add(new Emerging(mouth, trip.Group, here.HalfLength, now + Math.Max(60, WayOut(trip) / Math.Max(trip.ExitSpeed, 1) + 10)) { Trip = trip, Adrift = adrift, SaidAt = now });
            }
            else
                news.ToAll(new News { Touched = new MouthTouched(mouth.Id, centre) });
        }
        WormholeDrive.WormholePlugin.Say($"Trip {trip.Id} out {(trip.Early ? "early" : "at the exit")}.");
        Log.Write($"Trip {trip.Id}: out {(trip.Early ? "early" : "at the exit")}{(trip.Storm is { } was1 ? $", {100 * was1.Lost:0}% of it gone after {was1.Next} blasts ({was1.OnHull} on it), {adrift.Count} pieces adrift" : "")}{(shift.LengthSquared() > 1 ? $", moved {shift.Length():0} m to clear room" : "")}.");
        if (trip.Note is { } note && (trip.Early || note.DropAt != null)) // (out before its note says: another still in there would be taken for it)
            journal.OutEarly(trip.Lane, note);
        if (trip.Drop is { } dropped)
            drops.Say(trip, dropped, centre); // (last: should it fail, they are out all the same)
        Finish(trip, now);
        if (!trip.Early && trip.Drop == null && trip.ExitMouth != null)
            CameOut?.Invoke(trip);
        IsOut?.Invoke(trip, centre);
    }

    private void Finish(Trip trip, double now)
    {
        Drop(trip, now);
        if (trip.Landing != null)
            _releasing.Add((trip.Landing, now + 10));
    }

    private void Drop(Trip trip, double now)
    {
        trip.Crossing?.Cancel();
        trip.Crossing = null;
        trip.Stage = TripStage.Done;
        _trips.Remove(trip);
        _exits.Gone(trip.Id);
        drops.Out(trip, now);
        try
        {
            trip.Gyros?.Release();
        }
        catch (Exception ex)
        {
            Log.Write($"Trip {trip.Id}: not every gyro could be put back as it was: {ex.Message}");
        }
        if (!trip.Arrived)
            trip.Dampers?.Release(); // else they come back on once it has flown clear (Coast)
        if (!_trips.Any(t => t.Lane == trip.Lane))
            ReleaseLane(trip.Lane);
        if (!_emerging.Any(e => e.Trip == trip))
            trip.Seat.Leave(); // (else once it is wholly out of the opening)
    }

    /// <summary>Ships on their way out of an opening: says when the nose breaks its surface, and when the stern is out.</summary>
    private void Emerge(double now)
    {
        EachAlone.Step(_emerging, e =>
        {
            if (e.Group.Alive)
                untouched.Let(e.Mouth.Key, e.Group.Members.Concat(e.Adrift), now);
            // (Someone on foot where there is gravity: no floor carries them until they are out.)
            if (e.Group.Alive && e.Trip is { } on && e.Group.Root.Data.Has<CustomGravity>())
                e.Group.Root.Data.TryWrite(new RigidBodyData((Vector3)(e.Mouth.Door.Axis * on.ExitSpeed), Vector3.Zero));
            double depth = e.Group.Alive ? e.Mouth.Door.Depth(e.Group.Measure(e.Mouth.Door.Axis).Centre) : double.PositiveInfinity;
            if (!e.Touched && e.Group.Alive && depth + e.HalfLength > 0)
            {
                e.Touched = true;
                news.ToAll(new News { Touched = new MouthTouched(e.Mouth.Id, e.Group.Measure(e.Mouth.Door.Axis).Centre) });
            }
            if (depth < e.HalfLength && now < e.Until)
            {
                if (now - e.SaidAt > MouthPassing.Again) // (a long ship that comes out very slowly)
                {
                    e.SaidAt = now;
                    news.ToAll(new News { Passing = Leaving(e.Mouth) });
                }
                return false;
            }
            e.Trip?.Seat.Leave();
            if (!_emerging.Any(o => !ReferenceEquals(o, e) && o.Mouth == e.Mouth))
                news.ToAll(new News { Passing = new MouthPassing(e.Mouth.Id, On: false) });
            return true;
        }, (e, ex) =>
        {
            e.Trip?.Seat.Leave(); // (else its wormhole would stand open for ever)
            Log.Write($"A ship on its way out of wormhole {e.Mouth.Hole.Id} couldn't be followed any further: {ex}");
        });
    }

    private void Coast(double now)
    {
        foreach (Coasting c in _coasting.ToList())
        {
            bool over = now >= c.Until || !c.Group.Alive;
            try
            {
                over |= now >= c.NoSteeringBefore && c.Group.Thrusting(CoastBreak);   // the lightest touch lets them fly off, no tether
                if (!over)
                {
                    c.Dampers?.Hold();
                    c.Group.HoldSpeed(Slowed(c, now), c.Straight && now < c.NoSteeringBefore);
                }
            }
            catch (Exception ex)
            {
                Log.Write($"A ship just out of a wormhole couldn't be kept at its speed: {ex.Message}");
                over = true;
            }
            if (!over)
                continue;
            _coasting.Remove(c);
            c.Dampers?.Release();
            if (c.Dock != null && c.Group.Alive)
                Log.Write($"Trip {c.TripId}: on the server the docked grids are at most {c.Dock.Off().Metres:0.000} m off their places after the exit.");
        }
    }

    /// <summary>How fast a ship just out goes now, and everybody aboard with it.</summary>
    private static Vector3 Slowed(Coasting c, double now)
    {
        if (c.SlowTo <= 0 || now <= c.NoSteeringBefore)
            return c.Velocity;
        if (!c.Slowing)
            c.Crew?.Moved(now); // (held on their feet through it, as through the move out)
        c.Slowing = true;
        double from = c.Velocity.Length(), speed = ArrivalSpeed.At(from, c.SlowTo, now - c.NoSteeringBefore);
        c.Group.Restrain((Vector3D)c.Velocity / from, speed);
        return c.Velocity * (float)(speed / from);
    }

    /// <summary>
    /// Finds travellers in a lane with no trip: left there when the game closed or crashed mid-trip, or by a save made then.
    /// The journal says where their lane comes out.
    /// </summary>
    private void Rescue(WormholeConfig rules, double now)
    {
        // First of all, every time: what a game saved before 0.8.18 left in the old lanes goes to the same lanes in the new place
        // (also whoever comes back into the game later, standing out there).
        _laneCheck.MoveFromOldLanes(lane => journal.EndOf(lane) != null, now);
        ForgetEmptyLanes();
        if (!_spawnsPrevented)
        {
            _spawnsPrevented = true;
            try
            {
                LaneSpawns.Prevent(session, server: true);
            }
            catch (Exception ex)
            {
                Log.Write($"The game may still spawn asteroids where the wormhole lanes are (those in a lane then pass through them): {ex.Message}");
            }
        }
        var busy = _trips.Select(t => t.Lane).ToHashSet();
        foreach (Entity e in session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>()).ToList())
        {
            if (e.Gone() || !e.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            int lane = TransitLanes.LaneAt(at.Position);
            if (lane < 0 || busy.Contains(lane) || Travellers.IsStatic(e))
                continue;
            if (journal.EndOf(lane) is not { } end)
            {
                if (_unknownLanes.Add(lane))
                    Log.Write($"Something is stranded in wormhole lane {lane}, but the journal doesn't say where that lane comes out.");
                continue;
            }
            if (!_lanes.TryTake(lane))
                continue;
            try
            {
                RescueIn(rules, lane, end, e, at, now, busy);
            }
            catch (Exception ex)
            {
                // (Else the lane would stay taken, and whoever is in it there for good. Its note stays: it is needed to bring them out.)
                _lanes.Release(lane);
                _blocked.Remove(lane);
                Log.Write($"Those stranded in lane {lane} couldn't be brought out this time, tried again shortly: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// The notes of lanes nobody is in any more go: else every lane ever used stays in every save, and something that drifts into an old
    /// lane later would be sent out at that lane's old exit. Only once a look finds nothing at all in it: whoever was left behind there
    /// (crew of a ship blown apart, a player who was away) still needs it to be brought out.
    /// </summary>
    private void ForgetEmptyLanes()
    {
        var used = _trips.Select(t => t.Lane).ToHashSet();
        foreach (Entity e in session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>()).ToList())
            if (!e.Gone() && e.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) is var lane and >= 0)
                used.Add(lane);
        foreach (int lane in journal.Lanes.Where(l => !used.Contains(l) && !_lanes.Taken(l)).ToList())
            try
            {
                journal.Forget(lane);
            }
            catch (Exception ex)
            {
                Log.Write($"Lane {lane}: its note couldn't be taken out of the journal ({ex.Message}). It is tried again later.");
                return;
            }
    }

    /// <summary>Brings those stranded in a lane out: on with their saved trip if it can tell, else straight out at their exit.</summary>
    private void RescueIn(WormholeConfig rules, int lane, TripEnd end, Entity e, WorldTransform at, double now, HashSet<int> busy)
    {
        {
            if (GoOn(rules, lane, end, now))
            {
                busy.Add(lane);
                Reblock(lane);
                return;
            }
            Travellers group = Travellers.Gather(session, e);
            group.TakeAlong(session, lane);
            (Spot exit, Spot axis) = end.WayOut();
            ShipProfile size = group.Measure(axis);
            var trip = new Trip(_nextId++, group, lane, at.Orientation)
            {
                ExitSpeed = end.ExitSpeed, Gyros = end.GyrosOff is { } off ? Gyros.LogStranded(group, off) : null,
                Dampers = end.Dampened is { } on ? Dampeners.LogStranded(group, on) : null,
                Stage = TripStage.Leaving, LeavingSince = now, ComeOut = exit, OutAxis = axis, HalfLength = size.HalfLength, Width = size.Width, Early = true,
            };
            trip.Landing = Prepare(trip, ArrivalCentre(trip, exit, axis), axis, now);
            _trips.Add(trip);
            busy.Add(lane);
            Reblock(lane);
            Log.Write($"Bringing {group.Members.Count} stranded in lane {lane} out at their exit.");
        }
    }

    /// <summary>Flies on, from where they are, the ships of a saved world that stand in a lane. False if it can't be told how far they had come.</summary>
    private bool GoOn(WormholeConfig rules, int lane, TripEnd end, double now)
    {
        if (end.Notes is not { Length: > 0 } notes || Reopen == null)
            return false;
        try
        {
            Vector3D axis = Vector3D.Normalize(end.LaneAxis()), middle = TransitLanes.PositionOf(lane);
            bool Here(Entity e) => !e.Gone() && e.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) == lane;
            var ships = new List<(Travellers Group, ShipProfile Size)>();
            var taken = new HashSet<Entity>();
            List<Entity> loose = session.GetEntitiesOfType<CubeGridComponent>().Where(Here).OrderByDescending(g => g.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0)
                .Concat(session.GetEntitiesOfType<CharacterComponent>().Where(Here)).ToList();
            foreach (Entity one in loose)
            {
                if (taken.Contains(one) || ships.Count > 0 && one.TryGet<CharacterComponent>() != null)
                    continue;
                Travellers group = Travellers.Gather(session, one);
                // More there than ever went in: what is small is wreckage, and goes with the ship it is nearest to.
                if (ships.Count >= notes.Length)
                    break;
                taken.UnionWith(group.Members);
                ships.Add((group, group.Measure(axis)));
            }
            if (Resume.Match(notes, ships.Select(s => Vector3D.Dot(s.Size.Centre - middle, axis)).ToList()) is not { } found)
                return false;
            // (Those whose tunnel was ended just before the save come out where that was settled; if that is all of them, the exit doesn't open again.)
            (Mouth entrance, Mouth exit) = found.Select(f => f.Note).FirstOrDefault(n => n.DropAt == null) is { } going ? Reopen(going, end) : default;
            double since = now - found.Select(f => f.Note.Entered + f.Elapsed).Average();
            var all = ships.Select(s => s.Group).ToList();
            for (int i = 0; i < ships.Count; i++)
            {
                (TripNote note, double elapsed) = found[i];
                (Travellers group, ShipProfile size) = ships[i];
                group.TakeAlong(session, lane, all.Where(g => g != group).ToList());
                if (note.DropAt is { } spot)
                {
                    DropAfterLoad(group, size, lane, note, spot, axis, end.Exit, now);
                    continue;
                }
                WorldTransform led = group.Root.Data.GetWorldTransform();
                Quaternion way = Flying.Frame(axis), lean = Flying.At(note.Course, elapsed, 0, way, new Pose(default, Quaternion.Identity), still: note.Still).Turn, back = Quaternion.Inverse(lean);
                double started = now - elapsed;
                Quaternion was = Quaternion.Normalize(back * led.Orientation);
                bool ship1 = group.Root.TryGet<CubeGridComponent>() != null;
                Vector3D? place = note.Aside is { } aside ? PlaceIn(group, aside, note.Radius, exit, size.Width) : null;
                var ride = new RideNews(_nextId++, lane, axis, entrance.Id, exit.Id, -axis * (size.HalfLength + Doorway.Deep(note.Radius)), Inside(size.HalfLength, exit),
                    note.Radius, note.Radius, Math.Max(1, note.Cruise + note.SpeedIn), note.ExitSpeed, note.Kilometres, note.Seconds, elapsed)
                {
                    Middle = Vector3D.Transform(size.Centre - led.Position, Quaternion.Inverse(led.Orientation)), Start = note.Along(note.Entered), Dark = note.Dark, ExitAt = exit.Door.Centre, Place = place is { } told ? told : null, Steers = !note.Dark || rules.DarkSteering, Alone = group.Root.TryGet<CubeGridComponent>() == null,
                    Flies = !note.Still && rules.TunnelFlight && !note.Wreck && ship1 && TunnelFlight.Flies(note.Seconds),
                    Wide = TunnelFlight.TooWide(note.Radius, size.Width / 2), Begins = note.Begins, Route = note.Route,
                    Still = note.Still && ship1 && !note.Wreck ? note.Course : null,
                };
                var crew = new Crew(group);
                var trip = new Trip(ride.Id, group, lane, Frame(axis, group.Root))
                {
                    Note = note, News = ride with { Age = 0 }, Crew = crew, StartedAt = started, Cruise = note.Cruise, Still = note.Still, TunnelRadius = note.Radius, EntranceId = entrance.Key, Course = note.Course,
                    Bubble = Bubble.Round(group.Hull(size.Centre, way)), TunnelSince = since, Way = note.Begins is { } begun ? SharedWay.Again(begun, note.Route ?? 0, since, started, note.Home, note.Radius) : null, Wreck = note.Wreck, Righting = ship1 && !note.Wreck ? Righted(ride.Id, group, was, way, elapsed + Settled, note.Seconds, 2 * exit.Cycle.Radius) : Righting.None(was), FromMiddle = Vector3D.Transform(led.Position - size.Centre, back),
                    ExitSpeed = note.ExitSpeed, Gyros = Gyros.LogStranded(group, note.GyrosOff), Dampers = Dampeners.LogStranded(group, note.Dampened),
                    Voyage = new Voyage(exit.Hole.Way(entrance, exit), started, double.MaxValue, note.Seconds, note.Dark && !rules.DarkSteering ? double.PositiveInfinity : rules.GraceSeconds, rules.SteerHoldSeconds),
                    Hole = exit.Hole, ExitMouth = exit, HalfLength = size.HalfLength, Width = size.Width, Place = place ?? default,
                };
                // The dark passage goes on where it was: its strikes still to come come, those gone by don't come again (else saving and
                // loading in there would spare a ship its damage).
                if (note.Dark && rules.DarkDamage > 0 && ship1 && !note.Wreck)
                {
                    DarkPassage.Storm storm = _dark.Gather(group, 2 * size.HalfLength, note.Seconds, DarkShare(rules));
                    while (storm.Next < storm.Ordeal.Blasts && storm.Ordeal.When(storm.Next, 0.5) < elapsed)
                        storm.Next++;
                    storm.Before = storm.Ordeal.MayBeLost(elapsed); // (its hull now is what was left: no catching up past what the trip may cost)
                    trip.Storm = storm;
                }
                trip.Seat.Take(exit.Hole.Riders);
                _trips.Add(trip);
                crew.Moved(now);
                Fly(trip, rules, now, 1 / 60.0);
                news.ToPeople(group.People, new News { Ride = ride });
                Log.Write($"Trip {trip.Id}: goes on from the saved game in lane {lane}, {elapsed:0.0} of {note.Seconds:0.0} s on its way.");
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Write($"The trip saved in lane {lane} can't go on, the ship comes out at its exit: {ex}");
            foreach (Trip half in _trips.Where(t => t.Lane == lane).ToList())
            {
                _trips.Remove(half);
                drops.Out(half, now);
                half.Seat.Leave(); // (else its exit would stand open for ever)
            }
            return false;
        }
    }

    /// <summary>A save caught it between the moment its tunnel was ended and coming out: it comes out where that was settled.</summary>
    private void DropAfterLoad(Travellers group, ShipProfile size, int lane, TripNote note, Vector3D spot, Vector3D axis, Vector3D exit, double now)
    {
        // (It stands in there the way its lane lies, and goes on the way its note says.)
        var trip = new Trip(_nextId++, group, lane, Frame(axis, group.Root))
        {
            ExitSpeed = note.ExitSpeed, Gyros = Gyros.LogStranded(group, note.GyrosOff), Dampers = Dampeners.LogStranded(group, note.Dampened), HalfLength = size.HalfLength, Width = size.Width, Wreck = note.Wreck, Note = note,
        };
        Fall(trip, new DropPlan(note.DropWhy ?? DropWhy.Shut, DropSpots.Ball(size.HalfLength, size.Width / 2), 0, note.Entrance, note.Dark ? null : exit), spot, Vector3D.Normalize(note.DropAxis is { } way ? way : axis), now);
        _trips.Add(trip);
        Log.Write($"Trip {trip.Id}: the saved game had it dropped out of its tunnel, and out it comes ({note.DropWhy}).");
    }

    /// <summary>Facing along <paramref name="axis"/>, keeping the root's up as near as it can.</summary>
    private static Quaternion Frame(Vector3D axis, Entity root)
    {
        Vector3 forward = Vector3.Normalize((Vector3)axis);
        Vector3 up = root.Data.TryGet<WorldTransform>(out WorldTransform at) ? Vector3.Transform(Vector3.Up, at.Orientation) : Vector3.Up;
        if (MathF.Abs(Vector3.Dot(up, forward)) > 0.95f)
            up = Perpendicular(forward);
        return Quaternion.CreateFromForwardUp(forward, Vector3.Normalize(up - forward * Vector3.Dot(up, forward)));
    }

    private static Vector3 Perpendicular(Vector3 v) => MathF.Abs(v.Y) < 0.9f ? Vector3.Up : Vector3.Right;
}
