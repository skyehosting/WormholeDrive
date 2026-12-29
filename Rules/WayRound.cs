using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>One bend of a way: from one place to another along the circle round a planet's middle.</summary>
public readonly record struct Bend(Spot Centre, Spot From, Spot To);

/// <summary>
/// The way a wormhole spans, from its entrance to its exit: a straight line, or one led round the planets in between like a string
/// pulled tight, straight, along the edge of their pull, and straight on. It knows how long it is, and where on it one is after so
/// many metres and which way it goes there. A straight one gives the numbers of its <see cref="JumpPath"/>, to the last digit.
/// </summary>
public sealed class WayRound
{
    /// <summary>More bends than this no way has: then there is none.</summary>
    public const int MostBends = 4;
    private const double Touch = 0.01;  // metres a way may seem to be too near, by rounding alone
    private const double Beside = 25;   // metres a bend keeps from the edge it runs along, where there is room

    private readonly JumpPath _straight; // (only asked where it is straight: then there are no legs)
    private readonly List<Leg> _legs = [];

    public Vector3D Entrance { get; }
    public Vector3D Exit { get; }
    /// <summary>All of it, in metres.</summary>
    public double Distance { get; }
    /// <summary>The way it sets out.</summary>
    public Vector3D Direction => DirectionAt(0);
    /// <summary>Where it goes round something, in order. Empty for a straight one.</summary>
    public IReadOnlyList<Bend> Bends { get; }

    private WayRound(JumpPath straight)
    {
        (_straight, Entrance, Exit, Distance, Bends) = (straight, straight.Entrance, straight.Exit, straight.Distance, []);
    }

    private WayRound(Vector3D from, Vector3D to, IReadOnlyList<Bend> bends)
    {
        (Entrance, Exit, Bends) = (from, to, bends);
        double length = 0;
        void Add(Leg leg)
        {
            if (leg.Length <= 0)
                return;
            _legs.Add(leg with { Begins = length });
            length += leg.Length;
        }
        Vector3D at = from;
        foreach (Bend bend in bends)
        {
            Add(Leg.Straight(at, bend.From));
            Add(Leg.Round(bend));
            at = bend.To;
        }
        Add(Leg.Straight(at, to));
        if (_legs.Count == 0)
            throw new ArgumentException("A way needs two places.", nameof(to));
        Distance = length;
    }

    public static implicit operator WayRound(JumpPath straight) => new(straight);

    public static WayRound Straight(Vector3D from, Vector3D to) => new(JumpPath.Between(from, to));

    /// <summary>The way that was found once, with the bends it had; straight without any.</summary>
    public static WayRound Along(Vector3D from, Vector3D to, IReadOnlyCollection<Bend>? bends) =>
        bends is { Count: > 0 } && bends.All(Whole) ? new WayRound(from, to, bends.ToList()) : Straight(from, to);

    /// <summary>The bends of the same way gone from its other end.</summary>
    public static IReadOnlyList<Bend> Back(IReadOnlyList<Bend> bends) => bends.Reverse().Select(b => b with { From = b.To, To = b.From }).ToList();

    /// <summary>The place <paramref name="metres"/> along it, held inside its two ends.</summary>
    public Vector3D At(double metres)
    {
        if (_legs.Count == 0)
            return _straight.At(metres);
        Leg leg = On(metres);
        return leg.At(metres - leg.Begins);
    }

    /// <summary>Which way it goes there.</summary>
    public Vector3D DirectionAt(double metres)
    {
        if (_legs.Count == 0)
            return _straight.Direction;
        Leg leg = On(metres);
        return leg.Heading(metres - leg.Begins);
    }

    private Leg On(double metres)
    {
        for (int i = _legs.Count - 1; i > 0; i--)
            if (metres >= _legs[i].Begins)
                return _legs[i];
        return _legs[0];
    }

