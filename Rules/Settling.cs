namespace WormholeDrive.Rules;

/// <summary>
/// How far the tunnel has drifted from where the player's ship went in to the middle of it: from 0 to 1 in three seconds, as it always did. Only where
/// another ship came in beside it, and there is no room for that between the player's hull in the middle and the wall, the tunnel waits until it has
/// fallen back or drawn ahead (<see cref="FlyOn{T}.Squeezes"/>).
/// </summary>
public sealed class Settling
{
    private const double Takes = 3, Gently = 2, Spare = 1.5; // seconds; how fast it stops and starts again; seconds before the trip is over it has settled in any case
    private double _waited, _goes = 1;
    private bool _begun;

    public void Forget() => (_waited, _goes, _begun) = (0, 1, false);

    /// <param name="t">Seconds since the ship was taken in; <paramref name="dt"/>: since the last frame.</param>
    /// <param name="seconds">How long the trip is.</param>
    public double At(double t, double dt, double seconds, bool wait)
    {
        double to = wait && _waited < seconds - Takes - Spare ? 0 : 1;
        _goes = _begun ? _goes + Math.Clamp(to - _goes, -Gently * dt, Gently * dt) : t < 0.5 ? to : 1;
        (_begun, _waited) = (true, _waited + (1 - _goes) * (t - _waited < Takes ? dt : 0));
        double k = Math.Clamp((t - _waited) / Takes, 0, 1);
        return k * k * (3 - 2 * k);
    }
}
