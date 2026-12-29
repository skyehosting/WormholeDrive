using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using Keen.VRage.Physics.Data;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Ships on their way in. Once a ship's nose is through the opening the wormhole draws it in, so it can't stall there, and it
/// is taken into its lane only when its stern is out of sight in the mist inside: whoever watches sees it go in from nose to
/// tail. From a moment before its nose arrives everyone aboard is told, and their own
/// games show them the tunnel as their eyes pass into it.
/// </summary>
internal sealed class Boarding(Session session, Func<WormholeConfig> config, ServerNews news, Untouched untouched)
{
    private sealed record Boarder(Mouth Mouth, Travellers Group, double HalfLength, double Since)
    {
        /// <summary>How fast the wormhole has it going by now. Null until its nose is through.</summary>
        public double? Drawn { get; set; }
        public Dampeners? Dampers { get; set; }
        /// <summary>When it was cut in two. A few frames later the game has made two ships of it.</summary>
        public double? CutAt { get; set; }
        /// <summary>Who has come aboard since, and when that was last looked for.</summary>
        public HashSet<Entity> Joined { get; } = [];
        public double LookedAt { get; set; }
        /// <summary>When everyone was last told that it goes in.</summary>
        public double SaidAt { get; set; } = Since;
        /// <summary>Who was told that they are about to go in, and has to be told if they don't: their character may be dead by then, or off the ship.</summary>
        public List<ClientId> Told { get; init; } = [];
        /// <summary>The wormhole was shut down before it was through: it isn't taken in, and only looked after until it is clear of the opening.</summary>
        public bool NotTaken { get; set; }
        /// <summary>Every grid there was that isn't its own, just before.</summary>
        public HashSet<Entity> Others { get; set; } = [];
    }

    private const double PullHarder = 15; // m/s gained each second
    private const double Straighten = 1.5; // how soon, per second, it stops drifting sideways

    private const double Notice = 1.0, NoticeMetres = 25; // told this long, and at least this far, before the nose arrives
    private const double PassSeconds = 0.1; // it touches nothing from this long before its nose is there (not longer: a rover or someone on foot still needs the floor before it)
    private readonly List<Boarder> _going = new();
    private readonly Dictionary<(long, Entity), double> _askAgain = new();
    private const double FallsApart = 0.1; // seconds until the game has made two ships of one that was cut

    /// <summary>Says whether a ship is coming out of a mouth now, so that nobody can go in there meanwhile.</summary>
    public Func<Mouth, bool> ComingOut { get; set; } = _ => false;

    /// <summary>A ship is about to go in.</summary>
    public event Action<Mouth>? Begins;
    /// <summary>Its stern is through: take it in, with its dampeners, held since its nose was.</summary>
    public event Action<Mouth, Travellers, Dampeners?>? Through;
    /// <summary>The opening shut on it: this much of it is inside and goes on as a wreck.</summary>
    public event Action<Mouth, Travellers>? Torn;
    /// <summary>It can't go in, and why, told once for each approach.</summary>
    public event Action<Travellers, string>? Refused;

