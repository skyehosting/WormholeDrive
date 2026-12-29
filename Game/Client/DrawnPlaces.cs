using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Where this player sees things: where they are, but for those few that are drawn away from there (<see cref="ShipsFlyOn"/>). Whatever asks
/// where something is SEEN asks here; whatever asks where it IS (touching, the player's own ship, the lanes) never does. As with
/// <see cref="Unseen"/>, it has to be asked for again every frame: once nobody asks any more, a thing is drawn where it is.
/// The game tells its renderer the place of all that moved, in a job that runs after our part of the frame. So ours are told last of all,
/// just before the game closes the frame: the renderer takes a frame's places in order, and draws only once it has them all.
/// </summary>
internal sealed class DrawnPlaces : IDisposable
{
    private const int Patience = 30; // frames closed without a word from our part: then nothing is held away from its place any longer
    private const int Missed = 60;   // our part ran so often and no frame was closed: the game draws nothing just now, or doesn't come by the hook
    private const int Never = 600;   // the same, before the first frame of all: then it is said

    /// <summary>One thing that is drawn elsewhere: a grid, a wheel, a person, the tool in their hand. Each has a picture of its own.</summary>
    private sealed class Body(Entity owner)
    {
        public Carry Carry { get; set; }
        /// <summary>It is on its way through, and drawn flying on; not only aside, where the tunnel bends.</summary>
        public bool Through { get; set; }
        /// <summary>Asked for this frame. If not, its true place is told once more, for the game tells that only of what moves.</summary>
        public bool Asked { get; set; }

        /// <summary>Tells the renderer. (It doesn't look whether it still has the picture, and would take the game down with it: so this asks for the picture anew each time.)</summary>
        public void Tell(bool away)
        {
            if (Drawn(owner) is not { } root)
                return;
            WorldTransform at = owner.Data.GetWorldTransform();
            root.UpdateTransform(away && Carry.Holds(at.Position) ? Seen(Carry, at) : at);
        }
    }

    /// <summary>What the renderer draws of it; null: nothing, or it is gone.</summary>
    private static RootEntity? Drawn(Entity e) => !e.Gone() && e.TryGet<RootEntityRenderComponent>() is { RenderRootEntity: { IsValid: true } root } ? root : null;

    private static DrawnPlaces? _shown; // of the world that is on the screen
    private static int _closed;         // how many frames the game has closed

    private readonly Dictionary<Entity, Body> _bodies = new();
    private readonly HashSet<Entity> _followed = []; // (this frame)
    private int _closedAt, _missed, _waited;
    private bool _broken;

    /// <summary>Whether anything can be drawn away from its place in this game.</summary>
    public bool Works => !_broken && _closed > 0 && _missed < Missed && Hooks.FliesOn?.On == true;

    /// <summary>At the start of our part of a frame.</summary>
    public void Begin()
    {
        (_shown, _waited) = (this, 0);
        (_missed, _closedAt) = (_closed == _closedAt ? _missed + 1 : 0, _closed);
        if (_missed == Never && _closed == 0 && Hooks.FliesOn?.On == true)
            Log.Write("View: this game doesn't close its frames as expected: ships vanish as they are taken into a wormhole, and come back in the tunnel, as before.");
        LetGo();
    }

    /// <summary>To be drawn away from its place this frame.</summary>
    /// <param name="through">It is on its way through an opening, in the picture (<see cref="Moves"/>); false: it is where it is, only a little aside.</param>
    public void Draw(Entity e, in Carry carry, bool through = true)
    {
        if (!_bodies.TryGetValue(e, out Body? body))
        {
            if (Drawn(e) == null)
                return; // (this game draws nothing of it)
            _bodies[e] = body = new Body(e);
        }
        (body.Carry, body.Through, body.Asked) = (carry, through, true);
    }

    /// <summary>It has a picture that isn't shown yet, for the player's eyes are still outside: it is to be left as it is, wherever it is.</summary>
    public void Follow(Entity e) => _followed.Add(e);

    /// <summary>Whether it is drawn away from its place, or will be as soon as the player's eyes are in there.</summary>
    public bool Follows(Entity e) => _followed.Contains(e) || Moves(e);

    /// <summary>Whether it is drawn flying on, away from its place.</summary>
    public bool Moves(Entity e) => _bodies.TryGetValue(e, out Body? body) && body is { Asked: true, Through: true };

    /// <summary>Where something is seen; false if it is nowhere.</summary>
    public bool Of(Entity e, out WorldTransform at)
    {
        if (!e.Data.TryGet<WorldTransform>(out at))
            return false;
        if (_bodies.TryGetValue(e, out Body? body) && body.Asked && body.Carry.Holds(at.Position))
            at = Seen(body.Carry, at);
        return true;
    }

    /// <summary>Where a spot on something is seen, such as a lamp.</summary>
    public Vector3D Of(Entity e, Vector3D spot) => _bodies.TryGetValue(e, out Body? body) && body.Asked && body.Carry.Holds(spot) ? body.Carry.Of(spot) : spot;

    /// <summary>Everything is drawn where it is again, from this frame on.</summary>
    public void LetGo()
    {
        _followed.Clear();
        foreach (Body body in _bodies.Values)
            body.Asked = false;
    }

    /// <summary>Just before the game closes a frame, with all its own work on it done (Hooks).</summary>
    public static void FrameEnds()
    {
        _closed++;
        if (_shown is { _bodies.Count: > 0 } places)
            places.Tell();
    }

    private void Tell()
    {
        bool left = ++_waited > Patience;
        Exception? failed = null;
        foreach ((Entity e, Body body) in _bodies)
        {
            try
            {
                body.Tell(body.Asked && !left);
            }
            catch (Exception ex)
            {
                failed ??= ex;
            }
            if (!body.Asked || left || e.Gone())
                _bodies.Remove(e);
        }
        if (failed != null)
            GiveUp(failed);
    }

    /// <summary>Ships that vanish for a moment are better than one that is drawn in the wrong place: it is said once, and all is as it was before there was this.</summary>
    private void GiveUp(Exception why)
    {
        _broken = true;
        Log.Write($"View: ships can't be drawn flying on through a wormhole in this game, so they vanish as they are taken in, as before: {why.Message}");
        foreach (Body body in _bodies.Values)
        {
            try
            {
                body.Tell(away: false);
            }
            catch (Exception)
            {
                // (the game tells its true place itself as soon as it moves)
            }
        }
        _bodies.Clear();
    }

    private static WorldTransform Seen(in Carry carry, in WorldTransform at)
    {
        Pose seen = carry.Of(new Pose(at.Position, at.Orientation));
        return new WorldTransform(seen.At, seen.Turn);
    }

    /// <summary>As the world closes: the pictures go with it.</summary>
    public void Dispose()
    {
        _bodies.Clear();
        if (_shown == this)
            _shown = null;
    }
}
