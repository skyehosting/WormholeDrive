using System.Text.Json;
using System.Text.Json.Serialization;

namespace WormholeDrive.Rules;

/// <summary>
/// Every rule a server can change (config.json). The game that runs the world reads it; players who join follow what the
/// server decides, and their own file only counts in their own worlds.
/// </summary>
public sealed record WormholeConfig
{
    private const int Newest = 28;   // 11: TunnelFlight, 12: Benchmark, 13: exit speeds, DarkSteering, 14: the new balance, open time, ExitOpensLate, 15: what gates are let off, StationCooling on in new files, 16: comments, 17: values already in a file are never changed, 18: RingBlast and PassThroughBystanders explained anew, 19: DarkDamageLeast and DarkDamageMost, ShipsSway, 20: SwitchedOffCools, TunnelShutdown, 21: flying to places, 22: signatures, 23: sharing, 24: ShutdownExitSeconds, 25: PerformanceDrive, IndustrialDrive. 26: each drive its own rules (MovedSettings), TravelTime, 27: MaxMouthScale, MaxWormholeMetres, 28: StationMaxKm may be 0, for no limit
    /// <summary>Which version wrote the file: from it an update knows that settings may be missing. It adds those, and changes none that are there.</summary>
    public int FileVersion { get; init; } = Newest;
    /// <summary>Whether what each setting does is written into the file, above it (<see cref="SettingNotes"/>).</summary>
    public bool Comments { get; init; } = true;
    /// <summary>For testing: every drive's panel shows buttons and switches that charge, heat, cool, call test ships and change these rules. Anyone who can use a drive can use them.</summary>
    public bool Debug { get; init; }
    /// <summary>Once a minute, says in the log how long the mod's own work takes the server each tick.</summary>
    public bool Benchmark { get; init; }
    /// <summary>Look on GitHub every twelve hours for a newer release, and say so in the server's console and log.</summary>
    public bool CheckForUpdates { get; init; } = true;

    // Travel
    public double ShipMinKm { get; init; } = 10;
    /// <summary>0: gates between players' stations reach as far as anybody builds them.</summary>
    public double StationMaxKm { get; init; }
    /// <summary>How far apart two linked stations may be.</summary>
    [JsonIgnore]
    public double GateReachKm => StationMaxKm > 0 ? StationMaxKm : double.PositiveInfinity;
    /// <summary>How far a station drive notices openings.</summary>
    [JsonIgnore]
    public double GateHearsKm => StationMaxKm > 0 ? StationMaxKm : 4000;
    /// <summary>Every trip takes this many times as long as its drive would have it: a whole server's travel, quicker or slower with one number.</summary>
    public double TravelTime { get; init; } = 1;
    /// <summary>For testing: trips take a quarter of their time, and <see cref="TravelTime"/> stays what it is.</summary>
    public bool QuickTrips { get; init; }
    /// <summary>How long the way between two stations takes for every 1,000 km, before <see cref="TravelTime"/>. (Ships' wormholes: <see cref="DriveRules.SecondsPer1000Km"/>.)</summary>
    public double GateSecondsPer1000Km { get; init; } = 10;
    public double MinTripSeconds { get; init; } = 6;
    /// <summary>Nothing the pilot does in the first moments of a trip takes the ship out of it.</summary>
    public double GraceSeconds { get; init; } = 2;
    /// <summary>The throttle must be let go and then held this long to leave the wormhole early, so nobody does it by accident.</summary>
    public double SteerHoldSeconds { get; init; } = 1.5;
    /// <summary>A ship comes out as fast as it went in, but never slower than this, so it clears the exit.</summary>
    public double MinExitSpeed { get; init; } = 50;
    /// <summary>How fast everything comes out of a ship's wormhole (m/s), however fast it went in. 0: as fast as it went in.</summary>
    public double ShipExitSpeed { get; init; }
    /// <summary>The same for station gates, prebuilt ones too.</summary>
    public double StationExitSpeed { get; init; }
    /// <summary>Once a ship's nose is through, the wormhole draws it in until it goes at least this fast, so none ever stalls in an opening. 0: it doesn't.</summary>
    public double PullSpeed { get; init; } = 50;
    /// <summary>The ship keeps its exit speed this long, its dampeners waiting, so it isn't braked the moment it is out. Steering takes over at once.</summary>
    public double ExitHoldSeconds { get; init; } = 5;

    /// <summary>How fast ships fly on in the tunnel, all alike, so it is a flight and not a standstill (m/s). The trip takes as long whatever it is.</summary>
    public double CruiseSpeed { get; init; } = 100;

