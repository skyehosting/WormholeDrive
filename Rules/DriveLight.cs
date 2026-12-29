namespace WormholeDrive.Rules;

/// <summary>The colour a drive's lights have: dark, light blue, orange, red. (The numbers are the shader's too: DriveLight.hlsl.)</summary>
public enum Lamp { Off, Ready, Active, Recharging }

/// <summary>How a drive stands, as far as its lights go. The shares run from 0 to 1, and 1 is as it has to be for the next wormhole.</summary>
/// <param name="On">It works, and is the one that counts on its ship.</param>
/// <param name="Busy">It plots a wormhole or holds one open.</param>
/// <param name="Cooled">How far its core has cooled since it was hottest.</param>
/// <param name="Rested">How much of its pause after a wormhole is over.</param>
/// <param name="Charged">What it holds of what its next wormhole costs.</param>
public readonly record struct DriveStands(bool On, bool Busy, double Cooled, double Rested, double Charged);

/// <summary>What the lights of a drive with a model of our own show: its colour, how far its gauge is filled, and how far it is set to go.</summary>
/// <param name="Full">Of <see cref="Steps"/>.</param>
public readonly record struct DriveLight(Lamp Lamp, int Full, int Km)
{
    /// <summary>The lights round its mirror.</summary>
    public const int Steps = 40;
    /// <summary>As much as there is room for in the number the shader is told; a drive can't be set to go further than 100,000 km (<see cref="WormholeConfig.Sane"/>).</summary>
    public const int MostKm = 131_071;

    public static DriveLight Of(DriveStands now, double km)
    {
        int far = (int)Math.Clamp(Math.Round(double.IsFinite(km) ? km : 0), 0, MostKm);
        if (!now.On)
            return new DriveLight(Lamp.Off, 0, far);
        if (now.Busy)
            return new DriveLight(Lamp.Active, Steps, far);
        // (It is ready once the last of them is: the gauge shows the one that is furthest behind.)
        double least = Math.Min(now.Cooled, Math.Min(now.Rested, now.Charged));
        return least >= 1 ? new DriveLight(Lamp.Ready, Steps, far) : new DriveLight(Lamp.Recharging, (int)(Math.Clamp(double.IsFinite(least) ? least : 0, 0, 1) * Steps), far);
    }

    /// <summary>
    /// All of it in one number, as the shader reads it (DriveLight.hlsl, Read). It takes the place of the number that turns the picture on a
    /// panel of the game's, which goes by 1, 2 and 3: the highest bit in use is always set, so that it is never one of those.
    /// </summary>
    public int Told(bool onGlass) => (int)Lamp & 3 | Math.Clamp(Full, 0, Steps) << 2 | Math.Clamp(Km, 0, MostKm) << 8 | (onGlass ? 1 << 25 : 0) | 1 << 26;
}
