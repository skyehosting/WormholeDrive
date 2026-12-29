using System.Diagnostics;
using System.Globalization;
using System.Text;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.Render.Utils;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The Benchmark setting of effects.json: measures what wormholes cost on this PC (<see cref="BenchmarkRun"/>) with the game's
/// own timer of the graphics card, which vertical sync and frame limits don't touch, and writes it to benchmark.txt and the log.
/// </summary>
internal sealed class Benchmark : IDisposable
{
    private static readonly (BenchmarkPlace Place, string Name)[] Places =
    [
        (BenchmarkPlace.Far, "far away (under a third of the screen's height)"),
        (BenchmarkPlace.Near, "near (a third of the screen's height and up)"),
        (BenchmarkPlace.AtOpening, "at the opening (as tall as the screen and up)"),
        (BenchmarkPlace.Tunnel, "inside the tunnel (the whole screen)"),
    ];

    private readonly BenchmarkRun _run = new();
    private readonly Action<string> _notify;
    private readonly int _steps;
    private readonly RenderTimes _times = new("Benchmark");
    private readonly HashSet<BenchmarkPlace> _told = new();
    private readonly List<double> _own = new();
    private float _scaledFrom = float.MaxValue, _scaledTo;
    private bool _disposed;

    /// <summary>Wormholes are left out of this frame.</summary>
    public bool Hiding { get; private set; }

    /// <param name="notify">Shows a line to the player.</param>
    public Benchmark(EffectSettings settings, Action<string> notify)
    {
        (_notify, _steps) = (notify, settings.Steps);
        notify("Benchmark on. Look at a wormhole, or fly through one: it blinks once a second while it is measured, and stops by itself.");
        Log.Write("Benchmark on (effects.json).");
    }

    /// <summary>Once a frame, before wormholes are placed.</summary>
    public void Tick(BenchmarkPlace place)
    {
        double time = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        while (_times.TryTake(out var frame))
        {
            _run.Sample(time, frame.Cost);
            if (frame.Scaling > 0)
                (_scaledFrom, _scaledTo) = (Math.Min(_scaledFrom, frame.Scaling), Math.Max(_scaledTo, frame.Scaling));
        }
        Hiding = !_times.Broken && _run.Step(time, place);
        foreach ((BenchmarkPlace at, string name) in Places)
            if (_run.Done(at) && _told.Add(at) && _run.Result(at) is { } result)
            {
                _notify(string.Create(CultureInfo.InvariantCulture, $"Measured {name}: {result.Extra.Gpu:0.00} ms of graphics card time a frame."));
                Write();
            }
    }

    /// <summary>How long the mod's own work for a frame took, in milliseconds.</summary>
    public void Worked(double milliseconds)
    {
        if (_own.Count < 36_000)
            _own.Add(milliseconds);
    }

    private string Report()
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.AppendLine(c, $"WormholeDrive {PluginVersion.Text} benchmark, {DateTime.Now:yyyy-MM-dd HH:mm}");
        try
        {
            var system = RenderEngineComponent.Instance.RenderContracts.GetRenderSystem();
            text.AppendLine(c, $"Graphics card: {system.Adapter.Name}, driver {system.Adapter.DriverVersion}");
            text.AppendLine(c, $"Resolution: {system.DisplaySettings.Resolution.X} x {system.DisplaySettings.Resolution.Y}{(_scaledTo > 0 ? string.Create(c, $", drawn at {_scaledTo:0}% of it each way") : "")}");
        }
        catch (Exception ex)
        {
            text.AppendLine(c, $"Graphics card unknown: {ex.Message}");
        }
        text.AppendLine(c, $"Steps: {_steps} (effects.json)");
        if (_scaledTo - _scaledFrom > 1)
            text.AppendLine(c, $"NOTE: the game changed its drawing scale meanwhile ({_scaledFrom:0}% to {_scaledTo:0}%), which hides part of the cost. Set a fixed scale and measure again.");
        text.AppendLine();
        text.AppendLine("Graphics card time a frame, with wormholes and without them at the same spot:");
        foreach ((BenchmarkPlace place, string name) in Places)
            text.AppendLine(_run.Result(place) is not { } r ? $"  {name}: not measured" : string.Create(c,
                $"  {name}: {r.Extra.Gpu:0.00} ms for the wormhole (half of the pairs between {r.GpuFrom:0.00} and {r.GpuTo:0.00}); {r.With.Gpu:0.00} ms with, {r.Without.Gpu:0.00} without; render thread {r.Extra.RenderThread:+0.00;-0.00;0.00} ms; frame {r.With.Frame:0.0} ms with, {r.Without.Frame:0.0} without; {r.Pairs} pairs{(_run.Done(place) ? "" : ", NOT ENOUGH YET")}"));
        text.AppendLine();
        text.AppendLine(c, $"The mod's own work on the processor, a frame: {(_own.Count == 0 ? 0 : _own.Average()):0.000} ms on average, 99% under {BenchmarkRun.Share(_own, 0.99):0.000} ms ({_own.Count} frames)");
        return text.ToString();
    }

    private void Write()
    {
        string report = Report(), file = Path.Combine(PluginPaths.Data, "benchmark.txt");
        Log.Write(report.TrimEnd());
        try
        {
            File.WriteAllText(file, report);
        }
        catch (Exception ex)
        {
            Log.Write($"{file} couldn't be written: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Hiding = false;
        _times.Dispose();
        if (Places.Any(p => _run.Result(p.Place) != null))
            Write();
    }
}
