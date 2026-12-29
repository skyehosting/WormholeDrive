using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What a gate on a player's station does at this moment.</summary>
public enum GateState { Shut, Open, Down }

/// <summary>
/// Who is told what about the gates on players' stations. Their owner and the owner's faction read everything as it is. Everybody else
/// reads what the owner lets them: a name or a code, and where it was when they came by; never what state it is in, and never why it
/// doesn't answer. All that is sent of a gate goes through here.
/// </summary>
/// <param name="together">Whether two players are one and the same, or in one faction. Asked each time.</param>
public sealed class GateSights(GateBook gates, PlaceBook book, Func<string, string, bool> together, Func<double> now)
{
    /// <summary>In place of a name, in what is read by people who may not know which gate it is.</summary>
    public const string Nameless = "a players' gate";
    /// <summary>The id such a gate goes by in their list.</summary>
    public const string Hidden = "g:?";
    private const double SilentFor = 600; // seconds; after that it may be asked again from the list

    private readonly Dictionary<string, (GateState State, string Partner)> _live = new();
    private readonly Dictionary<(string Player, string Id), double> _silent = new();

    /// <summary>Every drive has been looked at once: what isn't there now is gone, and not merely not seen yet.</summary>
    public bool Surveyed { get; set; }
    public GateBook Gates => gates;

    /// <summary>A drive stands on its station.</summary>
    /// <param name="partner">The drive its gate leads to; empty: none.</param>
    public void See(GateSeen seen, GateState state, string partner)
    {
        string? before = gates.IdOf(seen.Drive);
        string id = gates.See(seen);
        if (before != null && before != id)
            _live.Remove(before);
        _live[id] = (state, partner);
    }

    /// <summary>A drive stands on no station any more, or is gone.</summary>
    public void Lost(string drive)
    {
        if (gates.IdOf(drive) is { } id)
            _live.Remove(id);
    }

    /// <summary>Only these drives are left.</summary>
    public void Left(IReadOnlySet<string> drives)
    {
        foreach (string id in _live.Keys.Where(id => gates.Of(id) is not { } mark || !drives.Contains(mark.Drive)).ToList())
            _live.Remove(id);
    }

    /// <summary>Whether a player is its owner, or in the owner's faction.</summary>
    public bool Friend(string player, string id) => gates.Of(id) is { } mark && Friend(player, mark);

    /// <summary>Whether its owner lets a player know of it.</summary>
    public bool MayKnow(string player, string id) => gates.Of(id) is { } mark && (mark.Found != GateMark.OwnOnly || Friend(player, mark));

    /// <summary>Whether only its owner's faction may know of it.</summary>
    public bool Secret(string id) => gates.Of(id) is { Found: GateMark.OwnOnly };

    /// <summary>Whether it stands in a player's list without having been found: it is theirs, or their faction's.</summary>
    public bool Given(string player, string id) => gates.Of(id) is { Stood: true } mark && Friend(player, mark) && !book.Hidden(player, id);

    public IEnumerable<string> GivenTo(string player) => gates.All.Where(g => g.Mark.Stood && Friend(player, g.Mark) && !book.Hidden(player, g.Id)).Select(g => g.Id);

    /// <summary>A gate as one player may see it; null: there is none. Whether it is in their list is not asked here.</summary>
    public FoundPlace? Find(string player, string id)
    {
        if (gates.Of(id) is not { } mark)
            return null;
        bool friend = Friend(player, mark);
        PlaceState state = !friend ? MayKnow(player, id) && !Silent(player, id) ? PlaceState.Fine : PlaceState.Silent
            : !_live.TryGetValue(id, out var live) ? Surveyed || mark.Drive.Length == 0 ? PlaceState.Gone : PlaceState.Fine
            : live.State switch { GateState.Open => PlaceState.Fine, GateState.Down => PlaceState.Down, _ => PlaceState.Shut };
        return new FoundPlace(state, book.NameOf(player, id) ?? Named(mark, friend), new Goal(mark.Middle, GoalKind.Station, mark.Zone));
    }

    /// <summary>What a player reads for it if they have given it no name.</summary>
    public string NameFor(string player, string id) => gates.Of(id) is { } mark ? Named(mark, Friend(player, mark)) : Nameless;

    /// <summary>What it is called where everybody aboard reads it, or stands beside whoever does.</summary>
    /// <param name="picker">Whoever picked it: a name they gave it is theirs to tell.</param>
    public string Openly(string picker, string id) => gates.Of(id) is not { Found: not GateMark.OwnOnly } mark ? Nameless : book.NameOf(picker, id) ?? Named(mark, friend: false);

