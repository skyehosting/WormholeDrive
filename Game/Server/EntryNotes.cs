using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Tells everybody who flies up to an entrance where it leads and who can shut it (<see cref="EntryLine"/>), once for each opening.
/// Players can turn it off for themselves (EntryNotes in effects.json).</summary>
internal sealed class EntryNotes(WhoIsWhere people, ServerNews news)
{
    private readonly HashSet<(long Mouth, int Player)> _told = new();
    private double _lookedAt;

    /// <summary>Where one of the server's own gates leads.</summary>
    public required Func<Mouth, string?> Leads { get; init; }

    /// <param name="canBeShut">Whether the server's rules let a tunnel be shut on people.</param>
    public void Tick(IReadOnlyList<Wormhole> holes, IReadOnlyList<WormholeDriveComponent> drives, bool canBeShut, double now)
    {
        if (now - _lookedAt < 1 && now >= _lookedAt)
            return;
        _lookedAt = now;
        List<Mouth> open = holes.Where(h => !h.Closing && h.DarkSeconds == null).SelectMany(h => h.Mouths)
            .Where(m => m is { Waiting: false, Kind: not MouthKind.Exit } && m.Cycle.PhaseAt(m.Age(now)) <= MouthPhase.Open).ToList();
        if (_told.Count > 0)
            _told.RemoveWhere(t => !open.Any(m => m.Id == t.Mouth));
        if (open.Count == 0)
            return;
        foreach (WhoIsWhere.Player player in people.All(now))
        {
            if (player.At is not { } at || !(player.Grid ?? player.Body).Data.TryGet<RigidBodyData>(out RigidBodyData moves))
                continue;
            foreach (Mouth mouth in open)
                if (EntryLine.Approaches(at, moves.LinearVelocity, mouth.Door.Centre, mouth.Door.Axis, mouth.Cycle.Radius) && _told.Add((mouth.Id, player.Client.Id)))
                    Say(player, mouth, drives, canBeShut);
        }
    }

    private void Say(WhoIsWhere.Player player, Mouth mouth, IReadOnlyList<WormholeDriveComponent> drives, bool canBeShut)
    {
        Wormhole hole = mouth.Hole;
        HashSet<Entity> ship = player.Grid?.TryGet<Keen.Game2.Simulation.WorldObjects.CubeGrids.CubeGridComponent>() is { } grid ? WhoIsWhere.PartsOf(grid) : [];
        if (hole is { IsGate: false, Drive: { } own } && !own.Entity.Gone() && ship.Contains(own.Grid.Entity))
            return; // aboard the ship that opened it: they know, and have it in their panel
        bool drive = drives.Any(d => !d.Entity.Gone() && ship.Contains(d.Grid.Entity));
        news.To(player.Client, new News { Hint = new Hint(Hint.Entry, "Wormhole", EntryLine.Text(hole.Standing ? Leads(mouth) : null, hole.Kilometres, canBeShut && !hole.Standing, drive)) });
    }
}