    // Mouths
    /// <summary>How long a ship's wormhole stands open unless its pilot sets another time in the drive's panel.</summary>
    public double OpenSeconds { get; init; } = 20;
    /// <summary>The longest a pilot can set. Every second costs power (ShipHold...). 0: nobody can, it is always <see cref="OpenSeconds"/>.</summary>
    public double MaxOpenSeconds { get; init; } = 120;
    /// <summary>The far end of a ship's wormhole opens only when the first ship in the tunnel nears it, in time to stand steady as it comes out. Off: both ends open together.</summary>
    public bool ExitOpensLate { get; init; } = true;
    /// <summary>How long it has to have stood steady by then.</summary>
    public double ExitSpareSeconds { get; init; } = 2;
    /// <summary>How far in front of the ship's nose the wormhole opens.</summary>
    public double MetresAhead { get; init; } = 100;
    /// <summary>A ship's wormhole is this many times as wide as the ship, unless its pilot wants it wider (<see cref="MouthFor"/>).</summary>
    public double MouthScale { get; init; } = 2.5;
    /// <summary>The most a pilot can set. Width costs power and coolant. No more than <see cref="MouthScale"/>: nobody can, it is always that.</summary>
    public double MaxMouthScale { get; init; } = 5;
    public double MinMouthMetres { get; init; } = 20;
    public double MaxMouthMetres { get; init; } = 1000;
    public double CooldownSeconds { get; init; } = 120;
    /// <summary>Extra room kept between a wormhole and the edge of a planet's gravity.</summary>
    public double PlanetMarginKm { get; init; } = 1;
    /// <summary>Lets people without a ship fly through on their jetpack.</summary>
    public bool PeopleAlone { get; init; } = true;

    // Station gates
    public double GateDefaultMetres { get; init; } = 25;
    public double GateMaxMetres { get; init; } = 200;
    /// <summary>The game's own station-to-station fast travel is turned off while this is true.</summary>
    public bool ReplaceFastTravel { get; init; } = true;

    /// <summary>
    /// On: ships fly the tunnel for real, turning and leaning into its bends, going over and under its bridges and wandering a
    /// little in it, seen the same by everyone. Off: they go straight down it and each player's view only turns as if they flew.
    /// </summary>
    public bool TunnelFlight { get; init; } = false;

    /// <summary>
    /// On: a travelling ship really sways and leans as it flies down its lane. Off: it glides straight down it at the lane's steady
    /// speed, which nobody aboard can feel, and each player's game sways and leans the tunnel round it instead, so it looks the same
    /// while whoever walks or flies about aboard is not thrown about. Only while TunnelFlight is off.
    /// </summary>
    public bool ShipsSway { get; init; } = false;

    /// <summary>
    /// The tunnel as one strand of a web (side branches, hard turns, drains in its walls and the runs beside it) in every player's
    /// game, unless a player sets their own in the drive panel's Visuals or in effects.json (WebFromServer false).
    /// </summary>
    public bool TunnelWeb { get; init; } = true;
    /// <summary>How much of that web there is, 0 to 5: how many branches (Classic) or funnels (Citizen). 1 = as made.</summary>
    public double TunnelWebDensity { get; init; } = 1;
    /// <summary>How the tunnel looks in every player's game, unless they choose their own: Classic (the glowing cloud tube) or Citizen (a dark cavern carved with funnels).</summary>
    public string TunnelStyle { get; init; } = "Classic";

    // The dark passage: going into a ship's wormhole from behind
    /// <summary>Off: the back of a wormhole does nothing.</summary>
    public bool DarkPassage { get; init; } = true;
    /// <summary>It lasts this many times as long as the way through the front would.</summary>
    public double DarkTimeFactor { get; init; } = 1;
    /// <summary>It comes out anywhere within this distance of where it went in.</summary>
    public double DarkMaxKm { get; init; } = 10_000;
    /// <summary>Whether a pilot can steer out of it early, as out of any other tunnel: out somewhere near where they had got to. Off: it has to be sat out.</summary>
    public bool DarkSteering { get; init; } = true;
    /// <summary>0 turns its damage off. Any other value: each trip loses a share picked between <see cref="DarkDamageLeast"/> and <see cref="DarkDamageMost"/>.</summary>
    public double DarkDamage { get; init; } = 0.5;
    /// <summary>The least share of a ship a trip through it may cost, 0 to 0.9.</summary>
    public double DarkDamageLeast { get; init; } = 0.1;
    /// <summary>The most share of a ship a trip through it may cost, 0 to 0.9: each trip picks its own between the two.</summary>
    public double DarkDamageMost { get; init; } = 0.6;

    /// <summary>How much of a ship this trip through the dark passage costs: picked at random between the least and the most; 0 when its damage is off.</summary>
    public double DarkShare(Random chance) => DarkDamage <= 0 ? 0 : DarkDamageLeast + (DarkDamageMost - DarkDamageLeast) * chance.NextDouble();

