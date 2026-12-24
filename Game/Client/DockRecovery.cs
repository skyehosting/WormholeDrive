using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Multiplayer.Replications.InProcess;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

// Bind the original client grids to their in-process server snapshots.
internal sealed class DockRecovery(Session client, long trip, DockedGrids grids)
{
    private readonly HashSet<Entity> _refreshed = [];
    private Entity? _serverRoot, _observed;
    private bool _warned;
    private double _nextLayerCheck;

    internal Entity? Paired(Entity e) =>
        client.TryGet<IInProcessReplicationPairingProvider>()?.GetPairedObject(e);

    public bool? ServerClear()
    {
        try
        {
            _serverRoot ??= Paired(grids.Root);
            return _serverRoot == null ? null : DockReport.Read(_serverRoot, trip)?.Clear == true;
        }
        catch (Exception ex) { Warn(ex); return null; }
    }

    public void ObservePlayer()
    {
        var observed = client.Get<ClientPlayersSessionComponent>()?.LocalPlayerController?.CameraSystem?.ObservedEntity;
        if (_observed == observed) return;
        _observed = observed;
        _nextLayerCheck = 0;
    }

    // A passage layer can survive in Havok after the scene layer is back to
    // normal. Re-submit the scene layer at most once per body after clearance.
    public void CheckLayers(double elapsed, bool force)
    {
        if (!force && elapsed < _nextLayerCheck) return;
        _nextLayerCheck = elapsed + (elapsed < 10 ? 1 : 10);
        try
        {
            var physics = client.Get<IPhysics>();
            foreach (var grid in grids.Members) Check(grid);
            if (_observed is { } person && !grids.Members.Contains(person)) Check(person);

            void Check(Entity body)
            {
                if (_refreshed.Contains(body) || body.Gone() || !client.IsEntityInScene(body) ||
                    DockReport.Read(Paired(body), trip) is not { Clear: true } pose ||
                    DockHavok.Read(physics, body, out _) != null ||
                    !physics.TryGetEntityLayer(body.DEntity, out var layer) ||
                    DockHavok.NativeLayer(body) is not int index) return;
                var layers = PassLayers.Configuration.Layers;
                if (index < 0 || index >= layers.Length ||
                    !Docking.RefreshLayer(pose.Clear, Environment.TickCount64 - pose.Clock,
                        layers[index].ToString(), layer.ToString())) return;
                _refreshed.Add(body);
                physics.SetEntityLayer(body.DEntity, layer);
            }
        }
        catch (Exception ex) { Warn(ex); }
    }

    private void Warn(Exception ex)
    {
        if (!_warned) Log.Write($"Trip {trip} dock recovery unavailable: {ex.Message}");
        _warned = true;
    }
}
