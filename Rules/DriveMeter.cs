namespace WormholeDrive.Rules;

internal static class DriveMeter
{
    internal static string Describe(bool working, double baseKw, double flowKw)
    {
        double idle = working ? Math.Max(0, baseKw) : 0;
        double input = working ? Math.Max(0, flowKw) : 0;
        return $"Drive power now: {Power(idle + input)} (base {Power(idle)} + charging / gate {Power(input)})";
    }

    private static string Power(double kw) => kw >= 1000 ? $"{kw / 1000:0.###} MW" : $"{kw:0.##} kW";
}
