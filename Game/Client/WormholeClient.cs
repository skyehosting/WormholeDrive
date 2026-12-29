using System.Runtime.CompilerServices;
using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Cockpit;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.Game2.Client.UI.Shared.SystemNotification;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Game.Network;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Shows wormholes in one player's game: every mouth the server opens, and the ride when the player's own ship goes in.
/// Draws nothing that matters to the simulation, so anything that fails here only costs a look, never the world.
/// </summary>
internal sealed class WormholeClient : IDisposable
{
    private static readonly ConditionalWeakTable<Session, WormholeClient> Running = new();

    private sealed record ShownMouth(MouthView View, MouthCycle Cycle, double OpenedAt, SoundBoard.Voice? Hum, bool Lingering, ArcStorm Storm)
    {
        public bool CloseSounded { get; set; }
        /// <summary>When (in its age) distant thunder next rolls while it holds open.</summary>
        public double NextThunder { get; set; } = double.NaN;
        /// <summary>When (in its age) ships broke its surface, and where (MouthView.Local): the two whose ripples run now (Wake.Of).</summary>
        public List<(double At, double X, double Y)> Touches { get; } = new();
        /// <summary>While the player's own ship goes through it: whether on the other side than most (<see cref="MouthView.Backwards"/>). For the log.</summary>
        public bool? OwnSide { get; set; }
        /// <summary>The lights of ships near it flicker as it tears open (its drive's panel allows it).</summary>
        public bool Flicker { get; init; }
        /// <summary>The stage it was drawn at last frame: the wave it sends out as it collapses goes past the view between the two.</summary>
        public double LastStage { get; set; }
        /// <summary>Whether the player's own ship flew against its axis as it began to go in: from behind. Null while it doesn't.</summary>
        public bool? FliesBack { get; set; }
    }

    private static readonly string[] ThunderSounds = { "thunder1", "thunder2", "thunder3" };

    private static readonly string[] ArcSounds = { "arc1", "arc2", "arc3", "arc4" };
    private readonly Random _random = new();

    private readonly Session _session;
    private readonly EffectsFile _effects = new();
    private float _toldMade = float.NaN;
    private bool? _citizenMade;
    private readonly SoundBoard _sounds = new(PluginPaths.Sounds);
    private readonly ScreenEffects _screen = new();
    private readonly Dictionary<long, ShownMouth> _mouths = new();
    private readonly Dictionary<long, (MouthNews News, double OpenedAt)> _known = new();
    /// <summary>Mouths a ship is passing through, and until when that is believed without hearing it is over.</summary>
    private readonly Dictionary<long, (double Until, bool Dark, bool Out)> _passing = new();
    private readonly List<StrikeNews> _strikes = new();
    private Bolts? _bolts;
    private Streamers? _streamers;
    private readonly Alarms _alarms;
    private readonly DriveLights _driveLights;
    private readonly WayMarks _ways;
    private readonly SignatureMarks _signatures;
    private readonly WhoPasses _who;
    private readonly PassingEffects _passingEffects;
    private readonly PassingGlass _passingGlass = new();
    private readonly PassingHull _passingHull;
    private readonly PassingLights _passingLights;
    private readonly RockProbe _probe;
    private readonly Rocks _rocks;
    private readonly Solids _solids;
    private readonly Unseen _unseen = new();
    private readonly DrawnPlaces _places = new();
    private readonly ShipsFlyOn _fliesOn;
    private readonly FarSide _farSide;
    private readonly Backdrop _backdrop = new();
    /// <summary>The mouth whose tunnel the player's eyes are in this frame, out in the world; null while they aren't.</summary>
    private long? _inside;
    private readonly OwnPassage _ownPassage;
    private readonly LaneSight _laneSight;
    private readonly ShipLights _shipLights;
    private readonly List<(Vector3D Centre, double Radius, double Tear)> _tearing = new();
    private readonly DockWatch _dockWatch = new(); // (pull request 3: whether what was docked still sits where it sat, for the log)
    private readonly BodyWatch _bodyWatch = new(); // (#86: how the player's body is drawn after a trip, for the log)
    private readonly OwnPlace _ownPlace;
    private readonly BackWarning _backWarning;
    private FieldMaterial? _darkMaterial;
    private MouthMaterials? _mouthMaterials;
    private FieldMaterial? _tunnelMaterial;
    private TunnelLight? _tunnelLight;
    private ScreenTone? _tone;
    /// <summary>Never shown: it has the game compile the shader as the world loads.</summary>
    private WarmTunnels? _warm;
    private WarmMouth? _warmMouth;
    private readonly DetailChoice _detail = new();
    /// <summary>Followed all the time, so that it is settled when a ride begins.</summary>
    private readonly PictureClock _picture = new();
    private double _pictureTime = double.NaN;
    /// <summary>The exit's surroundings, loading in this player's game while they are still on the way.</summary>
    private (Landing Place, double Until)? _ahead;
    private RideView? _ride;
    private double _now;
    private bool _greeted, _disposed, _answered, _versionTold, _serverChecked;
    /// <summary>What the player is to read about the server's version, and when.</summary>
    private (Notice Note, double At)? _olderServer;
    private double _soundsAt = double.NaN;
    private int _still;
    private double _askedAt = double.NegativeInfinity;
    private int _asked;

    private WormholeClient(Session session)
    {
        FirstRun.Prepare("WormholeDrive.Rules", "WormholeDrive.Game.Client", "WormholeDrive.Game.Effects");
        _session = session;
        _alarms = new Alarms(session, _sounds);
        _driveLights = new DriveLights(session, _sounds, () => _effects.Current);
        _ways = new WayMarks(session);
        _signatures = new SignatureMarks(session);
        _solids = new Solids(session);
        _fliesOn = new ShipsFlyOn(session, _solids, _places);
        _who = new WhoPasses(session, _solids, _unseen, _places);
        _probe = new RockProbe(session, _solids);
        _rocks = new Rocks(_solids, _unseen);
        _farSide = new FarSide(_solids, _unseen);
        _ownPassage = new OwnPassage(session);
        _laneSight = new LaneSight(session, _unseen, _places);
        _shipLights = new ShipLights(session);
        _passingEffects = new PassingEffects(_places);
        _passingHull = new PassingHull(_places);
        _passingLights = new PassingLights(_shipLights, _places);
        _ownPlace = new OwnPlace(session);
        _backWarning = new BackWarning(session);
    }

