using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.EngineComponents;

namespace WormholeDrive.Game.Effects;

/// <summary>The light that the core of a station machine throws on what is round it.</summary>
internal sealed class CoreLight : IDisposable
{
    private readonly RootEntity _root;
    private readonly PointLightEntity _light;

    public CoreLight()
    {
        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        _root = render.CreateRootEntity("WormholeCore", WorldTransform.Identity);
        _light = render.CreatePointLightEntity("WormholeCoreLight", default, RelativeTransform.Identity, _root, RelativeTransform.Identity, null, castShadows: false);
    }

    /// <param name="at">The middle of the ball, in the world.</param>
    public void Show(WorldTransform at, ColorLinear light)
    {
        _root.UpdateTransform(in at);
        _light.SetParameters(light, null);
    }

    public void Dispose()
    {
        _light.Dispose();
        _root.Dispose();
    }
}
