using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Whoever goes through a wormhole just ahead of this player, or just behind, is seen flying on all the way. The server takes ships into a
/// lane and lets them out again one by one, so each is somewhere else altogether for a while: gone, that is, and then suddenly there. Only
/// their pictures fly on, and only on this screen; they are eased back to where the ships are before anybody could touch one. Where each is
/// drawn is the rules' to say (<see cref="FlyOn{T}"/>); here they are told what this game knows, and <see cref="DrawnPlaces"/> has it drawn.
/// Where the ships fly the tunnel's bends, those further ahead or behind are drawn in the middle of it as well (<see cref="BentWay"/>).
/// </summary>
internal sealed class ShipsFlyOn : IDisposable
{
    private const double Before = 2_000, TraceEvery = 0.5; // metres before an opening from where on the others are watched; seconds

    /// <summary>The way this player is on. Kept until the last of the others is through, for the ride itself may be over before.</summary>
    /// <param name="In">The way in through the opening, which may be from behind.</param>
    private sealed record Passage(long Mouth, Way In, double Radius, bool Gate)
    {
        public RideNews? Trip { get; set; }
        public Way? Out { get; set; }
    }

    private readonly DrawnPlaces _places;
    private readonly ShipsAbout _about;
    private readonly FlyOn<Party> _fly = new();
    private Passage? _passage;
    private double _eyeAhead, _tracedAt = double.NegativeInfinity;
    private bool _broken;

    public ShipsFlyOn(Session session, Solids solids, DrawnPlaces places)
    {
        (_places, _about) = (places, new ShipsAbout(session, solids));
        _fly.Tells += (party, what) => Log.Write($"View: {party.Name}: {what}.");
    }

    /// <summary>Somebody who came along is still behind the exit in the picture: it stays the player's own until they are through (<see cref="FlyOn{T}.HoldsExit"/>).</summary>
    public bool HoldsExit => _fly.HoldsExit;

    /// <summary>One beside the player's own ship has no room between it and the wall: the tunnel waits a moment before it settles round the player's (<see cref="FlyOn{T}.Squeezes"/>).</summary>
    public bool Squeezes => _fly.Squeezes;

    /// <summary>How far ahead of the view those reach who fly out of the exit before it and are in sight (<see cref="FlyOn{T}.Spared"/>). 0: nobody.</summary>
    public double Spared => _fly.Spared is > 0 and var reach ? Math.Max(0, reach - _eyeAhead) : 0;

    /// <summary>Once a frame, after the ride and before anything asks where things are seen.</summary>
    /// <param name="followed">What the player steers, or is.</param>
    /// <param name="on">The player's setting, and that wormholes are drawn at all just now.</param>
    public void Tick(double now, Vector3D eye, Entity? followed, RideView? ride, IEnumerable<(long Id, MouthView View)> mouths, bool on)
    {
        _places.Begin();
        if (_broken)
            return;
        try
        {
            if (!on || !_places.Works || followed == null || followed.Gone() || !Find(followed, ride, mouths))
                Stop();
            else
                Step(now, eye, followed, ride, _passage!);
        }
        catch (Exception ex)
        {
            _broken = true; // (in this world; and nobody is left drawn where they are not)
            Stop();
            _places.LetGo();
            Log.Write($"View: the ships that go through a wormhole with the player can't be followed in this game, so they vanish as they are taken in, as before: {ex}");
        }
    }

    private void Step(double now, Vector3D eye, Entity followed, RideView? ride, Passage passage)
    {
        List<Party> gone = _about.All.Where(p => !p.Lives()).ToList();
        _about.Look(now, passage.In, passage.Out, p => _fly.Ship(p)?.Carried == true);
        if (_about.Of(followed) is not { } own || own.Seen(now) is not { } self)
        {
            _fly.Forget();
            return;
        }
        List<(Party Ship, Sighted Seen)> others = _about.All.Where(p => p != own).Select(p => (Ship: p, Seen: p.Seen(now))).Where(p => p.Seen != null).Select(p => (p.Ship, p.Seen!.Value)).ToList();

        RideNews? trip = passage.Trip;
        Way line = self.Lane >= 0 ? ride?.InLaneNow?.Line ?? new Way(TransitLanes.PositionOf(self.Lane), passage.In.Axis)
            : _fly.Mine == Leg.Before ? passage.In : passage.Out ?? passage.In;
        _eyeAhead = line.Along(eye) - line.Along(self.At);
        _fly.Step(now, own, new Onlooker(self, line)
        {
            Entrance = passage.In,
            Radius = passage.Radius,
            Wide = ride?.InLaneNow != null ? ride.Wide : _fly.Mine == Leg.After && trip != null ? trip.ExitRadius : passage.Radius,
            Gate = passage.Gate,
            Aboard = ride?.Uses(passage.Mouth) == true,
            EyesIn = ride?.InTunnel == true,
            Exit = passage.Out,
            ExitRadius = trip?.ExitRadius ?? passage.Radius,
            ExitDrawn = ride?.InLaneNow?.Exit ?? double.PositiveInfinity,
            EntranceDrawn = ride?.InLaneNow?.Entrance ?? double.NaN,
            Sway = ride?.InLaneNow?.Sway ?? Tilt.None,
            Pivot = ride?.InLaneNow?.Pivot ?? default,
            Seconds = trip?.Seconds ?? double.NaN,
            Left = ride?.InLaneNow?.Left ?? double.NaN,
            SpeedOut = trip?.SpeedOut ?? 100,
            Ahead = trip?.Ahead ?? 0,
            Place = trip?.Place,
            Tunnel = trip?.Still is { } course ? trip.SpeedIn - course.SpeedIn : null,
        }, others);

        gone.ForEach(_fly.Gone); // (after the step: the player's own ship may have been moved in this very frame, and the others be gone for that)

        BentWay? bends = self.Lane >= 0 ? ride?.Bends : null;
        foreach ((Party ship, Sighted seen) in others)
        {
            bool carried = _fly.Ship(ship)?.Carried == true;
            Picture? picture = carried ? _fly.Of(ship) : null; // (null: not shown yet)
            Vector3D aside = bends is { } bent && (carried ? picture != null : seen.Lane == self.Lane) ? Aside(bent, picture?.For(seen.At)?.Of(seen.At) ?? seen.At, seen.Half, self) : default;
            if (!carried && aside == default)
                continue;
            foreach (Entity part in ship.Parts)
            {
                if (part.Gone())
                    continue;
                if (carried)
                    _places.Follow(part);
                // (Each goes by where it is itself: this game may hear of a wheel or of somebody aboard a frame after their ship.)
                Vector3D at = part.Data.GetWorldTransform().Position;
                Carry? place = carried ? picture?.For(at) : new Carry(at, at, Quaternion.Identity);
                if (place is { } carry)
                    _places.Draw(part, carry with { To = carry.To + aside }, through: carried);
            }
        }
        Trace(now, others, self, line);
    }

