using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Next favourite and previous favourite, on a cockpit's hotbar. The game doesn't say who pressed: it is taken for whoever sits at a
/// hotbar aboard, or is the only one there; with more than one nobody's favourites are read out.
/// </summary>
internal sealed class FavouriteKeys(PlaceBook book, GoalBook goals, PlaceDesk desk, PlaceRows rows, WhoIsWhere people, DriveAccess access, Requests requests, Planets planets, ServerNews news, Func<WormholeConfig> config, Func<double> now)
{
    private readonly RequestLimit _limit = new();

    public void Serve() => requests.On("favourite", (asker, drive, request) =>
    {
        if (!_limit.Allows(drive.GateId.GetHashCode(), now()))
            return;
        if ((asker ?? WhoPressed(drive)) is { } who)
            Go(who, drive, back: request.Id == "back");
        else
            Say(people.Aboard(drive.Grid, now()).Select(p => p.Client).Distinct().Select(requests.WhoIs).OfType<Asker>(), drive, FavouriteRound.WhoseFavourites, Tone.Refused);
    });

    private void Go(Asker who, WormholeDriveComponent drive, bool back)
    {
        IReadOnlyList<string> stars = book.Stars(who.Key);
        WormholeConfig rules = config().For(drive.Size);
        Vector3D at = drive.Entity.Data.GetWorldTransform().Position;
        bool flies = rules.JumpToPlaces && !GateLinks.OnStation(drive);
        // (A place that is gone for this player is no favourite any more, though its star may still be there.)
        IReadOnlyList<PlaceRow> list = rows.For(who.Key, drive.GateId, TransitLanes.LaneAt(at) >= 0 ? null : at, flies, rules, planets.All(now()), out _, shut: true);
        stars = stars.Where(s => list.Any(r => r.Id == s && r.Star)).ToList();
        string? last = goals.Picked(drive.GateId)?.Goal is { } goal && stars.Contains(goal) ? goal : goals.Of(drive.GateId)?.Round;
        if (stars.Count == 0)
            Say([who], drive, FavouriteRound.None, Tone.Refused);
        else if (FavouriteRound.Next(stars, list, last, back) is not { } next)
            Say([who], drive, FavouriteRound.NoneInReach, Tone.Refused);
        else
        {
            bool picked = desk.Pick(who, drive, next.Row.Id, towards: false);
            goals.Reached(drive.GateId, next.Row.Id);
            if (picked)
                Say([who], drive, FavouriteRound.Says(next.Row, next.Number, stars.Count), Tone.Info);
        }
    }

    /// <summary>The one it can only have been; null: there are several, or nobody.</summary>
    private Asker? WhoPressed(WormholeDriveComponent drive)
    {
        List<WhoIsWhere.Player> aboard = people.Aboard(drive.Grid, now());
        List<Asker> could = Allowed(aboard);
        return could.Count == 1 ? could[0] : Allowed(aboard.Where(AtHotbar)) is [{ } only] ? only : null;

        List<Asker> Allowed(IEnumerable<WhoIsWhere.Player> some) =>
            some.Select(p => requests.WhoIs(p.Client)).OfType<Asker>().DistinctBy(a => a.Key).Where(a => access.MayUse(drive, a.Identity)).ToList();
    }

    private static bool AtHotbar(WhoIsWhere.Player player) =>
        player.Body.AsInterface<ISeatable>()?.CurrentSeat?.Entity is { } seat && BlockToolbarServerComponent.TryGetAt(seat, 0) != null;

    private void Say(IEnumerable<Asker> to, WormholeDriveComponent drive, string text, Tone tone) =>
        news.ToPlayers(to.Select(a => a.Client), new News { Notice = new Notice(drive.Name, text, tone) });
}
