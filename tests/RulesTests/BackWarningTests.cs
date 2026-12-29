using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The warning before the back of an opening: when it comes, when it goes, and that it is one steady sign.</summary>
public class BackWarningTests
{
    private static readonly Vector3D Inwards = new(0, 0, -1); // the tunnel runs that way: the back is at z < 0
    private const double Radius = 50, Reach = 20;

    private static BackCourse? Course(Vector3D from, Vector3D velocity, double reach = Reach) => BackCourse.Of(from, velocity, Inwards, Radius, reach);

    [Fact]
    public void Straight_at_the_back_is_on_course_and_counts_from_the_bow()
    {
        BackCourse course = Course(new Vector3D(0, 0, -1020), new Vector3D(0, 0, 100))!.Value;
        Assert.Equal(1000, course.Metres, 6);
        Assert.Equal(10, course.Seconds, 6);
        Assert.Equal(0, course.Off, 6);
    }

    [Theory]
    [InlineData(0, 0, 1000, 0, 0, -100)]   // at its front, flying in as one should
    [InlineData(0, 0, -1000, 0, 0, -100)]  // behind it, flying away
    [InlineData(0, 0, -1000, 100, 0, 0)]   // behind it, flying past
    [InlineData(0, 0, -1000, 0, 0, 0)]     // standing still
    [InlineData(0, 0, -1000, 0, 0, 0.5)]   // drifting
    public void Nobody_else_is(double x, double y, double z, double vx, double vy, double vz) =>
        Assert.Null(Course(new Vector3D(x, y, z), new Vector3D(vx, vy, vz)));

    [Fact]
    public void It_tells_how_far_from_the_middle_a_ship_comes_through()
    {
        Assert.Equal(1, Course(new Vector3D(50, 0, -1000), new Vector3D(0, 0, 100))!.Value.Off, 6);
        // Aimed from the side at its very middle.
        Assert.Equal(0, Course(new Vector3D(500, 0, -1000), new Vector3D(-50, 0, 100))!.Value.Off, 6);
        // The bow is at the opening before the middle is: never less than nothing.
        Assert.Equal(0, Course(new Vector3D(0, 0, -5), new Vector3D(0, 0, 100))!.Value.Metres);
    }

    [Fact]
    public void Nonsense_is_no_course()
    {
        Assert.Null(Course(new Vector3D(0, 0, -1000), new Vector3D(0, 0, double.NaN)));
        Assert.Null(Course(new Vector3D(double.NaN, 0, double.NaN), new Vector3D(0, 0, 10)));
        Assert.Null(BackCourse.Of(new Vector3D(0, 0, -1000), new Vector3D(0, 0, 10), Inwards, 0, Reach));
    }

    [Fact]
    public void A_ship_brakes_with_the_thrusters_that_push_against_its_way()
    {
        var positive = new Vector3D(1e6, 2e6, 3e6); // right, up, back
        var negative = new Vector3D(4e6, 5e6, 6e6); // left, down, ahead
        Assert.Equal(3, Braking.Of(positive, negative, 1e6, new Vector3D(0, 0, -100)), 6); // flies ahead: brakes backwards
        Assert.Equal(6, Braking.Of(positive, negative, 1e6, new Vector3D(0, 0, 100)), 6);
        Assert.Equal(5, Braking.Of(positive, negative, 1e6, new Vector3D(0, 100, 0)), 6);
    }

    [Fact]
    public void Slantwise_the_weakest_side_decides_and_a_slight_drift_doesnt()
    {
        var thrust = new Vector3D(3e6, 3e6, 10e6);
        double slant = Braking.Of(thrust, thrust, 1e6, new Vector3D(100, 0, -100));
        Assert.Equal(3 * Math.Sqrt(2), slant, 2); // (3 to the side, but only 1/sqrt 2 of the way is sideways)
        Assert.Equal(10, Braking.Of(thrust, thrust, 1e6, new Vector3D(5, 0, -100)), 0);
    }

    [Fact]
    public void A_ship_without_thrusters_or_weight_still_gets_a_sane_number()
    {
        Assert.Equal(Braking.Weakest, Braking.Of(default, default, 1e6, new Vector3D(0, 0, -100)));
        Assert.Equal(Braking.Unknown, Braking.Of(default, default, 0, new Vector3D(0, 0, -100)));
        Assert.Equal(Braking.Unknown, Braking.Of(default, default, 1e6, default));
        Assert.Equal(Braking.Strongest, Braking.Of(new Vector3D(1e9), new Vector3D(1e9), 1, new Vector3D(0, 0, -100)));
    }

