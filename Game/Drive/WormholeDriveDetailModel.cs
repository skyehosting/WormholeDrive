using System.Collections.ObjectModel;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Library.UI;
using Keen.VRage.Library.UI.PropertyInspector;
using Keen.VRage.Library.UI.PropertyInspector.Visibility;
using Keen.VRage.Multiplayer.Annotations;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;

using RangeAttribute = Keen.VRage.Library.Serialization.Validation.RangeAttribute<float>;

namespace WormholeDrive.Game.Drive;

/// <summary>
/// The wormhole drive's page in the control panel, shared by the server and the players' games. Ships see a jump distance;
/// stations see a gate size and a list of stations to link to. Both buttons also go on cockpit hotbars.
/// </summary>
[Replicate]
[BlockDetailDisplayMode(DisplayMode.Controls | DisplayMode.StatusInfo)]
[NoTextKeyValidation]
public partial class WormholeDriveDetailModel : BlockDetailModel
{
    // ---- What the panel shows, in this order ----
    // The game lists members as the compiler has them: what is written out here, buttons with it, and what is made from [Notify]
    // fields after all of that. So what is shown is written out here, in groups, and passes everything on to the settings below,
    // which the server and the players' games exchange. Those are known to each other by their place in the list: what is below
    // keeps its order, and what is here is marked [NoReplicate], or a game and a server of two versions would misread each other.
    // [NoSerialize] keeps it out of saving and out of the table of types, which each side numbers for itself. But the game's panel
    // leaves out what is marked so, unless an attribute makes it show: ForceShowInInspector, and where it depends on something
    // ShowForceWritableInInspectorWhen in place of ShowInInspectorWhen. (A member with two such attributes breaks the whole page.)
    // A label here is also what a hotbar calls it. The panel has room for about 26 letters of it; what a button says may be longer.
    private const string Where = "Known Signatures", Main = "Wormhole", Gate = "Gate", Cool = "Cooling", Warn = "Alarm", Visuals = "Visuals (your screen only)", Test = "Testing (debug)";

    [NoSerialize, NoReplicate, NoCopyPaste, ForceShowInInspector, NoToolbarAction, Label("Status"), Multiline, ReadOnlyInInspector]
    public string StatusNow => Status;

