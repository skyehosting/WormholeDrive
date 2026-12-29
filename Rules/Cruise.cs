namespace WormholeDrive.Rules;

/// <summary>
/// How fast a tunnel itself flies (WormholeConfig.CruiseSpeed), as far as a player's game can know it: all speeds in a lane are counted from
/// that. A server from 0.8.23 on tells it with the player's own trip (RideNews.SpeedIn less Still.SpeedIn). From an older one it is read off a
/// ship that was taken in with nobody ahead: that takes up the tunnel's speed and keeps it. Until then it is what every server has as it comes.
/// </summary>
public sealed class Cruise
{
    private const double Usual = 100, ReadFor = 1; // m/s; seconds: read for so long after it has taken the speed up, and not later, when it may be running on ahead

    private bool _told;

    public double Speed { get; private set; } = Usual;

    public void Told(double speed) => (Speed, _told) = (speed, true);

    /// <summary>What a ship with nobody ahead of it tells, by its speed so long after it was taken in.</summary>
    /// <param name="seconds">How long its trip is, or about that.</param>
    public void Read(double speed, double age, double seconds, double speedIn)
    {
        if (_told || !(age > CatchUp.Tells && age < 1.5 + ReadFor))
            return;
        double k = 1 - Math.Clamp(age / Math.Min(1.5, 0.25 * seconds), 0, 1);
        Speed = (speed - speedIn * k * k) / (1 - k * k);
    }
}
