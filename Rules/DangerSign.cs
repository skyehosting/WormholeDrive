namespace WormholeDrive.Rules;

/// <summary>
/// The warning at the top of the screen: DANGER! as a hologram between two strips of running caution stripes. It is light only, with no
/// panel behind it. The game's screen can neither blur nor mask, so its glow is faint copies round the letters, and its scan lines are the letters cut into rows.
/// </summary>
public sealed class DangerSign
{
    /// <summary>Seconds it takes to come and to go.</summary>
    public const double Comes = 0.45, Goes = 0.35;
    /// <summary>How far down the screen its middle is: below what a HUD has at its upper edge (a compass, a horizon), well above the middle.</summary>
    public const double Level = 172;

    private const double High = 74, Row = 3.7, Lit = 0.72;            // of the letters, and of each scan line how much is lit
    private const double HalfStrip = 270, Strip = 11, Pitch = 28;     // of the stripes
    private const double Beside = 58;                                 // from the middle of the word to the middle of a strip
    private const double Slide = 34;                                  // how fast the stripes run, per second
    private const int Shades = 26;                                    // of the shadow behind it, one within the other
    private const double Glitches = 2.7, GlitchFor = 0.08;            // seconds between two jumps of its picture, and how long one lasts

    private static readonly SignShape Word = StencilLetters.Write("DANGER!", High);
    private static readonly SignShape[] Rows = Enumerable.Range(0, (int)Math.Ceiling(High / Row)).Select(i => Word.Between(-High / 2 + i * Row, -High / 2 + (i + Lit) * Row)).ToArray();
    private static readonly SignShape Stripe = new([[(-12, Strip / 2), (-1, -Strip / 2), (12, -Strip / 2), (1, Strip / 2)]]);
    private static readonly SignShape[] Shadow = Enumerable.Range(0, Shades).Select(i => Oval(410 - 10 * i, 138 - 3.8 * i)).ToArray();
    private static readonly SignColour Amber = new(1, 0.70, 0.16), Red = new(1, 0.25, 0.15), Hot = new(1, 0.97, 0.90), Cold = new(0.30, 0.88, 1), Dark = new(0, 0, 0);

    private double _here, _hot, _beat, _clock;

    /// <summary>There is something of it to see.</summary>
    public bool Seen => _here > 0;

    /// <param name="on">Whether it is to be there (<see cref="BackAlarm.On"/>).</param>
    /// <param name="urgency">See <see cref="BackAlarm.Urgency"/>: from amber to red, and beating faster.</param>
    public void Step(double seconds, bool on, double urgency)
    {
        seconds = Math.Clamp(seconds, 0, 0.1);
        if (!Seen)
            (_hot, _beat, _clock) = (urgency, 0, 0);
        _here = Math.Clamp(_here + (on ? seconds / Comes : -seconds / Goes), 0, 1);
        _hot += (urgency - _hot) * (1 - Math.Exp(-4 * seconds));
        _beat += seconds * (0.9 + 0.8 * _hot); // (never as fast as could trouble anybody who can't bear flashes: that begins at three a second)
        _clock += seconds;
    }

    /// <param name="x">Its middle.</param>
    /// <param name="line">What it says below the word.</param>
    /// <param name="below">And below that.</param>
    public void Draw(ISignCanvas on, double x, double y, string line, string below)
    {
        if (!Seen)
            return;
        double there = Smooth(_here), beat = 0.88 + 0.12 * Math.Sin(2 * Math.PI * _beat);
        SignColour colour = Amber.Towards(Red, Smooth(_hot));
        // So that it can be read before anything, the glare of the opening ahead most of all. Without an edge anywhere: it is no panel.
        foreach (SignShape shade in Shadow)
            on.Fill(shade, x, y + 22, Dark.Faded(0.029 * there));
        Strips(on, x, y, there, colour.Towards(Hot, 0.12).Faded(beat));
        Letters(on, x, y, colour, beat);
        double said = Smooth(Math.Clamp((_here - 0.5) / 0.5, 0, 1));
        on.Words(line, x, y + Beside + 15, 24, 5, Hot.Faded(said));
        on.Words(below, x, y + Beside + 48, 19, 1.8, colour.Towards(Hot, 0.45).Faded(said));
    }