    /// <summary>A ship (or a person) is close to an opening it could go into. Called every frame for each.</summary>
    /// <param name="crossed">Its middle has just gone through: last call, however it came there.</param>
    public void Near(Mouth mouth, Entity body, double now, bool crossed)
    {
        if (mouth.Hole.End.Dropped || _going.Any(b => b.Mouth == mouth && b.Group.Members.Contains(body)))
            return; // (one that was shut down takes nobody, though its opening takes a while to fall shut)
        double towards = Towards(mouth, body);
        if (!crossed && (_askAgain.TryGetValue((mouth.Key, body), out double wait) && now < wait || towards <= 0.2
            || mouth.Door.Depth(body.Data.GetWorldTransform().Position) < -(towards * Notice + NoticeMetres + Extent(body))))
            return;
        _askAgain[(mouth.Key, body)] = now + 0.5;
        if (Travellers.IsCarried(session, body, mouth.Door.Axis))
            return; // the ship it is in decides, and takes it along
        Travellers group = Travellers.Gather(session, body, Besides(null));
        if (group.HasStatic || group.Root != body)
            return; // part of a station, a person aboard, or a docked craft: the leading ship decides
        // Two can't go through one opening against each other: whoever comes second is pushed aside.
        if (_going.Any(b => b.Mouth.Id == mouth.Id && b.Mouth != mouth) || (mouth.Dark || mouth.Kind == MouthKind.Gate) && ComingOut(mouth))
            return;
        ShipProfile ship = group.Measure(mouth.Door.Axis);
        // While it still tears open the ship has to fit it as it will be: where the edge meets the hull on the way, it blasts it (RingEdge).
        bool tearing = !mouth.Cycle.Formed(mouth.Age(now));
        double depth = mouth.Door.Depth(ship.Centre), off = Off(mouth, ship.Centre), open = tearing ? mouth.Cycle.Radius : Open(mouth, now);
        if (!crossed && (depth > 0 || off > mouth.Cycle.Radius))
            return; // already past it, or going by outside
        if (ship.Width / 2 + off > open * 1.1)
        {
            _askAgain[(mouth.Key, body)] = now + 4;
            if (crossed || depth + ship.HalfLength > -NoticeMetres)
                Refused?.Invoke(group, "Too wide to fit through, or too far off the middle.");
            return;
        }
        if (tearing && !crossed && off >= mouth.EdgeTowards(ship.Centre, now + -depth / Math.Max(towards, 1)))
        {
            _askAgain[(mouth.Key, body)] = now + 0.1;
            return; // it isn't open there yet when its middle gets to it: asked again as it tears on
        }
        var boarder = new Boarder(mouth, group, ship.HalfLength, now) { Told = [.. news.Players(group.People)] };
        _going.Add(boarder);
        Begins?.Invoke(mouth);
        news.ToPlayers(boarder.Told, new News { Boarding = new BoardingNews(mouth.Id, ship.HalfLength, On: true, mouth.Dark ? mouth.Door.Axis : null) });
        news.ToAll(new News { Passing = Entering(mouth) });
        if (mouth.Dark)
            news.ToPeople(group.People, new News { Notice = new Notice("Wormhole", "This is the wrong side of it. Turn away while you can.", Tone.Refused) });
    }

    /// <summary>For everyone's game: a ship is on its way in through this one.</summary>
    private static MouthPassing Entering(Mouth mouth) => new(mouth.Id, On: true, mouth.Dark);

    private void Remove(Boarder b)
    {
        _going.Remove(b);
        if (!_going.Any(o => o.Mouth == b.Mouth))
            news.ToAll(new News { Passing = new MouthPassing(b.Mouth.Id, On: false, b.Mouth.Dark) });
    }

    /// <summary>The wormhole takes hold: faster and faster along its axis until it goes as fast as the rules say, and straight.</summary>
    private static void Draw(Boarder b, double target, double seconds)
    {
        Vector3D axis = b.Mouth.Door.Axis, moves = b.Group.Velocity;
        double along = Vector3D.Dot(moves, axis);
        b.Dampers ??= Dampeners.Log(b.Group);
        b.Dampers.Hold(); // they would fight it
        double drawn = Math.Max(Math.Max(b.Drawn ?? 0, along), 0);
        b.Drawn = drawn >= target ? drawn : Math.Min(target, drawn + PullHarder * seconds);
        // (Someone on foot where there is gravity: no floor carries them in there, so the wormhole does.)
        double steady = b.Group.Root.Data.Has<CustomGravity>() ? 1 : Math.Min(1, Straighten * seconds);
        Vector3D more = axis * Math.Max(0, Math.Min(b.Drawn.Value, Math.Max(target, along)) - along) - (moves - axis * along) * steady;
        if (more.LengthSquared() > 1e-8)
            b.Group.Push((Vector3)more);
    }

