namespace WormholeDrive.Rules;

/// <summary>
/// How a ship still comes up to its place in the lane (<see cref="Course"/>), read off the way it flies: a player's game is told the
/// course of nobody but the player's own ship, and an older server doesn't tell even that. But the server flies every ship exactly along its
/// course, so its speed at one moment tells all of it. From this a game knows long before where a ship will stand once it is there.
/// </summary>
/// <param name="Course">As if its place in the line were 0: how far along it is, is what it still has to go, below 0.</param>
/// <param name="Age">How long ago it was taken into the lane.</param>
public readonly record struct CatchUp(Course Course, double Age)
{
    /// <summary>Sooner after it was taken in than this its speed says nothing yet: it has only begun to gather it.</summary>
    public const double Tells = 0.5;
    /// <summary>This near to its place it counts as there: from then on a picture may go with the ship itself.</summary>
    public const double Close = 4;

    /// <param name="against">Its speed along the lane against the tunnel's own, in m/s.</param>
    /// <param name="seconds">How long its trip is.</param>
    /// <param name="speedIn">Its speed against the tunnel as it was taken in.</param>
    public static CatchUp Read(double against, double age, double seconds, double speedIn)
    {
        var alone = new Course(0, 0, seconds, 0, 0, 0) { SpeedIn = speedIn };
        double by = Speed(new Course(0, 1, seconds, 0, 0, 0), age);
        double behind = by > 1e-4 ? (against - Speed(alone, age)) / by : 0;
        // (Never more than a course has: Course.Join.)
        return new CatchUp(alone with { Behind = Math.Clamp(behind, 0, 1000) }, age);
    }

    /// <summary>How far it still has to come up, <paramref name="later"/> seconds from now.</summary>
    public double Left(double later) => -Course.Along(Age + later, false);

    /// <summary>How fast it goes against the tunnel then.</summary>
    public double Against(double later) => Speed(Course, Age + later);

    /// <summary>In how many seconds it is as good as there: at once for one that had nobody ahead.</summary>
    public double Settled => Course.Behind <= Close ? 0 : Math.Max(0, Course.Gliding * (1 - Math.Cbrt(1 / Course.Behind)) - Age);

    /// <summary>By then everybody has come up to their places, on a trip that is so long.</summary>
    public static double Longest(double seconds) => new Course(0, 1, seconds, 0, 0, 0).Gliding;

    private static double Speed(in Course course, double t) => (course.Along(t + 1e-3, false) - course.Along(Math.Max(0, t - 1e-3), false)) / (t > 1e-3 ? 2e-3 : t + 1e-3);
}
