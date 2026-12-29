using System.Reflection; using Keen.Game2.Client.WorldObjects.CubeBlocks.Effects; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Core.Game.Components; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Game.Components.Models; using Keen.VRage.Library.Memory;
/// What moves on a drive, hung on it as the game does when it starts to work (ConditionalSubPartsComponent.SpawnSubParts): how many parts, whether each
/// lies within the block, and whether the plugin knows every one the game doesn't move (Game/Client/BlastBlades.cs, Rules/PlateTable.cs) and moves none that isn't there.
/// Those that take paint are drawn by the game as a block is, which follows the colour of the block they hang on.
static class MovingProbe {
  public static void Run() {
    var plugin = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("WormholeDrive.Game.Client.BlastBlades") != null);
    var known = new HashSet<Guid>((HashSet<Guid>)plugin.GetType("WormholeDrive.Game.Client.BlastBlades").GetField("Models", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null));
    known.UnionWith(Plates(plugin)); known.UnionWith(Numbers(plugin, "GimbalTable", "Parts"));
    var seen = new HashSet<Guid>();
    foreach (var drive in OurDrive.All.Where(d => d.Moving > 0)) {
      try { Console.WriteLine(Look(drive, plugin, known, seen)); } catch (Exception e) { Console.WriteLine($"FAIL|moving parts of {drive.Name}: {e.GetType().Name} {e.Message}"); }
    }
    int lost = known.Count(k => !seen.Contains(k)); Console.WriteLine(lost == 0 ? $"  every one of the {known.Count} models the plugin moves hangs on a drive" : $"FAIL|{lost} of the {known.Count} models the plugin moves hang on no drive");
  }
  static HashSet<Guid> Plates(Assembly plugin) => Numbers(plugin, "PlateTable", "Ways");
  /// The models a table of the plugin's names.
  static HashSet<Guid> Numbers(Assembly plugin, string table, string field) => [.. ((System.Collections.IEnumerable)plugin.GetType("WormholeDrive.Rules." + table).GetField(field).GetValue(null)).Cast<object>().Select(p => (Guid)p.GetType().GetProperty("Key").GetValue(p))];
  /// What the game would draw for such a part, by its own reckoning: its one model, however far the block it hangs on is built or worn down. Null: just so.
  static string Shown(ModelComponentDefinition looks, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition block) {
    if (looks is not Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models.BlockModelComponentDefinition model) return "is drawn as a block without a block's model";
    foreach (float built in new[] { 0.5f, 0.8f, 1f }) {
      var changes = new List<Keen.VRage.Game.Components.Models.PartStateChange>(); var (first, stage, _) = model.QueryChanges(block, null, built, changes); var (again, _, _) = model.QueryChanges(block, stage, 1, changes);
      if (first != model.Model || again != null || changes.Count > 0) return $"changes its model at {built:0.0}";
    }
    return null;
  }
  static string Look(OurDrive drive, Assembly plugin, HashSet<Guid> known, HashSet<Guid> seen) {
    drive.Load(out _, out PrefabDefinition client);
    var parts = client.Composition.TryGetDefinition<ConditionalSubPartsComponent, ConditionalSubPartsDefinition>(); var model = client.Composition.TryGetDefinition<ModelComponent, ModelComponentDefinition>();
    using var hung = Keen.VRage.Library.Memory.Buffer.Inline16<EntityObjectBuilder>("MovingProbe"); parts.CollectSubparts(model, hung); int count = 0, ours = 0, coloured = 0; var wrong = new List<string>();
    var block = client.Composition.TryGetDefinition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>(); float half = block.DisplaySize / 2f;
    foreach (var part in hung) {
      count++; var looks = part.Definition<ModelComponent, ModelComponentDefinition>(); var at = part.OBsOfType<ChildTransformComponentObjectBuilder>().First().Transform.Position;
      bool moves = part.Definition.Types.Any(t => t.Name.EndsWith("AnimationComponent"));
      bool drawnAsBlock = part.Definition.Types.Contains(typeof(Keen.Game2.Client.WorldObjects.CubeBlocks.Render.BlockSubpartRenderComponent));
      if (drawnAsBlock) { coloured++; if (Shown(looks, block) is { } missing) wrong.Add($"{looks.DebugName}: {missing}"); }
      else if (!drive.Core && Plates(plugin).Contains(looks.Guid)) wrong.Add($"{looks.DebugName} is a plate and would not take the block's colour");
      if (known.Contains(looks.Guid)) { ours++; seen.Add(looks.Guid); }
      if (moves == known.Contains(looks.Guid)) wrong.Add($"{looks.DebugName} is moved by {(moves ? "both the game and the plugin" : "nobody")}");
      if (Math.Max(Math.Abs(at.X), Math.Max(Math.Abs(at.Y), Math.Abs(at.Z))) > half) wrong.Add($"{looks.DebugName} hangs outside, at {at}");
    }
    if (count != drive.Moving) wrong.Add($"{count} instead of {drive.Moving}");
    if (drive.Core && coloured == 0) wrong.Add("none would take the block's colour"); // (on a station machine only the grey ones do)
    return wrong.Count == 0 ? $"MOVING OK {drive.Name}: {count} parts, {ours} of them moved by the plugin, {coloured} follow the block's colour" : $"FAIL|moving parts of {drive.Name}: {string.Join("; ", wrong)}";
  }
}