    /// <summary>Once a frame, after the camera moved and before the frame is drawn. The session is the camera's own.</summary>
    public static void Frame(CameraComponent camera)
    {
        if (camera.Entity.Scene?.UserObject is not Session session || session.IsUnloading)
            return;
        WormholeClient client = Running.GetValue(session, s => new WormholeClient(s));
        try
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            client.Tick(camera);
            client._ownPart = System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            client._benchmark?.Worked(client._ownPart);
        }
        catch (Exception ex)
        {
            // A failure here only costs a frame of looks; it must never stop the hook, or wormholes would freeze on screen.
            // Nothing it was doing to the rest of the game may be left half done: the lights and the hush go back at once.
            client.LetGo();
            if (client._now - client._failedAt > 60)
            {
                client._failedAt = client._now;
                Log.Write($"Wormhole effects failed this frame: {ex}");
            }
        }
        finally
        {
            client.UnlockView(camera);
        }
    }

    private static readonly ConditionalWeakTable<CameraComponent, StrongBox<Vector3D>> LastSeenAt = new();
    private readonly ViewLock _lock = new();
    private WorldTransform? _gamesOwn;
    private bool _lockTold = true, _lockBroken;
    private Entity? _followed;

    /// <summary>Keeps the view with the ship as the ship is moved through a wormhole. The game's own view is put back after the frame is set up, or its camera would chase ours.</summary>
    private void LockView(CameraComponent camera)
    {
        _gamesOwn = null;
        Entity? ship = _session.Get<ClientPlayersSessionComponent>()?.LocalPlayerController?.CameraSystem?.ObservedEntity?.GetTopLevelParent();
        if (ship == null || ship != _followed)
        {
            // Sat down, got up, or looks at something else: not a jump to put right.
            (_followed, _lockTold) = (ship, true);
            _lock.Forget();
            _shipTurned = null;
        }
        if (ship == null)
            return;
        WorldTransform at = ship.Data.GetWorldTransform(), eye = camera.Entity.Data.GetWorldTransform();
        Quaternion was = _shipTurned ?? at.Orientation;
        _shipTurned = at.Orientation;
        double now = _session.Get<IGameTime>().FrameTime.TotalSeconds, before = _lock.MovedAt;
        Pose own = new(eye.Position, eye.Orientation), shown = _lock.Step(now, new Pose(at.Position, at.Orientation), own, watched: _ride != null);
        bool moved = _lock.MovedAt != before;
        if (moved)
        {
            _bodyWatch.Moved(now);
            (_lockTold, _movedWithShip, _carried, _timing) = (false, true, 0, "");
            Carry(ship, Quaternion.Normalize(at.Orientation * Quaternion.Inverse(was)), at.Orientation);
        }
        else if (!_lockTold && now - _lock.MovedAt > 2)
        {
            _lockTold = true;
            var c = _lock.Caught;
            Log.Write(c.Times + c.FramesApart == 0 ? "View: stayed with the ship as it was moved." + _timing
                : $"View: held with the ship as it was moved; the game had shifted it {c.Metres:0.0} m and {c.Degrees:0}° ({c.Times} times), and {c.FramesApart} frames had view and ship apart." + _timing);
        }
        if (shown == own)
            return;
        // (On the frame of the move ours is left standing: the game's camera goes on from where it was, and would come trailing
        // round from where it looked in the tunnel.)
        _gamesOwn = moved ? null : eye;
        var held = new WorldTransform(shown.At, shown.Turn);
        camera.Entity.Data.SetWorldTransform(in held);
    }

    /// <summary>
    /// The ship came out turned, as its exit faces another way than its entrance did. A pilot who steers by looking has their aim
    /// kept as a direction in the world, not on the ship: left alone it would point back where they came from, the view would
    /// swing round to it and, once the gyros are back, so would the ship. So the aim is turned with the ship, and levelled with it
    /// (<see cref="Flying.Aim"/>). It is this player's to say (the game sends it to the server).
    /// </summary>
    private static void Carry(Entity ship, Quaternion turn, Quaternion now)
    {
        if (!ship.Data.TryGet<TargetControlData>(out TargetControlData aim))
            return;
        Quaternion carried = Quaternion.Normalize(turn * aim.TargetOrientation), level = Flying.Aim(aim.TargetOrientation, turn, now);
        aim.TargetOrientation = level;
        ship.Data.Set(aim);
        double turned = Degrees(turn), rolled = Degrees(level * Quaternion.Inverse(carried));
        if (turned > 1 || rolled > 1)
            Log.Write($"View: the ship was turned {turned:0}° as it was moved, and the pilot's aim with it ({rolled:0}° of tilt taken off it).");
    }

    private static double Degrees(Quaternion turn) => 2 * Math.Acos(Math.Min(1, Math.Abs(turn.W))) * 180 / Math.PI;

    private Quaternion? _shipTurned; // how the followed ship was turned last frame

    private void UnlockView(CameraComponent camera)
    {
        if (_gamesOwn is { } own)
            camera.Entity.Data.SetWorldTransform(in own);
        _gamesOwn = null;
    }

    /// <summary>
    /// Before the camera hands its place to the renderer. Where a view jumps across the world, the renderer is told so on that
    /// very frame, or it would smear the last picture over the new one.
    /// </summary>
    public static void Before(CameraComponent camera)
    {
        WormholeClient? ours = null;
        if (camera.Entity.Scene?.UserObject is Session session && Running.TryGetValue(session, out WormholeClient? client) && !client._disposed && !(ours = client)._lockBroken)
            try
            {
                client.LockView(camera);
            }
            catch (Exception ex)
            {
                client._lockBroken = true; // the game's own view, jumps and all, is better than none
                Log.Write($"The view can't be held with the ship in this world: {ex}");
            }
        Vector3D at = camera.Entity.Data.GetWorldTransform().Position;
        StrongBox<Vector3D> last = LastSeenAt.GetValue(camera, _ => new StrongBox<Vector3D>(at));
        if ((at - last.Value).LengthSquared() > 1e4 * 1e4)
        {
            // With their ship through a wormhole, the player sees the same before and after: the renderer carries on as if nothing
            // had happened (RenderCarryOn). Any other jump is a cut, which it hides by holding the last picture for a few frames.
            if (Hooks.Seamless?.On == true && ours is { _movedWithShip: true })
                ours._carried++;
            else
                camera.SetNextTransitionNonSmooth();
        }
        last.Value = at;
        ours?.TimeFrames();
    }

    private bool _movedWithShip;

    private List<(Vector3D, double)> _shields = new();
    private double _shieldsAt = double.NegativeInfinity;
    private bool _shieldsBroken;

    /// <summary>The stations' shields, looked for again every couple of seconds: they don't move, but may come and go.</summary>
    private IReadOnlyList<(Vector3D, double)> Shields(double now)
    {
        if (_shieldsBroken || now - _shieldsAt < 2)
            return _shields;
        _shieldsAt = now;
        try
        {
            var found = new List<(Vector3D, double)>();
            foreach (Entity e in _session.GetEntitiesOfType<SafeZoneComponent>())
                if (!e.Gone() && e.Get<SafeZoneComponent>() is { } zone && zone.WorldArea.Radius > 1)
                    found.Add((zone.WorldArea.Center, zone.WorldArea.Radius));
            _shields = found;
        }
        catch (Exception ex)
        {
            _shieldsBroken = true; // wormholes then show over shields, as before
            Log.Write($"Station shields can't be found here, so wormholes behind them show over them: {ex.Message}");
        }
        return _shields;
    }
    private int _carried;
    private long _frameAt;
    private readonly Queue<double> _frames = new(), _ownParts = new();
    private double _ownPart; // how long the mod's own work for the last frame took, in milliseconds

    /// <summary>How long frames take round a move, for the log: a hitch there is felt as a step, however well the picture fits.</summary>
    private void TimeFrames()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_frameAt != 0)
        {
            _frames.Enqueue((now - _frameAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            _ownParts.Enqueue(_ownPart);
        }
        _frameAt = now;
        if (_frames.Count > 240)
        {
            _frames.Dequeue();
            _ownParts.Dequeue();
        }
        if (_movedWithShip)
            (_frames0, _framesLeft) = (_frames.Count > 30 ? _frames.SkipLast(1).TakeLast(60).OrderBy(f => f).ElementAt(Math.Min(_frames.Count - 1, 60) / 2) : 0, 30);
        if (_framesLeft > 0 && --_framesLeft == 0)
            _timing = $" The longest frame there took {_frames.TakeLast(31).Max():0} ms (usually {_frames0:0}), {_frames.Zip(_ownParts).TakeLast(31).MaxBy(f => f.First).Second:0.0} of them the mod's{(_carried > 0 ? "" : ", and the picture was held")}.";
        _movedWithShip = false;
    }

    private double _frames0;
    private int _framesLeft;
    private string _timing = "";

    /// <summary>Just before a world session is destroyed: everything drawn and played for it goes, while the renderer still knows it.</summary>
    public static void Unload(Session session)
    {
        if (Running.TryGetValue(session, out WormholeClient? leaving))
        {
            Running.Remove(session);
            GateOutline.Clear();
            ServerRules.Forget();
            ServerLine.World = null;
            if (VisualChoices.File == leaving._effects)
                VisualChoices.File = null;
            leaving.Dispose();
        }
    }

    private double _failedAt = double.NegativeInfinity;
    private bool _jolt;
    private long _ownExit = -1;
    private bool _ownOut; // the player is out of it, and only somebody's picture is still on its way (ShipsFlyOn.HoldsExit)
    private double _fillsUntil = double.NegativeInfinity;

    private long _updateTold;
    private bool _updateShown, _shaderTold;
    private Benchmark? _benchmark;

    private void Tick(CameraComponent camera)
    {
        if (_disposed)
            return;
        double now = _session.Get<IGameTime>().FrameTime.TotalSeconds;
        double seconds = Math.Clamp(now - _now, 0, 0.5);
        _now = now;
        _effects.WriteChanges(); // (what was changed in the drive panel's Visuals)
        bool changed = _effects.Refresh(now); // first of all: what is made below is made with these settings
        VisualChoices.File = _effects; // (what the drive panel's Visuals show and change)
        // How much of the web the tunnel shows: the player's own, or as the server sets it (which it may say at any time); and whether the
        // ship sways of itself in there. Only the tunnel is made again for it: the mouths and their hums stay as they are.
        float toldNow = FieldMaterial.ToldNow(_effects.Current);
        bool citizen = FieldMaterial.CitizenNow(_effects.Current);
        if (_citizenMade is { } before && before != citizen)
            changed = true; // (the openings too: they show the tunnel through them)
        _citizenMade = citizen;
        if (toldNow != _toldMade)
        {
            if (!float.IsNaN(_toldMade) && !changed)
                RemakeTunnel();
            _toldMade = toldNow;
        }
        if (_effects.Problem is { } problem && _session.Get<InGameUI>() is { } screen)
        {
            _effects.Problem = null;
            screen.DisplayNotification(new NotificationViewModel("WormholeDrive", problem, TimeSpan.FromSeconds(20)));
        }
        if (_effects.Current.CheckForUpdates && !_updateShown && _session.Get<InGameUI>() is { } ui && UpdateChecker.Shared.Poll(ref _updateTold) is { } tag)
        {
            _updateShown = true; // once a game: the server's console keeps reminding its admin
            ui.DisplayNotification(new NotificationViewModel("WormholeDrive update",
                $"{tag} is out (you have {UpdateChecker.Shared.Running?.ToString(3)}). Update in SE2 Plugin Loader or from GitHub; update your server first.", TimeSpan.FromSeconds(12)));
            Log.Write($"Update available: WormholeDrive {tag}. {UpdateChecker.ReleasePage}");
        }
        if (!_shaderTold && _mouths.Count > 0 && FieldMaterial.Plain(_effects.Current) && _session.Get<InGameUI>() is { } told)
        {
            _shaderTold = true;
            if (!_effects.Current.SimpleMaterial)
                told.DisplayNotification(new NotificationViewModel("WormholeDrive",
                    "Your game couldn't take the wormhole graphics, so wormholes show as plain discs. They still work. Look for a newer WormholeDrive, then restart the game.", TimeSpan.FromSeconds(20)));
            Log.Write($"Wormholes show as plain discs here: {(_effects.Current.SimpleMaterial ? "SimpleMaterial is on in effects.json" : WormholeShaders.Why)}.");
        }
        if (!_greeted)
        {
            _greeted = true;
            _mouthMaterials ??= MouthMaterials.Create(_effects.Current);
            _tunnelMaterial ??= FieldMaterial.Tunnel(_effects.Current);
            Warm();
            _driveLights.Prepare(!FieldMaterial.Plain(_effects.Current));
            // And what is drawn behind solid things (lightning, the sparks) has a state of its own, which has to be ready when lightning strikes.
            // So has the glass of those who go through, and that has to be ready before they do.
            if (!FieldMaterial.Plain(_effects.Current))
            {
                _bolts ??= new Bolts(_effects.Current);
                _passingGlass.Prepare();
            }
        }
        if (!_answered && _asked < 12 && now - _askedAt > 5)
        {
            // Asked again until it answers: the server's side of the world may start a moment after ours.
            (_askedAt, _asked) = (now, _asked + 1);
            WormholeStories.Hello(_session, News.Version).SkipWait();
            if (_asked == 12)
                Log.Write("The server hasn't answered: it has no WormholeDrive, or another version. Wormholes won't be seen here.");
        }
        if (_olderServer is { } older && now >= older.At && _session.Get<InGameUI>() is { } shown)
        {
            _olderServer = null;
            shown.DisplayNotification(new NotificationViewModel(older.Note.Title, older.Note.Text, TimeSpan.FromSeconds(15)));
        }
        if (changed)
        {
            Rebuild();
            _benchmark?.Dispose(); // (what it measured was the old settings)
            _benchmark = null;
        }
        while (ClientInbox.TryTake(out var item))
            if (ReferenceEquals(item.Session, _session))
                Hear(item.News);
        Measure(camera);
        _pictureTime = _picture.At(now, RenderEngineComponent.Instance.RenderFrameTime?.AnimationFrameTime.TotalSeconds ?? double.NaN);
        TunnelView.LeftOut = _detail.LeftOut(now, _effects.Current, _ride is { InTunnel: true }, _benchmark != null);
        HalfShading.Tick(_effects.Current, _ride is { InTunnel: true }, _detail.Halved);
        Ride(now, camera.Entity.Data.GetWorldTransform().Position);
        Strikes(camera, now);
        _alarms.Tick(now, _effects.Current.Volume);
        _driveLights.Tick(now, _effects.Current.Volume, camera.Entity.Data.GetWorldTransform(),
            _mouths.Values.Where(m => m.View is { Kind: MouthKind.Gate, Passing: true }).Select(m => m.View.Stands).ToList());
        _ways.Tick(camera.Entity.Data.GetWorldTransform().Position, now);
        _signatures.Tick(camera.Entity.Data.GetWorldTransform().Position, _effects.Current.SignatureMarks, now);
        if (_jolt)
        {
            _jolt = false;
            _screen.Jolt(camera, _effects.Current);
        }
        Vector3D eye = camera.Entity.Data.GetWorldTransform().Position;
        IReadOnlyList<(Vector3D, double)> shields = Shields(now);
        IReadOnlyList<Solid> solids = TransitLanes.LaneAt(eye) < 0 && _mouths.Count > 0 && _effects.Current.HideOutside ? _solids.All(now) : [];
        _tearing.Clear();
        float hush = 1f;
        EachMouth((id, mouth) =>
        {
            double age = now - mouth.OpenedAt;
            mouth.View.Shielded = shields.Count > 0 && ShieldCover.InFront(eye, mouth.View.Centre, mouth.View.Radius, shields);
            Mask(id, mouth, eye, solids, seconds);
            float volume = _effects.Current.Volume;
            Wake? wake = Wake.Of(mouth.Touches, age);
            if (!mouth.Lingering && wake == null && mouth.Storm.Advance(mouth.Cycle.Stage(age), seconds))
                _sounds.Play(ArcSounds[_random.Next(ArcSounds.Length)], mouth.View.Centre, (0.55f + 0.45f * (float)_random.NextDouble()) * volume,
                    near: (float)mouth.View.Radius, reach: 0.6f * Reach(mouth.View.Radius));
            if (!mouth.Lingering && mouth.Cycle.PhaseAt(age) == MouthPhase.Open)
            {
                // Distant thunder rolls now and then while it holds, at random, echoing.
                if (double.IsNaN(mouth.NextThunder))
                    mouth.NextThunder = age + 4 + 8 * _random.NextDouble();
                else if (age >= mouth.NextThunder)
                {
                    _sounds.Play(ThunderSounds[_random.Next(ThunderSounds.Length)], mouth.View.Centre, (0.6f + 0.4f * (float)_random.NextDouble()) * volume,
                        near: (float)mouth.View.Radius * 2, reach: 1.5f * Reach(mouth.View.Radius));
                    mouth.NextThunder = age + 8 + 14 * _random.NextDouble();
                }
            }
            if (!mouth.Lingering && mouth.Flicker && _effects.Current.LightFlicker && Tear(age, mouth.Cycle) is { } tear)
                _tearing.Add((mouth.View.Centre, mouth.View.Radius, tear));
            if (!mouth.Lingering && _effects.Current.SilenceBeforeTear && (eye - mouth.View.Centre).Length() < mouth.View.Radius + HushReach)
                hush = Math.Min(hush, Hush(age - mouth.Cycle.TearsAt));
            if (!mouth.Lingering && Crossed(age, seconds, mouth.Cycle.TearsAt))
                _sounds.Play("horn", mouth.View.Centre, volume, near: (float)mouth.View.Radius * 2, reach: 1.6f * Reach(mouth.View.Radius));
            mouth.View.Show(age, mouth.Lingering || wake != null ? null : mouth.Storm.Current, wake);
            if (!mouth.CloseSounded && mouth.Cycle.PhaseAt(age) == MouthPhase.Closing)
            {
                mouth.CloseSounded = true;
                mouth.Hum?.FadeOut(2.5f);
                if (!mouth.Lingering)
                    _sounds.Play("close", mouth.View.Centre, _effects.Current.Volume, reach: Reach(mouth.View.Radius));
            }
            if (mouth.Cycle.Gone(age))
            {
                mouth.Hum?.FadeOut(0.3f);
                _mouths.Remove(id);
                _known.Remove(id);
                _passing.Remove(id);
                mouth.View.Dispose();
            }
            else
            {
                double away = (eye - mouth.View.Centre).Length() / Math.Max(1, mouth.View.Radius);
                bool knock = (_effects.Current.ShockHit <= 0 || away > ShockWave.Furthest) && Crossed(age, seconds, mouth.Cycle.EndsAt - 0.1);
                if (!mouth.Lingering && (Crossed(age, seconds, mouth.Cycle.TearsAt) || Crossed(age, seconds, mouth.Cycle.OpeningSeconds) || knock))
                    _screen.Shake(camera, mouth.View.Centre, mouth.View.Radius, _effects.Current);
                // As it collapses, its wave runs out over everyone round it: it shakes the view as its front goes by.
                double stage = mouth.Cycle.Stage(age);
                if (!mouth.Lingering && _effects.Current.ShockHit > 0 && ShockWave.Hits(mouth.LastStage, stage, away) is { } strength)
                    _screen.Hit(camera, strength, _effects.Current);
                mouth.LastStage = stage;
            }
        });
        _backdrop.Settle(id => _mouths.TryGetValue(id, out ShownMouth? m) && OutsideView(id, m, eye));
        _rushing = _ride?.Rush ?? 0;
        _shipLights.Tick(Hooks.Flicker?.On == true ? _tearing : [], now);
        _sounds.Dip(_still > 3 ? 1f : hush); // (never held down through a pause)
        _screen.Rush(camera, _rushing, now, _effects.Current);
        if (_screen.Bump(camera, _rushing, now, _effects.Current))
            Bumped(now, eye);
        _screen.Tick(camera, seconds, _effects.Current);
        if (now != _soundsAt) // (a second camera must not seem a pause)
            _sounds.Tick((float)seconds, paused: false);
        else if (++_still > 3)
            _sounds.Tick(0, paused: true);
        if (now != _soundsAt)
            _still = 0;
        _soundsAt = now;
    }

    /// <summary>Each opening on its own: one that fails stands as it last was, and neither the others nor the ride stop for it.</summary>
    private void EachMouth(Action<long, ShownMouth> does) => (_eachMouth ??= new EachInTurn<long, ShownMouth>(Failed)).Do(_mouths.ToList(), _now, does);

    private EachInTurn<long, ShownMouth>? _eachMouth;

    private void Failed(long id, ShownMouth mouth, Exception ex, bool says)
    {
        if (says)
            Log.Write($"Wormhole {id} couldn't be shown this frame, the others go on: {ex}");
        if (!mouth.Cycle.Gone(_now - mouth.OpenedAt))
            return;
        // (Its time is over, and nothing else would take it away any more.)
        mouth.Hum?.FadeOut(0.3f);
        _mouths.Remove(id);
        _known.Remove(id);
        _passing.Remove(id);
        Release("a mouth that failed", mouth.View);
    }

    /// <summary>
    /// Whether a mouth's mask is drawn, and how much of it: only while something solid stands behind it in the view through it, or a
    /// station's shield in front of it copies what is behind (<see cref="Backdrop"/>). In the lanes nothing solid stands round it, and
    /// from inside a tunnel out in the world a mouth on the tunnel's own side is behind its walls.
    /// </summary>
    private void Mask(long id, ShownMouth mouth, Vector3D eye, IReadOnlyList<Solid> solids, double seconds)
    {
        if (TransitLanes.LaneAt(eye) >= 0 || !OutsideView(id, mouth, eye))
        {
            mouth.View.Masked = false;
            return;
        }
        if (!_effects.Current.HideOutside)
        {
            (mouth.View.Masked, mouth.View.MaskLevel) = (true, 3); // (there is no mask to draw: as it always was)
            return;
        }
        var others = _mouths.Where(m => m.Key != id && m.Value.View.Masked).Select(m => (m.Value.View.Centre, m.Value.View.Radius)).ToList();
        (bool on, int level) = _backdrop.Mask(id, eye, mouth.View.Centre, mouth.View.Axis, mouth.View.Radius, mouth.View.Passing, solids,
            s => !_unseen.Hides(s.Entity) && !_who.GoesThrough(id, s), others, mouth.View.Shielded, !_solids.Complete, seconds);
        (mouth.View.Masked, mouth.View.MaskLevel) = (on, level);
    }

    /// <summary>Whether a mouth is seen from outside it now: not while the eyes are in its tunnel, nor in another's whose walls stand between.</summary>
    private bool OutsideView(long id, ShownMouth mouth, Vector3D eye)
    {
        if (_inside is not { } inside)
            return true;
        if (inside == id || !_mouths.TryGetValue(inside, out ShownMouth? into))
            return inside != id;
        Vector3D side = into.View.Backwards ? -into.View.Inwards : into.View.Inwards;
        if (Vector3D.Dot(eye - into.View.Stands, side) < 0)
            side = -side;
        return Vector3D.Dot(mouth.View.Centre - into.View.Stands, side) + mouth.View.Radius < 0;
    }

    /// <summary>The benchmark, if it is on: says from where wormholes are seen now, and whether this frame goes without them.</summary>
    private void Measure(CameraComponent camera)
    {
        if (!_effects.Current.Benchmark)
            return;
        _benchmark ??= new Benchmark(_effects.Current, text => _session.Get<InGameUI>()?.DisplayNotification(new NotificationViewModel("WormholeDrive benchmark", text, TimeSpan.FromSeconds(10))));
        WorldTransform eye = camera.Entity.Data.GetWorldTransform();
        BenchmarkPlace place = TransitLanes.LaneAt(eye.Position) >= 0 ? BenchmarkPlace.Tunnel
            : _ride != null || _mouths.Count == 0 ? BenchmarkPlace.None // (on the way in and out it changes too fast to compare)
            : BenchmarkRun.PlaceFor(_mouths.Values.Max(m => BenchmarkRun.Tall(m.View.Centre - eye.Position, eye.Orientation, m.View.Radius, camera.FieldOfView, camera.AspectRatio)));
        _benchmark.Tick(place);
    }

    /// <summary>One piece of news that can't be followed keeps neither the next one nor the rest of the frame from being shown.</summary>
    private void Hear(string json)
    {
        try
        {
            Receive(json);
        }
        catch (Exception ex)
        {
            if (_now - _unheardAt < 60 && _now >= _unheardAt)
                return;
            _unheardAt = _now;
            Log.Write($"Something the server said couldn't be followed: {ex}");
        }
    }

    private double _unheardAt = double.NegativeInfinity;

    private void Receive(string json)
    {
        News? news;
        try
        {
            news = News.Parse(json);
        }
        catch (Exception ex)
        {
            Log.Write($"Unreadable wormhole news: {ex.Message}");
            return;
        }
        if (news == null)
            return;
        if (news.V != News.Version && !_versionTold && (_versionTold = true))
            Log.Write($"The server runs another version of WormholeDrive (news {news.V}, this game {News.Version}): wormholes may look wrong.");
        if (news.Mouth is { } mouth)
            Show(mouth.AsItIs());
        if (news.Closing is { } closing && _mouths.TryGetValue(closing.Id, out ShownMouth? shown))
        {
            double closesAt = closing.ClosesAt;
            if (_known.TryGetValue(closing.Id, out var known))
            {
                closesAt -= MouthNews.Ahead(known.News.Opening);
                _known[closing.Id] = (known.News with { ClosesAt = closesAt }, known.OpenedAt);
            }
            shown.Cycle.ClosesNowAt(closesAt);
        }
        if (news.Touched is { } touched && _mouths.TryGetValue(touched.Id, out ShownMouth? rippling))
        {
            (double x, double y) = rippling.View.Local(touched.At);
            double at = _now - rippling.OpenedAt;
            rippling.Touches.RemoveAll(t => at - t.At >= Wake.Seconds);
            // Two run at once. Another one sent while one runs starts where that one did, so that it runs on from there, unmoved, once
            // the first is gone; and while two run, a third adds nothing rather than cut one off.
            if (rippling.Touches.Count == 0)
                rippling.Touches.Add((at, x, y));
            else if (rippling.Touches.Count == 1)
                rippling.Touches.Add((at, rippling.Touches[0].X, rippling.Touches[0].Y));
        }
        if (news.Passing is { } passing)
        {
            if (passing.On)
                _passing[passing.Id] = (_now + MouthPassing.Lasts, passing.Dark, passing.Out);
            else
                _passing[passing.Id] = (_now + 0.7, passing.Dark || _passing.TryGetValue(passing.Id, out var from) && from.Dark, passing.Out || _passing.TryGetValue(passing.Id, out var last) && last.Out); // (the ship itself may still be seen there a moment longer)
        }
        if (news.Gate is { } gate)
            GateOutline.Show(gate);
        if (news.Alarm is { } alarm)
            _alarms.Hear(alarm, _now);
        if (news.Light is { } light)
            _driveLights.Hear(light, _now);
        if (news.Strike is { } strike)
            _strikes.Add(strike);
        Entity? PilotedGrid() => _session.Get<ClientPlayersSessionComponent>()?.LocalPlayerController
            ?.GetTopControllable<CockpitControllableComponent>()?.Entity.GetRoot() ?? _followed;
        if (news.Boarding is { } boarding)
        {
            if (boarding.On || _ride != null)
                Riding().Board(boarding);
            if (_effects.Current.DockedShipRepair)
            try { DockedReplica.Board(_session, boarding, boarding.On ? PilotedGrid() : null); }
            catch (Exception ex) { Log.Write($"Dock approach unavailable: {ex.Message}"); }
        }
        if (news.Ride is { } ride)
        {
            ServerRules.ShipSways = ride is { Still: null, Alone: false }; // (the tunnel is made again with it: Tick)
            Riding().Begin(ride);
            if (_effects.Current.DockedShipRepair)
            try
            {
                DockedReplica.Start(_session, ride, PilotedGrid());
            }
            catch (Exception ex) { Log.Write($"Dock replica tracking unavailable: {ex.Message}"); }
            (_leading, _alone) = (null, ride.Alone); // (it may be another ship than before)
            LoadAhead(ride);
        }
        if (news.Rules is { } rules)
        {
            (ServerRules.ReplaceFastTravel, ServerRules.Gated, ServerRules.Untouched) = (rules.ReplaceFastTravel, rules.Gated, rules.Untouched);
            ServerRules.Web = rules.Web; // (the tunnel is made again with it: Tick)
            if (rules.Style != null)
                ServerRules.Style = rules.Style;
            if (rules.Backs is { } backs)
                ServerRules.Backs = backs;
            if (rules.Recipes is { } recipes)
                BlockCosts.Apply(recipes.Sane());
            if (!_answered)
                Log.Write("The server has answered: its wormholes are shown in this game.");
            _answered = true;
            Listen(rules);
        }
        if (news.Places is { } places)
            PlacesKnown.Take(places);
        if (news.PlaceChanges is { } changes)
            PlacesKnown.Take(changes);
        if (news.Way is { } way)
            _ways.Take(way, _now);
        if (news.Signature is { } signature)
            _signatures.Take(signature, _now);
        if (news.Hint is { } hint)
            Say(hint);
        if (news.Notice is { } notice)
        {
            _session.Get<InGameUI>()?.DisplayNotification(new NotificationViewModel(notice.Title, notice.Text, TimeSpan.FromSeconds(6)));
            if (notice.Tone == Tone.Refused)
                _sounds.Play("refuse", null, 0.7f * _effects.Current.Volume);
            else if (notice.Sound is { } sound && sound.StartsWith("event:/UI/", StringComparison.Ordinal))
                _sounds.Play(sound, null, _effects.Current.Volume);
        }
    }

    /// <summary>A notice the player's own settings have a say in.</summary>
    private void Say(Hint hint)
    {
        if (hint.Kind == Hint.Entry && !_effects.Current.EntryNotes || hint.Kind == Hint.Crew && _effects.Current.SwitchNotesSeen >= Hint.CrewTimes)
            return;
        if (hint.Kind == Hint.Crew)
            _effects.Change(s => s.SwitchNotesSeen++);
        _session.Get<InGameUI>()?.DisplayNotification(new NotificationViewModel(hint.Title, hint.Text, TimeSpan.FromSeconds(8)));
    }

    /// <summary>What the server can be asked for from now on. The first time it says so, this game says which version it is.</summary>
    private void Listen(RulesNews rules)
    {
        ServerRules.Knows = rules.Knows ?? [];
        ServerRules.StoresIce = VersionNotes.StoresIce(rules.Plugin);
        if (!_serverChecked && (_serverChecked = true) && !ServerRules.StoresIce)
        {
            Log.Write($"This server's WormholeDrive ({PlaceBook.Clean(rules.Plugin ?? "from before 0.10.0")}) is older than {VersionNotes.Storage}: drives are built here without a storage for ice.");
            if (VersionNotes.Lacks(rules.Plugin))
                _olderServer = (VersionNotes.OfServer(rules.Plugin), _now + 10); // (by then the loading screen is gone)
        }
        if (rules.Knows == null || ServerLine.World == _session)
            return;
        ServerLine.World = _session;
        ServerLine.Say(new Request(Request.Hello) { Name = PluginVersion.Text });
    }

    /// <param name="news">With its own ages (<see cref="MouthNews.AsItIs"/>).</param>
    private void Show(MouthNews news, double? openedAtAlready = null)
    {
        // Told again of one that stands already (the server has greeted us twice): nothing starts over.
        if (openedAtAlready == null && _known.TryGetValue(news.Id, out var known) && _mouths.TryGetValue(news.Id, out ShownMouth? same)
            && known.News with { Age = 0, ClosesAt = 0 } == news with { Age = 0, ClosesAt = 0 } && Math.Abs(known.OpenedAt - (_now - news.Age)) < 1)
        {
            if (news.ClosesAt != known.News.ClosesAt && double.IsFinite(news.ClosesAt))
                same.Cycle.ClosesNowAt(news.ClosesAt);
            _known[news.Id] = (news, known.OpenedAt);
            return;
        }
        if (_mouths.Remove(news.Id, out ShownMouth? old))
        {
            old.Hum?.FadeOut(0.3f);
            old.View.Dispose();
        }
        double openedAt = openedAtAlready ?? _now - news.Age;
        _known[news.Id] = (news, openedAt);
        _mouthMaterials ??= MouthMaterials.Create(_effects.Current);
        bool flash = news.ClosesAt < 2; // where a ship steered out: a burst, not a doorway
        var cycle = flash ? new MouthCycle(news.Radius, 0.15, news.ClosesAt, 1.2) : new MouthCycle(news.Radius, news.Opening ?? MouthCycle.ShipOpeningSeconds, news.ClosesAt, MouthCycle.ShipClosingSeconds, news.Seed);
        var view = new MouthView(news.Centre, news.Axis, news.Kind, cycle, _mouthMaterials, _effects.Current, news.Dark);
        float reach = Reach(news.Radius);
        float volume = _effects.Current.Volume;
        // Shown again after a settings change: its sounds don't start over.
        bool again = openedAtAlready != null;
        bool closing = cycle.PhaseAt(_now - openedAt) is MouthPhase.Closing or MouthPhase.Closed;
        if (_now - openedAt < 1 && !again)
            _sounds.Play(flash ? "pass" : "open", news.Centre, volume, near: (float)news.Radius, reach: reach);
        // The hum swells as the ring forms.
        SoundBoard.Voice? hum = flash || closing ? null : _sounds.Play("hum", news.Centre, 0.8f * volume, loop: true, near: (float)news.Radius, reach: reach, fadeIn: _now - openedAt < 3 ? 6f : 0.5f);
        _mouths[news.Id] = new ShownMouth(view, cycle, openedAt, hum, flash, new ArcStorm(new Random(_random.Next()))) { CloseSounded = again && closing, Flicker = news.Flicker, LastStage = cycle.Stage(_now - openedAt) };
    }

    /// <summary>
    /// The game starts to load what is round the exit only once the player is there, so asteroids and stations would pop up in
    /// their face. Asked for now, they have the whole trip for it.
    /// </summary>
    private void LoadAhead(RideNews ride)
    {
        _ahead?.Place.Dispose();
        _ahead = null;
        if (_effects.Current.LoadAheadKm <= 0 || ride.ExitAt is not { } there)
            return;
        double half = Math.Clamp(_effects.Current.LoadAheadKm, 0.5, 20) * 1000;
        _ahead = (new Landing(_session, there, Quaternion.Identity, new Vector3D(half, half, half), 0, _now), _now + Math.Max(0, ride.Seconds - ride.Age) + 20);
    }

    private RideView Riding()
    {
        _tunnelMaterial ??= FieldMaterial.Tunnel(_effects.Current);
        _darkMaterial ??= FieldMaterial.Tunnel(_effects.Current, dark: true);
        return _ride ??= new RideView(_tunnelMaterial, _sounds, _session.Get<InGameUI>(), _effects.Current.Volume, _darkMaterial, _effects.Current.ExitFade, FarSkyTunnel);
    }

    private bool _farSkyBroken;

    /// <summary>A ride's own tunnel material, with the sky beyond its exit turned in (Rules/FarSky.cs); null if it can't be made.</summary>
    private FieldMaterial? FarSkyTunnel(bool dark, Quaternion turn)
    {
        if (_farSkyBroken)
            return null;
        try
        {
            FieldMaterial made = FieldMaterial.Tunnel(_effects.Current, dark, turn);
            // (Said, so that a test tells whether the exit could show its far side before the ship was out: without this line it stayed
            // light until then. Should the tunnel then not take it, TunnelView says so.)
            double turned = 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Normalize(turn).W), 0, 1)) * 180 / Math.PI;
            Log.Write($"View: the sky beyond the exit is drawn in the {(dark ? "dark passage" : "tunnel")} ahead from now on (turned {turned:0} degrees).");
            return made;
        }
        catch (Exception ex)
        {
            _farSkyBroken = true; // said once; exits stay light until the ship is out, as before
            Log.Write($"The sky beyond an exit can't be shown before the ship is out, so the exit stays light until then: {ex.Message}");
            return null;
        }
    }

    private static double _rushing;

    /// <summary>The game's own speed lines, which show how fast the ship flies in its lane, as strong as the wormhole makes it.</summary>
    public static void SpeedLines(object? effect)
    {
        if (_rushing > 0.05 && effect is Keen.VRage.Game.Client.Effects.Components.ParameterDrivenParticleEffectHandle lines)
            lines.SetParameter((float)Math.Clamp(0.25 + 0.75 * _rushing, 0, 1));
    }

    private double _struckAt = double.NegativeInfinity;

    /// <summary>Lightning in the dark passage: the bolt, its crack, and the blow.</summary>
    private void Strikes(CameraComponent camera, double now)
    {
        if (_strikes.Count > 0 && _leading == null && now - _struckAt > 10)
        {
            _struckAt = now;
            Log.Write("View: lightning strikes, but no ship is known to hang it on.");
        }
        if (_strikes.Count > 0 && _leading is { } ship && !ship.Gone())
        {
            WorldTransform at = ship.Data.GetWorldTransform();
            Quaternion back = Quaternion.Inverse(at.Orientation);
            foreach (StrikeNews strike in _strikes)
            {
                (_bolts ??= new Bolts(_effects.Current)).Strike(now, Vector3D.Transform((Vector3D)strike.From - at.Position, back), Vector3D.Transform((Vector3D)strike.At - at.Position, back));
                double distance = ((Vector3D)strike.At - camera.Entity.Data.GetWorldTransform().Position).Length();
                if (now - _struckAt > 10)
                    Log.Write($"View: lightning, {((Vector3D)strike.From - (Vector3D)strike.At).Length():0} m long, strikes {distance:0} m from the view, {((Vector3D)strike.At - at.Position).Length():0} m from the ship's middle.");
                _struckAt = now;
                _screen.Blast(camera, distance, strike.Force, _effects.Current);
                _sounds.Play(ArcSounds[_random.Next(ArcSounds.Length)], strike.At, _effects.Current.Volume, near: 60, reach: 900);
                _sounds.Play(ThunderSounds[_random.Next(ThunderSounds.Length)], null, (0.45f + 0.35f * (float)_random.NextDouble()) * _effects.Current.Volume);
            }
        }
        _strikes.Clear();
        _bolts?.Tick(now, _leading is { } led && !led.Gone() ? led.Data.GetWorldTransform() : null);
    }

    /// <summary>The streamers off the ship's furthest blocks at the back: deep in the tunnel, gone near its ends and out of it.</summary>
    private void Stream(double now, Vector3D eye, bool riding)
    {
        // In a lane they hang on the trip's ship. Once it is moved out of the lane they go on hanging on the same one for as long as the
        // view is still in the exit's tunnel, and fade there as the light comes: else they were gone from one frame to the next.
        _trailed = !riding ? null : _leading != null || TransitLanes.LaneAt(eye) >= 0 ? _leading : _trailed;
        EffectSettings settings = _effects.Current;
        if (_streamers == null && (!riding || settings.Streamers <= 0 || FieldMaterial.Plain(settings)))
            return;
        Entity? ship = riding && _trailed is { } led && !led.Gone() ? led : null;
        double wanted = riding && _ride is { } ride ? 1 - (ride.Lit ?? 1) : 0;
        try
        {
            if (_streamers != null && _ride != null && _streamers.Dark != _ride.Dark)
            {
                _streamers.Dispose();
                _streamers = null;
            }
            (_streamers ??= new Streamers(settings, _ride?.Dark == true)).Tick(now, ship, _ride?.Way ?? new Vector3D(0, 0, -1), eye, wanted, _benchmark?.Hiding == true);
        }
        catch (Exception ex)
        {
            Log.Write($"The streamers can't be shown: {ex.Message}");
            _streamers?.Dispose();
            _streamers = null;
            settings.Streamers = 0; // not tried again this game
        }
    }

    private Entity? _leading;
    private int _leadingLane = -1;
    private bool _alone;
    /// <summary>The ship the streamers hang on: the leading one, kept past the move out of the lane while the ride lasts.</summary>
    private Entity? _trailed;

    private double _tracedAt = double.NegativeInfinity;

    /// <summary>A line in the log twice a second while the player's own ship goes through a mouth, in front of it or behind: where it and
    /// the view are, and what is drawn. So a ship that isn't seen there can be explained afterwards.</summary>
    private void Trace(double now, long id, ShownMouth mouth, Vector3D eye)
    {
        if (!mouth.View.Aboard || now - _tracedAt < 0.5 || _who.OwnReach is not { } ship)
            return;
        _tracedAt = now;
        Vector3D way = mouth.View.Axis * (mouth.View.Kind == MouthKind.Exit != mouth.View.Backwards ? -1 : 1);
        Log.Write($"View: wormhole {id}, {(mouth.View.Backwards ? "back" : "front")}: the ship from {ship.Stern:0} to {ship.Bow:0} m in, the view {Vector3D.Dot(eye - mouth.View.Stands, way):0} m in, room {mouth.View.Room.Deep:0.0} radii, tunnel {(_ride?.InTunnel == true ? "shown" : "not shown")}.");
    }

    /// <summary>The player's own ship with all that is joined to it, and what they steer or are. On foot, the ship they stand
    /// in is theirs as much as when they sit in it (as <see cref="LeadingShip"/> and <see cref="OwnPassage"/> have it): never
    /// taken for one that merely stands behind an opening.</summary>
    private HashSet<Entity> Own()
    {
        _own.Clear();
        if (_followed is not { } mine || mine.Gone() || !_mouths.Values.Any(m => m.View.Passing))
            return _own;
        _own.Add(mine);
        if (mine.TryGet<CubeGridComponent>() is { } grid)
            _own.UnionWith(grid.GetAllGridsInShip());
        else
        {
            Vector3D at = mine.Data.GetWorldTransform().Position;
            foreach (Entity ship in _session.GetEntitiesOfType<CubeGridComponent>().Where(g => !g.Gone() && !Travellers.IsStatic(g) && Within(g, at, 2)).ToList())
                _own.UnionWith(ship.Get<CubeGridComponent>().GetAllGridsInShip().Where(g => !Travellers.IsStatic(g)));
        }
        return _own;
    }

    private readonly HashSet<Entity> _own = new();

    /// <summary>
    /// The ship the trip goes by, in this player's game: the biggest of those joined to the one they are in (the server goes by
    /// the same one), or themself if they travel alone.
    /// </summary>
    private Pose? LeadingShip(Vector3D eye)
    {
        int lane = TransitLanes.LaneAt(eye);
        if (lane < 0)
        {
            (_leading, _leadingLane) = (null, -1);
            return null;
        }
        // (Or it has left, and the player flies on in the tunnel without it.)
        if (_leading == null || lane != _leadingLane || _leading.Gone() || TransitLanes.LaneAt(_leading.Data.GetWorldTransform().Position) != lane)
        {
            _leadingLane = lane;
            _leading = null;
            if (_followed is { } mine && !mine.Gone())
            {
                // On foot aboard, the ship is the nearest: what else shares the tunnel keeps its distance.
                Vector3D at = mine.Data.GetWorldTransform().Position;
                Entity? near = mine.TryGet<CubeGridComponent>() != null ? mine : _session.GetEntitiesOfType<CubeGridComponent>()
                    .Where(g => !g.Gone() && Within(g, at)).OrderBy(g => (g.Data.GetWorldTransform().Position - at).LengthSquared()).FirstOrDefault()
                    ?? (_alone ? null : _session.GetEntitiesOfType<CubeGridComponent>().Where(g => !g.Gone() && TransitLanes.LaneAt(g.Data.GetWorldTransform().Position) == lane)
                        .OrderBy(g => (g.Data.GetWorldTransform().Position - at).LengthSquared()).FirstOrDefault());
                _leading = near == null ? mine : _session.GetEntitiesOfType<CubeGridComponent>().Where(g => !g.Gone() && (g == near || Within(g, near.Data.GetWorldTransform().Position) || Within(near, g.Data.GetWorldTransform().Position)))
                    .OrderByDescending(Volume).FirstOrDefault() ?? near;
            }
        }
        if (_leading == null)
            return null;
        WorldTransform t = _leading.Data.GetWorldTransform();
        return new Pose(t.Position, t.Orientation);
    }

    private static double Volume(Entity grid) => grid.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? box.BoundingBox.Volume() : 0;

    /// <summary>Whether a spot is inside a ship's outline, give or take a little.</summary>
    private static bool Within(Entity grid, Vector3D spot, double room = 4)
    {
        if (!grid.Data.TryGet<BoundingBoxData>(out var box) || !box.BoundingBox.IsValid)
            return false;
        WorldTransform at = grid.Data.GetWorldTransform();
        return new BoundingBoxD((Vector3D)box.BoundingBox.Min - new Vector3D(room), (Vector3D)box.BoundingBox.Max + new Vector3D(room))
            .Contains(Vector3D.Transform(spot - at.Position, Quaternion.Inverse(at.Orientation)));
    }

    /// <summary>Whether the player's own ship itself is on its way through this mouth. (All of what is in there is shown as theirs for longer, while somebody's picture is on its way out.)</summary>
    private bool GoesThrough(long id, double now) => _ride?.Uses(id) == true || id == _ownExit && !_ownOut && _passing.TryGetValue(id, out var still) && now < still.Until;

    /// <summary>Moves the player's trip on, and shows the mouths the way it has them.</summary>
    private void Ride(double now, Vector3D eye)
    {
        // In a lane there is always a tunnel, told of a trip or not.
        if (_ride == null && TransitLanes.LaneAt(eye) >= 0)
            Riding();
        if (_ride != null)
        {
            CameraMode.Hold();
            _ride.Paused = _benchmark?.Hiding == true;
            _ride.PictureTime = _pictureTime;
            _ride.Indoors = _session.GetEntitiesOfType<CubeGridComponent>().Any(g => !g.Gone() && (g.Data.GetWorldTransform().Position - eye).LengthSquared() < 1e6 && Within(g, eye, 0));
            _ride.Masked = TransitLanes.LaneAt(eye) < 0;
            _ride.OutsideOnly = _farSide.AllClear;
            _ride.Spared = _fliesOn.Spared;
            _ride.Waits = _fliesOn.Squeezes;
            _ride.Emerging = _ride.ExitMouth is { } way && _passing.TryGetValue(way, out var until1) && now < until1.Until;
            if (_ride.ExitMouth is { } mine)
                (_ownExit, _ownOut) = (mine, false);
        }
        else if (_ownExit >= 0 && !GoesThrough(_ownExit, now) && !(_ownOut = _fliesOn.HoldsExit))
            _ownExit = -1; // the ride is over and the ship out of it: whoever comes out of it next (a station gate is used again and again) is someone else
        RideFrame frame = default;
        bool riding = _ride != null && _ride.Tick(now, eye, id => _mouths.GetValueOrDefault(id)?.View, out frame, LeadingShip(eye), _ownPlace.Find());
        MarkersAway(riding && _ride!.Inside && _effects.Current.HideMarkers, eye);
        if (_ride?.Asking is { } lane)
            WormholeStories.AskRide(_session, lane).SkipWait();
        if (_ride != null && !riding)
        {
            BoardingNews? next = _ride.Next;
            _ride.Dispose();
            _ride = null;
            if (next != null)
                Riding().Board(next);
        }
        if (_tunnelLight != null && _ride != null && _tunnelLight.Dark != _ride.Dark)
        {
            _tunnelLight.Dispose();
            _tunnelLight = null;
        }
        if (_ride?.Lit is { } lit)
            (_tunnelLight ??= new TunnelLight(_effects.Current, _ride.Dark)).Show(lit);
        else
            _tunnelLight?.Hide();
        Stream(now, eye, riding);
        // (Fills the view from about here on, and goes on doing so for a moment after.)
        bool fills = _ride != null || _mouths.Values.Any(m => (m.View.Centre - eye).Length() < 5 * m.View.Radius);
        _fillsUntil = fills ? now + 1.5 : _fillsUntil;
        if (_tone != null || _ride != null || _mouths.Count > 0)
            (_tone ??= new ScreenTone()).Tick(_ride != null || _mouths.Count > 0, now < _fillsUntil, Darken(now, eye));
        // (Never while the view is still in a lane: the server may hold the ship in there well past the trip's end, its exit still forming,
        // another ship still coming out of it, or no room yet.)
        if (_ahead is { } loaded && now > loaded.Until && TransitLanes.LaneAt(eye) < 0)
        {
            loaded.Place.Dispose();
            _ahead = null;
        }
        // (Before anything asks where somebody is seen. Out of a tunnel that was shut each came by an opening of their own: nobody is to be waited for at this one.)
        _fliesOn.Tick(now, eye, _followed, _ride, _mouths.Select(m => (m.Key, m.Value.View)), _effects.Current.ShipsFlyOn && _benchmark?.Hiding != true && _ride?.OutAlone != true);
        // (Not of the opening it comes out of or goes through, nor in a tunnel: there is nothing to turn back from.)
        _backWarning.Tick(now, _effects.Current.BackWarning && _benchmark?.Hiding != true && _ride == null && TransitLanes.LaneAt(eye) < 0 ? _followed : null,
            _mouths.Where(m => !m.Value.Lingering && !m.Value.View.Dark && !GoesThrough(m.Key, now)).Select(m => (m.Value.View, m.Value.Cycle, now - m.Value.OpenedAt)));
        _who.Own = Own();
        EachMouth((id, mouth) =>
        {
            mouth.View.Shown = frame.Hidden != id && _benchmark?.Hiding != true;
            // (The ship may still be coming out when the ride is over for the eyes.)
            mouth.View.Aboard = GoesThrough(id, now) || id == _ownExit && _fliesOn.HoldsExit;
            mouth.View.Passing = mouth.View.Aboard || _passing.TryGetValue(id, out var until) && now < until.Until;
            // Out of a station gate it comes the way others go in, and is hidden before the opening, not behind it.
            bool comesOut = mouth.View.Kind == MouthKind.Gate && (_passing.TryGetValue(id, out var how) && now < how.Until ? how.Out : id == _ride?.ExitMouth);
            // And the player's own ship tells by the way it flies, as it begins: were the side ever told wrong, it would be hidden before
            // the opening and covered behind it.
            if (!mouth.View.Aboard)
                mouth.FliesBack = null;
            else
                mouth.FliesBack ??= mouth.View.Kind != MouthKind.Exit && !comesOut && id != _ownExit && _followed is { } mine && !mine.Gone()
                    && mine.Data.TryGet<RigidBodyData>(out RigidBodyData flies) && Vector3D.Dot((Vector3D)flies.LinearVelocity, mouth.View.Axis) < -1;
            mouth.View.Backwards = comesOut || mouth.FliesBack == true || _ride is { Dark: true } && _ride.ExitMouth != id && _ride.Uses(id) || _passing.TryGetValue(id, out var which) && now < which.Until && which.Dark;
            if ((mouth.View.Aboard ? mouth.View.Backwards : (bool?)null) is var side && side != mouth.OwnSide)
            {
                mouth.OwnSide = side;
                Log.Write(side == null ? $"View: the player's ship is done with wormhole {id}." : $"View: the player's ship goes through wormhole {id}, hidden {(side.Value ? "before" : "behind")} it.");
            }
            Vector3D way = mouth.View.Backwards ? -mouth.View.Inwards : mouth.View.Inwards;
            (double deep, double wide, double theirs) = mouth.View.Passing ? _who.Room(id, mouth.View.Stands, way, mouth.View.Radius,
                !comesOut && (mouth.View.Kind != MouthKind.Exit || mouth.View.Backwards), eye, mouth.View.Aboard, now) : default;
            // Rock behind it isn't in there either: the opening shows its tunnel from where the rock begins, and the sky is drawn over a ship
            // only as far as that. For those aboard it is gone altogether once the opening is all they see.
            (RockFace ahead, RockFace back) = _probe.Behind(id, mouth.View.Stands, mouth.View.Inwards, mouth.View.Radius, now);
            mouth.View.Rock = (ahead.Told, back.Told);
            // (With the eyes in the tunnel there is no rock at all, beside the way either: nothing for the view to stop at.)
            if (mouth.View.Aboard && (frame.Hidden == id || (ahead.Clear ?? back.Clear) != null))
                Rocks.GoThrough();
            if (ServerRules.Untouched && mouth.View.Aboard && TransitLanes.LaneAt(eye) < 0 && (frame.Hidden == id || RockFace.OutOfSight(eye - mouth.View.Stands, way, mouth.View.Radius, mouth.Cycle.Stage(now - mouth.OpenedAt))))
            {
                _rocks.Hide(id, mouth.View.Stands, way, frame.Hidden == id ? Math.Max(mouth.View.Radius, _ride?.Wide ?? 0) : mouth.View.Radius, now);
                // With the eyes in the tunnel, everything else on its side goes too: nothing of it could be seen but behind the walls.
                // (Not with plain discs: that tunnel is see-through, and has no mask to lose.)
                if (frame.Hidden == id && _ride is { InTunnel: true } && _benchmark?.Hiding != true && !FieldMaterial.Plain(_effects.Current))
                {
                    Vector3D tunnelSide = Vector3D.Dot(eye - mouth.View.Stands, way) >= 0 ? way : -way;
                    _farSide.Hide(id, mouth.View.Stands, tunnelSide, Math.Max(mouth.View.Radius, _ride.Wide), eye, s => _places.Moves(s.Entity) || _who.GoesThrough(id, s) || _own.Contains(s.Entity) || _own.Contains(s.Top), now);
                }
            }
            else if (mouth.View.Passing && (mouth.View.Backwards ? back : ahead).Closed is { } closed)
                deep = Math.Min(deep, closed);
            mouth.View.Room = (deep, wide);
            if (mouth.View.Passing && _benchmark?.Hiding != true && !FieldMaterial.Plain(_effects.Current))
                GoesWithShip(id, mouth, way, theirs, eye, frame.Hidden == id, now);
            Trace(now, id, mouth, eye);
            mouth.View.Move(frame.Moved is { } moved && moved.Id == id ? (moved.Centre, moved.Scale) : null);
            // While the player rides, the trip's mouths hum from where their ends are drawn in the lane (RideView.HeardAt), and every hum is
            // placed against the view as drawn: so none stops dead or starts from nothing on the frames the ship is moved.
            if (mouth.Hum != null)
                mouth.Hum.Place = _ride == null ? mouth.View.Centre : _sounds.AgainstView(_ride.HeardAt(id) ?? mouth.View.Centre, eye);
        });
        _who.Settle(id => _mouths.TryGetValue(id, out ShownMouth? m) && m.View.Passing);
        _probe.Settle(_mouths.ContainsKey);
        _laneSight.Tick(eye, now);
        Markers.ViewIn(TransitLanes.LaneAt(eye));
        _unseen.Settle();
        _farSide.Settle();
        _passingEffects.Settle(_unseen.Out);
        _passingGlass.Settle(eye, now);
        _passingLights.Settle(now);
        _passingHull.Settle(now);
        _ride?.Remask(_farSide.AllClear);
        _inside = TransitLanes.LaneAt(eye) < 0 && frame.Hidden is { } inside && _mouths.ContainsKey(inside) ? inside : null;
        if (TransitLanes.LaneAt(eye) is >= 0 and var viewLane)
            // (Already from a moment before they come out: not for a single frame may they stand in rock out there as something solid.
            // And in a lane rock reaches into, all the way: the server lets the ship through it, LaneCheck.)
            _ownPassage.Tick(ServerRules.Untouched && _ride is { Emerging: true } ? _ride.ExitMouth : _laneSight.RockInLane ? TransitLanes.PassageOf(viewLane) : null, 0, _followed, now);
        else if (ServerRules.Untouched && _mouths.FirstOrDefault(m => GoesThrough(m.Key, now)) is { Value.View: { } through } own) // (not for those who are only drawn behind it still)
            _ownPassage.Tick(own.Key, Vector3D.Dot(eye - through.Stands, through.Backwards ? -through.Inwards : through.Inwards), _followed, now);
        else
            _ownPassage.Tick(null, 0, _followed, now);
        DockedReplica.View(_session, _ride == null && _ownExit < 0 && frame.Hidden == null && !_ownPassage.Active);
        _bodyWatch.Tick(_followed, now);
        _dockWatch.Tick(_followed, _ride != null, now);
        if (frame.Crossed || frame.Cut)
        {
            _sounds.Play("pass", null, 0.9f * _effects.Current.Volume);
            _screen.Cross(frame.Cut);
            _jolt = !frame.Cut;
        }
    }

    /// <summary>
    /// What the shroud can't cover goes in with the ship as well: what burns on it (flames, fire, smoke), which the game draws as
    /// see-through things, its lamps with their glare, and its windows and the visors of those aboard. And the parts of it that have gone
    /// in whole aren't drawn at all, so that the shroud has only the rest to cover.
    /// </summary>
    /// <param name="way">From the opening to where the ship is hidden.</param>
    /// <param name="theirs">How far in there all there is belongs to those who go through, in radii (<see cref="WhoPasses.Room"/>).</param>
    /// <param name="inside">The player's eyes are in its tunnel, where nothing of the ship is hidden.</param>
    private void GoesWithShip(long id, ShownMouth mouth, Vector3D way, double theirs, Vector3D eye, bool inside, double now)
    {
        MouthView view = mouth.View;
        if (!inside) // (wherever the shroud is drawn)
        {
            (double Deep, double Wide) room = view.Room.Deep > 0 ? (theirs, view.Room.Wide) : default;
            _passingEffects.Passes(view.Stands, way, view.Radius, room, eye, _who.Passers(id)); // (flames reach in before the ship does)
            if (Hooks.Flicker?.On == true) // (what sends them their light)
                _passingLights.Passes(view.Stands, way, view.Radius, room, eye, _who.Within(id), now);
            if (Hooks.HullGoesIn?.On == true)
                _passingHull.Passes(view.Stands, way, view.Radius, eye, _who.Within(id), now);
        }
        // The glass is told of the opening all the while, and whose eyes look at it: then nothing is told anew on the very frame the
        // player's own view passes the opening, when any hitch would be felt.
        bool before = Vector3D.Dot(eye - view.Stands, way) <= 0;
        _passingGlass.Passes(GlassCut.Of(view.Stands, way, view.Radius, mouth.Cycle.Stage(now - mouth.OpenedAt), mouth.Cycle.Seed, theirs, inside || view.Aboard && before), _who.Passers(id), now);
    }

    private bool _markersAway;

    /// <summary>The markers on the screen go while the player is inside a wormhole and come back as they leave it (<see cref="Markers"/>); the log says when, and why.</summary>
    private void MarkersAway(bool away, Vector3D eye)
    {
        Markers.Tell(away);
        if (away == _markersAway)
            return;
        _markersAway = away;
        bool viewIn = _ride?.InTunnel == true || TransitLanes.LaneAt(eye) >= 0;
        Log.Write(away ? $"Markers: fading out, {(viewIn ? "the view" : "the player's own place, ahead of the view,")} is through the horizon."
            : !_effects.Current.HideMarkers ? "Markers: back, HideMarkers is off."
            : _ride == null || !viewIn ? "Markers: fading back in, the view is out of the wormhole."
            : "Markers: fading back in, the player's own place is through the exit ahead of the view.");
    }

    /// <summary>
    /// Makes one of everything now, not at the first wormhole: the game compiles a shader, which can take a while the first time, once
    /// something is made of its material, seen or not. The opening first: it is what is seen first.
    /// </summary>
    private void Warm()
    {
        (WarmMouth? mouth, WarmTunnels? tunnels) = (_warmMouth, _warm);
        (_warmMouth, _warm) = (null, null);
        try
        {
            _warmMouth = new WarmMouth(_effects.Current);
            _warm = new WarmTunnels(_effects.Current);
        }
        catch (Exception ex)
        {
            Log.Write($"The wormhole graphics couldn't be made ready ahead of time (the first wormhole may show late): {ex}");
        }
        mouth?.Dispose(); // (only now: the game lets go of what nothing is made of any more)
        tunnels?.Dispose();
    }

    /// <summary>Settings changed: everything drawn is made again with them.</summary>
    private void Rebuild()
    {
        var mouths = _known.Values.ToList();
        foreach (ShownMouth mouth in _mouths.Values)
        {
            mouth.Hum?.FadeOut(0.2f);
            mouth.View.Dispose();
        }
        _mouths.Clear();
        _mouthMaterials?.Dispose();
        _mouthMaterials = null;
        _tunnelLight?.Dispose();
        _tunnelLight = null;
        FieldMaterial? old = _tunnelMaterial, oldDark = _darkMaterial;
        _tunnelMaterial = _darkMaterial = null;
        _bolts?.Dispose();
        _streamers?.Dispose();
        _streamers = null;
        _bolts = null;
        Warm();
        foreach ((MouthNews news, double openedAt) in mouths)
            Show(news, openedAt);
        if (_ride != null)
        {
            _tunnelMaterial = FieldMaterial.Tunnel(_effects.Current);
            _darkMaterial = FieldMaterial.Tunnel(_effects.Current, dark: true);
            _ride.Use(_tunnelMaterial, _darkMaterial);
        }
        old?.Dispose();
        oldDark?.Dispose();
    }

    /// <summary>The tunnel's materials made again with the settings now, the ride's too; nothing else.</summary>
    private void RemakeTunnel()
    {
        FieldMaterial? old = _tunnelMaterial, oldDark = _darkMaterial;
        _tunnelMaterial = _darkMaterial = null;
        if (_ride != null)
        {
            _tunnelMaterial = FieldMaterial.Tunnel(_effects.Current);
            _darkMaterial = FieldMaterial.Tunnel(_effects.Current, dark: true);
            _ride.Use(_tunnelMaterial, _darkMaterial);
        }
        old?.Dispose();
        oldDark?.Dispose();
    }

    /// <summary>After a failed frame: the ship lights and the game's sound go back as they are.</summary>
    private void LetGo()
    {
        // Each on its own: one that fails must not keep the others from going back.
        void Back(Action work)
        {
            try
            {
                work();
            }
            catch (Exception)
            {
                // (tried again next failed frame)
            }
        }
        Back(_shipLights.Restore);
        Back(() => _sounds.Dip(1f));
        Back(() => _tone?.Tick(show: false, hold: false));     // the eye: no longer held, nor darkened
        Back(() => _tunnelLight?.Hide());                      // the sun and sky as they were
        Back(() => Markers.Tell(false));                       // the markers back
        Back(_places.LetGo);                                   // everybody drawn where they are
        Back(() => { _unseen.Settle(); _passingEffects.Settle(_unseen.Out); }); // nothing left out of the picture
        Back(() => _passingHull.Settle(_now));                 // nor any part of a ship
        Back(() => _passingGlass.Settle(default, _now));       // nor any of its glass
        Back(_screen.Dispose);                                 // the field of view, if it is still ours
    }

    /// <summary>
    /// How many stops darker the world is drawn: by the mouth whose light-drawing reaches the player most, by where they are (their seat
    /// or their body), never in the tunnel. Exits pour light out rather than draw it in: only entrances and gates darken.
    /// </summary>
    private float Darken(double now, Vector3D eye)
    {
        EffectSettings settings = _effects.Current;
        float target = DarkenTarget(now, eye, settings);
        // Never a jump: it eases in and out, also as the ride takes over just before the nose is in.
        double dt = Math.Clamp(now - _darkAt, 0, 0.25);
        _darkAt = now;
        _darkNow = (float)Darkening.Ease(_darkNow, target, ref _darkSpeed, dt);
        // (For the log: does the game take it? 0.8.21 was tested with no change seen.)
        if (_darkNow > 0.05f && now - _darkToldAt > 2 && Math.Abs(_darkNow - _darkTold) > 0.25f)
        {
            (_darkToldAt, _darkTold) = (now, _darkNow);
            Log.Write($"View: the world is drawn {_darkNow:0.00} stops darker near a wormhole (wanted {target:0.00}): {_tone?.Said}.");
        }
        return _darkNow;
    }

    // The game's own metal: a hull under strain, scraping and knocking (Content: the sounds of damage and of metal hitting metal).
    private static readonly string[] Strains =
        ["event:/SFX/Explosions/DamageIncrementalMetal", "event:/SFX/Impacts/ImpactMetalMetalSide", "event:/SFX/Impacts/ImpactMetalMetal"];
    private readonly Random _chance = new();
    private double _strainAt = double.NegativeInfinity;

    /// <summary>
    /// A light bump in the tunnel: now and then the ship's lights stutter with it (LightFlicker), and less often its hull groans
    /// (HullStrain), never more than every 12 seconds. Not every bump: it would soon be a beat.
    /// </summary>
    private void Bumped(double now, Vector3D eye)
    {
        EffectSettings settings = _effects.Current;
        if (settings.LightFlicker && Hooks.Flicker?.On == true && _chance.NextDouble() < 0.25)
            _shipLights.Stutter(eye, now);
        if (settings.HullStrain && settings.Volume > 0 && now - _strainAt > 12 && _chance.NextDouble() < 0.3)
        {
            _strainAt = now;
            _sounds.Play(Strains[_chance.Next(Strains.Length)], null, (float)(0.30 + 0.25 * _chance.NextDouble()) * settings.Volume); // (at the ears: the ship flies on)
        }
    }

    private float _darkNow;
    private double _darkSpeed;
    private double _darkAt, _darkToldAt = double.NegativeInfinity;
    private float _darkTold; // (said again only when it changed: a player parked by a gate would fill the log)

    private float DarkenTarget(double now, Vector3D eye, EffectSettings settings)
    {
        if (!settings.DarkenNear || _ride is { InTunnel: true } || TransitLanes.LaneAt(eye) >= 0)
            return 0f;
        Vector3D at = _ownPlace.Find() ?? eye;
        double share = 0;
        foreach (ShownMouth mouth in _mouths.Values)
        {
            if (mouth.Lingering || mouth.View.Kind == MouthKind.Exit)
                continue;
            double age = now - mouth.OpenedAt;
            double fromHorizon = (at - mouth.View.Centre).Length() - mouth.View.Radius;
            share = Math.Max(share, Darkening.Share(fromHorizon, mouth.View.Radius, settings.DarkenFrom, settings.DarkenMost, mouth.Cycle.Aperture(age)));
        }
        return (float)Darkening.Stops(share);
    }

    private const double HushReach = 2000; // m past a mouth's radius that its hush is heard

    /// <summary>How far through the tear a mouth is (0..1): from a moment before it rips until it has opened. Null outside that.</summary>
    private static double? Tear(double age, MouthCycle cycle)
    {
        double from = cycle.TearsAt - 1.2, until = cycle.OpeningSeconds;
        return age > from && age < until && until > from ? (age - from) / (until - from) : null;
    }

    /// <summary>
    /// The hush before it tears open, by the time to the tear (negative before it): the other sounds sink over half a second, hold
    /// down, and are back in full the moment its crack (the horn, which plays in the same sound group) breaks it.
    /// </summary>
    private static float Hush(double sinceTear) => sinceTear switch
    {
        < -0.75 => 1f,
        < -0.25 => (float)(1 - 0.85 * (sinceTear + 0.75) / 0.5),
        < -0.08 => 0.15f,
        < 0 => (float)(0.15 + 0.85 * (sinceTear + 0.08) / 0.08),
        _ => 1f,
    };

    private static bool Crossed(double age, double seconds, double moment) => age >= moment && age - seconds < moment;

    private static float Reach(double radius) => (float)Math.Clamp(radius * 25, 1500, 6000);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        DockedReplica.Stop(_session);
        // First what the rest of the game would go on living with: its sun, its exposure, the player's view. And each on its own:
        // one that fails as the world comes down must not keep the others from being let go.
        Release("the sun", _tunnelLight);
        Release("the exposure", _tone);
        Release("the view", _screen);
        Release("the ship lights", _shipLights);
        Release("the lights of the drives", _driveLights);
        Release("the ways shown", _ways);
        Release("the signatures shown", _signatures);
        Release("the warning of a back", _backWarning);
        Release("the flames and smoke of those who pass", _passingEffects);
        Release("the glass of those who pass", _passingGlass);
        Release("the hulls of those who pass", _passingHull);
        Release("the ships that fly on", _fliesOn);
        Release("what was out of the picture", _unseen);
        Release("the benchmark", _benchmark);
        Release("the tunnel's detail", _detail);
        HalfShading.Wanted = false;
        Release("the ride", _ride);
        Release("the opening kept ready", _warmMouth);
        Release("the tunnel kept ready", _warm);
        Release("the far end", _ahead?.Place);
        foreach (ShownMouth mouth in _mouths.Values)
            Release("a mouth", mouth.View);
        _mouths.Clear();
        Release("the mouths' materials", _mouthMaterials);
        Release("the tunnel's material", _tunnelMaterial);
        Release("the dark tunnel's material", _darkMaterial);
        Release("the bolts", _bolts);
        Release("the streamers", _streamers);
        _streamers = null;
        Release("the sounds", _sounds);
    }

    private static void Release(string what, IDisposable? thing)
    {
        try
        {
            thing?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Write($"{char.ToUpperInvariant(what[0])}{what[1..]} couldn't be put away: {ex.Message}");
        }
    }
}
