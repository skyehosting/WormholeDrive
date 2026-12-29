using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A signature as one player has it.</summary>
public readonly record struct KnownTrace(Trace Trace, Hearing Hearing);

/// <summary>A signature is gone from a player's list: its time was up.</summary>
public readonly record struct Faded(string Player, Trace Trace);

/// <summary>
/// The signatures of wormholes that have opened: their codes, which openings count as one, who knows of which and for how long. Who
/// notices an opening is found elsewhere (<see cref="Ears"/>), and when others learn of an exit too (<see cref="ExitsUntold"/>).
/// </summary>
public sealed class SignatureBook(SignatureShelf shelf, Random? chance = null)
{
    /// <summary>How their ids begin.</summary>
    public const string Trace = "t:";
    /// <summary>A drive that opens again within so many metres of its last opening leaves the same signature.</summary>
    public const double SamePlace = 50_000;
    /// <summary>What somebody knows from having been there waits for them while they are away, but not for ever: so many seconds of the world running.</summary>
    public const double KeptAway = 30 * 86_400;

    private readonly Random _chance = chance ?? new Random();
    private readonly Dictionary<string, Trace> _byId = shelf.Traces.ToDictionary(t => t.Id);

    public IReadOnlyCollection<Trace> All => shelf.Traces;

    public Trace? Of(string id) => _byId.GetValueOrDefault(id);

    /// <summary>What a player knows of a signature; null: nothing.</summary>
    public KnownTrace? Known(string player, string id) => _byId.TryGetValue(id, out Trace? trace) && trace.Heard.TryGetValue(player, out Hearing? hearing) ? new KnownTrace(trace, hearing) : null;

    /// <summary>All signatures a player knows, the newest first.</summary>
    public List<KnownTrace> KnownBy(string player)
    {
        var known = new List<KnownTrace>();
        foreach (Trace trace in shelf.Traces)
            if (trace.Heard.TryGetValue(player, out Hearing? hearing))
                known.Add(new KnownTrace(trace, hearing));
        known.Sort((a, b) => b.Hearing.Opening.CompareTo(a.Hearing.Opening));
        return known;
    }

    /// <summary>What shows on a player's HUD.</summary>
    public List<KnownTrace> Marks(string player) => KnownBy(player).Where(k => k.Hearing.Hud > 0).ToList();

    /// <summary>Of each drive only the newest signature shows on a HUD: takes the others down.</summary>
    /// <returns>Their ids.</returns>
    public List<string> OnlyMark(string player, string id)
    {
        var down = new List<string>();
        if (_byId.TryGetValue(id, out Trace? newest))
            foreach (Trace trace in shelf.Traces)
                if (trace.Drive == newest.Drive && trace != newest && trace.Heard.TryGetValue(player, out Hearing? hearing) && hearing.Hud > 0)
                {
                    hearing.Hud = 0;
                    down.Add(trace.Id);
                }
        return down;
    }

    /// <summary>
    /// Something opens. Where the drive's last opening was near and its signature still lives, it is the same signature again; else a new
    /// one with a code of its own, so that nobody can follow a ship from jump to jump by its code.
    /// </summary>
    /// <param name="code">For an exit: the code of its entrance.</param>
    /// <param name="seconds">How long signatures live.</param>
    public OpeningMark Open(SignatureEnd end, Whose whose, Vector3D at, double metres, double seconds, string? code = null)
    {
        Trace? same = end == SignatureEnd.Out ? shelf.Traces.Where(t => t.End == end && t.Drive == whose.Drive && t.Code == code && Near(t, at)).MaxBy(t => t.Newest)
            : shelf.Traces.Where(t => t.Drive == whose.Drive && t.End == end).MaxBy(t => t.Newest) is { } last && Near(last, at) ? last : null;
        if (same is not { Left: > 0 })
        {
            string given = end is SignatureEnd.Help or SignatureEnd.Drop ? "" : code ?? NewCode();
            same = new Trace { Id = $"{Trace}{shelf.NextTrace++}", Code = given, End = end, Drive = whose.Drive };
            shelf.Traces.Add(same);
            _byId[same.Id] = same;
        }
        (same.Owner, same.Name, same.At, same.Newest, same.Left) = (whose.Owner, whose.Name, at, shelf.NextOpening++, seconds);
        return new OpeningMark(same.Id, same.Newest, same.Code, at, metres);
    }

    /// <summary>A code that nothing in use has.</summary>
    public string NewCode() => SignatureCodes.New(_chance, Codes.Concat(OtherCodes()).ToHashSet());

    public IEnumerable<string> Codes => shelf.Traces.Select(t => t.Code);
    /// <summary>Codes that something else goes by, gates on players' stations: no wormhole gets one of them.</summary>
    public Func<IEnumerable<string>> OtherCodes { get; set; } = () => [];

    /// <summary>The signature of an opening that stands at this place, as after a restart.</summary>
    /// <param name="drive">Null: whosever it is.</param>
    public Trace? Find(SignatureEnd end, string? drive, Vector3D at, double within) =>
        shelf.Traces.Where(t => t.End == end && (drive == null || t.Drive == drive) && ((Vector3D)t.At - at).LengthSquared() <= within * within).MaxBy(t => t.Newest);

