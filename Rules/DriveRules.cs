namespace WormholeDrive.Rules;

/// <summary>What sets one kind of drive apart. Everything not named here is the same for all of them. Each ship drive has a record of its own
/// with its numbers, so that what a file leaves out is as the mod has it for that drive.</summary>
public record DriveRules
{
    /// <summary>Its longest jump.</summary>
    public double MaxKm { get; init; }
    /// <summary>How long its trips take for every 1,000 km, before <see cref="WormholeConfig.TravelTime"/>.</summary>
    public double SecondsPer1000Km { get; init; }
    /// <summary>The widest wormhole it can open. Its store holds what that takes over its longest jump (<see cref="PowerPrice.Store"/>).</summary>
    public double MaxWormholeMetres { get; init; }
    public double ChargeMW { get; init; }
    public double CapacitorMWh { get; init; }
    /// <summary>What a wormhole costs it (<see cref="PowerPrice"/>), and how hot it gets, against the prices the rules have for all.</summary>
    public double PowerFactor { get; init; } = 1;
    public double HeatFactor { get; init; } = 1;
    /// <summary>Degrees its coolant takes away each second.</summary>
    public double CoolingPerSecond { get; init; }

    /// <summary>The rules of a world as they are for this drive.</summary>
    public WormholeConfig In(WormholeConfig world) => world with
    {
        Drive = this, ShipMinKm = Math.Min(world.ShipMinKm, MaxKm), MaxMouthMetres = Math.Max(world.MinMouthMetres, Math.Min(world.MaxMouthMetres, MaxWormholeMetres)),
        HeatBase = world.HeatBase * HeatFactor, HeatPer1000Km = world.HeatPer1000Km * HeatFactor, HoldHeatPerMW = world.HoldHeatPerMW * HeatFactor,
    };

    /// <summary>See <see cref="DriveRulesExtensions.Sane"/>.</summary>
    internal DriveRules Within(DriveRules made)
    {
        static double Within(double value, double low, double high, double otherwise) => double.IsFinite(value) ? Math.Clamp(value, low, high) : otherwise;
        return this with
        {
            MaxKm = Within(MaxKm, 1, 100_000, made.MaxKm), SecondsPer1000Km = Within(SecondsPer1000Km, 0.1, 3600, made.SecondsPer1000Km),
            MaxWormholeMetres = Within(MaxWormholeMetres, 5, 5000, made.MaxWormholeMetres),
            ChargeMW = Within(ChargeMW, 0.1, 10_000, made.ChargeMW), CapacitorMWh = Within(CapacitorMWh, 0, 10_000, made.CapacitorMWh),
            PowerFactor = Within(PowerFactor, 0, 100, made.PowerFactor), HeatFactor = Within(HeatFactor, 0, 100, made.HeatFactor),
            CoolingPerSecond = Within(CoolingPerSecond, 0.01, 1e5, made.CoolingPerSecond),
        };
    }
}

public static class DriveRulesExtensions
{
    /// <summary>Holds every number inside what the mod can work with.</summary>
    /// <param name="read">As it stands in a file; null if it isn't there.</param>
    /// <param name="made">As the mod has it: what counts where a number is none.</param>
    public static T Sane<T>(this T? read, T made) where T : DriveRules => (T)(read ?? made).Within(made);
}
