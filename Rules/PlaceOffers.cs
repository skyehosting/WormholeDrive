using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A place that one player holds out to another, until they take it or don't want it.</summary>
/// <param name="Place">The place's id. A set point is copied as it was at that moment (its name and where it is); of others these are empty.</param>
/// <param name="Left">Seconds this world runs until it is withdrawn.</param>
public sealed record PlaceOffer(string Id, string From, string Place, string Name, Spot At, double Left);

/// <summary>What has become of an offer. <see cref="Many"/>, <see cref="Refused"/>: they are to be left alone.</summary>
public enum Offered { No, Yes, NotTheirs, Many, Refused }

/// <summary>What has become of a place that somebody took.</summary>
public enum Taken { No, Yes, Full }

/// <summary>
/// Passing a place on to another player, of whatever faction. Nothing comes into anybody's list that they haven't taken themselves, and
/// nobody can be flooded: so many offers at a time, and nothing more for a while from somebody they have refused. A gate goes only to
/// whom its owner lets find it, asked as it is offered, shown and taken.
/// </summary>
public sealed class PlaceOffers(PlacesFile file, PlaceBook book, Func<WormholeConfig> config, Func<double> now)
{
    /// <summary>How their ids begin.</summary>
    public const string Offer = "o:";
    private const double Lasts = 86_400, Pace = 600, Peace = 3600; // seconds
    private const int FromOne = 3, FromAll = 10, Often = 5; // offers open from one player, from everybody, and made by one in ten minutes

    private readonly Dictionary<(string From, string To), List<double>> _made = new();
    private readonly Dictionary<(string From, string To), double> _refused = new();

    /// <summary>Whether a player may be told of a place at all.</summary>
    public Func<string, string, bool> MayKnow { get; set; } = (_, _) => true;

    /// <summary>Whether a player may pass a place on: one of their own list, not one that somebody shares with them, nor a signature.</summary>
    public bool May(string player, string id) => config().SharePlaces && book.Knows(player, id) && MayKnow(player, id);

    /// <summary>One player offers a place to another, who is in the game.</summary>
    /// <param name="fresh">The other one hasn't been told of it yet.</param>
    public Offered Give(string from, string to, string id, out bool fresh)
    {
        fresh = false;
        if (from == to || !May(from, id))
            return Offered.No;
        if (!MayKnow(to, id))
            return Offered.NotTheirs;
        (string, string) pair = (from, to);
        if (_refused.TryGetValue(pair, out double at) && now() - at is >= 0 and < Peace)
            return Offered.Refused;
        List<double> made = _made.TryGetValue(pair, out List<double>? before) ? before : _made[pair] = [];
        made.RemoveAll(t => now() - t is < 0 or > Pace);
        if (made.Count >= Often)
            return Offered.Many;
        // (Whether they know it already is not told: only that it has been offered.)
        if (book.Knows(to, id) || Open(to).Any(o => o.Place == id))
        {
            made.Add(now());
            return Offered.Yes;
        }
        List<PlaceOffer> open = Of(to);
        if (open.Count >= FromAll || open.Count(o => o.From == from) >= FromOne)
            return Offered.Many;
        SetPoint? point = book.PointOf(from, id);
        open.Add(new PlaceOffer($"{Offer}{file.NextOffer++}", from, id, point?.Name ?? "", point?.At ?? default, Lasts));
        made.Add(now());
        fresh = true;
        return Offered.Yes;
    }

    /// <summary>What a player is offered, and may know of.</summary>
    public IReadOnlyList<PlaceOffer> Open(string player) => !config().SharePlaces || file.Players.GetValueOrDefault(player) is not { Offers.Count: > 0 } own ? []
        : own.Offers.Where(o => MayKnow(player, o.Place) && !book.Knows(player, o.Place)).ToList();

    /// <summary>Takes a place that was offered: it is the player's own from now on.</summary>
    /// <param name="most">How many set points they may have.</param>
    /// <param name="offer">Which one it was; null: there is no such.</param>
    public Taken Take(string player, string id, int most, out PlaceOffer? offer)
    {
        offer = Open(player).FirstOrDefault(o => o.Id == id);
        if (offer == null)
            return Taken.No;
        if (offer.Place.StartsWith(PlaceBook.Point, StringComparison.Ordinal))
        {
            if (book.Mark(player, offer.At, offer.Name, most) == null)
                return Taken.Full;
        }
        else
        {
            book.Away(player, offer.Place); // (also one they forgot a moment ago and are still beside: they ask for it)
            book.Discover(player, offer.Place);
        }
        file.Players[player].Offers.RemoveAll(o => o.Id == id);
        return Taken.Yes;
    }

    /// <summary>A player doesn't want it, nor anything else from the same one for a while.</summary>
    public PlaceOffer? Refuse(string player, string id)
    {
        if (file.Players.GetValueOrDefault(player) is not { } own || own.Offers.FirstOrDefault(o => o.Id == id) is not { } offer)
            return null;
        own.Offers.RemoveAll(o => o.From == offer.From);
        _refused[(offer.From, player)] = now();
        return offer;
    }

    /// <summary>So many seconds have gone by. Offers whose time is up go, and those of places that can't be taken any more.</summary>
    /// <param name="exists">Whether there still is such a place (a set point is a copy, and always is).</param>
    public void Pass(double seconds, Func<string, bool> exists)
    {
        foreach ((string player, PlayerPlaces own) in file.Players)
            if (own.Offers.Count > 0)
                own.Offers = own.Offers.Select(o => o with { Left = o.Left - seconds })
                    .Where(o => o.Left > 0 && MayKnow(player, o.Place) && !book.Knows(player, o.Place) && (o.Place.StartsWith(PlaceBook.Point, StringComparison.Ordinal) || exists(o.Place))).ToList();
        foreach (var old in _made.Where(m => m.Value.All(t => now() - t is < 0 or > Pace)).Select(m => m.Key).ToList())
            _made.Remove(old);
        foreach (var old in _refused.Where(r => now() - r.Value is < 0 or > Peace).Select(r => r.Key).ToList())
            _refused.Remove(old);
    }

    private List<PlaceOffer> Of(string player) => (file.Players.TryGetValue(player, out PlayerPlaces? own) ? own : file.Players[player] = new PlayerPlaces()).Offers;
}
