using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Lets the owner of a station and their faction say who can find its gate. Whoever may merely use the drive, because it is shared with everyone, may not.</summary>
internal sealed class GateDesk(GateSights sights, PlayersGates gates, DriveAccess access, Func<WormholeConfig> config)
{
    /// <summary>Somebody has chosen.</summary>
    public event Action<Asker>? Changed;

    public void Serve(Requests requests) => requests.On(ServerWords.Findable, (asker, drive, request) =>
    {
        if (asker != null && PlaceOf(asker, drive) is { } id && sights.Gates.Choose(id, request.Id))
            Changed?.Invoke(asker);
    });

    /// <summary>Who can find the gate of this drive. Null: it has none, or this player has no say in it.</summary>
    public GateFinds? For(Asker who, WormholeDriveComponent drive) => PlaceOf(who, drive) is { } id && sights.Gates.Of(id) is { } mark
        ? new GateFinds(mark.Found, mark.Name.Length > 0 ? mark.Name : GateSights.Code(mark), GateSights.Code(mark)) : null;

    private string? PlaceOf(Asker who, WormholeDriveComponent drive)
    {
        if (!GateLinks.OnStation(drive) || !GateLinks.CanGate(drive, config()) || !access.Theirs(drive, who.Identity))
            return null;
        if (sights.Gates.IdOf(drive.GateId) == null)
            gates.Look(drive); // (built a moment ago)
        return sights.Gates.IdOf(drive.GateId);
    }
}
