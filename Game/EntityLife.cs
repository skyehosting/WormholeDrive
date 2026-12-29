using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Builders;
using Keen.VRage.DCS.Components;

namespace WormholeDrive.Game;

/// <summary>Whether an entity we hold on to still exists: ships get ground down, merged and unloaded while we wait.</summary>
internal static class EntityLife
{
    public static bool Gone(this Entity? entity)
    {
        try
        {
            if (entity == null || EntityAllocator.IsStub(entity))
                return true;
            var scene = entity.Data.Scene;
            return scene == null || !scene.IsEntityAlive(entity.DEntity);
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>
    /// Whether it is out in the world. One that is being taken away still exists for a moment, but the physics it was part of may be
    /// freed already: asking what is joined to it then doesn't fail, it takes the whole game down.
    /// </summary>
    public static bool InWorld(this Entity? entity, Session session) => !entity.Gone() && session.IsEntityInScene(entity!);
}
