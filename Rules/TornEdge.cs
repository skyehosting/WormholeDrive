using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The edge of a mouth as it tears open and as it shrinks: where it stands each way round, and what it has passed over since it
/// was last looked at.
/// The shader draws the same edge (WormholeField.hlsli, EdgeRadius), so what it is seen to touch is what it touches.
/// </summary>
public readonly record struct TornEdge(double Radius, int Seed)
{
    /// <summary>From this stage on it is as good as shut: whatever is still half way through is cut here, in the flash.</summary>
    public const double CutsAt = 1.96;
    /// <summary>It goes off at one place and then leaves that part of itself alone for a while.</summary>
    public const int Sectors = 16;
    public const double SectorRests = 1.6, BetweenBlasts = 0.3;
    /// <summary>The most blasts a ring sets off each time it opens or closes: enough to wreck what is in its way, not to leave nothing of it.</summary>
    public const int Most = 14;
    /// <summary>Taken out this much to either side of the cut, no two blocks still touch across it, however the ship is turned.</summary>
    public const double Kerf = 0.25;

    /// <summary>How far out the edge is at a stage, in metres.</summary>
    /// <param name="angle">Round from the opening's right towards its top, in radians.</param>
    public double Edge(double stage, double angle)
    {
        double turns = angle / (2 * Math.PI) + MouthCycle.KnotHash(Seed, 99, 0);
        double f = (turns - Math.Floor(turns)) * MouthCycle.Knots;
        int one = Math.Min((int)f, MouthCycle.Knots - 1);
        double w = f - one;
        w = w * w * (3 - 2 * w);
        double a = MouthCycle.KnotRadius(one, stage, Seed), b = MouthCycle.KnotRadius((one + 1) % MouthCycle.Knots, stage, Seed);
        return Radius * (a + (b - a) * w);
    }

    /// <summary>Whether the edge went over something between two stages, on its way out or in, or stands on it.</summary>
    /// <param name="middle">How far out its middle is.</param>
    /// <param name="half">How far it reaches from there.</param>
    public bool Meets(double before, double now, double angle, double middle, double half)
    {
        double was = Edge(before, angle), stands = Edge(now, angle);
        return Math.Max(was, stands) >= middle - half && Math.Min(was, stands) <= middle + half;
    }

    /// <summary>
    /// The blocks a closing edge takes out of a ship: none unless there is some of it on either side (else it stands beside the opening, or
    /// only just touches it), and none if just one of them may not be damaged. Half a cut would leave a ship hanging in the opening.
    /// </summary>
    /// <param name="near">What of the ship is within the opening.</param>
    /// <param name="spared">Whether nothing may damage a block, as in the game's safe zones. Only asked of those in the way.</param>
    public static List<T> Seam<T>(IReadOnlyCollection<T> near, Func<T, (double Depth, double Gap)> where, Func<T, bool> spared)
    {
        List<T> seam = near.Where(b => where(b).Gap <= Kerf).ToList();
        bool through = near.Any(b => where(b) is { Depth: > 0, Gap: > Kerf }) && near.Any(b => where(b) is { Depth: < 0, Gap: > Kerf });
        return through && !seam.Exists(b => spared(b)) ? seam : [];
    }

    public static int Sector(double angle) => (int)((angle / (2 * Math.PI) + 2) * Sectors) % Sectors;

    /// <summary>How far a block is from a plane at its nearest, seen from its grid; 0 or less when the plane goes through it.</summary>
    /// <param name="depth">Of its middle.</param>
    public static double Gap(double depth, Vector3D axis, Vector3D half) =>
        Math.Abs(depth) - (Math.Abs(axis.X) * half.X + Math.Abs(axis.Y) * half.Y + Math.Abs(axis.Z) * half.Z);
}
