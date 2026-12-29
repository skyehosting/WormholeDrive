using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.GameSystems.SpaceProbe;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Gets a far place ready for a ship: loads what is there (asteroids, stations) and finds a spot nearby where the ship fits
/// without touching anything. Like the game's fast travel. Checked each update; never waits.
/// </summary>
internal sealed class Landing : IDisposable
{
    private const double Patience = 12;

    private readonly Vector3D _wanted;
    private readonly double _startedAt;
    private Keen.VRage.Library.Threading.Task<IPreloadedSpace> _preload;
    private Keen.VRage.Library.Threading.Task<WorldTransform?> _search;
    private bool _searching;
    private IPreloadedSpace? _space;
    private readonly Session _session;
    private readonly OrientedBoundingBoxD _box;
    private readonly float _maxDistance;
    private readonly double _reach;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private bool _told;
    private long _loadedMs = -1, _searchFromMs = -1; // wall clock: when the area had loaded, when the room search began

    /// <summary>Where the ship can go: where it was wanted, moved as little as needed. Set once <see cref="Ready"/>.</summary>
    public Vector3D Spot { get; private set; }
    public bool Ready { get; private set; }
    /// <summary>It looked everywhere it was allowed to and found no place big enough.</summary>
    public bool NoRoom { get; private set; }

    /// <summary>It was loaded and looked at: what it says is so. Not where it only went without an answer after waiting long enough.</summary>
    public bool Answered { get; private set; }
    /// <summary>Set for a place that nobody has to go to: it is only looked at once it is loaded, and has so many seconds for that.</summary>
    public double? Sure { get; init; }

    public Landing(Session session, Vector3D centre, Quaternion orientation, Vector3D halfSize, float maxDistance, double now)
    {
        _session = session;
        _wanted = centre;
        Spot = centre;
        _startedAt = now;
        _maxDistance = maxDistance;
        // Its middle is measured from where the search starts, not from the middle of the world.
        _box = new OrientedBoundingBoxD(Vector3D.Zero, halfSize, orientation);
        try
        {
            _reach = halfSize.Length() + Math.Max(maxDistance, 300); // (what it flies into is there too, not only where it starts)
            // Low, never High: a High preload walks every voxel chunk in the box on this thread, which near a planet is millions
            // of chunks - tens of seconds of frozen server, or an out-of-memory on the client. Low streams the area without that walk.
            _preload = session.Get<ISpaceProbeSystem>().PreloadAsync(BoundingBoxD.CreateFromHalfExtent(centre, _reach), Precision.Low);
        }
        catch (Exception ex)
        {
            WormholeDrive.WormholePlugin.Say($"Preloading the far end failed, going without ({_reach / 1000:0.0} km box): {ex.Message}");
            _preload = default;
            if (maxDistance <= 0)
            {
                Ready = true; // only asked to load the place
                return;
            }
            try
            {
                StartSearch();
            }
            catch (Exception again)
            {
                Log.Write($"Looking for room at the far end failed too, using the planned spot: {again.Message}");
                Ready = true;
            }
        }
    }

    /// <summary>Moves things along. True once there is an answer, or after waiting long enough to go without one.</summary>
    /// <param name="search">False while the ship is still riding: only notes when the area has loaded. The room is looked
    /// for at the exit itself, so a ship parked there in the meantime is seen.</param>
    public bool Poll(double now, bool search = true)
    {
        if (Ready)
            return true;
        if (!search)
        {
            NoteLoaded();
            return false;
        }
        try
        {
            if (_maxDistance <= 0)
                return Ready = true; // only holding the area loaded
            if (!_searching && (_preload.IsCompleted || Sure == null && now - _startedAt > Patience / 2))
            {
                if (_preload.IsCompleted && _preload.TryGetResult(out IPreloadedSpace? space))
                    _space = space;
                StartSearch();
            }
            if (_searching && _search.IsCompleted)
            {
                if (_search.TryGetResult(out WorldTransform? found))
                {
                    if (found is { } spot)
                        Spot = spot.Position;
                    else
                        NoRoom = true;
                    Answered = _space != null;
                }
                Done();
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Looking for room at the far end failed, using the planned spot: {ex.Message}");
            Done();
        }
        if (!Ready && now - _startedAt > (Sure ?? Patience))
            Done();
        return Ready;
    }

    private void NoteLoaded()
    {
        try
        {
            if (_loadedMs < 0 && _preload.IsCompleted)
                _loadedMs = _clock.ElapsedMilliseconds;
        }
        catch (Exception)
        {
            // no preload to watch (it failed to start): nothing to note
        }
    }

    /// <summary>Marks the landing ready and reports, on the wall clock (a stalled frame hides it from game time), how long the
    /// area took to load and how long the room search took once the ship was at the exit.</summary>
    private void Done()
    {
        Ready = true;
        if (_told || _maxDistance <= 0)
            return;
        _told = true;
        NoteLoaded();
        string loaded = _loadedMs >= 0 ? $"area loaded in {_loadedMs} ms" : "area still loading";
        string room = _searchFromMs >= 0 ? $"room found {_clock.ElapsedMilliseconds - _searchFromMs} ms after the exit" : "no room search";
        WormholeDrive.WormholePlugin.Say($"Far end ready: {loaded}, {room} (search {_maxDistance / 1000:0.00} km, {(NoRoom ? "no room" : "placed")}).");
    }

    public Vector3D Shift => Spot - _wanted;

    private void StartSearch()
    {
        NoteLoaded();
        _searchFromMs = _clock.ElapsedMilliseconds;
        _searching = true;
        _search = _session.Get<IFindFreeSpace>().TryProbeLargeScaleFreeSpace(_wanted, new FreeSpaceLargeScaleSearchInfo
        {
            BoundingBox = _box,
            MaxDistance = _maxDistance,
            // It takes a hundred steps at most: wide enough ones to get as far as it may look.
            MinStepDistance = MathF.Max(5f, _maxDistance / 90f),
        });
    }

    private static async void LetGoLater(Keen.VRage.Library.Threading.Task<IPreloadedSpace> loading)
    {
        try
        {
            (await loading).Dispose();
        }
        catch (Exception ex)
        {
            Log.Write($"Releasing the far end: {ex.Message}");
        }
    }

    /// <summary>Lets the far end unload again. Kept until the ship has arrived, so nothing vanishes under it.</summary>
    public void Dispose()
    {
        try
        {
            if (_space != null)
                _space.Dispose();
            else if (_preload.IsCompleted)
            {
                if (_preload.TryGetResult(out IPreloadedSpace? space))
                    space.Dispose();
            }
            else
                LetGoLater(_preload); // still loading: let go as soon as it is done, or it would stay loaded for good
        }
        catch (Exception ex)
        {
            Log.Write($"Releasing the far end: {ex.Message}");
        }
        _space = null;
    }
}