    /// <summary>
    /// The way from one place to another past every planet's pull, straight where nothing is between them. Null if one of the two lies
    /// too near a planet itself, or there is no way with <see cref="MostBends"/> bends.
    /// </summary>
    /// <param name="room">Metres it keeps from the edge of a planet's pull: half the opening's width and the rules' margin.</param>
    public static WayRound? Find(Vector3D from, Vector3D to, double room, IReadOnlyCollection<PlanetReach> planets)
    {
        if (!((to - from).LengthSquared() > 1e-6) || planets.Any(p => Deep(p, room, from) > Touch || Deep(p, room, to) > Touch))
            return null;
        if (Bent(from, to, room, planets, MostBends) is not { } bends)
            return null;
        if (bends.Count == 0)
            return Straight(from, to);
        // (Where it goes round several, each bend was found for itself: pulled tight together they are shorter, and nothing kinks.)
        return Tight(from, to, bends, room) is { } tight && tight.Clears(room, planets) ? tight : new WayRound(from, to, bends.Select(b => b.Bend).ToList());
    }

    private static WayRound? Tight(Vector3D from, Vector3D to, List<Turn> bends, double room)
    {
        var pulled = bends.ToList();
        for (int pass = 0; pass < 200 && pulled.Count > 1; pass++)
        {
            double moved = 0;
            for (int i = pulled.Count - 1; i > 0; i--)
                if (pulled[i].Planet == pulled[i - 1].Planet && pulled[i].Far == pulled[i - 1].Far)
                    pulled.RemoveAt(i); // (twice round the same one is once)
            for (int i = 0; i < pulled.Count; i++)
            {
                if (Round(i > 0 ? pulled[i - 1].Bend.To : from, i < pulled.Count - 1 ? pulled[i + 1].Bend.From : to, pulled[i].Planet, room, pulled[i].Far) is not { } bend)
                {
                    pulled.RemoveAt(i--); // the string has come off it
                    moved = double.MaxValue;
                    continue;
                }
                moved = Math.Max(moved, ((Vector3D)bend.From - pulled[i].Bend.From).Length() + ((Vector3D)bend.To - pulled[i].Bend.To).Length());
                pulled[i] = pulled[i] with { Bend = bend };
            }
            if (moved < 1e-4)
                break;
        }
        return pulled.Count > 0 ? new WayRound(from, to, pulled.Select(b => b.Bend).ToList()) : null;
    }

    /// <summary>A bend, what it goes round, and whether it takes the long side of that.</summary>
    private readonly record struct Turn(Bend Bend, PlanetReach Planet, bool Far);

    /// <summary>Whether no part of it touches a planet's pull.</summary>
    public bool Clears(double room, IReadOnlyCollection<PlanetReach> planets) => _legs.Count == 0
        ? !planets.Any(p => Cuts(p, room, Entrance, Exit) > Touch)
        : !planets.Any(p => _legs.Any(l => l.Turning is { } bend ? Cuts(p, room, bend) > Touch : Cuts(p, room, l.From, l.At(l.Length)) > Touch));

    /// <summary>The bends between two places: a leg that is blocked goes round what blocks it the deepest, and what is left of it is looked at again.</summary>
    private static List<Turn>? Bent(Vector3D from, Vector3D to, double room, IReadOnlyCollection<PlanetReach> planets, int bends)
    {
        PlanetReach? worst = null;
        double deepest = Touch;
        foreach (PlanetReach planet in planets)
            if (Cuts(planet, room, from, to) is var deep && deep > deepest)
                (worst, deepest) = (planet, deep);
        if (worst is not { } round)
            return [];
        if (bends <= 0)
            return null;
        // (The short way round; where that runs into another planet, the long way.)
        foreach (bool far in new[] { false, true })
        {
            if (Round(from, to, round, room, far) is not { } bend || planets.Any(p => p != round && Cuts(p, room, bend) > Touch))
                continue;
            if (Bent(from, bend.From, room, planets, bends - 1) is { } before && Bent(bend.To, to, room, planets, bends - 1 - before.Count) is { } after)
                return [.. before, new Turn(bend, round, far), .. after];
        }
        return null;
    }

