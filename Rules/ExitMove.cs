using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The last look at an exit that nobody has seen yet, before it opens: somebody may have built or parked there since it was found. If
/// it is clear no longer, it moves to the nearest clear place within a kilometre; if there is none it stays, and whoever comes out
/// goes through what stands there, as at any other exit.
/// </summary>
public sealed class ExitMove(Vector3D centre, Vector3D axis, Arrival arrival, Random chance)
{
    private const double Within = 1000, Same = 1; // metres
    private const int MostLooks = 4;

    private int _looks;
    private Vector3D? _elsewhere, _moved;

    /// <summary>Where it opens: where it was, or its new place.</summary>
    public Vector3D Centre => _moved ?? centre;
    /// <summary>Nothing more to look at.</summary>
    public bool Done { get; private set; }

    /// <summary>The place to look at next; null when it is <see cref="Done"/>.</summary>
    public Vector3D? Next(Surroundings around)
    {
        if (!Done && _looks++ > 0)
        {
            if (_looks <= MostLooks && Nearest(around) is { } near)
                _elsewhere = near;
            else
                Done = true;
        }
        return Done ? null : At;
    }

    /// <summary>What a look at that place came to.</summary>
    /// <param name="shift">How far the nearest room is from where it was looked for.</param>
    public void Take(LookAnswer answer, Vector3D shift, Surroundings around)
    {
        if (Done || answer != LookAnswer.Clear || !arrival.Fine(At + shift, axis, around))
            return;
        if ((At + shift - centre).Length() > Same)
            _moved = At + shift;
        Done = true;
    }

    private Vector3D At => _elsewhere ?? centre;

    /// <summary>The nearest of a handful of places round it that are good by everything that costs nothing.</summary>
    private Vector3D? Nearest(Surroundings around)
    {
        Vector3D? best = null;
        double least = Within;
        for (int i = 0; i < Arrival.Throws; i++)
        {
            var way = new Vector3D(chance.NextDouble() - 0.5, chance.NextDouble() - 0.5, chance.NextDouble() - 0.5);
            double far = 150 * _looks + (Within - 150 * _looks) * chance.NextDouble();
            if (far < least && way.LengthSquared() > 1e-4 && centre + Vector3D.Normalize(way) * far is var at && arrival.Fine(at, axis, around))
                (best, least) = (at, far);
        }
        return best;
    }
}
