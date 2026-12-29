using System.Collections.Concurrent;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Marks on this player's own screen: the way to places they asked for, and for a minute where the gates of a station lead that they
/// have come out at. The player's own GPS entries are not touched, and none is made.
/// </summary>
internal sealed class WayMarks(Session session) : IDisposable
{
    private const double There = 2000; // metres: whoever is that near has found it
    private static readonly ColorSRGB Violet = new(178, 128, 255, 255);
    /// <summary>Ways a panel says are no longer wanted.</summary>
    private static readonly ConcurrentQueue<string> Dropped = new();
    private readonly Dictionary<string, (OwnMark Mark, double Until)> _marks = new();

    public static void Drop(string id) => Dropped.Enqueue(id);

    public void Take(WayNews way, double now)
    {
        Remove(way.Id);
        if (way.At is { } at && OwnMark.Put(session, way.Name, at, Violet) is { } mark)
            _marks[way.Id] = (mark, way.Seconds is { } seconds ? now + seconds : double.PositiveInfinity);
        Tell();
    }

    /// <param name="eye">Where the player is.</param>
    public void Tick(Vector3D eye, double now)
    {
        bool changed = false;
        while (Dropped.TryDequeue(out string? id))
            changed |= Remove(id);
        if (_marks.Count > 0)
            foreach ((string id, (OwnMark mark, double until)) in _marks.ToList())
                if (now > until || double.IsPositiveInfinity(until) && (mark.At - eye).LengthSquared() < There * There)
                    changed |= Remove(id);
        if (changed)
            Tell();
    }

    public void Dispose()
    {
        foreach (string id in _marks.Keys.ToList())
            Remove(id);
        Dropped.Clear();
        Tell();
    }

    private bool Remove(string id)
    {
        if (!_marks.Remove(id, out var old))
            return false;
        old.Mark.Dispose();
        return true;
    }

    private void Tell() => PlacesKnown.Shown(_marks.Keys.ToHashSet());
}
