namespace WormholeDrive.Rules;

/// <summary>What ended a tunnel under somebody's feet; in their trip's note too, so it can be told after a restart. Part of the save: these words stay.</summary>
public static class DropWhy
{
    /// <summary>Its drive was switched off, and they are of that drive's own people.</summary>
    public const string Switch = "switch";
    /// <summary>It was shut down, whoever by.</summary>
    public const string Shut = "shut";
    public const string Collapse = "collapse";
}
