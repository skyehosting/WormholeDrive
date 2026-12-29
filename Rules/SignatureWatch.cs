using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>One end of a tunnel, for whoever flew through it.</summary>
/// <param name="Mouth">The opening's number in the running game.</param>
public sealed record TunnelEnd(long Mouth, SignatureEnd End, Whose Whose, Vector3D At, double Metres);

/// <summary>Somebody who has been told of a signature, and what they call it.</summary>
public readonly record struct KnownTold(string Player, string Name);

/// <summary>What a player can do about calling for help.</summary>
public enum HelpState { None, May, Calling }

/// <summary>
/// Follows what opens, who comes out and who drops out, and sees to it that each player learns what they are to learn, and when. It
/// asks for ears (<see cref="Listen"/>) and hands on what goes to a HUD (<see cref="Show"/>); it knows players by their numbers and
/// openings by theirs, and nothing of the game.
/// </summary>
/// <param name="together">Whether two players are one, or in one faction.</param>
public sealed class SignatureWatch(SignatureShelf shelf, Func<WormholeConfig> config, Func<string, string, bool> together, Random? chance = null)
{
    private const double AgeEvery = 5, HelpAgainAfter = 60, FallenKept = 600; // seconds
    private sealed record Party(IReadOnlyList<(string Key, string Name, OpeningMark Mark)> People);
    private sealed class Fall
    {
        public double At;
        public List<Party> Parties { get; } = [];
    }

    private readonly ExitsUntold _untold = new(shelf);
    private readonly Dictionary<long, OpeningMark> _open = new();
    private readonly Dictionary<long, Fall> _falls = new();
    private readonly Dictionary<string, double> _called = new();
    private double _clock, _aged;
    private bool _lit;

    public SignatureBook Book { get; } = new(shelf, chance);

    /// <summary>Every drive is to be asked whether it notices this one; the answers come back to <see cref="Noticed"/>.</summary>
    public event Action<OpeningMark>? Listen;
    /// <summary>Something for a player's HUD, if they are in the game.</summary>
    public event Action<string, SignatureNews>? Show;
    /// <summary>A signature's time was up for a player.</summary>
    public event Action<Faded>? Faded;

    private double Life => config().SignatureMinutes * 60;

    /// <summary>A ship's entrance begins to tear open.</summary>
    /// <param name="crew">Everybody aboard the ship whose drive does it: they know both ends, the exit too.</param>
    public void Entrance(long mouth, Whose whose, Vector3D at, double metres, long exit, Vector3D exitAt, IEnumerable<string> crew)
    {
        OpeningMark way = Open(mouth, SignatureEnd.In, whose, at, metres);
        OpeningMark end = Open(exit, SignatureEnd.Out, whose, exitAt, metres, way.Code);
        foreach (string player in crew)
        {
            Book.Were(way, player, Life);
            Book.Were(end, player, Life);
        }
        Ask(way);
    }

    /// <summary>An exit begins to tear open. Who notices it now learns of it a while after the first ship has come out.</summary>
    /// <param name="drive">Whose it is; null: out of the dark passage, which belongs to nobody.</param>
    public void Exit(long mouth, Whose? drive, Vector3D at, double metres)
    {
        OpeningMark end;
        if (_open.TryGetValue(mouth, out OpeningMark? known))
            _open[mouth] = end = Book.Moved(known, at);
        else
        {
            string code = Book.NewCode();
            end = Open(mouth, SignatureEnd.Out, drive ?? new Whose($"dark {code}", "", ""), at, metres, code);
        }
        if (!config().Signatures)
            return;
        _untold.Open(end, drive?.Drive ?? "");
        Ask(end);
    }

    /// <summary>One end of a gate that players have linked. Nobody flees through it: it is told at once.</summary>
    /// <param name="crew">Everybody at the two stations: it is theirs, and needs no mark.</param>
    public void Gate(long mouth, Whose whose, Vector3D at, double metres, IEnumerable<string> crew)
    {
        OpeningMark end = Open(mouth, SignatureEnd.Gate, whose, at, metres);
        foreach (string player in crew)
            Book.Were(end, player, Life);
        Ask(end);
    }

