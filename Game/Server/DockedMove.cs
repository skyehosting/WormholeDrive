using System.Reflection;
using Keen.Game2.Simulation.GameSystems.FastTravel;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Moves a ship with all that is docked, hinged or locked to it as one, the way the game's own fast travel does
/// (FastTravelServerSessionComponent.Teleport): everybody's place is known against one point, and all are put there in the same step
/// of the world, the one the game made for this, before its grids, characters and physics have their turn. Each keeps the place it has
/// against the ship at that moment. The trip's own books are kept in Session.Update.
/// </summary>
internal sealed class DockedMove(DockedGrids? assembly, double queuedAt, Action<double>? landed)
{
    public DockedGrids? Assembly => assembly;
    public Action<double>? Landed => landed;
    public bool Done { get; private set; }
    public Exception? Failure { get; private set; }
    private bool _cancelled;
    public void Cancel() => _cancelled = true;

    public bool Waiting(double now)
    {
        if (Done)
            return false;
        if (now - queuedAt is >= 0 and < 1)
            return true;
        Cancel();
        Failure = new TimeoutException("The game's step for moving ships did not come in time.");
        return false;
    }

    private const BindingFlags InstanceField = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly FieldInfo? Current = typeof(Scene).GetField("_currentJobGroupIndex", InstanceField);

    private static bool _missing;

    /// <summary>Whether this world has the step fast travel uses. Without it ships go through as they did before
    /// (<see cref="Travellers.Move"/>): perhaps a little shifted, but they go.</summary>
    internal static bool Possible(Session session)
    {
        try
        {
            if (session.Scene.GetSequenceIndicesOf(typeof(FastTravelUpdate.Teleport)).Begin >= 0)
                return true;
            Missing("not in this world's order of work");
        }
        catch (Exception ex)
        {
            Missing(ex.Message);
        }
        return false;
    }

    private static void Missing(string why)
    {
        if (!_missing)
            SE2Core.Log.Write($"Docked ships go through the simple way: the game's step for moving ships wasn't found ({why}).");
        _missing = true;
    }

    /// <summary>For the repair in the player's game (<see cref="Client.DockRepair"/>): whether this is the very moment it asked for.</summary>
    internal static bool CanWrite(Session session, Scene scene, int slot) =>
        Docking.CanWrite(ReferenceEquals(session.Scene, scene), session.IsUnloading,
            scene.IsCurrentThreadDCS(), slot, Current?.GetValue(scene) is int index ? index : -1);

    private Action? _simply;

    public WorldTransform Queue(Session session, Travellers group, WorldTransform from, WorldTransform to,
        Vector3 velocity, IReadOnlyCollection<Entity>? adrift)
    {
        var target = (RelativeTransform)WorldTransform.GetRelativeTransform(group.Root.Data.GetWorldTransform(), from) * to;
        _simply = () => group.Move(group.Root.Data.GetWorldTransform(), target, velocity, adrift);
        var scene = session.Scene;
        scene.MoveToDCS<FastTravelUpdate.Teleport>().OnCompleted(() =>
        {
            if (_cancelled || Done)
                return;
            try
            {
                if (!ReferenceEquals(session.Scene, scene) || session.IsUnloading || !scene.IsCurrentThreadDCS())
                    throw new InvalidOperationException("The world is closing.");
                // (Who was destroyed, or left the game, in this very moment doesn't keep the others here.)
                Entity[] members = group.Members.Where(e => !e.Gone() && session.IsEntityInScene(e) && e.Data.Has<WorldTransform>()).ToArray();
                if (!members.Contains(group.Root))
                    throw new InvalidOperationException("The ship is gone.");
                Apply(group, members, target, velocity, adrift);
            }
            catch (Exception ex) { Failure = ex; }
            finally { Done = true; }
        });
        return target;
    }

    /// <summary>The game's step failed: they are moved at once as ships without others docked are, rather than left where they are.</summary>
    /// <returns>Whether they are there now.</returns>
    public bool Simply(Travellers group)
    {
        if (_simply == null || !group.Alive || group.Root.Gone())
            return false;
        _simply();
        return true;
    }

    private readonly record struct Pose(Entity Entity, WorldTransform Before, WorldTransform After,
        RigidBodyData? Previous, RigidBodyData Motion);

    private void Apply(Travellers group, Entity[] members, WorldTransform target, Vector3 velocity, IReadOnlyCollection<Entity>? adrift)
    {
        var root = group.Root.Data.GetWorldTransform();
        var turn = target.Orientation * Quaternion.Inverse(root.Orientation);
        var led = (Vector3)group.Velocity;
        // Read all live poses before the first teleport.
        var poses = new List<Pose>(members.Length);
        foreach (var e in members)
        {
            var at = e.Data.GetWorldTransform();
            var relative = (RelativeTransform)WorldTransform.GetRelativeTransform(at, root);
            var destination = e == group.Root ? target : relative * target;
            bool dynamic = e.Data.TryGet<RigidBodyData>(out var body);
            var motion = dynamic && adrift?.Contains(e) == true
                ? new RigidBodyData(velocity + Vector3.Transform(body.LinearVelocity - led, turn), Vector3.Transform(body.AngularVelocity, turn))
                : new RigidBodyData(velocity, Vector3.Zero);
            poses.Add(new Pose(e, at, destination, dynamic ? body : null, motion));
        }
        int i = 0;
        try
        {
            for (; i < poses.Count; ++i)
            {
                var p = poses[i];
                p.Entity.Data.Teleport(p.After);
                if (p.Previous.HasValue)
                    p.Entity.Data.Set(p.Motion);
            }
        }
        catch
        {
            for (; i >= 0; --i)
            {
                var p = poses[i];
                try
                {
                    p.Entity.Data.Teleport(p.Before);
                    if (p.Previous is { } original)
                        p.Entity.Data.Set(original);
                }
                catch (Exception rollback) { SE2Core.Log.Write($"Dock rollback {p.Entity.DEntity}: {rollback.Message}"); }
            }
            throw;
        }
    }
}