    /// <summary>The bend of a string pulled tight from one place to another round one planet.</summary>
    private static Bend? Round(Vector3D from, Vector3D to, PlanetReach planet, double room, bool far)
    {
        Vector3D a = from - planet.Centre, b = to - planet.Centre;
        double da = a.Length(), db = b.Length(), edge = Math.Min(planet.GravityRadius + room + Beside, Math.Min(da, db));
        Vector3D ea = a / da, across = b / db - ea * Vector3D.Dot(b / db, ea);
        double sine = across.Length();
        // (Straight through the middle: any side is as short as any other.)
        across = sine > 1e-9 ? across / sine : Vector3D.Normalize(Vector3D.Cross(ea, Math.Abs(ea.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0)));
        double apart = Math.Atan2(sine, Vector3D.Dot(ea, b / db)); // seen from the planet's middle
        if (far)
            (across, apart) = (-across, 2 * Math.PI - apart);
        double begins = Math.Acos(Math.Min(1, edge / da)), ends = apart - Math.Acos(Math.Min(1, edge / db));
        if (ends <= begins)
            return null; // the string doesn't touch it
        if (ends - begins >= Math.PI)
            return null; // (a bend is told by its two ends and its middle: no more than half round)
        Vector3D On(double angle) => planet.Centre + (ea * Math.Cos(angle) + across * Math.Sin(angle)) * edge;
        return new Bend(planet.Centre, On(begins), On(ends));
    }

    private static double Deep(PlanetReach planet, double room, Vector3D at) => planet.GravityRadius + room - (at - planet.Centre).Length();

    /// <summary>How far a straight leg reaches into a planet's pull, and the room it keeps from that.</summary>
    private static double Cuts(PlanetReach planet, double room, Vector3D from, Vector3D to)
    {
        Vector3D leg = to - from;
        double t = Math.Clamp(Vector3D.Dot(planet.Centre - from, leg) / Math.Max(leg.LengthSquared(), 1e-9), 0, 1);
        return Deep(planet, room, from + leg * t);
    }

    /// <summary>The same for a bend: it is nearest where its circle points at the planet, or at one of its ends.</summary>
    private static double Cuts(PlanetReach planet, double room, Bend bend)
    {
        Leg leg = Leg.Round(bend);
        double deep = Math.Max(Deep(planet, room, bend.From), Deep(planet, room, bend.To));
        Vector3D to = planet.Centre - (Vector3D)bend.Centre;
        double angle = Math.Atan2(Vector3D.Dot(to, leg.Across), Vector3D.Dot(to, leg.Out));
        if (angle < 0)
            angle += 2 * Math.PI;
        return angle < leg.Angle ? Math.Max(deep, Deep(planet, room, leg.At(angle * leg.Radius))) : deep;
    }

    /// <summary>A bend read from a file can be gone along at all.</summary>
    private static bool Whole(Bend bend)
    {
        double from = ((Vector3D)bend.From - bend.Centre).Length(), to = ((Vector3D)bend.To - bend.Centre).Length();
        return double.IsFinite(from) && double.IsFinite(to) && from > 1 && Math.Abs(from - to) < 1;
    }

    /// <summary>A stretch of it: straight, or turning round a planet.</summary>
    private readonly record struct Leg(Vector3D From, Vector3D Out, Vector3D Across, double Radius, double Angle, double Length)
    {
        /// <summary>How far along the way it begins.</summary>
        public double Begins { get; init; }
        public Bend? Turning { get; init; }

        public static Leg Straight(Vector3D from, Vector3D to)
        {
            double length = (to - from).Length();
            return new Leg(from, length > 1e-6 ? (to - from) / length : default, default, 0, 0, length > 1e-6 ? length : 0);
        }

        public static Leg Round(Bend bend)
        {
            Vector3D a = (Vector3D)bend.From - bend.Centre, b = (Vector3D)bend.To - bend.Centre;
            double radius = a.Length();
            Vector3D ea = a / radius, across = b / radius - ea * Vector3D.Dot(b / radius, ea);
            double sine = across.Length(), angle = sine > 1e-12 ? Math.Atan2(sine, Vector3D.Dot(ea, b / radius)) : 0;
            return new Leg(bend.Centre, ea, sine > 1e-12 ? across / sine : default, radius, angle, radius * angle) { Turning = bend };
        }

        public Vector3D At(double metres)
        {
            double along = Math.Clamp(metres, 0, Length);
            return Radius > 0 ? From + (Out * Math.Cos(along / Radius) + Across * Math.Sin(along / Radius)) * Radius : From + Out * along;
        }

        public Vector3D Heading(double metres)
        {
            if (Radius <= 0)
                return Out;
            double angle = Math.Clamp(metres, 0, Length) / Radius;
            return Across * Math.Cos(angle) - Out * Math.Sin(angle);
        }
    }
}