    /// <summary>Whether an opening left a signature.</summary>
    public bool Knows(long mouth) => _open.ContainsKey(mouth);

    /// <summary>Whether the wormhole that a player noticed still stands open. Null: it is the trace of somebody, not of a wormhole.</summary>
    public bool? IsOpen(KnownTrace known) =>
        known.Trace.End is SignatureEnd.Help or SignatureEnd.Drop ? null : _open.Values.Any(o => o.Trace == known.Trace.Id && o.Number == known.Hearing.Opening);

    /// <summary>One end of a gate opens again by itself, after a loading or a collapse: whoever knew of it knows it as open.</summary>
    public void GateAgain(long mouth, string drive, Vector3D at)
    {
        if (Saved(SignatureEnd.Gate, drive, at) is { } end)
            _open[mouth] = end;
    }

    /// <summary>A wormhole from before the world was loaded stands again, for those inside: its two ends are what they were.</summary>
    /// <param name="drive">Null: the exit of a dark passage.</param>
    public void Again(long entrance, Vector3D entranceAt, long exit, Vector3D exitAt, string? drive)
    {
        if (drive != null && Saved(SignatureEnd.In, drive, entranceAt) is { } way)
            _open[entrance] = way;
        if (Saved(SignatureEnd.Out, drive, exitAt) is { } end)
            _open[exit] = end;
    }

    /// <summary>Some come out of a tunnel that a save caught them falling out of, and that doesn't stand any more: they know its ends all the same.</summary>
    public void RodeSaved(IEnumerable<string> people, Vector3D entrance, Vector3D? exit)
    {
        List<OpeningMark> known = new[] { Saved(SignatureEnd.In, null, entrance), exit is { } at ? Saved(SignatureEnd.Out, null, at) : null }.OfType<OpeningMark>().ToList();
        foreach (string player in people)
            foreach (OpeningMark end in known)
                Book.Were(end, player, Life);
    }

    private OpeningMark? Saved(SignatureEnd end, string? drive, Vector3D at) => Book.Find(end, drive, at, 2000) is { } trace
        ? new OpeningMark(trace.Id, trace.Newest, trace.Code, at, trace.Heard.Values.FirstOrDefault(h => h.Opening == trace.Newest)?.Metres ?? 100) : null;

    /// <summary>Somebody has come out of an exit.</summary>
    public void CameOut(long exit, Vector3D at)
    {
        if (_open.TryGetValue(exit, out OpeningMark? end))
            _untold.CameOut(end.Number, at, config().SignatureExitDelaySeconds);
    }

    /// <summary>Some have been in a tunnel, and are out of it, wherever: they know its two ends.</summary>
    public void Rode(IEnumerable<string> people, params TunnelEnd?[] ends)
    {
        List<OpeningMark> known = ends.OfType<TunnelEnd>().Select(e => _open.GetValueOrDefault(e.Mouth) ?? Saved(e.End, e.Whose.Drive, e.At) ?? Open(e.Mouth, e.End, e.Whose, e.At, e.Metres)).ToList();
        foreach (string player in people)
            foreach (OpeningMark end in known)
                Book.Were(end, player, Life);
    }

    /// <summary>
    /// A tunnel was ended with these inside, and here is where they came out. Those of their own faction who dropped out of the same
    /// tunnel learn it, and so does the crew that ended it as far as it is of their faction; nobody else ever does.
    /// </summary>
    /// <param name="party">Everybody aboard one ship.</param>
    /// <param name="crew">Everybody aboard the ship whose tunnel it was.</param>
    public void DroppedOut(long tunnel, IReadOnlyList<(string Key, string Name)> party, Vector3D at, IReadOnlyCollection<string> crew)
    {
        if (!_falls.TryGetValue(tunnel, out Fall? fall))
            _falls[tunnel] = fall = new Fall();
        fall.At = _clock;
        var now = new Party(party.Select(p => (p.Key, p.Name, Book.Open(SignatureEnd.Drop, new Whose(p.Key, p.Key, p.Name), at, 0, Life))).ToList());
        foreach ((string key, _, OpeningMark mark) in now.People)
        {
            shelf.Stranded[key] = SignatureTexts.HelpMinutes * 60;
            foreach ((string other, _, OpeningMark there) in fall.Parties.SelectMany(p => p.People))
                if (other != key && together(other, key))
                {
                    Book.Were(there, key, Life);
                    Book.Were(mark, other, Life);
                }
            foreach (string mate in crew)
                if (now.People.All(p => p.Key != mate) && together(mate, key))
                    Book.Were(mark, mate, Life);
        }
        fall.Parties.Add(now);
    }

