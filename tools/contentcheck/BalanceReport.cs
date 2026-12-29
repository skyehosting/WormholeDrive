using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils;
/// What our drives cost beside the game's own dearest blocks, and what the game has to feed them with (WORMHOLE_BALANCE=1 bash run.sh).
/// Raw: how much ore a block takes, its parts taken apart by the cheapest recipe each. What is dug counts as 1, also where the game could make it out of something else.
static class BalanceReport {
  static readonly Dictionary<ItemDefinition, double> Known = new();
  static ILookup<ItemDefinition, ItemRecipeDefinition> Recipes;

  public static void Run() {
    if (Environment.GetEnvironmentVariable("WORMHOLE_BALANCE") != "1") return;
    var all = Singleton<DefinitionManager>.Instance; Recipes = all.GetDefinitionsOfTypeAndDescendants<ItemRecipeDefinition>().SelectMany(r => r.Outputs.Select(o => (o.Item, r))).ToLookup(p => p.Item, p => p.r);
    var blocks = all.GetDefinitionsOfTypeAndDescendants<CubeBlockDefinition>().Where(b => b.Items.Length > 0).Select(b => (Block: b, Raw: b.Items.Sum(i => (double)i.Amount * Raw(i.Item)))).OrderByDescending(b => b.Raw).ToList();
    var ours = blocks.Where(b => b.Block.DebugName.Contains("WormholeDrive")).ToList();
    foreach (var (block, raw) in ours.Concat(blocks.Except(ours).Take(16))) Console.WriteLine($"PRICE {Name(block),-44} raw {raw,9:0}, {block.Mass,7:0} kg, parts {block.Items.Sum(i => (double)i.Amount * (double)i.Item.MassPerUnit),6:0} kg: {string.Join(", ", block.Items.Select(i => $"{(double)i.Amount:0} {Name(i.Item)}"))}");
    foreach (var item in ours.SelectMany(b => b.Block.Items).Select(i => i.Item).Distinct()) Console.WriteLine($"PART {Name(item),-24} ({Kind(item)}) raw {Raw(item),5:0}, {(double)item.MassPerUnit:0.##} kg: {string.Join(" or ", Recipes[item].Select(r => string.Join(" + ", r.Inputs.Select(i => $"{(double)i.Amount:0.##} {Name(i.Item)}"))))}");
    foreach (var room in all.GetDefinitionsOfTypeAndDescendants<InventoryDefinition>().OrderBy(r => (double)r.MaxMass)) Console.WriteLine($"CARRIES {room.DebugName.Split('\\')[^1],-60} {(double)room.MaxMass:0} kg, {room.MaxStacks?.ToString() ?? "any number of"} stacks");
    foreach (var c in all.GetDefinitionsOfTypeAndDescendants<EntityCompositeDefinition>().Where(c => c.DebugName.Contains("_Server"))) {
      if (c.TryGetDefinition<ItemToResourceConverterComponent, ItemToResourceConverterDefinition>() is { } makes) Console.WriteLine($"MAKES {Name(c)}: {(double)makes.MaxResourceProduction:0} of {Name(makes.ResourceProduced)} a second, {(double)makes.ResourcesPerItem:0} out of one {Name(makes.ItemConsumed)}");
      if (c.TryGetDefinition<ResourceContainerComponent, ResourceContainerDefinition>() is { } holds) Console.WriteLine($"HOLDS {Name(c)}: {(double)holds.MaxCapacity:0} of {Name(holds.ResourceType)}, gives {(double)holds.MaxDischargeRate:0} a second");
    }
  }
  static double Raw(ItemDefinition item) {
    if (item.DebugName.Contains("\\Ores\\")) return 1;
    if (Known.TryGetValue(item, out double raw)) return raw;
    Known[item] = double.PositiveInfinity;   // (a recipe that goes round in a circle is no way to make it)
    var made = Recipes[item].Where(r => r.Inputs.Length > 0).Select(r => r.Inputs.Sum(i => (double)i.Amount * Raw(i.Item)) / (double)r.Outputs.First(o => o.Item == item).Amount).Where(double.IsFinite).ToList();
    return Known[item] = made.Count > 0 ? made.Min() : 1;
  }
  /// The makers' own sort of an item: the folder it lies in.
  static string Kind(Definition d) => string.Join("/", d.DebugName.Split('\\')[1..^1]);
  static string Name(Definition d) => d == null ? "?" : Path.GetFileNameWithoutExtension(d.DebugName.Split('\\')[^1]).Replace(" Base_Client_FloatingObjectItem", "").Replace("_ServerComposition", "").Replace("_Block", "");
}
