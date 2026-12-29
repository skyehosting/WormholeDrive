using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Tells the ship that goes through an opening from whoever else is about on its far side. From outside only the ship is
/// hidden there; those who look in through the opening see only the ship, and nothing of who merely stands behind it: they
/// aren't in there. A station never goes through anything: it is left to the rock's rules (<see cref="Rocks"/>, <see cref="RockProbe"/>).
/// Another ship, or someone else, goes through only if they really fly through the opening (<see cref="Passer"/>).
/// </summary>
internal sealed class WhoPasses(Session session, Solids solids, Unseen unseen, DrawnPlaces places)
{
    private const double Deepest = 8, Widest = 1.2; // radii, as the shroud's box (FieldMesh.Shroud)

    /// <summary>Someone met at a mouth while a ship passes it, and how they have moved since.</summary>
    private sealed class Met(bool behindAtFirst, double along, double now)
    {
        private const double Every = 0.5; // seconds: how fast it goes is worked out over this long, so that a frame the game didn't move it in doesn't count
        private double _along = along, _at = now;
        private double? _speed;

        /// <summary>It was wholly behind the opening already when it was first met.</summary>
        public bool BehindAtFirst => behindAtFirst;
        /// <summary>It has been seen flying through, and stays in there for as long as the passing lasts.</summary>
        public bool Moved { get; set; }

        /// <summary>How fast it has come through the opening lately, the way the ship goes, by where the game shows it; null until that is known.</summary>
        /// <param name="along">How far behind the opening it is now, in metres.</param>
        /// <param name="sign">1 where ships go in, -1 where they come out.</param>
        public double? Speed(double along, double now, double sign)
        {
            if (now - _at >= Every)
                (_speed, _along, _at) = ((along - _along) / (now - _at) * sign, along, now);
            return _speed;
        }
    }

    /// <summary>All that was met at each mouth since the passing began.</summary>
    private readonly Dictionary<long, Dictionary<Entity, Met>> _met = new();
    /// <summary>Who goes through each mouth, as of this frame, and who of them are in there by now, with some of them at least.</summary>
    private readonly Dictionary<long, HashSet<Entity>> _through = new(), _within = new();
    /// <summary>The way it was looked at, at each mouth: it goes in from the front or from behind, and what stands beyond is another each time.</summary>
    private readonly Dictionary<long, Vector3D> _ways = new();

    private readonly HashSet<DEntity> _flownThrough = new();

    /// <summary>Who merely stands behind the opening that the player's own ship goes through: it flies right through them, and the view from outside it is not to stop at them.</summary>
    public static IReadOnlySet<DEntity> FlownThrough { get; private set; } = new HashSet<DEntity>();

    /// <summary>The player's own ship and all that is joined to it, and the player: where it is they who go through, never taken for someone
    /// who only stands about. What of it has gone in is the shroud's to hide, bit by bit; it is never gone as a whole.</summary>
    public IReadOnlySet<Entity> Own { get; set; } = new HashSet<Entity>();

    /// <summary>How far into the mouth last asked about the player's own ship reaches, stern and bow, in metres; null if it isn't near. For the log.</summary>
    public (double Stern, double Bow)? OwnReach { get; private set; }

    /// <summary>Whether something goes through this mouth now, or sits in what does: it is seen in there, and in its tunnel.</summary>
    public bool GoesThrough(long mouth, Solid thing) => _through.TryGetValue(mouth, out HashSet<Entity>? through) && (through.Contains(thing.Entity) || through.Contains(thing.Top));

