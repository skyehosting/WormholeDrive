namespace WormholeDrive.Rules;

public enum MouthPhase { Opening, Open, Closing, Closed }

/// <summary>
/// The life of one wormhole mouth, slow and cinematic: space warps round a point, then rips, and the ring is torn open
/// point by point, unevenly and in jerks, like something barely holding; at the end it gives way the same way, slowly
/// enough for a last ship to race through, and pinches shut with a flash and a ripple. The server (does a ship still fit?), every player's game and the shader read
/// the same <see cref="Stage"/>, so they always agree. WormholeField.hlsli turns the stage into the same shape.
/// </summary>
public sealed class MouthCycle
{
    public const double ShipOpeningSeconds = 10, ShipClosingSeconds = 10;
    /// <summary>After it has shut, the ripple it leaves; drawn only.</summary>
    public const double AfterglowSeconds = 4;

    // Stage marks, shared with WormholeField.hlsli (KnotRadius) and tools\preview.
    public const double WarpUntil = 0.38;

    private readonly double _openingSeconds;
    private readonly double _closingSeconds;

    /// <summary>The full radius, in metres.</summary>
    public double Radius { get; }
    /// <summary>Seconds after opening began at which closing begins. Infinite for a gate that is held open.</summary>
    public double ClosesAt { get; private set; }

    /// <summary>0..63: which way this mouth tears open, and its arcs. Chosen by the server and sent with it.</summary>
    public int Seed { get; }

    public MouthCycle(double radius, double openingSeconds, double closesAt, double closingSeconds, int seed = 0)
    {
        Radius = radius;
        Seed = seed & 63;
        _openingSeconds = Math.Max(0.01, openingSeconds);
        _closingSeconds = Math.Max(0.01, closingSeconds);
        ClosesAt = Math.Max(_openingSeconds, closesAt);
    }

    /// <summary>The cinematic cycle every wormhole mouth uses.</summary>
    public static MouthCycle Standard(double radius, double closesAt, int seed) => new(radius, ShipOpeningSeconds, closesAt, ShipClosingSeconds, seed);

    public double OpeningSeconds => _openingSeconds;
    public double EndsAt => ClosesAt + _closingSeconds;
    /// <summary>When space first rips, after the warp.</summary>
    public double TearsAt => _openingSeconds * WarpUntil;

    /// <summary>Starts closing now, unless it is closing already.</summary>
    public void CloseAt(double age) => ClosesAt = Math.Min(ClosesAt, Math.Max(_openingSeconds, age));

    /// <summary>Told when it starts to close now: later than it was to, if it waits for someone still on their way through.</summary>
    public void ClosesNowAt(double age) => ClosesAt = Math.Max(_openingSeconds, age);

    public MouthPhase PhaseAt(double age) =>
        age < _openingSeconds ? MouthPhase.Opening :
        age < ClosesAt ? MouthPhase.Open :
        age < EndsAt ? MouthPhase.Closing : MouthPhase.Closed;

    /// <summary>Whether it is over, its after-ripple included: what draws it may go.</summary>
    /// <summary>The stage to draw at an age: the cycle's own, and no further than the last ripple. Whole for a mouth that never closes.</summary>
    public double ShownStage(double age)
    {
        double stage = Stage(age);
        if (!double.IsFinite(ClosesAt))
            return Math.Min(stage, 1);
        return Math.Min(stage, 2 + AfterglowSeconds / Math.Max(0.01, _closingSeconds));
    }

    public bool Gone(double age) => age >= EndsAt + AfterglowSeconds;

    /// <summary>
    /// Where in its life it is: 0 to 1 while opening, 1 while open, 1 to 2 while closing, then on to 2 + afterglow share.
    /// Sent to the shader as a number, so it draws the right shape and effects for each moment.
    /// </summary>
    public double Stage(double age)
    {
        if (age < _openingSeconds)
            return Math.Max(0, age) / _openingSeconds;
        if (age < ClosesAt)
            return 1;
        return 1 + (age - ClosesAt) / _closingSeconds;
    }

    /// <summary>
    /// The edge is held by this many points round the ring. Each tears open at its own time, in jerks, overshoots and settles;
    /// at the end each gives way at its own time. Between points the edge is blended, so it opens unevenly, never as a
    /// smooth circle. WormholeField.hlsli (KnotRadius) works the same out from the same hash, so all agree.
    /// </summary>
    public const int Knots = 32;

    /// <summary>
    /// The radius (share of full) the point knot holds at a stage, for a mouth's seed (0..63): its own, or more where its
    /// neighbours drag it open, so a tear spreads round the ring rather than opening in separate petals.
    /// </summary>
    public static double KnotRadius(int knot, double stage, int seed)
    {
        // Held close to its neighbours: no point gets far ahead of, or behind, the ones beside it.
        double most = KnotAlone(knot, stage, seed);
        for (int step = 1; step <= 3; step++)
        {
            double pull = Pull[step];
            most = Math.Max(most, pull * Math.Max(KnotAlone((knot + step) % Knots, stage, seed), KnotAlone((knot + Knots - step) % Knots, stage, seed)));
        }
        return most;
    }

    /// <summary>How strongly a point is dragged by the one 1, 2 and 3 places away. Same in WormholeField.hlsli.</summary>
    private static readonly double[] Pull = { 1, 0.9, 0.78, 0.66 };

