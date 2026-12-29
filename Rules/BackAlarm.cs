namespace WormholeDrive.Rules;

/// <summary>
/// Whether the player is to be warned of the back of an opening ahead. One warning that stands for as long as the danger lasts: it comes
/// in time to turn round, and goes once the ship has turned away, slowed down enough or is through. A course that wavers doesn't make it flicker.
/// </summary>
public sealed class BackAlarm
{
    private const double GoesIn = 1.15, Clear = 1.6;    // radii from the middle: warned within the one, clear beyond the other
    private const double Slack = 1.4;                   // times the lead: so far off again, there is time
    private const double Calm = 0.6, AtLeast = 1.5;     // seconds without danger before it goes, and that it stands at the least
    private double _since, _dangerAt;

    public bool On { get; private set; }
    /// <summary>To the opening, while it is on.</summary>
    public double Metres { get; private set; }
    /// <summary>From 0 as the warning comes to 1 when it is all but too late.</summary>
    public double Urgency { get; private set; }

    /// <param name="courses">The ship's way to every back it nears.</param>
    /// <param name="lead">How many seconds ahead its pilot has to know (<see cref="Braking.Lead"/>).</param>
    public void Step(double now, IEnumerable<BackCourse> courses, double lead)
    {
        (double off, double within) = On ? (Clear, Slack * lead) : (GoesIn, lead);
        BackCourse? next = null;
        foreach (BackCourse course in courses)
            if (course.Off <= off && course.Seconds <= within && !(course.Seconds >= next?.Seconds))
                next = course;
        if (next is { } danger)
        {
            if (!On)
                (On, _since) = (true, now);
            _dangerAt = now;
            (Metres, Urgency) = (danger.Metres, Math.Clamp((1 - danger.Seconds / lead) / 0.65, 0, 1));
        }
        else if (On && now - _dangerAt >= Calm && now - _since >= AtLeast)
            On = false;
    }

    /// <summary>At once, whatever is ahead: the player has gone in, or is somewhere else.</summary>
    public void Stop() => On = false;
}
