namespace WormholeDrive.Rules;

/// <summary>The rules that can be switched in a drive's panel while debug is on. A switch there is the same as a change in config.json.</summary>
public static class DebugRules
{
    private static readonly Dictionary<string, (Func<WormholeConfig, bool> Read, Func<WormholeConfig, bool, WormholeConfig> Set)> All = new()
    {
        [nameof(WormholeConfig.CriticalExplodes)] = (c => c.CriticalExplodes, (c, on) => c with { CriticalExplodes = on }),
        [nameof(WormholeConfig.Cooling)] = (c => c.Cooling != "off", (c, on) => c with { Cooling = on ? "either" : "off" }),
        [nameof(WormholeConfig.StationCooling)] = (c => c.StationCooling, (c, on) => c with { StationCooling = on }),
        [nameof(WormholeConfig.RingBlast)] = (c => c.RingBlast > 0, (c, on) => c with { RingBlast = on ? new WormholeConfig().RingBlast : 0 }),
        [nameof(WormholeConfig.RingCuts)] = (c => c.RingCuts, (c, on) => c with { RingCuts = on }),
        [nameof(WormholeConfig.WarheadsCollapse)] = (c => c.WarheadsCollapse, (c, on) => c with { WarheadsCollapse = on }),
        [nameof(WormholeConfig.PassThroughBystanders)] = (c => c.PassThroughBystanders, (c, on) => c with { PassThroughBystanders = on }),
        [nameof(WormholeConfig.WaitsForShips)] = (c => c.WaitsForShips, (c, on) => c with { WaitsForShips = on }),
        [nameof(WormholeConfig.DarkPassage)] = (c => c.DarkPassage, (c, on) => c with { DarkPassage = on }),
        [nameof(WormholeConfig.OneDrivePerShip)] = (c => c.OneDrivePerShip, (c, on) => c with { OneDrivePerShip = on }),
        [nameof(WormholeConfig.QuickTrips)] = (c => c.QuickTrips, (c, on) => c with { QuickTrips = on }),
    };

    public static IEnumerable<string> Names => All.Keys;
    public static bool Read(WormholeConfig rules, string name) => All.TryGetValue(name, out var rule) && rule.Read(rules);

    /// <summary>The rules with one of them switched. As they were if it is so already, or there is no such rule.</summary>
    public static WormholeConfig Set(WormholeConfig rules, string name, bool on) =>
        All.TryGetValue(name, out var rule) && rule.Read(rules) != on ? rule.Set(rules, on) : rules;
}
