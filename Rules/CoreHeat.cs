namespace WormholeDrive.Rules;

/// <summary>How hot a drive's core is, in degrees over normal, and what it is doing about it.</summary>
/// <param name="Degrees">0: cold, ready for the next wormhole.</param>
/// <param name="Climb">Degrees a second it climbs at while nothing cools it; 0 while something does.</param>
/// <param name="Load">How much coolant a degree takes, against a wormhole of the width the rules are for: a wider one heats more of the core.</param>
/// <param name="Tripped">It reached critical where nothing blows up: shut down until it has cooled off by itself.</param>
public readonly record struct HeatState(double Degrees, double Climb = 0, bool Tripped = false, double Load = 1)
{
    public bool Hot => Degrees > 0;
    /// <summary>Its drive is switched off and holds nothing open: it cools by itself. What it was climbing at is kept meanwhile
    /// (<see cref="Climb"/>), so that switching it off and on again wins nobody a fresh minute. Not saved: seen anew each tick.</summary>
    public bool Resting { get; init; }
    /// <summary>It is running away: the alarm sounds.</summary>
    public bool Overloading => Climb > 0 && !Tripped && !Resting;
}

/// <summary>
/// A ship's drive heats up with the length of the wormhole it opens. Hydrogen or ice takes the heat away at a steady rate, and
/// is used up by it. Without either the core runs away: the hotter it was, the sooner it is critical, but never in less than
/// the rules' time.
/// </summary>
/// <param name="rules">As they are for this kind of drive (<see cref="WormholeConfig.For"/>).</param>
public sealed class CoreHeat(WormholeConfig rules)
{
    /// <summary>What opening a wormhole this long adds, in degrees. One alone never brings a cold core to critical.</summary>
    public double ToOpen(double kilometres) => Math.Clamp(Opening(kilometres), 0, 0.9 * rules.CriticalHeat);

    private double Opening(double kilometres) => rules.HeatBase + rules.HeatPer1000Km * Math.Max(0, kilometres) / 1000;

    /// <summary>
    /// Holding a ship's wormhole open goes on heating the core, in degrees a second, with the power that goes through it. (Its width
    /// counts in what each degree takes to cool.) Never more than coolant can keep up with.
    /// </summary>
    public double Holding(double kilometres) => Bearable(rules.HoldHeatPerMW * (rules.ShipHoldBaseMW + rules.ShipHoldMWPer1000Km * Math.Max(0, kilometres) / 1000));

    /// <summary>The same for a station gate, shared by the cores of its two drives.</summary>
    public double HoldingGate(double kilometres) => Bearable(HoldingOf(kilometres));

    private double HoldingOf(double kilometres) => rules.StationHoldHeatPerMW * (rules.GateHoldBaseMW + rules.GateHoldMWPer1000Km * Math.Max(0, kilometres) / 1000);

    /// <summary>What is still to come, in degrees, until it is cold again.</summary>
    /// <param name="running">Degrees a second an open wormhole adds, for this many more <paramref name="seconds"/>.</param>
    public static double ToCome(HeatState now, double running, double seconds) => now.Degrees + (running > 0 ? running * Math.Max(0, seconds) : 0); // (0 a second without end is still 0)

    /// <summary>Whether a gate that isn't cooled has to shut itself down now, while there is time.</summary>
    public bool MustShut(HeatState now) => rules.GateFailsafe && ShutsIn(now) <= 0;

    /// <summary>Seconds until the failsafe of a gate's drive shuts it down; null while it isn't running away.</summary>
    public double? ShutsIn(HeatState now) => Left(now) is { } left ? left - 0.5 * rules.OverloadSeconds : null;

    private double Bearable(double degrees) => Math.Min(degrees, 0.8 * rules.Drive.CoolingPerSecond);

    /// <summary>The same with what a wormhole this wide asks of the coolant.</summary>
    public HeatState Opened(double kilometres, double mouthMetres) => new(ToOpen(kilometres), Load: Load(mouthMetres));

    /// <summary>
    /// What opening a station gate does to the cores of its two drives together. Gates reach as far as anybody builds them, but a core
    /// gets no hotter than it can bear (<see cref="ToOpen"/>): beyond that each degree takes more coolant, so a longer one always costs more.
    /// </summary>
    public HeatState OpenedGate(double kilometres, double gateMetres) => new(ToOpen(kilometres), Load: Load(gateMetres) * Beyond(Opening(kilometres), ToOpen(kilometres)));