    // What a wormhole does to those who are careless with it
    /// <summary>How big the blast is where the edge of a wormhole touches a ship as it opens or closes, against a small warhead. 0: none.</summary>
    public double RingBlast { get; init; } = 1;
    /// <summary>A wormhole that shuts on a ship half way through cuts it in two. Off: the ship goes in whole.</summary>
    public bool RingCuts { get; init; } = true;
    /// <summary>A wormhole stays open for whoever is already on their way through it.</summary>
    public bool WaitsForShips { get; init; }
    /// <summary>A warhead that goes off in a wormhole collapses it, and an armed one goes off as it is taken in.</summary>
    public bool WarheadsCollapse { get; init; } = true;
    /// <summary>A collapsed wormhole whose generator (the drive, or a station) is intact builds itself again after a short wait, dropping anyone inside at where they had got to.</summary>
    public bool WarheadsRebuild { get; init; } = true;
    /// <summary>How long after a collapse until it builds again.</summary>
    public double RebuildSeconds { get; init; } = 6;
    /// <summary>Not used any more: whoever goes through an opening touches nothing that stands behind it. It stays in the file because an update takes nothing out.</summary>
    public bool PassThroughBystanders { get; init; } = true;

    // Prebuilt station gates: gates between stations, by the game's own fast-travel links
    /// <summary>
    /// Stands wormhole gates between NPC stations that the game's fast travel already links, in every world this game runs. Only stations in
    /// neighbouring sectors are joined. On as it comes. It used to be off: a config.json from then says false, and keeps it.
    /// </summary>
    public bool StationGateNetwork { get; init; } = true;
    /// <summary>How wide those gates are.</summary>
    public double StationGateMetres { get; init; } = 50;
    /// <summary>How far past the station's force field each gate stands.</summary>
    public double StationGateMarginMetres { get; init; } = 30;
    /// <summary>Each prebuilt gate stands this far from the station centre (1 km by default). Set it to 0 to sit just outside the force field instead.</summary>
    public double StationGateFromCentreMetres { get; init; } = 1000;

    // Flying to a place
    /// <summary>Ships can fly to a place picked in the drive's panel, whichever way they point. Off: straight ahead only, as before.</summary>
    public bool JumpToPlaces { get; init; } = true;
    /// <summary>How far from the middle of a station ships come out. More where its safe zone or the ship is too big for that.</summary>
    public double StationArrivalMetres { get; init; } = 1000;
    /// <summary>The furthest from a place that somebody marked that ships come out. Never nearer than half of it.</summary>
    public double SignatureArrivalMetres { get; init; } = 1000;
    /// <summary>Near a station ships are slowed to this once they are clear of their exit, in m/s. 0: they go on as fast as they went in.</summary>
    public double StationArrivalSpeed { get; init; } = 50;

    // The list of places
    /// <summary>How near a ship with a working drive and antenna must come to a station for those aboard to know it from then on. 0: nothing is found.</summary>
    public double DiscoverKm { get; init; } = 10;
    /// <summary>How many places each player can mark. 0: none.</summary>
    public double SetPointsPerPlayer { get; init; } = 20;
    /// <summary>A player's list is dropped after so many days without them. 0: never.</summary>
    public double ForgetPlayersDays { get; init; }

    // Signatures: who notices a wormhole that opens
    /// <summary>Everybody aboard a ship with a working drive and a working antenna notices wormholes that open within that drive's reach. Off: nobody does; whoever flew in a tunnel still knows its two ends.</summary>
    public bool Signatures { get; init; } = true;
    /// <summary>They are shown on the HUD as well. Off: only in the list in the drive's panel.</summary>
    public bool EmitSignal { get; init; } = true;
    /// <summary>How long after the first ship has come out others learn where. 0: at once.</summary>
    public double SignatureExitDelaySeconds { get; init; } = 90;
    /// <summary>Whether a signature says how big the opening was: small, medium or huge.</summary>
    public bool SignatureSize { get; init; } = true;
    /// <summary>How long a signature shows on the HUD.</summary>
    public double SignatureHudSeconds { get; init; } = 120;
    /// <summary>How long it stays in the list.</summary>
    public double SignatureMinutes { get; init; } = 30;

    // From one player to another
    /// <summary>Players can share places and signatures with their faction, and pass a place on to another player.</summary>
    public bool SharePlaces { get; init; } = true;
    /// <summary>Players can pick their own GPS entries as goals. They are only read.</summary>
    public bool OwnGpsAsGoals { get; init; } = true;

    // Who shares a tunnel
    /// <summary>"everyone" who takes the same wormhole, only those of one "faction", or each ship alone ("private"). Anyone can take any wormhole, and all come out at the same exit.</summary>
    public string TunnelSharing { get; init; } = Sharing.Everyone;

    // The ship drives: what sets each apart, in one place. The first small drive goes by the Performance one, the first large by the Military.
    public PerformanceRules PerformanceDrive { get; init; } = new();
    public IndustrialRules IndustrialDrive { get; init; } = new();
    public MilitaryRules MilitaryDrive { get; init; } = new();
    public PrototechPerformanceRules PrototechPerformanceDrive { get; init; } = new();
    public PrototechIndustrialRules PrototechIndustrialDrive { get; init; } = new();
    public PrototechMilitaryRules PrototechMilitaryDrive { get; init; } = new();
    /// <summary>Whether ship drives built on a station can open station gates too. Off: it takes a station drive.</summary>
    public bool ShipDrivesMakeGates { get; init; }