    /// <summary>How far a ship that is drawn there goes aside, to be in the middle of the tunnel. Not at all beside the player's own.</summary>
    private static Vector3D Aside(in BentWay bends, Vector3D drawn, double half, in Sighted self)
    {
        double along = bends.Line.Along(drawn), gap = Math.Abs(along - bends.Line.Along(self.At)) - half - self.Half;
        return bends.At(along) * BentWay.Share(gap);
    }

    /// <summary>
    /// Which opening this player is on their way through: the one the server says, and until it does, the one their ship is before. Once they are in, it stays that
    /// one until they are out and the last of the others with them, for the opening itself may close long before that.
    /// </summary>
    private bool Find(Entity followed, RideView? ride, IEnumerable<(long Id, MouthView View)> mouths)
    {
        Vector3D at = followed.Data.GetWorldTransform().Position;
        bool inside = _fly.Mine == Leg.Lane || TransitLanes.LaneAt(at) >= 0, through = inside || _fly.Mine == Leg.After && (ride != null || _fly.Any);
        if (_passage is { } on && ride?.Trip is { } trip && ride.WayIn == on.Mouth)
            on.Trip = trip;
        Passage? now = null;
        double nearest = Before;
        foreach ((long id, MouthView mouth) in mouths)
        {
            if (_passage?.Trip?.Exit == id)
                _passage.Out = new Way(mouth.Stands, mouth.Axis);
            double along = Vector3D.Dot(at - mouth.Stands, mouth.Axis);
            if (ride?.WayIn == id)
                (now, nearest) = (new Passage(id, new Way(mouth.Stands, ride.FromBehind ?? mouth.Axis), mouth.Radius, mouth.Kind == MouthKind.Gate), -1);
            else if (!inside && mouth.Kind != MouthKind.Exit && Math.Abs(along) < nearest && (at - mouth.Stands - mouth.Axis * along).Length() < 3 * mouth.Radius)
                (now, nearest) = (new Passage(id, new Way(mouth.Stands, along <= 0 ? mouth.Axis : -mouth.Axis), mouth.Radius, mouth.Kind == MouthKind.Gate), Math.Abs(along));
        }
        bool other = ride?.WayIn is { } told && told != _passage?.Mouth; // (they go into another one already)
        if (_passage is { } was && (other || !through && (now == null || now.Mouth != was.Mouth || Vector3D.Dot(was.In.Axis, now.In.Axis) < 0.99)))
            Stop();
        _passage ??= now;
        return _passage != null;
    }

    private void Stop()
    {
        if (_passage == null)
            return;
        _passage = null;
        _fly.Forget();
        _about.Forget();
    }

    /// <summary>Twice a second while anybody is drawn away from their place: where, where to, and where they really are, so that what a player saw can be told afterwards.</summary>
    private void Trace(double now, List<(Party Ship, Sighted Seen)> others, in Sighted self, in Way line)
    {
        if (now - _tracedAt < TraceEvery || !_fly.Any)
            return;
        _tracedAt = now;
        foreach ((Party ship, Sighted seen) in others)
            if (_fly.Ship(ship) is { Carried: true } s)
                Log.Write($"View: {ship.Name} is drawn {s.Along.At:+0;-0} m ahead{(s.Shown ? "" : " (not shown yet)")}, {s.Along.Speed:+0;-0} m/s against the player's ship, bound for {s.Bound.At:+0;-0} m in {s.Bound.In:0.0} s; it is {(seen.Lane == self.Lane ? $"{line.Along(seen.At) - line.Along(self.At):+0;-0} m ahead" : seen.Lane >= 0 ? $"in lane {seen.Lane}" : "outside")}.");
    }

    public void Dispose() => _places.Dispose();
}
