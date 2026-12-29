using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Never shown: the game shows a material only once every version of its shader is compiled, and compiles them all only once something
/// is made of it, seen or not. The first time after an update that takes longer than a wormhole stays open, which was then never seen.
/// So one opening, its cards and its shroud are made as the world loads. All mouths share their shaders: one is enough.
/// </summary>
internal sealed class WarmMouth : IDisposable
{
    private const RenderFlags Hidden = RenderFlags.SkipCulling | RenderFlags.SkipFarPlaneCulling;
    private readonly RootEntity _root;
    private readonly FieldMaterial _opening, _cards, _shroud;
    private readonly List<(IRuntimeMeshData Mesh, RuntimeModel Model, ModelEntity Entity)> _parts = new();

    public WarmMouth(EffectSettings settings)
    {
        _root = RenderEngineComponent.Instance.RenderContracts.CreateRootEntity("WormholeWarmMouth", WorldTransform.Identity);
        (_opening, _cards, _shroud) = (FieldMaterial.Opening(settings, MouthKind.Entrance), FieldMaterial.Cards(settings, MouthKind.Entrance), FieldMaterial.Shroud(settings, MouthKind.Entrance));
        Add(FieldMesh.Opening(_opening.Definition, FieldMaterial.Plain(settings)));
        Add(FieldMesh.Cards(_cards.Definition));
        Add(FieldMesh.Shroud(_shroud.Definition));
    }

    private void Add(IRuntimeMeshData mesh)
    {
        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        RuntimeModel model = render.CreateRuntimeModel(mesh, RenderRuntimeDataType.Unknown);
        _parts.Add((mesh, model, render.CreateModelEntity("WormholeWarmMouth", model, RelativeTransform.Identity, _root, Hidden)));
    }

    public void Dispose()
    {
        foreach ((_, _, ModelEntity entity) in _parts)
            entity.Dispose();
        _root.Dispose();
        foreach ((IRuntimeMeshData mesh, RuntimeModel model, _) in _parts)
        {
            model.Dispose();
            (mesh as IDisposable)?.Dispose();
        }
        _parts.Clear();
        _opening.Dispose();
        _cards.Dispose();
        _shroud.Dispose();
    }
}
