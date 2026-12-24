using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

// Positions are compared in the same frame of reference. The server's
// entrance offsets are carried by the current server anchor (Target).
internal static class DockPlacement
{
    internal readonly record struct Grid(WorldTransform Client, WorldTransform Server, WorldTransform Target, Vector3 Velocity);

    internal static bool Valid(WorldTransform pose)
    {
        var pos = pose.Position;
        float norm = Quaternion.Dot(pose.Orientation, pose.Orientation);
        return double.IsFinite(pos.LengthSquared()) && norm is >= .999f and <= 1.001f;
    }

    internal static bool Solve(Grid[] grids, out WorldTransform[] goals) => Solve(grids, out goals, out _);

    // The section supplied by the grid is grid-local. Havok expects a pose
    // relative to the shared motion, even for a section on the second ship.
    internal static RelativeTransform SectionOffset(RelativeTransform section, RelativeTransform grid,
        RelativeTransform actual)
    {
        // Relative * Relative uses parent first, unlike Relative * World.
        var expected = grid * section;
        double error = (actual.Position - expected.Position).Length();
        if (!Valid(section * WorldTransform.Identity) || !Valid(grid * WorldTransform.Identity) ||
            !Valid(actual * WorldTransform.Identity) || !Valid(expected * WorldTransform.Identity) ||
            !Docking.Bounded(error, actual.Orientation, expected.Orientation))
            throw new InvalidOperationException($"Invalid grid section transform, delta={error:F4}m");
        return error <= .005 && Math.Abs(Quaternion.Dot(actual.Orientation, expected.Orientation)) >= .9999995
            ? actual : expected;
    }

    // Recover the shared motion frame from an unmoved member. Havok stores
    // each body's pose relative to that frame, not relative to the pilot grid.
    internal static RelativeTransform[] MotionOffsets(WorldTransform[] before, WorldTransform[] goals,
        RelativeTransform[] local)
    {
        if (before.Length < 2 || local.Length != before.Length || goals.Length != before.Length)
            throw new InvalidOperationException("Incomplete motion frame");
        int anchor = 0;
        while (anchor < before.Length && !before[anchor].Equals(goals[anchor])) ++anchor;
        if (anchor == before.Length) throw new InvalidOperationException("No unchanged reference within the shared group");
        var motion = RelativeTransform.Inverse(local[anchor]) * before[anchor];
        if (!Valid(motion)) throw new InvalidOperationException("Invalid motion frame");
        var result = new RelativeTransform[local.Length];
        for (int i = 0; i < local.Length; i++)
        {
            Check(local[i] * motion, before[i], i);
            result[i] = before[i].Equals(goals[i]) ? local[i] :
                (RelativeTransform)WorldTransform.GetRelativeTransform(goals[i], motion);
            Check(result[i] * motion, goals[i], i);
        }
        return result;

        static void Check(WorldTransform actual, WorldTransform expected, int i)
        {
            double delta = Vector3D.Distance(actual.Position, expected.Position);
            if (!Valid(actual) || !Valid(expected) || delta > .03 ||
                !Docking.Aligned(delta, actual.Orientation, expected.Orientation))
                throw new InvalidOperationException($"Inconsistent shared motion frame at grid {i}, delta={delta:F4}m");
        }
    }

