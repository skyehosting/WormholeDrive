using System.ComponentModel;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.DCS.Annotations;
using ITimer = Keen.VRage.Core.Game.GameSystems.GameTimes.ITimer;
using Keen.VRage.Core.Game.Components;

namespace WormholeDrive.Game.Drive;

/// <summary>The server's half of the panel: copies the drive's state in twice a second and takes the player's choices to it.</summary>
[BlockDetailProvider]
public partial class WormholeDriveDetailModelServer : WormholeDriveDetailModel, IDisposable
{
    // The game fills only [Component] and [Definition] fields of a panel before its constructor runs; services come from
    // the drive's session, as the game's own panels get them.
    [Component]
    private WormholeDriveComponent _drive = null!;

    private readonly IDisposable? _refresh;
    private int _openSeen, _closeSeen, _chargeSeen, _escortSeen, _blockSeen, _showSeen, _backwardsSeen, _heatSeen, _iceSeen, _hydrogenSeen, _drainSeen, _alarmSeen;
    private DateTime _switchedAt;
    private bool _copying;
    private const string NoBackup = "No backup";
    private const string AutoDetect = "Auto-detect";

    public WormholeDriveDetailModelServer()
    {
        _copying = true;
        JumpKm = _drive.JumpKm;
        GateMetres = _drive.GateMetres;
        CloseBehind = _drive.CloseBehind;
        LightFlicker = _drive.LightFlicker;
        foreach (Rules.AlarmSound one in Rules.AlarmSounds.All)
            AlarmChoices.Add(one.Name);
        Alarm = _drive.Alarm;
        Destination = Picked();
        CoolantChoices.Add(AutoDetect);
        foreach (Rules.CoolantKind kind in Enum.GetValues<Rules.CoolantKind>())
            CoolantChoices.Add(Rules.CoolantPlan.Name(kind));
        (GateRight, GateUp, GateAhead, GateTurn) = (_drive.GatePlace.Right, _drive.GatePlace.Up, _drive.GatePlace.Ahead, _drive.GatePlace.Turn);
        _copying = false;
        Refresh();
        _refresh = _drive.World.Get<ITimer>().StartTimer(TimeSpan.FromSeconds(0.25), Refresh);
        PropertyChanged += OnPropertyChanged;
    }

    public void Dispose()
    {
        _refresh?.Dispose();
        PropertyChanged -= OnPropertyChanged;
    }

    /// <summary>The station picked before, and still what it opens to.</summary>
    private string? Picked() => _drive.Destination is { Length: > 0 } picked ? picked : null;

    /// <summary>The drive this is the panel of.</summary>
    internal WormholeDriveComponent TheDrive() => _drive;

    internal override void Ask(Rules.Request request) => Server.WormholeServer.For(_drive.World)?.Pressed(_drive, request);

