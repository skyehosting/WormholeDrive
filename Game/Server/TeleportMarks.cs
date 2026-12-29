using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Keeps the game's own mark for a teleport (<see cref="Teleported"/>) on ships for a moment after they were moved, so that no player's game
/// can miss it (<see cref="KeptMark"/>). Ships only: a person's own game starts their movement over at every mark, so they get the one
/// the move itself gives them.
/// </summary>
internal sealed class TeleportMarks
{
    private readonly Dictionary<Entity, KeptMark> _marks = [];
    private bool _failed;

    /// <summary>These were moved just now, or are about to be in the world's next step.</summary>
    public void Keep(IEnumerable<Entity> grids, double now)
    {
        foreach (Entity grid in grids)
            _marks[grid] = new KeptMark(now);
    }

    /// <summary>Once a step, after everything that moves ships.</summary>
    public void Tick(double now)
    {
        if (_marks.Count == 0)
            return;
        foreach ((Entity grid, KeptMark mark) in _marks.ToList())
        {
            if (grid.Gone() || !mark.Step(now) || !Mark(grid))
                _marks.Remove(grid);
            else
                Hooks.SolidInPlace.Run(() => PartsAfterJump.Look(grid.Data));
        }
    }

    private bool Mark(Entity grid)
    {
        try
        {
            if (!grid.Data.Has<Teleported>())
                return false;
            grid.Data.Set(new Teleported { Value = true });
            return true;
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"A ship's teleport can't be marked for longer than the game does it: {ex.Message}");
            _failed = true;
            return false;
        }
    }
}
