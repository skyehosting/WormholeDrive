using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where a ship's picture is across the tunnel, and up from its middle line (<see cref="FlownShip"/>): it goes to where its ship is, but only
/// while nobody is beside it; else it keeps out of their way, for the player's own ship comes to the tunnel's middle.
/// </summary>
public sealed class Sideways
{
    private const double Push = 60;     // m/s in a second
    private const double Usual = 30;    // the same, for one that has its time
    public const double Berth = 3;      // metres between two side by side

    private Heading _across, _up;

    public Vector3D At => new(_across.At, _up.At, 0);
    public Vector3D Speed => new(_across.Speed, _up.Speed, 0);

    /// <summary>It is where its ship is.</summary>
    public void Is(Vector3D at, Vector3D speed) => (_across, _up) = (new Heading(at.X, speed.X), new Heading(at.Y, speed.Y));

    public void Shift(Vector3D by) => (_across, _up) = (_across with { At = _across.At + by.X }, _up with { At = _up.At + by.Y });

    /// <summary>A frame on.</summary>
    /// <param name="was">How far ahead of the player's own ship its picture was a frame ago; <paramref name="along"/>: is by now.</param>
    /// <param name="line">The line its ship flies along; null: none that leads anywhere here.</param>
    /// <param name="truly">Where its ship is.</param>
    /// <param name="place">Both are about to come out: its place across the exit, for the tunnel comes to the player's own just then. Null: not now, or not known.</param>
    /// <param name="lands">In how many seconds the picture is brought to its ship; null: not now.</param>
    /// <param name="late">Both are long out: it goes to its ship, whatever is in the way.</param>
    /// <param name="round">It has to get past the player's own ship: it goes well aside of that first.</param>
    /// <returns>It is where its ship is.</returns>
    public bool Step(in Moment m, double was, double along, in Sighted seen, Way? line, Vector3D truly, Vector3D? place, double? lands, bool late, bool round, IReadOnlyList<Next> others)
    {
        Vector3D bound = At, drift = Vector3D.Zero;
        double by = 1;
        // (The player's own ship is the last of them, and counts most.)
        bool beside = false, nearest = false, free = (m.Mine.Leg == Leg.After || place != null) && line != null;
        Vector3D its = place ?? line?.Aside(truly) ?? At;
        foreach (Next it in others)
        {
            if (Math.Abs(along - it.Now.At) > it.Clear(seen) || it.InLine(At, was, seen))
                continue;
            (beside, by) = (true, 0.5);
            // (The player's own ship comes across to the tunnel's middle: they are out of its way before it is there.)
            Vector3D from = bound - it.Aside;
            double clear = it.Wide + seen.Wide + Berth, apart = from.Length();
            free &= Passes(At - it.Aside, its - it.Aside) >= clear;
            nearest = Math.Min(apart, (from - it.AsideSpeed * by).Length()) < clear;
            if (nearest)
                (bound, drift) = (it.Aside + (apart > 0.1 ? from * (clear / apart) : new Vector3D(clear, 0, 0)), it.AsideSpeed);
        }
        // (Beside others as well it goes to where its ship is, unless one of them is there, or on the way.)
        if (line is { } own && (free || !beside))
        {
            beside = false;
            bound = its;
            by = lands ?? (place != null ? Math.Max(m.OutAt - m.Now, 0.1) : (double?)null) ?? Math.Max(1, Math.Sqrt(6 * (bound - At).Length() / Usual));
            drift = own.Across(seen.Speed) * Math.Clamp(1.5 - by, 0, 1);
        }
        if (round)
        {
            Next own2 = others[^1];
            Vector3D from = At - own2.Aside;
            double apart = from.Length();
            (bound, drift, by, beside) = (own2.Aside + (apart > 0.1 ? from / apart : new Vector3D(1, 0, 0)) * 1.3 * (own2.Wide + seen.Wide + Berth), own2.AsideSpeed, 1, true);
        }
        // (In the tunnel it stays within the walls, wherever its ship may have turned to outside: but not one that is still before the opening. Behind the exit it is in it until it is out of the ring.)
        double room = Math.Max(0, 0.95 * m.Me.Wide - seen.Wide), wide = bound.Length();
        bool inside = m.Mine.Leg == Leg.Lane ? along - seen.Half < m.Me.ExitDrawn && along + seen.Half > m.Ring.At : m.Mine.Leg == Leg.After && !late && m.Self + along - seen.Half < 0;
        if (inside && wide > room)
        {
            (bound, drift) = (bound * (room / wide), Vector3D.Zero);
            // (And never into the player's own ship for that.)
            Next own1 = others[^1];
            double hulls = own1.Wide + seen.Wide, off = (bound - own1.Aside).Length();
            if (nearest && off < hulls)
                bound = At;
        }
        _across = _across.Step(m.Dt, by + m.Dt, bound.X + drift.X * by, drift.X, Push, out bool x);
        _up = _up.Step(m.Dt, by + m.Dt, bound.Y + drift.Y * by, drift.Y, Push, out bool y);
        return x && y && !beside;
    }

    /// <summary>How near to the middle a way from one place to another comes.</summary>
    private static double Passes(Vector3D from, Vector3D to)
    {
        Vector3D way = to - from;
        double long2 = way.LengthSquared();
        return (from + way * (long2 < 1e-9 ? 0 : Math.Clamp(-Vector3D.Dot(from, way) / long2, 0, 1))).Length();
    }
}
