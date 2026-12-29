using System.Collections;
using System.Reflection;
using HarmonyLib;
using Keen.Game2.Client.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Model;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Armor.Systems;
using Keen.VRage.Library.Extensions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Data;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// What of a ship has gone into an opening whole, and is nowhere to be seen for this viewer, isn't drawn at all: block by block, and its
/// armour by the piece, as the game draws it (8 m to a side). The shroud hides all that has gone in, to the pixel, but by laying the sky
/// over it: the ship stands there still for whatever goes by the depth of the picture (the glare of the sun, and what players lay over
/// the finished picture themselves, with ReShade: reflections, bounced light, shade in the corners), and before a planet or a rock it
/// was a hole that showed the sky. What is only partly in, or partly seen through the opening, is left to the shroud.
/// Only on this player's screen, and only what is drawn: the renderer leaves it out as it does whatever is out of view.
/// </summary>
internal sealed class PassingHull(DrawnPlaces places) : IDisposable
{
    private const double LookEvery = 2;          // s between looks for what a ship is made of now; one ship in a frame
    private const double Spare = 1, Back = 0.3;  // metres out of sight it takes to go, and to stay so: it is drawn again before any of it shows
    private const double Bends = 0.5;            // metres dented armour may stand out from where it was
    private const double Slides = 2;             // metres a door or the like may move between two looks (however it is turned is allowed for)
    private const int AtOnce = 64;               // pieces that go in one frame: until then the shroud has them. All come back at once

    /// <summary>A part of a ship that is drawn by itself: where it is in the ship's own directions, and half of each edge of its box.</summary>
    private sealed class Piece(Func<bool> alive, Action<bool> show)
    {
        public Vector3D Middle { get; private set; }
        public double Reach { get; private set; }
        private Vector3D _x, _y, _z;
        /// <summary>It is left out of the picture now, and it is to be this frame.</summary>
        public bool Out { get; private set; }
        public bool Goes { get; set; }

        public void Stand(Vector3D middle, Vector3D x, Vector3D y, Vector3D z) =>
            (Middle, _x, _y, _z, Reach) = (middle, x, y, z, Math.Sqrt(x.LengthSquared() + y.LengthSquared() + z.LengthSquared()));

        public double Along(Vector3D way) => Math.Abs(Vector3D.Dot(_x, way)) + Math.Abs(Vector3D.Dot(_y, way)) + Math.Abs(Vector3D.Dot(_z, way));

        /// <summary>Tells the renderer, if it still has it.</summary>
        public void Leave(bool leave)
        {
            Out = leave;
            if (alive())
                show(!leave);
        }
    }

    private sealed class Hull
    {
        public double LookedAt { get; set; } = double.NegativeInfinity;
        public Dictionary<object, Piece> Pieces { get; set; } = new();
    }

    // The game keeps the pieces of a ship's armour by where they are, each in a record of its own.
    private static readonly FieldInfo? Records = AccessTools.Field(typeof(ArmorRenderComponent), "_sectorUpdateRecords");
    private static readonly FieldInfo? Sector = Records?.FieldType.GetGenericArguments() is [_, var record] ? AccessTools.Field(record, "RenderSector") : null;

    private readonly Dictionary<Entity, Hull> _hulls = new();
    private readonly HashSet<Entity> _passing = new();
    private readonly Dictionary<ResourceHandle, BoundingBox?> _boxes = new();
    private bool _looked; // over one of them this frame: a big ship takes a moment, and a convoy as many
    private bool _broken;
    private int _told;
    private double _toldAt = double.NegativeInfinity;

