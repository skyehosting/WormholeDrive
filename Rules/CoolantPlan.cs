namespace WormholeDrive.Rules;

public enum CoolantKind { Ice, Hydrogen }

/// <summary>What a drive is cooled with, and what it turns to when that runs out.</summary>
/// <param name="Backup">Null: nothing.</param>
public readonly record struct CoolantPlan(CoolantKind First, CoolantKind? Backup)
{
    public bool Uses(CoolantKind kind) => First == kind || Backup == kind;

    public static CoolantKind Other(CoolantKind kind) => kind == CoolantKind.Ice ? CoolantKind.Hydrogen : CoolantKind.Ice;

    /// <summary>Whether a drive's own choice counts: only where the server's rules allow either.</summary>
    public static bool Chosen(string cooling) => cooling is not ("ice" or "hydrogen" or "off");

    /// <param name="cooling">The server's rule (<see cref="WormholeConfig.Cooling"/>): it comes before anything set in a panel.</param>
    /// <param name="picked">What the drive is set to; null while nobody has chosen and nothing has been found aboard.</param>
    /// <param name="backup">Whether it may turn to the other one.</param>
    public static CoolantPlan For(string cooling, CoolantKind? picked, bool backup) => cooling switch
    {
        "ice" => new(CoolantKind.Ice, null),
        "hydrogen" => new(CoolantKind.Hydrogen, null),
        _ => (picked ?? CoolantKind.Ice) is var first ? new(first, backup || picked == null ? Other(first) : null) : default,
    };

    /// <summary>
    /// Whether a drive got all it asked for. The game's amounts have six places after the point: what is lost behind them, as the last crumb of
    /// heat is taken away, is no reason to turn to the backup, which would fill a whole storage with ice for it.
    /// </summary>
    public static bool Served(double asked, double got) => asked - got <= 1e-6;

    /// <summary>What a new drive is set to: the first that is found. Ice in it or in a container joined to it was put there for it, so it comes before whatever the thrusters fly on.</summary>
    public static CoolantKind? Found(bool ice, bool hydrogen) => ice ? CoolantKind.Ice : hydrogen ? CoolantKind.Hydrogen : null;

    public static string Name(CoolantKind kind) => kind == CoolantKind.Ice ? "Ice" : "Hydrogen";
    public static CoolantKind? Named(string? name) => name == "Ice" ? CoolantKind.Ice : name == "Hydrogen" ? CoolantKind.Hydrogen : null;
}
