namespace WormholeDrive.Rules;

/// <summary>
/// The picture's own clock, by the world's. The world steps 60 times a second, pictures come at their own pace, and what moves by the world's
/// clock alone stands still in one picture and jumps two steps in the next. So the Citizen tunnel's walls run on by the picture's clock (WormholePixel.hlsl), and
/// this says where the two stand to one another. The picture's clock can only be read as it was when the last picture was begun, up to a whole
/// picture ago, and never twice the same: so it is followed slowly, by how far the two are apart and how fast that grows (a world that can't
/// keep up runs behind evenly), and nothing of that shows.
/// </summary>
public sealed class PictureClock
{
    /// <summary>How quickly it is followed, in 1/s: nothing is left of a stumble after some ten seconds.</summary>
    private const double Follows = 0.5;
    /// <summary>Further off than this in one go (a pause, a world loading) it is taken as it is, in seconds.</summary>
    private const double Lost = 0.5;

    private double _apart = double.NaN, _grows, _last;

    /// <summary>Once for every step of the world: what the picture's clock says at that moment.</summary>
    /// <param name="now">The world's clock, in seconds.</param>
    /// <param name="read">The picture's, as last read; not a number where it can't be.</param>
    public double At(double now, double read)
    {
        double off = read - now - _apart, passed = Math.Clamp(now - _last, 0, 0.1);
        _last = now;
        if (!double.IsFinite(off) || Math.Abs(off) > Lost)
            (_apart, _grows) = (read - now, 0);
        else
        {
            _grows += Follows * Follows * off * passed;
            _apart += (_grows + 2 * Follows * off) * passed;
        }
        return now + _apart;
    }
}