    /// <param name="way">From the opening to where the ship is hidden.</param>
    /// <param name="enters">It goes in here. (At an exit the ship itself is suddenly there, behind the opening.)</param>
    /// <returns>
    /// How deep and how wide the hidden room has to be, in radii; nothing of it while nobody is in there. And how far behind the opening
    /// all there is belongs to them, for what the shroud can't cover: as far as anyone is looked for (the shroud ends sooner, and a long
    /// ship doesn't stop there), but while anyone else is about there as well only as deep as they reach.
    /// </returns>
    public (double Deep, double Wide, double Theirs) Room(long mouth, Vector3D centre, Vector3D way, double radius, bool enters, Vector3D eye, bool aboard, double now)
    {
        bool begins = !_met.TryGetValue(mouth, out Dictionary<Entity, Met>? met) || _ways.TryGetValue(mouth, out Vector3D was) && Vector3D.Dot(was, way) < 0;
        _ways[mouth] = way;
        if (begins)
            _met[mouth] = met = new Dictionary<Entity, Met>();
        HashSet<Entity> through = _through[mouth] = new HashSet<Entity>(), within = _within[mouth] = new HashSet<Entity>();
        var behind = new List<(Entity Who, bool Goes, bool Own, double Low, double High, double Side, Vector3D Middle)>();
        double deep = 0, wide = 0, about = Math.Sqrt(144 * radius * radius + 1e6);
        OwnReach = null;
        // (Ships before people: those who sit in a ship go through with it.)
        foreach (Entity e in session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>()))
        {
            // (All of this by where they are seen: one that the server has taken out of here may be drawn flying on.)
            if (e.Gone() || !places.Of(e, out WorldTransform at) || (at.Position - centre).Length() > about)
                continue;
            bool own = Own.Contains(e);
            (double low, double high, double side, Vector3D middle) = Span(e, at, centre, way);
            if (!own && e.TryGet<CubeGridComponent>() != null && solids.IsStation(e, now))
            {
                // (Nor is it in the way of the view from outside the player's own ship: the ship goes right through it.)
                if (aboard && low > 0)
                    _flownThrough.Add(e.DEntity);
                continue;
            }
            if (own)
                OwnReach = OwnReach is { } r ? (Math.Min(r.Stern, low), Math.Max(r.Bow, high)) : (low, high);
            double along = Vector3D.Dot(middle - centre, way);
            if (!met!.TryGetValue(e, out Met? seen))
                met[e] = seen = new Met(low > 0 && (begins || enters), along, now);
            double? speed = Speed(seen, e, way, enters, along, now);
            if (speed >= Passer.Moving)
                seen.Moved = true;
            PassRole role = places.Moves(e) ? PassRole.Through : Passer.Of(false, own, aboard, Carrier(e) is { } carrier && through.Contains(carrier), seen.BehindAtFirst, speed, seen.Moved);
            if (high > 0.5)
                behind.Add((e, role == PassRole.Through && side < 1.6 * radius, own, low, high, side, middle));
            if (role == PassRole.Stands)
            {
                if (aboard)
                    _flownThrough.Add(e.DEntity);
                if (!own && Behind.SeenThrough(eye - centre, middle - centre, way, radius, aboard))
                    unseen.Hide(e);
                continue;
            }
            through.Add(e);
        }
        // From the opening on: a ship is never further in than the shroud reaches, but what is joined to the far end of a long one is, and
        // so are those who sit there. (Whoever flies about by themselves that far off isn't in there, whichever way they came.)
        bool others = false;
        foreach (var it in behind.OrderBy(i => i.Low))
        {
            bool flies = places.Moves(it.Who); // (one that flies on may be further in than the shroud reaches)
            if (!it.Goes || it.Low >= Math.Max(Deepest, deep + 1) * radius && !flies)
            {
                // (Not for one who is only off to the side. No corner of a box is further from its middle than the root says.)
                double off = (it.Middle - centre - way * Vector3D.Dot(it.Middle - centre, way)).Length();
                others |= off - Math.Sqrt(Math.Max(0, it.Side * it.Side - off * off)) < Widest * radius;
                continue;
            }
            within.Add(it.Who);
            // All of it is in there: nobody outside sees it at all, from either side, but through the opening. (While part of it is
            // still, or already, out, the shroud hides the rest. And one that flies on is never seen past the opening's edge from before it.)
            if ((!aboard || flies && Vector3D.Dot(eye - centre, way) < 0) && !it.Own && it.Low > 0 && !Behind.SeenThrough(eye - centre, it.Middle - centre, way, 1.2 * radius + (it.High - it.Low) / 2, false))
                unseen.Hide(it.Who);
            (deep, wide) = (Math.Max(deep, it.High / radius), Math.Max(wide, it.Side / radius));
        }
        deep += deep > 0 ? 0.06 : 0;
        return (Math.Min(Deepest, deep), Math.Min(Widest, wide + 0.04), others ? deep : about / radius);
    }

    /// <summary>Who goes through a mouth this frame: all that was met there but what merely stands behind it. After <see cref="Room"/> for it.</summary>
    public IEnumerable<Entity> Passers(long mouth) => Of(_through, mouth);

    /// <summary>Those of them who are in there by now, with some of them at least. The others may still be a kilometre off.</summary>
    public IEnumerable<Entity> Within(long mouth) => Of(_within, mouth);

    private static IEnumerable<Entity> Of(Dictionary<long, HashSet<Entity>> all, long mouth) => all.TryGetValue(mouth, out HashSet<Entity>? them) ? them.Where(e => !e.Gone()) : [];

    /// <summary>Once a frame, after every mouth: forgets mouths nobody passes any more.</summary>
    public void Settle(Func<long, bool> passing)
    {
        foreach (long id in _met.Keys.Where(id => !passing(id)).ToList())
        {
            _met.Remove(id);
            _ways.Remove(id);
        }
        foreach (long id in _through.Keys.Where(id => !passing(id)).ToList())
        {
            _through.Remove(id);
            _within.Remove(id);
        }
        if (_flownThrough.Count + FlownThrough.Count > 0)
            FlownThrough = _flownThrough.ToHashSet();
        _flownThrough.Clear();
    }

    /// <summary>
    /// How fast it moves through the opening the way the ship goes, in m/s: by where the game shows it, which every player's game
    /// knows, and by its own speed where that says more. Null until that is known: then it is taken to go through, as it always was.
    /// </summary>
    private static double? Speed(Met seen, Entity e, Vector3D way, bool enters, double along, double now)
    {
        double sign = enters ? 1 : -1;
        double? shown = seen.Speed(along, now, sign);
        double? own = e.Data.TryGet<RigidBodyData>(out RigidBodyData moves) ? Vector3D.Dot((Vector3D)moves.LinearVelocity, way) * sign : null;
        // (A ship somebody else steers may have no speed of its own in this game, only its place: its speed alone is never enough to stand still.)
        return shown is { } s ? Math.Max(s, own ?? double.NegativeInfinity) : own >= Passer.Moving ? own : null;
    }

    /// <summary>The ship someone sits in, if they do.</summary>
    private static Entity? Carrier(Entity e)
    {
        if (e.TryGet<CharacterComponent>() == null)
            return null;
        Entity top = e.GetTopLevelParent();
        return top == e ? null : top;
    }

    private static (double Low, double High, double Side, Vector3D Middle) Span(Entity e, in WorldTransform at, Vector3D centre, Vector3D way)
    {
        BoundingBox box = e.Data.TryGet<BoundingBoxData>(out var data) && data.BoundingBox.IsValid ? data.BoundingBox : BoundingBox.CreateFromHalfExtent(Vector3.Zero, 1f);
        Span<Vector3> corners = stackalloc Vector3[8];
        box.GetCorners(corners);
        double low = double.MaxValue, high = double.MinValue, side = 0;
        foreach (Vector3 corner in corners)
        {
            Vector3D from = at.Position + Vector3D.Transform((Vector3D)corner, at.Orientation) - centre;
            double along = Vector3D.Dot(from, way);
            (low, high, side) = (Math.Min(low, along), Math.Max(high, along), Math.Max(side, (from - way * along).Length()));
        }
        return (low, high, side, at.Position + Vector3D.Transform((Vector3D)box.Center, at.Orientation));
    }
}
