namespace WormholeDrive.Rules;

/// <summary>Where a ship's drive goes when it is told to open: as far ahead as its slider says, to a place, or a part of the way towards one.</summary>
public enum JumpAim { Ahead, Place, Towards }

/// <summary>Whether a place can be jumped to at all, going by how far it is.</summary>
public enum InReach { Yes, TooNear, TooFar }

/// <summary>
/// How far a drive's next jump goes. The one answer that its price, its charging, its coolant and its panel all go by, so that none of
/// them ever speaks of another jump than the others.
/// </summary>
/// <param name="Kilometres">How far, as it is paid for. To a place that is rounded up (<see cref="RoughKm"/>).</param>
public readonly record struct NextJump(JumpAim Aim, double Kilometres)
{
    /// <summary>To a place: how far that is along the way there, in kilometres.</summary>
    public double Whole { get; init; }
    public InReach Reach { get; init; }
    /// <summary>How far it goes along that way: all of it, or a leg.</summary>
    public double Along { get; init; }

    /// <summary>A leg ends within this much of its point, and the drive's reach has to be enough for that too.</summary>
    public static double Slack(WormholeConfig rules) => Math.Min(5, 0.05 * rules.Drive.MaxKm);

    /// <summary>Straight ahead, as far as the slider in its panel says.</summary>
    /// <param name="rules">As they are for this kind of drive.</param>
    public static NextJump Ahead(double slider, WormholeConfig rules)
    {
        double km = double.IsFinite(slider) ? Math.Clamp(slider, rules.ShipMinKm, rules.Drive.MaxKm) : rules.ShipMinKm;
        return new NextJump(JumpAim.Ahead, km) { Whole = km, Along = km };
    }

    /// <summary>To a place that is so many kilometres away, along the way there.</summary>
    /// <param name="towards">If it is out of reach: a part of the way.</param>
    public static NextJump To(double kilometres, WormholeConfig rules, bool towards)
    {
        InReach reach = Judge(kilometres, rules);
        if (reach == InReach.TooFar && towards && Leg(kilometres, rules) is { } leg)
            return new NextJump(JumpAim.Towards, Math.Min(rules.Drive.MaxKm, RoughKm.Up(leg + Slack(rules)))) { Whole = kilometres, Along = leg, Reach = InReach.Yes };
        // (One that can't be jumped to yet: the drive fills up for as much of it as it can do.)
        return new NextJump(JumpAim.Place, Math.Clamp(RoughKm.Up(kilometres), rules.ShipMinKm, rules.Drive.MaxKm)) { Whole = kilometres, Along = kilometres, Reach = reach };
    }

    public static InReach Judge(double kilometres, WormholeConfig rules) =>
        kilometres < rules.ShipMinKm ? InReach.TooNear : kilometres <= rules.Drive.MaxKm ? InReach.Yes : InReach.TooFar;

    /// <summary>
    /// How far a leg towards a place goes that is too far for one jump: as far as the drive reaches, but never so far that what is left
    /// would be too short to jump. (A full drive always holds enough for what it is set to do: <see cref="PowerPrice.Capacity"/>.) Null if there is no such leg.
    /// </summary>
    public static double? Leg(double kilometres, WormholeConfig rules)
    {
        double slack = Slack(rules), leg = Math.Min(rules.Drive.MaxKm - slack, kilometres - rules.ShipMinKm - 1.2 * slack);
        return leg >= rules.ShipMinKm + slack ? leg : null;
    }

    /// <summary>How many jumps it takes to a place that far away.</summary>
    public static int Jumps(double kilometres, WormholeConfig rules) =>
        kilometres <= rules.Drive.MaxKm ? 1 : 1 + (int)Math.Min(9999, Math.Ceiling((kilometres - rules.Drive.MaxKm) / (rules.Drive.MaxKm - Slack(rules)) - 1e-9));
}
