using System.Collections.Concurrent;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.Render.Utils;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// What each frame cost, by the game's own timer of the graphics card, which vertical sync and frame limits don't touch. The times
/// arrive on the render thread, some frames late, and wait here until they are taken.
/// </summary>
internal sealed class RenderTimes : IVRageRenderStatsRecorder, IDisposable
{
    private readonly ConcurrentQueue<(FrameCost Cost, float Scaling)> _arrived = new();
    private StatsRecorderEngineComponent? _source;
    private volatile bool _disposed, _broken;

    /// <param name="what">Who asks, for the log.</param>
    public RenderTimes(string what)
    {
        // On the engine's own thread: it goes through its listeners there.
        Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
        {
            if (_disposed)
                return;
            try
            {
                StatsRecorderEngineComponent source = Singleton<VRageCore>.Instance.Engine.Get<StatsRecorderEngineComponent>();
                source.RegisterRenderStatsRecorder(this);
                _source = source;
            }
            catch (Exception ex)
            {
                _broken = true;
                Log.Write($"{what}: the game's timer of the graphics card can't be read: {ex.Message}");
            }
        });
    }

    /// <summary>There is no timer to be had: nothing will ever arrive.</summary>
    public bool Broken => _broken;

    public void RecordRenderFrame(in RenderFrameStatistics.FrameStatistics frameStats)
    {
        if (_arrived.Count < 1000)
            _arrived.Enqueue((new FrameCost(frameStats.PresentStats.GPUWorkDuration.TotalMilliseconds, frameStats.RenderThreadWorkDelta.TotalMilliseconds,
                frameStats.PresentTimeDelta.TotalMilliseconds), frameStats.ScreenScalingPercent));
    }

    public bool TryTake(out (FrameCost Cost, float Scaling) frame) => _arrived.TryDequeue(out frame);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _source?.UnregisterRenderStatsRecorder(this);
    }
}
