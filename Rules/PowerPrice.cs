namespace WormholeDrive.Rules;

/// <summary>
/// What wormholes cost. Energy in kWh and power in kW: the game counts stored electricity in kJ, and 1 kWh is 3,600 of them.
/// For scale: the game's 2.5 m battery holds 4,000 kWh, its 2.5 m reactor makes 20,000 kW and its 7.5 m one 160,000 kW.
/// </summary>
/// <param name="config">As they are for the drive that opens it (<see cref="WormholeConfig.For"/>); for a gate any will do.</param>
public sealed class PowerPrice(WormholeConfig config)
{
    public const double KilojoulesPerKwh = 3600;

    /// <summary>Taken at once when a ship opens a wormhole this long and this wide.</summary>
    public double ToOpen(double kilometres, double mouthMetres) => config.Drive.PowerFactor * Opening(kilometres, mouthMetres);

    /// <summary>The same whoever opens it.</summary>
    private double Opening(double kilometres, double mouthMetres) =>
        1000 * config.PowerFactor * (config.OpenBaseMWh + config.OpenMWhPer1000Km * Math.Pow(Math.Max(0, kilometres) / 1000, config.OpenDistanceExponent))
             * Math.Pow(Math.Max(1, mouthMetres) / config.OpenReferenceMetres, config.OpenSizeExponent);

    /// <summary>Drawn all the while a ship's wormhole stands open, in kW: the further it reaches and the wider it is, the more it takes to keep it from falling shut.</summary>
    public double ToHold(double kilometres, double mouthMetres) =>
        1000 * config.PowerFactor * config.Drive.PowerFactor * (config.ShipHoldBaseMW + config.ShipHoldMWPer1000Km * Math.Max(0, kilometres) / 1000)
             * Math.Pow(Math.Max(1, mouthMetres) / config.OpenReferenceMetres, config.ShipHoldSizeExponent);

    /// <summary>What it takes to hold a ship's wormhole open for so long, in kWh. Put by as it opens, so it never falls shut on anyone for want of power.</summary>
    public double ToHold(double kilometres, double mouthMetres, double seconds) => ToHold(kilometres, mouthMetres) * Math.Max(0, seconds) / 3600;

    /// <summary>
    /// How much a ship's drive holds: the rules' figure, but never less than its widest wormhole takes over its longest jump. So a full drive
    /// can always make any jump it is built for, whatever a server charges for it, and never holds more for a pilot who wants more.
    /// </summary>
    public double Store()
    {
        double km = config.Drive.MaxKm, metres = config.MaxMouthMetres;
        return Math.Max(1000 * config.Drive.CapacitorMWh, 1.02 * (ToOpen(km, metres) + ToHold(km, metres, config.OpenFor(0))));
    }

    /// <summary>How much one holds that opens a gate: the rules' figure, or what it is set to do if that takes more, with a little over.</summary>
    public double GateStore(double neededKwh) => Math.Max(1000 * config.Drive.CapacitorMWh, double.IsFinite(neededKwh) ? 1.05 * neededKwh : 0);

    /// <summary>Taken at once as a gate to another station opens, from its two drives together (<see cref="SharedLoad"/>).</summary>
    public double ToOpenGate(double kilometres, double gateMetres) => Opening(kilometres, gateMetres) * config.GateOpenCostFactor * new GateThrift(config).Power;

    /// <summary>Drawn all the time while a gate is open, by its two drives together: half each.</summary>
    public double ToHoldGate(double kilometres, double gateMetres) =>
        1000 * config.PowerFactor * new GateThrift(config).Power * (config.GateHoldBaseMW + config.GateHoldMWPer1000Km * Math.Max(0, kilometres) / 1000)
             * Math.Pow(Math.Max(1, gateMetres) / 25, config.GateHoldSizeExponent);
}