    /// <summary>What a drive is set to, by the id it has in this player's list.</summary>
    public string? GoalFor(string player, string? goal) => goal != null && Aims.IsGate(goal) && !book.Knows(player, goal) && !MayKnow(player, goal) ? Hidden : goal;

    public static string Code(GateMark mark) => $"Gate {mark.Code}";

    /// <summary>Where its gate leads, for its owner and their faction; null: nowhere.</summary>
    public string? LeadsTo(string player, string id)
    {
        if (!Friend(player, id) || !_live.TryGetValue(id, out var live) || live.State != GateState.Open || live.Partner.Length == 0)
            return null;
        if (gates.IdOf(live.Partner) is not { } other || !MayKnow(player, other))
            return "another station";
        bool knows = Friend(player, other) || gates.Of(other)!.Found == GateMark.ByName || book.Knows(player, other);
        return knows ? PlaceTexts.Short(book.NameOf(player, other) ?? NameFor(player, other)) : "another station";
    }

    /// <summary>Whether its gate is open now.</summary>
    public bool Stands(string id) => _live.TryGetValue(id, out var live) && live.State == GateState.Open;

    /// <summary>Whether this player reads that it is open: its owner and their faction do.</summary>
    public bool SeenOpen(string player, string id) => Friend(player, id) && Stands(id);

    /// <summary>Whether it goes into a ship's list: for its owner and their faction only while it is open. A stranger's list says nothing of that: from it anybody could watch from afar when a gate opens.</summary>
    public bool Listed(string player, string id) => !Friend(player, id) || Stands(id) || !Surveyed && !_live.ContainsKey(id); // (this world has only just begun: it isn't known yet)

    /// <summary>The places of gates near a spot, whether anything is still there or not.</summary>
    public IEnumerable<string> Near(Vector3D at, double metres) => gates.All.Where(g => g.Mark.Stood && ((Vector3D)g.Mark.At - at).LengthSquared() <= metres * metres).Select(g => g.Id);

    /// <summary>A player comes by a gate, aboard a ship that notices it.</summary>
    /// <returns>New: they are to be told. Again: only their list has changed.</returns>
    public Discovery ComesBy(string player, string id)
    {
        if (!MayKnow(player, id))
            return Discovery.Known;
        if (Friend(player, id))
            return book.Discover(player, id) == Discovery.Known ? Discovery.Known : Discovery.Again; // (it was in their list already)
        if (Stands(id))
        {
            bool answers = _silent.Remove((player, id));
            Discovery found = book.Discover(player, id);
            return found == Discovery.Known && answers ? Discovery.Again : found;
        }
        if (!book.Knows(player, id))
            return Discovery.Known;
        bool answered = !Silent(player, id);
        _silent[(player, id)] = now();
        return answered ? Discovery.Again : Discovery.Known;
    }

    /// <summary>A stranger's drive is about to open a wormhole to a gate: only now is it looked whether it is there.</summary>
    public void Knock(string player, string id)
    {
        if (Friend(player, id))
            return;
        if (Stands(id))
            _silent.Remove((player, id));
        else
            _silent[(player, id)] = now();
    }

    /// <summary>So many seconds have gone by: what has been gone, or closed to strangers, for a day goes out of the lists.</summary>
    public void Pass(double seconds)
    {
        if (!Surveyed)
            return;
        // (All in one go: hundreds of gates, each looked for in everybody's lists, would hold up the server. One that is gone is nobody's friend's.)
        HashSet<string> over = gates.Pass(seconds, _live.Keys.ToHashSet()).ToHashSet();
        over.UnionWith(gates.All.Where(g => GateBook.Closed(g.Mark)).Select(g => g.Id));
        book.Drop(over, (player, id) => !Friend(player, id));
        foreach (var old in _silent.Where(s => now() - s.Value > SilentFor || now() < s.Value).Select(s => s.Key).ToList())
            _silent.Remove(old);
    }

    private bool Silent(string player, string id) => _silent.TryGetValue((player, id), out double since) && now() - since is >= 0 and <= SilentFor;

    private bool Friend(string player, GateMark mark) => mark.Owner.Length > 0 && player.Length > 0 && together(mark.Owner, player);

    private static string Named(GateMark mark, bool friend) => (friend || mark.Found == GateMark.ByName) && mark.Name.Length > 0 ? mark.Name : Code(mark);
}
