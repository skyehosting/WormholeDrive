using Keen.VRage.Core.Model.Data; using Keen.VRage.Library.Mathematics;
/// The mirror of a drive finds its lights by the glass's own directions, as the model holds them (Shaders/Wormhole/DriveLight.hlsl, LensLean): along its
/// picture, down it, and out of it. Here, whether those are the ways the picture truly lies on the built glass, and whether it is upright and the
/// right way round for whoever stands before it. Else the lights would go the wrong way as one walks past.
static class MirrorProbe {
  const float Sheet = 1024; static readonly Vector2 From = new(768, 256), To = new(1024, 512);   // the mirror's box on the sheet of lights (light_places.py)

  /// The way a corner is told, as the game unpacks it (Packing.hlsli: UnpackNormal, UnpackTangentSign); w: the highest bit.
  public static (Vector3 Way, float Hand) Unpacked(uint told) {
    uint x = told & 0xffff, y = told >> 16; float a = (x & 0x7fff) / 32767f * 2 - 1, b = (y & 0x7fff) / 32767f * 2 - 1;
    return (new(a, b, (x > 32767 ? 1 : -1) * MathF.Sqrt(Math.Max(0, 1 - a * a - b * b))), y > 32767 ? 1 : -1);
  }

  /// Every triangle of what glows that shows the mirror: how many there are and what is wrong with the first that is.
  public static (int Glass, string Wrong) Look(MeshData mesh, VertexData corners, ReadOnlySpan<uint> normals, ReadOnlySpan<uint> tangents) {
    int glass = 0, end = 0; string wrong = null;
    foreach (var part in mesh.Parts) { int from = end; end += part.IndicesCount; if (part.PartId.ToString().Contains("VesperLight")) for (int i = from; i < end; i += 3) {
      int a = (int)corners.TriangleIndices[i], b = (int)corners.TriangleIndices[i + 1], c = (int)corners.TriangleIndices[i + 2];
      Vector2 A = At(corners, a), B = At(corners, b), C = At(corners, c), middle = (A + B + C) / 3;
      if (middle.X <= From.X || middle.Y <= From.Y || middle.X >= To.X || middle.Y >= To.Y) continue;
      glass++;
      Vector3 e = corners.Vertices[b] - corners.Vertices[a], f = corners.Vertices[c] - corners.Vertices[a]; Vector2 u = B - A, v = C - A; float area = u.X * v.Y - u.Y * v.X;
      Vector3 along = Vector3.Normalize((e * v.Y - f * u.Y) / area), down = Vector3.Normalize((f * u.X - e * v.X) / area);
      (Vector3 normal, _) = Unpacked(normals[a]); (Vector3 tangent, float hand) = Unpacked(tangents[a]); Vector3 other = Vector3.Cross(normal, tangent) * hand;
      if (Vector3.Dot(along, tangent) < .99f || Vector3.Dot(down, other) < .99f) wrong ??= $"its picture runs {along} and {down}, but it is told {tangent} and {other}";
      // Out of the glass is -z, up is +y: the right hand of whoever looks at it is -x.
      if (normal.Z > -.99f || along.X > -.99f || down.Y > -.99f) wrong ??= $"it faces {normal} and its picture runs {along}, down {down}: not upright from the front";
    } }
    return (glass, wrong);
  }
  static Vector2 At(VertexData corners, int i) { return corners.TexCoords[i].ToVector2() * Sheet; }
}
