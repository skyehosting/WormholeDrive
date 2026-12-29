using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models; using Keen.VRage.Core.Model; using Keen.VRage.Core.Model.Data; using Keen.VRage.Core.Model.Serialization;
using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Filesystem; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils;
/// What is seen of a conveyor port: how far the rim of the built model stays behind the side of its cells, where the tube that is joined to it begins,
/// and whether anything stands out beyond that. Looked at straight on, at every level of detail.
sealed class PortFace {
  /// The rim is looked at so far out from the port's middle (1 = its edge): inside the notches some of the game's rims have in their edge.
  const float Rim = .955f;
  /// In millimetres, one for each level.
  public float[] Slits { get; }
  /// The most of the whole model that is out of its cells on that side, in millimetres.
  public float Out { get; }

  public PortFace(EntityCompositeDefinition block, ModelDummy port) {
    var model = block.TryGetDefinition<BlockModelComponent, BlockModelComponentDefinition>();
    if (!Singleton<FileSystem>.Instance.ContentCache.TryTranslateResourceHandle(model.Model, out var file)) throw new FileNotFoundException($"the model of {block.DebugName}");
    using var stream = file.OpenRead(); using var reader = ModelSerializationHelper.GetModelReader(".vrm", stream, file.GetAbsolutePath());
    var at = port.Transform.Transform; var back = Quaternion.Inverse(at.Orientation); float out_ = Vector3.Dot(at.Position, at.Orientation.GetForward()), side = MathF.Round((out_ - .125f) / .25f) * .25f + .125f - out_;
    Slits = new float[reader.ReadModelData().LODs.Length]; Out = float.MinValue;
    for (int i = 0; i < Slits.Length; i++) {
      using var level = reader.ReadLOD(i); var corners = level.ReadVertexData(); Vector3[] seen = corners.Vertices.Select(v => Vector3.Transform(v - at.Position, back)).ToArray(); var triangles = corners.TriangleIndices.Select(t => (int)t).ToArray(); // (-z is outwards)
      Out = Math.Max(Out, 1000 * seen.Max(v => -v.Z - side)); Slits[i] = 1000 * Places(port.Scale.X / 2 * Rim).Max(p => side - Height(seen, triangles, p));
    }
  }
  /// Twelve places round the rim, three on each side.
  static IEnumerable<Vector2> Places(float far) {
    foreach (float along in new[] { -.6f, 0, .6f }) foreach (float way in new[] { -1f, 1f }) { yield return new(far * way, far * along); yield return new(far * along, far * way); }
  }
  /// How high the model is there, seen from outside.
  static float Height(Vector3[] seen, int[] triangles, Vector2 at) {
    float best = float.MinValue;
    for (int t = 0; t < triangles.Length; t += 3) {
      Vector3 a = seen[triangles[t]], b = seen[triangles[t + 1]], c = seen[triangles[t + 2]]; float whole = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y); if (Math.Abs(whole) < 1e-10f) continue;
      float u = ((at.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (at.Y - a.Y)) / whole, v = ((b.X - a.X) * (at.Y - a.Y) - (at.X - a.X) * (b.Y - a.Y)) / whole;
      if (u >= -1e-5f && v >= -1e-5f && u + v <= 1 + 1e-5f) best = Math.Max(best, -(a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z)));
    }
    return best;
  }
}
