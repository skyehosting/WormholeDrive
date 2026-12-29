using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Turns the blast blades of a Military drive (<see cref="BladeSnap"/>). The game puts them on the drive like every part that moves, but it can
/// only move parts by whether a block has power, not by what it does.
/// </summary>
internal sealed class BlastBlades(Entity block, Lamp now)
{
    /// <summary>The models of the blades, in their four tones of steel (tools/content/drives/line_up.py: BladeA to BladeD).</summary>
    private static readonly HashSet<Guid> Models = [new("e664943a-1734-5bd7-b2ea-d597332ae06c"), new("669973fe-77fe-5e2d-b392-954bc005394d"), new("8476cdb7-0893-587a-89d9-10b937d3d8f8"), new("409d4c37-429e-5048-a110-4b0daada797d")];

    private readonly BladeSnap _snap = new(now);
    private readonly Dictionary<Entity, RelativeTransform> _open = [];

    /// <summary>What the drive's lights are to show meanwhile.</summary>
    public Lamp Move(Lamp told, double now)
    {
        double shut = _snap.Move(told, now);
        if (shut > 0 || _open.Count > 0)
            Turn(shut);
        return _snap.Shown;
    }

    /// <summary>All of them open again, where the game hung them.</summary>
    public void LetGo() => Turn(0);

    private void Turn(double shut)
    {
        var way = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-shut * BladeSnap.Degrees * Math.PI / 180));
        if (shut > 0 && !block.Gone())
            foreach (Entity part in block.TryGetDirectChilds())
                if (!_open.ContainsKey(part) && part.TryGet<ModelComponent>() is { } model && Models.Contains(model.Definition.Guid))
                    _open[part] = HungPart.OnBlock(part.Data);
        foreach ((Entity blade, RelativeTransform open) in _open)
            if (!blade.Gone())
                blade.Data.Set(new RelativeTransform(open.Position, open.Orientation * way));
        if (shut <= 0)
            _open.Clear();
    }
}
