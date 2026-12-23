using Keen.Game2.Simulation.GameSystems.EntityConfigurators;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.Game2.Simulation;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;

namespace WormholeDrive.Game.Drive;

public enum DriveOrder { None, Open, Close, ChargeNow, Escorts, Block, OpenBackwards, Heat, Ice, Hydrogen, Drain, TryAlarm }

/// <summary>
/// The wormhole drive block. It holds the drive's settings and charge, and draws power to fill itself; the server's
/// <see cref="Server.WormholeServer"/> decides everything else. Present on the server and on every player's game, but only
/// the server copy charges, opens and saves real values.
/// </summary>
public partial class WormholeDriveComponent : GameComponent, IInSceneListener
{
    public static readonly StringId Electricity = StringId.Get("ResourceElectricity");
    private const int ChargeEvery = 10;
    /// <summary>Last in line, like a charging battery: filling up never takes power from thrusters or life support.</summary>
    private const ushort ChargePriority = 0;

    [Component]
    private readonly PowerableBlockComponent _block = null!;
    [Service]
    private readonly ServerInfoProvider _server = null!;

    private DEntityContext _charger;
    private bool _hasCharger;
    private double _chargeKw = -1;

    public float JumpKm { get; set; } = 500f;
    /// <summary>How long its wormholes stand open, in seconds; 0: as the server's rules have it.</summary>
    public float OpenSeconds { get; set; }
    /// <summary>Its wormholes start to close as soon as a ship is through.</summary>
    public bool CloseBehind { get; set; }
    /// <summary>The lights of ships near its wormholes flicker and dim as they tear open.</summary>
    public bool LightFlicker { get; set; } = true;
    /// <summary>What cools it; null while nobody has chosen and neither was found aboard.</summary>
    public Rules.CoolantKind? Coolant { get; set; }
    /// <summary>Whether it turns to the other one when that runs out.</summary>
    public bool BackupCoolant { get; set; } = true;
    public float GateMetres { get; set; } = 25f;
    public string GateId { get; private set; } = "";
    public string PartnerId { get; set; } = "";
    public bool GateOpen { get; set; }
    public double StoredKj { get; set; }
    public float CooldownLeft { get; set; }
    public Rules.HeatState Heat { get; set; }
    public Rules.GatePlace GatePlace { get; set; }
    /// <summary>The name of the alarm it sounds.</summary>
    public string Alarm { get; set; } = Rules.AlarmSounds.All[0].Name;
    /// <summary>Rules a player has switched in its panel while debug is on. The server takes them on its next update.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<(string Rule, bool On)> Switched { get; } = new();
    /// <summary>The player wants to see where the gate would stand. The server shows it and sets this back.</summary>
    public bool ShowGate { get; set; }

    /// <summary>What the drive was last asked to do from its panel or a hotbar. The server takes it on its next update.</summary>
    public DriveOrder Order { get; set; }
    /// <summary>Picked in the panel: the drive a station gate should go to.</summary>
    public string Destination { get; set; } = "";
    /// <summary>Lines shown in the panel, written by the server.</summary>
    public string Status { get; set; } = "";
    public string[] Destinations { get; set; } = [];

    // The ids of our blocks' definitions (tools/content/block_defs.py prints them).
    private static readonly Guid SmallBlock = new("f108d06b-7190-585c-b475-33f41c1d53b9"), StationBlock = new("8ba92829-7cc3-5733-a75e-ef09be0d8435"), LargeBlock = new("c669c459-2221-5805-8a6e-1c88c00051d0");

    public static Guid BlockOf(Rules.DriveSize size) => size switch { Rules.DriveSize.Small => SmallBlock, Rules.DriveSize.Station => StationBlock, _ => LargeBlock };

    public Rules.DriveSize Size => _block.Definition.Guid == SmallBlock ? Rules.DriveSize.Small : _block.Definition.Guid == StationBlock ? Rules.DriveSize.Station : Rules.DriveSize.Large;

    public bool IsServerCopy => _server.IsServer;
    public Session World => Session;
    public PowerableBlockComponent Block => _block;
    public CubeGridComponent Grid => _block.Grid;
    public bool Working => _block.Working;
    public string Name => string.IsNullOrEmpty(_block.DisplayName.RawText) ? _block.Definition.LocalizableBlockTypeDisplayName.EvaluateText() : _block.DisplayName.EvaluateText();
    /// <summary>It holds more than it has room for, and asks for nothing until that is used up.</summary>
    public bool Brimful { get; set; }
    /// <summary>Something it goes by was changed in its panel, or its charge all at once: what the panel says is worked out again at once.</summary>
    public bool Changed { get; set; }
    /// <summary>When a player last had its panel open (Environment.TickCount64).</summary>
    public long WatchedAt { get; set; } = long.MinValue / 2;
    public bool Watched => Environment.TickCount64 - WatchedAt < 2000;
    /// <summary>What it is set to do now costs this much, in kWh. Worked out by the server once a second.</summary>
    public double NeededKwh { get; set; }