    // Heat: a ship's drive has to be cooled after each wormhole
    /// <summary>What cools it: "either" (each drive's panel says which, and whether it may turn to the other), "hydrogen" only (from the ship's tanks), "ice" only (from the drive's own storage and the containers joined to it), or "off": no heat, only the wait of CooldownSeconds.</summary>
    public string Cooling { get; init; } = "either";
    /// <summary>Whether the station drives players build need cooling too, for as long as their gate stands. Off: they pay in power alone. (The gates a server stands between its own stations have no drive: they never take power or coolant.)</summary>
    public bool StationCooling { get; init; } = true;
    /// <summary>A station gate that runs out of coolant shuts itself down in time, and its core cools off by itself. Off: the core goes critical like a ship's.</summary>
    public bool GateFailsafe { get; init; } = true;
    /// <summary>How much less coolant the gates between players' stations take, in percent: 0 the full amount, 100 none.</summary>
    public double GateCoolantReduction { get; init; }
    /// <summary>Degrees a wormhole adds: to begin with, and for each 1,000 km.</summary>
    public double HeatBase { get; init; } = 150;
    public double HeatPer1000Km { get; init; } = 500;
    /// <summary>Degrees a second that an open wormhole goes on adding, for each MW that holds it (ShipHold..., before its width is counted).</summary>
    public double HoldHeatPerMW { get; init; } = 0.1;
    /// <summary>The same for a station gate (GateHold...), shared by its two drives, where station drives need cooling.</summary>
    public double StationHoldHeatPerMW { get; init; } = 0.005;
    public double CriticalHeat { get; init; } = 2000;
    /// <summary>Degrees the coolant takes away each second from a station drive.</summary>
    public double StationCoolingPerSecond { get; init; } = 10;
    /// <summary>What one degree costs, in litres of hydrogen or in kilograms of ice.</summary>
    public double HydrogenPerDegree { get; init; } = 25;
    public double IcePerDegree { get; init; } = 7;
    /// <summary>How strongly the width of a wormhole counts for the coolant it takes (width / OpenReferenceMetres, to this power). 0: not at all.</summary>
    public double CoolantSizeExponent { get; init; } = 0.5;
    /// <summary>A drive whose ship hasn't the coolant for the jump says so first, and opens only when told to a second time.</summary>
    public bool CoolantWarning { get; init; } = true;
    /// <summary>Uncooled, a core takes at least this long to become critical, and up to twice as long the cooler it was.</summary>
    public double OverloadSeconds { get; init; } = 60;
    /// <summary>A critical core blows up like a large warhead. Off: it only shuts down until it has cooled by itself.</summary>
    public bool CriticalExplodes { get; init; } = true;
    /// <summary>How big that blast is against the game's largest warhead.</summary>
    public double CriticalBlast { get; init; } = 1.5;
    /// <summary>The core of a drive that is switched off, and holds no wormhole open, cools by itself. Off: it needs coolant all the same.</summary>
    public bool SwitchedOffCools { get; init; } = true;
    /// <summary>What shuts a tunnel on everybody inside: "switch" = the drive's own switch and the button, "button" = only the button, "off" = nothing does.</summary>
    public string TunnelShutdown { get; init; } = ShutdownRight.BySwitch;
    /// <summary>How long the openings take to form through which everybody comes out whose tunnel is shut. 0: they are out at once, in a flash.</summary>
    public double ShutdownExitSeconds { get; init; } = 3;
    /// <summary>Only one drive works on a ship, however many are built into it.</summary>
    public bool OneDrivePerShip { get; init; } = true;

    // Power
    /// <summary>Everything a wormhole costs in power, times this: opening and holding, ships' and stations'. 0: it is free.</summary>
    public double PowerFactor { get; init; } = 1;
    /// <summary>What a station drive stores, and how fast it charges. (A ship drive: <see cref="DriveRules"/>.)</summary>
    public double StationCapacitorMWh { get; init; } = 12;
    public double StationChargeMW { get; init; } = 80;
    /// <summary>When the drive's own charge isn't enough, take the rest from the ship's batteries.</summary>
    public bool DrainBatteries { get; init; } = true;
    /// <summary>The ship that comes with "Escort ships (testing)": a workshop number or the name of a blueprint of yours. Empty: a small one you have installed.</summary>
    public string EscortShip { get; init; } = "";
    public double OpenBaseMWh { get; init; } = 0.25;
    public double OpenMWhPer1000Km { get; init; } = 1.25;
    public double OpenDistanceExponent { get; init; } = 1.2;
    /// <summary>The mouth width the prices above are for, and how strongly other widths change them.</summary>
    public double OpenReferenceMetres { get; init; } = 60;
    public double OpenSizeExponent { get; init; } = 0.75;
    /// <summary>What a ship's wormhole draws while it stands open: to begin with, and for each 1,000 km, at OpenReferenceMetres wide.</summary>
    public double ShipHoldBaseMW { get; init; } = 10;
    public double ShipHoldMWPer1000Km { get; init; } = 20;
    public double ShipHoldSizeExponent { get; init; } = 1;
    /// <summary>A station gate's opening against a ship's wormhole as long and as wide.</summary>
    public double GateOpenCostFactor { get; init; } = 3;
    public double GateHoldBaseMW { get; init; } = 12;
    public double GateHoldMWPer1000Km { get; init; } = 18;
    public double GateHoldSizeExponent { get; init; } = 1.5;
    /// <summary>How much less power the gates between players' stations take, to open and to hold, in percent: 0 the full amount, 100 none.</summary>
    public double GatePowerReduction { get; init; }
    /// <summary>A gate nobody is using takes less: GateIdleReduction percent less power (and the heat that comes with it) once nobody has been in it for GateIdleSeconds.</summary>
    public bool GateIdleSaving { get; init; }
    public double GateIdleReduction { get; init; } = 75;
    public double GateIdleSeconds { get; init; } = 30;
    /// <summary>For servers where something pauses stations no player is near (the game itself doesn't): a drive whose station stands still counts as giving its half of the gate's power. Its coolant is used on.</summary>
    public bool KeepPausedGates { get; init; }

