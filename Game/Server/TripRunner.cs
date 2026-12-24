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
internal sealed class TripRunner(Session session, Func<WormholeConfig> config, ServerNews news, MouthWatch watch, TripJournal journal, Untouched untouched)
{
    private const float SteerThreshold = 0.2f;
    private const float CoastBreak = 0.03f;
    private const double AlignSeconds = 8, StuckSeconds = 45; // a ship that went in askew turns to face forward; a trip that can't find room is forced out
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
    private const double ClearFirst = 8, TellFirst = 1.2; // seconds before a ship comes out: nobody goes in there any more, and everyone is told
    private readonly TransitLanes _lanes = new(journal.NextLane);
    private readonly LaneCheck _laneCheck = new(session);
    /// <summary>Lanes something stood in when they were taken: those in them pass through it (TransitLanes.PassageOf).</summary>
    private readonly HashSet<int> _blocked = new();
    private bool _spawnsPrevented;
    private readonly List<(Landing Landing, double Until)> _releasing = new();
    private readonly HashSet<int> _unknownLanes = new();
    /// <summary>When each mouth is clear of the last ship that came out of it.</summary>
    private readonly Dictionary<long, double> _clearAt = new();
    private long _nextId = 1;

    /// <summary>Opens the wormhole of a saved trip again: its entrance, long shut, and its exit.</summary>
    public Func<TripNote, TripEnd, (Mouth Entrance, Mouth Exit)>? Reopen { get; set; }
    /// <summary>Says whether a ship is on its way in through a mouth: at a station gate nobody comes out meanwhile.</summary>
    public Func<long, bool> GoingIn { get; set; } = _ => false;
    /// <summary>The first ship on its way to an exit that isn't open yet is near enough to it.</summary>
    public event Action<Mouth>? Nearing;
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
        var path = JumpPath.Between(mouth.Door.Centre, exit.Door.Centre);
        bool dark = mouth.Hole.DarkSeconds != null;
        double grace = dark && !rules.DarkSteering ? double.PositiveInfinity : rules.GraceSeconds;
        // (Not so short that its exit, only now opening, couldn't have formed by the end of it.)
        double least = new ExitCue(exit.Cycle.OpeningSeconds, rules.ExitSpareSeconds).Least(exit.Age(now));
        Voyage voyage = mouth.Hole.DarkSeconds is { } dread
            ? new Voyage(path, now, double.MaxValue, dread, grace, rules.SteerHoldSeconds)
            : new Voyage(path, now, 1e6 / rules.SecondsPer1000Km, Math.Max(rules.MinTripSeconds, least), grace, rules.SteerHoldSeconds);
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
                dampers.Join(held);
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
            Quaternion straight = ship && !wreck ? Straighten.Target(turned, way, ShipOpener.UpAboard(group.Root.Get<CubeGridComponent>())) : turned, righted = Straighten.Turn(turned, straight);
            ShipProfile flown = group.Measure(axis, righted);
            // Its place among the others in there: behind them all, out of sight in the mist at first, and then it catches up.
            var hull = group.Hull(profile.Centre, way);
            if (Flying.Turn(turned, straight).Length() > 0.05f)
                hull.AddRange(group.Hull(profile.Centre, way, righted)); // (room for it as it came and as it goes)
            Bubble bubble = Bubble.Round(hull);
            Course course = Course.Join(shared.Where(t => t.Bubble != null).Select(t => (t.Course, t.Bubble!)).ToList(), bubble, voyage.Seconds, mouth.Cycle.Radius, flown.HalfLength, (int)(id * 7 % 64),
                speedIn - cruise, speed - cruise);
            double since = shared.Count > 0 ? shared[0].TunnelSince : now;
            double start = cruise * (now - since) + course.Along(0, false);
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
            var dock = DockedGrids.Capture(session, group.Root, group.Grids);
            WorldTransform led;
            if (dock != null)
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
            if (_blocked.Contains(lane))
                untouched.Let(TransitLanes.PassageOf(lane), group.Members, now); // (in the same moment: not one step of the world in there as something solid)
            var crew = new Crew(group);
            crew.Moved(now);
            try
            {
                // (Again, now that its course is known: so that a save made on the way can be flown on from.)
                TripEnd known = journal.EndOf(lane)!;
                var note = new TripNote(now - since, voyage.Seconds, cruise, course.Home, course.Behind, course.Wide, course.Size, course.Seed, course.SpeedIn, course.SpeedOut, dark,
                    mouth.Door.Centre, mouth.Cycle.Radius, speed, path.Distance / 1000, gyros.OffSpots.ToArray(), dampers.Names) { Wreck = wreck, Still = still };
                journal.Record(lane, known with { Notes = [.. shared.Count > 0 ? known.Notes ?? [] : [], note] }, _lanes.Next);
            }
            catch (Exception ex)
            {
                Log.Write($"A save made during this trip will bring the ship straight out at its exit: {ex.Message}");
            }
            var ride = new RideNews(id, lane, mouth.Door.Axis, mouth.Id, exit.Id, mouth.Door.Centre - profile.Centre, Emerges(mouth.Hole, early: false) ? Inside(flown.HalfLength, exit) : -Clear(flown.HalfLength),
                mouth.Cycle.Radius, exit.Cycle.Radius, speedIn, speed, path.Distance / 1000, voyage.Seconds, 0)
            {
                Middle = Vector3D.Transform(to.Position - led.Position, Quaternion.Inverse(led.Orientation)), Start = start, Dark = dark, Alone = !ship, ExitAt = exit.Door.Centre, Steers = !double.IsPositiveInfinity(grace),
                Flies = !still && rules.TunnelFlight && !wreck && ship && TunnelFlight.Flies(voyage.Seconds),
                Wide = TunnelFlight.TooWide(Math.Min(mouth.Cycle.Radius, exit.Cycle.Radius), flown.Width / 2),
                Still = still && ship && !wreck ? course : null, // (someone alone flies freely once up with the others; a wreck rolls its own way)
            };
            trip = new Trip(id, group, lane, frame)
            {
                Dock = dock, Crossing = entry,
                News = ride, Crew = crew, StartedAt = now, Wreck = wreck, Dampers = dampers, Cruise = cruise, Still = still, TunnelRadius = mouth.Cycle.Radius,
                Storm = dark && rules.DarkDamage > 0 ? _dark.Gather(group, 2 * flown.HalfLength, voyage.Seconds, DarkShare(rules)) : null, EntranceId = mouth.Key, Course = course, Bubble = bubble, TunnelSince = since,
                Turned = led.Orientation, Straight = straight, FromMiddle = led.Position - to.Position, ExitSpeed = speed, Gyros = gyros, Voyage = voyage, Hole = mouth.Hole, ExitMouth = exit, HalfLength = flown.HalfLength, Width = flown.Width,
            };
        }
        catch (Exception ex)
        {
            // All or none: whoever was moved already goes back to the others.
            Log.Write($"Trip not started, the ship couldn't be taken in whole: {ex}");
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
        mouth.Hole.Riding++;
        _trips.Add(trip);
        WormholeDrive.WormholePlugin.Say($"Trip {trip.Id} begins: {group.Members.Count} travelling {path.Distance / 1000:0} km, {voyage.Seconds:0} s.");
        Log.Write($"Trip {trip.Id}{(dark ? " (dark)" : "")}{(trip.Still ? " (held steady)" : "")}: {group.Members.Count} travelling {path.Distance / 1000:0} km in lane {lane}{(shared.Count > 0 ? $" behind {shared.Count} more ({-trip.Course.Home:0} m back)" : "")}, {voyage.Seconds:0.0} s, in at {speedIn:0} m/s, out at {speed:0}, {gyros.Count} gyros off, set up in {System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0.0} ms.");
        if (entry == null)
            Fly(trip, rules, now, 1 / 60.0);
        news.ToPeople(group.People, new News { Ride = trip.News });
        return true;
    }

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
        _trips.Where(t => t.Hole == mouth.Hole && t.EntranceId == mouth.Key && t.Stage != TripStage.Done && TransitLanes.MayJoin(t.Cruise, now - t.TunnelSince, seconds))
            .GroupBy(t => t.Lane)
            // Only a tunnel every ship in which it may share: one that is no longer allied (it changed hands on the way) would be left out
            // of where the newcomer is placed, and the two would stand in the same spot.
            .Where(l => _trips.Where(o => o.Lane == l.Key && o.Stage != TripStage.Done).All(o => Sharing.Together(rules.TunnelSharing, GateLinks.Allied(session, o.Group.Root, group.Root))))
            .OrderByDescending(l => l.First().TunnelSince).FirstOrDefault()?.ToList() ?? []; // (two who may not share, each with friends of their own: then one lane of them)

    public void Tick(double now, double seconds)
    {
        WormholeConfig rules = config();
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
                    if (trip.Stage == TripStage.Riding)
                        BeginLeaving(trip, rules, now, early: false);
                    else
                        Finish(trip, now);
                }
                catch (Exception again)
                {
                    Log.Write($"Trip {trip.Id} couldn't be ended cleanly: {again.Message}. Its lane will be checked for strays.");
                    Drop(trip);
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
        foreach (var item in _landing.ToList())
        {
            item.Crew.Keep(now, seconds);
            if (now < item.Until && item.Crew.Group.Alive)
                continue;
            _landing.Remove(item);
            if (item.Crew.PutBack > 0)
                Log.Write($"Trip {item.Trip}: after the exit, someone aboard was put back in their place {item.Crew.PutBack} times (the furthest from {item.Crew.Furthest:0.00} m).");
        }
        foreach (var item in _releasing.Where(r => r.Until <= now).ToList())
        {
            item.Landing.Dispose();
            _releasing.Remove(item);
        }
        if (_carried.Count > 0 && now - _carriedAt > 1)
        {
            _carriedAt = now;
            LetGoOfThoseBack();
        }
        if (now - _checkedStrandedAt > StrandedCheckEvery)
        {
            _checkedStrandedAt = now;
            foreach (long clear in _clearAt.Where(m => m.Value < now).Select(m => m.Key).ToList())
                _clearAt.Remove(clear);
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
    /// The dampeners held off now for ships just out and coasting clear of their exit. Their trip is over and out of the journal's
    /// lanes, so a save notes these instead (<see cref="DampenerRestore"/>).
    /// </summary>
    public List<HeldOff> HeldOffNow() => _coasting.SelectMany(c => c.Dampers?.HeldNow() ?? []).ToList();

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
            double k = Math.Clamp((t - 1.0) / AlignSeconds, 0, 1);
            turned = Quaternion.Slerp(trip.Turned, trip.Straight, (float)(k * k * (3 - 2 * k)));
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
        trip.Plan = new TunnelFlight(flight, n.Radius, n.ExitRadius, (int)(n.Id & 15), trip.Width / 2, trip.HalfLength);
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
                Log.Write($"Trip {trip.Id}: docked crossing failed: {move.Failure}");
                if (move.Landed == null || ++trip.ExitFailures >= 3)
                {
                    // The existing stranded-lane recovery owns any remaining travellers.
                    Finish(trip, now);
                }
                // On exit keep the lane and landing reservation. Re-evaluate the
                // live group on the next tick, including any genuine undocking.
                return;
            }
            if (move.Landed is { } landed)
            {
                landed(now);
                try
                {
                    var check = new DockReport(trip.Id, move.Assembly, trip.Group.People, now);
                    if (!check.Finished(session, now, untouched.All, _emerging.Any(e => e.Trip == trip)))
                        _dockChecks.Add(check);
                }
                catch (Exception ex) { Log.Write($"Trip {trip.Id} dock report unavailable: {ex.Message}"); }
                return;
            }
            trip.Crew?.Moved(now);
        }
        trip.Crew?.Keep(now, seconds);
        PassThroughLane(trip, now);
        Fly(trip, rules, now, 0);
        if (trip.ExitMouth is { Waiting: true } shut && !trip.Early && trip.Voyage is { } bound && new ExitCue(shut.Cycle.OpeningSeconds, rules.ExitSpareSeconds).Due(bound.Remaining(now)))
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
        if (trip.Stage == TripStage.Leaving && now - trip.LeavingSince > StuckSeconds)
        {
            Log.Write($"Trip {trip.Id}: no room to come out after {StuckSeconds:0} s, brought out where it is.");
            trip.Landing?.Dispose();
            trip.Landing = null;
            Arrive(trip, rules, now);
            return;
        }
        if (trip.Stage != TripStage.Leaving || trip.Landing != null && !trip.Landing.Poll(now))
            return;
        if (trip.Landing is { NoRoom: true } full && trip.Looked < 3)
        {
            // Never into something solid: looked for further and further out, while the ship waits in the tunnel.
            trip.Looked++;
            full.Dispose();
            Log.Write($"Trip {trip.Id}: no room at the far end, looking further out.");
            trip.Landing = Prepare(trip, ArrivalCentre(trip, trip.ComeOut, trip.OutAxis), trip.OutAxis, now, RoomSearch * (1 + trip.Looked));
            return;
        }
        // Never out of one that is still forming (the world was saved and loaded just before it, or the rules were changed): the ship waits in the tunnel.
        if (trip.ExitMouth is { } forming && !trip.Early && forming.Cycle.PhaseAt(forming.Age(now)) == MouthPhase.Opening)
            return;
        // One at a time out of a mouth: the next waits in the tunnel until the last has cleared it.
        if (trip.ExitMouth is { } way && !trip.Early && (_clearAt.TryGetValue(way.Id, out double clear) && now < clear || way.Kind == MouthKind.Gate && GoingIn(way.Id)))
            return;
        Arrive(trip, rules, now);
        if (trip.ExitMouth != null && !trip.Early)
            _clearAt[trip.ExitMouth.Id] = now + Math.Min(15, WayOut(trip) / Math.Max(trip.ExitSpeed, 1) + 1);
    }

    /// <summary>A warhead has collapsed a wormhole: everyone riding it is dropped where they had got to, out in open space.</summary>
    public void LoseInSpace(Wormhole hole, double now)
    {
        WormholeConfig rules = config();
        foreach (Trip trip in _trips.Where(t => t.Hole == hole && t.Stage == TripStage.Riding && t.Voyage != null).ToList())
        {
            BeginLeaving(trip, rules, now, early: true);
            Log.Write($"Trip {trip.Id}: dropped out {trip.Voyage!.Progress(now) * 100:0}% of the way, the wormhole collapsed.");
        }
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
            Vector3D at = trip.Voyage.PositionAt(now);
            if (trip.Hole?.DarkSeconds != null)
            {
                // The dark passage never lets out where you aimed: it throws you out somewhere near, further the longer you were in.
                double spread = Math.Clamp(trip.Voyage.MetresTravelled(now) * 0.08, 250, 8000) * _chance.NextDouble();
                double z = 2 * _chance.NextDouble() - 1, a = 2 * Math.PI * _chance.NextDouble(), r = Math.Sqrt(1 - z * z);
                at += new Vector3D(r * Math.Cos(a), r * Math.Sin(a), z) * spread;
            }
            trip.ComeOut = at;
            trip.OutAxis = trip.Voyage.Path.Direction;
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

    /// <summary>
    /// Where the middle of the ship goes. It starts behind the opening, still out of sight in the mist inside, so it is seen to come
    /// flying out of it, and those aboard see through the ring what they are flying into. Where it steered out, it starts wholly in front.
    /// </summary>
    private static Vector3D ArrivalCentre(Trip trip, Vector3D mouth, Vector3D axis)
    {
        return mouth + Vector3D.Normalize(axis) * (Emerges(trip) && trip.ExitMouth is { } exit ? -Inside(trip.HalfLength, exit) : Clear(trip.HalfLength));
    }

    /// <summary>How far behind the opening the middle of a ship is as it starts to come out.</summary>
    private static double Inside(double halfLength, Mouth exit) => halfLength + Doorway.Deep(exit.Cycle.Radius);
    /// <summary>How far a ship flies from where it is let out until its stern is out of the opening.</summary>
    private static double WayOut(Trip trip) => Emerges(trip) && trip.ExitMouth is { } exit ? Inside(trip.HalfLength, exit) + trip.HalfLength : 0;
    private static bool Emerges(Wormhole? hole, bool early) => !early && hole != null;
    private static bool Emerges(Trip trip) => Emerges(trip.Hole, trip.Early);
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
        ShipProfile here = trip.Group.Measure(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame));
        trip.Group.Gather(here.Centre, Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame), here.HalfLength);
        int own = trip.Group.Members.Count;
        trip.Group.TakeAlong(session, trip.Lane, _trips.Where(t => t != trip && t.Lane == trip.Lane).Select(t => t.Group).ToList());
        Vector3D axis = Vector3D.Normalize(trip.OutAxis);
        Vector3D shift = trip.Landing is { } looked && !Emerges(trip) ? looked.Shift : Vector3D.Zero; // out of an opening it comes through the middle of it
        Vector3D centre = ArrivalCentre(trip, trip.ComeOut, axis) + shift;

        // (The players' games draw the sky in the exit by the same rule before the ship is out: Rules/FarSky.cs.)
        Quaternion outFrame = trip.ExitMouth != null && Flying.Turns(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame), axis)
            ? Flying.Out(Vector3D.Transform(new Vector3D(0, 0, -1), trip.Frame), axis, trip.Frame) : trip.Frame;
        var velocity = (Vector3)(axis * trip.ExitSpeed);
        // What was blown off it comes out with it and drifts on as it did; only the ship and its crew are flown out.
        List<Entity> adrift = trip.Group.Members.Skip(own).ToList();
        var from = new WorldTransform(here.Centre, trip.Frame);
        var to = new WorldTransform(centre, outFrame);
        var dock = DockedGrids.Capture(session, trip.Group.Root, trip.Group.Grids);
        if (dock == null)
            trip.Group.Move(from, to, velocity, adrift);
        else
        {
            // Saved trips can resume without an in-memory entrance snapshot.
            if (trip.Dock is { } original && original.SameMembers(dock))
                dock = original;
            var exit = new DockedMove(dock, now, arrived => Landed(trip, rules, arrived, here, axis, shift, centre, velocity, adrift));
            exit.Queue(session, trip.Group, from, to, velocity, adrift);
            trip.Crossing = exit;
        }
        // In the same moment: a single step of the world in there as something solid would cost it most of its speed.
        if (trip.ExitMouth is { } through && Emerges(trip))
            untouched.Let(through.Key, trip.Group.Members, now);
        else
            // Out anywhere else (steered out, thrown out of the dark passage, rescued): where no room was found it may stand in rock
            // or a ship. It passes through it until it is clear, as out of a mouth, never shoved out of it by the game.
            untouched.Let(TransitLanes.PassageOf(trip.Lane), trip.Group.Members, now);
        if (trip.Crossing == null)
            Landed(trip, rules, now, here, axis, shift, centre, velocity, adrift);
    }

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
        if (rules.ExitHoldSeconds + wayOut > 0)
            _coasting.Add(new Coasting(trip.Group, velocity, now + wayOut + rules.ExitHoldSeconds, trip.Dampers) { NoSteeringBefore = now + wayOut, Straight = !trip.Wreck });
        else
            trip.Dampers?.Release();
        trip.Arrived = true;
        if (trip.Crew != null || trip.Group.People.Any())
        {
            var crew = new Crew(trip.Group);
            crew.Moved(now);
            _landing.Add((crew, trip.Id, now + Foothold.Holding));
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
                _emerging.Add(new Emerging(mouth, trip.Group, here.HalfLength, now + 60) { Trip = trip, Adrift = adrift });
            }
            else
                news.ToAll(new News { Touched = new MouthTouched(mouth.Id, centre) });
        }
        WormholeDrive.WormholePlugin.Say($"Trip {trip.Id} out {(trip.Early ? "early" : "at the exit")}.");
        Log.Write($"Trip {trip.Id}: out {(trip.Early ? "early" : "at the exit")}{(trip.Storm is { } was1 ? $", {100 * was1.Lost:0}% of it gone after {was1.Next} blasts ({was1.OnHull} on it), {adrift.Count} pieces adrift" : "")}{(shift.LengthSquared() > 1 ? $", moved {shift.Length():0} m to clear room" : "")}.");
        Finish(trip, now);
    }

    private void Finish(Trip trip, double now)
    {
        Drop(trip);
        if (trip.Landing != null)
            _releasing.Add((trip.Landing, now + 10));
    }

    private void Drop(Trip trip)
    {
        trip.Crossing?.Cancel();
        trip.Crossing = null;
        trip.Stage = TripStage.Done;
        _trips.Remove(trip);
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
        if (trip.Hole != null && !_emerging.Any(e => e.Trip == trip))
            trip.Hole.Riding = Math.Max(0, trip.Hole.Riding - 1); // (else once it is wholly out of the opening)
    }

    /// <summary>Ships on their way out of an opening: says when the nose breaks its surface, and when the stern is out.</summary>
    private void Emerge(double now)
    {
        foreach (Emerging e in _emerging.ToList())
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
                continue;
            _emerging.Remove(e);
            if (e.Trip?.Hole is { } hole)
                hole.Riding = Math.Max(0, hole.Riding - 1);
            if (!_emerging.Any(o => o.Mouth == e.Mouth))
                news.ToAll(new News { Passing = new MouthPassing(e.Mouth.Id, On: false) });
        }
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
                    c.Group.HoldSpeed(c.Velocity, c.Straight && now < c.NoSteeringBefore);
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
        }
    }

    /// <summary>
    /// Finds travellers in a lane with no trip: left there when the game closed or crashed mid-trip, or by a save made then.
    /// The journal says where their lane comes out.
    /// </summary>
    private void Rescue(WormholeConfig rules, double now)
    {
        // First of all, every time: what a game saved before 0.8.18 left in the old lanes goes to the same lanes in the new place
        // (also whoever comes back into the game later, standing out there).
        _laneCheck.MoveFromOldLanes(lane => journal.EndOf(lane) != null);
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
            ShipProfile size = group.Measure(end.Axis);
            var trip = new Trip(_nextId++, group, lane, at.Orientation)
            {
                ExitSpeed = end.ExitSpeed, Gyros = end.GyrosOff is { } off ? Gyros.LogStranded(group, off) : null,
                Dampers = end.Dampened is { } on ? Dampeners.LogStranded(group, on) : null,
                Stage = TripStage.Leaving, LeavingSince = now, ComeOut = end.Exit, OutAxis = end.Axis, HalfLength = size.HalfLength, Width = size.Width, Early = true,
            };
            trip.Landing = Prepare(trip, ArrivalCentre(trip, end.Exit, end.Axis), end.Axis, now);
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
            Vector3D axis = Vector3D.Normalize(end.Axis), middle = TransitLanes.PositionOf(lane);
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
            (Mouth entrance, Mouth exit) = Reopen(found[0].Note, end);
            double since = now - found.Select(f => f.Note.Entered + f.Elapsed).Average();
            var all = ships.Select(s => s.Group).ToList();
            for (int i = 0; i < ships.Count; i++)
            {
                (TripNote note, double elapsed) = found[i];
                (Travellers group, ShipProfile size) = ships[i];
                group.TakeAlong(session, lane, all.Where(g => g != group).ToList());
                WorldTransform led = group.Root.Data.GetWorldTransform();
                Quaternion way = Flying.Frame(axis), lean = Flying.At(note.Course, elapsed, 0, way, new Pose(default, Quaternion.Identity), still: note.Still).Turn, back = Quaternion.Inverse(lean);
                double started = now - elapsed;
                Quaternion was = Quaternion.Normalize(back * led.Orientation);
                bool ship1 = group.Root.TryGet<CubeGridComponent>() != null;
                var ride = new RideNews(_nextId++, lane, axis, entrance.Id, exit.Id, -axis * (size.HalfLength + Doorway.Deep(note.Radius)), Inside(size.HalfLength, exit),
                    note.Radius, note.Radius, Math.Max(1, note.Cruise + note.SpeedIn), note.ExitSpeed, note.Kilometres, note.Seconds, elapsed)
                {
                    Middle = Vector3D.Transform(size.Centre - led.Position, Quaternion.Inverse(led.Orientation)), Start = note.Along(note.Entered), Dark = note.Dark, ExitAt = exit.Door.Centre, Steers = !note.Dark || rules.DarkSteering, Alone = group.Root.TryGet<CubeGridComponent>() == null,
                    Flies = !note.Still && rules.TunnelFlight && !note.Wreck && ship1 && TunnelFlight.Flies(note.Seconds),
                    Wide = TunnelFlight.TooWide(note.Radius, size.Width / 2),
                    Still = note.Still && ship1 && !note.Wreck ? note.Course : null,
                };
                var crew = new Crew(group);
                var trip = new Trip(ride.Id, group, lane, Frame(axis, group.Root))
                {
                    News = ride with { Age = 0 }, Crew = crew, StartedAt = started, Cruise = note.Cruise, Still = note.Still, TunnelRadius = note.Radius, EntranceId = entrance.Key, Course = note.Course,
                    Bubble = Bubble.Round(group.Hull(size.Centre, way)), TunnelSince = since, Wreck = note.Wreck, Turned = was, Straight = ship1 && !note.Wreck ? Straighten.Target(was, way, ShipOpener.UpAboard(group.Root.Get<CubeGridComponent>())) : was, FromMiddle = Vector3D.Transform(led.Position - size.Centre, back),
                    ExitSpeed = note.ExitSpeed, Gyros = Gyros.LogStranded(group, note.GyrosOff), Dampers = Dampeners.LogStranded(group, note.Dampened),
                    Voyage = new Voyage(JumpPath.Between(entrance.Door.Centre, exit.Door.Centre), started, double.MaxValue, note.Seconds, note.Dark && !rules.DarkSteering ? double.PositiveInfinity : rules.GraceSeconds, rules.SteerHoldSeconds),
                    Hole = exit.Hole, ExitMouth = exit, HalfLength = size.HalfLength, Width = size.Width,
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
                exit.Hole.Riding++;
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
                if (half.Hole is { } hole) // (else its exit would stand open for ever)
                    hole.Riding = Math.Max(0, hole.Riding - 1);
            }
            return false;
        }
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
