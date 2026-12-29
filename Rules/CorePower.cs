namespace WormholeDrive.Rules;

/// <summary>How hard the core of a station machine works, 0 to 1: how large and bright the wormhole in its ball is (DriveCore.hlsli), and how strongly it lights what is round it. It never jumps.</summary>
public sealed class CorePower
{
    /// <summary>At rest, while it charges and cools, and while it holds a gate open.</summary>
    public const double Waiting = 0.12, Recharging = 0.42, Working = 1;
    /// <summary>From nothing to all, in seconds, and back.</summary>
    public const double Rises = 2, Falls = 3.5;

    /// <summary>How much of its brightness it keeps for when something presses in it (<see cref="CorePressure"/>).</summary>
    public const double Spares = 0.18;

    private double _last = double.NaN;

    public double Now { get; private set; }

    public void Move(Lamp lamp, double seconds)
    {
        double wanted = lamp switch { Lamp.Active => Working, Lamp.Recharging => Recharging, Lamp.Ready => Waiting, _ => 0 };
        double step = Math.Max(0, seconds - _last);
        // (One that is seen for the first time has long been doing what it does.)
        Now = double.IsNaN(_last) ? wanted : Now < wanted ? Math.Min(wanted, Now + step / Rises) : Math.Max(wanted, Now - step / Falls);
        _last = seconds;
    }

    /// <summary>How bright it is seen to burn: with a gate open it heaves with the pressure.</summary>
    public double Shown(double pressure) => Now - Spares * Math.Clamp((Now - Recharging) / (Working - Recharging), 0, 1) * (1 - Math.Clamp(pressure, 0, 1));
}