    /// <summary>They unroll from the middle, run against each other and fade out at their ends.</summary>
    private void Strips(ISignCanvas on, double x, double y, double there, SignColour colour)
    {
        double half = HalfStrip * there, slid = _clock * Slide % Pitch;
        for (double at = -HalfStrip - Pitch + slid; at <= HalfStrip + Pitch; at += Pitch)
        {
            double ends = Smooth(Math.Clamp((half - Math.Abs(at)) / 90, 0, 1));
            if (ends <= 0)
                continue;
            foreach (int side in new[] { -1, 1 })
            {
                double from = x - side * at, level = y + side * Beside;
                on.Fill(Stripe, from + 1.5, level + 1.5, Dark.Faded(0.28 * ends * there));
                on.Fill(Stripe, from, level, colour.Faded(ends * there));
            }
        }
    }

    private void Letters(ISignCanvas on, double x, double y, SignColour colour, double beat)
    {
        double lit = Smooth(_here);
        Round(on, x, y, 11, colour.Faded(0.022 * lit * beat));
        Round(on, x, y, 6, colour.Faded(0.045 * lit * beat));
        Round(on, x, y, 2.4, colour.Faded(0.10 * lit * beat));
        on.Fill(Word, x, y, colour.Faded(0.50 * lit * beat));
        double roll = _clock / 2.4 % 1 * 1.5 - 0.25; // a brighter band that goes down through it
        (int from, int to, double by) = Glitch();
        for (int i = 0; i < Rows.Length; i++)
        {
            double share = (i + 0.5) / Rows.Length, near = Math.Max(0, 1 - Math.Abs(share - roll) / 0.16);
            // As it comes and goes, its rows light up and go out one by one, in no order.
            double own = Smooth(Math.Clamp((_here * 1.6 - Chance(i, 1)) / 0.6, 0, 1));
            double off = (i >= from && i < to ? by : 0) + (1 - own) * 26 * (Chance(i, 2) - 0.5), parts = 2.6 + 0.9 * Math.Sin(_clock * 1.7 + i * 0.35);
            on.Fill(Rows[i], x + off - parts, y, Cold.Faded(0.42 * own * beat));
            on.Fill(Rows[i], x + off + parts, y, Red.Faded(0.42 * own * beat));
            on.Fill(Rows[i], x + off, y, colour.Towards(Hot, 0.62 - 0.42 * share + 0.4 * near).Faded(own * beat));
        }
    }

    private static void Round(ISignCanvas on, double x, double y, double far, SignColour colour)
    {
        for (int i = 0; i < 8; i++)
            on.Fill(Word, x + far * Math.Cos(i * Math.PI / 4), y + far * Math.Sin(i * Math.PI / 4), colour);
    }

    /// <summary>Now and then some of its rows jump aside for a moment, as a bad picture does.</summary>
    private (int From, int To, double By) Glitch()
    {
        int turn = (int)(_clock / Glitches);
        double at = turn * Glitches + (0.4 + 0.5 * Chance(turn, 3)) * Glitches;
        if (_clock < at || _clock > at + GlitchFor)
            return default;
        int from = (int)(Chance(turn, 4) * (Rows.Length - 5));
        return (from, from + 3 + (int)(3 * Chance(turn, 5)), Chance(turn, 6) < 0.5 ? -9 : 9);
    }

    private static SignShape Oval(double halfWide, double halfHigh) =>
        new([Enumerable.Range(0, 40).Select(i => i * Math.PI / 20).Select(a => (halfWide * Math.Cos(a), halfHigh * Math.Sin(a))).ToArray()]);

    private static double Smooth(double k) => k * k * (3 - 2 * k);

    /// <summary>The same number between 0 and 1 for the same two every time.</summary>
    private static double Chance(int i, int of)
    {
        double k = Math.Sin(i * 12.9898 + of * 78.233) * 43758.5453;
        return k - Math.Floor(k);
    }
}
