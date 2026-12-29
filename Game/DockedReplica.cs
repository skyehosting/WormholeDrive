using System.Reflection;
using System.Runtime.CompilerServices;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Multiplayer.Replications.InProcess;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Game.Client;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>Driven client bodies can chase a replicated pose by velocity instead of
/// following the parent immediately. Scope the client driving threshold to a confirmed
/// docked approach through the exit. Only local replicas with a matched server
/// report are eligible for correction.</summary>
internal sealed class DockedReplica(Entity shipRoot, double started, long mouth)
{
    private static readonly ConditionalWeakTable<Session, DockedReplica> Active = new();
    private DockedGrids? _assembly;
    private RideNews? _ride;
    private double _began;
    private readonly long _mouth = mouth;
    private readonly Entity _root = shipRoot;
    private DockRepair? _repair;
    private DockCheck? _check;
    private readonly DockExit _exit = new();
    private double _outside;
    private DockRecovery? _recovery;
    private bool? _viewClear;
    private int _frames;
    private int _exitFrame;
    private bool _released;
    private bool _inLane;
    private Action? _restore;
    private double _retry;

    /// <summary>It needs the server's own places, which only a game that runs its server itself can read. On any other server it
    /// could correct nothing, and would only change how the game moves things: so it stays out of it there.</summary>
    private static bool Possible(Session client) => client.TryGet<IInProcessReplicationPairingProvider>() != null;

    // Boarding precedes the first teleport. A pilot can back out without a Ride.
    public static void Board(Session client, BoardingNews news, Entity? ship)
    {
        if (!Possible(client))
            return;
        if (Active.TryGetValue(client, out var old))
        {
            if (old._ride != null && (!news.On || old._check == null))
                return;
            if (!news.On && old._mouth != news.Mouth)
                return;
            if (news.On && old._ride == null && old._mouth == news.Mouth && old._root == ship)
                return;
            Stop(client);
        }
        if (news.On && ship != null && !client.IsUnloading)
            Active.Add(client, new DockedReplica(ship, client.Get<IGameTime>().FrameTime.TotalSeconds, news.Mouth));
    }

    public static void Start(Session client, RideNews news, Entity? ship)
    {
        if (!Possible(client))
            return;
        if (Active.TryGetValue(client, out var previous) && previous._ride?.Id == news.Id && !news.Changed)
            return;
        if (news.Alone || client.IsUnloading)
        {
            Stop(client);
            return;
        }
        double now = client.Get<IGameTime>().FrameTime.TotalSeconds;
        if (previous == null || previous._ride != null || previous._mouth != news.Entrance ||
            (ship != null && previous._root != ship))
        {
            Stop(client);
            if (ship == null)
                return;
            previous = new DockedReplica(ship, now, news.Entrance);
            Active.Add(client, previous);
        }
        previous._ride = news;
        previous._began = now;
        previous._retry = now;
    }

    public static void Stop(Session client)
    {
        if (Active.TryGetValue(client, out var watch))
        {
            Active.Remove(client);
            watch._repair?.Cancel();
            watch.Restore();
        }
    }

    internal static void View(Session client, bool clear)
    {
        if (!Active.TryGetValue(client, out var watch))
            return;
        watch._frames++;
        watch._viewClear = clear;
    }

    public static void Tick(Session client)
    {
        if (!Active.TryGetValue(client, out var watch))
            return;
        try
        {
            if (client.IsUnloading || watch.Finished(client, client.Get<IGameTime>().FrameTime.TotalSeconds))
                Stop(client);
        }
        catch (Exception ex)
        {
            Stop(client);
            Log.Write($"Dock replica check ended: {ex.Message}");
        }
    }

    private bool Finished(Session client, double now)
    {
        if (now < started) return true;
        var root = _root;
        if (root.Gone() || !client.IsEntityInScene(root))
            return true;
        if (_assembly == null && now >= _retry)
        {
            _retry = now + .25;
            _assembly = DockedGrids.Capture(client, root, client.GetEntitiesOfType<CubeGridComponent>());
            if (_assembly != null)
            {
                try { Follow(client.Get<IPhysics>()); }
                catch (Exception ex) { Log.Write($"Dock client driving unavailable: {ex.Message}"); }
            }
        }
        if (_ride is not { } ride)
            return now - started >= 60;
        if (_assembly == null)
            return now - _began > 2;
        if (_check != null)
        {
            _recovery!.ObservePlayer();
            _repair?.Tick(now);
            if (!_released)
            {
                double elapsed = now - _outside;
                bool? clear = _recovery?.ServerClear();
                bool? view = _frames == _exitFrame ? null : _viewClear;
                if (_exit.Ready(elapsed, view, clear))
                {
                    _released = true;
                    Restore();
                }
            }
            return _check.Finished(client, now);
        }
        bool inside = TransitLanes.LaneAt(root.Data.GetWorldTransform().Position) == ride.Lane;
        if (_inLane && !inside)
        {
            _recovery = new DockRecovery(client, ride.Id, _assembly);
            _outside = now;
            _exitFrame = _frames;
            _repair = new DockRepair(client, ride.Id, _assembly, _recovery, now);
            _check = new DockCheck(_assembly, now);
            return _check.Finished(client, now);
        }
        _inLane |= inside;
        return now - _began > (_inLane ? Math.Max(0, ride.Seconds - ride.Age) + 60 : 5);
    }

    private void Follow(IPhysics physics)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var field = physics.GetType().GetField("_bodyDrivingSettings", flags);
        if (field == null || !field.FieldType.IsValueType)
            throw new MissingFieldException("_bodyDrivingSettings");
        var setting = field.FieldType.GetField("m_minTeleportDistanceSquared", flags);
        var copy = field.GetValue(physics)!;
        if (setting?.GetValue(copy) is not float original)
            throw new MissingFieldException("m_minTeleportDistanceSquared");
        if (original <= 0)
            return; // Already owned by another mod.
        setting.SetValue(copy, 0f);
        field.SetValue(physics, copy);
        _restore = () =>
        {
            var latest = field.GetValue(physics)!;
            if (setting.GetValue(latest) is float current && current == 0)
            {
                setting.SetValue(latest, original);
                field.SetValue(physics, latest);
            }
        };
    }

    private void Restore()
    {
        try { _restore?.Invoke(); }
        catch (Exception ex) { Log.Write($"Restoring client driving: {ex.Message}"); }
        _restore = null;
    }
}