    private void Refresh()
    {
        _copying = true;
        try
        {
            _drive.WatchedAt = Environment.TickCount64;
            Server.PanelView view = Server.PanelView.Of(_drive);
            Status = _drive.PowerReading() + "\n" + view.Status;
            DetailTitle = view.NeedsFor;
            (Detail1, Level1) = Line(view, 0);
            (Detail2, Level2) = Line(view, 1);
            (Detail3, Level3) = Line(view, 2);
            (Detail4, Level4) = Line(view, 3);
            IsStation = view.IsStation;
            MaxJumpKm = view.MaxJumpKm;
            MaxGateMetres = view.MaxGateMetres;
            // (Where pilots can't set it, the slider has nowhere to go.)
            MaxOpenSeconds = (float)Math.Max(Rules.WormholeConfig.LeastOpenSeconds + 1, view.Rules.MaxOpenSeconds > 0 ? view.Rules.MaxOpenSeconds : view.Rules.OpenSeconds);
            if (view.Rules.OpenFor(_drive.OpenSeconds) is var open && Math.Abs(OpenSeconds - open) > 0.01) OpenSeconds = (float)open;
            // (The same for how wide: a hundredth over, as a slider needs somewhere to go.)
            MinWormholeScale = (float)view.Rules.MouthScale;
            MaxWormholeScale = (float)Math.Max(view.Rules.MouthScale + 0.01, view.Rules.MaxMouthScale);
            if (view.Rules.ScaleFor(_drive.WormholeScale) is var wide && Math.Abs(WormholeScale - wide) > 0.001) WormholeScale = (float)wide;
            if (CloseBehind != _drive.CloseBehind) CloseBehind = _drive.CloseBehind;
            if (LightFlicker != _drive.LightFlicker) LightFlicker = _drive.LightFlicker;
            CanOpen = view.CanOpen;
            CanClose = view.CanClose;
            DebugOn = view.Rules.Debug;
            if (Alarm != _drive.Alarm) Alarm = _drive.Alarm;
            ShowCoolant(view);
            if (DateTime.UtcNow - _switchedAt > TimeSpan.FromSeconds(2)) // (what was just switched here is on its way to the rules)
                ShowRules(view.Rules);
            CanOpenBackwards = view.CanOpen && !view.IsStation;
            if (JumpKm != _drive.JumpKm) JumpKm = _drive.JumpKm;
            if (GateMetres != _drive.GateMetres) GateMetres = _drive.GateMetres;
            ShowPlace();
            ShowLink(view.Destinations);
        }
        finally
        {
            _copying = false;
        }
    }

    /// <summary>Where the gate stands, also when somebody else has moved it: this panel's next slider would put all of it back otherwise.</summary>
    private void ShowPlace()
    {
        Rules.GatePlace place = _drive.GatePlace;
        if (GateRight != place.Right) GateRight = place.Right;
        if (GateUp != place.Up) GateUp = place.Up;
        if (GateAhead != place.Ahead) GateAhead = place.Ahead;
        if (GateTurn != place.Turn) GateTurn = place.Turn;
    }

    /// <summary>The stations there are, and the one it links to, also when somebody else has picked or cleared it. (Not both at once: a player's game knows its pick by its line.)</summary>
    private void ShowLink(string[] reachable)
    {
        string? picked = Picked();
        if (Destination == picked)
        {
            ShowStations(Rules.StationList.Next(Destinations, picked, reachable));
            return;
        }
        if (picked != null && !Destinations.Contains(picked))
            Destinations.Add(picked);
        Destination = picked;
    }

    /// <summary>Only what differs is touched: a list emptied and filled again loses the player's pick.</summary>
    private void ShowStations(string[] names)
    {
        for (int i = 0; i < names.Length; i++)
            if (i == Destinations.Count)
                Destinations.Add(names[i]);
            else if (Destinations[i] != names[i])
                Destinations[i] = names[i];
        while (Destinations.Count > names.Length)
            Destinations.RemoveAt(Destinations.Count - 1);
    }

    private static (string Text, int Level) Line(Server.PanelView view, int at) => at < view.Needs.Count ? (view.Needs[at].Text, (int)view.Needs[at].Level) : ("", 0);

    private void ShowCoolant(Server.PanelView view)
    {
        PicksCoolant = view.Rules.NeedsCooling(view.IsStation) && Rules.CoolantPlan.Chosen(view.Rules.Cooling);
        string first = _drive.Coolant is { } kind ? Rules.CoolantPlan.Name(kind) : AutoDetect;
        if (Coolant != first) Coolant = first;
        // (The backup is whichever the first one isn't.)
        string other = Rules.CoolantPlan.Name(Rules.CoolantPlan.Other(_drive.Coolant ?? Rules.CoolantKind.Ice));
        if (BackupChoices.Count != 2 || BackupChoices[0] != other)
        {
            BackupChoices.Clear();
            BackupChoices.Add(other);
            BackupChoices.Add(NoBackup);
        }
        string backup = _drive.BackupCoolant ? other : NoBackup;
        if (BackupCoolant != backup) BackupCoolant = backup;
        HasFailsafe = view.IsStation && view.Rules.GateFailsafe && view.Rules.NeedsCooling(station: true);
        if (Failsafe != _drive.Failsafe) Failsafe = _drive.Failsafe;
    }

