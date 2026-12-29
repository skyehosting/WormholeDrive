using Keen.VRage.Core.Model.Data; using Keen.VRage.Library.Mathematics;
/// The ball of a station machine tells the shader how the machine stands: a spot's place on the sheet says where on the ball it is, its normal and its tangent how
/// that lies in the view (Shaders/Wormhole/DriveLight.hlsl, Ball). Here, whether the built model holds them so: from each corner the axes of the block are worked
/// out as the shader does it, and they have to be the block's own, turned half round (a machine is drawn with its front the other way).
static class CoreProbe {
  const float Sheet = 1024, Side = 64, Most = 1; static readonly Vector2 From = new(640, 768);   // the ball's box on the sheet of lights (light_places.py, BALL); degrees
  static readonly (Vector3 Out, Vector3 Right)[] Sides = [(new(1, 0, 0), new(0, 0, -1)), (new(-1, 0, 0), new(0, 0, 1)), (new(0, 1, 0), new(1, 0, 0)), (new(0, -1, 0), new(1, 0, 0)), (new(0, 0, 1), new(1, 0, 0)), (new(0, 0, -1), new(-1, 0, 0))];

  /// How many triangles the ball has, how far aslant the worst corner is told, in degrees, and what is wrong with it if that is too far.
  public static (int Glass, float Aslant, string Wrong) Look(MeshData mesh, VertexData corners, ReadOnlySpan<uint> normals, ReadOnlySpan<uint> tangents) {
    int glass = 0, end = 0; float worst = 0; string wrong = null;
    foreach (var part in mesh.Parts) { int from = end; end += part.IndicesCount; if (part.PartId.ToString().Contains("VesperLight")) for (int i = from; i < end; i += 3) {
      Vector2 middle = Vector2.Zero; for (int k = 0; k < 3; k++) middle += (corners.TexCoords[(int)corners.TriangleIndices[i + k]].ToVector2() * Sheet - From) / (3 * Side);
      if (middle.X <= 0 || middle.Y <= 0 || middle.X >= 2 || middle.Y >= 3) continue;
      glass++; int side = (int)middle.X + 2 * (int)middle.Y; var (out_, right) = Sides[side];
      for (int k = 0; k < 3; k++) {
        int at = (int)corners.TriangleIndices[i + k]; Vector2 spot = ((corners.TexCoords[at].ToVector2() * Sheet - From) / Side - new Vector2(side % 2, side / 2)) * 2 - Vector2.One;
        Vector3 q = Vector3.Normalize(out_ + right * spot.X - Vector3.Cross(out_, right) * spot.Y), along = Vector3.Normalize(right - q * Vector3.Dot(right, q)), up = Vector3.Cross(q, along);
        Vector3 normal = Vector3.Normalize(MirrorProbe.Unpacked(normals[at]).Way), tangent = MirrorProbe.Unpacked(tangents[at]).Way; tangent = Vector3.Normalize(tangent - normal * Vector3.Dot(tangent, normal)); Vector3 other = Vector3.Cross(normal, tangent);
        foreach (var (axis, own) in new[] { (Vector3.UnitX, -Vector3.UnitX), (Vector3.UnitY, Vector3.UnitY), (Vector3.UnitZ, -Vector3.UnitZ) }) {
          Vector3 told = tangent * Vector3.Dot(axis, along) + other * Vector3.Dot(axis, up) + normal * Vector3.Dot(axis, q); float off = MathF.Acos(Math.Clamp(Vector3.Dot(told, own), -1, 1)) * 180 / MathF.PI;
          if (off > worst) { worst = off; if (off > Most) wrong = $"side {side} at {corners.Vertices[at]} is told {off:0} degrees aslant"; }
        }
      }
    } }
    return (glass, worst, wrong);
  }
}