    [Init]
    protected void Init(WormholeDriveObjectBuilder ob)
    {
        JumpKm = ob.JumpKm;
        GateMetres = ob.GateMetres;
        GateId = string.IsNullOrEmpty(ob.GateId) ? Guid.NewGuid().ToString("N") : ob.GateId;
        PartnerId = ob.PartnerId ?? "";
        GateOpen = ob.GateOpen;
        StoredKj = ob.StoredKj;
        CooldownLeft = ob.CooldownLeft;
        GatePlace = new Rules.GatePlace(ob.GateRight, ob.GateUp, ob.GateAhead, ob.GateTurn).Sane();
        Heat = new Rules.HeatState(ob.Heat, ob.HeatClimb, ob.HeatTripped, ob.HeatLoad > 0 ? ob.HeatLoad : 1);
        (OpenSeconds, CloseBehind, LightFlicker) = (ob.OpenSeconds, ob.CloseBehind, !ob.NoLightFlicker);
        (Coolant, BackupCoolant) = (Rules.CoolantPlan.Named(ob.Coolant), !ob.NoBackupCoolant);
        Alarm = Rules.AlarmSounds.Find(ob.Alarm).Name;
    }

    [Serializer]
    protected void Serialize(WormholeDriveObjectBuilder ob)
    {
        ob.JumpKm = JumpKm;
        ob.GateMetres = GateMetres;
        ob.GateId = GateId;
        ob.PartnerId = PartnerId;
        ob.GateOpen = GateOpen;
        ob.StoredKj = StoredKj;
        ob.CooldownLeft = CooldownLeft;
        (ob.GateRight, ob.GateUp, ob.GateAhead, ob.GateTurn) = (GatePlace.Right, GatePlace.Up, GatePlace.Ahead, GatePlace.Turn);
        ob.Alarm = Alarm;
        (ob.Heat, ob.HeatClimb, ob.HeatTripped, ob.HeatLoad) = (Heat.Degrees, Heat.Climb, Heat.Tripped, Heat.Hot ? Heat.Load : 1);
        (ob.OpenSeconds, ob.CloseBehind, ob.NoLightFlicker) = (OpenSeconds, CloseBehind, !LightFlicker);
        (ob.Coolant, ob.NoBackupCoolant) = (Coolant is { } kind ? Rules.CoolantPlan.Name(kind) : "", !BackupCoolant);
    }

    /// <summary>A copied or pasted drive keeps the name of the original: give it its own.</summary>
    public void Rename() => GateId = Guid.NewGuid().ToString("N");

    void IInSceneListener.OnAddedToScene()
    {
        if (!_server.IsServer)
            return;
        _charger = ResourceNode.CreateConsumer(Electricity, 0, ChargePriority, ResourceFlowType.Adaptive).AttachTo(this);
        _hasCharger = true;
        _chargeKw = 0;
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        if (_hasCharger)
            Session.MarkEntityForClose(_charger);
        _hasCharger = false;
        _receivedKw = 0;
    }

    /// <summary>How much the drive asks the grid for, in kW. It takes less if there isn't that much spare.</summary>
    public void SetChargeRate(double kilowatts)
    {
        kilowatts = Math.Max(0, Math.Round(kilowatts));
        if (!_hasCharger || kilowatts == _chargeKw)
            return;
        _chargeKw = kilowatts;
        if (kilowatts == 0) _receivedKw = 0;
        _charger.Set(ResourceNode.CreateConsumer(Electricity, (FixedPoint)kilowatts, ChargePriority, ResourceFlowType.Adaptive));
    }

    /// <summary>How often its grid has told it what power it gets. While this stands still, so does the grid.</summary>
    public long Flows { get; private set; }
    private double _receivedKw;

    public string PowerReading()
    {
        var definition = _block.Definition as PowerableBlockDefinition;
        double standby = definition?.ConsumedResource is { } resource ? (double)resource.Amount : 0;
        return Rules.DriveMeter.Describe(Working, standby, _receivedKw);
    }

    [SparseUpdate(ChargeEvery)]
    [GridUpdateOrder.ResourceDistributorUpdate.CollectResults]
    private static void Charge(WormholeDriveComponent drive, in ResourceFlow flow)
    {
        drive._receivedKw = drive._chargeKw > 0 ? (double)flow.CurrentFlow : 0;
        drive.StoredKj += (double)ResourceUnit.FlowValueToFrameValue(flow.CurrentFlow) * ChargeEvery;
        drive.Flows++;
    }
}
