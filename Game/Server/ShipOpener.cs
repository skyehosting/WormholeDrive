using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>A ship's wormhole being planned: the far end is loading and being checked for room.</summary>
/// <param name="Forward">The way the wormhole leads.</param>
/// <param name="Ahead">Where it opens, seen from the ship: the same way, or the opposite when it opens with its back to the ship.</param>
/// <param name="Landing">The far end of one that goes straight ahead. Null for one that goes to a place: that one has a <see cref="Finder"/>.</param>
internal sealed record Plot(WormholeDriveComponent Drive, Travellers Group, Vector3D Forward, Vector3D Ahead, double Radius, JumpQuote Quote, Landing? Landing)
{
    /// <summary>The place it goes to; null: straight ahead.</summary>
    public FlightGoal? Goal { get; init; }
    public ExitFinder? Finder { get; init; }

    public void LetGo()
    {
        Landing?.Dispose();
        Finder?.Dispose();
    }
}

/// <summary>A wormhole that can open now.</summary>
/// <param name="Way">From where its entrance stands to where its exit will.</param>
/// <param name="Into">The way ships fly into it.</param>
/// <param name="Out">The way they come out: the same, straight ahead.</param>
internal readonly record struct Opening(Plot Plot, WayRound Way, Vector3D Into, Vector3D Out, JumpQuote Quote);

/// <summary>
/// Opens wormholes for ships: checks the jump can be made, plans where it comes out, then opens its near end, 100 m in
/// front of the ship (more if it is moving, so it can't overshoot the opening while it forms).
/// </summary>
internal sealed class ShipOpener(Session session, Func<WormholeConfig> config, Planets planets)
{
    /// <summary>How long an opening takes to form before it admits ships. Same as the server's mouth cycle.</summary>
    public const double FormingSeconds = MouthCycle.ShipOpeningSeconds;

    private readonly List<Plot> _plots = new();

    /// <summary>The openings that stand (or are about to): none may open in another.</summary>
    public Func<IReadOnlyCollection<(Vector3D Centre, double Radius)>> Standing { get; set; } = () => [];
    private const double ExitGoesOn = 20_000; // metres an exit may be put further on to stand clear

    /// <summary>The place a drive's next wormhole goes to; null: straight ahead, as far as its slider says.</summary>
    public Func<WormholeDriveComponent, FlightGoal?> GoalOf { get; set; } = _ => null;
    /// <summary>What there is in space now; asked only for jumps to a place.</summary>
    public Space? Space { get; set; }

    public bool Plotting(WormholeDriveComponent drive) => _plots.Any(p => p.Drive == drive);

    /// <summary>Checks a jump and starts planning it. False, with the reason for the pilot, when it can't be made.</summary>
    /// <param name="lastly">Asked when nothing else stands in the way: a reason not to after all.</param>
    /// <param name="backwards">For testing: in front of the ship as ever, but with its back to it, so flying on goes in from behind.</param>
    /// <param name="straight">Straight ahead, whatever place is picked. Backwards always goes that way.</param>
    public bool TryPlot(WormholeDriveComponent drive, DrivePower power, double now, bool backwards, bool straight, Func<string?> lastly, out string why)
    {
        WormholeConfig rules = config().For(drive.Size);
        Entity grid = drive.Grid.Entity;
        if (Travellers.IsStatic(grid))
            return Fail("This generator is on a station. Pick a station to link to instead.", out why);
        if (TransitLanes.LaneAt(grid.Data.GetWorldTransform().Position) >= 0)
            return Fail("Already inside a wormhole.", out why);
        if (Travellers.IsHeld(session, grid))
            return Fail("Undock from the station first.", out why);
        Travellers group = Travellers.Gather(session, grid);
        if (group.HasStatic)
            return Fail("Undock from the station first.", out why);

        Vector3D ahead = Heading(drive), forward = backwards ? -ahead : ahead;
        ShipProfile ship = group.Measure(forward);
        double width = Math.Max(ship.Width, 2);
        if (!rules.LetsThrough(ship.Width))
            return Fail(TooLarge(width, rules), out why);
        double radius = rules.MouthFor(ship.Width, drive.WormholeScale) / 2;
        FlightGoal? goal = backwards || straight ? null : GoalOf(drive);
        double km = (goal == null ? NextJump.Ahead(drive.JumpKm, rules) : Next(drive)).Kilometres;

        foreach (PlanetReach planet in planets.All(now))
            if ((ship.Centre - planet.Centre).Length() < planet.GravityRadius)
                return Fail($"Can't open a wormhole inside {planet.Name}'s gravity.", out why);
        if (goal != null)
            return TryPlotTo(goal, drive, group, ship, ahead, radius, power, now, lastly, out why);
        var path = new JumpPath(Entrance(ship, ahead, grid, rules), forward, km * 1000);
        if (PlanetBlockade.FindBlocker(path, radius, rules.PlanetMarginKm * 1000, planets.All(now)) is { } blocker)
            return Fail($"{blocker.Name} or its gravity is in the way. Turn the ship or shorten the jump.", out why);

        if (!Apart.Clear(path.Entrance, radius, Standing()))
            return Fail("Another wormhole stands too near. Move on a little or wait until it has closed.", out why);
        JumpQuote quote = JumpQuote.For(rules, km, radius * 2, drive.OpenSeconds, ship.Width);
        if (power.AvailableKwh < quote.TotalKwh)
            return Fail(NotCharged(quote, power), out why);

        if (lastly() is { } wait)
            return Fail(wait, out why);

        var landing = new Landing(session, path.Exit + forward * (ship.HalfLength + radius), Quaternion.CreateFromForwardUp((Vector3)forward, Up(forward)),
            new Vector3D(radius, radius, ship.HalfLength + radius), 300, now); // small search: a wide one wakes every voxel chunk it covers
        _plots.Add(new Plot(drive, group, forward, ahead, radius, quote, landing));
        why = "";
        return true;
    }