    public HelpState HelpOf(string player) => Calls(player) != null ? HelpState.Calling : config().Signatures && shelf.Stranded.ContainsKey(player) ? HelpState.May : HelpState.None;

    /// <summary>Somebody calls for help where they are.</summary>
    /// <returns>What they read; null in <c>Refusal</c>: they are heard.</returns>
    public string? Help(string player, string name, Vector3D at)
    {
        if (!config().Signatures)
            return SignatureTexts.HelpOff;
        if (!shelf.Stranded.ContainsKey(player))
            return SignatureTexts.NoHelp;
        if (TransitLanes.LaneAt(at) >= 0)
            return SignatureTexts.HelpInTunnel;
        if (_called.TryGetValue(player, out double last) && _clock - last < HelpAgainAfter)
            return SignatureTexts.HelpAgain;
        NoHelp(player);
        _called[player] = _clock;
        Ask(Book.Open(SignatureEnd.Help, new Whose(player, player, name), at, 0, SignatureTexts.HelpMinutes * 60));
        return null;
    }

    /// <summary>They don't any more.</summary>
    public bool NoHelp(string player)
    {
        if (Calls(player) is not { } trace)
            return false;
        foreach (string heard in Book.TakeBack(trace.Id))
            Show?.Invoke(heard, new SignatureNews(trace.Id, "", false, trace.At, 0));
        return true;
    }

    private Trace? Calls(string player) => Book.All.FirstOrDefault(t => t is { End: SignatureEnd.Help, Left: > 0 } && t.Owner == player);

    /// <summary>A player wants it out of their list.</summary>
    public bool Forget(string player, string id)
    {
        if (Book.Known(player, id) is not { } known || !Book.Forget(player, id))
            return false;
        if (known.Hearing.Hud > 0)
            Show?.Invoke(player, new SignatureNews(id, "", false, known.Hearing.At, 0));
        return true;
    }

    /// <summary>These players have noticed an opening, or a call.</summary>
    public void Noticed(OpeningMark opening, IEnumerable<string> players)
    {
        if (Book.Of(opening.Trace) is not { } trace)
            return; // (taken back meanwhile)
        foreach (string player in players)
            if (trace.End == SignatureEnd.Out)
                _untold.Hear(opening.Number, player);
            else if (trace.End != SignatureEnd.Help || trace.Owner != player)
                Tell(opening, trace, player);
    }

    private void Tell(OpeningMark opening, Trace trace, string player)
    {
        WormholeConfig rules = config();
        if (!rules.Signatures)
            return;
        bool help = trace.End == SignatureEnd.Help;
        double hud = !rules.EmitSignal ? 0 : help ? SignatureTexts.HelpMinutes * 60 : rules.SignatureHudSeconds;
        if (!Book.Hear(opening, player, help ? SignatureTexts.HelpMinutes * 60 : Life, hud) || hud <= 0)
            return;
        if (Book.Known(player, trace.Id) is { } known)
            Light(known, player);
    }

    /// <summary>Whether a player may tell their faction of a signature.</summary>
    public bool MayTell(Hearing hearing) => config() is { Signatures: true, SharePlaces: true } && SignatureBook.CanTell(hearing);

    /// <summary>A player tells their faction of a signature: whoever of it is in the game at this moment, and doesn't know it yet.</summary>
    /// <param name="here">The players who are in the game.</param>
    /// <returns>Who learned of it. Null: this one can't be told.</returns>
    public IReadOnlyList<KnownTold>? TellMates(string player, string id, IEnumerable<string> here)
    {
        if (Book.Known(player, id) is not { } known || !MayTell(known.Hearing))
            return null;
        var told = new List<KnownTold>();
        foreach (string mate in here.Where(p => p != player && together(player, p)).ToList())
        {
            // (Whoever called for help needn't hear of it.)
            if (known.Trace.End == SignatureEnd.Help && known.Trace.Owner == mate || !Book.Tell(id, player, mate))
                continue;
            var now = new KnownTrace(known.Trace, known.Trace.Heard[mate]);
            told.Add(new KnownTold(mate, NameFor(now, mate)));
            if (now.Hearing.Hud > 0 && config().EmitSignal)
                Light(now, mate);
        }
        return told;
    }

