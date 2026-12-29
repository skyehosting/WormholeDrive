using System.Text.Json;
using System.Text.Json.Serialization;

namespace WormholeDrive.Rules;

/// <summary>What a signature is the trace of.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SignatureEnd>))]
public enum SignatureEnd
{
    /// <summary>A ship's entrance, and the exit it leads to.</summary>
    In, Out,
    /// <summary>One end of a gate that players linked.</summary>
    Gate,
    /// <summary>Somebody who calls for help.</summary>
    Help,
    /// <summary>Where one of the player's own faction dropped out of the tunnel they shared.</summary>
    Drop,
}

/// <summary>Whose opening it is: the drive (its GateId; for somebody without one, the player), the player it belongs to, and the ship's name (or the player's).</summary>
public sealed record Whose(string Drive, string Owner, string Name);

/// <summary>One opening among those that a signature stands for.</summary>
/// <param name="Trace">The signature's id.</param>
/// <param name="Number">Never given twice: it tells an opening somebody knows already from the next one in the same place.</param>
public sealed record OpeningMark(string Trace, long Number, string Code, Spot At, double Metres);

/// <summary>What one player knows of a signature: the newest opening of it that they noticed, which needn't be its newest.</summary>
public sealed class Hearing
{
    public long Opening { get; set; }
    public Spot At { get; set; }
    public double Metres { get; set; }
    /// <summary>How many of its openings they noticed.</summary>
    public int Times { get; set; }
    /// <summary>Seconds it stays in their list.</summary>
    public double Left { get; set; }
    /// <summary>Seconds it still shows on their HUD.</summary>
    public double Hud { get; set; }
    /// <summary>They were in that tunnel, or are the crew that made it: they know the place, antenna or not, and its time runs only while they are in the game.</summary>
    public bool Was { get; set; }
    /// <summary>Seconds since they learned of it.</summary>
    public double Age { get; set; }
    /// <summary>The player who told them of it. Null: they noticed it themselves.</summary>
    public string? From { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>A signature: the trace of one or more openings of one drive in one place, and who has noticed it.</summary>
public sealed class Trace
{
    public string Id { get; set; } = "";
    /// <summary>What strangers read instead of the ship's name; the same for both ends of one wormhole. Empty: no code (help, dropped out).</summary>
    public string Code { get; set; } = "";
    public SignatureEnd End { get; set; }
    public string Drive { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>The newest opening: its number and place.</summary>
    public long Newest { get; set; }
    public Spot At { get; set; }
    /// <summary>Seconds in which another opening in the same place still counts as the same signature.</summary>
    public double Left { get; set; }
    /// <summary>Who knows it, by the game's number for each player.</summary>
    public Dictionary<string, Hearing> Heard { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>An exit that stands open, and that nobody is told of yet: that comes a while after the first ship is out of it.</summary>
public sealed class UntoldExit
{
    public OpeningMark? Opening { get; set; }
    public string Drive { get; set; } = "";
    /// <summary>Seconds until it is told. Null: nobody has come out of it.</summary>
    public double? TellIn { get; set; }
    /// <summary>Who noticed it as it opened.</summary>
    public List<string> Heard { get; set; } = [];
    public double Age { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>All signatures there are, as they lie in the world's save. Times are seconds of the world running, never clock times.</summary>
public sealed class SignatureShelf
{
    public long NextTrace { get; set; } = 1;
    public long NextOpening { get; set; } = 1;
    public List<Trace> Traces { get; set; } = [];
    public List<UntoldExit> Untold { get; set; } = [];
    /// <summary>Who dropped out of a tunnel and may call for help, and for how many seconds more.</summary>
    public Dictionary<string, double> Stranded { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Parts that are missing or make no sense, in a file somebody had their hands in, cost themselves only.</summary>
    public SignatureShelf Whole()
    {
        Traces = (Traces ?? []).Where(t => t is { Id.Length: > 0 } && Real(t.At) && double.IsFinite(t.Left)).DistinctBy(t => t.Id).ToList();
        foreach (Trace trace in Traces)
        {
            (trace.Code, trace.Drive, trace.Owner, trace.Name) = (trace.Code ?? "", trace.Drive ?? "", trace.Owner ?? "", trace.Name ?? "");
            trace.Heard = (trace.Heard ?? []).Where(h => h.Value is { } one && Real(one.At) && double.IsFinite(one.Left) && double.IsFinite(one.Hud) && double.IsFinite(one.Age) && double.IsFinite(one.Metres)).ToDictionary(h => h.Key, h => h.Value);
        }
        Untold = (Untold ?? []).Where(u => u?.Opening is { Trace: not null, Code: not null } open && Real(open.At) && u.TellIn is null or (>= 0 and < 1e6) && double.IsFinite(u.Age)).ToList();
        foreach (UntoldExit exit in Untold)
            (exit.Heard, exit.Drive) = ((exit.Heard ?? []).Where(h => h != null).Distinct().ToList(), exit.Drive ?? "");
        Stranded = (Stranded ?? []).Where(s => double.IsFinite(s.Value) && s.Value > 0).ToDictionary(s => s.Key, s => s.Value);
        // (Numbers are never given twice, whatever the file says.)
        NextTrace = Math.Max(NextTrace, 1 + Traces.Select(t => t.Id.StartsWith(SignatureBook.Trace, StringComparison.Ordinal) && long.TryParse(t.Id[SignatureBook.Trace.Length..], out long id) ? id : 0).DefaultIfEmpty(0).Max());
        NextOpening = Math.Max(NextOpening, 1 + Traces.SelectMany(t => t.Heard.Values.Select(h => h.Opening).Append(t.Newest)).Concat(Untold.Select(u => u.Opening!.Number)).DefaultIfEmpty(0).Max());
        return this;
    }

    private static bool Real(Spot at) => double.IsFinite(at.X) && double.IsFinite(at.Y) && double.IsFinite(at.Z);
}
