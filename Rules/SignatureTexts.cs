namespace WormholeDrive.Rules;

/// <summary>What players read about signatures.</summary>
public static class SignatureTexts
{
    /// <summary>How many minutes after dropping out of a tunnel somebody may call for help.</summary>
    public const double HelpMinutes = 30;

    /// <param name="own">It belongs to the reader or their faction: then by the ship's name, else by its code.</param>
    public static string Name(SignatureEnd end, string code, string name, bool own)
    {
        string who = own && name.Length > 0 || code.Length == 0 ? name : code;
        return end switch
        {
            SignatureEnd.In => $"{who} way in",
            SignatureEnd.Out => $"{who} way out",
            SignatureEnd.Gate => $"{who} gate",
            SignatureEnd.Help => $"Help: {who}",
            _ => $"{who}, dropped out here",
        };
    }

    public static string Name(Trace trace, bool own) => Name(trace.End, trace.Code, trace.Name, own);

    /// <summary>How wide an opening was, in one word: whether a fighter or a freighter, not which.</summary>
    public static string Size(double metres) => metres <= 60 ? "small" : metres <= 250 ? "medium" : "huge";

    /// <summary>The name with the size, and how many openings it stands for.</summary>
    /// <param name="sizes">Whether this server lets the size be known.</param>
    public static string Full(KnownTrace known, bool own, bool sizes)
    {
        bool opening = known.Trace.End is SignatureEnd.In or SignatureEnd.Out or SignatureEnd.Gate;
        return Name(known.Trace, own) + (opening && sizes ? $", {Size(known.Hearing.Metres)}" : "") + (opening && known.Hearing.Times > 1 ? $", {known.Hearing.Times:N0} openings" : "");
    }

    /// <summary>How long it stays in the list.</summary>
    public static string Left(double seconds) => seconds < 60 ? "less than a minute left" : $"{Math.Round(seconds / 60):0} min left";

    /// <summary>What stands beside it: that the wormhole is open, or how long the trace of a closed one can still be flown to.</summary>
    /// <param name="open">Null: it is no wormhole.</param>
    public static string State(bool? open, double seconds) => open switch
    {
        true => "open now",
        false => seconds < 60 ? "trace fades within a minute" : $"trace fades in {Math.Round(seconds / 60):0} min",
        null => Left(seconds),
    };

    /// <summary>For the crew of a drive that was set to go there.</summary>
    public static string Faded(string name) => $"The trace of {name} has faded.";

    public const string Noticed = "Others with a wormhole generator and an antenna notice this.";
    public const string GateNoticed = "Opening this gate can be noticed at both ends.";
    /// <summary>Why one that was only overheard can't be flown to.</summary>
    public const string NeedsAntenna = "needs a working antenna";
    public const string NoHelp = "You can call for help within 30 minutes after you have dropped out of a tunnel.";
    public const string HelpInTunnel = "You can't call for help in a tunnel.";
    public const string HelpOff = "Nobody can hear you: signatures are off on this server.";
    public const string HelpAgain = "You have just called. Wait a moment.";
    public const string HelpBack = "You don't call for help any more.";
    public const string HelpCalled = "You call for help. Everyone within reach who listens can see where you are.";
}
