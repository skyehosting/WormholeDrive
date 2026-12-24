using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

// Local play only. Server entities are opaque keys for copied values, never
// read or written from a client scene. Do not drive the pilot or change velocities.
internal sealed class DockRepair(Session client, long trip, DockedGrids assembly, DockRecovery recovery, double arrival)
{
    private const int MaxWrites = 4;
    private const int MaxSectionAttempts = 2;
    private readonly Entity[] _members = assembly.Members.ToArray();
    private double _next = arrival + .25, _queued;
    private bool _pending, _cancelled, _verify;
    private int _writes;
    private bool _sectionsQueued;
    private int _sectionAttempts;
    private Scene? _scene;
    private int _slot, _input;
    private Entity[] _suspect = [];
    private bool _writeWarning, _sectionWarning;

    public void Cancel() => _cancelled = true;

    private static int Count(Scene scene)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        return (typeof(Scene).GetField("_continuationQueues", flags)?.GetValue(scene) as Array)?.Length ?? 0;
    }

    private static int Phase(Scene scene, string suffix, bool begin = false)
    {
        var type = typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok.PhysicsUpdate" + suffix);
        if (type == null) return -1;
        try
        {
            var range = scene.GetSequenceIndicesOf(type);
            return begin ? range.Begin : range.End;
        }
        catch (KeyNotFoundException) { return -1; }
    }

    internal static int HavokSlot(Scene scene, out string schedule)
    {
        int shared = Phase(scene, "+OnApplyDataForSharedMotionDynamicBodies"), impulses = Phase(scene, "+OnApplySharedMotionImpulses");
        int driven = Phase(scene, "+OnCollectDataForTransformDrivenBodies"), step = Phase(scene, "+OnStep", true);
        int slot = Docking.HavokSlot(Count(scene), shared, impulses, driven, step);
        schedule = $"havokInput={slot} shared={shared} impulses={impulses} driven={driven} stepBegin={step}";
        return slot;
    }

    internal static int ClientSlot(Scene scene, out string schedule)
    {
        int count = Count(scene);
        int step = Phase(scene, "+OnStep"), outputs = Phase(scene, "+SimulationOutputsCollected"), end = Phase(scene, "");
        var draw = Type.GetType("Keen.VRage.Game.Client.Render.RootEntityRenderComponent+RenderUpdateJob, VRage.Game.Client");
        int render = -1;
        if (draw != null)
            try { render = scene.GetSequenceIndicesOf(draw).Begin; }
            catch (KeyNotFoundException) { }
        int slot = Docking.ClientSlot(count, step, outputs, end, render);
        schedule = $"postPhysics slot={slot} count={count} step={step} outputs={outputs} physicsEnd={end} render={render}";
        return slot;
    }

    public void Tick(double now)
    {
        if (_cancelled)
            return;
        try
        {
            if (_pending)
            {
                if (now - _queued >= 1)
                    Stop("client physics phase timed out");
                return;
            }
            if (now < _next)
                return;
            _next = now + (now - arrival < 10 || _verify || _suspect.Length > 0 ? .25 : 1);
            bool verify = _verify;
            _verify = false;
            var keys = _members.Select(recovery.Paired).ToArray();
            if (keys.Any(k => k == null) || keys.Distinct().Count() != keys.Length)
            {
                Defer();
                return;
            }
            var scene = client.Scene;
            if (_scene == null)
            {
                _scene = scene;
                _slot = ClientSlot(scene, out var schedule);
                _input = HavokSlot(scene, out var inputSchedule);
                if (_slot >= 0 && (_input < 0 || _input >= _slot))
                    WarnWrite($"unsupported client schedule ({schedule} {inputSchedule})");
            }
            int slot = _slot;
            if (slot < 0 || !ReferenceEquals(scene, _scene))
            {
                Stop("no verified post-physics phase before render");
                return;
            }
            _queued = now;
            _pending = true;
            if ((_sectionsQueued || (_suspect.Length != 0 && _writes < MaxWrites)) && _input >= 0 && _input < slot)
            {
                new Scene.DCSToken(scene, _input).OnCompleted(() =>
                {
                    try
                    {
                        if (_cancelled) return;
                        if (!DockedMove.CanWrite(client, scene, _input) || !assembly.Connected(client, exact: true))
                        {
                            Stop("client phase, scene or dock membership changed");
                            return;
                        }
                        if (Plan(keys, out var moves, out var before, out var goals))
                        {
                            if (_sectionsQueued && moves.Count == 0)
                            {
                                RefreshSections(before);
                            }
                            else if (_suspect.Length > 0 && _suspect.SequenceEqual(moves))
                            {
                                try { DockMotion.Apply(client.Get<IPhysics>(), _members, before, goals); }
                                catch (Exception ex)
                                {
                                    // Disable writes but keep checking layers.
                                    _input = -1;
                                    string failure = ex is AggregateException ? ex.Message : ex.GetBaseException().Message;
                                    WarnWrite(failure);
                                    _suspect = [];
                                    Observe();
                                    return;
                                }
                                _writes++;
                                _sectionAttempts = 0;
                                _verify = true;
                                _suspect = [];
                                _next = now;
                            }
                            else Defer();
                        }
                        Observe();
                    }
                    catch (Exception ex) { Stop(ex is AggregateException ? ex.Message : ex.GetBaseException().Message); }
                });
            }
            else Observe();

            void Observe() => new Scene.DCSToken(scene, slot).OnCompleted(() =>
            {
                try
                {
                    if (_cancelled)
                        return;
                    if (!DockedMove.CanWrite(client, scene, slot))
                    {
                        Stop($"client scene or DCS phase changed (expected {slot}, onThread={scene.IsCurrentThreadDCS()})");
                        return;
                    }
                    double elapsed = now - arrival;
                    bool applied = _verify;
                    recovery.CheckLayers(elapsed, applied || verify);
                    if (!Plan(keys, out var live, out _, out _)) return;
                    if (applied) return; // Always check the next complete physics tick too.
                    _sectionsQueued = live.Count == 0 && _sectionAttempts < MaxSectionAttempts && _input >= 0 && _input < slot;
                    if (_sectionsQueued) _next = now;
                    if (live.Count == 0 || _writes >= MaxWrites || _input < 0 || _input >= slot)
                    {
                        if (live.Count > 0 && _writes >= MaxWrites)
                            WarnWrite("correction limit reached");
                        _suspect = [];
                        return;
                    }
                    _suspect = live.ToArray();
                    _next = now + .25;
                }
                catch (Exception ex) { Stop(ex.Message); }
                finally { _pending = false; }
            });
        }
        catch (Exception ex) { Stop(ex.Message); }
    }

    // A grid correction can leave its pre-existing sections in the previous
    // motion frame. Check on a stable tick and verify any change once.
    private void RefreshSections(WorldTransform[] before)
    {
        _sectionsQueued = false;
        ++_sectionAttempts;
        try
        {
            if (!DockMotion.Refresh(client.Get<IPhysics>(), _members, before))
                _sectionAttempts = MaxSectionAttempts;
        }
        catch (Exception ex)
        {
            if (ex is AggregateException) _sectionAttempts = MaxSectionAttempts;
            if (_sectionAttempts >= MaxSectionAttempts && !_sectionWarning)
            {
                _sectionWarning = true;
                Log.Write($"Trip {trip} dock section correction unavailable: {ex.GetBaseException().Message}");
            }
        }
    }

    private bool Plan(Entity?[] keys, out List<Entity> moves, out WorldTransform[] original, out WorldTransform[] goals)
    {
        moves = [];
        original = new WorldTransform[keys.Length];
        goals = [];
        var physics = client.Get<IPhysics>();
        var entries = new DockPlacement.Grid[keys.Length];
        long stamp = 0;
        DEntity anchor = default;
        for (int i = 0; i < keys.Length; ++i)
        {
            var body = _members[i];
            if (body.Gone() || !client.IsEntityInScene(body)) return Defer();
            if (!body.Data.Has<RigidBodyData>()) return Defer();
            if (!body.Data.TryGet<WorldTransform>(out var replica)) return Defer();
            if (DockHavok.Read(physics, body, out var at) != null) return Defer();
            if (TransitLanes.LaneAt(at.Position) >= 0 || TransitLanes.LaneAt(replica.Position) >= 0)
                return Defer();
            if (keys[i] != recovery.Paired(body)) return Defer();
            original[i] = at;
            if (DockReport.Read(keys[i], trip) is not { } p) return Defer();
            if (i > 0 && p.AnchorId != anchor) return Defer();
            long clock = Environment.TickCount64;
            if (!Docking.Fresh(clock, p.Clock, i == 0 ? p.Clock : stamp, p.Clear, p.GridCount, keys.Length))
                return Defer();
            stamp = p.Clock;
            anchor = p.AnchorId;
            entries[i] = new DockPlacement.Grid(at, p.At, p.Target, p.Velocity);
        }
        if (!DockPlacement.Solve(entries, out goals, out _))
            return Defer();
        for (int i = 0; i < keys.Length; ++i)
        {
            var before = entries[i].Client;
            if (!before.Equals(goals[i]))
                moves.Add(_members[i]);
        }
        return true;
    }

    private bool Defer()
    {
        _suspect = [];
        _sectionsQueued = false;
        return false;
    }

    private void WarnWrite(string reason)
    {
        if (!_writeWarning) Log.Write($"Trip {trip} dock correction unavailable: {reason}");
        _writeWarning = true;
    }

    private void Stop(string reason)
    {
        Cancel();
        Log.Write($"Trip {trip} dock correction stopped: {reason}.");
    }
}
