namespace WormholeDrive.Rules;

/// <summary>Which of the tunnel's shaders a stretch of the trip needs: each holds only what can be seen there, so it runs faster.</summary>
public enum TunnelPart
{
    /// <summary>The Classic tunnel, wherever.</summary>
    Classic,
    /// <summary>Citizen by an end, where it gives way to Classic's clouds: it can draw all of the Citizen tunnel.</summary>
    CitizenEnd,
    /// <summary>Citizen with its ends in sight, but far enough off that there is nothing of Classic in it.</summary>
    CitizenDeep,
    /// <summary>Citizen with both ends out of sight: most of a long trip.</summary>
    CitizenFar,
}

/// <summary>Picks it, from the very numbers the shader is told (TunnelRoute.PackSize and Pack), so the two always agree.</summary>
public static class TunnelParts
{
    public static readonly IReadOnlyList<TunnelPart> Classic = [TunnelPart.Classic], Citizen = [TunnelPart.CitizenEnd, TunnelPart.CitizenDeep, TunnelPart.CitizenFar];

    /// <summary>How near an end may be before Classic's clouds are wanted, in radii: they begin 26 from it (TunnelTo in WormholeField.hlsli), and this comes a moment sooner.</summary>
    private const double Clouds = 28;

    public static TunnelPart For(bool citizen, float size, uint state)
    {
        if (!citizen)
            return TunnelPart.Classic;
        bool inTheLane = (BitConverter.SingleToInt32Bits(size) & 0xFC) != 0; // (out in the world there is an end right there, and the numbers mean other things)
        uint end = state >> 18;
        return !inTheLane || end < Clouds * 160 ? TunnelPart.CitizenEnd : end < (1 << 14) - 1 ? TunnelPart.CitizenDeep : TunnelPart.CitizenFar;
    }
}
