using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Glass that can be cut off at an opening. The game draws all its glass in three ways (shader states): panes that show from one
/// side, panes that show from both, and visors, which move with a body. Here is one of our own for each, the same but for the shader
/// (WormholeGlass.hlsl). The game can put one state in another's place on a single model, and that model keeps its materials, its
/// colours and what is hidden of it: so those who go through wear ours for as long as they do (<see cref="Client.PassingGlass"/>).
/// <para>Made as a world is shown, so that the shader is compiled long before anybody goes through, and put away just before that
/// world unloads. No model may wear it any more then: the renderer stops the game over a state it doesn't have.</para>
/// </summary>
internal sealed class CutGlass : IDisposable
{
    private static readonly ShaderFileHandle GamesShader = new(@"geometry\materials\pbrtransparentpixel.hlsl");
    /// <summary>The game's three, and the ids of ours: always the same ones, as every state we make (<see cref="FieldMaterial"/>).</summary>
    private static readonly (Guid Games, Guid Ours, bool Moves)[] Kinds =
    [
        (new("84886702-d56d-4404-a343-7fc98c238db8"), new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a65"), false),
        (new("5c12f1bd-f4c8-4626-86b5-0778e0613762"), new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a66"), false),
        (new("86c393cf-5cc6-47f4-9203-b6dbfc9bbad7"), new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a67"), true),
    ];
    private readonly List<PBRTransparentMaterialDefinition> _materials = new();
    // Never shown: they have the game compile our shader as the world loads.
    private readonly RootEntity _root;
    private readonly List<(IRuntimeMeshData Mesh, RuntimeModel Model, ModelEntity Drawn)> _unseen = new();
    private readonly StateWatch _compiled;
    private GlassCut[]? _told;

    /// <summary>Which of the game's states is to be exchanged for which of ours.</summary>
    public ImmutableArray<(MaterialStateDefinition From, MaterialStateDefinition To)> Swaps { get; }

    /// <summary>The game's states that glass is drawn with.</summary>
    public IReadOnlySet<Guid> GamesStates { get; }

    /// <summary>Whether it may be worn: it is compiled. (A state whose shader can't be compiled shows as the game's error material, on every window.)</summary>
    public bool Ready => _compiled.Ready;

    public CutGlass()
    {
        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        _root = render.CreateRootEntity("WormholeGlass", WorldTransform.Identity);
        try
        {
            (Swaps, _compiled) = Make(render);
        }
        catch (Exception)
        {
            Dispose(); // (nothing of it may stay behind in the renderer)
            throw;
        }
        GamesStates = Swaps.Select(s => s.From.Guid).ToHashSet();
        Tell([]); // (what the last world's was told stays with the renderer)
    }

    /// <summary>Ours for each of the game's, and what is never shown but has them compiled.</summary>
    /// <exception cref="NotSupportedException">The game has none of its three any more, as we know them.</exception>
    private (ImmutableArray<(MaterialStateDefinition From, MaterialStateDefinition To)> Swaps, StateWatch Compiled) Make(RenderContracts render)
    {
        var shown = new List<Guid>();
        var swaps = ImmutableArray.CreateBuilder<(MaterialStateDefinition, MaterialStateDefinition)>();
        foreach ((Guid games, Guid ours, bool moves) in Kinds)
        {
            // (Only what is still drawn as it was when our shader was written from the game's.)
            if (!Singleton<DefinitionManager>.Instance.TryGetDefinition<MaterialStateDefinition>(games, out MaterialStateDefinition? glass) || glass.PixelShader is not { } shader
                || !shader.Equals(GamesShader) || (Type)glass.GlobalDataType != typeof(GlobalCustomData) || (Type)glass.MaterialDataType != typeof(PBRTransparentMaterialDefinition))
                continue;
            MaterialStateDefinition cut = glass.WithShader("WormholeGlass", ours, new ShaderFileHandle(WormholeShaders.Project, WormholeShaders.Glass), typeof(Openings));
            // The renderer takes a state in with the first material that is drawn with it, and has it for as long as the world is shown.
            var b = DefinitionHelper.CreateObjectBuilder<PBRTransparentMaterialDefinitionObjectBuilder>();
            b.DefaultState = cut;
            var material = RuntimeDefinitionHelper.Create<PBRTransparentMaterialDefinition>(b, null, keepBuilderGuid: true);
            RenderEngineComponent.Instance.CommandBuffer.MaterialSystem_AddRuntimeMaterial(material);
            _materials.Add(material);
            swaps.Add((glass, cut));
            if (moves)
                continue; // (it would take a body to have it compiled: that comes with the first who wears it, who shows the game's until then)
            IRuntimeMeshData mesh = FieldMesh.Bolt(material);
            RuntimeModel model = render.CreateRuntimeModel(mesh, RenderRuntimeDataType.Unknown);
            _unseen.Add((mesh, model, render.CreateModelEntity("WormholeGlass", model, RelativeTransform.Identity, _root, 0)));
            shown.Add(material.Guid);
        }
        if (shown.Count == 0)
            throw new NotSupportedException("the game draws its windows another way now");
        return (swaps.ToImmutable(), new StateWatch(shown));
    }

    /// <summary>Looks whether it has been compiled, until it has.</summary>
    /// <exception cref="NotSupportedException">It can't be, in this game.</exception>
    public void Ask(double now) => _compiled.Ask(now);

    /// <summary>
    /// Tells it of the openings somebody goes through now, no more than <see cref="GlassCut.Most"/>. The renderer keeps this once for
    /// all that is drawn with these states, and goes over all its materials when it changes: so it is told only what is new.
    /// </summary>
    public void Tell(GlassCut[] openings)
    {
        if (_told != null && _told.AsSpan().SequenceEqual(openings))
            return;
        _told = openings;
        var told = new Openings(openings);
        RenderEngineComponent.Instance.RenderContracts.GetMaterialSystem().SetGlobalCustomData(in told);
    }

    public void Dispose()
    {
        foreach ((IRuntimeMeshData mesh, RuntimeModel model, ModelEntity drawn) in _unseen)
        {
            drawn.Dispose();
            model.Dispose();
            (mesh as IDisposable)?.Dispose();
        }
        _root.Dispose();
        foreach (PBRTransparentMaterialDefinition material in _materials)
            RenderEngineComponent.Instance.CommandBuffer.MaterialSystem_RemoveMaterial(material);
    }

    /// <summary>What the shader is told, laid out as it reads it (WormholeGlass.hlsl, CutOpenings).</summary>
    private struct Openings : IGlobalGPUData
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4, Size = 64)] // (the shader has each begin on a sixteenth byte)
        private struct Opening
        {
            public double StandsX, StandsY, StandsZ;
            public float Radius, Open;
            public float WayX, WayY, WayZ;
            public float Inside, Deep;
        }

        [InlineArray(GlassCut.Most)]
        private struct All
        {
            private Opening _first;
        }

        private All _all;

        public Openings(GlassCut[] openings)
        {
            for (int i = 0; i < Math.Min(openings.Length, GlassCut.Most); i++)
            {
                GlassCut o = openings[i];
                _all[i] = new Opening
                {
                    StandsX = o.Stands.X, StandsY = o.Stands.Y, StandsZ = o.Stands.Z, Radius = (float)o.Radius, Open = (float)o.Open,
                    WayX = (float)o.Way.X, WayY = (float)o.Way.Y, WayZ = (float)o.Way.Z, Inside = o.Inside ? 1 : 0,
                    Deep = (float)Math.Min(o.Deep, 1e9), // (a shader's compiler may take it that nothing is without end)
                };
            }
        }

        public int GPUImprintSize => Unsafe.SizeOf<All>();
        public void Convert(IGPUDataConvertor dataConvertor) => dataConvertor.Write(in _all);
        public void ConvertDefault(IGPUDataConvertor dataConvertor) => dataConvertor.Write(default(All));
    }
}
