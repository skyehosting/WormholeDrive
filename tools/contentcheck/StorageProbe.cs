using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors; using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core.Game.Definitions; using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils;
/// The storage for ice of our generators (tools/content/drives/ice_storage.py), as the game has it after loading: every one with conveyors has one storage, which holds as many kilograms as it is
/// meant to, of the game's ice and of nothing else among all its items; the three oldest have none. It is the last part of its block, also after the game has put them in the order in which they
/// need one another: a player's game without it sends its blocks part by part, and none of those that both sides know may stand at another's place.
static class StorageProbe {
  const string Tag = "WormholeIce"; static readonly Guid Ice = new("6ae64849-8c10-4341-88da-dbe385cbb3bb");

  public static void Run() {
    foreach (var drive in OurDrive.All)
      try {
        if (!drive.Load(out var server, out var client)) { Console.WriteLine($"FAIL|storage of {drive.Name}: a prefab is missing"); continue; }
        var wrong = Storages(client.Composition).Any() ? ["the player's half has one too: older games couldn't show it any more"] : new List<string>();
        if (drive.Ice > 0) wrong.AddRange(Wrong(drive, server.Composition)); else if (Storages(server.Composition).Any()) wrong.Add("it has one, and is one of those that melt straight out of containers");
        Console.WriteLine(wrong.Count > 0 ? $"FAIL|storage of {drive.Name}: {string.Join("; ", wrong)}" : $"STORAGE OK {drive.Name}: {(drive.Ice > 0 ? $"{drive.Ice:N0} kg of ice and nothing else, empty in a new block and in one from an older world, the last part of its block" : "none, as it should be")}");
      }
      catch (Exception e) { Console.WriteLine($"FAIL|storage of {drive.Name}: {e.ToString()[..Math.Min(1500, e.ToString().Length)]}"); }
  }
  static IEnumerable<int> Storages(EntityCompositeDefinition block) => Enumerable.Range(0, block.Types.Length).Where(i => typeof(InventoryComponent).IsAssignableFrom(block.Types[i]));

  static bool InPipes(EntityCompositeDefinition block) {
    if (Singleton<DefinitionManager>.Instance.GetPostProcessor<ConveyorGraphPostProcessor>().TryGet(block) is { } graph) foreach (var node in graph.Nodes) foreach (var tag in node.InventoryTags) if (tag.ToString() == Tag) return true;
    return false;
  }

  static IEnumerable<string> Wrong(OurDrive drive, EntityCompositeDefinition block) {
    if (Storages(block).ToArray() is not [var at]) { yield return $"it has {Storages(block).Count()} of them, not one"; yield break; }
    var storage = (InventoryDefinition)block.Definitions[at]; string[] tags = [.. block.Tags[at].Select(t => t.ToString())]; string name = storage.InventoryName?.EvaluateText(x => x == "Entity" ? "Tern" : null);
    // (What a block gets that comes from a world or a blueprint without this part, as well as one that is built now.)
    var empty = Singleton<DefinitionManager>.Instance.GetPostProcessor<DefaultPrefabsPostProcessor>().GetDefaultOBFor(block).ObjectBuilders[at] as InventoryObjectBuilder;
    if (at != block.Types.Length - 1) yield return $"it is part {at + 1} of {block.Types.Length}, not the last";
    if (tags is not [Tag]) yield return $"it goes by \"{string.Join("\", \"", tags)}\", not by \"{Tag}\" alone";
    if ((int)storage.MaxMass != drive.Ice) yield return $"it holds {storage.MaxMass} kg, not {drive.Ice}";
    if (storage.MaxStacks != null) yield return "it has a limit of stacks: ice could get lost on its way in";
    if (!storage.PreventStockpilingFromRemovingItems || !storage.PreventStockpilingFromAddingItems) yield return "other machines may fill or empty it";
    if (name != "Tern: Ice for cooling") yield return $"the inventory screen calls it \"{name}\"";
    if (!block.Has<BlockPermissionsComponent>()) yield return "nothing says who may use it (the game wants a BlockPermissionsComponent for that)";
    if (!InPipes(block)) yield return "the ports of its block don't lead to it";
    if (empty?.Items is not { Count: 0 }) { yield return empty?.Items == null ? "a new block has nothing in its place: older worlds couldn't be loaded" : "it isn't empty in a new block"; yield break; }
    var takes = Singleton<DefinitionManager>.Instance.GetDefinitionsOfTypeAndDescendants<ItemDefinition>().Where(i => i.CanFitInventoryFilter(storage, empty)).ToArray();
    if (takes is not [var only] || only.Guid != Ice || (float)only.MassPerUnit != 1) yield return $"it takes {(takes.Length == 0 ? "nothing" : string.Join(", ", takes.Take(5).Select(i => $"{i.DebugName} at {i.MassPerUnit} kg")))}, not ice at 1 kg a piece and nothing else";
  }
}