    /// <summary>How often, in seconds, a drive whose panel someone has open looks again at what it needs and what there is.</summary>
    public double PanelCheckSeconds { get; init; } = 1;

    // Cost to build
    /// <summary>The parts of each drive, by the names the game shows them with. "Needed" makes it work, "Finishing" completes it.</summary>
    public Recipes Recipes { get; init; } = new();

    private static readonly JsonSerializerOptions Format = new()
    {
        WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // (names of ships and parts as they are written)
    };

    private readonly DriveRules? _drive;

    /// <summary>The drive these rules are for (<see cref="For"/>). The rules of a world as they are read are for none yet: whoever wants to
    /// know about a drive asks for its own first.</summary>
    [JsonIgnore]
    public DriveRules Drive { get => _drive ?? MilitaryDrive; init => _drive = value; }

    /// <summary>A drive at its limit opens its widest wormhole for a ship that would like a wider one, but never one tighter than this many times the ship:
    /// then there is still a quarter of its width free on every side.</summary>
    [JsonIgnore]
    public double TightestScale => Math.Min(1.5, MouthScale);

    /// <summary>The widest ship that goes through a wormhole these rules allow.</summary>
    [JsonIgnore]
    public double WidestShip => MaxMouthMetres / TightestScale;

    /// <summary>Whether a ship that wide goes through a wormhole these rules allow.</summary>
    public bool LetsThrough(double shipMetres) => Math.Max(shipMetres, 2) <= WidestShip;

    /// <summary>How many times as wide as the ship a wormhole gets.</summary>
    /// <param name="wanted">What its pilot has set; 0: nothing.</param>
    public double ScaleFor(double wanted) => wanted > 0 && double.IsFinite(wanted) ? Math.Clamp(wanted, MouthScale, Math.Max(MouthScale, MaxMouthScale)) : MouthScale;

    /// <summary>How wide a wormhole a ship gets, in metres: as wide as its pilot has set it, as far as the drive can. Whether the ship goes through that: <see cref="LetsThrough"/>.</summary>
    /// <param name="wantedScale">As for <see cref="ScaleFor"/>.</param>
    public double MouthFor(double shipMetres, double wantedScale = 0) => Math.Min(MaxMouthMetres, Math.Max(MinMouthMetres, Math.Max(shipMetres, 2) * ScaleFor(wantedScale)));

    /// <summary>The rules as they are for one kind of drive.</summary>
    public WormholeConfig For(DriveSize size) => size switch
    {
        _ when size.IsStation() => this with { Drive = new DriveRules { MaxKm = GateHearsKm, SecondsPer1000Km = GateSecondsPer1000Km, ChargeMW = StationChargeMW, CapacitorMWh = StationCapacitorMWh, CoolingPerSecond = StationCoolingPerSecond } },
        DriveSize.Small or DriveSize.Performance => PerformanceDrive.In(this),
        DriveSize.Industrial => IndustrialDrive.In(this),
        DriveSize.PrototechPerformance => PrototechPerformanceDrive.In(this),
        DriveSize.PrototechIndustrial => PrototechIndustrialDrive.In(this),
        DriveSize.PrototechMilitary => PrototechMilitaryDrive.In(this),
        _ => MilitaryDrive.In(this),
    };

    /// <summary>The shortest time a pilot can set a wormhole to stand open.</summary>
    public const double LeastOpenSeconds = 5;

    /// <summary>How long a ship's wormhole stands open.</summary>
    /// <param name="wanted">What its pilot has set; 0: nothing.</param>
    public double OpenFor(double wanted) => wanted > 0 && double.IsFinite(wanted) && MaxOpenSeconds > 0 ? Math.Clamp(wanted, LeastOpenSeconds, Math.Max(LeastOpenSeconds, MaxOpenSeconds)) : OpenSeconds;

    /// <summary>How long a trip this far takes through a wormhole of the drive these rules are <see cref="For"/>, once its exit is open.</summary>
    public double TripSeconds(double kilometres) => Math.Max(MinTripSeconds, kilometres / 1000 * Drive.SecondsPer1000Km * TravelTime * (QuickTrips ? 0.25 : 1));

