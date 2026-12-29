using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Tells the players near a drive what its lights show, for the drives with models that have such lights.</summary>
/// <param name="stands">How a drive stands now, but for how far it has cooled and charged: that is reckoned here.</param>
/// <param name="km">How far its next jump goes.</param>
/// <param name="batteries">What the batteries of its ship would give it, in kWh. (Looking goes through every block aboard.)</param>
internal sealed class LightsTold(ServerNews news, Func<WormholeDriveComponent, DriveStands> stands, Func<WormholeDriveComponent, double> km,
    Func<WormholeDriveComponent, double> batteries)
{
    private const double Every = 0.2, Seen = 1500, LookEvery = 5; // s; m; s
    private readonly Dictionary<WormholeDriveComponent, (DriveLight Light, double At)> _told = new();
    /// <summary>How hot each was at its hottest since it was last cold.</summary>
    private readonly Dictionary<WormholeDriveComponent, double> _hottest = new();
    private readonly Dictionary<WormholeDriveComponent, (double Kwh, double At)> _batteries = new();
    private readonly Random _chance = new();
    private double _at = double.NegativeInfinity;

    public void Tick(IReadOnlyCollection<WormholeDriveComponent> drives, double now)
    {
        if (now - _at < Every)
            return;
        _at = now;
        IReadOnlyList<Vector3D> people = news.Whereabouts();
        foreach (WormholeDriveComponent drive in drives)
        {
            if (drive.Look == null || drive.Entity.Gone() || drive.Grid.Entity.Gone())
                continue;
            double cooled = Cooled(drive);
            var at = drive.Entity.Data.GetWorldTransform().Position;
            if (!people.Any(p => (p - at).LengthSquared() < Seen * Seen))
            {
                _told.Remove(drive); // (whoever comes near is told at once)
                continue;
            }
            DriveStands how = stands(drive);
            DriveLight light = DriveLight.Of(how with { Cooled = cooled, Charged = how.On ? Charged(drive, now) : 0 }, km(drive)); // (one that is off shows nothing: no need to look)
            if (_told.TryGetValue(drive, out var last) && last.Light == light && now - last.At < DriveLightNews.Again)
                continue;
            _told[drive] = (light, now);
            news.ToNear(at, Seen, new News { Light = new DriveLightNews(drive.GateId, at, drive.InGrid, light.Lamp, light.Full, light.Km) { Size = drive.Size } });
        }
    }

    private double Cooled(WormholeDriveComponent drive)
    {
        double hot = drive.Heat.Degrees;
        if (hot <= 0)
        {
            _hottest.Remove(drive);
            return 1;
        }
        double most = _hottest[drive] = Math.Max(hot, _hottest.GetValueOrDefault(drive));
        return 1 - hot / most;
    }

    /// <summary>What it holds of what its next wormhole costs, and what the batteries would add where that isn't enough.</summary>
    private double Charged(WormholeDriveComponent drive, double now)
    {
        double own = drive.StoredKj / PowerPrice.KilojoulesPerKwh, needed = drive.NeededKwh;
        if (needed <= 0 || own >= needed)
            return 1;
        if (!_batteries.TryGetValue(drive, out var held) || now - held.At > LookEvery)
            _batteries[drive] = held = (batteries(drive), now - LookEvery * 0.5 * _chance.NextDouble()); // (not all of a station's in the same frame)
        return (own + held.Kwh) / needed;
    }

    public void Forget(WormholeDriveComponent drive)
    {
        _told.Remove(drive);
        _hottest.Remove(drive);
        _batteries.Remove(drive);
    }
}
