using Keen.VRage.Core.Render;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Render.Data;

namespace WormholeDrive.Game.Effects;

/// <summary>Makes states (ways to draw a material) of our own out of the game's.</summary>
internal static class SameState
{
    /// <summary>The game's state in every way but the shader that colours it.</summary>
    /// <param name="told">What the shader is told for all it draws, where that is something else than the game's.</param>
    public static MaterialStateDefinition WithShader(this MaterialStateDefinition games, string name, Guid id, ShaderFileHandle shader, Type? told = null)
    {
        var s = DefinitionHelper.CreateObjectBuilder<MaterialStateDefinitionObjectBuilder>();
        s.Guid = id;
        s.Name = name;
        s.VertexShader = games.VertexShader;
        s.PixelShader = shader;
        foreach (string macro in games.Macros)
            s.Macros.Add(macro);
        s.EntityDataType = games.EntityDataType;
        s.InstanceDataType = games.InstanceDataType;
        s.GlobalDataType = told ?? games.GlobalDataType;
        s.MaterialDataType = games.MaterialDataType;
        s.TopologyType = games.TopologyType;
        s.VertexStream0Type = games.VertexStream0Type;
        s.VertexStream1Type = games.VertexStream1Type;
        s.VertexStream2Type = games.VertexStream2Type;
        s.OrderLayer = games.OrderLayer;
        s.OrderLayerOffset = games.OrderLayerOffset;
        s.Blend = games.Blend;
        s.Flags = games.Flags;
        // (What the player has chosen for these goes by the option itself, so ours follows it as the game's own does.)
        foreach (MaterialStateOptionsDefinition option in games.Options)
            s.Options.Add(option);
        return RuntimeDefinitionHelper.Create<MaterialStateDefinition>(s, null, keepBuilderGuid: true);
    }
}