    /// <summary>The same for a jump to a place, wherever the ship points: its way is led round planets, and its exit looked for near that place.</summary>
    private bool TryPlotTo(FlightGoal goal, WormholeDriveComponent drive, Travellers group, ShipProfile ship, Vector3D ahead, double radius, DrivePower power, double now, Func<string?> lastly, out string why)
    {
        WormholeConfig rules = config().For(drive.Size);
        IReadOnlyList<PlanetReach> all = planets.All(now);
        double room = Arrival.PullRoom(rules, radius);
        if (all.FirstOrDefault(p => (ship.Centre - p.Centre).Length() < p.GravityRadius + room) is { Name: not null } near)
            return Fail($"Too near {near.Name}'s gravity: fly {Math.Ceiling(room / 100) / 10:0.#} km away from it, then open again.", out why);
        Vector3D entrance = Entrance(ship, ahead, group.Root, rules);
        if (all.FirstOrDefault(p => (entrance - p.Centre).Length() < p.GravityRadius + room) is { Name: not null } before)
            return Fail($"{before.Name}'s gravity begins right in front of the ship. Turn away from it, then open again.", out why);
        if (Arrival.WayTo(entrance, goal.Where.Middle, room, all) is not { } way)
            return Fail($"No way round the planets to {goal.Name}.", out why);
        NextJump next = NextJump.To(way.Distance / 1000, rules, goal.Towards);
        if (next.Reach == InReach.TooFar)
            return Fail($"{goal.Name} is out of reach: {RoughKm.Text(RoughKm.Up(next.Whole))}, and this generator reaches {rules.Drive.MaxKm:N0} km.", out why);
        if (next.Reach == InReach.TooNear)
            return Fail($"{goal.Name} is too near for a jump: {RoughKm.Text(next.Whole)}. Fly there.", out why);
        if (!Apart.Clear(entrance, radius, Standing()))
            return Fail("Another wormhole stands too near. Move on a little or wait until it has closed.", out why);
        JumpQuote quote = JumpQuote.For(rules, next.Kilometres, radius * 2, drive.OpenSeconds, ship.Width);
        if (power.AvailableKwh < quote.TotalKwh)
            return Fail(NotCharged(quote, power), out why);
        if (lastly() is { } wait)
            return Fail(wait, out why);

        Goal where = next.Aim == JumpAim.Towards ? new Goal(way.At(next.Along * 1000), GoalKind.Leg, 0, way.DirectionAt(next.Along * 1000)) : goal.Where;
        var search = new ExitSearch(new Arrival(where, radius, Math.Max(ship.Width, 2) / 2, rules, _chance), now);
        ExitFinder? finder = null;
        finder = new ExitFinder(session, search, radius, ship.HalfLength, () => Space!.Now(_polledAt, Kept(but: finder)));
        _polledAt = now;
        _plots.Add(new Plot(drive, group, ahead, ahead, radius, quote, null) { Goal = goal, Finder = finder });
        why = "";
        return true;
    }

