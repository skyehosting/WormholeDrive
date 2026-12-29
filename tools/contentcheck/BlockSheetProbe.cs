using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models;
using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils; using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Physics.Colliders.BreakableCollider;
/// Fills in a sheet for each of our drives from what the game itself worked out while loading, and holds it against the block
/// players already have on their ships. WORMHOLE_SHEETS=write makes the loaded blocks the new reference: only for a change that
/// is meant to alter existing ships. WORMHOLE_SHEETS=new does so only for blocks that have none yet.
static class BlockSheetProbe {
  public static void Run() {
    foreach (var drive in OurDrive.All) {
      string name = drive.Name;
      if (!drive.Load(out var block, out var shown)) { Console.WriteLine($"FAIL|block sheet {name}: a prefab is missing"); continue; }
      var now = Of(name, block, shown);
      if (Environment.GetEnvironmentVariable("WORMHOLE_SHEETS") is string write && (write == "write" || write == "new" && !File.Exists(BlockSheet.PathOf(name)))) { now.Write(); Console.WriteLine($"SHEET WRITTEN {BlockSheet.PathOf(name)}"); continue; }
      var (broken, changed) = BlockSheet.Read(name).CompareWith(now);
      foreach (string line in changed) Console.WriteLine($"  sheet {name}: {line}");
      foreach (string line in broken) Console.WriteLine($"FAIL|block sheet {name}: {line}");
      if (broken.Count == 0) Console.WriteLine($"BLOCK SAFE {name}: box, {now.Faces.Values.Sum(f => f.Sum(x => Cells(x.Box)))} mount cells, weight, hit points, price and {now.Pieces.Length} pieces as on players' ships; {changed.Count} other differences");
    }
  }
  static int Cells(int[] b) => (b[3] - b[0] + 1) * (b[4] - b[1] + 1) * (b[5] - b[2] + 1);

  public static BlockSheet Of(string name, PrefabDefinition server, PrefabDefinition client) {
    var cube = server.Composition.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>();
    var model = server.Composition.TryGetDefinition<BlockModelComponent, BlockModelComponentDefinition>();
    var breaks = server.Composition.TryGetDefinition<BreakableBlockComponent, BreakableBlockDefinition>();
    var parts = client.Composition.TryGetDefinition<Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsComponent, Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsDefinition>();
    return new BlockSheet(name, Box(cube.BoundingBox), cube.OccupiedGridCellsGroups.Select(Box).OrderBy(b => string.Join(" ", b)).ToArray(), cube.Mass, cube.MaxHealth,
      cube.Items.Select(i => i.Item.DebugName + " x" + i.Amount).ToArray(), cube.PCU, cube.MinFunctionalBuildProgress,
      cube.MountPointsGroupsPerDirection.OrderBy(d => d.Key.ToString()).ToDictionary(d => d.Key.ToString(), d => d.Value.Select(g => new FaceSheet(Box(g.GroupBoundingBox), g.Fracture?.ToString())).OrderBy(f => f.Piece + string.Join(" ", f.Box)).ToArray()),
      Pieces(breaks, model), Links(model.BreakableCollider).Order().ToArray(),
      model.Dummies.Select(d => new PlaceSheet(d.Name, d.Type.DebugName, Numbers(d.Transform.Transform.Position), Numbers(d.Transform.Transform.Orientation), d.SupportingFracture?.ToString())).OrderBy(p => p.Name).ToArray(),
      parts == null ? [] : parts.SubParts.Select(p => p.Key.DebugName + " = " + p.Value.DebugName).Order().ToArray(),
      model.BuildProgressModels.Select(b => b.BuildRatioLowerBound).Order().ToArray());
  }
  static PieceSheet[] Pieces(BreakableBlockDefinition breaks, BlockModelComponentDefinition model) =>
    breaks == null || model.BreakableCollider == null ? [] : breaks.Fractures.Select(f => new PieceSheet(f.Key.ToString(), f.Value.IsCritical, f.Value.MaxHealth, Middle(model.BreakableCollider.GetFracture(f.Key)))).OrderBy(p => p.Name).ToArray();
  static float[] Middle(IBreakableCollider.Fracture piece) => Numbers(piece.Collider.GetBoundingBox(Quaternion.Identity).Center);
  static IEnumerable<string> Links(IRootBreakableCollider collider) => collider == null ? [] : collider.Graph.Select(e => new[] { collider.GetFractureFromNode(e.NodeA).Id.ToString(), collider.GetFractureFromNode(e.NodeB).Id.ToString() }.Order()).Select(p => string.Join(" - ", p));
  static int[] Box(BoundingBoxI b) => [b.Min.X, b.Min.Y, b.Min.Z, b.Max.X, b.Max.Y, b.Max.Z];
  static float[] Numbers(Vector3 v) => [Round(v.X), Round(v.Y), Round(v.Z)];
  static float[] Numbers(Quaternion q) => [Round(q.X), Round(q.Y), Round(q.Z), Round(q.W)];
  static float Round(float f) => MathF.Round(f, 3) + 0f;
}
