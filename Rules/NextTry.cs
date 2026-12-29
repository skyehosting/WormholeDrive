namespace WormholeDrive.Rules;

/// <summary>When something that failed is tried again: not at once, over and over, but after a pause.</summary>
/// <param name="pause">How many seconds.</param>
public sealed class NextTry(double pause)
{
    private double _from = double.NegativeInfinity;

    /// <param name="now">The time, in seconds from whenever; it never goes back.</param>
    public bool Due(double now) => now >= _from;

    public void Failed(double now) => _from = now + pause;
}