    /// <summary>The same for holding one: how much coolant each degree of <see cref="HoldingGate"/> takes.</summary>
    public double GateLoad(double kilometres, double gateMetres) => Load(gateMetres) * Beyond(HoldingOf(kilometres), HoldingGate(kilometres));

    private static double Beyond(double whole, double borne) => borne > 0 ? Math.Max(1, whole / borne) : 1;

    /// <summary>A core that an open wormhole goes on heating: each degree it adds brings the coolant it takes with it.</summary>
    /// <param name="made">Degrees added now, each taking this much coolant (<paramref name="load"/>).</param>
    public static HeatState Mixed(HeatState now, double made, double load) =>
        now.Degrees + made > 0 ? now with { Load = (now.Degrees * now.Load + made * load) / (now.Degrees + made) } : now with { Load = load };

    public double Load(double mouthMetres) => Math.Pow(Math.Max(1, mouthMetres) / rules.OpenReferenceMetres, rules.CoolantSizeExponent);

    /// <summary>Hydrogen (litres) and ice it would take to cool this off, either one by itself.</summary>
    public (double Hydrogen, double Ice) Coolant(HeatState heat) => (heat.Degrees * heat.Load * rules.HydrogenPerDegree, heat.Degrees * heat.Load * rules.IcePerDegree);

    /// <summary>How long a core this hot has, left to itself, in seconds.</summary>
    public double Patience(double degrees) => rules.OverloadSeconds * (2 - Math.Clamp(degrees / rules.CriticalHeat, 0, 1));

    /// <summary>How many degrees there are to take away in this step.</summary>
    /// <param name="running">Degrees a second that are being added meanwhile.</param>
    public double Wanted(HeatState now, double seconds, double running = 0) => now.Tripped ? 0 : Math.Min(now.Degrees + Math.Max(0, running) * seconds, rules.Drive.CoolingPerSecond * seconds);

    /// <param name="taken">What the coolant at hand took away, up to <see cref="Wanted"/>.</param>
    /// <param name="critical">It has just reached critical.</param>
    /// <param name="running">Degrees a second that an open wormhole adds meanwhile.</param>
    public HeatState Step(HeatState now, double taken, double seconds, out bool critical, double running = 0)
    {
        critical = false;
        if (seconds <= 0)
            return now;
        double made = Math.Max(0, running) * seconds;
        if (now.Degrees <= 0 && made <= 0)
            return default;
        if (now.Tripped)
            return Cooler(now, RestsBy * seconds);
        double wanted = Wanted(now, seconds, running), missing = wanted <= 0 ? 0 : Math.Clamp(1 - taken / wanted, 0, 1);
        if (missing < 0.02)
            return now.Degrees + made - taken is var left and > 0 ? now with { Degrees = left, Climb = 0 } : made > 0 ? now with { Degrees = 0, Climb = 0 } : default;
        double climb = now.Climb > 0 ? now.Climb : (rules.CriticalHeat - now.Degrees) / Patience(now.Degrees);
        // (What runs away climbs at its own pace, whatever the wormhole adds: nobody has less time than the rules say.)
        HeatState next = now with { Degrees = now.Degrees + climb * missing * seconds + made * (1 - missing) - taken, Climb = climb };
        if (next.Degrees <= 0)
            return default;
        if (next.Degrees < rules.CriticalHeat)
            return next;
        critical = true;
        return new HeatState(rules.CriticalHeat, 0, Tripped: true, now.Load);
    }

    /// <summary>What a core loses by itself, in degrees a second: a quarter of what coolant takes.</summary>
    public double RestsBy => rules.Drive.CoolingPerSecond / 4;

    /// <summary>A core whose drive is switched off: no coolant, no climbing, and it can't become critical.</summary>
    public HeatState Rest(HeatState now, double seconds) => Cooler(now with { Resting = true }, RestsBy * Math.Max(0, seconds));

    /// <summary>Seconds until it is critical; null while it isn't running away.</summary>
    public double? Left(HeatState now) => now.Overloading ? Math.Max(0, (rules.CriticalHeat - now.Degrees) / now.Climb) : null;

    private static HeatState Cooler(HeatState now, double by) => now.Degrees - by <= 0 ? default : now with { Degrees = now.Degrees - by };
}
