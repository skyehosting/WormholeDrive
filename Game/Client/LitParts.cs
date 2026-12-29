using System.Collections.Immutable;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Materials;
using WormholeDrive.Game.Effects;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The moving parts of a drive that glow. Each is a thing of its own for the game, drawn apart from the block, and it comes and goes:
/// so they are looked through again and again, and what is new is dressed.
/// </summary>
internal sealed class LitParts(Entity block, StringId glows)
{
    private const int Deep = 2; // a part, and one that it carries
    private const double LooksEvery = 0.25; // seconds

    private readonly Dictionary<Entity, (ModelEntity Drawn, MaterialDefinition Worn)> _dressed = [];
    private MaterialDefinition? _worn;
    private double _look = double.NegativeInfinity;

    /// <param name="material">Null: back to what their models have.</param>
    public void Wear(MaterialDefinition? material, double now)
    {
        if (ReferenceEquals(material, _worn) && now - _look < LooksEvery && now >= _look)
            return;
        (_worn, _look) = (material, now);
        foreach (Entity gone in _dressed.Keys.Where(p => p.Gone()).ToList())
            _dressed.Remove(gone);
        if (block.Gone())
            return;
        Dress(block, material, Deep);
        if (material == null)
            _dressed.Clear();
    }

    /// <summary>What takes paint is drawn as a block is, the rest as any thing (tools/content/definitions.py, moving_part).</summary>
    private static ModelEntity? Drawn(Entity part) => part.TryGet<BlockSubpartRenderComponent>()?.FullRenderEntity ?? part.TryGet<ModelRenderBaseComponent>()?.RenderModelEntity;

    private void Dress(Entity whole, MaterialDefinition? material, int deep)
    {
        foreach (Entity part in whole.TryGetDirectChilds())
        {
            if (Drawn(part) is { IsValid: true } drawn)
            {
                bool dressed = _dressed.TryGetValue(part, out var was) && was.Drawn.Equals(drawn);
                if (material == null && dressed)
                    drawn.ResetMaterial(glows);
                else if (material != null && !(dressed && ReferenceEquals(was.Worn, material)))
                {
                    drawn.SetMaterials(ImmutableArray.Create(new MeshPartMaterialPair(glows, material)));
                    _dressed[part] = (drawn, material);
                }
            }
            if (deep > 1)
                Dress(part, material, deep - 1);
        }
    }
}
