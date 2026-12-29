using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

public enum VoyageEnd { None, Arrived, LeftEarly }

/// <summary>
/// One trip through a wormhole. The ship has a place along the path the whole time, set only by the clock, so leaving
/// early puts it exactly where it had got to.
/// </summary>
public sealed class Voyage
{
    private readonly double _graceSeconds;
    private readonly double _inputHoldSeconds;
    private double _inputSince = double.NaN;
    private bool _letGo;
    /// <summary>This close to the exit there is nothing to gain by leaving, and pilots reach for the throttle.</summary>
    public const double NearlyThere = 3;

    public WayRound Path { get; }
    public double StartedAt { get; }
    public double Seconds { get; }

    /// <param name="startedAt">Server clock, seconds.</param>
    /// <param name="graceSeconds">Pilot input is ignored for this long after entering, so flying in doesn't count as steering out.</param>
    /// <param name="inputHoldSeconds">Input must last this long to count, so a bumped key doesn't end a trip.</param>
    public Voyage(WayRound path, double startedAt, double metresPerSecond, double minimumSeconds, double graceSeconds, double inputHoldSeconds)
    {
        if (!(metresPerSecond > 0))
            throw new ArgumentOutOfRangeException(nameof(metresPerSecond));
        Path = path;
        StartedAt = startedAt;
        Seconds = Math.Max(minimumSeconds, path.Distance / metresPerSecond);
        _graceSeconds = graceSeconds;
        _inputHoldSeconds = inputHoldSeconds;
    }

    public double Progress(double now) => Math.Clamp((now - StartedAt) / Seconds, 0, 1);
    public double Remaining(double now) => Math.Max(0, Seconds - (now - StartedAt));
    public double MetresTravelled(double now) => Path.Distance * Progress(now);
    public Vector3D PositionAt(double now) => Path.At(MetresTravelled(now));
    /// <summary>Which way it goes there: round a planet not the way it set out.</summary>
    public Vector3D DirectionAt(double now) => Path.DirectionAt(MetresTravelled(now));
    public bool InGrace(double now) => now - StartedAt < _graceSeconds;

    /// <summary>
    /// Advances the trip. <paramref name="pilotSteers"/> is whether anyone is moving the ship by hand right now. A throttle
    /// held since before it went in never counts, however long: only one let go and then held again, on purpose.
    /// </summary>
    public VoyageEnd Step(double now, bool pilotSteers)
    {
        if (now - StartedAt >= Seconds)
            return VoyageEnd.Arrived;
        _letGo |= !pilotSteers;
        if (!pilotSteers || !_letGo || InGrace(now) || Remaining(now) < NearlyThere)
        {
            _inputSince = double.NaN;
            return VoyageEnd.None;
        }
        if (double.IsNaN(_inputSince))
            _inputSince = now;
        return now - _inputSince >= _inputHoldSeconds ? VoyageEnd.LeftEarly : VoyageEnd.None;
    }
}
