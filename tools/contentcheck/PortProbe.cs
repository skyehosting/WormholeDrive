using Keen.VRage.Core; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Core.Game.Definitions; using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors; using Keen.VRage.Core.Model; using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils;
/// Whether the conveyors of the game join on to the ports of our drives. Each of the game's blocks that has a port of the same size is put
/// against ours in every way it can be turned, on the grid, and the two are asked what the game asks while it is built
/// (ConveyorElementTranslator.GetConveyorPath): is the cell in front of my port the other's, and is a port of the same size right there?
/// And whether it looks joined: no slit between our rim and the tube (PortFace.cs).
static class PortProbe {
  /// How wide a slit between two ports may be, in millimetres.
  const float Slit = 2.05f;
  const float Reach = ConveyorElementTranslator.BLOCK_QUARTER_SIZE, Cell = 1 / ConveyorElementTranslator.BLOCKS_PER_UNIT;

  /// A block with the ports it has.
  sealed record Piped(string Name, CubeBlockDefinition Cube, ModelDummy[] Ports, bool InGraph, EntityCompositeDefinition Block);

  public static void Run() {
    var stock = Singleton<DefinitionManager>.Instance.GetDefinitionsOfTypeAndDescendants<EntityCompositeDefinition>().Where(c => c.DebugName.StartsWith("Vanilla") && c.DebugName.Contains("_Server")).Select(c => Of(c.DebugName, c)).Where(b => b != null).ToList();
    foreach (var drive in OurDrive.All) {
      if (!drive.Load(out var server, out var client)) { Console.WriteLine($"FAIL|ports of {drive.Name}: a prefab is missing"); continue; }
      foreach (var (side, composition) in new[] { ("server", server.Composition), ("client", client.Composition) }) {
        var ours = Of(drive.Name, composition);
        if (ours == null) { Console.WriteLine($"  ports {drive.Name} {side}: none"); continue; }
        foreach (var port in ours.Ports) Judge(ours, port, side, stock);
      }
    }
  }
  static Piped Of(string name, EntityCompositeDefinition c) {
    var cube = c.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>(); var model = c.TryGetDefinition<BlockModelComponent, BlockModelComponentDefinition>();
    if (cube == null || model == null || !c.Has<ConveyorComponent>()) return null;
    var pipes = Singleton<DefinitionManager>.Instance.GetConfiguration<ConveyorSystemConfiguration>().PipeableDummies;
    var ports = model.Dummies.Where(d => pipes.Contains(d.Type)).ToArray(); if (ports.Length == 0) return null;
    var graph = Singleton<DefinitionManager>.Instance.GetPostProcessor<ConveyorGraphPostProcessor>().TryGet(c);
    return new Piped(name, cube, ports, graph != null && ports.All(p => graph.ExternalEdges.ContainsKey(p.Name)), c);
  }
  /// Ours has to join whatever the game's own plain piece of tube of that size joins.
  static void Judge(Piped ours, ModelDummy port, string side, List<Piped> stock) {
    var tube = stock.First(b => b.Name.Contains("ConveyorSlice") && SameSize(b.Ports[0], port)); var others = stock.Where(b => b != tube).ToList();
    var (joined, widest, built) = Join(ours, port, others); var (usual, usualWidest, _) = Join(tube, tube.Ports[0], others); var missing = usual.Except(joined).ToList(); bool withTube = Join(ours, port, [tube]).Joined.Count == 1;
    var look = new PortFace(ours.Block, port); bool good = ours.InGraph && usual.Count > 0 && missing.Count == 0 && withTube && built && look.Slits.All(s => s <= Slit) && look.Out <= .1f;
    Console.WriteLine($"{(good ? "PORT OK" : "FAIL|port")} {ours.Name} {port.Name} ({side}, {port.Scale.X} wide) at {port.Transform.Transform.Position}: joins the game's tube={withTube} and {joined.Count} other blocks of the game (the tube itself: {usual.Count}), ports at most {widest * 1000:0} mm apart (the tube's: {usualWidest * 1000:0}, allowed: {Reach * 1000:0}), in the conveyor graph={ours.InGraph}, a face to build on there={built}, slit by level {string.Join(" / ", look.Slits.Select(s => $"{s:0.0}"))} mm (the tube's own {new PortFace(tube.Block, tube.Ports[0]).Slits[0]:0.0}), out of its cells {Math.Max(0, look.Out):0.0} mm");
    if (missing.Count > 0) Console.WriteLine("    don't join: " + string.Join(", ", missing.Select(n => n.Split('\\')[^1])));
  }
  static (List<string> Joined, float Widest, bool Built) Join(Piped ours, ModelDummy port, List<Piped> others) {
    var here = port.Transform.Transform; var joined = new List<string>(); float widest = 0;
    foreach (var other in others) {
      float best = float.MaxValue;
      foreach (var theirs in other.Ports.Where(p => SameSize(p, port)))
        foreach (var turn in Turns()) {
          var there = theirs.Transform.Transform;
          if (Vector3.Dot((turn * there.Orientation).GetForward(), here.Orientation.GetForward()) > -0.999f) continue;
          Vector3 off = here.Position - Vector3.Transform(there.Position, turn);
          var at = new RelativeTransform(new Vector3(MathF.Round(off.X / Cell), MathF.Round(off.Y / Cell), MathF.Round(off.Z / Cell)) * Cell, turn);
          var met = at * there; float gap = Vector3.Distance(met.Position, here.Position);
          if (gap <= Reach && Holds(other.Cube, at, Ahead(here)) && Holds(ours.Cube, RelativeTransform.Identity, Ahead(met)) && !Overlap(ours.Cube, other.Cube, at)) best = Math.Min(best, gap);
        }
      if (best < float.MaxValue) { joined.Add(other.Name); widest = Math.Max(widest, best); }
    }
    return (joined, widest, Mounted(ours.Cube, here));
  }
  static bool SameSize(ModelDummy a, ModelDummy b) => Math.Abs(a.Scale.X - b.Scale.X) <= 0.0001f && Math.Abs(a.Scale.Y - b.Scale.Y) <= 0.0001f;
  /// The cell in front of a port, as the game reckons it.
  static Vector3I Ahead(RelativeTransform port) => Vector3I.Round(ConveyorElementTranslator.BLOCKS_PER_UNIT * port.Position + ConveyorElementTranslator.BLOCK_STEP_OFFSET * port.Orientation.GetForward());
  static bool Holds(CubeBlockDefinition block, RelativeTransform at, Vector3I cell) {
    foreach (var box in new CubeBlockDefinition.OccupiedGridCellsEnumerator(block, at)) if (Within(box, cell)) return true;
    return false;
  }
  static bool Within(BoundingBoxI box, Vector3I c) => c.X >= box.Min.X && c.X <= box.Max.X && c.Y >= box.Min.Y && c.Y <= box.Max.Y && c.Z >= box.Min.Z && c.Z <= box.Max.Z;
  static bool Overlap(CubeBlockDefinition ours, CubeBlockDefinition other, RelativeTransform at) {
    foreach (var a in ours.OccupiedGridCellsGroups) foreach (var b in new CubeBlockDefinition.OccupiedGridCellsEnumerator(other, at))
      if (a.Min.X <= b.Max.X && a.Max.X >= b.Min.X && a.Min.Y <= b.Max.Y && a.Max.Y >= b.Min.Y && a.Min.Z <= b.Max.Z && a.Max.Z >= b.Min.Z) return true;
    return false;
  }
  /// Whether our block can be built on where the port is: a tube has to hold on to something.
  static bool Mounted(CubeBlockDefinition ours, RelativeTransform port) {
    var behind = Ahead(port) - Vector3I.Round(port.Orientation.GetForward());
    foreach (var side in ours.MountPointsGroupsPerDirection) if (Vector3.Dot(Base6Directions.GetVector(side.Key), port.Orientation.GetForward()) > 0.999f) foreach (var face in side.Value) if (Within(face.GroupBoundingBox, behind)) return true;
    return false;
  }
  static IEnumerable<Quaternion> Turns() {
    for (int f = 0; f < 6; f++) for (int u = 0; u < 6; u++) {
      Vector3 forward = Base6Directions.GetVector((Base6Directions.Direction)f), up = Base6Directions.GetVector((Base6Directions.Direction)u);
      if (Math.Abs(Vector3.Dot(forward, up)) < 0.5f) yield return Quaternion.CreateFromForwardUp(forward, up);
    }
  }
}
