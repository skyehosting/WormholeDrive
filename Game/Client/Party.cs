using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Those who go through a wormhole as one, in this player's game: a ship with all that is joined to it, its wheels, everybody aboard and what
/// stands loose in it, just as the server takes it (Server/Travellers.cs); or somebody on their own. Found by <see cref="ShipsAbout"/>.
/// </summary>
/// <param name="main">What it goes by: its biggest grid, or the person.</param>
internal sealed class Party(Entity main)
{
    private Entity _main = main;
    private readonly Dictionary<Entity, Vector3D> _others = []; // its other grids, and where they have the spot it is told by
    private const double Every = 0.5; // seconds: how fast it goes by its places is worked out over so long (as WhoPasses)

    private Vector3D? _middle; // seen from the main grid, in its own directions
    private double _half = 1, _wide = 1;
    private Vector3D _from, _moves;
    private double _fromAt = double.NaN;

    public Entity Main => _main;
    /// <summary>All of it that has a picture of its own.</summary>
    public HashSet<Entity> Parts { get; } = [];
    public List<Entity> Grids { get; } = [];
    public string Name => Grids.Count == 0 ? "somebody" : $"a ship {2 * _half:0} m long";

    public void Add(Entity part, bool grid)
    {
        if (Parts.Add(part) && grid)
            Grids.Add(part);
    }

    /// <summary>
    /// Whether it is still about. Once what it goes by is gone, merged into another of its grids or shot to pieces, it goes by the biggest that is left, and is told by the same spot
    /// as before: a picture of it stays where it was.
    /// </summary>
    public bool Lives()
    {
        if (!_main.Gone())
            return true;
        Entity? next = Grids.Where(g => !g.Gone() && _others.ContainsKey(g)).MaxBy(ShipsAbout.Volume);
        if (next == null)
            return false;
        (_main, _middle) = (next, _others[next]);
        return true;
    }

    public void Forget(Func<Entity, bool> gone)
    {
        Parts.RemoveWhere(e => gone(e));
        Grids.RemoveAll(e => gone(e));
    }

    /// <summary>
    /// How long and how wide it is along the way it goes. The spot it is told by stays the same for good, whatever docks to it or comes off:
    /// else its picture would jump with that.
    /// </summary>
    public void Measure(Vector3D way)
    {
        if (_main.Gone())
            return;
        WorldTransform home = _main.Data.GetWorldTransform();
        if (_middle == null)
        {
            Quaternion back = Quaternion.Inverse(home.Orientation);
            BoundingBoxD all = BoundingBoxD.CreateInvalid();
            foreach (Vector3D corner in Corners())
                all.Include(Vector3D.Transform(corner - home.Position, back));
            _middle = all.Center;
        }
        Vector3D middle = home.Position + Vector3D.Transform(_middle.Value, home.Orientation);
        double half = 0, wide = 0;
        foreach (Vector3D corner in Corners())
        {
            double along = Vector3D.Dot(corner - middle, way);
            (half, wide) = (Math.Max(half, Math.Abs(along)), Math.Max(wide, (corner - middle - way * along).Length()));
        }
        (_half, _wide) = (half, wide);
        _others.Clear();
        foreach (Entity grid in Grids)
            if (grid != _main && !grid.Gone())
            {
                WorldTransform its = grid.Data.GetWorldTransform();
                _others[grid] = Vector3D.Transform(middle - its.Position, Quaternion.Inverse(its.Orientation));
            }
    }

    /// <summary>Where this game has it now and how fast it goes. Null once it is gone.</summary>
    public Sighted? Seen(double now)
    {
        if (_main.Gone() || _middle is not { } middle)
            return null;
        WorldTransform at = _main.Data.GetWorldTransform();
        Vector3D spot = at.Position + Vector3D.Transform(middle, at.Orientation);
        // (When that was, by the server's clock: NaN for one that this game moves itself.)
        double time = _main.Data.TryGet<EntityMotionState>(out EntityMotionState told) ? told.ServerTime.TotalSeconds : double.NaN;
        return new Sighted(spot, Speed(_main.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? (Vector3D)body.LinearVelocity : default, spot, now), time, _half, _wide) { Turn = at.Orientation };
    }

