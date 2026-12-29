using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.Render.Materials;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// The lights of our drives: the mirror, the ring round it, the lamps along the side and the displays, and the ball of a station machine, all by one shader (DriveLight.hlsl).
/// It is drawn as the game draws its LCD panels, which are made to have a material each that changes as they run. What a drive is to show goes
/// to the shader in that material (<see cref="Show"/>).
/// <para>Made as a world is shown and put away before it unloads, as <see cref="CutGlass"/> is, for the same reasons.</para>
/// </summary>
internal sealed class LightShader : IDisposable
{
    private static readonly Guid Panels = new("f0506eb6-3ac9-4fc8-845f-62d6014c1790"), Ours = new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a68");
    private static readonly ShaderFileHandle PanelsShader = new(@"geometry\materials\lcdpixel.hlsl");
    /// <summary>How much of what was there a frame ago is trusted less by the game's upscaler: what is in the mirror moves otherwise than the glass.</summary>
    private const float Moves = 0.5f;
    private const double Finest = 0.004; // of a core's power: less isn't seen

    private readonly RenderContracts _render = RenderEngineComponent.Instance.RenderContracts;
    private readonly MaterialStateDefinition _state;
    private readonly PBRMaterialDefinition _sheet;
    private readonly StateWatch _compiled;
    // Never shown: it has the game compile our shader as the world loads.
    private readonly RuntimeMaterialHandle<LCDMaterialDefinition> _first;
    private readonly RootEntity _root;
    private readonly IRuntimeMeshData _mesh;
    private readonly RuntimeModel _model;
    private readonly ModelEntity _unseen;

    /// <summary>Whether a drive may wear it: it is compiled.</summary>
    public bool Ready => _compiled.Ready;

    /// <param name="sheet">What the lights show without the shader: the pictures on it are what the displays show with it too.</param>
    /// <exception cref="NotSupportedException">The game draws its panels another way now.</exception>
    public LightShader(PBRMaterialDefinition sheet)
    {
        if (!Singleton<DefinitionManager>.Instance.TryGetDefinition<MaterialStateDefinition>(Panels, out MaterialStateDefinition? panels) || panels.PixelShader is not { } shader
            || !shader.Equals(PanelsShader) || (Type)panels.MaterialDataType != typeof(LCDMaterialDefinition))
            throw new NotSupportedException("the game draws its panels another way now");
        _sheet = sheet;
        _state = panels.WithShader("WormholeLight", Ours, new ShaderFileHandle(WormholeShaders.Project, WormholeShaders.Light));
        _first = Make(new DriveLook(1, false, 0, 0));
        _compiled = new StateWatch([_first.Material.Guid]);
        _root = _render.CreateRootEntity("WormholeLight", WorldTransform.Identity);
        _mesh = FieldMesh.Bolt(_first.Material);
        _model = _render.CreateRuntimeModel(_mesh, RenderRuntimeDataType.Unknown);
        _unseen = _render.CreateModelEntity("WormholeLight", _model, RelativeTransform.Identity, _root, 0);
    }

    /// <summary>Looks whether it has been compiled, until it has.</summary>
    /// <exception cref="NotSupportedException">It can't be, in this game.</exception>
    public void Ask(double now) => _compiled.Ask(now);

    /// <summary>A material for one drive, dark until it is told more. To be given back before this is.</summary>
    public RuntimeMaterialHandle<LCDMaterialDefinition> Make(DriveLook look)
    {
        var material = RuntimeDefinitionHelper.Create<LCDMaterialDefinition>(DefinitionHelper.CreateObjectBuilder<LCDMaterialDefinitionObjectBuilder>(), null, keepBuilderGuid: true);
        material.SetRuntimeState(_state);
        _sheet.AssignToDefinition(material);
        material.EmissivityMultiplier = (float)look.Deep; // (the shader has its own strength: this carries how deep the mirror is, or how hard a core works)
        material.ScreenAspectRatio = 1;
        material.FSRMaskAmount = Moves;
        material.Orientation = default(DriveLight).Told(look.OnGlass);
        return new RuntimeMaterialHandle<LCDMaterialDefinition>(material, _render);
    }

    /// <summary>Has a drive's lights show this.</summary>
    /// <param name="power">How hard its core works, 0 to 1, for one that has a core and no mirror.</param>
    public static void Show(LCDMaterialDefinition material, DriveLight light, DriveLook look, double power)
    {
        if (look.Core != null && Math.Abs(material.EmissivityMultiplier - power) > Finest)
            material.EmissivityMultiplier = (float)power;
        int told = light.Told(look.OnGlass);
        if (material.Orientation != told)
            material.Orientation = told; // (the material goes to the renderer again by itself)
    }

    public void Dispose()
    {
        _unseen.Dispose();
        _model.Dispose();
        (_mesh as IDisposable)?.Dispose();
        _root.Dispose();
        _first.Dispose();
    }
}
