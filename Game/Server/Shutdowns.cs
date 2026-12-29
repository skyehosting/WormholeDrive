using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>One who dropped out of a tunnel.</summary>
/// <param name="Share">How much of the way they had behind them, 0 to 1.</param>
internal readonly record struct Fallen(long Trip, bool Ship, double Share, Vector3D At);

/// <summary>
/// Shuts a tunnel on everybody inside: by its drive's own switch, or by "Shut down tunnel" in the panel or on a hotbar. Looks at every
/// drive's switch each tick, before anything else is done with the drives, so whatever flips it counts, and a core that is about to
/// burst is saved by it. Whose tunnels they are goes by the drives' names (<see cref="Wormhole.Owners"/>), who may do it by
/// <see cref="ShutdownRight"/>.
/// </summary>
internal sealed class Shutdowns(Func<WormholeConfig> config, DriveAccess access, TripRunner trips, ShipOpener opener, WhoIsWhere people, ServerNews news)
{
    /// <summary>A press that is carried out in the next tick. Who may do what is looked at as it is pressed, while the drive is there.</summary>
    private sealed record Wish(WormholeDriveComponent Drive, Press Press, Asker? Asker, bool OpenToAll, bool Own);

    /// <summary>What came of one press.</summary>
    private sealed class Outcome
    {
        public bool Any, Dropped, ClosedOnly;
        public List<Fallen> Fallen { get; } = [];
        public int Arriving;
        /// <summary>The drives at the other ends of gates, and whether their guests dropped out.</summary>
        public List<(WormholeDriveComponent Drive, bool Dropped)> Others { get; } = [];
        public ShutCount Who => new(Fallen.Count(f => f.Ship), Fallen.Count(f => !f.Ship), Arriving);
    }

    private const double SayEvery = 10; // seconds between two texts about one drive's switch
    private readonly SwitchWatch _switches = new();
    private readonly List<Wish> _wishes = new();
    private readonly Dictionary<string, double> _saidAt = new();

    public required Func<IReadOnlyList<WormholeDriveComponent>> Drives { get; init; }
    public required Func<IReadOnlyList<Wormhole>> Holes { get; init; }
    /// <summary>Lets the openings of one that has been marked as ended fall shut, without a word.</summary>
    public required Action<Wormhole> FallShut { get; init; }
    public required Action<WormholeDriveComponent, string, Tone> Tell { get; init; }
    /// <summary>Whether a ship is on its way in through one of its openings now.</summary>
    public required Func<Wormhole, bool> HalfIn { get; init; }
    /// <summary>Whatever waits to build itself again for a drive of that name doesn't. False if nothing did.</summary>
    public required Func<string, bool> NoRebuild { get; init; }

    /// <summary>"Shut down tunnel", from the panel (then it is known who asks) or a hotbar.</summary>
    public void Asked(Asker? asker, WormholeDriveComponent drive) =>
        _wishes.Add(new Wish(drive, asker == null ? Press.Hotbar : Press.Button, asker, access.OpenToAll(drive), asker != null && access.Theirs(drive, asker.Identity)));

    /// <summary>Right after the drives have been looked up, and before anything is done with them.</summary>
    public void Tick(double now)
    {
        List<WormholeDriveComponent> off = Drives().Where(d => !d.Entity.Gone() && _switches.WentOff(d.Block, d.Block.Enabled)).ToList();
        if (off.Count == 0 && _wishes.Count == 0)
            return;
        List<Wish> wishes = [.. off.Where(_ => ShutdownRight.Allowed(config().TunnelShutdown, Press.Switch)).Select(d => new Wish(d, Press.Switch, null, access.OpenToAll(d), false)), .. _wishes];
        _wishes.Clear();
        var done = new HashSet<string>(); // (pressed twice in one tick: the second finds nothing left, and doesn't say so)
        foreach (Wish wish in wishes)
            try
            {
                CarryOut(wish, done, now);
            }
            catch (Exception ex)
            {
                Log.Write($"The tunnel of {wish.Drive.Name} couldn't be shut down: {ex}");
            }
    }