    private readonly Random _chance = new();
    private double _polledAt;

    /// <summary>The places kept for exits that are being looked for: no two ships get the same.</summary>
    private IReadOnlyList<ExitWay> Kept(ExitFinder? but) => _plots.Where(p => p.Finder != null && p.Finder != but).Select(p => p.Finder!.Kept).OfType<ExitWay>().ToList();

    /// <summary>
    /// How far a drive's next jump goes: price, charging, coolant, panel and the jump itself all ask this. To a place, by the way
    /// there from where the ship is; where none can be found from here (it is still in a planet's pull), as the crow flies.
    /// </summary>
    public NextJump Next(WormholeDriveComponent drive) =>
        GoalOf(drive) is { } goal ? Next(drive, goal) : NextJump.Ahead(drive.JumpKm, config().For(drive.Size));

    /// <summary>The same to a given place, whatever is picked by now.</summary>
    private NextJump Next(WormholeDriveComponent drive, FlightGoal goal)
    {
        WormholeConfig rules = config().For(drive.Size);
        double now = _polledAt;
        Vector3D at = drive.Entity.Data.GetWorldTransform().Position;
        if (_ways.TryGetValue(drive, out var last) && last.Goal == goal && now - last.At < 1 && (last.From - at).Length() < 1000)
            return NextJump.To(last.Km, rules, goal.Towards);
        double km = (Arrival.WayTo(at, goal.Where.Middle, Arrival.UsualRoom(rules), planets.All(now))?.Distance ?? (goal.Where.Middle - at).Length()) / 1000;
        foreach (WormholeDriveComponent old in _ways.Where(w => now - w.Value.At >= 1).Select(w => w.Key).ToList())
            _ways.Remove(old);
        _ways[drive] = (goal, at, km, now);
        return NextJump.To(km, rules, goal.Towards);
    }

    /// <summary>How far each drive has to its place, as it was worked out a moment ago.</summary>
    private readonly Dictionary<WormholeDriveComponent, (FlightGoal Goal, Vector3D From, double Km, double At)> _ways = new();

    /// <summary>What a pilot is told whose ship doesn't go through the widest wormhole of its drive.</summary>
    internal static string TooLarge(double shipMetres, WormholeConfig rules) =>
        $"The ship is too large for this generator: {shipMetres:0} m wide takes a wormhole of {Math.Ceiling(shipMetres * rules.TightestScale):0} m at least, and {rules.MaxMouthMetres:0} m is the most it can open.";

    private static string NotCharged(JumpQuote quote, DrivePower power) => quote.TotalKwh > power.StoreKwh + power.BatteryKwh
        ? $"This jump takes {Energy(quote.TotalKwh)}. {Need.TooMuch(power.StoreKwh)}."
        : $"Not enough charge: needs {Energy(quote.TotalKwh)}, has {Energy(power.AvailableKwh)}.";

    /// <summary>What the jump a ship's drive is set to costs now.</summary>
    /// <param name="straight">What one straight ahead costs, whatever place is picked.</param>
    public JumpQuote Quote(WormholeDriveComponent drive, bool straight = false)
    {
        WormholeConfig rules = config().For(drive.Size);
        // (The ship and what is joined to it: looking for whoever floats about aboard means going through every grid in the world.)
        ShipProfile ship = Travellers.Joined(session, drive.Grid.Entity).Measure(Heading(drive));
        return JumpQuote.For(rules, (straight ? NextJump.Ahead(drive.JumpKm, rules) : Next(drive)).Kilometres, rules.MouthFor(ship.Width, drive.WormholeScale), drive.OpenSeconds, ship.Width);
    }

