using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What a ship flies to: a station, a place that somebody marked, or a point on the way to one that is too far for one jump.</summary>
public enum GoalKind { Station, Point, Leg }

/// <summary>Where a jump goes.</summary>
/// <param name="Middle">A station's: the middle its gates stand round.</param>
/// <param name="Zone">How far a station's safe zone reaches from there.</param>
/// <param name="Onward">For a leg: the way on from there.</param>
public readonly record struct Goal(Vector3D Middle, GoalKind Kind, double Zone = 0, Vector3D Onward = default);

/// <summary>A place for an exit: its middle, the way ships fly out of it, and the way that leads there.</summary>
public readonly record struct ExitPlace(Vector3D Centre, Vector3D Axis, WayRound Way);

/// <summary>
/// Looks for the place where a ship comes out near its goal: thrown at random, and asked five things that cost nothing: outside every
/// planet's pull, reached by a way that keeps out of them too, clear of every other opening and in front of the gates, outside safe
/// zones, and with nothing in the first two kilometres out. Where a planet leaves no such place round the goal, it is looked for
/// above it, where the pull ends. The game then loads each place found and looks for rock and ships (<see cref="ExitSearch"/>).
/// </summary>
/// <param name="radius">Half the width of the opening.</param>
/// <param name="half">Half the width of the ship.</param>
public sealed class Arrival(Goal goal, double radius, double half, WormholeConfig rules, Random chance)
{
    /// <summary>So often it is thrown again before it is given up.</summary>
    public const int Throws = 60;
    private const double Aside = 1000, Higher = 500; // metres: above a goal it may be so far to the side, and so much higher than it must

    /// <summary>Metres kept from the edge of a planet's pull.</summary>
    public double Room => PullRoom(rules, radius);

    public static double PullRoom(WormholeConfig rules, double radius) => radius + rules.PlanetMarginKm * 1000;

    /// <summary>The same for an opening of middling size: how wide a ship's is, is measured only now and then.</summary>
    public static double UsualRoom(WormholeConfig rules) => PullRoom(rules, rules.MinMouthMetres);

    /// <summary>How near to a goal of a kind ships come out, in metres.</summary>
    public static double Within(GoalKind kind, WormholeConfig rules) => kind == GoalKind.Station ? rules.StationArrivalMetres : rules.SignatureArrivalMetres;

    /// <summary>
    /// How far above a goal one comes out, in metres, because it lies deep in a planet's pull. 0: it doesn't, or only so far that there
    /// is room beside it as anywhere else.
    /// </summary>
    public static double Over(in Goal goal, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        Vector3D place = goal.Middle;
        return Reached(place, UsualRoom(rules), planets) is { } end && (end - place).Length() is var up && up > Within(goal.Kind, rules) ? up : 0;
    }

    /// <summary>All five questions, for a place that was found: asked again once it is loaded, and before its exit opens.</summary>
    public bool Fine(Vector3D centre, Vector3D axis, Surroundings around) =>
        around.OutOfPull(centre, Room) && around.Apart(centre, radius) && around.InFront(centre) && around.Unshielded(centre, radius) && around.WayOutFree(centre, axis, half);

    /// <summary>A place round the goal. Null if none of the throws was any good.</summary>
    /// <param name="entrance">Where the way begins.</param>
    /// <param name="further">Metres further out than usual, for a station: nothing was to be learnt about the places nearer.</param>
    public ExitPlace? Around(Vector3D entrance, Surroundings around, double further = 0)
    {
        ExitPlace? crossed = null;
        for (int i = 0; i < Throws; i++)
        {
            Vector3D out1 = Anywhere();
            Vector3D centre = goal.Middle + out1 * (Far() + further);
            if (around.OutOfPull(centre, Room) && around.Apart(centre, radius) && around.InFront(centre) && around.Unshielded(centre, radius)
                && Facing(centre, out1, around) is { } axis && Better(crossed, centre, axis, around) && WayRound.Find(entrance, centre, Room, around.Planets) is { } way)
            {
                if (around.Uncrossed(centre, axis, half))
                    return new ExitPlace(centre, axis, way);
                crossed = new ExitPlace(centre, axis, way);
            }
        }
        return crossed;
    }

    /// <summary>The first good place will do where ships' ways out cross; after that only one where they don't.</summary>
    private bool Better(ExitPlace? crossed, Vector3D centre, Vector3D axis, Surroundings around) => crossed == null || around.Uncrossed(centre, axis, half);

