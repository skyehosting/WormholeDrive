namespace WormholeDrive.Rules;

/// <summary>
/// How a picture gets from where it is to a meeting: a place and a speed along one line, moved on frame by frame along the one smooth
/// curve (a cubic) that starts with the place and the speed it has and ends with those it is to have. Worked out anew every frame, it
/// is the same curve as long as the meeting stays the same, however long the frames are; and if the meeting is moved, the curve bends
/// from there on, and neither the place nor the speed ever jumps.
/// </summary>
public readonly record struct Heading(double At, double Speed)
{
    /// <summary>
    /// Never pushed harder than this, in m/s against the viewer in a second. A ship that runs on ahead as it leaves is pushed by 180 at
    /// the start (<see cref="Course"/>): a picture is never more hurried than what the server itself shows.
    /// </summary>
    public const double Hardest = 150;

    /// <summary>On along the curve to the meeting, by one frame.</summary>
    /// <param name="dt">How long this frame is.</param>
    /// <param name="time">In how many seconds from its beginning the meeting is.</param>
    /// <param name="there">Where it is then.</param>
    /// <param name="speedThere">How fast it goes from then on.</param>
    /// <param name="push">How hard it may be pushed on the way: where that isn't enough, it gets there later.</param>
    /// <param name="arrived">It is there, and goes with it.</param>
    public Heading Step(double dt, double time, double there, double speedThere, double push, out bool arrived)
    {
        arrived = false;
        if (dt <= 0)
            return this;
        if (time <= dt)
        {
            // There within this frame: but only if it needn't be thrown there.
            double at = there + speedThere * (dt - time);
            arrived = Math.Abs(at - At - 0.5 * (Speed + speedThere) * dt) <= 0.01 + 0.25 * push * dt * dt && Math.Abs(speedThere - Speed) <= 0.05 + 0.5 * push * dt;
            if (arrived)
                return new Heading(at, speedThere);
        }
        double t = Math.Max(time, 2 * dt), start, end;
        while (true)
        {
            double gap = there + speedThere * (t - time) - At - Speed * t, more = speedThere - Speed;
            (start, end) = (6 * gap / (t * t) - 2 * more / t, 4 * more / t - 6 * gap / (t * t));
            if (!(Math.Abs(start) > push || Math.Abs(end) > push) || !(t < 120)) // (so put that it ends whatever it is given)
                break;
            t = 1.08 * t + 0.01; // (too hard: later, then)
        }
        double change = (end - start) / t;
        return new Heading(At + Speed * dt + start * dt * dt / 2 + change * dt * dt * dt / 6, Speed + start * dt + change * dt * dt / 2);
    }

    /// <summary>How hard the push is that such a meeting begins with.</summary>
    public double Push(double time, double there, double speedThere) => 6 * (there - At - Speed * time) / (time * time) - 2 * (speedThere - Speed) / time;

    /// <summary>Goes on at another speed, taken up no harder than <paramref name="push"/>.</summary>
    public Heading Towards(double speed, double push, double dt)
    {
        double next = Speed + Math.Clamp(speed - Speed, -push * dt, push * dt);
        return new Heading(At + 0.5 * (Speed + next) * dt, next);
    }

    /// <summary>
    /// Not into something before it: slower and slower, as hard as it has to and no harder, so that it comes to go with it before they touch.
    /// </summary>
    /// <param name="was">Before this frame's step.</param>
    /// <param name="edgeWas">Where it may not go past, and how fast that went, before this frame; <paramref name="edge"/>: now.</param>
    /// <param name="side">1: the edge is behind it, and it stays ahead of that; -1: the other way round.</param>
    public Heading Keep(in Heading was, in Heading edgeWas, in Heading edge, int side, double dt)
    {
        double room = side * (was.At - edgeWas.At), closed = side * (edgeWas.Speed - was.Speed);
        double brakes = closed > 0 ? closed * closed / (2 * Math.Max(room, 0.02)) : 0, closes = Math.Max(0, closed - brakes * dt);
        Heading kept = this;
        if (brakes > Soon && side * (edge.Speed - Speed) > closes)
            // (The edge may gather speed itself, as all does that the player's ship leaves behind: that isn't to be made up for at once while there is room.)
            kept = was.Towards(edge.Speed - side * closes, Math.Max(Hardest, 1.5 * brakes), dt);
        // (Those that are nearer than that already come no nearer; but they are never set apart at once.)
        double least = edge.At + side * Math.Min(room, 0);
        return side * (kept.At - least) < 0 ? new Heading(least, side * (kept.Speed - edge.Speed) < 0 ? edge.Speed : kept.Speed) : kept;
    }

    private const double Soon = 30; // m/s in a second: it begins to brake as soon as it would have to brake this hard
}
