using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Gates between players' stations that a warhead collapsed: links the same two drives again after a while, at no cost, as after a
/// reload (<see cref="GateRestore"/>). Known by the drives' names, so that nothing depends on the blocks staying the same objects.
/// The server's own gates see to themselves (<see cref="StationGates"/>).
/// </summary>
internal sealed class GateRebuild(GateLinks gates)
{
    private sealed record Waiting(string A, string B, string NameA, string NameB, double At);

    private readonly List<Waiting> _waiting = new();

    /// <summary>Tells a drive's crew.</summary>
    public required Action<WormholeDriveComponent, string, Tone> Tell { get; init; }

    public void Add(WormholeDriveComponent a, WormholeDriveComponent b, double at)
    {
        _waiting.RemoveAll(w => w.A == a.GateId || w.B == a.GateId || w.A == b.GateId || w.B == b.GateId);
        _waiting.Add(new Waiting(a.GateId, b.GateId, Station(a), Station(b), at));
    }

    /// <summary>Seconds until the gate of a drive stands again; null if it waits for none.</summary>
    public double? Left(string drive, double now) => _waiting.FirstOrDefault(w => w.A == drive || w.B == drive) is { } one ? Math.Max(0, one.At - now) : null;

    /// <summary>One of its drives was switched off: it isn't built again, and the other station is told. False if it waited for none.</summary>
    public bool CallOff(string drive, IReadOnlyList<WormholeDriveComponent> drives)
    {
        if (_waiting.FirstOrDefault(w => w.A == drive || w.B == drive) is not { } one)
            return false;
        _waiting.Remove(one);
        bool first = one.A == drive;
        if (Find(first ? one.B : one.A, drives) is { } other)
            Tell(other, $"The gate isn't built again: {(first ? one.NameA : one.NameB)} has called it off.", Tone.Refused);
        return true;
    }

    public void Tick(IReadOnlyList<WormholeDriveComponent> drives, IReadOnlyCollection<(Vector3D Centre, double Radius)> standing, double now, WormholeServer server)
    {
        foreach (Waiting one in _waiting.Where(w => w.At <= now).ToList())
        {
            WormholeDriveComponent? a = Find(one.A, drives), b = Find(one.B, drives);
            if (a != null && b != null && a.PartnerId == one.B && b.PartnerId == one.A && server.Holding(a) != null)
            {
                _waiting.Remove(one); // somebody has linked the two by hand
                continue;
            }
            switch (GateAgain.Next(now - one.At, End(a, one.NameA, standing), End(b, one.NameB, standing), out string why))
            {
                case GateStep.Link:
                    _waiting.Remove(one);
                    double km = (b!.Entity.Data.GetWorldTransform().Position - a!.Entity.Data.GetWorldTransform().Position).Length() / 1000;
                    server.Link(a, b, km, gates.Place(a), gates.Place(b));
                    Log.Write($"The gate between {one.NameA} and {one.NameB} built itself again after a warhead.");
                    foreach (WormholeDriveComponent end in new[] { a, b })
                        Tell(end, "The gate has built itself again.", Tone.Info);
                    break;
                case GateStep.GiveUp:
                    _waiting.Remove(one);
                    Log.Write($"The gate between {one.NameA} and {one.NameB}: {why}");
                    foreach (WormholeDriveComponent end in new[] { a, b }.OfType<WormholeDriveComponent>())
                        Tell(end, why, Tone.Refused);
                    break;
            }
        }
        GateEnd End(WormholeDriveComponent? drive, string station, IReadOnlyCollection<(Vector3D Centre, double Radius)> openings) => drive == null
            ? new GateEnd(station, false, false, false, false, false)
            : new GateEnd(station, GateLinks.OnStation(drive), drive.Block.Enabled, drive.Working, drive.GateOpen || server.Holding(drive) != null, Apart.Clear(gates.Place(drive).Centre, drive.GateMetres / 2, openings));
    }

    private static WormholeDriveComponent? Find(string name, IReadOnlyList<WormholeDriveComponent> drives) => drives.FirstOrDefault(d => d.GateId == name && !d.Entity.Gone());

    private static string Station(WormholeDriveComponent drive) => drive.Grid.DisplayName.EvaluateText();
}