    /// <summary>How long the first ship through is in the tunnel: its exit has to open meanwhile, unless both ends open together.</summary>
    public double InsideSeconds(double kilometres) => CueFor(MouthCycle.ShipOpeningSeconds).Inside(TripSeconds(kilometres), ExitOpensLate ? 0 : MouthCycle.ShipOpeningSeconds);

    /// <summary>When an exit has to open that takes this long to form.</summary>
    public ExitCue CueFor(double openingSeconds) => new(openingSeconds, ExitSpareSeconds);

    public bool NeedsCooling(bool station) => Cooling != "off" && (!station || StationCooling);

    /// <summary>How fast something comes out that went in at <paramref name="entered"/> m/s.</summary>
    /// <param name="gate">Out of a station gate.</param>
    public double ExitSpeedFor(double entered, bool gate) =>
        (gate ? StationExitSpeed : ShipExitSpeed) is var set and > 0 ? set : Math.Max(MinExitSpeed, double.IsFinite(entered) ? entered : 0);

    public static WormholeConfig Parse(string json) => Parse(json, out _);
    public static WormholeConfig Parse(string json, out bool updated) => Parse(json, out updated, out _);

    /// <param name="updated">The file is from an older version: it should be written again, with the settings that are new. What is in it stays as it is, also where
    /// the mod's own default has changed since: nobody can tell whether it was left like that on purpose.</param>
    /// <param name="wrong">Settings whose value makes no sense, and what is wrong with them: those are at their defaults, all the others count.</param>
    /// <exception cref="JsonException">It can't be read at all (a comma or a quote is missing): nothing of it counts.</exception>
    public static WormholeConfig Parse(string json, out bool updated, out IReadOnlyList<string> wrong) => AsWritten(json, out updated, out wrong).Sane();

    /// <summary>The JSON format the file is written in (for SettingsText).</summary>
    public static JsonSerializerOptions FileFormat => Format;

