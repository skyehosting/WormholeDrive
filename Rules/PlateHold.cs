using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How one plate of the Vessel holds against what presses from inside (<see cref="CorePressure"/>). It can only do what its rod lets it: be drawn in closer, and
/// turn about the rod. Its motor corrects in small steps: it waits until the plate is too far from where it should be, brings it there, and stops.
/// Until it has caught up the plate is pushed out a little. Neighbours turn against each other like gears that mesh, so that the edges that face each other keep their distance.
/// </summary>
/// <param name="fromHeart">Where the plate is, from the middle of the ball, on the block.</param>
/// <param name="lies">How it hangs there: its own x points out of the ball.</param>
public sealed class PlateHold(Vector3 fromHeart, Quaternion lies)
{
    /// <summary>How much of the way it had lifted it is drawn in again under full pressure, and by how many degrees it is turned. At <see cref="Most"/> of it nothing touches, nor with it 8 cm further out (tried on the model).</summary>
    public const double DrawnIn = 0.22, Turned = 5.8, Most = 1.2;
    /// <summary>Metres it is pushed out by a pressure its motor has not caught up with yet.</summary>
    public const double PushedOut = 0.12;
    /// <summary>How far it may be off before its motor corrects it, how near is good enough, and how fast the motor goes, all of full pressure (a second).</summary>
    public const double Slack = 0.07, Good = 0.01, Pace = 0.5;
    /// <summary>Metres from a plate's middle to the rod that holds it, for those before a clamp (tools/content/drives/vessel.py: LAT, HOLD).</summary>
    public const float RodAside = 0.337f;
    private const double Shakes = 0.0035, ShakesOften = 8.5; // metres and times a second, under full pressure

    private readonly int _eighth = (int)Math.Round(Math.Atan2(fromHeart.X, -fromHeart.Z) / (Math.PI / 4)) & 7;
    private readonly int _row = Math.Abs(fromHeart.Y) < 0.1f || fromHeart.X * fromHeart.X + fromHeart.Z * fromHeart.Z < 0.1f ? 0 : Math.Sign(fromHeart.Y);
    private double _held, _over, _shake, _last = double.NaN;

    /// <summary>Its motor runs.</summary>
    public bool Corrects { get; private set; }
    /// <summary>How hard it holds, 0 to about 1: as hard as it was pressed when its motor last stopped.</summary>
    public double Held => _held;

    public void Move(double pressure, double seconds)
    {
        double since = double.IsNaN(_last) ? 0 : Math.Clamp(seconds - _last, 0, 0.25);
        _last = seconds;
        // (The pressure runs round the ball: not every plate has it at the same time.)
        double around = _eighth * Math.PI / 4 + _row * 0.9, wanted = pressure * (0.82 + 0.18 * Math.Sin(around - 2 * Math.PI * 0.31 * seconds));
        _shake = Shakes * pressure * pressure * Math.Sin(2 * Math.PI * ShakesOften * seconds + 5 * around);
        double off = wanted - _held;
        Corrects = Math.Abs(off) > (Corrects ? Good : Slack);
        if (Corrects)
            _held += Math.Clamp(off, -Pace * since, Pace * since);
        _over = wanted - _held;
    }

    /// <summary>Where it is, turned about its rod and trembling under the load.</summary>
    /// <param name="at">Where it would be with nothing pressing, and <paramref name="turned"/> how.</param>
    /// <param name="open">How far open it is, 0 to 1: shut it lies still.</param>
    /// <param name="lift">Metres it lifts as it opens.</param>
    public (Vector3 At, Quaternion Turned) Hold(Vector3 at, Quaternion turned, double open, double lift)
    {
        double held = Math.Min(_held, Most);
        if (open <= 0 || held <= 0 && _over <= 0)
            return (at, turned);
        Vector3 outwards = turned * Vector3.UnitX, up = turned * Vector3.UnitY;
        double degrees = Turned * held * open * (_row == 0 ? 0 : (_eighth + (_row > 0 ? 1 : 0)) % 2 == 0 ? 1 : -1);
        Quaternion twist = Quaternion.CreateFromAxisAngle(outwards, (float)(degrees * Math.PI / 180));
        // (The rod is nearer to the middle height of the ball than the plate is.)
        Vector3 rod = at + up * (_eighth % 2 == 0 ? 0 : -_row * MathF.Sign((lies * Vector3.UnitY).Y) * RodAside);
        double outBy = Math.Max(PushedOut * _over - DrawnIn * lift * held, -DrawnIn * lift * Most) + _shake;
        return (rod + twist * (at - rod) + outwards * (float)(outBy * open), twist * turned);
    }
}
