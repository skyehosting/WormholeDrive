using Keen.VRage.Core.Game.Data;
using SE2Core;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Server;

/// <summary>
/// After a reload, opens again the gates that were open, at no cost. Done by the drive with the smaller name, once both
/// ends are loaded and still point at each other. A link whose partner points elsewhere ends at once; one whose partner
/// doesn't turn up within a minute ends then.
/// </summary>
internal sealed class GateRestore(GateLinks gates)
{
    private readonly Dictionary<string, double> _waiting = new();

    public void Tick(List<WormholeDriveComponent> drives, double now, WormholeServer server)
    {
        foreach (WormholeDriveComponent drive in drives)
        {
            if (!drive.GateOpen || server.Holding(drive) != null)
            {
                _waiting.Remove(drive.GateId);
                continue;
            }
            WormholeDriveComponent? partner = drives.FirstOrDefault(d => d.GateId == drive.PartnerId);
            if (partner == null)
            {
                if (!_waiting.TryGetValue(drive.GateId, out double since))
                    _waiting[drive.GateId] = now;
                else if (now - since > 60)
                    End(drive);
                continue;
            }
            _waiting.Remove(drive.GateId);
            if (partner.PartnerId != drive.GateId || !partner.GateOpen)
            {
                End(drive); // the other end has moved on: this end must not stay "linked" with no gate
                continue;
            }
            drive.LinkTo(partner); // (while the gate waits, for power say, a save has to know the other end as well)
            if (string.CompareOrdinal(drive.GateId, partner.GateId) > 0 || server.Holding(partner) != null)
                continue;
            if (GateLinks.SameStation(drive, partner))
            {
                Log.Write($"The gate between {drive.Name} and {partner.Name} doesn't open again: both stand on the same station.");
                End(drive);
                End(partner);
                continue;
            }
            double km = (partner.Entity.Data.GetWorldTransform().Position - drive.Entity.Data.GetWorldTransform().Position).Length() / 1000;
            if ((drive.Working || partner.Working) && GateLinks.OnStation(drive) && GateLinks.OnStation(partner))
                server.Link(drive, partner, km, gates.Place(drive), gates.Place(partner), again: true);
        }
    }

    private void End(WormholeDriveComponent drive)
    {
        (drive.GateOpen, drive.PartnerId) = (false, "");
        _waiting.Remove(drive.GateId);
    }
}
