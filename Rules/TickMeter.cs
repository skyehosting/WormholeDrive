using System.Globalization;

namespace WormholeDrive.Rules;

/// <summary>What the mod itself takes of each server tick, told once a minute: while ships are in a wormhole, and while none are.</summary>
/// <param name="part">What is measured, for the line in the log.</param>
public sealed class TickMeter(string part = "the mod's own part of each server tick")
{
    public const double Every = 60;
    private readonly List<double> _calm = new(), _busy = new();
    private double _since = double.NaN;
    private int _mostTrips;

    /// <param name="now">Seconds.</param>
    /// <returns>A line for the log when a minute is full.</returns>
    public string? Add(double now, double milliseconds, int trips)
    {
        if (double.IsNaN(_since) || now < _since)
            _since = now;
        (trips > 0 ? _busy : _calm).Add(milliseconds);
        _mostTrips = Math.Max(_mostTrips, trips);
        if (now - _since < Every)
            return null;
        string told = $"Benchmark, {part}: "
            + string.Join("; ", new[] { Tell("no trip under way", _calm), Tell($"trips under way (up to {_mostTrips})", _busy) }.Where(t => t != null)) + ".";
        _calm.Clear();
        _busy.Clear();
        (_since, _mostTrips) = (now, 0);
        return told;
    }

    private static string? Tell(string when, List<double> ticks) => ticks.Count == 0 ? null : string.Create(CultureInfo.InvariantCulture,
        $"{when}: {ticks.Average():0.000} ms on average, 99% of ticks under {BenchmarkRun.Share(ticks, 0.99):0.000} ms, longest {ticks.Max():0.00} ms ({ticks.Count} ticks)");
}