    /// <summary>
    /// The rules as the file has them, not yet held in range (<see cref="Sane"/>): what an update writes back, so that no value the
    /// server's admin typed is changed in the file, even one the mod can't use as it is. Its version is the newest, or the file's own
    /// if that is newer still.
    /// </summary>
    public static WormholeConfig AsWritten(string json, out bool updated, out IReadOnlyList<string> wrong)
    {
        string moved = MovedSettings.Carry(json, out string told);
        WormholeConfig read = LenientJson.Read<WormholeConfig>(moved, Format, out wrong);
        using JsonDocument text = JsonDocument.Parse(moved, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        int from = 1;
        if (text.RootElement.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty p in text.RootElement.EnumerateObject())
                if (p.Name.Equals(nameof(FileVersion), StringComparison.OrdinalIgnoreCase) && p.Value.TryGetInt32(out int version))
                    from = version;
        // (Also whenever a setting is missing: a version that added one and forgot to say so still has it written in.)
        updated = text.RootElement.ValueKind == JsonValueKind.Object && (from < Newest || told.Length > 0 || NewSettings.MissingFrom(moved, SettingNotes.Config));
        // (A world whose gates stand already isn't made to cool them from one day to the next: that is for its admin to switch on.)
        if (updated && from < 15 && !text.RootElement.EnumerateObject().Any(p => p.Name.Equals(nameof(StationCooling), StringComparison.OrdinalIgnoreCase)) && text.RootElement.EnumerateObject().Any(p => p.Name.Equals(nameof(FileVersion), StringComparison.OrdinalIgnoreCase)))
            read = read with { StationCooling = false };
        // Until 0.8.20 DarkDamage was how much of a ship the dark passage costs. A server that set its own keeps it, as both ends of
        // the range that took its place; one left at the old 0.5 gets the new range.
        if (updated && from < 19 && text.RootElement.ValueKind == JsonValueKind.Object && !Has(text.RootElement, nameof(DarkDamageLeast)) && !Has(text.RootElement, nameof(DarkDamageMost))
            && Has(text.RootElement, nameof(DarkDamage)) && read.DarkDamage > 0 && Math.Abs(read.DarkDamage - 0.5) > 1e-9)
            read = read with { DarkDamageLeast = read.DarkDamage, DarkDamageMost = read.DarkDamage };
        return read with { FileVersion = Math.Max(from, Newest) };
    }

    private static bool Has(JsonElement file, string name) => file.EnumerateObject().Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private const string Intro = """
        WormholeDrive: the rules of this world.
        On a server only the server's file counts. It is read again within 5 seconds of saving, no restart needed.
        A value that makes no sense is ignored, and the server console says which one.
        Everything is explained at
        """;

    public string ToJson() => Comments ? CommentedJson.Write(this, SettingNotes.Config, $"{Intro} {SettingNotes.Wiki}", Format) : JsonSerializer.Serialize(this, Format);

    /// <summary>Holds every number inside what the mod can work with, so a typing mistake can't break a world.</summary>
    public WormholeConfig Sane()
    {
        var d = new WormholeConfig();
        double gateMax = In(GateMaxMetres, 10, 1000, d.GateMaxMetres);
        double mouthMin = In(MinMouthMetres, 5, 1000, d.MinMouthMetres);
        return this with
        {
            ShipMinKm = In(ShipMinKm, 1, 100_000, d.ShipMinKm),
            StationMaxKm = StationMaxKm > 0 ? In(StationMaxKm, 0.1, 10_000_000, d.StationMaxKm) : d.StationMaxKm,
            TravelTime = In(TravelTime, 0.01, 1000, d.TravelTime),
            GateSecondsPer1000Km = In(GateSecondsPer1000Km, 0.1, 3600, d.GateSecondsPer1000Km),
            MinTripSeconds = In(MinTripSeconds, 1, 60, d.MinTripSeconds),
            GraceSeconds = In(GraceSeconds, 0, 60, d.GraceSeconds),
            SteerHoldSeconds = In(SteerHoldSeconds, 0, 10, d.SteerHoldSeconds),
            FileVersion = Newest,
            EscortShip = EscortShip ?? "",
            TunnelSharing = Sharing.Known(TunnelSharing),
            Cooling = Cooling?.Trim().ToLowerInvariant() is "hydrogen" or "ice" or "off" ? Cooling.Trim().ToLowerInvariant() : "either",
            Recipes = (Recipes ?? new Recipes()).Sane(),
            RingBlast = In(RingBlast, 0, 3, d.RingBlast),
            TunnelWebDensity = In(TunnelWebDensity, 0, 5, d.TunnelWebDensity),
            TunnelStyle = TunnelRoute.Style(TunnelStyle),
            TunnelShutdown = ShutdownRight.Setting(TunnelShutdown),
            ShutdownExitSeconds = ShutdownExitSeconds <= 0 ? 0 : In(ShutdownExitSeconds, 1, 10, d.ShutdownExitSeconds),
            RebuildSeconds = In(RebuildSeconds, 0, 120, d.RebuildSeconds),
            StationGateMetres = In(StationGateMetres, 5, 1000, d.StationGateMetres),
            StationGateMarginMetres = In(StationGateMarginMetres, 0, 5000, d.StationGateMarginMetres),
            StationGateFromCentreMetres = In(StationGateFromCentreMetres, 0, 100_000, d.StationGateFromCentreMetres),
            StationArrivalMetres = In(StationArrivalMetres, 300, 5000, d.StationArrivalMetres),
            SignatureArrivalMetres = In(SignatureArrivalMetres, 300, 5000, d.SignatureArrivalMetres),
            StationArrivalSpeed = StationArrivalSpeed <= 0 ? 0 : In(StationArrivalSpeed, 10, 500, d.StationArrivalSpeed),
            DiscoverKm = In(DiscoverKm, 0, 100, d.DiscoverKm),
            SetPointsPerPlayer = In(SetPointsPerPlayer, 0, 100, d.SetPointsPerPlayer),
            ForgetPlayersDays = In(ForgetPlayersDays, 0, 3650, d.ForgetPlayersDays),
            SignatureExitDelaySeconds = In(SignatureExitDelaySeconds, 0, 600, d.SignatureExitDelaySeconds),
            SignatureHudSeconds = In(SignatureHudSeconds, 10, 3600, d.SignatureHudSeconds),
            SignatureMinutes = In(SignatureMinutes, 1, 1440, d.SignatureMinutes),
            HeatBase = In(HeatBase, 0, 1e6, d.HeatBase),
            HeatPer1000Km = In(HeatPer1000Km, 0, 1e6, d.HeatPer1000Km),
            HoldHeatPerMW = In(HoldHeatPerMW, 0, 1000, d.HoldHeatPerMW),
            GateCoolantReduction = In(GateCoolantReduction, 0, 100, d.GateCoolantReduction),
            GatePowerReduction = In(GatePowerReduction, 0, 100, d.GatePowerReduction),
            GateIdleReduction = In(GateIdleReduction, 0, 100, d.GateIdleReduction),
            GateIdleSeconds = In(GateIdleSeconds, 0, 86_400, d.GateIdleSeconds),
            PanelCheckSeconds = In(PanelCheckSeconds, 0.5, 60, d.PanelCheckSeconds),
            StationHoldHeatPerMW = In(StationHoldHeatPerMW, 0, 1000, d.StationHoldHeatPerMW),
            CriticalHeat = In(CriticalHeat, 1, 1e7, d.CriticalHeat),
            StationCoolingPerSecond = In(StationCoolingPerSecond, 0.01, 1e5, d.StationCoolingPerSecond),
            HydrogenPerDegree = In(HydrogenPerDegree, 0, 1e6, d.HydrogenPerDegree),
            IcePerDegree = In(IcePerDegree, 0, 1e6, d.IcePerDegree),
            PerformanceDrive = PerformanceDrive.Sane(d.PerformanceDrive),
            IndustrialDrive = IndustrialDrive.Sane(d.IndustrialDrive),
            MilitaryDrive = MilitaryDrive.Sane(d.MilitaryDrive),
            PrototechPerformanceDrive = PrototechPerformanceDrive.Sane(d.PrototechPerformanceDrive),
            PrototechIndustrialDrive = PrototechIndustrialDrive.Sane(d.PrototechIndustrialDrive),
            PrototechMilitaryDrive = PrototechMilitaryDrive.Sane(d.PrototechMilitaryDrive),
            CriticalBlast = In(CriticalBlast, 0.1, 5, d.CriticalBlast),
            OverloadSeconds = In(OverloadSeconds, 5, 3600, d.OverloadSeconds),
            MinExitSpeed = In(MinExitSpeed, 0, 300, d.MinExitSpeed),
            ShipExitSpeed = In(ShipExitSpeed, 0, 300, d.ShipExitSpeed),
            StationExitSpeed = In(StationExitSpeed, 0, 300, d.StationExitSpeed),
            CruiseSpeed = In(CruiseSpeed, 0, 110, d.CruiseSpeed),
            PullSpeed = In(PullSpeed, 0, 300, d.PullSpeed),
            ExitHoldSeconds = In(ExitHoldSeconds, 0, 30, d.ExitHoldSeconds),
            OpenSeconds = In(OpenSeconds, 3, 600, d.OpenSeconds),
            MaxOpenSeconds = In(MaxOpenSeconds, 0, 600, d.MaxOpenSeconds),
            ExitSpareSeconds = In(ExitSpareSeconds, 0, 60, d.ExitSpareSeconds),
            CoolantSizeExponent = In(CoolantSizeExponent, 0, 3, d.CoolantSizeExponent),
            PowerFactor = In(PowerFactor, 0, 100, d.PowerFactor),
            StationCapacitorMWh = In(StationCapacitorMWh, 0, 10_000, d.StationCapacitorMWh),
            StationChargeMW = In(StationChargeMW, 0.1, 10_000, d.StationChargeMW),
            ShipHoldBaseMW = In(ShipHoldBaseMW, 0, 10_000, d.ShipHoldBaseMW),
            ShipHoldMWPer1000Km = In(ShipHoldMWPer1000Km, 0, 10_000, d.ShipHoldMWPer1000Km),
            ShipHoldSizeExponent = In(ShipHoldSizeExponent, 0, 5, d.ShipHoldSizeExponent),
            MetresAhead = In(MetresAhead, 20, 5000, d.MetresAhead),
            MouthScale = In(MouthScale, 1.1, 10, d.MouthScale),
            MaxMouthScale = In(MaxMouthScale, 1, 10, d.MaxMouthScale),
            MinMouthMetres = mouthMin,
            MaxMouthMetres = Math.Max(mouthMin, In(MaxMouthMetres, 5, 5000, d.MaxMouthMetres)),
            CooldownSeconds = In(CooldownSeconds, 0, 86_400, d.CooldownSeconds),
            PlanetMarginKm = In(PlanetMarginKm, 0, 1000, d.PlanetMarginKm),
            GateMaxMetres = gateMax,
            GateDefaultMetres = Math.Min(gateMax, In(GateDefaultMetres, 10, 1000, d.GateDefaultMetres)),
            DarkTimeFactor = In(DarkTimeFactor, 1, 20, d.DarkTimeFactor),
            DarkMaxKm = In(DarkMaxKm, 100, 100_000, d.DarkMaxKm),
            DarkDamage = In(DarkDamage, 0, 0.9, d.DarkDamage),
            DarkDamageLeast = Math.Min(In(DarkDamageLeast, 0, 0.9, d.DarkDamageLeast), In(DarkDamageMost, 0, 0.9, d.DarkDamageMost)),
            DarkDamageMost = Math.Max(In(DarkDamageLeast, 0, 0.9, d.DarkDamageLeast), In(DarkDamageMost, 0, 0.9, d.DarkDamageMost)),
            OpenBaseMWh = In(OpenBaseMWh, 0, 10_000, d.OpenBaseMWh),
            OpenMWhPer1000Km = In(OpenMWhPer1000Km, 0, 10_000, d.OpenMWhPer1000Km),
            OpenDistanceExponent = In(OpenDistanceExponent, 0.1, 5, d.OpenDistanceExponent),
            OpenReferenceMetres = In(OpenReferenceMetres, 1, 5000, d.OpenReferenceMetres),
            OpenSizeExponent = In(OpenSizeExponent, 0, 3, d.OpenSizeExponent),
            GateOpenCostFactor = In(GateOpenCostFactor, 0, 100, d.GateOpenCostFactor),
            GateHoldBaseMW = In(GateHoldBaseMW, 0, 10_000, d.GateHoldBaseMW),
            GateHoldMWPer1000Km = In(GateHoldMWPer1000Km, 0, 10_000, d.GateHoldMWPer1000Km),
            GateHoldSizeExponent = In(GateHoldSizeExponent, 0, 5, d.GateHoldSizeExponent),
        };
    }

    private static double In(double value, double low, double high, double otherwise) =>
        double.IsFinite(value) ? Math.Clamp(value, low, high) : otherwise;
}