    private static double KnotAlone(int knot, double stage, int seed)
    {
        if (stage <= WarpUntil || stage >= 2)
            return 0;
        int steps = 4 + (int)(KnotHash(seed, knot, 3) * 4);
        if (stage < 1)
        {
            double k = (stage - WarpUntil) / (1 - WarpUntil);
            double start = knot == seed % Knots ? 0 : 0.03 + 0.5 * KnotHash(seed, knot, 1);
            double length = Math.Min(0.22 + 0.3 * KnotHash(seed, knot, 2), 0.97 - start);
            double p = Lurch(Math.Clamp((k - start) / length, 0, 1), steps);
            double overshoot = 0.10 * KnotHash(seed, knot, 4) * Math.Sin(p * Math.PI);
            return Math.Max(0.07 * Smooth(Math.Min(1, k / 0.12)), p * (1 + overshoot));
        }
        double c = stage - 1;
        double from = 0.15 + 0.45 * KnotHash(seed, knot, 5);
        double span = Math.Min(0.30 + 0.3 * KnotHash(seed, knot, 6), 0.97 - from);
        double q = Lurch(Math.Clamp((c - from) / span, 0, 1), steps);
        return (1 - q) * (1 - Smooth(Math.Clamp((c - 0.90) / 0.07, 0, 1)));
    }

    /// <summary>The smallest radius any point holds: a ship this far from the middle always fits.</summary>
    public static double Inscribed(double stage, int seed)
    {
        double least = double.MaxValue;
        for (int i = 0; i < Knots; i++)
            least = Math.Min(least, KnotRadius(i, stage, seed));
        return least;
    }

    /// <summary>The largest radius any point holds: how big it looks.</summary>
    public static double Reach(double stage, int seed)
    {
        double most = 0;
        for (int i = 0; i < Knots; i++)
            most = Math.Max(most, KnotRadius(i, stage, seed));
        return most;
    }

    /// <summary>Advances in jerks: stalls, then lurches on, in this many steps.</summary>
    private static double Lurch(double u, int steps)
    {
        double x = u * steps;
        double whole = Math.Floor(x);
        return whole >= steps ? 1 : (whole + Smooth(Math.Clamp((x - whole - 0.35) / 0.65, 0, 1))) / steps;
    }

    /// <summary>0..1 from a mouth's seed, a point and a slot. Integer maths, the same in the shader (KnotHash).</summary>
    public static double KnotHash(int seed, int knot, int slot)
    {
        uint h = (uint)(seed * 97 + knot * 7 + slot) * 747796405u + 2891336453u;
        uint word = ((h >> (int)((h >> 28) + 4u)) ^ h) * 277803737u;
        return ((word >> 22) ^ word) / 4294967296.0;
    }

    /// <summary>How open it is, 0 to 1: the radius of the circle that is clear all the way round, as a share of the full radius.</summary>
    public double Aperture(double age) => PhaseAt(age) == MouthPhase.Closed ? 0 : Math.Min(1, Inscribed(Stage(age), Seed));

    /// <summary>Whether something this wide goes through right now without touching its edge: from the moment it rips, and while it closes until it is too small.</summary>
    public bool Admits(double age, double width) =>
        age > TearsAt && PhaseAt(age) != MouthPhase.Closed && width / 2 <= Radius * Aperture(age);

    /// <summary>Whether it has torn all the way open. Until then its edge is on the move, and whoever goes in has to mind its points.</summary>
    public bool Formed(double age) => PhaseAt(age) != MouthPhase.Opening;

    /// <summary>
    /// How hard it flares at a stage, 0 to about 1.2: building in the warp, a burst as the slit rips, another as it blooms into
    /// the ring, and one as it pinches shut. The mouth's light follows it; WormholeField.hlsli (Flare) draws the same curve.
    /// </summary>
    public static double Flare(double stage)
    {
        double f = stage < WarpUntil ? 0.3 * stage / WarpUntil : 0;
        f += Bump(stage, WarpUntil + 0.01, 0.05, 1.0) + Bump(stage, 1.0, 0.06, 0.35) + Bump(stage, 1.975, 0.03, 1.2);
        return Math.Min(1.2, f);
    }

    /// <summary>
    /// How unsteady it is, 0 to 1: orange while it is torn open, blue once steady, orange again as it fails; the bang itself
    /// is blue-white. The mouth's light follows it; WormholeField.hlsli (Unsteady) colours the mouth by the same curve.
    /// </summary>
    public static double Unsteady(double stage) =>
        stage < 1 ? 1 - Smooth(Math.Clamp((stage - 0.58) / 0.40, 0, 1)) : stage <= 2 ? Smooth(Math.Clamp((stage - 1.08) / 0.62, 0, 1)) : 0;

    /// <summary>
    /// How much it is still dark energy, 1 to 0: a blood-red tear that swallows light more than it gives any, until it has
    /// torn and heats to orange. WormholeField.hlsli (Dark) draws the same curve.
    /// </summary>
    public static double Dark(double stage) => stage < 1 ? 1 - Smooth(Math.Clamp((stage - 0.43) / 0.29, 0, 1)) : 0;

    /// <summary>
    /// How brightly it shines on what is round it at a stage: half as much while it is dark, up to five times as much as it flares. Once it
    /// has shut, its light dies away within about a second, as the flash it leaves does (WormholeField.hlsli, MouthCore), and not only
    /// when its last ripple is over.
    /// </summary>
    /// <param name="bolt">What a lightning bolt adds to its flare just now.</param>
    public static double Shine(double stage, double bolt = 0) =>
        (1 + 3 * (Flare(stage) + bolt)) * (1 - 0.5 * Dark(stage)) * Math.Pow(1 - Math.Clamp((stage - 2) / ShockWave.Span * 3, 0, 1), 3);

    private static double Bump(double x, double at, double width, double height) => height * Math.Max(0, 1 - Math.Abs(x - at) / width);

    private static double Smooth(double t) => t * t * (3 - 2 * t);
}
