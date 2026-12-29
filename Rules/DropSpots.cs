using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where everybody comes out who drops out of a tunnel that is shut on them: at the share of the way they have behind them, and never
/// in each other. Places are given out from front to back; each is kept with its ship's size, also while room is still being looked for
/// there, and whoever would come too near goes further back along the way, or beside it where the way begins.
/// </summary>
public sealed class DropSpots
{
    private const double Gap = 20;
    private readonly Dictionary<long, (Vector3D At, double Radius, double Until)> _kept = new();

    /// <summary>Whether somebody still in the tunnel drops out. Whoever is nearly at the exit, or waits for their turn there, comes out of it as planned.</summary>
    /// <param name="opens">How long the openings take to form that they drop out through: nobody waits longer for a new one than for the old.</param>
    public static bool Drops(bool riding, double secondsLeft, double opens = 0) => riding && secondsLeft >= Math.Max(Voyage.NearlyThere, opens);

    /// <summary>The radius of the opening that forms for one party alone: two and a half times as wide as it is, but no wider than its tunnel, which it fits.</summary>
    public static double Opening(double width, double tunnel) => Math.Min(Math.Max(10, 1.25 * width), Math.Max(tunnel, 0.6 * width));

    /// <summary>The ball a ship fits in, whichever way it is turned.</summary>
    public static double Ball(double halfLength, double halfWidth) => Math.Sqrt(halfLength * halfLength + halfWidth * halfWidth);

    /// <summary>Whether a ship can come out there without touching anybody else who does.</summary>
    public bool Clear(long id, Vector3D at, double radius) => _kept.All(k => k.Key == id || (k.Value.At - at).Length() > k.Value.Radius + radius + Gap);

    /// <summary>Gives out the place nearest to where they are, and keeps it.</summary>
    /// <param name="at">Where the middle of the ship is on its way.</param>
    /// <param name="way">Which way it goes.</param>
    /// <param name="back">How far it can go back along it, in metres.</param>
    public Vector3D Keep(long id, Vector3D at, Vector3D way, double back, double radius)
    {
        way = Vector3D.Normalize(way);
        double step = Math.Max(5, radius / 2);
        Vector3D place = at;
        for (double far = 0; far <= back; far += step)
            if (Clear(id, place = at - way * far, radius))
                return Hold(id, place, radius);
        // The way begins here: beside it then, round and round and further out.
        Vector3D across = Vector3D.Normalize(Vector3D.Cross(way, Math.Abs(way.Y) < 0.9 ? Vector3D.Up : Vector3D.Right)), up = Vector3D.Cross(across, way);
        for (int ring = 1; ring < 200; ring++)
            for (int side = 0; side < 6 * ring; side++)
            {
                double angle = 2 * Math.PI * side / (6 * ring);
                Vector3D beside = place + (across * Math.Cos(angle) + up * Math.Sin(angle)) * (ring * Math.Max(step, radius));
                if (Clear(id, beside, radius))
                    return Hold(id, beside, radius);
            }
        return Hold(id, place, radius);
    }

    /// <summary>Keeps a place that room was found at.</summary>
    public Vector3D Hold(long id, Vector3D at, double radius)
    {
        _kept[id] = (at, radius, double.PositiveInfinity);
        return at;
    }

    /// <summary>They are out: the place is kept a moment longer, for whoever looks for room there without having seen them.</summary>
    public void Out(long id, double until)
    {
        if (_kept.TryGetValue(id, out var kept))
            _kept[id] = kept with { Until = until };
    }

    public void Tick(double now)
    {
        if (_kept.Count > 0)
            foreach (long over in _kept.Where(k => k.Value.Until <= now).Select(k => k.Key).ToList())
                _kept.Remove(over);
    }

    /// <summary>The nearest spot outside of planets' pull and safe zones. Itself, if it is in none.</summary>
    /// <param name="closed">Where nobody may be put.</param>
    public static Vector3D Outside(Vector3D at, double radius, IReadOnlyCollection<(Vector3D Centre, double Radius)> closed)
    {
        for (int i = 0; i < 20; i++)
        {
            (Vector3D Centre, double Radius)? hit = closed.Where(c => (c.Centre - at).Length() < c.Radius + radius).Select(c => ((Vector3D, double)?)c).FirstOrDefault();
            if (hit is not { } ball)
                return at;
            Vector3D from = at - ball.Centre;
            at = ball.Centre + (from.Length() > 1e-3 ? Vector3D.Normalize(from) : Vector3D.Up) * ((ball.Radius + radius) * (1 + 0.02 * i) + Gap); // (a little further each time: two that overlap must not send it to and fro)
        }
        return at;
    }
}