    /// <summary>A place above the goal, seen from the planet it is on or near, where the pull ends. Null if there is no planet near, or no such place.</summary>
    public ExitPlace? Above(Vector3D entrance, Surroundings around)
    {
        if (goal.Kind == GoalKind.Leg || Under(around.Planets) is not { } planet)
            return null;
        double least = goal.Kind == GoalKind.Station ? Beyond : 0.5 * rules.SignatureArrivalMetres;
        ExitPlace? crossed = null;
        for (int i = 0; i < Throws; i++)
        {
            Vector3D side = goal.Middle + Across(Up(goal.Middle, planet), 2 * Math.PI * chance.NextDouble()) * (Aside * Math.Sqrt(chance.NextDouble()));
            Vector3D up = Up(side, planet);
            Vector3D centre = planet.Centre + up * Math.Max(planet.GravityRadius + Room + 1 + (Higher - 1) * chance.NextDouble(), (side - planet.Centre).Length() + least);
            if (!around.OutOfPull(centre, Room) || !around.Apart(centre, radius) || !around.InFront(centre) || !around.Unshielded(centre, radius))
                continue;
            for (int k = 0; k < 8; k++)
                if (Vector3D.Normalize(up + Anywhere() * 0.9) is var axis && Vector3D.Dot(axis, up) > 0.17 && around.WayOutFree(centre, axis, half)
                    && Better(crossed, centre, axis, around) && WayRound.Find(entrance, centre, Room, around.Planets) is { } way)
                {
                    if (around.Uncrossed(centre, axis, half))
                        return new ExitPlace(centre, axis, way);
                    crossed = new ExitPlace(centre, axis, way);
                }
        }
        return crossed;
    }

    /// <summary>Where the way to a place ends: there, or above it where a planet's pull does. What its distance is measured to. Null if there is no such point.</summary>
    public static Vector3D? Reached(Vector3D place, double room, IReadOnlyCollection<PlanetReach> planets)
    {
        for (int i = 0; i < 4; i++)
        {
            PlanetReach? inside = planets.Where(p => (place - p.Centre).Length() < p.GravityRadius + room).Select(p => (PlanetReach?)p).FirstOrDefault();
            if (inside is not { } planet)
                return place;
            place = planet.Centre + Up(place, planet) * (planet.GravityRadius + room + 1);
        }
        return null;
    }

    /// <summary>The way to a place as its distance is counted: past every pull, from where one is out of them to as far as one gets. Null if none leads there.</summary>
    public static WayRound? WayTo(Vector3D from, Vector3D place, double room, IReadOnlyCollection<PlanetReach> planets) =>
        Reached(place, room, planets) is { } end && Reached(from, room, planets) is { } begin ? WayRound.Find(begin, end, room, planets) : null;

    /// <summary>How far from the middle of a station an exit has to be at the least, for its zone and the opening's own size.</summary>
    private double Beyond => goal.Zone + radius + 100;

    private double Far() => goal.Kind switch
    {
        GoalKind.Station => Math.Max(rules.StationArrivalMetres, Beyond),
        GoalKind.Leg => NextJump.Slack(rules) * 1000 * Math.Cbrt(chance.NextDouble()),
        _ => rules.SignatureArrivalMetres * (0.5 + 0.5 * chance.NextDouble()),
    };

    /// <summary>The way ships fly out: past the goal, well to the side of it, so that nobody flies at a station and everybody sees it. For a leg, on towards the place.</summary>
    private Vector3D? Facing(Vector3D centre, Vector3D from, Surroundings around)
    {
        Vector3D at = goal.Kind == GoalKind.Leg ? Vector3D.Normalize(goal.Onward) : -from;
        // (A zone wider than usual is given a wider berth.)
        double far = (centre - goal.Middle).Length(), clear = goal.Zone > 0 ? Math.Asin(Math.Min(1, (goal.Zone + half + 25) / Math.Max(far, 1))) : 0;
        double least = goal.Kind == GoalKind.Leg ? 0 : Math.Max(Degrees(40), clear), most = goal.Kind == GoalKind.Leg ? Degrees(20) : Math.Max(Degrees(60), clear + Degrees(5));
        double tilt = least + (most - least) * chance.NextDouble(), turn = 2 * Math.PI * chance.NextDouble();
        Vector3D? crossed = null;
        for (int k = 0; k < 8; k++)
            if (Vector3D.Normalize(at * Math.Cos(tilt) + Across(at, turn + k * Math.PI / 4) * Math.Sin(tilt)) is var axis && around.WayOutFree(centre, axis, half))
            {
                if (around.Uncrossed(centre, axis, half))
                    return axis;
                crossed ??= axis;
            }
        return crossed;
    }

    /// <summary>The planet the goal is on, or so near to that its pull takes room away round it.</summary>
    private PlanetReach? Under(IReadOnlyList<PlanetReach> planets)
    {
        double Over(PlanetReach p) => (goal.Middle - p.Centre).Length() - p.GravityRadius;
        return planets.Where(p => Over(p) < Room + Aside + 2 * Math.Max(Beyond, rules.StationArrivalMetres)).OrderBy(Over).Select(p => (PlanetReach?)p).FirstOrDefault();
    }

    private static Vector3D Up(Vector3D at, PlanetReach planet) => at - planet.Centre is var up && up.LengthSquared() > 1e-6 ? Vector3D.Normalize(up) : new Vector3D(0, 1, 0);

    private Vector3D Anywhere()
    {
        double z = 2 * chance.NextDouble() - 1, a = 2 * Math.PI * chance.NextDouble(), r = Math.Sqrt(1 - z * z);
        return new Vector3D(r * Math.Cos(a), r * Math.Sin(a), z);
    }

    private static Vector3D Across(Vector3D way, double turn)
    {
        Vector3D side = Vector3D.Normalize(Vector3D.Cross(way, Math.Abs(way.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0)));
        return side * Math.Cos(turn) + Vector3D.Cross(side, way) * Math.Sin(turn);
    }

    private static double Degrees(double angle) => angle * Math.PI / 180;
}