    private void CarryOut(Wish wish, HashSet<string> done, double now)
    {
        string id = wish.Drive.GateId;
        if (!ShutdownRight.Allowed(config().TunnelShutdown, wish.Press))
        {
            Answer(wish, ShutdownText.NotAllowed, now);
            return;
        }
        Outcome came = End(wish, now);
        if (!came.Any)
        {
            if (wish.Press != Press.Switch && !done.Contains(id))
                Answer(wish, ShutdownText.Nothing, now);
            return;
        }
        done.Add(id);
        done.UnionWith(came.Others.Select(o => o.Drive.GateId)); // (both ends of a gate in one tick: the second crew has been told by the first)
        bool again = wish.Press != Press.Button && _saidAt.TryGetValue(id, out double said) && now - said < SayEvery;
        if (again && came.Who.Nobody)
            return; // (a switch flipped to and fro, or a hotbar pressed again and again)
        _saidAt[id] = now;
        string text = came.Dropped ? ShutdownText.Crew(wish.Press, came.Who) : came.ClosedOnly ? ShutdownText.CrewClosed(wish.Press) : ShutdownText.CrewCalledOff(wish.Press);
        if (!wish.Drive.Entity.Gone())
            Tell(wish.Drive, text, Tone.Info);
        if (wish.Asker is { } asker && !people.IsAt(asker.Client, wish.Drive, 0, now))
            news.To(asker.Client, new News { Notice = new Notice(wish.Drive.Name, text, Tone.Info) });
        foreach ((WormholeDriveComponent other, bool dropped) in came.Others.Where(o => !o.Drive.Entity.Gone()))
            Tell(other, ShutdownText.OtherEnd(NameOf(wish.Drive), dropped, came.Who), Tone.Refused);
        Log.Write($"The tunnel of {wish.Drive.Name} on {NameOf(wish.Drive)} was {(came.Dropped ? "shut down" : came.ClosedOnly ? "closed" : "called off")} by {wish.Asker?.Name ?? (wish.Press == Press.Switch ? "its switch" : "a hotbar")}{(came.Dropped ? ": " + ShutdownText.Fate(came.Who) : ".")}"
            + string.Concat(came.Fallen.Select(f => $" Trip {f.Trip} at {f.Share * 100:0}% ({f.At.X:0}, {f.At.Y:0}, {f.At.Z:0}).")));
    }

    /// <summary>Ends all that belongs to a drive: what is still being worked out, what waits to build itself again, and every tunnel of its with somebody in it.</summary>
    private Outcome End(Wish wish, double now)
    {
        WormholeDriveComponent drive = wish.Drive;
        string id = drive.GateId;
        var came = new Outcome { Any = opener.Plotting(drive) };
        opener.Cancel(drive);
        came.Any |= NoRebuild(id);
        foreach (Wormhole hole in Holes().Where(h => h.Owners.Contains(id)).ToList())
        {
            int inside = trips.Inside(hole);
            if (!hole.End.LeftToShut(hole.Closed(now), inside, HalfIn(hole)))
                continue;
            WormholeDriveComponent? other = hole.Owners.FirstOrDefault(o => o != id) is { } name ? Drives().FirstOrDefault(d => d.GateId == name && !d.Entity.Gone()) : null;
            if (!ShutdownRight.Shuts(wish.Press, hole.OwnersGate, other is { Working: true, Block.Enabled: true }))
                continue; // the other station carries the gate alone
            bool drops = ShutdownRight.DropsOut(wish.Press, wish.OpenToAll, wish.Own, !hole.OwnersGate || other != null && access.Together(drive, other));
            EndStep step = hole.End.Take(drops ? EndCause.Shut : EndCause.Closed);
            came.Any = true; // (with nothing to do: it was closed already, and those inside can't be dropped out from here)
            came.Dropped |= drops;
            came.ClosedOnly |= !drops;
            try
            {
                if (step.HasFlag(EndStep.DropOut))
                {
                    List<Fallen> fallen = trips.DropOut(hole, wish.Press == Press.Switch ? DropWhy.Switch : DropWhy.Shut, spareTheLast: true, now);
                    came.Fallen.AddRange(fallen);
                    came.Arriving += inside - fallen.Count;
                }
            }
            finally
            {
                if (step.HasFlag(EndStep.Close))
                    FallShut(hole); // (whatever went wrong: marked as ended, it would stand open for ever)
            }
            if (other != null && step != EndStep.Nothing)
                came.Others.Add((other, drops));
        }
        Unlink(wish, came);
        return came;
    }

    /// <summary>A gate from before the world was loaded that hasn't opened again yet.</summary>
    private void Unlink(Wish wish, Outcome came)
    {
        WormholeDriveComponent drive = wish.Drive;
        if (!drive.GateOpen || came.Any)
            return;
        WormholeDriveComponent? other = Drives().FirstOrDefault(d => d.GateId == drive.PartnerId && !d.Entity.Gone());
        if (Holes().Any(h => !h.Closing && h.Owners.Contains(drive.GateId)) || !ShutdownRight.Shuts(wish.Press, gate: true, other is { Working: true, Block.Enabled: true }))
            return;
        (drive.GateOpen, drive.PartnerId) = (false, "");
        if (other != null)
            (other.GateOpen, other.PartnerId) = (false, "");
        came.Any = true;
    }

    /// <summary>For whoever pressed; the drive's crew where nobody knows who that was.</summary>
    private void Answer(Wish wish, string text, double now)
    {
        if (wish.Asker is { } asker)
            news.To(asker.Client, new News { Notice = new Notice(wish.Drive.Name, text, Tone.Refused) });
        else if (!wish.Drive.Entity.Gone())
            Tell(wish.Drive, text, Tone.Refused);
    }

    private static string NameOf(WormholeDriveComponent drive) => drive.Entity.Gone() ? drive.Name : drive.Grid.DisplayName.EvaluateText();
}