    public void Tick(double now, double seconds)
    {
        double pull = config().PullSpeed;
        foreach (Boarder b in _going.ToList())
        {
            if (b.Mouth.Hole.End.Dropped && !b.NotTaken)
                Refuse(b);
            if (b.CutAt is { } cut)
            {
                LetThrough(b, now);
                if (now - cut >= FallsApart)
                    Part(b);
                continue;
            }
            if (b.NotTaken)
            {
                LookAfter(b, now);
                continue;
            }
            bool gone = !b.Group.Alive;
            ShipProfile ship = gone ? default : b.Group.Measure(b.Mouth.Door.Axis);
            double depth = gone ? 0 : b.Mouth.Door.Depth(ship.Centre);
            // If the rules say so it waits for whoever is on their way through it, unless its drive or its power is gone.
            double left1 = b.Mouth.Cycle.ClosesAt - b.Mouth.Age(now);
            if (config().WaitsForShips && !gone && b.Drawn != null && !b.Mouth.Hole.Closing && left1 is < 1 and > 0)
            {
                b.Mouth.Cycle.ClosesNowAt(b.Mouth.Age(now) + 2.5);
                news.ToAll(new News { Closing = new MouthClosing(b.Mouth.Id, b.Mouth.Cycle.ClosesAt) });
            }
            bool shut = !b.Mouth.Cycle.Admits(b.Mouth.Age(now), 0);
            // In once the stern is well through. One that has gone more than half way is never left sticking out of a closing hole.
            if (!gone && depth > 0 && (depth >= b.HalfLength + Doorway.Deep(b.Mouth.Cycle.Radius) || shut))
            {
                Remove(b);
                try
                {
                    Through?.Invoke(b.Mouth, b.Group, b.Dampers);
                }
                catch (Exception ex)
                {
                    // (Those behind it still go in, and this ship isn't left with its dampeners held.)
                    b.Dampers?.Release();
                    news.ToPlayers(b.Told, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) });
                    Log.Write($"A ship couldn't be taken into wormhole {b.Mouth.Hole.Id}: {ex}");
                }
                continue;
            }
            if (!gone && !shut && depth + b.HalfLength > -PassSeconds * b.Group.Speed)
                LetThrough(b, now, depth);
            if (!gone && !shut && pull > 0 && depth + b.HalfLength > 0)
                Draw(b, pull, seconds);
            bool left = depth < -(b.HalfLength + 2 * NoticeMetres + b.Group.Speed * Notice * 2) || Off(b.Mouth, gone ? b.Mouth.Door.Centre : ship.Centre) > b.Mouth.Cycle.Radius * 1.5
                || depth <= -b.HalfLength && now - b.Since > 20;
            if (gone || left || shut)
            {
                Remove(b);
                b.Dampers?.Release();
                news.ToPlayers(b.Told, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) });
            }
            else if (now - b.SaidAt > MouthPassing.Again) // (a long ship with nothing to pull it in)
            {
                b.SaidAt = now;
                news.ToAll(new News { Passing = Entering(b.Mouth) });
            }
        }
        foreach (var key in _askAgain.Where(p => p.Value < now - 10).Select(p => p.Key).ToList())
            _askAgain.Remove(key);
    }

    /// <summary>
    /// The wormhole was shut down with a ship half in it. It isn't taken: it is still really there, and flies on where it is, its pilot's
    /// own again. Until it is clear of the opening it goes on passing through what stands there, and the closing edge can cut it.
    /// </summary>
    private void Refuse(Boarder b)
    {
        b.NotTaken = true;
        b.Dampers?.Release();
        (b.Dampers, b.Drawn) = (null, null);
        news.ToPlayers(b.Told, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) }); // (else their own game would go on showing them the tunnel)
        if (b.Group.Alive && b.Mouth.Door.Depth(b.Group.Measure(b.Mouth.Door.Axis).Centre) + b.HalfLength > 0)
            news.ToPlayers(b.Told, new News { Notice = new Notice("Wormhole", b.Mouth.Hole.Collapsed ? ShutdownText.NotThroughCollapsed : ShutdownText.NotThrough, Tone.Refused) });
    }

    /// <summary>One that isn't taken any more, until it is clear of the opening, or that has shut.</summary>
    private void LookAfter(Boarder b, double now)
    {
        if (b.Group.Alive && b.Mouth.Cycle.PhaseAt(b.Mouth.Age(now)) != MouthPhase.Closed)
        {
            Vector3D middle = b.Group.Measure(b.Mouth.Door.Axis).Centre;
            double depth = b.Mouth.Door.Depth(middle);
            if (Math.Abs(depth) < b.HalfLength + 2 && Off(b.Mouth, middle) < b.Mouth.Cycle.Radius * 1.5)
            {
                LetThrough(b, now, depth);
                return;
            }
        }
        Remove(b);
    }

    /// <summary>For a moment longer it touches nothing there is, whatever stands behind the opening: it goes right through it.</summary>
    private void LetThrough(Boarder b, double now, double depth = double.PositiveInfinity)
    {
        if (!b.Group.Alive)
            return;
        if (!b.NotTaken && depth < b.HalfLength && now - b.LookedAt > 0.5 && b.Group.Grids.Any())
        {
            bool first = b.LookedAt == 0;
            b.LookedAt = now;
            // Whoever gets aboard on the way in as well, or they would fall through its deck; but nobody who floats about behind the
            // opening, and no station that it has caught hold of.
            Travellers aboard = Travellers.Gather(session, b.Group.Root, Besides(b.Group));
            if (!aboard.HasStatic && first)
            {
                // What only stood beside it as it was first seen coming, on a dock say, stays there.
                List<Entity> stay = b.Group.Members.Except(aboard.Members).ToList();
                b.Group.Leave(stay);
                IReadOnlyList<ClientId> stayed = news.Players(stay);
                b.Told.RemoveAll(stayed.Contains); // (told again should they get aboard after all)
                news.ToPlayers(stayed, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) });
            }
            if (!aboard.HasStatic)
            {
                b.Joined.UnionWith(aboard.Members.Where(e => b.Mouth.Door.Depth(e.Data.GetWorldTransform().Position) <= 0));
                // And whoever has got aboard since they were told is told now: else their own game shows them nothing of the way in,
                // takes the ship round them for one that has gone in, and cuts as it is moved.
                List<ClientId> late = news.Players(aboard.People).Except(b.Told).ToList();
                if (late.Count > 0)
                {
                    b.Told.AddRange(late);
                    news.ToPlayers(late, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: true, b.Mouth.Dark ? b.Mouth.Door.Axis : null) });
                }
            }
        }
        // And what falls off it as it is cut.
        if (b.CutAt != null)
            b.Joined.UnionWith(session.GetEntitiesOfType<CubeGridComponent>().Where(g => !b.Others.Contains(g) && !g.Gone()
                && (g.Data.GetWorldTransform().Position - b.Mouth.Door.Centre).Length() < 2 * b.HalfLength + Doorway.Deep(b.Mouth.Cycle.Radius)));
        untouched.Let(b.Mouth.Key, b.Group.Members.Concat(b.Joined), now);
    }

    /// <summary>The ships that are on their way in by themselves, with all who go with them: however near they come to this party, they are no cargo of its.</summary>
    public HashSet<Entity> Besides(Travellers? party) => _going.Where(b => b.Group != party && b.Group.Grids.Any()).SelectMany(b => b.Group.Members).Except(party?.Members ?? []).ToHashSet();

    /// <summary>Whether someone is on their way in through an opening now.</summary>
    public bool GoingIn(long mouth) => _going.Any(b => b.Mouth.Id == mouth);

    /// <summary>Whether someone is on their way into a wormhole now.</summary>
    public bool Any(Wormhole hole) => _going.Any(b => b.Mouth.Hole == hole);

    /// <summary>
    /// The dampeners held off now for ships being drawn in. They are in no lane yet, so a save notes these (<see cref="DampenerRestore"/>):
    /// the opening is not loaded again with the world, and the ship would drift on.
    /// </summary>
    public List<HeldOff> HeldOffNow() => _going.SelectMany(b => b.Dampers?.HeldNow() ?? []).ToList();

    /// <summary>A closing mouth is cutting through these grids: whose they are falls into two.</summary>
    public void Severing(Mouth mouth, IReadOnlyList<Entity> cut, double now)
    {
        foreach (Boarder b in _going.Where(b => b.Mouth.Id == mouth.Id && b.CutAt == null && b.Group.Members.Any(cut.Contains)))
        {
            b.CutAt = now;
            b.Others = session.GetEntitiesOfType<CubeGridComponent>().Where(g => !b.Group.Members.Contains(g)).ToHashSet();
        }
    }

    /// <summary>What is inside goes on into the tunnel; what is outside stays there, thrown back a little.</summary>
    private void Part(Boarder b)
    {
        Remove(b);
        b.Dampers?.Release();
        if (b.NotTaken)
        {
            // Nobody is taken in any more: both halves stay where they are.
            news.ToPlayers(b.Told, new News { Notice = new Notice("Wormhole", "The wormhole has shut on the ship.", Tone.Refused) });
            return;
        }
        Doorway door = b.Mouth.Door;
        double reach = 2 * b.HalfLength + Doorway.Deep(b.Mouth.Cycle.Radius) + 50;
        (double Depth, double Off, double Size) Seen(Entity e)
        {
            WorldTransform at = e.Data.GetWorldTransform();
            bool boxed = e.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid;
            Vector3D middle = boxed ? at.Position + Vector3D.Transform((Vector3D)box.BoundingBox.Center, at.Orientation) : at.Position;
            return (door.Depth(middle), Off(b.Mouth, middle), boxed ? box.BoundingBox.Volume() : 0);
        }
        var theirs = session.GetEntitiesOfType<CubeGridComponent>().Concat(b.Group.People)
            .Where(e => !e.Gone() && !b.Others.Contains(e) && !Travellers.IsStatic(e) && e.Data.TryGet<WorldTransform>(out _)).Distinct()
            .Select(e => (Entity: e, At: Seen(e))).Where(e => Math.Abs(e.At.Depth) < reach && e.At.Off < b.Mouth.Cycle.Radius * 1.5).ToList();
        // (The largest grid leads, people last.)
        var inside = theirs.Where(e => e.At.Depth > 0).OrderByDescending(e => e.Entity.TryGet<CubeGridComponent>() != null).ThenByDescending(e => e.At.Size).Select(e => e.Entity).ToList();
        var outside = theirs.Where(e => e.At.Depth <= 0).Select(e => e.Entity).ToList();
        Vector3D moves = b.Group.Velocity;
        foreach (Entity e in outside)
            if (!e.Data.Has<EntityParentData>() && e.Data.TryGet<RigidBodyData>(out RigidBodyData body))
                e.Data.TryWrite(new RigidBodyData((Vector3)(moves * 0.15 - door.Axis * 3), body.AngularVelocity + new Vector3(0.04f, 0.07f, 0.03f)));
        news.ToPeople(outside, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) });
        news.ToPeople(outside.Concat(inside), new News { Notice = new Notice("Wormhole", "The wormhole has shut on the ship.", Tone.Refused) });
        if (inside.Count > 0 && inside[0].TryGet<CubeGridComponent>() != null)
            Torn?.Invoke(b.Mouth, Travellers.Of(inside));
        else
            news.ToPeople(inside, new News { Boarding = new BoardingNews(b.Mouth.Id, b.HalfLength, On: false) });
    }

    /// <summary>How fast it goes towards the opening and through it, in m/s.</summary>
    private static double Towards(Mouth mouth, Entity body) =>
        body.Data.TryGet<RigidBodyData>(out RigidBodyData moves) ? Vector3D.Dot((Vector3D)moves.LinearVelocity, mouth.Door.Axis) : 0;

    private static double Extent(Entity body) => body.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? (box.BoundingBox.Max - box.BoundingBox.Min).Length() : 2;
    private static double Off(Mouth mouth, Vector3D at) => (at - mouth.Door.Centre - mouth.Door.Axis * mouth.Door.Depth(at)).Length();
    private static double Open(Mouth mouth, double now) => mouth.Cycle.Radius * mouth.Cycle.Aperture(mouth.Age(now));
}
