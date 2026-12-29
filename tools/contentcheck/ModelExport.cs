using System.Runtime.InteropServices; using Keen.VRage.Core.Model.Data;
/// Writes a level of a built model out as plain numbers, for tools/content/drives/show_built.py to make a picture of what the game's own file holds.
sealed class ModelExport(string folder) {
  public void Write(string model, int level, ModelData data, MeshData mesh, VertexData corners) {
    string file = Path.Combine(folder, $"{model}_{level}"); Directory.CreateDirectory(folder);
    using (var to = File.Create(file + ".bin")) {
      to.Write(MemoryMarshal.AsBytes(corners.Vertices.AsSpan())); to.Write(MemoryMarshal.AsBytes(corners.Normals.AsSpan())); to.Write(MemoryMarshal.AsBytes(corners.Tangents.AsSpan()));
      to.Write(MemoryMarshal.AsBytes(corners.TexCoords.AsSpan())); foreach (var i in corners.TriangleIndices) to.Write(BitConverter.GetBytes((int)i));
    }
    File.WriteAllText(file + ".json", System.Text.Json.JsonSerializer.Serialize(new { corners = corners.Vertices.Length, indices = corners.TriangleIndices.Length,
      parts = mesh.Parts.Select(p => new { name = p.PartId.ToString(), indices = (int)p.IndicesCount, material = data.MaterialAssignments[p.Material].ToString() }) }));
  }
}
