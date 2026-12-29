using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>A ship's shape: a box of 2.5 m blocks, its skin only. z is the way of travel, as Travellers.Hull gives it.</summary>
sealed class Hull
{
    public string Name { get; }
    public double HalfLength { get; }
    public double Width { get; }
    /// <summary>The box's whole diagonal: Boarding.Extent.</summary>
    public double Extent { get; }
    public Bubble Bubble { get; }

    public Hull(string name, double x, double y, double z)
    {
        Name = name;
        HalfLength = z / 2;
        Width = Math.Sqrt(x * x + y * y);
        Extent = Math.Sqrt(x * x + y * y + z * z);
        Bubble = Bubble.Round(Skin(x, y, z));
    }

    /// <summary>The opening this ship's own drive makes: ShipOpener.MouthRadius (2.5 times its width, 20 m wide at least).</summary>
    public double OwnOpening => Math.Max(20, Math.Max(Width, 2) * 2.5) / 2;

    private static List<(Vector3D, double)> Skin(double x, double y, double z)
    {
        int nx = Math.Max(1, (int)Math.Round(x / 2.5)), ny = Math.Max(1, (int)Math.Round(y / 2.5)), nz = Math.Max(1, (int)Math.Round(z / 2.5));
        var all = new List<(Vector3D, double)>();
        for (int a = 0; a < nx; a++)
            for (int b = 0; b < ny; b++)
                for (int c = 0; c < nz; c++)
                    if (a == 0 || b == 0 || c == 0 || a == nx - 1 || b == ny - 1 || c == nz - 1)
                        all.Add((new Vector3D(-x / 2 + 1.25 + 2.5 * a, -y / 2 + 1.25 + 2.5 * b, -z / 2 + 1.25 + 2.5 * c), 2.17));
        return all;
    }
}