    /// <summary>Plans whose far end is ready. Each is opened by the caller, or dropped if the ship can't pay any more.</summary>
    public IEnumerable<Opening> Ready(double now)
    {
        _polledAt = now;
        foreach (Plot plot in _plots.ToList())
        {
            if (!plot.Group.Alive || plot.Drive.Grid?.Entity.Gone() != false)
            {
                _plots.Remove(plot);
                plot.LetGo();
                continue;
            }
            if (plot is { Goal: { } goal, Finder: { } finder })
            {
                if (ReadyTo(plot, goal, finder, now) is { } opening)
                    yield return opening;
                continue;
            }
            if (!plot.Landing!.Poll(now))
                continue;
            _plots.Remove(plot);
            if (plot.Landing.NoRoom)
            {
                plot.Landing.Dispose();
                Refused?.Invoke(plot.Drive, "There is no room for the ship at the far end. Change the distance or the heading a little.");
                continue;
            }
            WormholeConfig rules = config();
            // The ship may have moved while the far end loaded: the opening goes in front of where it is now.
            ShipProfile ship = plot.Group.Measure(plot.Forward);
            if (!StillFine(plot, ship, now, out string why))
            {
                plot.Landing.Dispose();
                Refused?.Invoke(plot.Drive, why);
                continue;
            }
            Vector3D entrance = Entrance(ship, plot.Ahead, plot.Group.Root, rules);
            Vector3D exit = entrance + plot.Forward * plot.Quote.Kilometres * 1000 + plot.Landing.Shift;
            plot.Landing.Dispose();
            // (Looked at again: another may have opened meanwhile. The far end just goes a little further on.)
            var standing = Standing();
            if (!Apart.Clear(entrance, plot.Radius, standing))
            {
                Refused?.Invoke(plot.Drive, "Another wormhole has opened too near. Move on a little or wait until it has closed.");
                continue;
            }
            if (Apart.Further(exit, plot.Forward, plot.Radius, standing, ExitGoesOn) is not { } clear)
            {
                Refused?.Invoke(plot.Drive, "Too many wormholes come out there. Change the distance or the heading a little.");
                continue;
            }
            JumpPath path = JumpPath.Between(entrance, clear);
            yield return new Opening(plot, path, path.Direction, path.Direction, plot.Quote);
        }
    }

    /// <summary>
    /// The same for a jump to a place. Once a clear one has been found for its exit, everything else is worked out again from one look at
    /// where the ship is by now: its entrance, the way from there, how far that is and what it costs. The exit stays.
    /// </summary>
    private Opening? ReadyTo(Plot plot, FlightGoal goal, ExitFinder finder, double now)
    {
        WormholeConfig rules = config().For(plot.Drive.Size);
        Vector3D Ahead() => Heading(plot.Drive);
        if (!finder.Poll(now, () => Entrance(plot.Group.Measure(Ahead()), Ahead(), plot.Group.Root, rules)))
            return null;
        _plots.Remove(plot);
        using (finder)
        {
            string near = goal.Towards ? $"{NextJump.Slack(rules):0} km of the way to {goal.Name}" : $"{rules.SignatureArrivalMetres / 1000:0.#} km of {goal.Name}";
            Opening? No(string why)
            {
                Refused?.Invoke(plot.Drive, why);
                return null;
            }
            if (finder.Found is not { } exit)
                return No(goal.Where.Kind == GoalKind.Station && !goal.Towards ? $"No clear place near {goal.Name}. Nothing was used. Try again, or pick another place." : $"No clear place within {near}. Nothing was used. Try again, or pick another place.");
            Vector3D ahead = Ahead();
            ShipProfile ship = plot.Group.Measure(ahead);
            if (!StillFine(plot, ship, now, out string why))
                return No(why);
            Vector3D entrance = Entrance(ship, ahead, plot.Group.Root, rules);
            if (!Apart.Clear(entrance, plot.Radius, Standing()))
                return No("Another wormhole has opened too near. Move on a little or wait until it has closed.");
            if (finder.Way(entrance) is not { } way)
                return No("There is no way to it from where the ship is by now: a planet's gravity is too near. Fly away from it, then open again.");
            if (way.Distance / 1000 > rules.Drive.MaxKm + 2 * NextJump.Slack(rules))
                return No($"{goal.Name} is out of reach by now: {RoughKm.Text(RoughKm.Up(way.Distance / 1000))}.");
            _ways.Remove(plot.Drive);
            // (By the place it was opened for: someone may have picked another, or pulled the slider, while the exit was looked for.)
            NextJump next = Next(plot.Drive, goal);
            return new Opening(plot, way, ahead, exit.Axis, JumpQuote.For(rules, next.Kilometres, plot.Radius * 2, plot.Drive.OpenSeconds, plot.Quote.ShipMetres));
        }
    }

    /// <summary>A plan that turned out impossible while the far end loaded, and why.</summary>
    public event Action<WormholeDriveComponent, string>? Refused;

