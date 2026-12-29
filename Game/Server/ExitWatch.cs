using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Looks once more at the exit of a wormhole that leads to a place, a few seconds before it opens, and moves it if somebody is in its way by now (<see cref="ExitMove"/>).</summary>
internal sealed class ExitWatch(Session session, Func<WormholeConfig> config, Space space)
{
    private const double Before = 6; // seconds before it opens

    private sealed class Check(ExitMove move)
    {
        public ExitMove Move { get; } = move;
        public Landing? Look { get; set; }
    }

    private readonly Dictionary<Mouth, Check> _checks = new();
    private readonly Random _chance = new();

    public void Tick(double now, IReadOnlyCollection<Trip> trips)
    {
        foreach (Trip trip in trips)
            if (trip is { ExitMouth: { Waiting: true } exit, Hole.Goal: { } goal, Early: false, Voyage: { } voyage } && !_checks.ContainsKey(exit)
                && voyage.Remaining(now) < config().CueFor(exit.Cycle.OpeningSeconds).Lead + Before)
            {
                var arrival = new Arrival(goal.Where, exit.Cycle.Radius, trip.Width / 2, config().For(trip.Hole.Kind), _chance);
                _checks[exit] = new Check(new ExitMove(exit.Door.Centre, exit.Door.Axis, arrival, _chance));
            }
        foreach ((Mouth exit, Check check) in _checks.ToList())
            if (exit.Waiting)
                Look(exit, check, now, trips);
            else if (check.Look != null || !exit.Hole.Mouths.Contains(exit) || exit.Hole.Riding == 0)
            {
                // (It has opened: where it is, it stays.)
                check.Look?.Dispose();
                check.Look = null;
                if (exit.Hole.Riding == 0)
                    _checks.Remove(exit);
            }
    }

    private void Look(Mouth exit, Check check, double now, IReadOnlyCollection<Trip> trips)
    {
        if (check.Move.Done)
            return;
        double half = trips.Where(t => t.ExitMouth == exit).Select(t => t.HalfLength).DefaultIfEmpty(1).Max();
        // (All openings but itself.)
        Surroundings all = space.Now(now, []), around = all with { Taken = all.Taken.Where(o => o.Centre != exit.Door.Centre).ToList() };
        if (check.Look is { } look)
        {
            if (!look.Poll(now))
                return;
            check.Move.Take(!look.Answered ? LookAnswer.Silent : look.NoRoom ? LookAnswer.NoRoom : LookAnswer.Clear, look.Shift, around);
            look.Dispose();
            check.Look = null;
            if (check.Move.Done && check.Move.Centre != exit.Door.Centre)
            {
                double far = (check.Move.Centre - exit.Door.Centre).Length();
                exit.MoveTo(check.Move.Centre);
                Log.Write($"Wormhole {exit.Hole.Id}: something stands at its exit by now, so it opens {far:0} m from there.");
            }
        }
        if (check.Move.Next(around) is { } next)
            check.Look = ExitFinder.At(session, next, exit.Door.Axis, exit.Cycle.Radius, half, now);
    }
}
