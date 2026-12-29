using Keen.VRage.Core.Game.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Does what players ask for in the list of places: picks a goal for a drive, sets points, names, stars and forgets. The requests have
/// been checked already (<see cref="Requests"/>: they may use the drive and are there); here it is asked whether they know the place.
/// </summary>
internal sealed class PlaceDesk(PlaceBook book, GoalBook goals, Aims aims, SignatureWatch signatures, Stations stations, WhoIsWhere people, ServerNews news, Func<WormholeConfig> config, Func<double> now)
{
    /// <summary>What a player's list holds, or how it reads, has changed.</summary>
    public event Action<Asker>? Changed;
    /// <summary>What players share with their faction.</summary>
    public required SharedPlaces Shares { get; init; }
    /// <summary>Where a gate on a player's station is; null: it is none.</summary>
    public Func<string, Vector3D?> GateAt { get; set; } = _ => null;
    /// <summary>Whether a drive set to a gate, by this player, would show it to people who may not know it.</summary>
    public Func<WormholeDriveComponent, string, string, bool> TellsOthers { get; set; } = (_, _, _) => false;
    /// <summary>What a drive is set to has changed.</summary>
    public event Action<WormholeDriveComponent>? Aimed;

    public void Serve(Requests requests)
    {
        requests.On("goal", (asker, drive, request) => Pick(asker, drive, request.Id, towards: false));
        requests.On("towards", (asker, drive, request) => Pick(asker, drive, request.Id, towards: true));
        requests.On("point", (asker, drive, request) => ForPlayer(asker, who => SetPoint(who, drive, request.Name)));
        requests.On("name", (asker, _, request) => ForPlayer(asker, who => book.Rename(who.Key, request.Id ?? "", request.Name, IsTheirs(who, request.Id))));
        requests.On("star", (asker, _, request) => ForPlayer(asker, who => book.Star(who.Key, request.Id ?? "", IsTheirs(who, request.Id))));
        requests.On("forget", (asker, _, request) => ForPlayer(asker, who => signatures.Forget(who.Key, request.Id ?? "") || book.Forget(who.Key, request.Id ?? "", Beside(who, request.Id ?? ""))));
        requests.On("share", (asker, drive, request) => ForPlayer(asker, who => Share(who, drive, request.Id ?? "")));
    }

    /// <summary>Back to straight ahead: the slider has been moved.</summary>
    public void Ahead(WormholeDriveComponent drive)
    {
        if (goals.Ahead(drive.GateId))
            Aimed?.Invoke(drive);
    }

    /// <summary>Sets a drive to a place of a player's list, or says why it can't be. False: it is set as it was, or to none.</summary>
    public bool Pick(Asker? asker, WormholeDriveComponent drive, string? id, bool towards)
    {
        if (string.IsNullOrEmpty(id))
        {
            Ahead(drive);
            return false;
        }
        if (GateLinks.OnStation(drive))
            Say(asker, drive, PlaceTexts.StationDrive, Tone.Refused);
        else if (!config().JumpToPlaces)
            Say(asker, drive, PlaceTexts.OnlyAhead, Tone.Refused);
        else if (id == PlaceBook.Back)
        {
            if (goals.Of(drive.GateId)?.Back == null)
            {
                Say(asker, drive, PlaceTexts.NeverLeft, Tone.Refused);
                return false;
            }
            goals.Pick(drive.GateId, id, Aims.BackName, asker?.Key ?? "", towards);
            Aimed?.Invoke(drive);
            return true;
        }
        // (A hotbar doesn't say whose list to look in.)
        else if (asker != null && aims.Find(asker.Key, id) is { } place)
        {
            if (TellsOthers(drive, id, asker.Key))
            {
                Say(asker, drive, PlaceTexts.OwnShipsOnly, Tone.Refused);
                return false;
            }
            goals.Pick(drive.GateId, id, aims.Openly(asker.Key, id, place.Name), asker.Key, towards, place.From);
            Aimed?.Invoke(drive);
            return true;
        }
        return false;
    }

    private bool SetPoint(Asker who, WormholeDriveComponent drive, string? name)
    {
        int most = (int)config().SetPointsPerPlayer;
        // Where the player is, not the drive: a drive somebody left open to all must not tell strangers where it is.
        if (most <= 0 || people.All(now()).FirstOrDefault(p => p.Client.Equals(who.Client))?.At is not { } here)
            Say(who, drive, PlaceTexts.NoPoints, Tone.Refused);
        else if (TransitLanes.LaneAt(here) >= 0)
            Say(who, drive, PlaceTexts.InTunnel, Tone.Refused);
        else if (book.Mark(who.Key, here, name, most) is not { } point)
            Say(who, drive, PlaceTexts.TooManyPoints(most), Tone.Refused);
        else
        {
            Say(who, drive, PlaceTexts.PointSet(point.Name), Tone.Info, "event:/UI/gps_create");
            return true;
        }
        return false;
    }

    private bool Share(Asker who, WormholeDriveComponent drive, string id)
    {
        if (Shares.Toggle(who.Key, id) is not { } shared)
        {
            if (Shares.May(who.Key, id))
                Say(who, drive, ShareTexts.SharesEnough, Tone.Refused);
            return false;
        }
        string name = aims.Find(who.Key, id)?.Name ?? "";
        Say(who, drive, shared ? ShareTexts.IsShared(name, Shares.HasMates(who.Key)) : ShareTexts.IsNotShared(name), Tone.Info);
        return true;
    }

    /// <summary>Whether a place is in a player's list because somebody shares it with them.</summary>
    private bool IsTheirs(Asker who, string? id) => id is { Length: > 0 } && aims.Find(who.Key, id) is { From: not null };

    /// <summary>Whether a player is so near a station that they would find it again at once.</summary>
    private bool Beside(Asker who, string id) => (stations.All.TryGetValue(id, out StationPlace? station) ? station.Middle : GateAt(id)) is { } middle
        && people.All(now()).Any(p => p.Client.Equals(who.Client) && p.At is { } at && (at - middle).Length() <= 1.2 * config().DiscoverKm * 1000);

    private void ForPlayer(Asker? asker, Func<Asker, bool> does)
    {
        if (asker != null && does(asker))
            Changed?.Invoke(asker);
    }

    /// <summary>To one player, on screen.</summary>
    public void Say(Asker asker, WormholeDriveComponent drive, string text) => Say(asker, drive, text, Tone.Info);

    private void Say(Asker? asker, WormholeDriveComponent drive, string text, Tone tone, string? sound = null)
    {
        var said = new News { Notice = new Notice(drive.Name, text, tone) { Sound = sound } };
        if (asker != null)
            news.To(asker.Client, said);
        else
            news.ToPlayers(people.Aboard(drive.Grid, now()).Select(p => p.Client).Distinct(), said);
    }
}