    [Theory]
    [InlineData(300, 5)]
    [InlineData(300, 10)]
    [InlineData(100, 5)]
    [InlineData(60, 1.5)]
    [InlineData(10, 40)]
    public void Warned_then_there_is_time_to_react_and_stop(double speed, double braking)
    {
        double lead = Braking.Lead(speed, braking), metres = lead * speed;
        double stops = speed * 2 + speed * speed / (2 * braking); // two seconds to grasp it, then full braking
        Assert.InRange(lead, Braking.Soonest, Braking.Longest);
        Assert.True(stops <= metres, $"needs {stops:0} m, warned {metres:0} m before");
    }

    private static BackAlarm Fly(double seconds, Func<double, IEnumerable<BackCourse>> at, double lead, Action<double, BackAlarm>? see = null)
    {
        var alarm = new BackAlarm();
        for (int frame = 0; frame * (1 / 60.0) < seconds; frame++)
        {
            double now = 100 + frame / 60.0;
            alarm.Step(now, at(now - 100), lead);
            see?.Invoke(now - 100, alarm);
        }
        return alarm;
    }

    [Fact]
    public void It_comes_once_in_time_and_stays_till_the_ship_is_there()
    {
        int came = 0;
        bool was = false;
        double first = -1;
        Fly(20, t => [new BackCourse(2000 - 100 * t, 20 - t, 0.3)], 12, (t, alarm) =>
        {
            if (alarm.On && !was)
                (came, first) = (came + 1, t);
            was = alarm.On;
        });
        Assert.Equal(1, came);
        Assert.InRange(first, 8 - 0.02, 8 + 0.02); // twelve seconds before
        Assert.True(was);
    }

    [Fact]
    public void A_course_that_wavers_over_the_rim_doesnt_make_it_flicker()
    {
        int changes = 0;
        bool was = false;
        Fly(20, t => [new BackCourse(500, 5, 1.1 + 0.3 * Math.Sin(9 * t))], 12, (_, alarm) =>
        {
            changes += alarm.On != was ? 1 : 0;
            was = alarm.On;
        });
        Assert.Equal(1, changes);
    }

    [Fact]
    public void It_goes_soon_after_the_ship_turned_away()
    {
        double gone = -1;
        BackAlarm alarm = Fly(8, t => t < 3 ? [new BackCourse(500, 5, 0.2)] : [new BackCourse(500, 5, 2.5)], 12, (t, a) =>
        {
            if (!a.On && t > 3 && gone < 0)
                gone = t;
        });
        Assert.False(alarm.On);
        Assert.InRange(gone, 3.5, 3.7);
    }

    [Fact]
    public void It_goes_when_the_ship_brakes_and_there_is_time_again() =>
        Assert.False(Fly(5, t => t < 2 ? [new BackCourse(500, 5, 0.2)] : [new BackCourse(400, 60, 0.2)], 12).On);

    [Fact]
    public void Even_a_short_scare_can_be_read()
    {
        double stood = 0;
        Fly(5, t => t < 0.05 ? [new BackCourse(500, 5, 0.2)] : [], 12, (_, a) => stood += a.On ? 1 / 60.0 : 0);
        Assert.InRange(stood, 1.45, 1.6);
    }

    [Fact]
    public void The_nearest_of_several_counts_and_it_grows_more_urgent()
    {
        var alarm = new BackAlarm();
        alarm.Step(1, [new BackCourse(900, 9, 0), new BackCourse(800, 8, 1), new BackCourse(100, 1, 3)], 12);
        Assert.Equal(800, alarm.Metres);
        double before = alarm.Urgency;
        alarm.Step(2, [new BackCourse(100, 1, 0)], 12);
        Assert.True(before < alarm.Urgency);
        Assert.Equal(1, alarm.Urgency);
        alarm.Stop();
        Assert.False(alarm.On);
    }

    /// <summary>Counts what is drawn, and looks for what a game's screen can't take.</summary>
    private sealed class Paper : ISignCanvas
    {
        public int Fills, Lines;
        public double Left = 1e9, Right = -1e9, Top = 1e9, Bottom = -1e9;

