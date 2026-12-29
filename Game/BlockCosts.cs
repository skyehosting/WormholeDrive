using System.Collections.Immutable;
using System.Reflection;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// Gives our blocks the cost the rules say. The game reads a block's parts from its definition each time, for welding, grinding
/// and on screen, so the server and every player's game set the same ones there.
/// </summary>
internal static class BlockCosts
{
    private static readonly object OneAtATime = new();

    /// <summary>What was set last, and in which definition: a world with other mods than the one before has the game make all of them anew.</summary>
    private static readonly Dictionary<Guid, (WeakReference<CubeBlockDefinition> Block, DriveRecipe Recipe)> Costs = new();

    public static void Apply(Recipes recipes)
    {
        lock (OneAtATime)
            foreach ((DriveSize size, Guid id) in WormholeDriveComponent.Blocks)
                try
                {
                    if (Singleton<DefinitionManager>.Instance.TryGetDefinition<CubeBlockDefinition>(id, out CubeBlockDefinition? block)
                        && recipes.For(size) is var recipe && !Has(id, block, recipe))
                    {
                        Set(block, size, recipe);
                        Costs[id] = (new(block), recipe);
                    }
                }
                catch (Exception ex)
                {
                    Log.Write($"The {size} drive keeps the cost it had: {ex.Message}");
                }
    }

    private static bool Has(Guid id, CubeBlockDefinition block, DriveRecipe recipe) =>
        Costs.TryGetValue(id, out var last) && last.Recipe == recipe && last.Block.TryGetTarget(out CubeBlockDefinition? there) && ReferenceEquals(there, block);

    private static void Set(CubeBlockDefinition block, DriveSize size, DriveRecipe recipe)
    {
        var all = Singleton<DefinitionManager>.Instance;
        var items = ImmutableArray.CreateBuilder<ItemAmount>();
        int Add(Dictionary<string, int> parts)
        {
            int count = 0;
            foreach ((string name, int amount) in parts)
            {
                if (!all.TryGetDefinition<ItemDefinition>(Recipes.Parts[name], out ItemDefinition? item))
                    throw new InvalidOperationException($"{name} isn't in the game.");
                items.Add(new ItemAmount(item, amount));
                count += amount;
            }
            return count;
        }
        int needed = Add(recipe.Needed), finishing = Add(recipe.Finishing);
        Write(block, nameof(block.Items), items.ToImmutable());
        Write(block, nameof(block.TotalItemAmount), (Keen.VRage.Library.Mathematics.FixedPoint)(needed + finishing));
        Write(block, nameof(block.OptionalItemAmount), (Keen.VRage.Library.Mathematics.FixedPoint)finishing);
        Write(block, nameof(block.MinFunctionalBuildProgress), finishing == 0 ? 1f : block.GetMaximalBuildProgressFromItemPresence(needed));
        Log.Write($"The {size} drive costs {needed + finishing} parts.");
    }

    private static void Write(CubeBlockDefinition block, string property, object value) =>
        typeof(CubeBlockDefinition).GetProperty(property, BindingFlags.Instance | BindingFlags.Public)!.SetValue(block, value);
}
