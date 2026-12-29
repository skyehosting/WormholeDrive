namespace WormholeDrive.Rules;

/// <summary>
/// How finely the Citizen tunnel's walls are drawn (effects.json TunnelDetail), in steps of detail left out: 0 draws all there is,
/// <see cref="Most"/> the least. "Auto" starts with all of it and leaves some out, a small step at a time so it is never seen to change,
/// only while the graphics card takes too long over a frame because of the tunnel; and puts it back when there is room.
/// </summary>
public sealed class TunnelDetail
{
    public const string Auto = "Auto", High = "High", Low = "Low";
    /// <summary>The most steps that can be left out (DETAIL in WormholeField.hlsli is what is left, in as many parts).</summary>
    public const int Most = 32;
    /// <summary>Seconds a step takes: down in eight seconds, back up in sixteen.</summary>
    private const double Down = 0.25, Up = 0.5;
    /// <summary>The card's times come some frames late: what comes in this soon after the tunnel is shown or gone belongs to neither.</summary>
    private const double Settle = 0.5;
    /// <summary>Still too slow with this many steps left out: detail alone won't do.</summary>
    private const int Enough = 8;

    private double _with = double.NaN, _without = double.NaN, _changedAt = double.NegativeInfinity, _steppedAt = double.NegativeInfinity, _lastAt = double.NaN;
    private bool _shown;

    /// <summary>How many steps are left out now.</summary>
    public int LeftOut { get; private set; }

    /// <summary>
    /// Whether two pixels should share one run of the shader (<see cref="TunnelShading"/>), which saves far more than detail does. Once it is
    /// so it stays: going to and fro would be seen, and detail comes back instead when there is room.
    /// </summary>
    public bool Halved { get; private set; }

    /// <summary>A setting as written (any case, or nonsense): one of the three, Auto if it is none.</summary>
    public static string Named(string? written) =>
        new[] { High, Low }.FirstOrDefault(n => string.Equals(written?.Trim(), n, StringComparison.OrdinalIgnoreCase)) ?? Auto;

    /// <summary>
    /// How long the card may take over a frame, in milliseconds: some more than it did without a tunnel, but at least what gives 140 frames a
    /// second, and never held under 60 for the tunnel's sake; where the game alone is slower than that, only a little more than it.
    /// </summary>
    public static double Allowed(double without) =>
        double.IsNaN(without) ? 1000.0 / 60 : Math.Max(Math.Clamp(1.6 * without, 1000.0 / 140, 1000.0 / 60), 1.15 * without);

    /// <summary>Once for every frame the card has finished.</summary>
    /// <param name="now">Seconds.</param>
    /// <param name="gpu">How long the card worked on it, in milliseconds.</param>
    /// <param name="shown">Whether the Citizen tunnel is in the picture.</param>
    public void Frame(double now, double gpu, bool shown)
    {
        if (!double.IsFinite(gpu) || gpu <= 0)
            return;
        double passed = double.IsNaN(_lastAt) ? 0 : Math.Clamp(now - _lastAt, 0, 0.1);
        _lastAt = now;
        if (shown != _shown)
            (_shown, _changedAt, _with) = (shown, now, double.NaN);
        if (now - _changedAt < Settle)
            return;
        if (!shown)
        {
            _without = Eased(_without, gpu, passed / 2);
            return;
        }
        _with = Eased(_with, double.IsNaN(_with) ? gpu : Math.Min(gpu, 1.25 * _with), passed / 0.4); // (one slow frame says little)
        double allowed = Allowed(_without);
        if (_with > allowed && LeftOut >= Enough && !Halved)
        {
            (Halved, _changedAt, _with) = (true, now, double.NaN); // (measured anew from here)
            return;
        }
        if (_with > allowed && LeftOut < Most && now - _steppedAt >= Down)
            (LeftOut, _steppedAt) = (LeftOut + 1, now);
        else if (_with < (Halved ? 0.9 : 0.8) * allowed && LeftOut > 0 && now - _steppedAt >= Up)
            (LeftOut, _steppedAt) = (LeftOut - 1, now);
    }

    private static double Eased(double from, double to, double share) => double.IsNaN(from) ? to : from + (to - from) * Math.Clamp(share, 0, 1);
}
