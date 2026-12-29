namespace WormholeDrive.Rules;

/// <summary>
/// The low 14 bits of a mouth's per-object colour (Game/Effects/MouthView.cs), which WormholePixel.hlsl reads back as numbers.
/// Bits 0-11 say where in its life the mouth is: its stage, 0 to 2.6, in 3072 steps. While it holds open the stage is exactly 1,
/// and the steps above those say so: 3072 and up is "held open", and the rest of that number says how deep the ship passing
/// through it reaches, so that its mask can stand just behind that ship instead of far behind it. Bits 12-13 say how much of
/// the mask is drawn while it fades in or out: a quarter for each step (see <see cref="MaskFade"/>).
/// </summary>
public static class MouthBits
{
    /// <summary>The stage is told in this many steps between 0 and <see cref="MostStage"/>.</summary>
    public const int StageSteps = 3071;
    public const double MostStage = 2.6;
    /// <summary>From here up the stage is exactly 1, and what is above this says how deep the passing ship reaches.</summary>
    public const uint HeldOpen = 3072;
    /// <summary>How finely that depth is told: in eighths of a radius (as <see cref="Wake.PackRoom"/> tells the shroud's room).</summary>
    public const double DeepSteps = 7.875;

    /// <param name="stage">Where in its life it is (<see cref="MouthCycle.ShownStage"/>).</param>
    /// <param name="fadeLevel">How much of its mask is drawn while it fades: 0 a quarter, 3 all of it (<see cref="MaskFade.Level"/>).</param>
    /// <param name="passingDeep">How deep the ship passing through reaches, in radii, 0 while it is only coming; null while none does, or nobody knows.</param>
    public static uint Pack(double stage, int fadeLevel = 3, double? passingDeep = null)
    {
        uint low;
        if (stage == 1)
            low = HeldOpen + (passingDeep is { } deep && double.IsFinite(deep) ? (uint)Math.Clamp(Math.Ceiling(Math.Max(0, deep) * DeepSteps), 1, 63) : 0);
        else
            low = (uint)Math.Round(Math.Clamp(double.IsFinite(stage) ? stage : 0, 0, MostStage) / MostStage * StageSteps);
        return low | (uint)Math.Clamp(fadeLevel, 0, 3) << 12;
    }

    /// <summary>The stage read back, as the shader does.</summary>
    public static double Stage(uint bits) => (bits & 0xFFF) >= HeldOpen ? 1 : (bits & 0xFFF) / (double)StageSteps * MostStage;

    /// <summary>How deep the passing ship reaches, read back as the shader does: 0 if that isn't told.</summary>
    public static double PassingDeep(uint bits) => (bits & 0xFFF) >= HeldOpen ? ((bits & 0xFFF) - HeldOpen & 63) / DeepSteps : 0;

    /// <summary>How much of the mask is drawn, read back: 0.25 to 1.</summary>
    public static double Share(uint bits) => (((bits >> 12) & 3) + 1) / 4.0;
}
