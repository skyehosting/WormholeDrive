namespace WormholeDrive.Rules;

/// <summary>
/// For how long a ship that was put somewhere else goes on being marked as teleported. The game marks one step only, and a player's game
/// looks at no more than the newest step it has heard of: when two or three reach it within one picture, the mark is gone, and it shows the
/// ship half way between here and there for a moment. Ships docked to each other are then shifted against each other for good.
/// </summary>
/// <param name="now">When it was moved, in seconds.</param>
public sealed class KeptMark(double now)
{
    /// <summary>Longer than any one picture takes, in seconds.</summary>
    public const double Seconds = 0.25;
    /// <summary>And no fewer steps of the world than this, should it stutter just then.</summary>
    public const int Steps = 15;

    private int _steps;

    /// <summary>Once every step after it.</summary>
    /// <returns>Whether it is marked in this step too.</returns>
    public bool Step(double at) => ++_steps <= Steps || at - now is >= 0 and < Seconds;
}
