using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// The dampeners of everything that travels together, off from going in until it has flown clear of the exit, and then as
/// they were. Left on, they would burn against the speed the ship is given and stop it dead the moment it is let go.
/// </summary>
internal sealed class Dampeners
{
    private readonly List<Entity> _on;
    private bool _released;

    private Dampeners(List<Entity> on) => _on = on;

    /// <summary>The names of the grids that had them on, to put a ship found after a restart right.</summary>
    public string[] Names => _on.Select(Name).Distinct().ToArray();

    /// <summary>
    /// The grids it holds off right now, each by name and where it is. A save notes them: a world loaded from it has them back on
    /// (<see cref="DampenerRestore"/>). None once they are back on.
    /// </summary>
    public List<HeldOff> HeldNow() => _released ? [] : _on.Where(g => !g.Gone() && g.Data.TryGet<WorldTransform>(out _))
        .Select(g => new HeldOff(Name(g), g.Data.GetWorldTransform().Position)).ToList();

    /// <summary>Whether it holds those of this grid off.</summary>
    public bool Holds(Entity grid) => !_released && _on.Contains(grid);

    public static Dampeners Log(Travellers group) => new(group.Grids.Where(g => g.Data.Has<DampeningData>()).ToList());

    public static Dampeners LogStranded(Travellers group, IReadOnlyCollection<string> names) => new(group.Grids.Where(g => names.Contains(Name(g))).ToList());

    /// <summary>Takes over what another has held of the same ship, so it all comes back on together. What has left the ship since has its own back at once.</summary>
    public void Join(Dampeners other, Travellers group)
    {
        List<Entity> left = other._on.Except(group.Grids).ToList();
        _on.AddRange(other._on.Except(_on).Except(left).ToList());
        other._released = true;
        new Dampeners(left).Release();
    }

    /// <summary>Off, whoever switches them on meanwhile.</summary>
    public void Hold()
    {
        if (_released)
            return;
        foreach (Entity grid in _on)
            if (!grid.Gone())
                grid.Data.TryRemove<DampeningData>();
    }

    /// <summary>Puts them back on. Once: after that this does nothing.</summary>
    public void Release()
    {
        if (_released)
            return;
        _released = true;
        foreach (Entity grid in _on)
            if (!grid.Gone() && !grid.Data.Has<DampeningData>())
                grid.Data.Set(default(DampeningData));
    }

    /// <summary>A grid's name, the one way grids are named in what is written down: the game gives them none of their own that outlives a save.</summary>
    public static string Name(Entity grid) => grid.Get<CubeGridComponent>().DisplayName.RawText ?? "";
}
