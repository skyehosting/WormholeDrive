/// <summary>One instruction of a method: what it does and with what, names in full and with marks for what has no lasting name (<see cref="Numbering"/>).</summary>
/// <param name="Read">With what, as it is to be read, where that is another thing: it doesn't count.</param>
internal readonly record struct Step(string Does, string With = "", string Read = null)
{
    /// <summary>Where a piece begins that the compiler has split off: a lambda, a local function, the rest of an async method.</summary>
    public const string Part = "in";

    /// <summary>All of it that counts.</summary>
    public string Text => With.Length == 0 ? Does : $"{Does} {With}";

    /// <param name="full">With the namespaces too.</param>
    public string Reading(Numbering numbers, bool full = false) => Read != null ? $"{Does} {Read}" : full ? Names.Full(numbers.Fill(Text, true)) : Names.Short(numbers.Fill(Text, true));
}
