using System.Collections.Immutable;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Model;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Materials;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>One drive whose lights we have hold of: what they wear in place of the dark ones its model has.</summary>
internal sealed class LitDrive(Entity block, DriveLook look) : IDisposable
{
    /// <summary>What our models call the part that glows, and what it is called in each piece of a broken one. (Names a model doesn't have are passed over.)</summary>
    private const string Part = "VesperLight";
    private const int MostPieces = 15; // (no block has more: tools/content/drives/piece_layout.py)
    private static readonly ImmutableArray<StringId> Parts =
        [StringId.Get(Part), .. Enumerable.Range(1, MostPieces).SelectMany(i => new[] { StringId.Get($"Fracture_{i:00}_Hide-{Part}"), StringId.Get($"Fracture_{i:00}-{Part}") }), StringId.Get($"Moving_Hide-{Part}"), StringId.Get($"Moving-{Part}")];

    private readonly LitParts _parts = new(block, StringId.Get(Part));
    private readonly ArmourPlates? _armour = look.Armour > 0 ? new ArmourPlates(block, look.Armour, look.Core?.Heart) : null;
    private readonly LiveCore? _core = look.Core is { } core ? new LiveCore(block, core) : null;
    private BlastBlades? _blades;
    private RuntimeMaterialHandle<LCDMaterialDefinition>? _own;
    private MaterialDefinition? _worn;

    public Entity Block => block;
    public DriveLook Look => look;
    public bool Gone => block.Gone();
    public Vector3D Place => block.Data.GetWorldTransform().Position;

    /// <param name="picture">What it wears for a state while the <paramref name="shader"/> can't be used (null).</param>
    /// <param name="seen">Near enough to see its plates move, and not behind the camera.</param>
    /// <param name="away">How far the camera is from it, in metres.</param>
    /// <param name="passed">A ship goes through the gate it holds open.</param>
    /// <param name="settings">How this player wants effects to look.</param>
    public void Show(DriveLight light, LightShader? shader, Func<Lamp, MaterialDefinition?> picture, double now, bool seen, double away, bool passed, EffectSettings settings)
    {
        _core?.Move(light.Lamp, passed, now, seen, away, shader != null ? settings : null);
        _armour?.Move(light.Lamp, _core?.Pressure ?? 0, now, seen);
        if (look.Blades)
            light = light with { Lamp = (_blades ??= new BlastBlades(block, light.Lamp)).Move(light.Lamp, now) };
        if (shader == null)
        {
            Wear(picture(light.Lamp), now);
            return;
        }
        RuntimeMaterialHandle<LCDMaterialDefinition> own = _own ??= shader.Make(look);
        LightShader.Show(own.Material, light, look, _core?.Shown ?? 0);
        Wear(own.Material, now);
    }

    /// <summary>Back to what its model has; what it wore is given back to the renderer.</summary>
    public void TakeOff()
    {
        Wear(null, 0);
        _armour?.LetGo();
        _core?.LetGo();
        _blades?.LetGo();
        _blades = null;
        _own?.Dispose();
        _own = null;
    }

    private void Wear(MaterialDefinition? material, double now)
    {
        _parts.Wear(material, now);
        if (ReferenceEquals(_worn, material) || Gone || block.TryGet<BlockRenderComponent>() is not { } drawn || block.TryGet<BlockModelComponent>() is not { } model)
            return;
        _worn = material;
        if (material == null)
        {
            drawn.SetMaterialReplacements(this, null);
            return;
        }
        ImmutableArray<MeshPartMaterialPair> all = [.. Parts.Select(p => new MeshPartMaterialPair(p, material))];
        var whole = model.Definition.Model;
        var broken = model.Definition.GetFracturedVersion(whole);
        drawn.SetMaterialReplacements(this, new Dictionary<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>
        {
            [whole] = all, [broken] = all, [model.Definition.GetDamagedVersion(whole)] = all, [model.Definition.GetDamagedVersion(broken)] = all,
        });
    }

    public void Dispose() => TakeOff();
}