    /// <summary>Its own speed; or that of its places, for a ship somebody else steers may have no speed of its own in this game (WhoPasses.Speed).</summary>
    private Vector3D Speed(Vector3D own, Vector3D spot, double now)
    {
        if (!(now - _fromAt < Every))
        {
            Vector3D by = (spot - _from) / Math.Max(now - _fromAt, 0.01);
            if (by.LengthSquared() < 2_000 * 2_000) // (not when it was moved meanwhile)
                _moves = by;
            (_from, _fromAt) = (spot, now);
        }
        return own.LengthSquared() < 1 && _moves.LengthSquared() > 9 ? _moves : own;
    }

    /// <summary>The outlines of its grids, as they are now: to see who is aboard.</summary>
    public IReadOnlyList<Outline> Outlines() => Grids.Where(g => !g.Gone()).Select(Outline.Of).OfType<Outline>().ToList();

    private IEnumerable<Vector3D> Corners()
    {
        foreach (Entity e in Grids.Count == 0 ? [_main] : Grids)
        {
            if (e.Gone())
                continue;
            WorldTransform at = e.Data.GetWorldTransform();
            BoundingBox box = e.Data.TryGet<BoundingBoxData>(out BoundingBoxData data) && data.BoundingBox.IsValid ? data.BoundingBox : BoundingBox.CreateFromHalfExtent(Vector3.Zero, 1f);
            for (int i = 0; i < 8; i++)
                yield return at.Position + Vector3D.Transform(new Vector3D((i & 1) == 0 ? box.Min.X : box.Max.X, (i & 2) == 0 ? box.Min.Y : box.Max.Y, (i & 4) == 0 ? box.Min.Z : box.Max.Z), at.Orientation);
        }
    }
}

/// <summary>Something that may be aboard a ship: where it is and how fast it goes.</summary>
internal readonly record struct Loose(Vector3D At, Vector3 Speed)
{
    public static Loose Of(Entity e) => new(e.Data.GetWorldTransform().Position, e.Data.TryGet<RigidBodyData>(out RigidBodyData body) ? body.LinearVelocity : Vector3.Zero);
}

/// <summary>The outline of a grid, where it is and how fast it goes.</summary>
/// <param name="Reach">How far its furthest corner is from its root.</param>
internal sealed record Outline(WorldTransform At, Quaternion Back, BoundingBox Box, double Reach, Vector3 Speed)
{
    /// <summary>Null: it has none.</summary>
    public static Outline? Of(Entity grid)
    {
        if (!grid.Data.TryGet<BoundingBoxData>(out BoundingBoxData data) || !data.BoundingBox.IsValid)
            return null;
        WorldTransform at = grid.Data.GetWorldTransform();
        BoundingBox box = data.BoundingBox;
        return new Outline(at, Quaternion.Inverse(at.Orientation), box, new Vector3D(Math.Max(Math.Abs(box.Min.X), Math.Abs(box.Max.X)), Math.Max(Math.Abs(box.Min.Y), Math.Abs(box.Max.Y)), Math.Max(Math.Abs(box.Min.Z), Math.Abs(box.Max.Z))).Length(), Loose.Of(grid).Speed);
    }

    /// <summary>Whether something is within it, or no further off than <paramref name="room"/>, and goes along with it.</summary>
    public bool Holds(in Loose it, double room, double speed)
    {
        Vector3D by = it.At - At.Position;
        double reach = Reach + 2 * room;
        return by.LengthSquared() < reach * reach && (it.Speed - Speed).LengthSquared() <= speed * speed
            && new BoundingBoxD((Vector3D)Box.Min - new Vector3D(room), (Vector3D)Box.Max + new Vector3D(room)).Contains(Vector3D.Transform(by, Back));
    }
}
