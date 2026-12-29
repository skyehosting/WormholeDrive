using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>When lightning jumps on a station machine, and where: all the time while it holds a gate open, the more the harder it is pressed, now and then while it recharges, hardly ever while it waits.</summary>
public sealed class CoreArcs(DriveCore core, Random chance)
{
    /// <summary>Seconds from one to the next, on average.</summary>
    public const double Working = 0.13, Recharging = 1.6, Waiting = 9;
    /// <summary>How much more often it jumps under full pressure (<see cref="CorePressure"/>).</summary>
    public const double Pressed = 1.2;
    private const double Astray = 0.10; // m to every side: no two hit the same spot

    private double _next = double.NaN;
    private Lamp _lamp;

    /// <summary>Null for as long as there is none to show.</summary>
    public (Vector3 From, Vector3 To)? Next(Lamp lamp, double pressure, double now)
    {
        double often = lamp switch { Lamp.Active => Working / (1 + Pressed * pressure), Lamp.Recharging => Recharging, Lamp.Ready => Waiting, _ => double.PositiveInfinity };
        if (double.IsInfinity(often) || core.Arcs.Count == 0)
        {
            _next = double.NaN;
            return null;
        }
        bool due = now >= _next;
        if (due || double.IsNaN(_next) || lamp != _lamp)
            _next = now + often * (0.4 + 1.2 * chance.NextDouble());
        _lamp = lamp;
        if (!due)
            return null;
        (Vector3 from, Vector3 to) = core.Arcs[chance.Next(core.Arcs.Count)];
        return (from, to + new Vector3(Off(), Off(), Off()));
    }

    private float Off() => (float)(Astray * (2 * chance.NextDouble() - 1));
}