    /// <summary>The ship may have docked, gone into gravity or into a wormhole while the far end loaded.</summary>
    private bool StillFine(Plot plot, ShipProfile ship, double now, out string why)
    {
        why = "";
        Entity grid = plot.Group.Root;
        if (TransitLanes.LaneAt(ship.Centre) >= 0)
            why = "Already inside a wormhole.";
        else if (Travellers.IsStatic(grid) || Travellers.IsHeld(session, grid))
            why = "Undock from the station first.";
        else if (planets.All(now).FirstOrDefault(p => (ship.Centre - p.Centre).Length() < p.GravityRadius) is { Name: not null } planet)
            why = $"Can't open a wormhole inside {planet.Name}'s gravity.";
        else if (Travellers.Joined(session, plot.Drive.Grid.Entity).Measure(plot.Forward).Width is var width && config().For(plot.Drive.Size) is var rules
            && (!rules.LetsThrough(width) || rules.MouthFor(width) > 2 * plot.Radius * 1.02))
            why = "The ship has grown while the wormhole was being plotted. Open again."; // (something docked to it, or was built on)
        return why.Length == 0;
    }

    public void Cancel(WormholeDriveComponent drive)
    {
        foreach (Plot plot in _plots.Where(p => p.Drive == drive).ToList())
        {
            _plots.Remove(plot);
            plot.LetGo();
        }
    }

    /// <summary>The way the pilot looks, else the way the ship is built to fly.</summary>
    internal static Vector3D Heading(WormholeDriveComponent drive) =>
        Vector3D.Normalize((Vector3D)Facing(drive.Grid, drive.Entity.Data.GetWorldTransform().Orientation).GetForward());

    /// <summary>
    /// Which way a ship faces. Passengers' seats are cockpits to the game too, and may look anywhere: of the seats in use, or
    /// of all if none is, the one its thrusters push along the hardest.
    /// </summary>
    internal static Quaternion Facing(CubeGridComponent ship, Quaternion otherwise) => Seat(ship, otherwise) ?? otherwise;

    /// <summary>How the seat a ship is flown from is turned; null if it has none.</summary>
    internal static Quaternion? Seat(CubeGridComponent ship, Quaternion otherwise)
    {
        var seats = new List<(Quaternion Turn, bool Used)>();
        var thrust = new List<(Vector3D Way, double Power)>();
        foreach (CubeBlockComponent? block in ship.CubeBlockStorage.GetAllCubeBlocks())
        {
            if (block?.Entity is not { } entity)
                continue;
            if (entity.TryGet<CockpitComponent>() != null)
                seats.Add((entity.Data.GetWorldTransform().Orientation, entity.AsInterface<ISeat>()?.Pilot != null));
            else if (entity.TryGet<ThrusterComponent>() is { } thruster)
                thrust.Add(((Vector3D)entity.Data.GetWorldTransform().Orientation.GetForward(), thruster.Definition.ThrustPower));
        }
        if (seats.Count == 0)
            return null;
        Vector3D along = Longest(ship, otherwise);
        return SeatRule.Front(seats.Select(s => ((Vector3D)s.Turn.GetForward(), s.Used)).ToList(), thrust, along) is var best and >= 0 ? seats[best].Turn : null;
    }

    private static Vector3D Longest(CubeGridComponent ship, Quaternion otherwise)
    {
        if (!ship.Entity.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
            return (Vector3D)otherwise.GetForward();
        Vector3 size = box.BoundingBox.Max - box.BoundingBox.Min;
        Vector3 local = size.X > size.Y && size.X > size.Z ? Vector3.Right : size.Y > size.Z ? Vector3.Up : Vector3.Backward;
        return (Vector3D)Vector3.Transform(local, ship.Entity.Data.GetWorldTransform().Orientation);
    }

    private static Vector3D Entrance(ShipProfile ship, Vector3D forward, Entity root, WormholeConfig rules)
    {
        double speed = root.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? Math.Max(0, Vector3D.Dot((Vector3D)body.LinearVelocity, forward)) : 0;
        // A moving ship keeps going while the opening forms (10 s until it admits ships): open it far enough ahead.
        return ship.Centre + forward * (ship.HalfLength + rules.MetresAhead + speed * (FormingSeconds + 1));
    }

    public static string Energy(double kwh) => Need.Energy(kwh);
    private static Vector3 Up(Vector3D forward) => Math.Abs(forward.Y) < 0.9 ? Vector3.Up : Vector3.Right;

    private static bool Fail(string reason, out string why)
    {
        why = reason;
        return false;
    }
}