    // The box to pick from where to: drawn by Game/Client/PlacesRow.cs in place of this line, which is only read where that can't be.
    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Where), Label("Known Signatures"), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public string KnownSignatures { get => "Can't be shown in this version of the game"; set { } }

    [NoSerialize, NoReplicate, NoCopyPaste, Group(Main), Label("Link to station"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: true),
     ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public ObservableCollection<PanelChoice> LinkList => _linkList ??= PanelChoice.Mirror(Destinations);
    private ObservableCollection<PanelChoice>? _linkList;

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(LinkList))]
    public PanelChoice? LinkPicked
    {
        get => PanelChoice.Named(LinkList, Destination);
        // (No station is a choice too. But a list that has just lost its choice says the same, and then the drive's stays.)
        set { if (value != null || LinkPicked != null) Destination = value?.Name; }
    }

    // What opens and closes comes first: Game/Client/DriveButtonsRow.cs puts these four two to a line, "Close" under "Open".
    // Runs in the player's game: the press travels to the server as a counter that went up.
    [Group(Main), Button("Open wormhole"), Label("Open wormhole"), ActionIcon("ActionIconButton"), WritableInInspectorWhen(nameof(CanOpen), WritableWhen.True)]
    public void Open() => OpenPresses++;

    [Group(Main), Button("Close wormhole"), Label("Close wormhole"), ActionIcon("ActionIconButton"), WritableInInspectorWhen(nameof(CanClose), WritableWhen.True)]
    public void Close() => ClosePresses++;

    // Its back to the ship, so that flying straight on goes in from behind: the way into the dark passage. Ships only: a gate has both sides already.
    [Group(Main), Button("Open backwards"), Label("Open wormhole backwards"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(IsStation), ShowWhen.False), WritableInInspectorWhen(nameof(CanOpenBackwards), WritableWhen.True)]
    public void OpenBackwards() => BackwardsPresses++;

    // Always there to press, so that a hotbar has it too: the server says if there is nothing to shut. Only shown where the server knows it.
    [Group(Main), Button("Shut down tunnel"), Label("Shut down tunnel"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(CanShutDown), ShowWhen.True)]
    public void ShutDownTunnel() => Ask(new Rules.Request(Rules.ServerWords.Shutdown));

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction]
    public bool CanShutDown => ServerRules.Knows.Contains(Rules.ServerWords.Shutdown);

    // Whatever place is picked: where the ship points, as far as the slider says. For whoever is under fire, so it is for hotbars: in the panel "Blind" is the first line of the list.
    [Group(Main), Button("Open blind"), Label("Open blind"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(Never), ShowWhen.True)]
    public void OpenStraightAhead() => Ask(new Rules.Request("ahead"));

    // Picks it. In the panel it is a line of the list, so this one is for hotbars.
    [Group(Main), Button("Back to where I came from"), Label("Back to where I came from"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(Never), ShowWhen.True)]
    public void PickBack() => Ask(new Rules.Request("goal") { Id = Rules.PlaceBook.Back });

    // For hotbars as well: the round of whoever sits there, without opening the panel. The server says on screen which it is.
    [Group(Main), Button("Next favourite"), Label("Next favourite"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(Never), ShowWhen.True)]
    public void NextFavourite() => Ask(new Rules.Request("favourite"));

    [Group(Main), Button("Previous favourite"), Label("Previous favourite"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(Never), ShowWhen.True)]
    public void PreviousFavourite() => Ask(new Rules.Request("favourite") { Id = "back" });

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction]
    public bool Never => false;

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Main), Label("Jump distance (km)"), Slider, Range(1f, nameof(MaxJumpKm)), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public float JumpKmShown { get => JumpKm; set => JumpKm = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Main), Label("Stays open (s)"), Slider, Range(5f, nameof(MaxOpenSeconds)), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public float OpenSecondsShown { get => OpenSeconds; set => OpenSeconds = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Main), Label("Wormhole size (x ship)"), Slider, Range(nameof(MinWormholeScale), nameof(MaxWormholeScale)), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public float WormholeScaleShown { get => WormholeScale; set => WormholeScale = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Main), Label("Close after one ship"), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public bool CloseBehindShown { get => CloseBehind; set => CloseBehind = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Main), Label("Lights flicker"), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.False)]
    public bool LightFlickerShown { get => LightFlicker; set => LightFlicker = value; }

    /// <summary>
    /// Asks the server for something about this drive. In a player's game it is sent, and the server knows who asked; a hotbar runs on the
    /// server's own copy of the panel, which acts at once (WormholeDriveDetailModelServer), and there nobody knows who pressed.
    /// </summary>
    internal virtual void Ask(Rules.Request request) => Network.ServerLine.Ask(this, request);

    // Where the gate stands, against the drive. All at 0: ahead of the station, where there is room.
    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Size (m)"), Slider, Range(10f, nameof(MaxGateMetres)), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public float GateMetresShown { get => GateMetres; set => GateMetres = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Right / left (m)"), Slider, Range(-100f, 100f), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public float GateRightShown { get => GateRight; set => GateRight = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Up / down (m)"), Slider, Range(-100f, 100f), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public float GateUpShown { get => GateUp; set => GateUp = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Ahead / behind (m)"), Slider, Range(-100f, 100f), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public float GateAheadShown { get => GateAhead; set => GateAhead = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Turned (degrees)"), Slider, Range(-180f, 180f), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public float GateTurnShown { get => GateTurn; set => GateTurn = value; }

    [Group(Gate), Button("Show where it opens"), Label("Show the gate's place"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public void ShowGate() => ShowPresses++;

    // Who can find the gate, and what its station knows: drawn as the box above is.
    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Gate), Label("Known Signatures"), ShowForceWritableInInspectorWhen(nameof(IsStation), ShowWhen.True)]
    public string GateSignatures { get => "Can't be shown in this version of the game"; set { } }

    [NoSerialize, NoReplicate, NoCopyPaste, Group(Cool), Label("Cool with"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: false),
     ShowForceWritableInInspectorWhen(nameof(PicksCoolant), ShowWhen.True)]
    public ObservableCollection<PanelChoice> CoolantList => _coolantList ??= PanelChoice.Mirror(CoolantChoices);
    private ObservableCollection<PanelChoice>? _coolantList;

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(CoolantList))]
    public PanelChoice? CoolantPicked { get => PanelChoice.Named(CoolantList, Coolant); set { if (value != null) Coolant = value.Name; } }

    [NoSerialize, NoReplicate, NoCopyPaste, Group(Cool), Label("Backup coolant"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: false),
     ShowForceWritableInInspectorWhen(nameof(PicksCoolant), ShowWhen.True)]
    public ObservableCollection<PanelChoice> BackupList => _backupList ??= PanelChoice.Mirror(BackupChoices);
    private ObservableCollection<PanelChoice>? _backupList;

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(BackupList))]
    public PanelChoice? BackupPicked { get => PanelChoice.Named(BackupList, BackupCoolant); set { if (value != null) BackupCoolant = value.Name; } }

    // On: a station with no coolant left shuts its gate down in time. Off: its core goes critical, as a ship's does.
    [NoSerialize, NoReplicate, NoCopyPaste, NoToolbarAction, Group(Cool), Label("Failsafe shutdown"), ShowForceWritableInInspectorWhen(nameof(HasFailsafe), ShowWhen.True)]
    public bool FailsafeShown { get => Failsafe; set => Failsafe = value; }

    [NoSerialize, NoReplicate, NoCopyPaste, ForceShowInInspector, Group(Warn), Label("Overheat sound"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: false)]
    public ObservableCollection<PanelChoice> AlarmList => _alarmList ??= PanelChoice.Mirror(AlarmChoices);
    private ObservableCollection<PanelChoice>? _alarmList;

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(AlarmList))]
    public PanelChoice? AlarmPicked { get => PanelChoice.Named(AlarmList, Alarm); set { if (value != null) Alarm = value.Name; } }

    [Group(Warn), Button("Play it"), Label("Try the alarm"), ActionIcon("ActionIconButton")]
    public void TryAlarm() => AlarmPresses++;

    // How this player sees the tunnel: their own effects.json (Game/Client/VisualChoices.cs), on their PC only, never sent anywhere.
    // (The style and its detail are only there to pick once there is more than one style: Rules.TunnelRoute.CitizenReleased.)
    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction]
    public bool PicksStyle => Rules.TunnelRoute.CitizenReleased;

    [NoSerialize, NoReplicate, NoCopyPaste, Group(Visuals), Label("Tunnel style"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: false),
     ShowForceWritableInInspectorWhen(nameof(PicksStyle), ShowWhen.True)]
    public ObservableCollection<PanelChoice> StyleList { get; } = [new(Client.VisualChoices.AsServerShown), new(Rules.TunnelRoute.Classic), new(Rules.TunnelRoute.Citizen)];

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(StyleList))]
    public PanelChoice? StylePicked { get => PanelChoice.Named(StyleList, Client.VisualChoices.Style); set { if (value != null) { Client.VisualChoices.Style = value.Name; WebShownChanged(); } } }

    [NoSerialize, NoReplicate, NoCopyPaste, Group(Visuals), Label("Citizen tunnel detail"), CollectionConfig("", CollectionDisplayMode.NameOnly, CollectionAccessOptions.None, CollectionLayoutMode.Dropdown, enableEmptyItem: false),
     ShowForceWritableInInspectorWhen(nameof(PicksStyle), ShowWhen.True)]
    public ObservableCollection<PanelChoice> DetailList { get; } = [new(Rules.TunnelDetail.Auto), new(Rules.TunnelDetail.High), new(Rules.TunnelDetail.Low)];

    [NoSerialize, NoReplicate, NoCopyPaste, HideInInspector, NoToolbarAction, SelectedItemOf(nameof(DetailList))]
    public PanelChoice? DetailPicked { get => PanelChoice.Named(DetailList, Client.VisualChoices.Detail); set { if (value != null) Client.VisualChoices.Detail = value.Name; } }

    [NoSerialize, NoReplicate, NoCopyPaste, ForceShowInInspector, NoToolbarAction, Group(Visuals), Label("Web set by server")]
    public bool WebFromServerShown { get => Client.VisualChoices.FromServer; set { Client.VisualChoices.FromServer = value; WebShownChanged(); } }

    [NoSerialize, NoReplicate, NoCopyPaste, ForceShowInInspector, NoToolbarAction, Group(Visuals), Label("Tunnel web")]
    public bool WebOnShown { get => Client.VisualChoices.WebOn; set { Client.VisualChoices.WebOn = value; WebShownChanged(); } }

    [NoSerialize, NoReplicate, NoCopyPaste, ForceShowInInspector, NoToolbarAction, Group(Visuals), Label("Tunnel web density"), Slider, Range(0f, 5f)]
    public float WebDensityShown { get => Client.VisualChoices.Density; set { Client.VisualChoices.Density = value; WebShownChanged(); } }

    /// <summary>Each of the three changes what the others show.</summary>
    private void WebShownChanged()
    {
        InvokePropertyChanged(nameof(StylePicked));
        InvokePropertyChanged(nameof(WebFromServerShown));
        InvokePropertyChanged(nameof(WebOnShown));
        InvokePropertyChanged(nameof(WebDensityShown));
    }

    [Group(Test), Button("Charge now"), Label("Charge now (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void ChargeNow() => ChargePresses++;

    [Group(Test), Button("Escort ships"), Label("Escort ships (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void CallEscorts() => EscortPresses++;

    [Group(Test), Button("Block my way"), Label("Block my way (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void BlockTheWay() => BlockPresses++;

    [Group(Test), Button("Heat the core"), Label("Heat the core (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void HeatUp() => HeatPresses++;

    [Group(Test), Button("Put in ice"), Label("Add ice (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void StockIce() => IcePresses++;

    [Group(Test), Button("Fill the tanks"), Label("Fill hydrogen (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void StockHydrogen() => HydrogenPresses++;

    [Group(Test), Button("Empty them"), Label("Empty coolants (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void Drain() => DrainPresses++;

    [Group(Test), Button("Show my list"), Label("Show my list (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void ShowMyList() => Ask(new Rules.Request("showlist"));

    [Group(Test), Button("Clear my list"), Label("Clear my list (debug)"), ActionIcon("ActionIconButton"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True)]
    public void ClearMyList() => Ask(new Rules.Request("clearlist"));

    /// <summary>What is shown of a setting changes with it.</summary>
    protected override void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string propertyName = null!)
    {
        InvokePropertyChanged(propertyName);
        if (ShownAs(propertyName) is { } shown)
            InvokePropertyChanged(shown);
    }

    private static string? ShownAs(string setting) => setting switch
    {
        nameof(Status) => nameof(StatusNow),
        nameof(Destination) => nameof(LinkPicked),
        nameof(JumpKm) => nameof(JumpKmShown),
        nameof(OpenSeconds) => nameof(OpenSecondsShown),
        nameof(WormholeScale) => nameof(WormholeScaleShown),
        nameof(CloseBehind) => nameof(CloseBehindShown),
        nameof(LightFlicker) => nameof(LightFlickerShown),
        nameof(GateMetres) => nameof(GateMetresShown),
        nameof(GateRight) => nameof(GateRightShown),
        nameof(GateUp) => nameof(GateUpShown),
        nameof(GateAhead) => nameof(GateAheadShown),
        nameof(GateTurn) => nameof(GateTurnShown),
        nameof(Coolant) => nameof(CoolantPicked),
        nameof(BackupCoolant) => nameof(BackupPicked),
        nameof(Failsafe) => nameof(FailsafeShown),
        nameof(Alarm) => nameof(AlarmPicked),
        _ => null,
    };

    // ---- What the server and the players' games exchange ----
    // (Add to the end only. The sliders and switches also go on cockpit hotbars by these names.)
    [Notify, InheritAllToProperty, HideInInspector]
    private string _status = "";

    // The details beside the panel (Game/Client/DriveStatusView.cs): what it needs and what there is, each with how it stands (Rules/Need.cs).
    [Notify, InheritAllToProperty, HideInInspector]
    private string _detailTitle = "";
    [Notify, InheritAllToProperty, HideInInspector]
    private string _detail1 = "";
    [Notify, InheritAllToProperty, HideInInspector]
    private int _level1;
    [Notify, InheritAllToProperty, HideInInspector]
    private string _detail2 = "";
    [Notify, InheritAllToProperty, HideInInspector]
    private int _level2;
    [Notify, InheritAllToProperty, HideInInspector]
    private string _detail3 = "";
    [Notify, InheritAllToProperty, HideInInspector]
    private int _level3;
    [Notify, InheritAllToProperty, HideInInspector]
    private string _detail4 = "";
    [Notify, InheritAllToProperty, HideInInspector]
    private int _level4;

    [Notify, InheritAllToProperty, HideInInspector]
    private bool _isStation;

    [Notify, InheritAllToProperty, HideInInspector]
    private float _maxJumpKm = 2000f;

    [Notify, InheritAllToProperty, HideInInspector]
    private float _maxGateMetres = 200f;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Jump distance (km)"), Slider, Range(1f, nameof(MaxJumpKm))]
    private float _jumpKm = 500f;

    [Notify, InheritAllToProperty, HideInInspector]
    private float _maxOpenSeconds = 120f;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Stays open (s)"), Slider, Range(5f, nameof(MaxOpenSeconds))]
    private float _openSeconds = 20f;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Close behind the first ship")]
    private bool _closeBehind;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Lights flicker as it tears open")]
    private bool _lightFlicker = true;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Gate size (m)"), Slider, Range(10f, nameof(MaxGateMetres))]
    private float _gateMetres = 25f;

    // Where the gate stands, against the drive. All at 0: ahead of the station, where there is room.
    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Gate: right / left (m)"), Slider, Range(-100f, 100f)]
    private float _gateRight;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Gate: up / down (m)"), Slider, Range(-100f, 100f)]
    private float _gateUp;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Gate: ahead / behind (m)"), Slider, Range(-100f, 100f)]
    private float _gateAhead;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Gate: turned (degrees)"), Slider, Range(-180f, 180f)]
    private float _gateTurn;

    [HideInInspector]
    public ObservableCollection<string> Destinations { get; } = [];

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private string? _destination;

    /// <summary>Whether the drive's own choice of coolant counts: the server allows either, and this drive needs cooling at all.</summary>
    [Notify, InheritAllToProperty, HideInInspector]
    private bool _picksCoolant;

    [HideInInspector]
    public ObservableCollection<string> CoolantChoices { get; } = [];

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private string? _coolant;

    [HideInInspector]
    public ObservableCollection<string> BackupChoices { get; } = [];

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private string? _backupCoolant;

    [HideInInspector]
    public ObservableCollection<string> AlarmChoices { get; } = [];

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private string? _alarm;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Critical core explodes"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _criticalExplodes;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Generators need cooling"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _cooling;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Station cooling"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _stationCooling;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Ring sets off blasts"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _ringBlast;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Closing ring cuts ships"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _ringCuts;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Warheads collapse"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _warheadsCollapse;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction] // (not used any more; it keeps its place in the list)
    private bool _passThroughBystanders;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Waits for ships"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _waitsForShips;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Dark passage"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _darkPassage;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("One generator per ship"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _oneDrivePerShip;

    [Notify, SyncFromClients, InheritAllToProperty, Group(Test), Label("Quick trips"), ShowInInspectorWhen(nameof(DebugOn), ShowWhen.True), NoToolbarAction]
    private bool _quickTrips;

    [Notify, InheritAllToProperty, HideInInspector]
    private bool _canOpen;

    [Notify, InheritAllToProperty, HideInInspector]
    private bool _canClose;

    // (Presses are counters the server takes for orders: pasted with the settings they would open a wormhole on the other drive.)
    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _openPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _closePresses;

    [Notify, InheritAllToProperty, HideInInspector]
    private bool _debugOn;

    [Notify, InheritAllToProperty, HideInInspector]
    private bool _canOpenBackwards;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _chargePresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _escortPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _blockPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _backwardsPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _showPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _heatPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _icePresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _hydrogenPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _drainPresses;

    [Notify, SyncFromClients, NoCopyPaste, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private int _alarmPresses;

    [Notify, InheritAllToProperty, HideInInspector]
    private float _minWormholeScale = 2.5f;

    [Notify, InheritAllToProperty, HideInInspector]
    private float _maxWormholeScale = 5f;

    // How many times as wide as the ship.
    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, Label("Wormhole size (x ship)"), Slider, Range(nameof(MinWormholeScale), nameof(MaxWormholeScale))]
    private float _wormholeScale = 2.5f;

    /// <summary>Whether there is a failsafe to switch: it is a station's, needs cooling, and the server allows one.</summary>
    [Notify, InheritAllToProperty, HideInInspector]
    private bool _hasFailsafe;

    [Notify, SyncFromClients, InheritAllToProperty, HideInInspector, NoToolbarAction]
    private bool _failsafe = true;
}
