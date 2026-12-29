namespace WormholeDrive.Rules;

/// <summary>
/// What a drive said last, which its panel keeps below its own lines. Some of that is true for a while only, and the panel says the
/// same itself with the figures of the moment: an old word beside them would contradict them.
/// </summary>
public readonly record struct LastWord(string Text, double SaidAt)
{
    /// <summary>Whether it still belongs in the panel.</summary>
    /// <param name="open">Whether the drive holds a wormhole open.</param>
    /// <param name="answerWithin">For how many seconds a warning can be answered by pressing again.</param>
    public bool Holds(double now, bool open, double answerWithin) =>
        Says("Wormhole open") || Says("Linked to") ? open
        : Text.Contains("Open again within", StringComparison.Ordinal) ? now - SaidAt <= answerWithin
        : !Says("The core isn't being cooled!") && !Text.EndsWith("cools the gate alone now.", StringComparison.Ordinal);

    private bool Says(string start) => Text.StartsWith(start, StringComparison.Ordinal);
}