    private void Light(KnownTrace known, string player)
    {
        List<string> instead = Book.OnlyMark(player, known.Trace.Id);
        Show?.Invoke(player, NewsOf(known, player) with { Instead = instead.Count > 0 ? instead.ToArray() : null });
    }

    /// <summary>What still shows on a player's HUD: for whoever comes back into the game.</summary>
    public List<SignatureNews> Marks(string player) => !config().EmitSignal ? [] : Book.Marks(player).Select(k => NewsOf(k, player)).ToList();

    /// <summary>What a signature is called in a player's list and on their HUD.</summary>
    public string NameFor(KnownTrace known, string player) => SignatureTexts.Full(known, Own(known.Trace, player), config().SignatureSize);

    /// <summary>Whether it is the player's own, or their faction's.</summary>
    public bool Own(Trace trace, string player) => trace.Owner.Length > 0 && (trace.Owner == player || together(trace.Owner, player));

    private SignatureNews NewsOf(KnownTrace known, string player) => new(known.Trace.Id, NameFor(known, player), Own(known.Trace, player), known.Hearing.At, known.Hearing.Hud);

    /// <summary>So many seconds have gone by.</summary>
    /// <param name="here">The players who are in the game.</param>
    /// <param name="standing">The openings there are now.</param>
    public void Pass(double seconds, IReadOnlySet<string> here, IReadOnlySet<long> standing)
    {
        _clock += seconds;
        _aged += seconds;
        if (_lit && !config().EmitSignal)
            TakeDown();
        _lit = config().EmitSignal;
        foreach (UntoldExit exit in _untold.Pass(seconds))
            if (Book.Of(exit.Opening!.Trace) is { } trace)
                foreach (string player in exit.Heard)
                    Tell(exit.Opening, trace, player);
        foreach (long mouth in _open.Keys.Where(m => !standing.Contains(m)).ToList())
        {
            _untold.Gone(_open[mouth].Number);
            _open.Remove(mouth);
        }
        if (_aged < AgeEvery)
            return;
        foreach (long tunnel in _falls.Where(f => _clock - f.Value.At > FallenKept).Select(f => f.Key).ToList())
            _falls.Remove(tunnel);
        Age(here);
    }

    /// <summary>The server has been told to send nothing to the HUDs any more: what is there goes, and stays in the lists.</summary>
    private void TakeDown()
    {
        foreach (Trace trace in Book.All)
            foreach ((string player, Hearing hearing) in trace.Heard)
                if (hearing.Hud > 0)
                {
                    hearing.Hud = 0;
                    Show?.Invoke(player, new SignatureNews(trace.Id, "", false, hearing.At, 0));
                }
    }

    /// <summary>Brings every time up to this moment, for a save too.</summary>
    public void Age(IReadOnlySet<string> here)
    {
        double seconds = _aged;
        _aged = 0;
        foreach ((string player, double left) in shelf.Stranded.ToList())
            if (here.Contains(player))
                if (left <= seconds)
                    shelf.Stranded.Remove(player);
                else
                    shelf.Stranded[player] = left - seconds;
        // (A gate may stand for days, and an exit is told of long after its entrance opened: whoever comes then is to learn of it all the same.)
        HashSet<string> kept = [.. _open.Values.Select(o => o.Trace), .. shelf.Untold.Select(u => u.Opening!.Trace)];
        foreach (Faded faded in Book.Pass(seconds, here, kept))
            Faded?.Invoke(faded);
    }

    private OpeningMark Open(long mouth, SignatureEnd end, Whose whose, Vector3D at, double metres, string? code = null) =>
        _open[mouth] = Book.Open(end, whose, at, metres, Life, code);

    private void Ask(OpeningMark opening)
    {
        if (config().Signatures)
            Listen?.Invoke(opening);
    }
}
