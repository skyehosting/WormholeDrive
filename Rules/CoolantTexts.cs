namespace WormholeDrive.Rules;

/// <summary>What a drive's panel says about its coolant: what there is, what is missing, and what the debug button for ice has done.</summary>
public static class CoolantTexts
{
    /// <param name="ice">All of it: in the drive, and in the containers joined to it.</param>
    /// <param name="inside">How much of that is in the drive itself.</param>
    public static string Available(double ice, double inside, double hydrogen) =>
        $"Available coolant: {ice:N0} kg ice{(inside >= 0.5 ? $" ({inside:N0} in the generator)" : "")} / {hydrogen:N0} L hydrogen";

    /// <summary>For a drive that isn't cooled.</summary>
    /// <param name="stores">Whether it has a storage of its own: the three oldest drives have none.</param>
    public static string Wanted(CoolantPlan plan, bool stores)
    {
        string ice = stores ? "It needs ice, in the generator or in a container joined to it" : "It needs ice in a container joined to the generator";
        return plan switch
        {
            { Backup: not null } => $"{ice}, or hydrogen in the tanks.",
            { First: CoolantKind.Ice } => $"{ice}.",
            _ => "It needs hydrogen in the tanks.",
        };
    }

    /// <summary>For the debug button that puts ice in.</summary>
    /// <param name="own">What went into the drive itself; null: it has no storage.</param>
    /// <param name="beside">What went into the containers that touch it.</param>
    /// <param name="containers">How many of those there are.</param>
    public static string PutIn(double? own, double beside, int containers)
    {
        string boxes = containers == 1 ? "1 container" : $"{containers} containers";
        if (own == null && containers == 0)
            return "No container touches the generator. Put one against any of its walls.";
        if (own is not > 0 && beside <= 0)
            return own == null ? "The container beside the generator is full, or doesn't take ice." : containers == 0 ? "The generator is full of ice, and no container touches it." : "The generator is full of ice, and so is what touches it.";
        return $"Put {(own ?? 0) + beside:N0} kg ice in {(own is not > 0 ? boxes : beside > 0 ? $"the generator and {boxes}" : "the generator")}...";
    }
}
