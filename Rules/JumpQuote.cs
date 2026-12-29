namespace WormholeDrive.Rules;

/// <summary>
/// What a ship's wormhole costs, as its drive is set now: power by how far, how wide and how long; coolant by how far and how wide.
/// What the ship weighs doesn't matter: it isn't the drive that moves it.
/// </summary>
/// <param name="Metres">How wide the wormhole has to be for the ship.</param>
/// <param name="OpenSeconds">How long it is to stand open.</param>
/// <param name="OpenKwh">To tear it open.</param>
/// <param name="HoldKwh">To hold it for that long.</param>
/// <param name="Heat">What it does to the core, opening and holding together; cold where the rules ask for no cooling.</param>
/// <param name="Hydrogen">Litres that take the heat away again, if it is hydrogen alone.</param>
/// <param name="Ice">The same in ice, if it is ice alone.</param>
public sealed record JumpQuote(double Kilometres, double Metres, double OpenSeconds, double OpenKwh, double HoldKwh, HeatState Heat, double Hydrogen, double Ice)
{
    public double TotalKwh => OpenKwh + HoldKwh;

    /// <summary>How wide the ship is that it is for. 0: not known.</summary>
    public double ShipMetres { get; init; }

    /// <param name="rules">As they are for this kind of drive.</param>
    /// <param name="wantedSeconds">How long its pilot has set it to stand open; 0: as the rules have it.</param>
    /// <param name="shipMetres">How wide the ship is. A tight fit is no bargain: it takes the power of one as wide as that ship usually gets,
    /// or a small drive would haul a large ship for less than the drives made for that.</param>
    public static JumpQuote For(WormholeConfig rules, double kilometres, double metres, double wantedSeconds, double shipMetres = 0)
    {
        double paid = Math.Max(metres, shipMetres * rules.MouthScale);
        var price = new PowerPrice(rules);
        var core = new CoreHeat(rules);
        double open = rules.OpenFor(wantedSeconds);
        HeatState heat = rules.NeedsCooling(station: false) ? core.Opened(kilometres, metres) : default;
        if (heat.Hot)
            heat = heat with { Degrees = heat.Degrees + core.Holding(kilometres) * open };
        (double hydrogen, double ice) = core.Coolant(heat);
        return new JumpQuote(kilometres, metres, open, price.ToOpen(kilometres, paid), price.ToHold(kilometres, paid, open), heat, hydrogen, ice) { ShipMetres = shipMetres };
    }

    /// <summary>What of the holding comes back when it starts to close before its time.</summary>
    public double Unused(double stoodSeconds) => HoldKwh * Math.Clamp(1 - Math.Max(0, stoodSeconds) / Math.Max(OpenSeconds, 1e-3), 0, 1);
}