        public void Fill(SignShape shape, double x, double y, SignColour colour)
        {
            Good(colour);
            Fills++;
            foreach ((double px, double py) in shape.Pieces.SelectMany(p => p))
            {
                (Left, Right) = (Math.Min(Left, x + px), Math.Max(Right, x + px));
                (Top, Bottom) = (Math.Min(Top, y + py), Math.Max(Bottom, y + py));
            }
        }

        public void Words(string line, double x, double y, double size, double spread, SignColour colour)
        {
            Good(colour);
            Lines++;
            Bottom = Math.Max(Bottom, y + size * 1.3);
        }

        private static void Good(SignColour c)
        {
            foreach (double part in new[] { c.R, c.G, c.B, c.A })
                Assert.InRange(part, 0, 1);
        }
    }

    [Fact]
    public void The_sign_comes_and_goes_and_is_nothing_at_rest()
    {
        var sign = new DangerSign();
        var paper = new Paper();
        sign.Draw(paper, 960, 190, "a", "b");
        Assert.Equal(0, paper.Fills + paper.Lines);
        for (double t = 0; t < DangerSign.Comes + 0.05; t += 1 / 60.0)
            sign.Step(1 / 60.0, true, 0);
        Assert.True(sign.Seen);
        for (double t = 0; t < DangerSign.Goes + 0.05; t += 1 / 60.0)
            sign.Step(1 / 60.0, false, 0);
        Assert.False(sign.Seen);
    }

    [Fact]
    public void It_keeps_below_a_compass_and_out_of_the_middle_of_the_screen()
    {
        var sign = new DangerSign();
        var paper = new Paper();
        for (int frame = 0; frame < 60 * 40; frame++) // (long enough for every jump of its picture)
        {
            sign.Step(1 / 60.0, true, frame / 2400.0);
            sign.Draw(paper, 960, DangerSign.Level, "TURN BACK", "BACK OF A WORMHOLE IN 12,400 m");
        }
        Assert.InRange(paper.Top, 54, 200); // (SE2 Online has its compass above that)
        Assert.InRange(paper.Bottom, 200, 340);
        Assert.InRange(paper.Left, 550, 960);
        Assert.InRange(paper.Right, 960, 1370);
    }

    [Fact]
    public void It_never_flashes_as_fast_as_could_trouble_anybody()
    {
        // The light of the whole sign, over ten seconds at its most urgent: how often it swings up and down.
        var sign = new DangerSign();
        for (int i = 0; i < 60; i++)
            sign.Step(1 / 60.0, true, 1);
        double last = 0, before = 0;
        int peaks = 0;
        for (int i = 0; i < 600; i++)
        {
            sign.Step(1 / 60.0, true, 1);
            var light = new Light();
            sign.Draw(light, 0, 0, "", "");
            peaks += last > before && last > light.Word ? 1 : 0;
            (before, last) = (last, light.Word);
        }
        Assert.InRange(peaks, 5, 25);
    }

    /// <summary>How strongly the word itself is lit (its one big fill).</summary>
    private sealed class Light : ISignCanvas
    {
        public double Word;
        public void Fill(SignShape shape, double x, double y, SignColour colour)
        {
            if (shape.Pieces.Count > 14 && colour.A > 0.2)
                Word = Math.Max(Word, colour.A);
        }
        public void Words(string line, double x, double y, double size, double spread, SignColour colour) { }
    }

    [Fact]
    public void The_letters_are_whole_pieces_centred_and_as_high_as_asked()
    {
        SignShape word = StencilLetters.Write("DANGER!", 62);
        var points = word.Pieces.SelectMany(p => p).ToArray();
        Assert.Equal(-31, points.Min(p => p.Y), 6);
        Assert.Equal(31, points.Max(p => p.Y), 6);
        Assert.Equal(0, points.Min(p => p.X) + points.Max(p => p.X), 6);
        Assert.All(word.Pieces, p => Assert.True(SignShape.Area(p) > 1)); // (clockwise, every one)
    }

    [Fact]
    public void Cut_into_rows_nothing_is_lost_or_added()
    {
        SignShape word = StencilLetters.Write("DANGER!", 62);
        double whole = word.Pieces.Sum(SignShape.Area), rows = 0;
        for (int i = 0; i < 10; i++)
            rows += word.Between(-31 + 6.2 * i, -31 + 6.2 * (i + 1)).Pieces.Sum(SignShape.Area);
        Assert.Equal(whole, rows, 4);
    }
}
