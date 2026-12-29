using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>One player passes a place on to another, by their name, and the other one takes it or doesn't (<see cref="PlaceOffers"/> says who may).</summary>
internal sealed class PlaceGiving(PlaceOffers offers, Aims aims, ServerNews news, Func<WormholeConfig> config)
{
    /// <summary>What a player's list holds has changed.</summary>
    public event Action<Asker>? Changed;
    /// <summary>Everybody who is in the game now.</summary>
    public required Func<IReadOnlyList<Asker>> Online { get; init; }
    public required Action<Asker, WormholeDriveComponent, string> Say { get; init; }

    public void Serve(Requests requests)
    {
        requests.On("give", (asker, drive, request) => Give(asker, drive, request.Id ?? "", request.Name));
        requests.On("take", (asker, drive, request) => Take(asker, drive, request.Id ?? ""));
        requests.On("refuse", (asker, _, request) =>
        {
            if (asker != null && offers.Refuse(asker.Key, request.Id ?? "") != null)
                Changed?.Invoke(asker);
        });
    }

    private void Give(Asker? asker, WormholeDriveComponent drive, string id, string? typed)
    {
        if (asker == null || !offers.May(asker.Key, id) || aims.Find(asker.Key, id) is not { State: not PlaceState.Gone } place)
            return;
        List<Asker> others = Online().Where(a => a.Key != asker.Key).DistinctBy(a => a.Key).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (WhoIsMeant.Find(typed, others, a => a.Name, out IReadOnlyList<Asker> several) is not { } to)
        {
            Say(asker, drive, several.Count > 0 ? ShareTexts.Several(Names(several)) : ShareTexts.Nobody(PlaceBook.Clean(typed), Names(others)));
            return;
        }
        Offered done = offers.Give(asker.Key, to.Key, id, out bool fresh);
        if (done == Offered.No)
            return;
        Say(asker, drive, done switch
        {
            Offered.Yes => ShareTexts.Offered(place.Name, to.Name),
            Offered.NotTheirs => ShareTexts.NotTheirs(to.Name),
            Offered.Refused => ShareTexts.LeftAlone(to.Name),
            _ => ShareTexts.TooMany(to.Name),
        });
        if (!fresh)
            return;
        // (By the name it has for them: what the giver calls a station or a gate is not theirs to read.)
        string name = id.StartsWith(PlaceBook.Point, StringComparison.Ordinal) ? place.Name : aims.Found(to.Key, id, null)?.Name ?? GateSights.Nameless;
        news.To(to.Client, new News { Notice = new Notice("Wormhole generator", ShareTexts.Offers(asker.Name, name), Tone.Info) });
        Changed?.Invoke(to);
    }

    private void Take(Asker? asker, WormholeDriveComponent drive, string id)
    {
        if (asker == null)
            return;
        int most = (int)config().SetPointsPerPlayer;
        switch (offers.Take(asker.Key, id, most, out PlaceOffer? offer))
        {
            case Taken.Full:
                Say(asker, drive, most > 0 ? PlaceTexts.TooManyPoints(most) : PlaceTexts.NoPoints);
                break;
            case Taken.Yes:
                Say(asker, drive, ShareTexts.Taken(offer!.Place.StartsWith(PlaceBook.Point, StringComparison.Ordinal) ? offer.Name : aims.Find(asker.Key, offer.Place)?.Name ?? "It"));
                break;
        }
        Changed?.Invoke(asker);
    }

    private static List<string> Names(IEnumerable<Asker> people) => people.Select(p => p.Name).ToList();
}