    // Synchronous within one DCS phase. Also check unmoved members: an API
    // which translates the entire connected group is not a successful repair.
    internal static void Commit(WorldTransform[] before, WorldTransform[] goals,
        Func<int, WorldTransform> read, Action<int, WorldTransform> write)
    {
        if (before.Length < 2 || before.Length != goals.Length)
            throw new ArgumentException("Incomplete docked group");
        bool Matches(int i, WorldTransform expected)
        {
            var current = read(i);
            return Valid(current) && Docking.Aligned(Vector3D.Distance(current.Position, expected.Position),
                current.Orientation, expected.Orientation);
        }
        for (int i = 0; i < goals.Length; ++i)
            if (!Valid(before[i]) || !Valid(goals[i]) || !Matches(i, before[i]) ||
                !Docking.Bounded(Vector3D.Distance(before[i].Position, goals[i].Position),
                    before[i].Orientation, goals[i].Orientation))
                throw new InvalidOperationException($"Invalid or stale Havok pose at grid {i}");

        int index = 0;
        try
        {
            for (; index < goals.Length; ++index)
                if (!before[index].Equals(goals[index]))
                    write(index, goals[index]);
            for (int i = 0; i < goals.Length; ++i)
            {
                var observed = read(i);
                double delta = Vector3D.Distance(observed.Position, goals[i].Position);
                if (!Valid(observed) || !Docking.Aligned(delta, observed.Orientation, goals[i].Orientation))
                    throw new InvalidOperationException($"Havok readback mismatch at grid {i}, delta={delta:F4}m moved={Vector3D.Distance(observed.Position, before[i].Position):F4}m");
            }
        }
        catch (Exception failure)
        {
            var errors = new List<Exception> { failure };
            for (int i = Math.Min(index, goals.Length - 1); i >= 0; --i)
            {
                if (before[i].Equals(goals[i])) continue;
                try { write(i, before[i]); }
                catch (Exception rollback) { errors.Add(rollback); }
            }
            for (int i = 0; i < before.Length; ++i)
                try
                {
                    if (!Matches(i, before[i]))
                        errors.Add(new InvalidOperationException($"Havok rollback mismatch at grid {i}"));
                }
                catch (Exception rollback) { errors.Add(rollback); }
            throw new AggregateException("Havok correction aborted", errors);
        }
    }

    internal static bool Solve(Grid[] grids, out WorldTransform[] goals, out string rejected)
    {
        goals = new WorldTransform[grids.Length];
        rejected = "missing docked grid";
        if (grids.Length < 2)
            return false;
        int reference = -1;
        double closest = double.PositiveInfinity;
        bool stopped = true;
        for (int i = 0; i < grids.Length; ++i)
        {
            var g = grids[i];
            if (!Valid(g.Client) || !Valid(g.Server) || !Valid(g.Target))
            {
                rejected = $"grid {i} invalid transform";
                return false;
            }
            float speed = g.Velocity.Length();
            if (!float.IsFinite(speed))
            {
                rejected = $"grid {i} invalid server speed";
                return false;
            }
            double serverError = Vector3D.Distance(g.Server.Position, g.Target.Position);
            if (!Docking.Aligned(serverError, g.Server.Orientation, g.Target.Orientation))
            {
                rejected = $"grid {i} server alignment rejected distance={serverError:F4}m rotationDot={Quaternion.Dot(g.Server.Orientation, g.Target.Orientation):F6}";
                return false;
            }
            stopped &= speed < .05f;
            var error = g.Client.Position - g.Server.Position;
            if (error.LengthSquared() < closest && Docking.Reference(error, (Vector3D)g.Velocity)
                && Docking.Aligned(0, g.Client.Orientation, g.Server.Orientation))
            {
                reference = i;
                closest = error.LengthSquared();
            }
        }
        if (!stopped && reference < 0)
        {
            rejected = "no reliable moving reference";
            return false;
        }
        for (int i = 0; i < grids.Length; ++i)
        {
            var g = grids[i];
            // Preserve a reliable moving reference, whichever ship it is.
            var target = stopped ? g.Target : i == reference ? g.Client :
                (RelativeTransform)WorldTransform.GetRelativeTransform(g.Target, grids[reference].Target) * grids[reference].Client;
            double error = Vector3D.Distance(g.Client.Position, target.Position);
            if (!Valid(target) || !Docking.Bounded(error, g.Client.Orientation, target.Orientation))
            {
                rejected = $"grid {i} correction out of bounds distance={error:F4}m rotationDot={Quaternion.Dot(g.Client.Orientation, target.Orientation):F6}";
                return false;
            }
            goals[i] = Docking.Aligned(error, g.Client.Orientation, target.Orientation) ? g.Client : target;
        }
        rejected = "";
        return true;
    }
}
