namespace WormholeDrive.Rules;

/// <summary>
/// How often the graphics card runs the Citizen tunnel's shader (effects.json TunnelShading): once for every pixel, or, where the card can,
/// once for every two side by side, which is about half the work. "Auto" is full until <see cref="TunnelDetail"/> finds that the card can't keep up.
/// </summary>
public static class TunnelShading
{
    public const string Auto = "Auto", Full = "Full", Half = "Half";

    /// <summary>A setting as written (any case, or nonsense): one of the three, Auto if it is none.</summary>
    public static string Named(string? written) => 
        new[] { Full, Half }.FirstOrDefault(n => string.Equals(written?.Trim(), n, StringComparison.OrdinalIgnoreCase)) ?? Auto;

    /// <summary>Whether it is to be half now. Where it is left to us it goes with the detail: never with High, always with Low, else as the card needs it.</summary>
    /// <param name="needed">What <see cref="TunnelDetail.Halved"/> says.</param>
    public static bool IsHalf(string shading, string detail, bool needed) => shading switch
    {
        Half => true,
        Full => false,
        _ => detail == TunnelDetail.Low || (detail == TunnelDetail.Auto && needed),
    };
}