    /// <summary>A player has noticed an opening.</summary>
    /// <param name="hud">Seconds it shows on their HUD.</param>
    /// <returns>False: they knew of this very opening already.</returns>
    public bool Hear(OpeningMark opening, string player, double seconds, double hud) => Learn(opening, player, seconds, hud, was: false);

    /// <summary>A player was in that tunnel, or made it.</summary>
    public bool Were(OpeningMark opening, string player, double seconds) => Learn(opening, player, seconds, 0, was: true);

    private bool Learn(OpeningMark opening, string player, double seconds, double hud, bool was)
    {
        if (!_byId.TryGetValue(opening.Trace, out Trace? trace))
            return false;
        bool known = trace.Heard.TryGetValue(player, out Hearing? hearing);
        if (known && hearing!.Opening >= opening.Number)
        {
            // (This very opening, or a newer one: only now they have been in it as well.)
            if (was)
                (hearing.Was, hearing.Age, hearing.Left, hearing.From) = (true, 0, Math.Max(hearing.Left, seconds), null);
            return false;
        }
        if (!known)
            trace.Heard[player] = hearing = new Hearing();
        (hearing!.Times, hearing.Opening, hearing.At, hearing.Metres, hearing.Left, hearing.Age) = (hearing.Times + 1, opening.Number, opening.At, opening.Metres, seconds, 0);
        hearing.Hud = was ? 0 : hud;
        hearing.Was |= was;
        hearing.From = null;
        if (!was)
            trace.Left = Math.Max(trace.Left, seconds);
        return true;
    }

    /// <summary>Whether a player can tell others of a signature: only of one that they noticed themselves, and never were at.</summary>
    public static bool CanTell(Hearing hearing) => hearing is { Was: false, From: null };

    /// <summary>One player tells another of a signature: as it was noticed, and for as long as it stays in their own list.</summary>
    /// <returns>False: it can't be told, or is known already.</returns>
    public bool Tell(string id, string from, string to)
    {
        if (from == to || Known(from, id) is not { } known || !CanTell(known.Hearing))
            return false;
        Hearing told = known.Hearing;
        if (!known.Trace.Heard.TryGetValue(to, out Hearing? hearing))
            known.Trace.Heard[to] = hearing = new Hearing();
        else if (hearing.Opening >= told.Opening)
            return false;
        (hearing.Times, hearing.Opening, hearing.At, hearing.Metres, hearing.Age, hearing.From) = (hearing.Times + 1, told.Opening, told.At, told.Metres, 0, from);
        (hearing.Left, hearing.Hud) = (Math.Max(hearing.Left, told.Left), Math.Max(hearing.Hud, told.Hud));
        return true;
    }

    /// <summary>An exit had to move before anybody saw it: whoever knows it, knows where it is now.</summary>
    public OpeningMark Moved(OpeningMark opening, Vector3D at)
    {
        if (_byId.TryGetValue(opening.Trace, out Trace? trace))
        {
            if (trace.Newest == opening.Number)
                trace.At = at;
            foreach (Hearing hearing in trace.Heard.Values)
                if (hearing.Opening == opening.Number)
                    hearing.At = at;
        }
        return opening with { At = at };
    }

    /// <summary>Takes a signature out of a player's list.</summary>
    public bool Forget(string player, string id) => _byId.TryGetValue(id, out Trace? trace) && trace.Heard.Remove(player);

    /// <summary>Takes a signature back from everybody: whoever called for help doesn't need it any more.</summary>
    /// <returns>Who knew of it.</returns>
    public IReadOnlyList<string> TakeBack(string id)
    {
        if (!_byId.Remove(id, out Trace? trace))
            return [];
        shelf.Traces.Remove(trace);
        return [.. trace.Heard.Keys];
    }

    /// <summary>So many seconds have gone by.</summary>
    /// <param name="here">The players who are in the game.</param>
    /// <param name="kept">Signatures that stay though nobody knows them: what left them still stands, or is yet to be told. Null: none.</param>
    public List<Faded> Pass(double seconds, IReadOnlySet<string> here, IReadOnlySet<string>? kept = null)
    {
        var faded = new List<Faded>();
        List<string>? over = null;
        foreach (Trace trace in shelf.Traces)
        {
            trace.Left -= seconds;
            foreach ((string player, Hearing hearing) in trace.Heard)
            {
                hearing.Hud = Math.Max(0, hearing.Hud - seconds);
                hearing.Age += seconds;
                if (!hearing.Was || here.Contains(player))
                    hearing.Left -= seconds;
                if (hearing.Left <= 0 || hearing.Age > KeptAway)
                    (over ??= []).Add(player);
            }
            if (over is not { Count: > 0 })
                continue;
            foreach (string player in over)
            {
                trace.Heard.Remove(player);
                faded.Add(new Faded(player, trace));
            }
            over.Clear();
        }
        shelf.Traces.RemoveAll(t => t is { Left: <= 0, Heard.Count: 0 } && kept?.Contains(t.Id) != true && _byId.Remove(t.Id));
        return faded;
    }

    private static bool Near(Trace trace, Vector3D at) => ((Vector3D)trace.At - at).LengthSquared() <= SamePlace * SamePlace;
}
