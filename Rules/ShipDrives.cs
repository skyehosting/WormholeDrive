namespace WormholeDrive.Rules;

// The six ship drives as the mod has them. A class is a part to play: Performance is quick and short, Military slow and far, Industrial
// between the two. On the same trip a Performance is through sooner, charged sooner and cold sooner than a Military with the same ship;
// no trip is shorter than its exit takes to open (WormholeConfig.InsideSeconds), which is why the times aren't shorter. A Prototech drive
// plays the part of its class half as far again and with half as wide a wormhole again, and charges and cools half as quickly again, so
// that its longest jump with the same ship costs about the same wait. What a drive stores is what its widest wormhole takes over its
// longest jump. Changed here, ShipDriveBalanceTests says whether that still holds.

/// <summary>Wormhole Generator - Performance, and the first small drive: its core is small, runs hot and sheds the heat at once.</summary>
public sealed record PerformanceRules : DriveRules
{
    public PerformanceRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (500, 24, 100);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (12, 0.8, 0.4, 1.1, 14);
    }
}

/// <summary>Wormhole Generator - Industrial: for haulers and miners, built to do the same job all day.</summary>
public sealed record IndustrialRules : DriveRules
{
    public IndustrialRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (1250, 35, 250);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (20, 5.4, 0.8, 1, 10);
    }
}

/// <summary>Wormhole Generator - Military, and the first large drive: a furnace behind armour, which reaches far and keeps the heat in.</summary>
public sealed record MilitaryRules : DriveRules
{
    public MilitaryRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (2000, 48, 600);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (24, 22, 1, 1, 8);
    }
}

/// <summary>Wormhole Generator - Prototech Performance.</summary>
public sealed record PrototechPerformanceRules : DriveRules
{
    public PrototechPerformanceRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (750, 20, 150);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (18, 1.2, 0.36, 1.1, 21);
    }
}

/// <summary>Wormhole Generator - Prototech Industrial.</summary>
public sealed record PrototechIndustrialRules : DriveRules
{
    public PrototechIndustrialRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (1875, 30, 375);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (30, 10, 0.72, 1, 15);
    }
}

/// <summary>Wormhole Generator - Prototech Military.</summary>
public sealed record PrototechMilitaryRules : DriveRules
{
    public PrototechMilitaryRules()
    {
        (MaxKm, SecondsPer1000Km, MaxWormholeMetres) = (3000, 40, 900);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (36, 42, 0.9, 1, 12);
    }
}