    /// <summary>For every mouth a ship goes through, each frame, wherever the shroud is drawn.</summary>
    /// <param name="way">From the opening to where the ship is hidden.</param>
    /// <param name="passers">Who is in there by now (<see cref="WhoPasses.Within"/>).</param>
    public void Passes(Vector3D centre, Vector3D way, double radius, Vector3D eye, IEnumerable<Entity> passers, double now)
    {
        if (_broken)
            return;
        try
        {
            foreach (Entity ship in passers)
            {
                if (ship.TryGet<CubeGridComponent>() is not { } grid || !places.Of(ship, out WorldTransform at))
                    continue;
                if (!_hulls.TryGetValue(ship, out Hull? hull))
                    _hulls[ship] = hull = new Hull();
                _passing.Add(ship);
                if (!_looked && now - hull.LookedAt > LookEvery)
                {
                    _looked = true;
                    hull.LookedAt = now;
                    Look(ship, hull);
                }
                // In the ship's own directions, in which none of its pieces ever moves.
                Quaternion back = Quaternion.Inverse(at.Orientation);
                Vector3D way1 = Vector3D.Transform(way, back), eye1 = Vector3D.Transform(eye - centre, back), ship1 = Vector3D.Transform(at.Position - centre, back);
                foreach (Piece piece in hull.Pieces.Values)
                    // (However far in: the shroud has an end, a long ship doesn't stop there, and these are its own.)
                    piece.Goes |= GoneIn.Wholly(eye1, ship1 + piece.Middle, piece.Along(way1), piece.Reach, way1, radius, double.PositiveInfinity, RockFace.Wide, piece.Out ? Back : Spare);
            }
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>Once a frame, after every mouth: leaves out what has gone in since, and has back what is to be seen again.</summary>
    public void Settle(double now)
    {
        if (_broken || _hulls.Count == 0)
            return;
        try
        {
            int left = AtOnce, gone = 0;
            foreach ((Entity ship, Hull hull) in _hulls.ToList())
            {
                foreach (Piece piece in hull.Pieces.Values)
                {
                    if (piece.Goes != piece.Out && (piece.Out || left-- > 0))
                        piece.Leave(piece.Goes);
                    gone += piece.Out ? 1 : 0;
                    piece.Goes = false;
                }
                if (!_passing.Contains(ship))
                    _hulls.Remove(ship);
            }
            Say(gone, now);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        finally
        {
            _passing.Clear();
            _looked = false;
        }
    }

    /// <summary>What the ship is made of now. What is out of the picture stays so, if it is still there.</summary>
    private void Look(Entity ship, Hull hull)
    {
        var armour = ship.TryGet<ArmorRenderComponent>();
        List<(object Where, ArmorRenderSector Sector)> sectors;
        try
        {
            sectors = armour == null ? [] : Sectors(armour);
        }
        catch (InvalidOperationException)
        {
            return; // (the game was just changing them: what was found last holds a while longer)
        }
        Dictionary<object, Piece> were = hull.Pieces, now = new();
        void Has(object what, Func<bool> alive, Action<bool> show, BoundingBox box, RelativeTransform at, bool moves)
        {
            if (!were.Remove(what, out Piece? piece))
                piece = new Piece(alive, show);
            Vector3D half = (Vector3D)(box.Max - box.Min) / 2, middle = (Vector3D)(box.Max + box.Min) / 2;
            if (moves)
                (half, middle) = (new Vector3D(middle.Length() + half.Length() + Slides), Vector3D.Zero);
            Vector3D Turned(Vector3D v) => Vector3D.Transform(v, at.Orientation);
            piece.Stand((Vector3D)at.Position + Turned(middle), Turned(new Vector3D(half.X, 0, 0)), Turned(new Vector3D(0, half.Y, 0)), Turned(new Vector3D(0, 0, half.Z)));
            now[what] = piece;
        }
        foreach ((object where, ArmorRenderSector sector) in sectors)
            Has(sector, () => Kept(armour!, where) == sector, on => sector.SetRenderFlagsState(RenderFlags.Visible, on),
                CubeGridCoords.GridToLocal(sector.RegionCellRange).GetInflated((float)Bends), RelativeTransform.Identity, moves: false);
        foreach (DrawnModels.Drawn model in DrawnModels.On(ship, kind => Box(kind) != null))
            if (Box(model.Kind) is { } box)
                Has(model.Model.Id, () => model.Alive, on => model.Model.SetRenderFlagsState(RenderFlags.Visible, on), box, model.On.Data.GetRelativeTransform(), model.Moves);
        foreach (Piece lost in were.Values.Where(p => p.Out))
            lost.Leave(false); // (not found any more: if there is something of it left, it is to be seen)
        hull.Pieces = now;
    }

    /// <summary>The pieces of a ship's armour, and where the game keeps each of them.</summary>
    private static List<(object Where, ArmorRenderSector Sector)> Sectors(ArmorRenderComponent armour)
    {
        var found = new List<(object, ArmorRenderSector)>();
        if (Sector != null && Records!.GetValue(armour) is IDictionary records)
            foreach (DictionaryEntry entry in records)
                if (Sector.GetValue(entry.Value) is ArmorRenderSector sector)
                    found.Add((entry.Key, sector));
        return found;
    }

    /// <summary>The piece the game keeps there now; null if it has let go of it.</summary>
    private static ArmorRenderSector? Kept(ArmorRenderComponent armour, object where) =>
        Records!.GetValue(armour) is IDictionary records && records[where] is { } record ? Sector!.GetValue(record) as ArmorRenderSector : null;

    /// <summary>The box a kind of model fills, which the renderer goes by as well; null if the game doesn't say.</summary>
    private BoundingBox? Box(ResourceHandle kind)
    {
        if (!_boxes.TryGetValue(kind, out BoundingBox? box))
            _boxes[kind] = box = kind.IsGuid() && kind.TryGetMetadata(out AssetModelMetadata about) && about.BoundingBox.IsValid ? about.BoundingBox : null;
        return box;
    }

    /// <summary>A line in the log as pieces go and as all are back, at most every two seconds, so it can be told afterwards what was left out.</summary>
    private void Say(int gone, double now)
    {
        if (gone == _told || gone > 0 && now - _toldAt < 2)
            return;
        (_told, _toldAt) = (gone, now);
        Log.Write(gone == 0 ? "View: the ships in wormholes are drawn whole again."
            : $"View: {gone} blocks and pieces of armour of ships going through wormholes aren't drawn from here: they have gone in.");
    }

    /// <summary>The shroud alone, as it was, is better than a wormhole that fails every frame: it is said once, and every ship is drawn whole from then on.</summary>
    private void Fail(Exception ex)
    {
        _broken = true;
        Log.Write($"What has gone into a wormhole can't be left out of the picture in this game, only covered, so something that goes by its depth may show it: {ex.Message}");
        Dispose();
    }

    public void Dispose()
    {
        foreach (Piece piece in _hulls.Values.SelectMany(h => h.Pieces.Values).Where(p => p.Out).ToList())
            try
            {
                piece.Leave(false);
            }
            catch (Exception)
            {
                // (one that can't be drawn again is no reason to leave the others out)
            }
        _hulls.Clear();
        _passing.Clear();
    }
}
