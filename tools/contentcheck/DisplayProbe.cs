using Keen.VRage.Core.Model.Data; using Keen.VRage.Library.Mathematics;
/// The displays of a drive, as the built model holds them: whether the picture on each stands upright on the block and the right way round for whoever
/// stands before it, and whether the clear pane before it is flat. (One whose corners look aside bends the picture like a lens: it seemed turned and cut.)
static class DisplayProbe {
  const float Sheet = 1024, Same = .985f, Before = .08f;   // cosine of 10 degrees; metres
  static readonly (Vector2 From, Vector2 To)[] Displays = { (new(0, 0), new(768, 768)), (new(768, 0), new(1024, 256)) };   // the round panel and the small one on the sheet of lights (light_places.py)

  record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 Out, bool Flat) { public Vector3 Middle => (A + B + C) / 3; }

  /// How many triangles show a display, and what is wrong with the first that is.
  public static (int Shown, string Wrong) Look(MeshData mesh, VertexData corners, ReadOnlySpan<uint> normals) {
    int shown = 0, end = 0; string wrong = null; var lit = new List<Face>(); var panes = new List<Face>();
    foreach (var part in mesh.Parts) {
      int from = end; end += part.IndicesCount; string name = part.PartId.ToString(); bool light = name.Contains("VesperLight"), glass = name.Contains("ClearGlass");
      if (light || glass) for (int i = from; i < end; i += 3) {
        int a = (int)corners.TriangleIndices[i], b = (int)corners.TriangleIndices[i + 1], c = (int)corners.TriangleIndices[i + 2]; Face face = Of(corners, normals, a, b, c);
        if (glass) { panes.Add(face); continue; }
        Vector2 A = At(corners, a), B = At(corners, b), C = At(corners, c), middle = (A + B + C) / 3;
        if (!Displays.Any(d => middle.X > d.From.X && middle.Y > d.From.Y && middle.X < d.To.X && middle.Y < d.To.Y)) continue;
        shown++; lit.Add(face);
        Vector3 e = face.B - face.A, f = face.C - face.A; Vector2 u = B - A, v = C - A; float area = u.X * v.Y - u.Y * v.X;
        Vector3 along = Vector3.Normalize((e * v.Y - f * u.Y) / area), down = Vector3.Normalize((f * u.X - e * v.X) / area), fall = -Vector3.UnitY + face.Out * face.Out.Y;
        if (Vector3.Dot(along, Vector3.Cross(face.Out, down)) < Same) wrong ??= $"the picture at {face.Middle} is mirrored or bent: it runs {along}, down {down}, on a side that looks {face.Out}";
        if (fall.Length() > .3f && Vector3.Dot(down, Vector3.Normalize(fall)) < Same) wrong ??= $"the picture at {face.Middle} isn't upright: down is {down} on it";
        if (!face.Flat) wrong ??= $"the display at {face.Middle} isn't flat";
      }
    }
    foreach (Face pane in panes.Where(p => !p.Flat)) foreach (Face display in lit)
      if (Vector3.Dot(pane.Middle - display.A, display.Out) is > 0 and < Before && Vector3.Dot(pane.Out, display.Out) > .9f && Inside(pane.Middle, display)) wrong ??= $"the pane before the display at {display.Middle} isn't flat";
    return (shown, wrong);
  }

  static Face Of(VertexData corners, ReadOnlySpan<uint> normals, int a, int b, int c) {
    Vector3 A = corners.Vertices[a], B = corners.Vertices[b], C = corners.Vertices[c], n = MirrorProbe.Unpacked(normals[a]).Way, m = MirrorProbe.Unpacked(normals[b]).Way, o = MirrorProbe.Unpacked(normals[c]).Way;
    Vector3 cross = Vector3.Cross(B - A, C - A), flat = cross.Length() < 1e-9f ? n : Vector3.Normalize(cross); if (Vector3.Dot(flat, n + m + o) < 0) flat = -flat;
    return new(A, B, C, flat, Math.Min(Vector3.Dot(flat, n), Math.Min(Vector3.Dot(flat, m), Vector3.Dot(flat, o))) > Same);
  }
  static bool Inside(Vector3 spot, Face face) {
    spot -= face.Out * Vector3.Dot(spot - face.A, face.Out); float A = Vector3.Dot(Vector3.Cross(face.B - face.A, spot - face.A), face.Out), B = Vector3.Dot(Vector3.Cross(face.C - face.B, spot - face.B), face.Out), C = Vector3.Dot(Vector3.Cross(face.A - face.C, spot - face.C), face.Out);
    return A >= 0 && B >= 0 && C >= 0 || A <= 0 && B <= 0 && C <= 0;
  }
  static Vector2 At(VertexData corners, int i) { return corners.TexCoords[i].ToVector2() * Sheet; }
}
