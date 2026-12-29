namespace WormholeDrive.Rules;

/// <summary>One of the two stations of a gate that a warhead collapsed, as it is now.</summary>
/// <param name="There">Its drive still exists.</param>
/// <param name="Working">It has power and is whole.</param>
/// <param name="Elsewhere">It has been linked to another station meanwhile.</param>
/// <param name="Free">Nothing stands where its opening goes.</param>
public readonly record struct GateEnd(string Station, bool There, bool SwitchedOn, bool Working, bool Elsewhere, bool Free)
{
    /// <summary>What keeps the gate from standing there, or null.</summary>
    public string? Trouble =>
        !There ? $"the generator of {Station} is gone"
        : Elsewhere ? $"{Station} is linked to another station now"
        : !SwitchedOn ? $"the generator of {Station} is switched off"
        : !Working ? $"{Station} has no power, or its generator is damaged"
        : !Free ? $"another wormhole stands at {Station}" : null;
}

public enum GateStep { Wait, Link, GiveUp }

/// <summary>
/// Whether a gate between two players' stations that a warhead collapsed can build itself again. What may pass (no power, an opening
/// still falling shut there) is waited for a minute; one that has linked elsewhere won't come back.
/// </summary>
public static class GateAgain
{
    public const double Patience = 60;

    /// <param name="late">Seconds since it was to stand again.</param>
    public static GateStep Next(double late, GateEnd a, GateEnd b, out string why)
    {
        why = "";
        if (late < 0)
            return GateStep.Wait;
        if ((a.Trouble ?? b.Trouble) is not { } trouble)
            return GateStep.Link;
        if (late < Patience && !(a is { There: true, Elsewhere: true } || b is { There: true, Elsewhere: true }))
            return GateStep.Wait;
        if (b is { There: true, Elsewhere: true } && !a.Elsewhere)
            trouble = b.Trouble!;
        why = $"The gate couldn't build itself again: {trouble}. Link it again.";
        return GateStep.GiveUp;
    }
}
