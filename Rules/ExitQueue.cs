using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A ship on its way out of an opening, as far as the others there are concerned.</summary>
/// <param name="Aside">Its place across the opening, from the middle.</param>
/// <param name="Half">Half its width.</param>
/// <param name="Length">Its whole length.</param>
/// <param name="WayOut">How far it flies until its stern is out.</param>
/// <param name="Speed">How fast it comes out, in m/s.</param>
/// <param name="SlowTo">What it is slowed to after that (<see cref="ArrivalSpeed"/>); 0: it isn't.</param>
public readonly record struct Outbound(Vector3D Aside, double Half, double Length, double WayOut, double Speed, double SlowTo)
{
    /// <summary>When it went in: those who came one behind the other come out so, also where they fit beside each other.</summary>
    public double TakenIn { get; init; }

    /// <summary>Seconds until its stern is out.</summary>
    public double Seconds => WayOut / Math.Max(Speed, 1);
}

/// <summary>
/// Who may come out of an opening when. One after another where they would touch; those that fit beside each other, side by side, as far
/// behind each other as they went in (all who went in while the exit was still forming arrive at once). And it
/// knows how long the first in line has been waiting with the way free: only that is a jam, waiting behind others is none.
/// </summary>
public sealed class ExitQueue
{
    /// <summary>Metres to spare between two ships.</summary>
    public const double Spare = 10;
    private const double Remembered = 300; // seconds: how long a slowed ship may matter to a very long one behind it

    private readonly record struct Left(Outbound Ship, double At)
    {
        /// <summary>When the opening is clear of it, and a second more. (A creeping one is not waited for longer than this.)</summary>
        public double Clear => At + Math.Min(15, Ship.Seconds + 1);
    }

    private readonly Dictionary<long, List<Left>> _out = new();
    private readonly Dictionary<long, List<long>> _line = new();
    private readonly Dictionary<long, (long Mouth, double TakenIn, double At)> _held = new(); // those somebody was in the way of when they were last asked for
    private const double Asks = 0.5; // seconds: whoever hasn't been asked for since isn't waiting any more
    private readonly Dictionary<long, double> _turnSince = new(); // of the first in each line: since when nothing has been before it

    /// <summary>Whether nobody who came out before is in a ship's way.</summary>
    public bool Free(long mouth, in Outbound ship, double now)
    {
        if (_out.TryGetValue(mouth, out List<Left>? before))
            foreach (Left last in before)
                if ((last.Ship.Aside - ship.Aside).Length() < last.Ship.Half + ship.Half + Spare
                        ? now < last.Clear || RunsInto(ship, last, now)
                        : now < Math.Min(last.Clear, last.At + ship.TakenIn - last.Ship.TakenIn))
                    return false;
        return true;
    }

    /// <summary>In how many seconds it is a ship's turn. Infinite where nobody can say yet: others wait before it, or one ahead is slow to get clear.</summary>
    public double Until(long mouth, long id, in Outbound ship, double now)
    {
        var mine = (ship.TakenIn, id);
        if (_held.Any(h => h.Key != id && h.Value.Mouth == mouth && (h.Value.TakenIn, h.Key).CompareTo(mine) < 0 && now - h.Value.At < Asks))
            return double.PositiveInfinity;
        double until = 0;
        if (_out.TryGetValue(mouth, out List<Left>? before))
            foreach (Left last in before)
            {
                double free = (last.Ship.Aside - ship.Aside).Length() < last.Ship.Half + ship.Half + Spare ? last.Clear : Math.Min(last.Clear, last.At + ship.TakenIn - last.Ship.TakenIn);
                until = Math.Max(until, free - now);
            }
        return until <= 0 && !Free(mouth, ship, now) ? double.PositiveInfinity : until;
    }

    /// <summary>
    /// Asked every moment for a ship whose trip is over: whether it is its turn. Nobody is in its way, nor is there one waiting for its own turn that
    /// went in before it: a small one beside a big one doesn't slip out past it.
    /// </summary>
    public bool Turn(long mouth, long id, in Outbound ship, double now)
    {
        if (!Free(mouth, ship, now))
        {
            _held[id] = (mouth, ship.TakenIn, now);
            return false;
        }
        var mine = (ship.TakenIn, id);
        return !_held.Any(h => h.Key != id && h.Value.Mouth == mouth && (h.Value.TakenIn, h.Key).CompareTo(mine) < 0 && now - h.Value.At < Asks);
    }

    /// <summary>
    /// Whether a ship that came out now would catch up with one that is slowed ahead of it. It is slowed in the same way, but only once
    /// its own stern is out: by then its nose is its whole length ahead of the opening.
    /// </summary>
    private static bool RunsInto(in Outbound ship, in Left last, double now)
    {
        if (last.Ship.SlowTo <= 0)
            return false;
        double behind = now + ship.Seconds - (last.At + last.Ship.Seconds), further = Math.Max(0, ship.Speed - last.Ship.Speed) * ArrivalSpeed.Within / 2;
        return behind * Math.Min(last.Ship.SlowTo, last.Ship.Speed) < ship.Length + further + Spare;
    }

    /// <summary>Asked every moment for a ship that waits to come out: for how many seconds it has been its turn. 0: it isn't.</summary>
    public double Waited(long mouth, long id, in Outbound ship, double now)
    {
        if (!_line.TryGetValue(mouth, out List<long>? line))
            _line[mouth] = line = [];
        if (!line.Contains(id))
            line.Add(id);
        if (line[0] != id)
            return 0;
        if (!Free(mouth, ship, now) || !_turnSince.ContainsKey(mouth))
            _turnSince[mouth] = now;
        return now - _turnSince[mouth];
    }

    /// <summary>A ship starts to come out.</summary>
    public void Leaves(long mouth, long id, in Outbound ship, double now)
    {
        Gone(id);
        if (!_out.TryGetValue(mouth, out List<Left>? before))
            _out[mouth] = before = [];
        before.Add(new Left(ship, now));
    }

    /// <summary>A ship waits no longer: it is out, or somewhere else, or no more.</summary>
    public void Gone(long id)
    {
        _held.Remove(id);
        foreach ((long mouth, List<long> line) in _line.ToList())
        {
            if (line.FirstOrDefault() == id)
                _turnSince.Remove(mouth);
            if (line.Remove(id) && line.Count == 0)
                _line.Remove(mouth);
        }
    }

    /// <summary>Forgets who came out long ago.</summary>
    public void Forget(double now)
    {
        foreach ((long mouth, List<Left> before) in _out.ToList())
            if (before.RemoveAll(s => s.Clear + (s.Ship.SlowTo > 0 ? Remembered : 0) < now) > 0 && before.Count == 0)
                _out.Remove(mouth);
    }
}
