using System.Runtime.InteropServices; using Keen.VRage.Core.Model.Data; using Keen.VRage.Core.Model.Serialization; using Keen.VRage.Library.Mathematics;
/// Reads our own built models (.vrm) back through the game's own reader and says what came out: size, levels of detail, triangles,
/// materials, solid shapes. WORMHOLE_MODELS=folder reads another folder; WORMHOLE_MODEL_PARTS=1 also gives every part's place;
/// WORMHOLE_MODEL_EXPORT=folder writes what is in them there (ModelExport.cs).
static class ModelReport {
  public static void Run(string content) {
    string folder = Environment.GetEnvironmentVariable("WORMHOLE_MODELS") ?? content;
    foreach (string file in Directory.GetFiles(folder, "*.vrm", SearchOption.AllDirectories).Order()) {
      try { Report(file); } catch (Exception e) { Console.WriteLine($"FAIL|model {Path.GetFileName(file)}: {e.GetType().Name} {e.Message}"); }
    }
  }
  static void Report(string file) {
    using var stream = File.OpenRead(file); using var model = ModelSerializationHelper.GetModelReader(".vrm", stream, file);
    var data = model.ReadModelData(); var size = data.BoundingBox.Max - data.BoundingBox.Min;
    using var solid = model.ReadColliders();
    Console.WriteLine($"MODEL {Path.GetFileNameWithoutExtension(file)}: {size.X:0.00} x {size.Y:0.00} x {size.Z:0.00} m around {Text((data.BoundingBox.Max + data.BoundingBox.Min) / 2)}, {data.LODs.Length} levels, {data.MaterialAssignments.Count} materials, solid {solid?.HasRegularCollider}, precise {solid?.HasPreciseCollider}, mount helpers {solid?.HasMountPointsCollider}, {new FileInfo(file).Length / 1024} KB");
    var mirrors = new List<(int Glass, string Wrong)>(); var displays = new List<(int Shown, string Wrong)>(); var balls = new List<(int Glass, float Aslant, string Wrong)>();
    for (int i = 0; i < data.LODs.Length; i++) {
      using var level = model.ReadLOD(i); var mesh = level.ReadMeshData();
      Console.WriteLine($"  model level {i} from {data.LODs[i].Distance:0} m: {mesh.Parts.Sum(p => p.IndicesCount) / 3} triangles, {mesh.Parts.Select(p => p.Material).Distinct().Count()} materials, {mesh.Parts.Length} parts, sections {string.Join(" ", (mesh.Sections ?? []).Select(s => s.Name + ":" + s.Parts.Length))}");
      if (Environment.GetEnvironmentVariable("WORMHOLE_MODEL_EXPORT") is { Length: > 0 } into) new ModelExport(into).Write(Path.GetFileNameWithoutExtension(file), i, data, mesh, level.ReadVertexData());
      if (mesh.Parts.Any(p => p.PartId.ToString().Contains("VesperLight"))) { mirrors.Add(Mirror(mesh, level.ReadVertexData())); displays.Add(Displays(mesh, level.ReadVertexData())); balls.Add(Ball(mesh, level.ReadVertexData())); }
      if (Environment.GetEnvironmentVariable("WORMHOLE_MODEL_PARTS") == "1") Parts(mesh, level.ReadVertexData());
    }
    string name = Path.GetFileNameWithoutExtension(file);
    if (balls.Any(b => b.Glass > 0)) {
      string told = $"{string.Join(" / ", balls.Select(b => $"{b.Glass} ({b.Aslant:0.0})"))} triangles by level (and degrees they are told wrong)";
      Console.WriteLine(balls.Select(b => b.Wrong).FirstOrDefault(w => w != null) is { } bent ? $"FAIL|the ball of {name}: {bent}; {told}" : $"CORE OK {name}: {told}, it stands as the block does");
    }
    if (mirrors.All(m => m.Glass == 0)) return;
    string aslant = displays.Select(d => d.Wrong).FirstOrDefault(w => w != null) ?? (displays[0].Shown == 0 ? "it has none" : null), wrong = mirrors.Select(m => m.Wrong).FirstOrDefault(w => w != null);
    Console.WriteLine(wrong == null ? $"MIRROR OK {name}: {string.Join(" / ", mirrors.Select(m => m.Glass))} triangles by level, the depth goes with the glass's own directions" : $"FAIL|mirror {name}: {wrong}");
    Console.WriteLine(aslant == null ? $"DISPLAY OK {name}: {string.Join(" / ", displays.Select(d => d.Shown))} triangles by level, all pictures upright" : $"FAIL|displays of {name}: {aslant}");
  }
  /// The mirror at one level of a model: how many triangles of glass, and what is wrong with it.
  static (int Glass, string Wrong) Mirror(MeshData mesh, VertexData corners) =>
    MirrorProbe.Look(mesh, corners, MemoryMarshal.Cast<byte, uint>(MemoryMarshal.AsBytes(corners.Normals.AsSpan())), MemoryMarshal.Cast<byte, uint>(MemoryMarshal.AsBytes(corners.Tangents.AsSpan())));
  static (int Glass, float Aslant, string Wrong) Ball(MeshData mesh, VertexData corners) =>
    CoreProbe.Look(mesh, corners, MemoryMarshal.Cast<byte, uint>(MemoryMarshal.AsBytes(corners.Normals.AsSpan())), MemoryMarshal.Cast<byte, uint>(MemoryMarshal.AsBytes(corners.Tangents.AsSpan())));
  static (int Shown, string Wrong) Displays(MeshData mesh, VertexData corners) => DisplayProbe.Look(mesh, corners, MemoryMarshal.Cast<byte, uint>(MemoryMarshal.AsBytes(corners.Normals.AsSpan())));
  static void Parts(MeshData mesh, VertexData corners) {
    int at = 0;
    foreach (var part in mesh.Parts) {
      Vector3 min = new(float.MaxValue), max = new(float.MinValue);
      for (int i = at; i < at + part.IndicesCount; i++) { var v = corners.Vertices[corners.TriangleIndices[i]]; min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
      Console.WriteLine($"    part {part.PartId}: {part.IndicesCount / 3} triangles, {Text(min)} to {Text(max)}"); at += part.IndicesCount;
    }
  }
  static string Text(Vector3 v) => $"({v.X:0.###} {v.Y:0.###} {v.Z:0.###})";
}
