using System.Globalization;
using System.Runtime.CompilerServices;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The mirror's lights have to lie where real rings of lights behind the glass would: they go away from the eye as the machine's own long
/// edges do, however the drive is built on, however the ship is turned, and from wherever it is looked at.
/// </summary>
public class InfinityMirrorTests
{
    /// <summary>A glass in the world: its middle, out of it, along its picture (to the right for whoever stands before it), and down it.</summary>
    private sealed record Glass(Vector3D Middle, Vector3D Out, Vector3D Along, double Hand, double Radius)
    {
        public Vector3D Down => Vector3D.Cross(Out, Along) * Hand;
        public Vector3D Spot((double Along, double Down) at) => Middle + (Along * at.Along + Down * at.Down) * Radius;
        public Vector3D Light(int ring, double angle) => Spot((InfinityMirror.Edge * Math.Sin(angle), -InfinityMirror.Edge * Math.Cos(angle))) - Out * (InfinityMirror.Gap * ring * Radius);
    }

    private sealed record Camera(Vector3D Eye, Vector3D Right, Vector3D Up, Vector3D Ahead, double Degrees)
    {
        /// <summary>Where on a screen of 1920 by 1080 a spot is seen: right and up from its middle, in pixels.</summary>
        public (double X, double Y) Sees(Vector3D spot)
        {
            Vector3D to = spot - Eye;
            double scale = 540 / Math.Tan(Degrees * Math.PI / 360) / Vector3D.Dot(to, Ahead);
            return (Vector3D.Dot(to, Right) * scale, Vector3D.Dot(to, Up) * scale);
        }

        /// <summary>What the shader has to go by: a direction as this camera sees it (it works in the camera's own space).</summary>
        public Vector3D Own(Vector3D way) => new(Vector3D.Dot(way, Right), Vector3D.Dot(way, Up), -Vector3D.Dot(way, Ahead));
    }

    // Radius of the glass and how far behind it the machine ends, in metres: Performance, Industrial, Military, Prototech.
    private static readonly (double Radius, double Long)[] Drives = [(0.335, 2.48), (0.404, 2.25), (0.71, 4.8), (1.09, 7.2), (2.2, 9.6)];
    // Where the camera stands before the glass, in its radii: right, up, away. And how it is rolled and how wide it sees.
    private static readonly (double Right, double Up, double Away, double Roll, double Degrees)[] Places =
    [
        (0, 0, 4, 0, 70), (1.5, 0, 4, 0, 70), (-1.5, 0, 4, 0, 70), (0, 1.5, 4, 0, 70), (0, -1.5, 4, 0, 70), (3, 2, 5, 30, 90), (-3, 2, 5, 180, 60),
        (4, -3, 4, -75, 110), (-0.5, 0.3, 1.2, 10, 100), (8, 0, 12, 0, 40), (0.2, -9, 20, 120, 30), (-25, 14, 60, 45, 20),
    ];

    private static readonly Vector3D[] Axes = [Vector3D.UnitX, -Vector3D.UnitX, Vector3D.UnitY, -Vector3D.UnitY, Vector3D.UnitZ, -Vector3D.UnitZ];

