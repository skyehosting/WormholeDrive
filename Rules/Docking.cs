using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

// Decisions shared by the authority and the client replica. Never infer a dock
// from proximity: callers must establish a live shared-motion constraint first.
internal static class Docking
{
    internal static int Slot(int sharedEnd, int count, int[] inputs, int[] consumers)
    {
        if (sharedEnd < 0 || sharedEnd >= count - 1 || inputs.Length == 0 || consumers.Length == 0)
            return -1;
        int next = sharedEnd + 1;
        return inputs.All(i => i >= 0 && i < next) && consumers.All(i => i >= next && i < count) ? next : -1;
    }

    internal static bool Aligned(double metres, Quaternion expected, Quaternion actual)
    {
        // Half the rotation angle. Opposite quaternion signs describe the same rotation.
        double dot = Math.Abs(Quaternion.Dot(expected, actual));
        return metres is >= 0 and <= 0.10 && dot >= Math.Cos(Math.PI / 360) && dot <= 1.001;
    }

    internal static bool CanWrite(bool active, bool unloading, bool onThread, int expected, int current) =>
        active && !unloading && onThread && expected >= 0 && expected == current;

    // Leave both boundary groups untouched. The callback must see the final
    // physics output and finish before the render job reads root transforms.
    internal static int ClientSlot(int count, int step, int outputs, int end, int render)
    {
        if (step < 0 || outputs < step || end < outputs || render >= count || render <= end)
            return -1;
        return render - 1 > end ? render - 1 : -1;
    }

    // The client can overwrite WorldTransform before stepping. Repair the actual
    // shared bodies only once ALL motion/drive submissions have finished.
    internal static int HavokSlot(int count, int shared, int impulses, int driven, int step)
    {
        if (step < 2 || step >= count || shared < 0 || impulses < shared || driven < impulses)
            return -1;
        return step - 1 > driven ? step - 1 : -1;
    }

    internal static bool Fresh(long now, long stamp, long frame, bool clear, int count, int expected) =>
        clear && count >= 2 && count == expected && frame == stamp && now - stamp is >= 0 and <= 150;

    internal static bool RefreshLayer(bool clear, long ageMs, string native, string scene) =>
        clear && ageMs is >= 0 and <= 150 && native.StartsWith("WormholePassage", StringComparison.Ordinal) &&
        scene is "HeavyGrids" or "Grids" or "Characters";

    // A moving replica can be an entire tick ahead of/behind the local server.
    // Accept only a small discrepancy along the direction of motion as a time shift.
    internal static bool Reference(Vector3D error, Vector3D velocity)
    {
        if (error.LengthSquared() <= .01)
            return true;
        double speed2 = velocity.LengthSquared();
        if (!(speed2 > .01))
            return false;
        double seconds = Vector3D.Dot(error, velocity) / speed2;
        return Math.Abs(seconds) <= .10 && (error - velocity * seconds).LengthSquared() <= .01;
    }

    internal static bool Bounded(double metres, Quaternion before, Quaternion target)
    {
        double dot = Math.Abs(Quaternion.Dot(before, target));
        return metres is >= 0 and <= 25 && dot >= Math.Cos(Math.PI / 36) && dot <= 1.001;
    }

    // Sparse follow-up through the next streaming/cluster change, not just the arrival frame.
    internal static readonly double[] Samples = [0, .25, 1, 3, 5, 7, 10, 30, 60, 75, 90];
}

// Passage and camera updates need not arrive in the same order. Require an
// uninterrupted clear interval, not just a single gap between two messages.
internal sealed class DockExit
{
    internal const double Timeout = 65; // emergence is bounded to 60 s by TripRunner
    private double? _clearSince;

    internal bool Ready(double elapsed, bool? viewClear, bool? serverClear)
    {
        if (elapsed >= Timeout)
            return true;
        if (elapsed < 0 || viewClear != true || serverClear == false)
        {
            _clearSince = null;
            return false;
        }
        _clearSince ??= elapsed;
        return elapsed >= 2 && elapsed - _clearSince.Value >= .5;
    }
}