    private void ShowRules(Rules.WormholeConfig rules)
    {
        CriticalExplodes = Rules.DebugRules.Read(rules, nameof(CriticalExplodes));
        Cooling = Rules.DebugRules.Read(rules, nameof(Cooling));
        StationCooling = Rules.DebugRules.Read(rules, nameof(StationCooling));
        RingBlast = Rules.DebugRules.Read(rules, nameof(RingBlast));
        RingCuts = Rules.DebugRules.Read(rules, nameof(RingCuts));
        WarheadsCollapse = Rules.DebugRules.Read(rules, nameof(WarheadsCollapse));
        PassThroughBystanders = Rules.DebugRules.Read(rules, nameof(PassThroughBystanders));
        WaitsForShips = Rules.DebugRules.Read(rules, nameof(WaitsForShips));
        DarkPassage = Rules.DebugRules.Read(rules, nameof(DarkPassage));
        OneDrivePerShip = Rules.DebugRules.Read(rules, nameof(OneDrivePerShip));
        QuickTrips = Rules.DebugRules.Read(rules, nameof(QuickTrips));
    }

    private void Switch(string rule, bool on)
    {
        _switchedAt = DateTime.UtcNow;
        _drive.Switched.Enqueue((rule, on));
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_copying || Server.PanelRights.Lost(this))
            return;
        _drive.Changed = true;
        switch (e.PropertyName)
        {
            // Players' games send these: held to the slider's range here, so a broken or modified game can't send nonsense.
            case nameof(JumpKm):
                float was = _drive.JumpKm;
                _drive.JumpKm = float.IsFinite(JumpKm) ? Math.Clamp(JumpKm, 1f, MaxJumpKm) : _drive.JumpKm;
                if (_drive.JumpKm != was)
                    Server.WormholeServer.For(_drive.World)?.SliderMoved(_drive);
                break;
            case nameof(OpenSeconds):
                _drive.OpenSeconds = float.IsFinite(OpenSeconds) ? Math.Clamp(OpenSeconds, (float)Rules.WormholeConfig.LeastOpenSeconds, MaxOpenSeconds) : _drive.OpenSeconds;
                break;
            case nameof(WormholeScale):
                _drive.WormholeScale = float.IsFinite(WormholeScale) ? Math.Clamp(WormholeScale, MinWormholeScale, MaxWormholeScale) : _drive.WormholeScale;
                break;
            case nameof(CloseBehind):
                _drive.CloseBehind = CloseBehind;
                break;
            case nameof(LightFlicker):
                _drive.LightFlicker = LightFlicker;
                break;
            case nameof(GateMetres):
                _drive.GateMetres = float.IsFinite(GateMetres) ? Math.Clamp(GateMetres, 10f, MaxGateMetres) : _drive.GateMetres;
                _drive.ShowGate = true;
                break;
            case nameof(GateRight) or nameof(GateUp) or nameof(GateAhead) or nameof(GateTurn):
                _drive.GatePlace = new Rules.GatePlace(GateRight, GateUp, GateAhead, GateTurn).Sane();
                _drive.ShowGate = true;
                break;
            case nameof(ShowPresses) when ShowPresses != _showSeen:
                _showSeen = ShowPresses;
                _drive.ShowGate = true;
                break;
            case nameof(Destination) when !Rules.StationList.Takes(Destination, Destinations):
                _copying = true;
                Destination = Picked();
                _copying = false;
                break;
            case nameof(Destination):
                _drive.Destination = Destination ?? "";
                break;
            case nameof(OpenPresses) when OpenPresses != _openSeen:
                _openSeen = OpenPresses;
                _drive.Order = DriveOrder.Open;
                break;
            case nameof(ClosePresses) when ClosePresses != _closeSeen:
                _closeSeen = ClosePresses;
                _drive.Order = DriveOrder.Close;
                break;
            case nameof(ChargePresses) when ChargePresses != _chargeSeen:
                _chargeSeen = ChargePresses;
                _drive.Order = DriveOrder.ChargeNow;
                break;
            case nameof(EscortPresses) when EscortPresses != _escortSeen:
                _escortSeen = EscortPresses;
                _drive.Order = DriveOrder.Escorts;
                break;
            case nameof(BackwardsPresses) when BackwardsPresses != _backwardsSeen:
                _backwardsSeen = BackwardsPresses;
                _drive.Order = DriveOrder.OpenBackwards;
                break;
            case nameof(HeatPresses) when HeatPresses != _heatSeen:
                _heatSeen = HeatPresses;
                _drive.Order = DriveOrder.Heat;
                break;
            case nameof(IcePresses) when IcePresses != _iceSeen:
                _iceSeen = IcePresses;
                _drive.Order = DriveOrder.Ice;
                break;
            case nameof(HydrogenPresses) when HydrogenPresses != _hydrogenSeen:
                _hydrogenSeen = HydrogenPresses;
                _drive.Order = DriveOrder.Hydrogen;
                break;
            case nameof(DrainPresses) when DrainPresses != _drainSeen:
                _drainSeen = DrainPresses;
                _drive.Order = DriveOrder.Drain;
                break;
            case nameof(AlarmPresses) when AlarmPresses != _alarmSeen:
                _alarmSeen = AlarmPresses;
                _drive.Order = DriveOrder.TryAlarm;
                break;
            case nameof(Coolant) when Coolant == AutoDetect:
                _drive.Coolant = null;
                break;
            case nameof(Coolant) when Rules.CoolantPlan.Named(Coolant) is { } kind:
                _drive.Coolant = kind;
                break;
            case nameof(BackupCoolant) when BackupCoolant != null: // (null: its list is being made anew)
                _drive.BackupCoolant = BackupCoolant != NoBackup;
                break;
            case nameof(Failsafe):
                _drive.Failsafe = Failsafe;
                break;
            case nameof(Alarm):
                _drive.Alarm = Rules.AlarmSounds.Find(Alarm).Name;
                break;
            case nameof(CriticalExplodes):
                Switch(nameof(CriticalExplodes), CriticalExplodes);
                break;
            case nameof(Cooling):
                Switch(nameof(Cooling), Cooling);
                break;
            case nameof(StationCooling):
                Switch(nameof(StationCooling), StationCooling);
                break;
            case nameof(RingBlast):
                Switch(nameof(RingBlast), RingBlast);
                break;
            case nameof(RingCuts):
                Switch(nameof(RingCuts), RingCuts);
                break;
            case nameof(WarheadsCollapse):
                Switch(nameof(WarheadsCollapse), WarheadsCollapse);
                break;
            case nameof(PassThroughBystanders):
                Switch(nameof(PassThroughBystanders), PassThroughBystanders);
                break;
            case nameof(WaitsForShips):
                Switch(nameof(WaitsForShips), WaitsForShips);
                break;
            case nameof(DarkPassage):
                Switch(nameof(DarkPassage), DarkPassage);
                break;
            case nameof(OneDrivePerShip):
                Switch(nameof(OneDrivePerShip), OneDrivePerShip);
                break;
            case nameof(QuickTrips):
                Switch(nameof(QuickTrips), QuickTrips);
                break;
            case nameof(BlockPresses) when BlockPresses != _blockSeen:
                _blockSeen = BlockPresses;
                _drive.Order = DriveOrder.Block;
                break;
        }
    }
}