    /// <summary>Every way a block can be put on a grid, that grid turned some way of its own far out in the world, and both hands a picture can have.</summary>
    private static IEnumerable<Glass> Glasses(double radius)
    {
        Quaternion ship = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.3f, -0.8f, 0.5f)), 1.1f);
        var far = new Vector3D(1_250_000.5, -430_000.25, 2_710_000.75);
        foreach (Vector3D ahead in Axes)
            foreach (Vector3D up in Axes.Where(a => Vector3D.Dot(a, ahead) == 0))
                foreach (double hand in new[] { 1.0, -1.0 })
                    yield return new Glass(far, Vector3D.Transform(ahead, ship), Vector3D.Transform(Vector3D.Cross(up, ahead), ship), hand, radius);
    }

    private static Camera At(Glass glass, (double Right, double Up, double Away, double Roll, double Degrees) place)
    {
        Vector3D right = glass.Along, up = Vector3D.Cross(glass.Out, right);
        Vector3D eye = glass.Middle + (right * place.Right + up * place.Up + glass.Out * place.Away) * glass.Radius;
        Vector3D ahead = Vector3D.Normalize(glass.Middle - eye), side = Vector3D.Normalize(Vector3D.Cross(ahead, up)), over = Vector3D.Cross(side, ahead);
        (double sin, double cos) = Math.SinCos(place.Roll * Math.PI / 180);
        return new Camera(eye, side * cos + over * sin, over * cos - side * sin, ahead, place.Degrees);
    }

    /// <summary>The lean the shader works out for a spot of the glass: by directions in the camera's own space.</summary>
    private static (double Along, double Down) Lean(Glass glass, Camera camera, (double, double) spot) =>
        InfinityMirror.Lean(camera.Own(Vector3D.Normalize(glass.Spot(spot) - camera.Eye)), camera.Own(glass.Out), camera.Own(glass.Along), glass.Hand);

    /// <summary>Where on the glass the shader shows a spot of a ring: the one that it finds that spot behind.</summary>
    private static (double Along, double Down) Shown(Glass glass, Camera camera, int ring, (double Along, double Down) light, double together)
    {
        (double Along, double Down) at = light;
        for (int i = 0; i < 200; i++)
        {
            (double Along, double Down) found = InfinityMirror.On(ring, at, Lean(glass, camera, at), together);
            at = (at.Along + 0.3 * (light.Along - found.Along), at.Down + 0.3 * (light.Down - found.Down));
        }
        return at;
    }

    [Fact]
    public void The_lights_lie_where_real_rings_behind_the_glass_would()
    {
        int seen = 0, ways = 0;
        foreach ((double radius, double length) in Drives)
            foreach (Glass glass in Glasses(radius))
            {
                ways++;
                foreach (var place in Places)
                {
                    Camera camera = At(glass, place);
                    for (int ring = 0; ring * InfinityMirror.Gap * radius < length && ring < 6; ring++)
                        for (int i = 0; i < 8; i++)
                        {
                            double angle = i * Math.PI / 4 + 0.1;
                            (double X, double Y) real = camera.Sees(glass.Light(ring, angle));
                            var shown = Shown(glass, camera, ring, (InfinityMirror.Edge * Math.Sin(angle), -InfinityMirror.Edge * Math.Cos(angle)), together: 0);
                            if (Math.Sqrt(shown.Along * shown.Along + shown.Down * shown.Down) > 1)
                                continue; // (behind the rim)
                            (double X, double Y) drawn = camera.Sees(glass.Spot(shown));
                            Assert.True(Math.Abs(real.X - drawn.X) < 1 && Math.Abs(real.Y - drawn.Y) < 1, $"ring {ring} of {glass} from {place}: {real} but drawn at {drawn}");
                            seen++;
                        }
                }
            }
        Assert.Equal(Drives.Length * 24 * 2, ways);
        Assert.True(seen > 20_000, $"only {seen} lights were looked at");
    }

    [Fact]
    public void Moving_the_camera_right_moves_the_far_rings_right_against_the_rim_and_up_moves_them_up()
    {
        foreach ((double radius, _) in Drives)
            foreach (Glass glass in Glasses(radius))
            {
                // How the middle of a far ring stands against the middle of the rim, for a camera moved to the side without turning.
                (double X, double Y) Far(double right, double up)
                {
                    Vector3D side = glass.Along, over = Vector3D.Cross(glass.Out, side);
                    var camera = new Camera(glass.Middle + (glass.Out * 5 + side * right + over * up) * radius, side, over, -glass.Out, 70);
                    (double X, double Y) rim = camera.Sees(glass.Middle), ring = camera.Sees(glass.Spot(Shown(glass, camera, 6, (0, 0), InfinityMirror.Together)));
                    return (ring.X - rim.X, ring.Y - rim.Y);
                }
                Assert.InRange(Far(0, 0).X, -0.01, 0.01);
                Assert.InRange(Far(0, 0).Y, -0.01, 0.01);
                // (The glass's Along is the right of whoever looks in only if it is a right hand's: out x along is up.)
                Assert.True(Far(1, 0).X > 10 && Math.Abs(Far(1, 0).Y) < 0.01, $"right: {Far(1, 0)}");
                Assert.True(Far(-1, 0).X < -10);
                Assert.True(Far(0, 1).Y > 10 && Math.Abs(Far(0, 1).X) < 0.01, $"up: {Far(0, 1)}");
                Assert.True(Far(0, -1).Y < -10);
            }
    }

    [Fact]
    public void Deeper_rings_are_smaller_and_so_the_running_lights_go_away_from_whoever_looks()
    {
        Glass glass = Glasses(0.404).First();
        Camera camera = At(glass, Places[5]);
        double last = double.PositiveInfinity;
        for (int ring = 0; ring < 14; ring++)
        {
            var a = camera.Sees(glass.Spot(Shown(glass, camera, ring, (InfinityMirror.Edge, 0), InfinityMirror.Together)));
            var b = camera.Sees(glass.Spot(Shown(glass, camera, ring, (-InfinityMirror.Edge, 0), InfinityMirror.Together)));
            double wide = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            Assert.True(wide < last, $"ring {ring}");
            last = wide;
        }
        // The wave: sin(place - time) has its crest further on as time passes; the places count up into the depth, and along the lamps to the back.
        string shader = Shader();
        Assert.Contains("0.5f + 0.5f * sin(at - Clock()", shader);
        Assert.Contains("Running(told.Lamp, k * 0.75f)", shader);
        Assert.Contains("Running(told.Lamp, along * 9.0f)", shader);
    }

    [Fact]
    public void The_shader_has_the_same_sums()
    {
        string shader = Shader();
        foreach ((string name, double value) in new[] { ("GAP", InfinityMirror.Gap), ("EDGE", InfinityMirror.Edge), ("TOGETHER", InfinityMirror.Together), ("BLACK", InfinityMirror.Black), ("LEDS", (double)DriveLight.Steps) })
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"#define {name} {value:0.0#}f\n"), shader);
        int from = shader.IndexOf("// [lean]", StringComparison.Ordinal), to = shader.IndexOf("// [/lean]", StringComparison.Ordinal);
        string lean = shader[from..to];
        foreach (string line in new[]
                 {
                     "float3 along = tangent.xyz;", "float3 down = cross(normal, along) * tangent.w;", "float deep = max(abs(dot(look, normal)), 0.05f);",
                     "return float2(dot(look, along), dot(look, down)) / deep;",
                 })
            Assert.Contains(line, lean);
        Assert.Contains("lean += p * TOGETHER;", shader);
        Assert.Contains("float2 q = p + lean * (GAP * k);", shader);
        // It looks from the eye to the glass, and turns down into up for both alike.
        Assert.Contains("float3 look = normalize(ComputeScreenRay(ScreenToUV(input.PositionScreenSpace.xy)));", shader);
        Assert.Contains("Mirror(materialInstance, told, p * float2(1, -1), lean * float2(1, -1),", shader);
    }

    private static string Shader([CallerFilePath] string here = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Shaders", "Wormhole", "DriveLight.hlsl")).Replace("\r\n", "\n");
}
