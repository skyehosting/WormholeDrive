// The wormhole in the game: hands what WormholeField.hlsli needs to it, and adds the bending of the stars round the rim,
// for which it uses the same refraction as the game's safe-zone shields.
//
// The vertex shader, the parameter block and the per-object data (size and colour) are the game's safe-zone ones. Here they mean:
//   RefractiveIndex              what this surface is: 0 a mouth, 1 its two upright cards (seen near edge on), 2 the tunnel round a ship,
//                                4 a bolt of lightning (FieldMesh.Bolt: x along it, plus 2 on the second card, y across; colour: life, seed)
//                                3 the shroud: the space behind a mouth, which hides a ship passing through from outside
//                                5 a streamer off a corner of the ship in the tunnel (FieldMesh.Bolt, first card; colour: strength, seed)
//                                the Citizen tunnel's own shader (TUNNEL_CITIZEN) knows that it is one: there, from 1000 up, how far along the ship is less 6 radii
//                                for every second on this picture's clock, plus 16384: so the walls go by evenly however many pictures there are to a step
//                                of the world (Rules/RunOn.cs); below, that isn't told
//   HighlightFalloffPower        which way it flows: 1 in (an entrance, and a station gate), -1 out (an exit; -2: out of the dark passage); 0 (unused now) a gate open from both sides, 3 the tunnel of the dark passage;
//                                a tunnel's says as well, in fours, where on the way that all in it fly the trip begins, in 1/32 radii (Rules/TunnelRoute.cs PackBegins)
//   CollisionHighlightDistance   a mouth and its cards: steps of the march through the clouds, quality against cost
//                                the tunnel (which marches as many steps whatever it says): how much of the web it is one strand of,
//                                0..5, from effects.json (TunnelBranches, TunnelWeb; Rules/TunnelRoute.cs Web): side branches in its walls
//                                and a hard turn into one now and then (Classic), the funnels in its walls (Citizen); 0 none (BRANCHES);
//                                16 more for the Citizen style (CITIZEN in WormholeField.hlsli), 8 more there where the ship sways and leans
//                                of itself (SWAYS), and 32 for every thirty-second of the detail left out of its walls (DETAIL there;
//                                effects.json TunnelDetail)
//   EmissivityStrength           brightness
//   AnimationSpeedFar            must stay 0: the game's vertex shader moves TexCoordFar by it as time goes
//   AnimationSpeed               how bright the tunnel is, and the light that runs along ships in it
//   TexCoordFar                  mouth: the point in units of the radius, across the axis.
//                                tunnel: the place on one of the six walls of its box (FieldMesh.Tunnel)
//                                cards: x = across the axis (plus 32 on the second card, the plane y = 0), y = along it
//   UVScale.xy, HighlightStrength the tint of the rim (red, green, blue)
//   EdgeSmoothness,              a mouth and its cards: where rock begins on the side its tunnel runs to, and on the other: in radii and 1
//     TransitionCloseDistance      more, and 16 for every eighth to where it has closed; 0: there is none (Rules/RockFace.cs Told)
//     (TransitionFarDistance)    the tunnel: all three, how the sky beyond its exit stands to it, the x, y and z of a turn whose w is never
//                                below 0 (Rules/FarSky.cs, one ride's material: Game/Effects/FarSkyMaterial.cs); past 1 (2e6): not known
//   TransitionFarDistance        a mouth and its cards: two strengths from effects.json, each 0..2 in hundredths, as TearBend * 1024 + Dust,
//                                and 262144 more where the tunnel behind it is drawn in the Citizen style
//                                (how hard space bends round the tear as it opens, and how much dark dust an entrance draws in;
//                                FieldMaterial.Strengths); 1e6 and more: neither
//   per-object colour            not a colour: its packed bits carry the mouth's stage (bits 0-11: 0..2.6 in 3072 steps, or
//                                from 3072 up exactly 1, held open, and what is above 3072 how deep the ship passing through
//                                reaches, in eighths of a radius, 0 = not told), how much of its mask is drawn while that fades
//                                in or out (12-13: a quarter for each), its seed (14-19), the bolt's direction (20-25) and life
//                                (26-31, 0 = none); see Rules/MouthBits.cs and MouthView.cs Pack
//                                tunnel: how far along the trip (bits 0-17, 1/32 radii) and where the end it shows is (18-31);
//                                with the ship out in the world again: how far its exit has cleared (18-24), and how far off the
//                                sky laid over the exit's hole begins (25-31); see Rules/TunnelRoute.cs PackOut
//   per-object size             a mouth's last 14 bits: whether a ship's ripple runs over it, and where it started (while one
//                                does, bits 20-31 of the colour are its age instead of a bolt), who passes, whether a station's
//                                shield is in front of it, and whether it is masked; see Rules/Wake.cs
//                                a tunnel's last 12 bits: what its box stands on (0-1), how many stretches may hold
//                                something (2-7) and which route (8-11), whether the viewer is inside a ship (12) and whether the
//                                ship flies the tunnel itself (13); with no stretches, 8 says that it is masked, 9 that it begins
//                                in its opening's colours and 10 that only what is seen out of its open end is masked: everything
//                                solid on its own side is out of the picture; see Rules/TunnelRoute.cs, Rules/Flight.cs and
//                                Rules/TunnelFlight.cs
//
// An opening and the tunnel are drawn twice (Game/Effects/FieldMaterial.cs). First into the scene itself (PASS_UNLIT), with a
// depth, before anything see-through: there only where they cover all there is, and no ship is in front. That is the mask. Then as a
// see-through surface, over that: its edges, its glow, and ships in it. Without the mask the rocks and ships on the far side show
// through as pale patches, though they are covered: a haze of the game's lies over whatever is solid, thicker the further off that
// is, and over open sky there is none. (A station's shield, drawn as a copy of the scene behind it, would have them as well.) The
// mask gets that haze too, deep in the tunnel brown and thick. So a mask is drawn only where it has something to keep out: an
// opening's only while something solid stands behind it (Game/Client/Backdrop.cs), fading in and out a quarter at a time, and
// while a ship passes just behind that ship; the tunnel's out in the world only for what is seen out of its open end, once
// everything on its own side is out of the picture (Game/Client/FarSide.cs), and then as close as it can stand; none in the lanes.
//
// Mouths and tunnels are built with one normal (the axis, towards the one who looks in) and one tangent for the whole mesh,
// so those two give the axes of the wormhole.

// Template_features.hlsli must be the first included file in hlsl.
#include <Geometry/Template_Features.hlsli>

#include <Geometry/Materials/SafeZoneInputs.hlsli>

#include <Common/Packing.hlsli>
#include <Common/Frame.hlsli>
#include <Geometry/Template.hlsli>
#include <Geometry/Template_Pixel.hlsli>
#include <Geometry/Materials/RefractiveSurfaceEffectCommon.hlsli>
#ifdef WRITE_MOTION_VECTOR
#include <Common/Math/Transformations.hlsli>
#endif

// The game compiles this file for its outlines (highlights) and for gathering a grid's surface (surfels) as well, one after the other, and shows
// nothing of a material until all are done. Neither ever draws anything of ours, so for those there is nothing in it.
#if defined(PASS_HIGHLIGHT) || defined(PASS_HIGHLIGHT_OCCLUDER) || defined(PASS_HIGHLIGHT_ERROR) || defined(PASS_SURFEL_GENERATION)
void __MaterialPixel(
    const in StageTransfer input,
    const in SafeZoneFieldMaterial materialInstance,
    const in ColorScaleCustomData entityInstanceCustomData,
    const in EmptyCustomData instanceCustomData,
    const in EmptyCustomData globalCustomData,
    inout MaterialOutputInterface output)
{
    discard;
}
#else

float CloudNoise(float3 p)
{
    return GetTexture3D(Cloud_.NoiseTextureAId).SampleLevel(WrapNoAnisoSampler, p, 0.0f).r;
}
// Three noises for one read, the smoother ones first; going from texel to texel softly, so what it bends has no corners.
float3 CloudNoise3(float3 p)
{
    float3 at = p * 128.0f - 0.5f, cell = floor(at), f = at - cell;
    return GetTexture3D(Cloud_.NoiseTextureAId).SampleLevel(WrapNoAnisoSampler, (cell + 0.5f + f * f * (3.0f - 2.0f * f)) / 128.0f, 0.0f).grb;
}
#define HOST_CLOUD3

// The game's own skybox in any direction, not only what is on screen: how the tunnel wraps all of it round its wall. The
// tunnel's axes, seen from the camera, are set before it is asked.
static float3 AxisAcross = float3(1.0f, 0.0f, 0.0f), AxisUpward = float3(0.0f, 1.0f, 0.0f), AxisAhead = float3(0.0f, 0.0f, 1.0f);
static float SkyGain = 1.0f;
static float StormNow = 0.0f;
// The tunnel was made under a sky this much dimmer, its brightest parts held back. At its full strength the game's grey sky
// drowns the tunnel's own blue; so the two are weighed against each other as they were made, and TunnelGain lifts them together.
float3 AsInTheDemo(float3 sky)
{
    sky *= 0.16f;
    return sky / (1.0f + 0.9f * max(sky.r, max(sky.g, sky.b)));
}
float3 SkyAlong(float3 dir, float lod)
{
    float3 world = ViewToWorld(AxisAcross * dir.x + AxisUpward * dir.y + AxisAhead * dir.z);
    float3 sky = GetTextureCube(Environment_.SkyBoxIndex).SampleLevel(LinearSampler, ApplySkyboxOrientation(-normalize(world)), lod).rgb * Environment_.SkyboxBrightness;
    // In the dark passage the whole sky burns red: its light and shade, none of its colours.
    if (StormNow > 0.5f)
        return dot(AsInTheDemo(sky), float3(0.30f, 0.50f, 0.40f)) * float3(1.90f, 0.070f, 0.030f) * SkyGain;
    return AsInTheDemo(sky * Environment_.BackGroundColor.Values.rgb) * SkyGain;
}

// ---- The sky beyond the exit ----
// In the lane the exit's hole shows the sky the ship will see once it is out: the game's own skybox, as bright as the game draws it,
// only turned the way the view will be turned then (Rules/FarSky.cs). After the move it is the sky round the view itself, laid over
// what really stands there and fading away (FarCover).

// Turns v by the turn (q, w), as Vector3D.Transform does with a quaternion.
float3 Turned(float3 v, float3 q, float w)
{
    float3 t = 2.0f * cross(q, v);
    return v + w * t + cross(q, t);
}

// Where in the game's skybox a line of sight finds that sky: its way in the tunnel's own directions (x across, y up, z back towards
// the eye, as the mesh has them), turned by the x, y and z of a turn whose w is never below 0, and back out into the world's.
float3 FarSkyWay(float3 sight, float3 across, float3 upward, float3 normal, float3 turn)
{
    float3 local = Turned(float3(dot(sight, across), dot(sight, upward), dot(sight, normal)), turn, sqrt(saturate(1.0f - dot(turn, turn))));
    return ApplySkyboxOrientation(-normalize(ViewToWorld(across * local.x + upward * local.y + normal * local.z)));
}

// The game's own sky there, as bright as it draws it behind everything (PostProcess/SkyboxMotionVectorsPixel.hlsl; SampleSkyboxColor,
// which the shroud uses, is the same). dx and dy say how finely, as the game samples it.
float3 FarSkyLight(float3 way, float3 dx, float3 dy)
{
    if (Environment_.HideSkybox != 0) return float3(0.0f, 0.0f, 0.0f);
    return SkyboxColor(way, dx, dy) * Environment_.SkyboxBrightness;
}

// The same sky for the walls (Citizen's skin): the level worked out here from the slopes, as the card would for a read that is as fine every way. A card has no read of a
// cube by its slopes: the driver makes one of several, which is dear, and dearer still by the registers it holds for them. SkySize: how many pixels wide one face is.
static float SkySize = 1024.0f;
float SkyFaceSize() { uint w, h, levels; GetTextureCube(Environment_.SkyBoxIndex).GetDimensions(0, w, h, levels); return float(w); }
#define HOST_SKY_SOFT 1
float3 FarSkySoft(float3 way, float3 dx, float3 dy)
{
    if (Environment_.HideSkybox != 0) return float3(0.0f, 0.0f, 0.0f);
    // (on the face the way meets: how fast the place on it moves)
    float3 a = abs(way), e = a.z >= max(a.x, a.y) ? float3(0.0f, 0.0f, 1.0f) : a.y >= a.x ? float3(0.0f, 1.0f, 0.0f) : float3(1.0f, 0.0f, 0.0f);
    float m = 1.0f / dot(way, e);
    float3 at = way * m, u = (dx - at * dot(dx, e)) * m, v = (dy - at * dot(dy, e)) * m;
    float level = 0.5f * log2(max(max(dot(u, u), dot(v, v)) * 0.25f * SkySize * SkySize, 1e-12f));
    return GetTextureCube(Environment_.SkyBoxIndex).SampleLevel(BiasedLinearSampler, way, level).rgb * Environment_.BackGroundColor.Values.rgb * Environment_.SkyboxBrightness;
}

// How much of the exit's hole that sky covers. In the lane all of it, where it is known. Once the ship is out (landed) it lies over
// what really stands there and fades away (cleared: 0 to 1 over ExitFade), so that stations, rocks and ships seem to fade in out of
// it; and it is gone before the eye reaches the opening (toExit, in radii; clearAt: how far behind it the ship was put back).
float FarCover(bool landed, bool known, float cleared, float toExit, float clearAt)
{
    if (!landed) return known ? 1.0f : 0.0f;
    return (1.0f - smoothstep(0.0f, 1.0f, cleared)) * smoothstep(0.04f * clearAt, 0.4f * clearAt, toExit);
}

// ---- What reaches the screen ----
// The wormhole was made under the preview's tone curve. The game has its own, after its eye has opened as wide as it likes: so
// ours is sent on as the light that comes out of the game's as it was made. Post_.Contrast, which the game itself doesn't
// read, says how wide the eye is open (Game/Effects/ScreenTone.cs).
static float Eye = 0.0f;                     // 0: nobody has said
static float Strength = 1.0f;                // what the colour is multiplied by at the end
#define WHITEST 0.94f
float3 Hable(float3 x) { return (x * (0.15f * x + 0.05f) + 0.004f) / (x * (0.15f * x + 0.50f) + 0.06f) - 0.02f / 0.30f; }
float3 HableBack(float3 y)
{
    float3 k = y + 0.02f / 0.30f, a = 0.15f * (1.0f - k), b = 0.50f * (0.10f - k), c = 0.20f * (0.02f - 0.30f * k);
    return max(0.0f, (-b + sqrt(max(0.0f, b * b - 4.0f * a * c))) / (2.0f * a));
}
float3 AsMade(float3 light)
{
    if (Eye <= 0.0f) return light;
    float3 x = max(light * Strength, 0.0f);
    float3 seen = min(saturate(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f)), WHITEST);
    float3 white = Hable(Post_.WhitePoint.xxx), y = HableBack(min(seen * white, 0.92f));
    if (Post_.EnableSmoothHable)
        for (int i = 0; i < 3; i++)
            y = HableBack(min(seen * Hable(y + Post_.WhitePoint), 0.92f));
    y = max(0.0f, y - dot(y, float3(0.2126f, 0.7152f, 0.0722f)) * Post_.BrightDesaturation / (1.0f + Post_.BrightDesaturation));
    return y / (Eye * Strength);
}

#define STORM StormNow
static float EmberNow = 0.0f, BehindNow = 0.0f;
#define EMBER EmberNow
#define FROM_BEHIND BehindNow
static float TunnelGain = 1.0f;
#define TUNNEL_GAIN TunnelGain
static float DustNow = 0.0f;                 // effects.json Dust, for a mouth and its cards (DustVolume)
#define DUST DustNow
static float TearBendNow = 0.0f;             // effects.json TearBend, for a mouth (TearShift)
static float BranchesNow = 0.0f;             // effects.json TunnelBranches and TunnelWeb, for the tunnel on the ride
#define BRANCHES BranchesNow
static float SwaysNow = 0.0f;                // Citizen: the ship of this trip sways and leans of itself (the server's ShipsSway)
#ifndef SWAYS                                // (compiled with SWAYS=1 it is always steered so: to hold its pictures against older ones)
#define SWAYS SwaysNow
#endif
static float StyleNow = 0.0f;                // the tunnel's style (TunnelStyle): 0 Classic, 1 Citizen
// What this material can draw at all, by its state (Game/Effects/FieldMaterial.cs; WormholeField.hlsli says what each stands for), so that nothing
// else is compiled in: a tunnel in one style, or anything but a tunnel (TUNNEL_OPENING). A state that says nothing can draw everything.
#if defined(TUNNEL_CLASSIC)
#define CITIZEN 0.0f
#elif defined(TUNNEL_CITIZEN)
#define CITIZEN 1.0f
#else
#define CITIZEN StyleNow
#endif
static float DetailNow = 1.0f;               // effects.json TunnelDetail, 0..1
#define DETAIL DetailNow
// How far off the middle of the view this pixel looks (the cosine), and how much of the view's plane, one off, it spans: from its place alone.
static float2 PixelAt = float2(0.0f, 0.0f);
#define HOST_PIXEL 1
float2 HostPixel()
{
    float3 s = ComputeScreenRay(ScreenToUV(PixelAt - 0.5f));
    return float2(1.0f / length(s), abs(ComputeScreenRay(ScreenToUV(PixelAt + float2(0.5f, -0.5f))).x - s.x));
}
// The four pixels of a quad (2 by 2) can hand one another what each has worked out (Citizen's walls share out the taps for their occlusion).
#define HOST_QUAD 1
static int QuadMine = 0;                     // which of its quad's four this pixel is
float4 QuadSum(float4 v)
{
    v += QuadReadAcrossX(v);
    return v + QuadReadAcrossY(v);
}
// How bright the whole sky is, from its six faces' smallest mips: the same everywhere, so three pixels of a quad read two faces each and add up. (Only
// where nothing has branched yet: all four must be there.)
static float SkyMeanNow = 0.0f;
#define HOST_SKY_MEAN SkyMeanNow
float SkyMean()
{
    float3 way = QuadMine == 0 ? float3(1.0f, 0.0f, 0.0f) : QuadMine == 1 ? float3(0.0f, 1.0f, 0.0f) : float3(0.0f, 0.0f, 1.0f);
    float3 both = FarSkySoft(way, float3(4.0f, 4.0f, 4.0f), float3(4.0f, -4.0f, 4.0f)) + FarSkySoft(-way, float3(4.0f, 4.0f, 4.0f), float3(4.0f, -4.0f, 4.0f));
    return QuadSum(float4(QuadMine < 3 ? dot(both, float3(0.25f, 0.45f, 0.30f)) / 6.0f : 0.0f, 0.0f, 0.0f, 0.0f)).x;
}
// ---- Wormhole/WormholeField.hlsli, pasted in by tools/inline_shader.js ----
// What a wormhole looks like. Pure maths on one noise function, so the same file runs in the game (WormholePixel.hlsl) and in
// the preview page (tools\preview), which defines float3 as vec3 and so on.
//
// Space: the opening is a circle of radius 1 in the plane z = 0, and z grows down the tunnel, the way ships travel.
// The host provides  float CloudNoise(float3 p)  : the planets' cloud noise, wrapping every 1, about 0.70 on average, and
//                    float3 SkyAlong(float3 dir, float lod)  : the sky that way (in the tunnel's own axes), blurred by lod.

#define TAU 6.2831853
#define TUNNEL_FLOW 6.0   // how fast the tunnel's walls go past on the ride, in radii a second
#define PATH_LONGEST 8191.96875   // how far along can be told, in radii (Rules/TunnelRoute.cs LongestPath)

struct WormholeLook
{
    float3 rimTint;      // the torn edge and the veils behind it
    float3 deepTint;     // the clouds far down
    float3 lightTint;    // the light at the far end
    float time;
    float burst;         // extra flare from outside, 0 normally
    float stage;         // its life: 0..1 opening, 1 open, 1..2 closing, then the ripple it leaves (Rules/MouthCycle.cs)
    float seed;          // 0..63, each mouth's own: how it tears open (Rules/MouthCycle.cs KnotRadius)
    float arcDir;        // the bolt now: which of 64 ways round it leaves (Rules/ArcStorm.cs)
    float arcLife;       // and how far through its life it is, 0..1; 0 = no bolt
    float ride;          // 0 = seen through the opening, 1 = travelling inside
    float way;           // 1 an entrance (clouds sucked in), -1 an exit (clouds pouring out), 0 a station gate
    float2 wakeAt;       // where a ship broke the surface, in radii from the middle
    float wakeAge;       // and how many seconds ago; below 0 = none (Rules/Wake.cs, 7 s)
    float wakeAge2;      // a second ship's, sent since from the same spot and running on with it; below 0 = none
    float eyeOut;        // how far outside the opening's plane the eye is, in radii: close to, the opening shows the tunnel itself
    float tunnelZ;       // where the opening is along the tunnel the ride will show, so the one runs into the other
    float path;          // how far along the trip the ship is, in radii, for what the tunnel has in store; below 0 = nothing
    float begins;        // where the trip begins on it, in radii: all in a tunnel fly one way, and that one isn't new each time (Rules/SharedWay.cs)
    float cells;         // the first stretch of it that may not hold anything any more (Rules/TunnelRoute.cs End)
    float routeSeed;     // which route
    float bend;          // how much the tunnel winds on the ride: 1 far from its mouths, 0 (straight) near one
    float clearAt;       // how far before the exit ships are back in the world, in radii (Rules/Doorway.cs Deep); 0 = always
    float cleared;       // how far the exit has cleared since the ship was put back into the world, 0..1 (over ExitFade); below 0 = it isn't yet
    float farSky;        // 1: the host draws the sky beyond the exit in its hole, as it will be once the ship is out (Rules/FarSky.cs),
                         //    so the light there clears as the exit comes near; 0: it isn't known, and the light clears once the ship is out
    float flies;         // 1: the server flies the ship through the tunnel itself (Rules/TunnelFlight.cs), so the view isn't turned
    float dither;        // 0..1, different for neighbouring pixels
    float2 sees;         // along the line of sight, from where it meets this surface, in radii: where the eye is (below 0) and the first solid thing
};

float2 Turn(float2 v, float a)
{
    float s = sin(a); float c = cos(a);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float Hash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// 0..1 from a mouth's seed, a point and a slot: integer maths, bit for bit as MouthCycle.KnotHash.
float KnotHash(int seed, int knot, int slot)
{
    uint h = uint(seed * 97 + knot * 7 + slot) * 747796405u + 2891336453u;
    uint word = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    return float((word >> 22u) ^ word) / 4294967296.0;
}

// 0..1, spread evenly: the texture itself bunches up around 0.7.
float Cloud(float3 p) { return saturate(0.5 + (CloudNoise(p) - 0.70) * 3.2); }

// Thin bright threads where the noise crosses its middle.
float Threads(float3 p, float sharpness) { return pow(saturate(1.0 - abs(Cloud(p) * 2.0 - 1.0)), sharpness); }

// The tunnel isn't straight: it bends away into the distance, and the bend travels past you while you ride.
float2 Axis(float z, WormholeLook look)
{
    float k = 0.15;
    if (look.flies > 0.5 && look.path >= 0.0)
    {
        // The ship flies the bends itself: they run right up to it, timed by how far along it is, as the server has them
        // (Rules/TunnelFlight.cs Axis), and settle down before that can no longer be told.
        float a = look.path / TUNNEL_FLOW * k * TUNNEL_FLOW;
        float lasting = 1.0 - smoothstep(PATH_LONGEST - 10.0 * TUNNEL_FLOW, PATH_LONGEST, look.path);
        return 0.80 * look.bend * lasting * (float2(sin(z * k + a), cos(z * k * 0.8 + a * 0.7)) - float2(sin(a), cos(a * 0.7)));
    }
    float t = look.time * k * TUNNEL_FLOW * look.ride;   // the bends come past with the walls
    // Seen through the opening it winds a little on the way and comes back to the middle at the far end, so looking
    // straight in, its end is straight ahead.
    float2 still = float2(0.050, -0.030) * z * z / (1.0 + 0.18 * z) * (1.0 - smoothstep(4.0, 15.0, abs(z)));
    float2 moving = 0.80 * look.bend * (float2(sin(z * k + t), cos(z * k * 0.8 + t * 0.7)) - float2(sin(t), cos(t * 0.7))) * smoothstep(0.0, 11.0, abs(z));
    return lerp(still, moving, look.ride);
}

// The far side's stars, as seen down the tunnel: swirling slowly with it, and wobbling as space there is bent.
float3 TunnelStars(float3 ray, WormholeLook look)
{
    // Directions, turned slowly with the tunnel and wobbled where space is bent; stars sit on a sphere of directions, so
    // they stay round points from any angle (never streaks).
    float3 d = normalize(ray);
    d.xy = Turn(d.xy, look.time * 0.035);
    d += float3(CloudNoise(float3(d.xy * 1.5, look.time * 0.12)) - 0.70, CloudNoise(float3(d.yx * 1.5 + 7.1, look.time * 0.12)) - 0.70, 0.0) * 0.12;
    d = normalize(d);
    float3 stars = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float scale = k == 0 ? 22.0 : 48.0;
        float3 g = d * scale;
        float3 cell = floor(g);
        float h = Hash(cell.xy + cell.z * 7.13 + float(k) * 17.0);
        if (h > 0.90)
        {
            float3 at = float3(Hash(cell.xy + 1.7 + cell.z), Hash(cell.yz + 9.2), Hash(cell.zx + 4.4)) * 0.6 + 0.2;
            float3 off = frac(g) - at;
            off -= d * dot(off, d);                                              // across the view only: a round point
            float twinkle = 0.7 + 0.3 * sin(look.time * (2.0 + 5.0 * h) + h * 40.0);
            float bright = pow((h - 0.90) / 0.10, 2.5) * (k == 0 ? 3.2 : 1.8) * twinkle;
            stars += lerp(float3(0.78, 0.86, 1.0), float3(0.95, 0.95, 1.0), Hash(cell.xy + 3.3)) * exp(-dot(off, off) * (k == 0 ? 160.0 : 220.0)) * bright;
        }
    }
    return stars;
}

// The dark passage: 1 in its tunnel, where the clouds close in, the sky is all but gone and lightning never rests; 0 elsewhere.
#ifndef STORM
#define STORM 0.0
#endif
// 1 for the way out of the dark passage: ember red and orange from every side.
#ifndef EMBER
#define EMBER 0.0
#endif
// 1 where the eye looks into the back of a mouth, and the dark passage behind it.
#ifndef FROM_BEHIND
#define FROM_BEHIND 0.0
#endif
// How bright the host wants the tunnel, seen through an opening as from inside it.
#ifndef TUNNEL_GAIN
#define TUNNEL_GAIN 1.0
#endif

// How much dark dust an entrance draws in, 0..2 (DustVolume); the host sets it, the preview has none.
#ifndef DUST
#define DUST 0.0
#endif
// How much of the web the tunnel is one strand of, 0..2 (effects.json TunnelBranches and TunnelWeb): side branches leaving its
// walls, a hard turn into a branch now and then, and rings, arches and threads in the warped space beyond the walls. The host
// sets it for the tunnel on the ride; 0 (anywhere else, and in the preview) draws the tunnel exactly as it was without them.
#ifndef BRANCHES
#define BRANCHES 0.0
#endif

// The tunnel's style (effects.json / the server's TunnelStyle): 0 Classic, the glowing cloud tube; 1 Citizen, a dark cavern of its
// own design (CitizenTo).
#ifndef CITIZEN
#define CITIZEN 0.0
#endif
// How finely Citizen's walls are drawn, 0..1 (effects.json TunnelDetail): 1 all there is; below, first the stars in the skin and the wind clouds
// fade, then the silk and the veins, and the walls are met a little less exactly. Each is left out altogether once it has faded.
#ifndef DETAIL
#define DETAIL 1.0
#endif
// A host that draws the tunnel may say what of it can be there at all, so that the rest isn't compiled in (it runs faster by it):
//   TUNNEL_CLASSIC   the Classic tunnel alone
//   TUNNEL_CITIZEN   Citizen, Classic too by its ends
//   TUNNEL_DEEP      Citizen with no end within 26 (no Classic)
//   TUNNEL_FAR       and with no end near enough to be told (102)
//   TUNNEL_OPENING   what an opening shows of the tunnel behind it: Classic, in Citizen's colours if that is the style
// The colours of the dark passage: black, with dull red where there is any light.
void StormTints(inout WormholeLook look)
{
    look.rimTint = float3(0.30, 0.022, 0.012);
    look.deepTint = float3(0.014, 0.0015, 0.0025);
    look.lightTint = float3(0.15, 0.022, 0.016);
}

// Now and then, deep in the clouds, lightning flickers: unseen, only lighting the gas from within for a moment, at random.
// Faint, and never the same place twice. Done after the march, cheaply, by where the eye's ray passes nearest the flash.
float3 Undercurrent(float3 origin, float3 ray, WormholeLook look)
{
    float3 light = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float span = (1.9 + 0.8 * float(k)) * (1.0 - 0.55 * STORM);
        float t = look.time / span + float(k) * 0.37 + look.seed * 0.013;
        float n = floor(t);
        if (Hash(float2(n, 3.3 + float(k))) > 0.42 + 0.55 * STORM) continue;     // most moments, nothing
        float age = (frac(t) - Hash(float2(n, 1.1 + float(k))) * 0.6) * span;    // seconds since it struck
        if (age < 0.0 || age > 0.45) continue;
        float strobe = exp(-age * 9.0) + 0.7 * exp(-abs(age - 0.16) * 40.0) + 0.4 * exp(-abs(age - 0.29) * 50.0);
        float angle = Hash(float2(n, 4.4 + float(k))) * TAU;
        float depth = 3.0 + 9.0 * Hash(float2(n, 2.2 + float(k)));
        float3 at = float3(origin.xy * 0.0, origin.z) + float3(float2(cos(angle), sin(angle)) * 0.85, depth * (ray.z >= 0.0 ? 1.0 : -1.0));
        at.xy += Axis(at.z, look);
        // Nearest the ray comes to it, and how far along.
        float along = max(dot(at - origin, ray), 0.0);
        float3 off = origin + ray * along - at;
        float gap = dot(off, off);
        float gas = Cloud(float3(at.xy * 0.4, at.z * 0.05 + look.time * 0.02));
        light += (1.0 + 2.6 * STORM) * lerp(look.rimTint, float3(0.70, 0.62, 1.0), 0.5 + 0.4 * STORM) * strobe * (exp(-gap / 0.5) * 0.35 + exp(-gap / 0.03) * 0.6) * (0.4 + gas) / (1.0 + along * 0.15);
    }
    return light;
}

// Looks into the tunnel through the opening. Returns light; everything is opaque in the end.
float3 Interior(float3 origin, float3 ray, WormholeLook look, int steps)
{
    float3 light = float3(0.0, 0.0, 0.0);
    float clear = 1.0;
    float reach = 22.0;
    // The clouds are sucked in; at an exit they pour out towards you instead, turning the other way.
    float outward = look.way < -0.5 ? -1.0 : 1.0;
    float flow = look.time * 0.17 * outward;
    float last = 0.0;

    for (int i = 0; i < steps; i++)
    {
        // Short steps near the eye, long ones far off.
        float k = (float(i) + look.dither) / float(steps);
        float s = reach * (k * k * 0.82 + k * 0.18);
        float stride = s - last; last = s;
        float3 p = origin + ray * s;
        float deep = abs(p.z);
        float2 q = p.xy - Axis(p.z, look);
        // A rounded funnel: wide at the mouth, narrowing smoothly as it goes in, like a throat. Everything below is
        // measured in the funnel's own width.
        float funnel = 0.36 + 0.64 * exp(-deep * 0.42);
        q /= funnel;
        float r = length(q);
        if (r > 1.75 && deep > 0.02) { break; }

        // Clouds: long along the tunnel, wound round it (tighter the deeper and narrower it gets), thick at the wall and
        // thin in the middle.
        float2 w = Turn(q, p.z * 0.42 + (1.0 - funnel) * 1.6 + look.time * 0.13 * outward);
        float3 at = float3(w * 0.21, p.z * 0.052 - flow * 0.30);
        float body = Cloud(at);
        float fine = Cloud(at * float3(3.1, 3.1, 2.3) + float3(0.37, 0.11, flow * -0.22));
        float wall = smoothstep(0.30, 1.05, r);
        float mass = saturate(body * 1.45 + fine * 0.70 - 1.18 + wall * 0.22) * (0.08 + 0.92 * wall);

        // Veils curling in from the edge, brightest just behind it.
        float near1 = exp(-deep * 1.9);
        float veil = Threads(float3(w * 0.40, p.z * 0.10 - flow * 0.42), 6.0) * body * smoothstep(0.50, 1.0, r);

        // The light at the far end, and the haze it lights up on the way.
        float beam = exp(-r * r * 34.0) * smoothstep(10.0, 19.0, deep);
        float haze = exp(-r * r * 4.0) * smoothstep(5.0, 16.0, deep) * saturate(fine * 2.2 - 0.75);

        // A lit stream of gas that runs from the far light out to the wall, sweeping aside as it comes.
        float2 lane = q - Turn(float2(0.62, -0.46), -0.10 * p.z) * exp(-deep * 0.16) * 1.15;
        float stream = exp(-dot(lane, lane) * 13.0) * smoothstep(3.0, 10.0, deep) * exp(-deep * 0.05) * saturate(body * 0.9 + fine * 1.5 - 0.85);

        float3 blue = lerp(look.rimTint, float3(0.75, 0.90, 1.0), fine * fine * 0.5);
        float3 cloudTint = lerp(look.deepTint, blue, saturate(near1 * 1.1 + fine * 0.20));
        float lit = 0.020 + 0.26 * near1 * fine * fine + 0.26 * fine * fine * fine;

        float3 glow = cloudTint * mass * lit * 1.15
                    + blue * veil * (1.5 * near1 + 0.05) * (1.0 + 2.0 * look.burst)
                    + look.lightTint * (beam * 0.50 + haze * 0.26)
                    + lerp(look.lightTint, float3(0.72, 0.50, 1.0), saturate(1.1 - deep * 0.14)) * stream * 0.85
                    + lerp(look.deepTint, look.lightTint, 0.35) * haze * body * 0.35;
        light += clear * glow * stride;
        clear *= exp(-(mass * 1.35 + wall * 0.25) * stride);
        if (clear < 0.02) break;
    }

    light += clear * look.deepTint * 0.015;
    // Stars of wherever it leads, far down the tunnel: seen through the thin middle, faintly through the gas too.
    light += TunnelStars(ray, look) * (clear + 0.22);
    light += Undercurrent(origin, ray, look);
    return light;
}

// ---- The opening's life. Same maths as Rules/MouthCycle.cs (KnotRadius, Flare); keep them in step. ----
#define WARP_UNTIL 0.38
#define AFTER_UNTIL 2.4   // 2 + 4 s of settling after a 10 s closing (MouthCycle.AfterglowSeconds)
#define SHOCK_SPAN 0.32   // the shock wave's life, in stage (3.2 s after a 10 s closing)

// Space is drawn thin across the opening, like the surface of still water, and slow ripples run over it. One endless swell
// spreads from the middle; a ship breaking the surface sends another from where it went through. The surface is the bottom
// of a bowl: at the ring it turns up over the torus, and the same waves climb it and fade as they go round.
// xy: the spot; further: how much longer the way to it is over the surface than straight out (0 on the flat).
// Returns which way and how steeply the surface leans; height: crests and troughs, about -1..1.
// One ship's ripple over it, added to height and lean: age in seconds (below 0 = none), from where it broke the surface.
void ShipWake(float2 xy, float further, float2 at, float age, inout float height, inout float2 lean)
{
    if (age < 0.0) return;
    float2 from = xy - at;
    float d = length(from);
    float x = d + further - 0.46 * age;
    float ring = smoothstep(0.10, -0.06, x) * exp(min(x, 0.0) / 0.62) * smoothstep(0.0, 0.16, d)
               * smoothstep(0.0, 0.35, age) * exp(-age * 0.33) * smoothstep(7.0, 5.0, age) * 2.1;
    height += sin(x * 19.0) * ring;
    lean += from / max(d, 1e-4) * cos(x * 19.0) * ring;
}

float2 Ripple(float2 xy, float further, WormholeLook look, out float height)
{
    float s = look.stage, t = abs(look.time);
    float stir = s <= 1.0 ? smoothstep(WARP_UNTIL, 0.62, s) : 1.0 - 0.5 * smoothstep(1.4, 2.0, s);
    float r = length(xy);
    float2 dir = xy / max(r, 1e-4);
    // The swell: one wave every 3.4 s, half a radius long, its crests a little narrower than its troughs, as water's are.
    float a = (r + further) * 12.5 - t * 1.85;
    float strong = smoothstep(0.0, 0.20, r) * lerp(1.0, 0.72, saturate(r));
    height = (0.84 * sin(a) - 0.16 * cos(2.0 * a)) * strong;
    float2 lean = dir * (0.84 * cos(a) + 0.32 * sin(2.0 * a)) * strong;
    // Each ship's: a front running out, rings following it in, until it has all died away. Two run through each other as on water.
    ShipWake(xy, further, look.wakeAt, look.wakeAge, height, lean);
    ShipWake(xy, further, look.wakeAt, look.wakeAge2, height, lean);
    height *= stir;
    return lean * stir;
}

// ---- The ride: the tunnel from inside ----
// Soft clouds round the outside of a tube, and through them the real sky, all of it, bent by the tunnel: wrapped round its
// wall, swirled and rippled the way space is round the mouths, and streaming past as if the ship were racing through it.
#define TUNNEL_REACH 46.0
#define TUNNEL_WALL 1.39         // the outside of the tube
#define CLOUDS_FROM 1.06         // the clouds fill it from here outwards; inside that it is clear
#define SKY_RATE 0.46            // how fast the sky goes by: radians a second, straight out to the side
#define SKY_PERIOD 5.0

// The tunnel narrows to its mouths, so its walls meet the rim and leave no gap round it; a little way in it is drawn tight
// once more, the wormhole's throat, before it opens out.
// Past its end (TunnelTo) it closes in on the torn edge, which stands a little inside the wall.
#define LIP 0.40
float Neck(float toEnd)
{
    float in1 = max(toEnd, 0.0), tight = (in1 - 7.0) / 3.0;
    return lerp(0.68, 1.0, smoothstep(0.0, 3.5, in1)) * (1.0 - 0.06 * exp(-tight * tight)) * (1.0 - 0.20 * smoothstep(0.0, LIP, -toEnd));
}

// Where a line of sight through the opening comes into the tunnel. The ring stands a little outside the tunnel's own wall there
// (0.945: TUNNEL_WALL * Neck(0)), and a line that came in between the two would start behind the wall and see nothing but its
// flat glow, with a hard line where the real view begins: a hair's breadth from in front, broad on the near side when seen
// from aside. So the outermost part of the opening is drawn in, ever more towards the ring, and the tunnel reaches all the
// way to it. The middle, where one flies through, stays exactly where it is.
#define THROAT_KNEE 0.70
#define THROAT_EDGE 0.93
float2 IntoThroat(float2 xy)
{
    float r = length(xy), room = THROAT_EDGE - THROAT_KNEE;
    if (r <= THROAT_KNEE) return xy;
    return xy * ((THROAT_KNEE + room * (1.0 - exp(-(r - THROAT_KNEE) / room))) / r);
}

// The opening's ripples run on down the throat: rings of light round its walls, close together by the mouth and wider apart
// the deeper, standing to the mouth, so you rush past them going in and out. toEnd: how far in from the mouth.
float ThroatRing(float toEnd, WormholeLook look, out float lean)
{
    float in1 = max(toEnd, 0.0);
    float a = log(1.0 + in1 * 0.45) * 14.0 - abs(look.time) * 1.85;
    float fade = smoothstep(0.15, 1.3, in1) * exp(-in1 / 15.0);
    lean = cos(a) * fade;
    float crest = 0.5 + 0.5 * sin(a);
    return crest * crest * crest * crest * crest * fade;
}

// What lies along the way, the same for everyone aboard (Rules/TunnelRoute.cs): the trip is cut into stretches, and in the
// middle of one there may be a bridge of bent space from wall to wall, two of them crossing, or a fork, where a second
// tunnel peels away. The ship can't steer, so the tunnel does it: it drifts to take you over, under, or into a branch.
#define STRETCH 30.0
#define NOTHING 0
#define BRIDGE 1
#define CROSSED 2
#define FORK 3

// The first stretch that may hold something: nothing stands in the entrance, or right behind it (Rules/TunnelRoute.cs First).
float FirstStretch(WormholeLook look) { return ceil((look.begins + 5.0) / STRETCH); }

int WhatLies(int i, int seed)
{
    if (i <= 0) return NOTHING;
    if (i == 1) return BRIDGE;
    if (i == 3) return CROSSED;
    float h = KnotHash(seed, i, 200);
    if (i % 6 == 2) return FORK;
    return h < 0.45 ? BRIDGE : h < 0.80 ? CROSSED : NOTHING;
}

#define LOOK_AHEAD 9.0   // how far ahead the "pilot" looks, in radii: a second and a half

// The web (BRANCHES). Side branches leave the walls where stretches meet, up to two at each; no more than SIDES are near enough
// to be seen at once. A fork well before the exit becomes a hard turn: the way swings TURN_SWING radii aside into the branch
// and the old way runs on straight, peeling off behind.
#define SIDES 4
#define SIDE_LEN 44.0            // how far a side branch is followed as it curves away, in radii
#define TURN_SWING 9.0
#define TURN_CLEAR 4             // stretches a hard turn keeps from the last that may hold anything: it is over long before the exit shows
#define CIT_WIDE 1.5             // Citizen: how much wider than the lane's own tunnel its cavern is drawn
#define DRAIN_SLOT 8.0           // Citizen: its big drains stand in slots this long along the way (in the cavern's measure), at most one in each
#define DRAINS 8                 // how many slots of them are noted at once: from just behind the eye to past what it can see

struct Route
{
    float forkZ;         // how far ahead the fork is (far off when there is none)
    float2 forkWay;      // the way our branch turns, the other going against it
    float2 drift;        // where the ship is in the tunnel, off its middle
    float2 driftSoon;    // and where it will be a moment (LOOK_AHEAD) further on
    float turn;          // how far the way swings into the branch at that fork, in radii; 0: an ordinary fork
    int sides;           // how many side branches are near
    float4 sideA[SIDES]; // each one: where it leaves (z, from the eye), which way round, how wide (in the tunnel's radii), how fast it curves away
    float4 sideB[SIDES]; // and how it winds round as it goes, where along it it forks again (0: never), which way that fork goes
    int drainFrom;       // Citizen: the first slot of big drains noted (DrainIn)
    float4 drainA[DRAINS];  // each: where its middle is along the way (in the cavern's measure), which way round, its throat's radius, where its lip begins
    float4 drainB[DRAINS];  // and how deep its throat is followed, how big it is, and whether there is one (1) or not (0)
};

// The bridge in stretch i: the way it runs across the tunnel (xy) and the side of it the ship passes on (z, 0 = no bridge).
// crossed: a second one crosses it a little further on.
float3 BridgeIn(int i, WormholeLook look, out bool crossed)
{
    crossed = false;
    if (look.path < 0.0 || float(i) < FirstStretch(look) || float(i) >= look.cells) return float3(1.0, 0.0, 0.0);
    int seed = int(look.routeSeed + 0.5), what = WhatLies(i, seed);
    if (what != BRIDGE && what != CROSSED) return float3(1.0, 0.0, 0.0);
    crossed = what == CROSSED;
    float tilt = (KnotHash(seed, i, 203) - 0.5) * 0.7;
    return float3(cos(tilt), sin(tilt), KnotHash(seed, i, 201) < 0.5 ? -1.0 : 1.0);
}

// Citizen's big drain in slot j (a: where its middle is along the whole way, in the cavern's measure; which way round; its throat's
// radius; where its lip begins, along the wall from its middle. b: how deep its throat is followed, past the wall; how big it is, 0..1;
// 1). False: none. Whether there is one depends on nothing but the trip, so none ever comes or goes in view.
bool DrainIn(int j, int seed, WormholeLook look, out float4 a, out float4 b)
{
    a = float4(0.0, 0.0, 0.0, 0.0); b = float4(0.0, 0.0, 0.0, 0.0);
    if (KnotHash(seed, j, 400) > min(0.12 + 0.10 * BRANCHES, 0.75)) return false;
    float along1 = (float(j) + 0.35 + 0.30 * KnotHash(seed, j, 401)) * DRAIN_SLOT;
    // None by the entrance, nor in the last stretches.
    if (along1 * CIT_WIDE < FirstStretch(look) * STRETCH || along1 * CIT_WIDE > look.cells * STRETCH - 45.0) return false;
    // Some wide, some the mouths of tunnels: a throat as wide as the lip is round (its fillet), and the bigger the deeper it is followed.
    float size1 = KnotHash(seed, j, 404), round2 = KnotHash(seed, j, 405);
    bool huge = KnotHash(seed, j, 402) < 0.45;
    float throat = huge ? 0.45 + 0.30 * size1 : 0.28 + 0.17 * size1;   // (at most some 40% of a view from close by)
    float fillet = throat * (huge ? 0.6 + 0.4 * round2 : 0.8 + 0.5 * round2);
    a = float4(along1, KnotHash(seed, j, 403) * TAU, throat, throat + fillet);
    b = float4(huge ? 6.5 : 4.0, huge ? 1.0 : 0.4, 1.0, 0.0);
    return true;
}

// How far off the middle the ship goes round a bridge, over or under it.
#define ROUND_BRIDGE 0.44
Route PlanRoute(WormholeLook look)
{
    Route route;
    route.forkZ = 1e5; route.forkWay = float2(0.0, 1.0); route.drift = float2(0.0, 0.0); route.driftSoon = float2(0.0, 0.0);
    route.turn = 0.0; route.sides = 0; route.drainFrom = 0;
    for (int n = 0; n < SIDES; n++) { route.sideA[n] = float4(0.0, 0.0, 0.0, 0.0); route.sideB[n] = float4(0.0, 0.0, 0.0, 0.0); }
    for (int m = 0; m < DRAINS; m++) { route.drainA[m] = float4(0.0, 0.0, 0.0, 0.0); route.drainB[m] = float4(0.0, 0.0, 0.0, 0.0); }
    if (look.path < 0.0) return route;
    // Forks stand six stretches apart: the nearest one is all there is to see.
    int seed = int(look.routeSeed + 0.5), fork = 2 + 6 * int(floor((look.path / STRETCH - 2.5) / 6.0 + 0.5));
    if (float(fork) >= FirstStretch(look) && float(fork) < look.cells)
    {
        float side = KnotHash(seed, fork, 201) < 0.5 ? -1.0 : 1.0;
        float angle = 3.14159 + side * (0.25 + 0.75 * KnotHash(seed, fork, 202));   // ours dips away to one side, the other lifts off over you
        route.forkZ = (float(fork) + 0.5) * STRETCH - look.path;
        route.forkWay = float2(sin(angle), cos(angle));
        // With the web, a fork well before the exit is a hard turn, to the left or the right, a little up or down: the ship banks
        // into it. (Only where the tunnel turns the view: a ship that flies the tunnel itself flies the bends the server has.)
        if (BRANCHES > 0.0 && look.flies < 0.5 && float(fork + TURN_CLEAR) <= look.cells)
        {
            route.turn = TURN_SWING * saturate(BRANCHES);
            angle = side * (1.5708 + (KnotHash(seed, fork, 204) - 0.5) * 1.1);
            route.forkWay = float2(sin(angle), cos(angle));
        }
    }
    // The side branches: where stretches meet, from just behind the eye to past what it can see, the nearest first. None in the first
    // two stretches, nor next to a hard turn, nor in the last stretch before the exit.
    if (BRANCHES > 0.0)
    {
        int seed1 = seed + 16;
        float likely = 0.36 * min(BRANCHES, 2.0);
        int from = int(floor((look.path - 10.0) / STRETCH)) + 1;
        for (int i = from; i <= from + 2; i++)
        {
            if (float(i) < FirstStretch(look) + 1.0 || float(i) > look.cells - 2.0 || (route.turn > 0.0 && (i == fork || i == fork + 1))) continue;
            for (int k = 0; k < 2; k++)
            {
                int knot = 2 * i + k;   // (each its own five slots of the hash)
                if (route.sides >= SIDES || KnotHash(seed1, knot, 210) > likely) continue;
                float wide = KnotHash(seed1, knot, 211);
                float z = float(i) * STRETCH + float(k) * 11.0 + (KnotHash(seed1, knot, 212) - 0.5) * 6.0 - look.path;
                float h = KnotHash(seed1, knot, 213);
                route.sideA[route.sides] = float4(z, KnotHash(seed1, knot, 214) * TAU, 0.30 + 0.42 * wide * wide, 0.05 + 0.09 * h);
                route.sideB[route.sides] = float4((h - 0.5) * 0.07, h < 0.55 ? 7.0 + 9.0 * wide : 0.0, h < 0.275 ? -1.0 : 1.0, 0.0);
                route.sides++;
            }
        }
    }
    int here = int(floor(look.path / STRETCH));
    for (int k = -1; k <= 1; k++)
    {
        bool crossed;
        float3 bar = BridgeIn(here + k, look, crossed);
        float z = (float(here + k) + 0.5) * STRETCH - look.path;
        float2 aside = float2(-bar.y, bar.x) * bar.z * ROUND_BRIDGE;
        route.drift += aside * exp(-z * z / 72.0);
        route.driftSoon += aside * exp(-(z - LOOK_AHEAD) * (z - LOOK_AHEAD) / 72.0);
    }
    if (CITIZEN > 0.5 && BRANCHES > 0.0)
    {
        route.drainFrom = int(floor((look.path - 12.0) / CIT_WIDE / DRAIN_SLOT));
        for (int m = 0; m < DRAINS; m++)
        {
            float4 a, b;
            if (!DrainIn(route.drainFrom + m, seed + 48, look, a, b)) continue;
            route.drainA[m] = a; route.drainB[m] = b;
        }
    }
    return route;
}

// How far the two branches have parted, 0..1, at x past the fork.
float Parted(float x) { return smoothstep(-16.0, 12.0, x); }

// How far into a hard turn the way has swung, 0..1, at x past the fork: sharply in over a couple of seconds, then straightening out
// slowly, so what is felt is the turn in, not the way back. (Never steeper than some 35 degrees: the walk to the wall stays true.)
float Swung(float x) { return 0.62 * smoothstep(-9.0, 5.0, x) + 0.38 * smoothstep(-2.0, 34.0, x); }

// Where the middle of the tunnel the ship is in runs; and of the one that leaves it.
// (KEEP IN STEP: the Citizen style repeats this route's fork maths without the Route struct - CbFork, CbSwing, CbOurWay, CbApart, CbWay
// below, and CalmNose - and the C# route code mirrors it too. A change to OurWay, OtherWay, Swung, Parted or the forks must be made in all of them.)
float2 OurWay(float z, Route route, WormholeLook look)
{
    float2 at = Axis(z, look);
    if (route.forkZ < 9e4 && look.flies < 0.5)
    {
        if (route.turn > 0.0) at += route.forkWay * route.turn * (Swung(z - route.forkZ) - Swung(-route.forkZ));
        else at += route.forkWay * 1.5 * (Parted(z - route.forkZ) - Parted(-route.forkZ));
    }
    return at;
}
float2 OtherWay(float z, Route route, WormholeLook look)
{
    float x = z - route.forkZ;
    if (look.flies > 0.5) return Axis(z, look) - route.forkWay * (3.8 * Parted(x) + 0.10 * max(x, 0.0));   // ours runs on as it was
    // At a hard turn the old way runs on straight, drifting a little away, and is left behind.
    if (route.turn > 0.0) return Axis(z, look) - route.forkWay * (route.turn * Swung(-route.forkZ) + 1.2 * Parted(x) + 0.06 * max(x, 0.0));
    return Axis(z, look) - route.forkWay * (2.3 * Parted(x) + 0.10 * max(x, 0.0) + 1.5 * Parted(-route.forkZ));
}

// Citizen: 1 where the ship sways and leans of itself (the server's ShipsSway): then the view is steered as in Classic (Steer), not calmly.
#ifndef SWAYS
#define SWAYS 0.0
#endif
// Whether the view is steered calmly: in Citizen, round a ship held steady.
bool Calmly(WormholeLook look) { return CITIZEN > 0.5 && SWAYS < 0.5 && look.flies < 0.5; }

// Where the ship's nose points then. It comes round to a fork's way as that leads over four seconds and more, from
// a little behind to well ahead (two such stretches put together, so it comes round softly), which makes a hard turn one long swing of some 15
// degrees; and only a little to the small bends: they come every few seconds, and going after them was rocking. The hand on the stick is light and
// slow, in the dark passage a little less so. (Only what is Classic's near the ends is seen this way; further in the Citizen tunnel is flown as its own way
// goes, and leans as that does: CbFlyRound. The game turns nothing of it: Game/Client/RideView.cs Tilting.)
float2 CalmNose(Route route, WormholeLook look)
{
    // (How far over the fork has the way at those four places, as in OurWay. Not asked of that: every pixel of Classic would pay for its bends as well.)
    float4 x = float4(26.0, -2.0, 18.0, -6.0) - route.forkZ;
    float4 over = route.turn > 0.0 ? route.turn * float4(Swung(x.x), Swung(x.y), Swung(x.z), Swung(x.w))
                                   : 1.5 * float4(Parted(x.x), Parted(x.y), Parted(x.z), Parted(x.w));
    float2 fork = route.forkWay * ((over.x - over.y) / 28.0 + (over.z - over.w) / 24.0);
    float t = look.time * lerp(0.33, 0.60, STORM);
    float2 hand = float2(sin(t * 0.83) + 0.6 * sin(t * 1.37 + 1.0), sin(t * 0.71 + 2.0) + 0.5 * sin(t * 1.53));
    return fork * 0.475 + Axis(LOOK_AHEAD, look) * lerp(0.28, 0.50, STORM) / LOOK_AHEAD + look.bend * lerp(0.0035, 0.0070, STORM) * hand;
}

// Flies the ship, as it looks from aboard. The ship itself never turns: the tunnel is turned round it instead. It looks to
// where the way leads a moment ahead (the bend, the branch, over or under a bridge), brings its nose round to it, leans into
// the turn and levels out of it, with the small corrections of a hand on the stick. Near a mouth it flies dead straight.
void Steer(inout float3 origin, inout float3 ray, Route route, WormholeLook look)
{
    if (look.flies > 0.5) return;   // the ship itself turns, leans and goes aside, and the view with it
    float2 nose;
    float lean = 0.0;
    if (Calmly(look))
    {
        nose = CalmNose(route, look);
        route.drift = float2(0.0, 0.0);   // (it goes over or under no bridge: they stand clear of its way, TunnelTo)
    }
    else
    {
        float2 way = OurWay(LOOK_AHEAD, route, look) * 0.95 + (route.driftSoon - route.drift) * 2.4;
        float t = look.time;
        nose = way / LOOK_AHEAD + look.bend * 0.010 * float2(sin(t * 0.83) + 0.6 * sin(t * 1.37 + 1.0), sin(t * 0.71 + 2.0) + 0.5 * sin(t * 1.53));
        lean = look.bend * 0.022 * (sin(t * 0.59 + 0.7) + 0.5 * sin(t * 1.13)) + nose.x * 2.3 + (route.driftSoon.x - route.drift.x) * 0.25;
        float most = 0.42;                                                           // never past some 24 degrees
        if (route.turn > 0.0) most += 0.36 * smoothstep(0.10, 0.40, length(nose));  // banked hard into a hard turn: some 45
        lean = most * lean / sqrt(most * most + lean * lean);
    }
    // Lean, then nose round: what is straight ahead on screen is where the ship is headed.
    ray.xy = Turn(ray.xy, -lean);
    origin.xy = Turn(origin.xy, -lean);
    float yaw = nose.x, pitch = nose.y;
    ray.xz = float2(ray.x * cos(yaw) + ray.z * sin(yaw), ray.z * cos(yaw) - ray.x * sin(yaw));
    ray.yz = float2(ray.y * cos(pitch) + ray.z * sin(pitch), ray.z * cos(pitch) - ray.y * sin(pitch));
    // (An eye behind the ship swings out only a little as it turns, so it stays inside the tunnel.)
    origin.xy += route.drift + nose * origin.z * 0.35;
}

// How far out a point is, in the tunnel's own width there: from the middle of whichever branch is nearer. q: which way out;
// seam: 1 on the ridge where the two branches meet. q0: the point off the middle of our own way.
float TubeR(float3 p, WormholeLook look, Route route, float backZ, float frontZ, out float2 q, out float seam, out float2 q0)
{
    q = p.xy - OurWay(p.z, route, look);
    q0 = q;
    seam = 0.0;
    float r = length(q);
    if (p.z - route.forkZ > -15.0)
    {
        float2 other = p.xy - OtherWay(p.z, route, look);
        float rOther = length(other), apart = r - rOther;
        seam = exp(-apart * apart / 0.40) * smoothstep(-6.0, 3.0, p.z - route.forkZ);
        q = lerp(q, other, smoothstep(-1.1, 1.1, apart));       // from one to the other without a crease
        // The two melt together where they meet, so what is left between them is a rounded web, never a blade. (The more the
        // further apart they are: while they are still one tunnel it keeps its width.)
        float soft = 1.7 * smoothstep(0.4, 3.0, 3.8 * Parted(p.z - route.forkZ));
        float meet = max(soft - abs(apart), 0.0) / max(soft, 1e-3);
        r = min(r, rOther) - meet * meet * soft * 0.25;
    }
    float neck = Neck(min(p.z - backZ, frontZ - p.z));
    q /= neck;
    return r / neck;
}

// The larger of two, rounded where they meet (k: how far round).
float SmoothMax(float a, float b, float k)
{
    float h = max(k - abs(a - b), 0.0) / k;
    return max(a, b) + h * h * k * 0.25;
}

// How much room a side branch (Route.sideA, sideB) leaves round a point, in radii, above 0 inside it; q0: the point off the middle of
// our way. It leaves from inside the wall, a tube as wide as A.z of the tunnel's own, winding round (B.x) as it curves away
// outwards (A.w), ever steeper, into the warped space beyond; and may fork again B.y along, the second curling off to one side
// (B.z). qOut: which way out of whichever of the two is nearer, in its own width.
float SideOpen(float3 p, float2 q0, float4 A, float4 B, out float2 qOut)
{
    qOut = q0;
    float x = p.z - A.x;
    if (x < -2.0 * A.z || x > SIDE_LEN) return -9.0;
    float along = max(x, 0.0);
    float out1 = TUNNEL_WALL - 0.55 * A.z * TUNNEL_WALL + A.w * along * along / (1.0 + 0.22 * along);
    float wide = A.z * TUNNEL_WALL, forked = B.y > 0.0 ? 0.11 * max(x - B.y, 0.0) * max(x - B.y, 0.0) / (1.0 + 0.18 * max(x - B.y, 0.0)) : 0.0;
    if (abs(length(q0) - out1) > wide + forked + 0.6) return -9.0;   // (nowhere near: the ring it winds round is further than that)
    float round1 = A.y + B.x * along;
    float2 dir = float2(cos(round1), sin(round1));
    float2 d = q0 - dir * out1;
    float open = wide - length(float2(length(d), min(x, 0.0)));   // (a rounded end where it begins)
    qOut = d / A.z;
    if (B.y > 0.0 && x > B.y - 2.0)
    {
        float y = max(x - B.y, 0.0);
        float2 aside = normalize(float2(-dir.y, dir.x) * B.z + dir * 0.6);
        float2 d2 = d - aside * forked;
        float open2 = 0.68 * wide - length(d2);
        float w = smoothstep(-0.10, 0.10, open2 - open);
        qOut = lerp(qOut, d2 / (0.68 * A.z), w);
        open = SmoothMax(open, open2, 0.12 * wide);
    }
    return open;
}

// TubeR with the side branches (BRANCHES): how far out a point is, in the width of whatever it is in, and how much room is left
// round it, in radii. side: how much it is in a side branch rather than in the tunnel, and deep how far into that, past the wall,
// 0..1, for its light. seam also says where a branch's mouth meets the wall: its lip. Without the web it is TubeR exactly.
float TubeWeb(float3 p, WormholeLook look, Route route, float backZ, float frontZ, out float2 q, out float seam, out float open, out float side, out float deep)
{
    float2 q0;
    float R = TubeR(p, look, route, backZ, frontZ, q, seam, q0);
    open = TUNNEL_WALL - R;
    side = 0.0; deep = 0.0;
    if (BRANCHES <= 0.0 || route.sides == 0 || R < 0.55) return R;   // (the middle is the tunnel's own)
    float width = 1.0, own = open;
    for (int k = 0; k < SIDES; k++)
    {
        if (k >= route.sides) break;
        float2 qb;
        float ob = SideOpen(p, q0, route.sideA[k], route.sideB[k], qb);
        if (ob < -0.5) continue;
        float w = smoothstep(-0.12, 0.12, ob - open), lipWidth = 0.09 * route.sideA[k].z;
        seam = max(seam, exp(-(ob - own) * (ob - own) / (lipWidth * lipWidth)) * smoothstep(0.45, 0.0, own));
        open = SmoothMax(open, ob, 0.30 * route.sideA[k].z);   // its edge rounded into the wall
        q = lerp(q, qb, w);
        width = lerp(width, route.sideA[k].z, w);
        side = max(side, w);
        deep = max(deep, w * smoothstep(TUNNEL_WALL, TUNNEL_WALL + 1.0, R) * smoothstep(3.0, 24.0, p.z - route.sideA[k].x));
    }
    return TUNNEL_WALL - open / width;
}

// How far a point is from the bridge in its stretch (never more than it really is). Struts drawn out of the walls: broad and
// webbed where they leave them, thin in the middle, leaning a little along the tunnel. beside: how much further aside than else they stand.
float Bridges(float3 p, WormholeLook look, Route route, float beside)
{
    float along1 = p.z + look.path;
    int i = int(floor(along1 / STRETCH));
    bool crossed;
    float3 bar = BridgeIn(i, look, crossed);
    if (bar.z == 0.0) return 4.0;
    float dz = along1 - (float(i) + 0.5) * STRETCH;
    bool second = crossed && dz > 2.1;
    if (second) dz -= 4.2;
    if (abs(dz) > 3.4) return abs(dz) - 2.2;
    float2 q = p.xy - OurWay(p.z, route, look);
    float2 across = second ? Turn(bar.xy, 0.52) : bar.xy;
    float along = dot(q, across), up = dot(q, float2(-across.y, across.x));
    float out1 = min(abs(along) / TUNNEL_WALL, 1.15);
    up += bar.z * (0.32 + beside - 0.20 * out1 * out1);                     // it bows away from the ship
    dz += (second ? -0.40 : 0.45) * along;
    float thick = 0.115 + 0.46 * out1 * out1 * out1 * out1;
    return (length(float2(up, dz * 0.62)) - thick) * 0.80;
}

// The sky seen through the wall at a spot: u which way round, z how far along (both measured as if the tunnel were straight,
// so the sky bends with it), flow the same z carried along with the clouds.
// A sky has no distance, so it can't go past of itself. Instead it is drawn outwards from the way ahead, over the sides and
// in behind, evenly, the way things pass when you move; as one picture has been pulled far enough a fresh one has faded in
// under it, so it never ends. Squeezing it evenly in every direction keeps stars stars, not smears.
float3 WarpedSky(float2 u, float z, float flow, float t, float lean, WormholeLook look)
{
    // Space itself is uneven here: long smooth swells wind down the tunnel with rings of it between them, and the sky sways,
    // stretches and bunches as they pass. Smooth, so a star is carried about whole and never torn.
    float around = atan2(u.y, u.x);
    float s1 = sin(flow * 0.31 + around + look.time * 0.11), c2 = cos(flow * 0.47 - 2.0 * around + 1.3);
    float s3 = sin(flow * 0.73 + 3.0 * around + 0.6 - look.time * 0.17), ring = sin(flow * 1.15 + 1.2 * s1 + 0.8 * c2);
    float ahead = log(max(length(float2(1.0, z / TUNNEL_WALL)) - z / TUNNEL_WALL, 1e-4));  // ln tan(half the angle off the way ahead)
    ahead += 0.17 * s1 + 0.12 * c2 + 0.055 * s3 + 0.060 * ring + 0.10 * lean;
    float round1 = around + 0.20 * c2 + 0.14 * s1 - 0.060 * s3;

    float3 sky = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float phase = look.time / SKY_PERIOD + 0.5 * float(k);
        float turn = floor(phase), part = phase - turn;
        float pulled = (part - 0.5) * SKY_PERIOD * SKY_RATE;
        float a = ahead - pulled;
        float spin = round1 + 0.34 * a + turn * 2.4 + float(k) * 1.1;             // wound into a slow spiral
        float seen = sin(2.0 * atan(exp(clamp(ahead, -9.0, 9.0))));
        // A little drawn out along the way it moves, as the eye would see it.
        float3 sum = float3(0.0, 0.0, 0.0);
        for (int i = 0; i < 5; i++)
        {
            float off = 2.0 * atan(exp(clamp(a + (float(i) - 2.0) * 0.0019, -9.0, 9.0)));
            float s = sin(off);
            float lod = clamp(1.75 + log2(max(s, 1e-3) / max(seen, 1e-3)), 0.0, 8.0);
            sum += SkyAlong(float3(cos(spin) * s, sin(spin) * s, cos(off)), lod) * (i == 2 ? 0.36 : 0.16);
        }
        sky += sum * (1.0 - abs(part * 2.0 - 1.0));
    }
    // Racing through it: what is ahead is brighter and bluer, what falls behind redder and dimmer.
    float to = clamp(-ahead * 0.5, -1.0, 1.0);
    return sky * lerp(float3(1.0, 1.0, 1.0), to > 0.0 ? float3(0.95, 1.12, 1.40) : float3(1.10, 0.86, 0.74), abs(to)) * (1.0 + 0.35 * to);
}

// A few stars caught in the outermost layer, drawn out by the speed: thin and faint, along lanes that wind with the clouds.
float3 WallStars(float2 u, float flow, float t)
{
    const float lanes = 110.0;
    float a = (atan2(u.y, u.x) / TAU + 0.5) * lanes;
    float lane = floor(a);
    float along = flow * 0.12 + Hash(float2(lane, 1.3)) * 31.0;
    float2 cell = float2(lane, floor(along));
    float pick = Hash(cell);
    if (pick < 0.80) return float3(0.0, 0.0, 0.0);
    float f = frac(along) - 0.06;
    float size = (pick - 0.80) / 0.20;
    float len = lerp(0.06, 0.40, size * Hash(cell + 5.1));
    float tail = smoothstep(0.0, 0.012, f) * pow(saturate(1.0 - f / len), 2.2);
    // Across: never thinner than a pixel; what would be is dimmed instead, so far streaks don't shimmer.
    float off = (frac(a) - 0.5 - (Hash(cell + 2.9) - 0.5) * 0.6) * TAU * TUNNEL_WALL / lanes;
    float wide = 0.0020 + 0.0016 * size, seen = max(wide, t * 0.0011);
    return lerp(float3(0.55, 0.75, 1.0), float3(0.95, 0.97, 1.0), Hash(cell + 8.3)) * tail * exp(-off * off / (seen * seen)) * wide / seen * (0.25 + 1.5 * size * size);
}

// ===== Citizen: a tunnel of its own design (TunnelStyle) =====
// A massive space to fly through, after the operator's reference picture: a chain of great chambers joined by necks, their walls
// a warped sponge of round windows into further voids, lit from within; mega bridges, pills, rolled lips, the sky as the stuff of
// the walls, wind clouds, and thin far lightning (striking the ship only in the dark passage). Built on the offline bench (Dec 2026).
// room > 0 is open space, in real radii (1 = the mouth's radius; a ship is some 0.8 across). Everything hangs on the trip
// coordinate w = p.z + look.path and on the way (OurWay), so every passenger sees the same world and nothing pops.
// The sponge behind each chamber's wall is a foam of two Schwarz P lattices (round voids joined by narrow necks), turned against
// each other: cut by the chamber's wall its voids are round windows into bowls, each narrowing to a throat into the next void.
// Besides CloudNoise and SkyAlong it asks its host for  float3 FarSkyLight(float3 way, float3 dx, float3 dy)  (the game's skybox, sampled as
// finely as dx, dy say) and for ddx/ddy. A host may define, each for speed alone:
//   HOST_PIXEL       float2 HostPixel(): the cosine of how far off the middle of the view this pixel looks, and how much of the view's plane, one
//                    off, it spans (else found from the ray's derivatives, and held all through the march)
//   HOST_SKY_MEAN    how bright the whole sky is on average (else read here from its six faces)
//   HOST_QUAD        the four pixels of a quad read one another: float4 QuadSum(float4), int QuadMine (WormholePixel.hlsl); and [loop] is known
#define CB_L       30.0    // one chamber per STRETCH: necks at w = i * CB_L
#define CB_CORR    2.4     // the clear way round our path (and the other one at a fork), carved last
#define CB_REACH   100.0   // how far a line of sight is followed
#define CB_STEPS   160
#define CB_OFADE   90.0    // the branch not taken at a fork: how far past the fork its chain of chambers starts to close (fixed on the trip)
#define CB_OEND    130.0   // and where it has closed
#define CB_PERIOD  8.5     // the gyroid sponge (CB_LAT 0)
#ifndef CB_SHELL
#define CB_SHELL   5.5     // how deep the sponge reaches behind a chamber's wall: closed beyond, so never endless lace
#endif
#ifndef CB_LAT
#define CB_LAT 1           // 0: the gyroid sponge; 1: the P foam
#endif
#ifndef CB_PA
#define CB_PA 6.2          // the big voids' lattice (voids some 4.5 u across)
#endif
#ifndef CB_PB
#define CB_PB 4.4          // the second lattice, turned (voids some 3 u across)
#endif
#ifndef CB_PISO
#define CB_PISO 0.45       // the foam's level at the wall (its necks open below 1)
#endif
#ifndef CB_BISO
#define CB_BISO 0.25       // the second lattice's level above the first's (smaller voids)
#endif
#ifndef CB_PK
#define CB_PK 0.45         // how softly the two lattices' voids merge (pills where they overlap)
#endif
#ifndef CB_PRISE
#define CB_PRISE 0.25       // the foam's level rises with depth at this share of the sponge's rate (bowls close behind)
#endif
#ifndef CB_NECKCLOSE
#define CB_NECKCLOSE 0.35  // how much the lattice closes on the end wall right round a neck
#endif
#ifndef CB_ISO0
#define CB_ISO0 0.28       // the gyroid's level at the wall (the foam's level drifts with it, doubled)
#endif
#ifndef CB_K
#define CB_K 1.1           // how far round the chamber wall rolls into a window (lip radius)
#endif
#ifndef CB_PG
#define CB_PG 12.0         // the giants' lattice: one great egg or pill in so many of its cells
#endif
#ifndef CB_GIANT
#define CB_GIANT 0.55      // the share of its cells holding one (+0.03 a density step)
#endif
#ifndef CB_SKIN
#define CB_SKIN 0.4       // how far the sponge closes just behind the chamber's wall (a continuous skin, real windows)
#endif
#ifndef CB_GHOST
#define CB_GHOST 0.42      // the share of chambers with a further cavern beside them (+0.04 a density step)
#endif
#ifndef CB_RING
#define CB_RING 0.6       // how much the end wall closes round each neck (its rolled lip ring)
#endif
#ifndef CB_RINGW
#define CB_RINGW 1.2       // and how wide that ring is beyond the neck's radius
#endif
#ifndef CB_STEPK
#define CB_STEPK 1.28      // the march's step, as a share of the room (the warps and noise bend the field a little)
#endif
#ifndef CB_OL
#define CB_OL 0.6          // the chance of a second exit (O_L) beside a neck (+0.06 a density step)
#endif
#ifndef CB_SKIND
#define CB_SKIND 1.6       // how deep that skin reaches
#endif
#ifndef CB_MEGA
#define CB_MEGA 0.12       // the share of chambers with a mega bridge (+0.07 a density step)
#endif
#ifndef CB_WANDER
#define CB_WANDER 0.14     // how much the sponge's openness wanders over the walls (broad bands, giants)
#endif
#ifndef CB_OMEGA
#define CB_OMEGA 1.2        // how much further than the safe share of the room a step may go while the room falls slowly (over-relaxation)
#endif
#ifndef CB_RELAX
#define CB_RELAX 0.03      // how much coarser a hit a ray takes per step it has taken (grazing rays)
#endif
#ifndef CB_SHA
#define CB_SHA 0.06       // the share of the big voids' necks holding a lamp (+0.03 a density step)
#endif
#ifndef CB_SHB
#define CB_SHB 0.40       // and of the smaller voids' (+0.06 a density step)
#endif
#ifndef CB_FILL
#define CB_FILL 0.9        // a lamp's soft fill of its bowl
#endif
#ifndef CB_SILK
#define CB_SILK 0.6        // how much brighter the silk's fibres are than the membrane they lie in
#endif
#ifndef CB_NECKL
#define CB_NECKL 0.2      // how much of the necks' light pours onto the walls round them
#endif
#ifndef CB_FALL
#define CB_FALL 0.9        // how fast a lamp's hot light falls off (per unit)
#endif
#ifndef CB_LOFF
#define CB_LOFF 0.10       // how far into one of its two voids a lamp stands from their neck (in cells)
#endif
#ifndef CB_SPILL
#define CB_SPILL 0.5      // how much of the heart's light spills out of its neck onto the end wall round it
#endif
#ifndef CB_OLZ
#define CB_OLZ 10.0        // how far along the way the second exit's egg reaches (it must open into both chambers)
#endif
#ifndef CB_SKINE
#define CB_SKINE 0.10      // the skin: how brightly the sky glows in the walls, as if they were made of space (x the membrane's colour)
#endif
#ifndef CB_SKINL
#define CB_SKINL 0.20      // and how much brighter where light falls on it (x the light there)
#endif
#ifndef CB_SKIN0
#define CB_SKIN0 0.90      // the skin's black: the share of the sky's mean below which it shows nothing
#endif
#ifndef CB_SKINC
#define CB_SKINC 2.2       // and its contrast above that
#endif
#ifndef CB_STARR
#define CB_STARR 0.10      // the skin's stars: how far their sky turns a unit along the wall (the sky laid larger, its stars small points)
#endif
#ifndef CB_STAR0
#define CB_STAR0 1.0       // the stars' share: only what stands this far above the sky round them (its stars)
#endif
#ifndef CB_STARK
#define CB_STARK 0.18      // and how brightly they shine in the wall (few and small: a faint point each)
#endif
#ifndef CB_SKINM
#define CB_SKINM 0.80      // and how much it shades the light the walls take (its clouds and voids in the lit membrane)
#endif
#ifndef CB_SKINF
#define CB_SKINF 0.30      // the size of the currents it is carried by (per unit: some 8 units across, drawn out along the chamber)
#endif
#ifndef CB_SKINN
#define CB_SKINN 0.45      // how much the skin turns with the wall (its normal) besides being carried by the currents
#endif
#ifndef CB_SKINW
#define CB_SKINW 0.5       // how strongly the skin's clouds are drawn along the silk's fibres (round the windows, along the stems)
#endif
#ifndef CB_SKINV
#define CB_SKINV 0.9       // and how fast they run along the chamber (units a second, on Citizen's clock)
#endif
#ifndef CB_SKINR
#define CB_SKINR 3.5       // and how fast round the currents (units a second where they are strong)
#endif
#ifndef CB_SKINA
#define CB_SKINA 0.48      // how strongly the finer currents curl it (more: marble)
#endif
#ifndef CB_SKINT
#define CB_SKINT 7.0       // how long each of the skin's two layers flows before it starts over, unseen (seconds)
#endif
#ifndef CB_GLOSS
#define CB_GLOSS 0.10      // the sky reflected in the walls, glassy at a slant (x Fresnel)
#endif
#ifndef CB_BREATH
#define CB_BREATH 0.60     // how far the windows open and close, at most (u; CbPulse)
#endif
#ifndef CB_OLCLOSE
#define CB_OLCLOSE 1.4     // how firmly the sponge closes round the second exit (its walls a clean membrane)
#endif
#ifndef CB_FLOOR
#define CB_FLOOR 0.015     // the membrane's floor (never black)
#endif
#ifndef CB_AMB
#define CB_AMB 0.024       // and the ambient light it takes from the glowing space round it
#endif
#ifndef CB_DEBUG
#define CB_DEBUG 0         // 1: numbers for the probe (t, steps, incidence); 2: false-colour depth; 3: clay (shapes); 4: hearts
#endif
#ifndef CB_KW
#define CB_KW 90.0         // a well's lamp: its light on the walls round it (x the light colour, / distance squared)
#endif
#ifndef CB_WINDX
#define CB_WINDX 1.3         // (debug: how strong the wind clouds are)
#endif
#ifndef CB_MEET
#define CB_MEET 1.0        // how exactly the walls are met: the march stops within this many times a pixel or so of them (three steps on from there follow)
#endif
#ifndef CB_COARSE
#define CB_COARSE 1.6      // how much less exactly the walls are met at the least detail
#endif
#ifndef CB_KCORE
#define CB_KCORE 40.0      // and its core seen directly
#endif

// 0..1 from integer cells: bit-exact on every GPU, so all aboard see the same world.
float CbHash(int a, int b, int c, int slot)
{
    uint h = uint(a) * 73856093u ^ uint(b) * 19349663u ^ uint(c) * 83492791u ^ uint(slot) * 2654435761u;
    h = (h ^ (h >> 16u)) * 2246822519u;
    h = (h ^ (h >> 13u)) * 3266489917u;
    h = h ^ (h >> 16u);
    return float(h >> 8u) / 16777216.0;
}

// Three such numbers from one hash (its bits in three tens).
float3 CbHash3(int a, int b, int c, int slot)
{
    uint h = uint(a) * 73856093u ^ uint(b) * 19349663u ^ uint(c) * 83492791u ^ uint(slot) * 2654435761u;
    h = (h ^ (h >> 16u)) * 2246822519u;
    h = (h ^ (h >> 13u)) * 3266489917u;
    h = h ^ (h >> 16u);
    return float3(float(h & 1023u), float((h >> 10u) & 1023u), float((h >> 20u) & 1023u)) / 1023.0;
}
// Three smooth noises at once, about -0.4 to 0.4, for one read of the noise (a host that has one texture of several: HOST_CLOUD3); their swells some 0.1 across.
#ifdef HOST_CLOUD3
float3 CbSwirl(float3 p) { return (CloudNoise3(p) - 0.70) * float3(1.35, 1.35, 2.3); }
#else
float3 CbSwirl(float3 p) { return (float3(CloudNoise(p), CloudNoise(p.yzx + 0.37), CloudNoise(p.zxy + 0.71)) - 0.70) * 1.35; }
#endif

// ---- The skin: the sky as the stuff of the megastructure ----
// The walls stand still; what lives is what lies on them. The game's sky is read along ways out of the wall that slow currents bend and fold into swirls, and
// the whole of it runs: on along the chamber, the same everywhere (which stretches nothing), and round and round with the currents, along the wall. A flow
// that bends would draw the picture out for ever, so it is laid on twice, each only for a while (CB_SKINT s) and half of that apart, each gone from sight
// where it starts over: so it flows on without a jump, and never comes back to where it was.
struct CbSkin
{
    float3 v0, v1;     // the ways to read the sky along, of the two
    float l0, l1;      // and 1 / their lengths before they were made directions (where that is short, the way turns fast: a wider footprint)
    float part;        // how much of the second
    float3 swirl;      // the finer currents as they stand now (what the gloss ripples with)
    float3 slow;       // and the broad ones, which stand still
};
CbSkin CbSkinOf(float3 q, float3 n, float3 bend, float tc)
{
    CbSkin s;
    s.slow = CbSwirl(float3(q.xy, q.z * 0.4) * (0.1 * CB_SKINF));
    // (round the currents' own middles, along the wall)
    float3 run = cross(n, s.slow) * CB_SKINR, on = float3(q.xy, q.z - tc * CB_SKINV);
    float age = tc / CB_SKINT + s.slow.z * 1.5, a0 = frac(age), a1 = frac(age + 0.5);
    s.part = abs(1.0 - 2.0 * a0);
    float3 k = float3(1.0, 1.0, 0.35) * (0.078 * CB_SKINF);
    float3 w0 = CbSwirl((on - run * ((a0 - 0.5) * CB_SKINT)) * k + s.slow * 0.12), w1 = CbSwirl((on - run * ((a1 - 0.5) * CB_SKINT)) * k + s.slow * 0.12);
    s.swirl = lerp(w0, w1, s.part);
    float3 base = n * CB_SKINN + s.slow * 1.6 + bend;
    s.v0 = base + w0 * CB_SKINA; s.v1 = base + w1 * CB_SKINA;
    s.l0 = 1.0 / sqrt(max(dot(s.v0, s.v0), 0.04)); s.l1 = 1.0 / sqrt(max(dot(s.v1, s.v1), 0.04));
    s.v0 *= s.l0; s.v1 *= s.l1;
    return s;
}
// A sky of its own, for a world that hides the game's: nebulae and a few stars, in the skin's measure (1: as bright as the sky on the
// whole). fp: how far the way turns across a pixel (the stars widen and dim with it, keeping their light, as a mip would).
float CbOwnStars(float3 v, float fp)
{
    float3 g = v * 70.0, cell = floor(g), o = g - cell - 0.5;
    o -= v * dot(o, v);
    float h = CbHash(int(cell.x), int(cell.y), int(cell.z), 77);
    float s2 = 0.009, f2 = fp * fp * 1225.0;
    return h > 0.986 ? 22.0 * (0.4 + 0.6 * (h - 0.986) / 0.014) * exp(-0.5 * dot(o, o) / (s2 + f2)) * s2 / (s2 + f2) : 0.0;
}
float CbSpaceOwn(float3 v, float fp)
{
    float n1 = Cloud(v * 0.9 + float3(0.31, 0.12, 0.74)), n2 = Cloud(v * 2.4 + float3(0.63, 0.27, 0.41));
    return 0.30 + 2.4 * n1 * n1 * (0.5 + n2) + CbOwnStars(v, fp);
}
// The sky's light along v, relative to the sky's own mean (inv: 1 / that mean). dx, dy: how far v turns across a pixel, so the game reads
// its skybox as finely as that (no star sparkles or crawls).
#ifdef HOST_SKY_SOFT
#define CB_SKYREAD FarSkySoft
#else
#define CB_SKYREAD FarSkyLight
#endif
float CbSkyRel(float3 v, float3 dx, float3 dy, float inv) { return dot(CB_SKYREAD(v, dx, dy), float3(0.25, 0.45, 0.30)) * inv; }
// What stands out of the sky round v (its stars, not the broad glow round them); the skin's own stars where the world hides its sky.
float CbStarRel(float3 v, float3 dx, float3 dy, float inv)
{
    float r;
    if (inv > 0.0) r = CbSkyRel(v, dx, dy, inv) - 1.1 * CbSkyRel(v, float3(0.05, 0.05, 0.05), float3(0.05, -0.05, 0.0), inv);
    else r = CbOwnStars(v, max(length(dx), length(dy)));
    return r;
}
// The skin's stars: the sky laid on the walls as on three sheets across the structure's three axes (each wall reads the sheets it faces,
// weighed by how squarely), each sheet's sky turning CB_STARR radians a unit along it, the same every way, so its stars stay round; carried
// along the chamber by the current (and turning slowly on the end walls). Only what stands out of the sky round it (stars, not the broad
// glow the clouds have already), in the skin's measure. fw: the wall's length a pixel's ray spans there (per radian of the ray).
float CbSkinStars(float3 qm, float3 n, float tc, float3 rdx, float3 rdy, float fw, float inv, float dither)
{
    float k = CB_STARR, z = (qm.z - tc * CB_SKINV) * k;
    float3 wn = n * n;
    wn *= wn; wn *= wn;
    wn /= wn.x + wn.y + wn.z;
    float3 dx = rdx * (fw * k), dy = rdy * (fw * k);
    float a = qm.x * k, b = qm.y * k, st = 0.0;
    for (int pl = 0; pl < 3 - int(dither * 0.5); pl++)   // (one sheet at a time, a loop kept a loop: few registers)
    {
        float wp = pl == 0 ? wn.x : (pl == 1 ? wn.y : wn.z);
        if (wp <= 0.08) continue;
        float2 tw = Turn(float2(a, b), tc * 0.05);
        float3 v = pl == 0 ? float3(sin(b), cos(b) * cos(z), cos(b) * sin(z))
                 : (pl == 1 ? float3(cos(a) * sin(z + 2.1), sin(a), cos(a) * cos(z + 2.1)) : normalize(float3(0.6 + tw.x, -0.5 + tw.y, 0.62)));
        st += wp * CbStarRel(v, dx, dy, inv);
    }
    return st;
}

// Forks stand at stretches 2 + 6n (PlanRoute). Whether a slot is next to one is fixed by the trip alone, so nothing by a fork ever comes or
// goes as the route turns from one fork to the next. A neck is by one when both slots it joins are (the two in the fork's own stretch).
int CbForkOf(int s) { return 2 + 6 * int(floor((float(s) - 2.0) / 6.0 + 0.5)); }
bool CbForkNear(int s, WormholeLook look)
{
    int f = CbForkOf(s);
    return look.path >= 0.0 && float(f) >= FirstStretch(look) && float(f) < look.cells && abs(s - f) <= 1;
}
bool CbNeckNearFork(int j, WormholeLook look) { return CbForkNear(j - 1, look) && CbForkNear(j, look); }
// The route knows only the nearest fork and turns to the next halfway between them, so the way (and the branch not taken) beyond the next fork
// or behind the last would change in a frame. So the chain is drawn with one more fork than the route has: the one behind while the route's
// own is still near, the one ahead after that (whichever is not drawn is out of sight). A fork as Route has it: (forkZ, forkWay, turn), set
// up as PlanRoute sets up its own, and its terms of the ways as OurWay and OtherWay have them (keep all three in step).
float4 CbFork(int f, WormholeLook look)
{
    if (look.path < 0.0 || float(f) < FirstStretch(look) || float(f) >= look.cells) return float4(1e5, 0.0, 1.0, 0.0);
    int seed = int(look.routeSeed + 0.5);
    float side = KnotHash(seed, f, 201) < 0.5 ? -1.0 : 1.0;
    float angle = 3.14159 + side * (0.25 + 0.75 * KnotHash(seed, f, 202)), turn = 0.0;
    if (BRANCHES > 0.0 && look.flies < 0.5 && float(f + TURN_CLEAR) <= look.cells)
    {
        turn = TURN_SWING * saturate(BRANCHES);
        angle = side * (1.5708 + (KnotHash(seed, f, 204) - 0.5) * 1.1);
    }
    return float4((float(f) + 0.5) * STRETCH - look.path, sin(angle), cos(angle), turn);
}
float4 CbOtherFork(WormholeLook look)
{
    int f = 2 + 6 * int(floor((look.path / STRETCH - 2.5) / 6.0 + 0.5));   // (the route's own, as PlanRoute picks it)
    return CbFork((float(f) + 0.5) * STRETCH - look.path > -60.0 ? f - 6 : f + 6, look);
}
// How far a fork has swung our way aside at z (OurWay's own term), and where the other way's middle is off ours at x past it (fixed on the trip).
float2 CbSwing(float z, float4 F, WormholeLook look)
{
    if (F.x > 9e4 || look.flies > 0.5) return float2(0.0, 0.0);
    return F.yz * (F.w > 0.0 ? F.w * (Swung(z - F.x) - Swung(-F.x)) : 1.5 * (Parted(z - F.x) - Parted(-F.x)));
}
// OurWay with the route's own fork as a float4 (forkZ, forkWay, turn), the same sums in the same order (keep in step with OurWay): so the
// per-step room asks no Route of its own.
float2 CbOurWay(float z, float4 F, WormholeLook look)
{
    float2 at = Axis(z, look);
    if (F.x < 9e4 && look.flies < 0.5)
    {
        if (F.w > 0.0) at += F.yz * F.w * (Swung(z - F.x) - Swung(-F.x));
        else at += F.yz * 1.5 * (Parted(z - F.x) - Parted(-F.x));
    }
    return at;
}
float2 CbApart(float x, float4 F) { return -F.yz * (F.w > 0.0 ? F.w * Swung(x) + 1.2 * Parted(x) + 0.06 * max(x, 0.0) : 3.8 * Parted(x) + 0.10 * max(x, 0.0)); }
// The way the chain is drawn round: the route's, with the other fork's swing (none of it near the eye).
float2 CbWay(float z, float4 F0, float4 fo, WormholeLook look) { return CbOurWay(z, F0, look) + CbSwing(z, fo, look); }
// Citizen's clock: the trip's own (how far along, at the walls' speed), the same for everyone aboard and never starting over in a trip (the
// engine's time is each player's own and wraps every hour); the engine's where no trip is told. (+40 s: as the bench's clock, where the look was
// judged.)
float CbClock(WormholeLook look) { return look.path >= 0.0 ? look.path / TUNNEL_FLOW + 40.0 : look.time; }
// How much of a light at z (from the eye) is left near the tunnel's ends: none past an end, nor in the last chamber before it, where the chain
// gives way to Classic's tube (so nothing burns in an opening). Taken in as an end comes into view, so no light changes in a frame then.
float CbEndFade(float z, float backZ, float frontZ)
{
#ifdef TUNNEL_FAR
    return 1.0;
#else
    return lerp(1.0, smoothstep(12.0, 26.0, frontZ - z), 1.0 - smoothstep(90.0, 102.0, frontZ))
         * lerp(1.0, smoothstep(12.0, 26.0, z - backZ), smoothstep(-102.0, -90.0, backZ));
#endif
}
// ---- What moves ----
// The structure itself stands still: nothing in its shape knows the time, so it can be worked out once and for all. What lives is its surface (CbSkin) and,
// now and then, its windows: a slow swell runs through the sponge on Citizen's clock (the trip's: all aboard see the same), and where it comes up strongly
// a few openings widen while others close, as in a lava lamp; most of the time any one of them rests. Two sines a step of the march.
float CbPulse(float3 q, float tc)
{
    float s = sin(dot(q, float3(0.31, 0.23, 0.27)) + tc * 0.30) * sin(dot(q, float3(-0.21, 0.30, 0.19)) - tc * 0.23 + 1.3);
    return CB_BREATH * s * abs(s);
}

// The sponge's domain, bent (a*k ~ 0.3); then a second, shorter bend of its own (a*k ~ 0.2), so the lattices' order is lost: openings, stems and
// bowls all lean and wander, as if a terrain generator had carved them.
float3 CbWarp(float3 q)
{
    // (few sines, each bending the next: a graphics card pays dearly for every one)
    float3 a = sin(0.28 * float3(1.0, 0.81, 0.93) * q.yzx + float3(1.3, 4.1, 2.2)), w = q + a;
    return w + 0.30 * sin(0.66 * float3(0.87, 1.0, 0.79) * w.zxy + 1.1 * a.yzx + float3(0.4, 2.9, 5.1));
}
// The voids' outlines, eroded as by weather: a smooth random swell (-0.2 to 0.2), so no opening is a clean circle.
float CbRough(float3 w)
{
    float a = sin(dot(w, float3(0.74, 0.55, -0.60)) + 1.1 * sin(dot(w, float3(-0.41, 0.70, 0.52)) + 2.1));
    return 0.15 * a + 0.045 * sin(dot(w, float3(-1.7, 1.3, 1.9)) + 2.0 * a);
}
// A Schwarz P lattice, > 0 in its open side: round voids at the nodes (w = n * period) joined by narrow necks along the axes
// (iso 0.5-1.2; the necks pinch shut at 1). Distance-like as above.
float CbSchwarzG(float3 w, float period, float iso, float isoGrad)
{
    float K = TAU / period;
    float3 c = cos(K * w);
    float f = c.x + c.y + c.z - iso;
    return f / (K * sqrt(max(3.0 - dot(c, c), 0.81)) + isoGrad);   // (3 - c.c: the sines squared)
}
// The second lattice's frame: turned (an exact rotation) and shifted, so its voids never line up with the first's.
float3 CbTurnB(float3 w) { return float3(0.36 * w.x + 0.48 * w.y - 0.80 * w.z, -0.80 * w.x + 0.60 * w.y, 0.48 * w.x + 0.64 * w.y + 0.60 * w.z); }
float3 CbFrameB(float3 w) { return CbTurnB(w) + float3(1.7, 4.3, 2.9); }
// The giants' frame: another exact rotation (by 7ths), and its way back.
float3 CbFrameG(float3 w) { return float3(-3.0 * w.x - 2.0 * w.y + 6.0 * w.z, 6.0 * w.x - 3.0 * w.y + 2.0 * w.z, 2.0 * w.x + 6.0 * w.y + 3.0 * w.z) / 7.0 + float3(3.1, 0.7, 5.3); }
float3 CbFrameGBack(float3 v) { return float3(-3.0 * v.x + 6.0 * v.y + 2.0 * v.z, -2.0 * v.x - 3.0 * v.y + 6.0 * v.z, 6.0 * v.x + 2.0 * v.y + 3.0 * v.z) / 7.0; }
// How solid the sponge is at the wall: drifting along the way, more open the denser the web.
float CbIso(float w) { return CB_ISO0 + 0.15 * sin(w * 0.047 + 1.3) - 0.06 * (BRANCHES - 2.5); }
// And behind it: the level rises with depth, so each window is a trumpet, wide at the wall, narrowing to a throat and ending blind;
// where the rise is slow, a pocket opens on further. The mouths' size wanders over the wall too (giants and small ones, and broad
// bands where the wall closes). Returns the level; grad: a bound on how fast it changes.
float CbIsoAt(float3 q, float depth, float iso, out float grad)
{
    float wander = CB_WANDER * sin(0.19 * q.x + 0.23 * q.z + 1.1) * sin(0.21 * q.y - 0.17 * q.z + 0.4);
    float rise = 0.30 * (0.30 + 0.70 * smoothstep(-0.6, 0.6, sin(0.071 * q.z + 0.045 * q.x - 0.03 * q.y + 2.0)));
    grad = rise + 0.09 + 0.06 * depth;
    return iso + wander + rise * depth;
}

float SmoothMin3(float a, float b, float k) { return -SmoothMax(-a, -b, k); }

// Giants and pills: on a coarse lattice turned against the others (cells CB_PG u), one cell in so many holds a great void: an egg, or a
// pill (two voids merged, the gap between them opened: a capsule from one centre to the other). Each stays a unit inside its cell, so
// only the cell a point is in need be asked (no seam). kind: 0 none, 1 egg, 2 pill; cg: its middle and lit (w: 1 lit) in the
// lattice's own frame (for its lamp); ax: its long axis (that frame).
float CbGiant(float3 wq, int seed, out float kind, out float4 cg, out float3 ax)
{
    float3 u = CbFrameG(wq) / CB_PG;
    float3 N = floor(u + 0.5), l = (u - N) * CB_PG;
    int x = int(N.x), y = int(N.y), z = int(N.z);
    kind = 0.0; cg = float4(N * CB_PG, 0.0); ax = float3(0.0, 0.0, 1.0);
    float share = CB_GIANT + 0.03 * BRANCHES;
    float3 h = CbHash3(x, y, z, 31 + seed);
    if (h.x > share) return -9.0;
    float3 h1 = CbHash3(x, y, z, 32 + seed), h2 = CbHash3(x, y, z, 33 + seed);
    float3 jit = (h1 - 0.5) * 0.6;
    ax = normalize(h2 - 0.5 + 1e-3);
    bool pill = h.x < share * 0.5;
    float r = pill ? 1.6 + 0.5 * h.y : 2.2 + 0.7 * h.y;
    float half1 = pill ? 1.0 + 0.8 * h1.x : 0.45 * r * h1.y;
    float3 v = l - jit;
    float s = clamp(dot(v, ax), -half1, half1);
    kind = pill ? 2.0 : 1.0;
    cg = float4(N * CB_PG + jit, h.z < (pill ? 0.30 : 0.22) + 0.02 * BRANCHES ? 1.0 : 0.0);
    return r - length(v - ax * s);
}
// Its room only, for the march: not worked out where it can't come up to least anyway.
float CbGiantRoom(float3 wq, int seed, float least)
{
    float3 l = CbFrameG(wq) / CB_PG;
    l = (l - floor(l + 0.5)) * CB_PG;
    if (4.75 - length(l) < least) return -9.0;                                  // (its size at most, and how far it may stand off its cell's middle)
    float kind;
    float4 cg;
    float3 ax;
    return CbGiant(wq, seed, kind, cg, ax);
}

// ---- The places along the way ----
// The trip is cut into sections of some CB_SECT u (their ends shifted about), each split into one to three places: so a place is some 9 to
// 60 u long, many short and a few long. What kind of place it is, how big, how far its middle stands off the way and what the passage into it is
// like: all of it is told by the trip alone (the route's seed and which place it is), so everyone aboard sees the same world, and nothing ever
// changes as one comes near.
#define CB_CAVERN  0       // a vast cavern, the way sweeping round through it
#define CB_CANYON  1       // a long canyon, narrow and tall
#define CB_SQUEEZE 2       // a tight, winding passage the ship only just fits
#define CB_HALL    3       // a hall round one huge body
#define CB_FOREST  4       // a forest of stems to weave through
#define CB_SHAFT   5       // a shaft, round and smooth
#define CB_CELLS   6       // a cluster of small cells opening into each other
#define CB_PARTING 7       // the hall where the route forks: another way leaves ours there
#define CB_SECT    45.0
// Where a section begins. (The route's forks stand at 75 + 180 n: a section of their own begins some 30 u before each.)
float CbSectAt(int i, int seed)
{
    float h = CbHash(i, seed, 5, 1) - 0.5;
    return CB_SECT * float(i) + (i <= 0 ? 0.0 : (i % 4 == 1 ? 5.0 * h : 16.0 * h));
}
// Three more numbers (0..1) out of three (a hash costs more; k: which three).
float3 CbMore(float3 h, float k) { return frac(h.yzx * 61.3 + h.zxy * k); }
// How many places a section of this length is split into, and where its k-th begins (h: the section's own numbers).
int CbSectN(int i, float len, float h)
{
    if (i % 4 == 1) return 1;
    return i <= 0 || h > 0.30 ? (i <= 0 || h < 0.72 || len < 42.0 ? 2 : 3) : 1;
}
float CbCutAt(int k, int n, float e0, float len, float2 h2)
{
    if (k <= 0) return e0;
    if (k >= n) return e0 + len;
    float h = (k == 1 ? h2.x : h2.y) - 0.5;
    return e0 + len * (n == 2 ? 0.5 + 0.40 * h : (k == 1 ? 0.30 : 0.70) + 0.20 * h);
}
// What kind of place it is (L: how long). Never the same twice running: the even sections begin and end with one lot of kinds, the odd ones with
// the other, and what lies between is of the other lot again. kind0: the kind of the section's first place (for its second and last).
int CbKindOf(int i, int k, int n, float L, int kind0, float h)
{
    if (i <= 0) return k == 0 ? CB_SHAFT : CB_CAVERN;
    if (i % 4 == 1) return CB_PARTING;
    bool even1 = i % 2 == 0;
    if (k == 0 || k == n - 1)
    {
        int a;
        if (even1) a = L > 25.0 ? (h < 0.60 ? CB_CAVERN : CB_CANYON) : (h < 0.60 || L < 15.0 ? CB_SQUEEZE : CB_CANYON);
        else a = L > 25.0 ? (h < 0.42 ? CB_HALL : (h < 0.80 ? CB_FOREST : CB_SHAFT)) : (L > 17.0 ? CB_FOREST : (h < 0.5 || L < 15.0 ? CB_CELLS : CB_SHAFT));
        if (k == 1 && a == kind0) a = even1 ? (a == CB_CANYON ? (L > 25.0 ? CB_CAVERN : CB_SQUEEZE) : CB_CANYON) : (a == CB_SHAFT ? (L > 25.0 ? CB_FOREST : CB_CELLS) : CB_SHAFT);
        return a;
    }
    if (even1) return L < 17.0 || h > 0.65 ? CB_CELLS : CB_FOREST;
    return L > 25.0 ? (h < 0.55 ? CB_CAVERN : CB_CANYON) : CB_SQUEEZE;
}


// ---- The way winds, and the view with it ----
// The ship flies dead straight in the game; the world is turned round it (CbFlyRound), as Steer does a little. The way winds softly about the
// trip's main line (z): one turn in most sections, of 10 to 30 degrees, towards any side, eased into and out of, then straight on for a while; its
// heading never leaves the main line by more than some 30 degrees. So it is told by where it is across that line (CbWay), as the lane's own sway was: all the
// structure hangs on it (q: what is left of a point's x and y less the way's there), lines of sight stay straight, and both ends of a trip line up.
// What lies along the way is noted once for each line of sight before it is followed (CbNote), from a little behind the eye to past what it can see: the
// places, and each section's one turn (between two of them the way runs straight), so a step of the march costs a few sums.
#define CB_NTURN   6
#define CB_NPLACE  13
#define CB_WIDEST  0.56      // the furthest its heading leaves the main line (its tangent: 29 degrees)
#define CB_NOSE    8.0       // how far ahead along the way the ship looks (CbFlyRound): so its nose leads each turn a little
#define CB_LEAN    0.105     // how far it leans into a turn at most (rad: 6 degrees)
static int CbPlaces[CB_NPLACE];     // where along the trip each place begins, in 1/64 u (from bit 7 up), and which it is (CbId, less 32 * CbSect0)
static float4 CbTurns[CB_NTURN];    // each section's turn: where along the trip it begins, how long it takes, the way's heading before it
static float4 CbTurnsTo[CB_NTURN];  // how the heading changes in it, and where the way is at its beginning (off the main line through the ship's own place on it)
static int CbSect0 = 0, CbTurnN = 1;   // (the first of those sections, and how many there are)
static bool CbHeld = false;            // whether an end of this viewer's own trip is near, by which the way runs straight (CbHold):
static float4 CbEnds = float4(0.0, 0.0, 0.0, 0.0);     // x up to where it does behind (from the ship), y how much so; z from where it does ahead, w how much so
static float4 CbEndsAt = float4(0.0, 0.0, 0.0, 0.0);   // and where the way runs there
static float2 CbHeldOff = float2(0.0, 0.0);            // (and what that shifts it by at the ship)
static float4 CbForked = float4(1e5, 1.0, 0.0, 1.0);   // the fork near: where along the trip its turn begins, how long it takes, and how the heading changes in it
static float CbForkUp = 1.0;                       // (1 / the length of that change)
static float CbRoll = 0.0;                         // how far the ship leans into its turn now (CbNote)
static float3 CbNose = float3(0.0, 0.0, 1.0);      // which way the ship looks (CbFlyRound): the line the game flies along, on which its convoy is
static float2 CbDrift = float2(0.0, 0.0);          // where the ship is off the way (route.drift)
static float4 CbEye = float4(0.0, 0.0, 0.0, 0.0);  // where this viewer's eye is from the ship, w: 1 where it stands off from it (CbRoom)
static float3 CbShipEye = float3(0.0, 0.0, 0.0);   // the eye and its line of sight as the game has them, before the view is turned at all (Passage)
static float3 CbShipRay = float3(0.0, 0.0, 0.0);
static float CbWallAt = 1e9;                       // for the host: how far along this line of sight the wall stands (u), 1e9 for none: nearer than a ship there, it hides that ship
static float3 CbOut = float3(0.0, 0.0, 0.0);       // where the line of sight leaves by an end of the tunnel, off its middle, z: 1 (Passage: the way winds before it)
float CbBegin(int j) { return float(CbPlaces[j] >> 7) / 64.0; }
int CbId(int j) { return 32 * CbSect0 + (CbPlaces[j] & 127); }    // which place it is: 32 * its section + 8 * its number in that + its kind
// Which of the noted places w lies in, looked for from place i on.
int CbPlaceAt(float w, int i)
{
    for (int c = 0; c < CB_NPLACE; c++)
    {
        if (i > 0 && w < CbBegin(i)) i--;
        else if (i < CB_NPLACE - 2 && w >= CbBegin(i + 1)) i++;
        else break;
    }
    return i;
}
// The way from one turn to the next: from the turn's beginning at z0 (along the main line, from the ship), where it is and how it runs there, how far off that
// its turn takes it; it holds from zA to zB.
struct CbArc { float zA; float zB; float z0; float il; float2 a; float2 b; float2 c; };
CbArc CbArcAt(float z, WormholeLook look)
{
    // (a section's turn begins between 12 u before the section would, were they all alike, and 5 u before its end: so it is one of three)
    float w = z + look.path;
    int g = clamp(int(floor(w / CB_SECT)) - CbSect0 - 1, 0, CbTurnN - 1);
    if (g < CbTurnN - 1 && w >= CbTurns[g + 1].x) g++;
    if (g < CbTurnN - 1 && w >= CbTurns[g + 1].x) g++;
    float4 A = CbTurns[g], C = CbTurnsTo[g];
    CbArc s;
    s.z0 = A.x - look.path; s.il = 1.0 / A.y; s.a = C.zw; s.b = A.zw; s.c = C.xy * A.y;
    s.zA = g > 0 ? s.z0 : -1e6; s.zB = g < CbTurnN - 1 ? CbTurns[g + 1].x - look.path : 1e6;
    return s;
}
bool CbPast(CbArc s, float z) { return z < s.zA || z >= s.zB; }
float2 CbTrue(CbArc s, float z)
{
    float x = z - s.z0, v = x * s.il, u = saturate(v);
    return s.a + x * s.b + s.c * (u * u * u * (1.0 - 0.5 * u) + max(v - 1.0, 0.0));
}
// The first and the last lengths of this viewer's own trip run dead straight into the openings, wherever along the shared way they lie: for CB_ENDS u there the way is held
// at where it runs half of CB_ENDW further in, going over to its own winding over CB_ENDW u: so long that no end of a trip turns harder than the ride itself.
#define CB_ENDS    36.0
#define CB_ENDW    62.0
float2 CbHold(float z) { return float2(lerp(1.0, smoothstep(CbEnds.x, CbEnds.x + CB_ENDW, z), CbEnds.y), lerp(1.0, 1.0 - smoothstep(CbEnds.z - CB_ENDW, CbEnds.z, z), CbEnds.w)); }
float2 CbOnArc(CbArc s, float z)
{
    float2 at = CbTrue(s, z);
    if (CbHeld)
    {
        float2 f = CbHold(z);
        at = lerp(CbEndsAt.zw, lerp(CbEndsAt.xy, at, f.x), f.y) - CbHeldOff;
    }
    return at;
}
// Where the way is at z and how it slopes there, both at once (for the march, which asks for both at every step).
float2 CbOnArcBy(CbArc s, float z, out float2 slope)
{
    float x = z - s.z0, v = x * s.il, u = saturate(v);
    float2 at = s.a + x * s.b + s.c * (u * u * u * (1.0 - 0.5 * u) + max(v - 1.0, 0.0));
    slope = s.b + s.c * (s.il * u * u * (3.0 - 2.0 * u));
    if (CbHeld)
    {
        // (as CbOnArc holds it, and how fast that goes over)
        float2 k = saturate(float2(z - CbEnds.x, CbEnds.z - z) / CB_ENDW), f = lerp(float2(1.0, 1.0), k * k * (3.0 - 2.0 * k), CbEnds.yw), df = 6.0 * k * (1.0 - k) / CB_ENDW * CbEnds.yw;
        slope = df.x * (at - CbEndsAt.xy) + f.x * slope;
        at = lerp(CbEndsAt.xy, at, f.x);
        slope = -df.y * (at - CbEndsAt.zw) + f.y * slope;
        at = lerp(CbEndsAt.zw, at, f.y) - CbHeldOff;
    }
    return at;
}
float2 CbSlope(CbArc s, float z) { float2 v; CbOnArcBy(s, z, v); return v; }
float2 CbWay(float z, WormholeLook look) { return CbOnArc(CbArcAt(z, look), z); }
// The headings before and after the n-th fork (at 75 + 180 n), as tangents: into our branch, some 24-31 degrees, towards the side the route has it on. The
// first one turns out of the straight way in.
void CbForkTurn(int n, int seed, WormholeLook look, out float2 before, out float2 after)
{
    before = float2(0.0, 0.0); after = float2(0.0, 0.0);
    if (n < 0) return;
    float4 F = CbFork(2 + 6 * n, look);
    float3 h = CbHash3(n, seed, 4, 41);
    float2 way = F.x < 9e4 ? F.yz : float2(cos(TAU * h.z), sin(TAU * h.z)), mid = float2(-way.y, way.x) * (0.36 * (h.y - 0.5));
    float turn1 = 0.43 + 0.12 * h.x;
    before = n == 0 ? float2(0.0, 0.0) : mid - way * (0.5 * turn1);
    after = n == 0 ? way * (0.9 * turn1) : mid + way * (0.5 * turn1);
}
// The two headings P and Q the way takes between the one after a fork (A) and the one before the next (B): of a few pairs, drawn at random from all there are
// within CB_WIDEST, the one whose three turns are nearest to 10 to 27 degrees each and least of all straight back again. Now and then one of the three is
// left out: straight on for a while.
void CbHeadings(int n, float2 A, float2 B, int seed, int kept, out float2 P, out float2 Q)
{
    float none = CbHash(n, seed, 4, 42);
    P = A; Q = B;
#ifdef HOST_QUAD
    // (the six pairs shared out among the quad's four, two or one to each; best: the least bad of mine and which it is)
    const int many = 2, first = QuadMine, by = 4;
#else
    const int many = 6, first = 0, by = 1;
#endif
    float4 best = float4(1e9, 9.0, 0.0, 0.0), other = best;
    for (int k = 0; k < many - kept; k++)
    {
        int c = first + by * k;
        if (c > 5) break;
        float3 h = CbHash3(8 * n + c, seed, 4, 43), g = CbHash3(8 * n + c, seed, 4, 44);
        float2 p = float2(cos(TAU * h.x), sin(TAU * h.x)) * (CB_WIDEST * sqrt(h.y)), q = float2(cos(TAU * g.x), sin(TAU * g.x)) * (CB_WIDEST * sqrt(g.y));
        if (none < 0.15) p = A; else if (none < 0.30) q = p; else if (none < 0.45) q = B;
        float2 a = p - A, b = q - p, d = B - q;
        float3 l = float3(length(a), length(b), length(d)), off = max(0.21 - l, 0.0) * 3.0 + max(l - 0.46, 0.0) * 6.0;
        float bad = off.x + off.y + off.z + 0.6 * (max(-dot(a, b) / max(l.x * l.y, 1e-3) - 0.4, 0.0) + max(-dot(b, d) / max(l.y * l.z, 1e-3) - 0.4, 0.0));
        if (bad < best.x) { best = float4(bad, float(c), 0.0, 0.0); P = p; Q = q; }
    }
#ifdef HOST_QUAD
    float4 pq = float4(P, Q);
    other = QuadReadAcrossX(best); float4 pq1 = QuadReadAcrossX(pq);
    if (other.x < best.x || (other.x == best.x && other.y < best.y)) { best = other; pq = pq1; }
    other = QuadReadAcrossY(best); pq1 = QuadReadAcrossY(pq);
    if (other.x < best.x || (other.x == best.x && other.y < best.y)) { best = other; pq = pq1; }
    P = pq.xy; Q = pq.zw;
#endif
}
// Notes the places and the way for a line of sight from we (backZ, frontZ: the tunnel's ends, from the ship), ahead or behind.
void CbNote(float we, bool ahead, int seed, WormholeLook look, float backZ, float frontZ)
{
    int kept = int(look.dither * 0.5);                                           // (0, but no compiler can know: so a loop stays a loop)
    float from = we + (ahead ? -12.0 : -98.0), upto = ahead ? we + 98.0 : look.path + 66.0;
    // (always with the section before the ship's and the one after it: its lean asks for those)
    int i0 = int(floor(from / CB_SECT)) + (ahead ? 0 : 1);
    float b = CbSectAt(i0, seed);
    if (b > from - 5.0) { i0--; b = CbSectAt(i0, seed); }
    if (ahead) { i0--; b = CbSectAt(i0, seed); }
    CbSect0 = i0;
    int count = 0, n0 = int(floor(float(i0 - 1) / 4.0));                         // (the headings go by a fork's period of four sections)
    float2 B0 = float2(0.0, 0.0), A0 = B0, B1, A1, P = B0, Q = B0, at = B0, ship = B0;
    CbForkTurn(n0, seed, look, B1, A1);
    CbForked = float4(1e5, 1.0, 0.0, 1.0);
    CbRoll = 0.0;
    CbTurnN = 0;
    float lean0 = 0.0, top0 = 0.0, end0 = b;
    for (int c = 0; c < CB_NTURN - kept; c++)
    {
        int i = i0 + c, part = i - 1 - 4 * int(floor(float(i - 1) / 4.0)), kind0 = -1;
        if (c == 0 || part == 0)
        {
            int n = int(floor(float(i - 1) / 4.0));
            B0 = B1; A0 = A1;
            CbForkTurn(n + 1, seed, look, B1, A1);
            P = float2(0.0, 0.0); Q = P;
            if (n >= 0) CbHeadings(n, A0, B1, seed, kept, P, Q);
        }
        float2 H = part == 0 ? B0 : (part == 1 ? A0 : (part == 2 ? P : Q)), d = (part == 0 ? A0 : (part == 1 ? P : (part == 2 ? Q : B1))) - H;
        float a = b;
        b = CbSectAt(i + 1, seed);
        // Its places (of a section that ends before the first point asked for, the last one: its light still reaches into the next).
        {
            float3 h1 = CbHash3(i, seed, 5, 2), h2 = CbMore(h1, 17.7);
            int n = CbSectN(i, b - a, h1.x);
            float s = a;
            for (int k = 0; k < n && count < CB_NPLACE - 1; k++)
            {
                float e = CbCutAt(k + 1, n, a, b - a, h1.yz);
                int kind = CbKindOf(i, k, n, e - s, kind0, k == 0 ? h2.x : (k == 1 ? h2.y : h2.z));
                if (k == 0) kind0 = kind;
                if (b > from || k == n - 1)
                {
                    CbPlaces[count] = int(floor(64.0 * s + 0.5)) * 128 + 32 * c + 8 * k + kind;
                    count++;
                }
                s = e;
            }
            end0 = b;
        }
        // Its turn: when it begins and how long it takes (some 6 s for one of 30 degrees, 3.5 for one of 10).
        float far1 = length(d), len = min(13.0 + 43.0 * far1, b - a - 1.0), h = CbHash(i, seed, 5, 33), on = a - 4.0 + h * h * (b - a - len);
        if (i > 0 && part == 0) { on = a + 3.0 + 6.0 * h; len = min(len, b - 4.0 - on); }        // (at a fork, some 30 u in)
        if (len < 52.0 * far1) { float len1 = min(52.0 * far1, b - a); on = max(on - len1 + len, a - 4.0); len = len1; }   // (where there is little room for it, it begins sooner: never over 10 degrees a second)
        if (c > 0) { float4 W = CbTurns[c - 1], V = CbTurnsTo[c - 1]; at = V.zw + (on - W.x) * W.zw + V.xy * (on - W.x - 0.5 * W.y); }
        CbTurns[c] = float4(on, len, H);
        CbTurnsTo[c] = float4(d, at);
        CbTurnN = c + 1;
        if (i > 0 && part == 0 && on + 66.0 > we && CbForked.x > 9e4) CbForked = float4(on, len, d);
        // The ship leans into each turn to the left or right, one soft swell (none in a climb or a dive); and where the next turn goes the same way and soon, it
        // stays leaned until then: leaning, straightening up and leaning again would be a rocking.
        float lean1 = CB_LEAN * clamp(d.x / 0.42, -1.0, 1.0), top1 = on + 0.5 * len - 1.0, u = saturate((look.path + 1.0 - on) / len), swell = 4.0 * u * (1.0 - u);
        CbRoll += lean1 * swell * swell;
        if (lean0 * lean1 > 0.0 && top1 - top0 < 66.0 && look.path > top0 && look.path < top1) CbRoll = lerp(lean0, lean1, smoothstep(top0, top1, look.path));
        lean0 = lean1; top0 = top1;
        if (b > upto) break;
    }
    for (int r = count; r < CB_NPLACE - kept; r++) CbPlaces[r] = int(floor(64.0 * (end0 + 1e4 * float(r - count)) + 0.5)) * 128 + (CbPlaces[count - 1] & 127);
    CbForkUp = 1.0 / max(length(CbForked.zw), 1e-3);
    // (all of it from the ship's own place on it)
    CbHeld = false;
    ship = CbTrue(CbArcAt(0.0, look), 0.0);
    for (int g = 0; g < CB_NTURN - kept; g++) CbTurnsTo[g].zw -= ship;
    // The ends: an entrance behind, an exit ahead. They are told only within some 100 u: one that comes into sight straightens its stretch over a few seconds, one
    // left behind lets go of it far behind. (The last stretch of a trip whose length is told, by its stretches, fewer than 63, is known all along.)
    float w1 = 1.0 - smoothstep(76.0, 101.0, frontZ), z1 = frontZ - CB_ENDS;
    if (look.cells - floor(look.begins / STRETCH) < 62.5) { float last = look.cells * STRETCH - CB_ENDS - look.path; z1 = min(last, lerp(last, z1, w1)); w1 = 1.0; }
    CbEnds = look.path < 0.0 ? float4(1e5, 1.0, 0.0, 0.0) : float4(backZ + CB_ENDS, smoothstep(-101.0, -95.0, backZ), z1, w1);
    if (CbEnds.y > 0.0 || (CbEnds.w > 0.0 && we + 100.0 - look.path > CbEnds.z - CB_ENDW))
    {
        float2 z = look.path < 0.0 ? float2(0.0, 0.0) : float2(CbEnds.x + 0.5 * CB_ENDW, CbEnds.z - 0.5 * CB_ENDW);
        CbEndsAt = float4(CbTrue(CbArcAt(z.x, look), z.x), CbTrue(CbArcAt(z.y, look), z.y));
        CbHeldOff = float2(0.0, 0.0);
        CbHeld = true;
        CbHeldOff = CbWay(0.0, look);
        float2 f = CbHold(0.0);
        CbRoll *= f.x * f.y;
    }
}
// Flies the ship along the way, as it looks from aboard (in place of Steer, whose sway and lean are the lane's own): its nose goes round to where the way
// leads a moment ahead (CB_NOSE), so it looks into each turn as it comes, and it leans into it a little (CbRoll): no more is ever felt of a roll. Towards an end of
// the tunnel (toEnd: how far the ship is from the nearer one) it goes over to Steer's own view, with which Classic's opening there
// is drawn.
void CbFlyRound(inout float3 origin, inout float3 ray, Route route, WormholeLook look, float toEnd)
{
    float3 origin1 = origin, ray1 = ray;                                          // (Steer's)
    float byEnd = 1.0 - smoothstep(27.0, 46.0, toEnd);
    if (dot(CbShipRay, CbShipRay) > 0.5) { origin = CbShipEye; ray = CbShipRay; }
    // (the ship stands where the route's own swerve round a bridge has it, and looks a little to where that will be)
    bool straight = look.flies > 0.5 || Calmly(look);
    CbDrift = straight ? float2(0.0, 0.0) : route.drift;
    float2 at = CbWay(CB_NOSE, look) + (straight ? float2(0.0, 0.0) : (route.driftSoon - route.drift) * 0.4);
    float3 to = normalize(float3(at, CB_NOSE)), ax = float3(-to.y, to.x, 0.0);
    CbNose = to;
    // (its lean, then the shortest turn that brings straight ahead round to there: the ship and all by it turn as one)
    ray.xy = Turn(ray.xy, -CbRoll);
    origin.xy = Turn(origin.xy, -CbRoll);
    ray = ray * to.z + cross(ax, ray) + ax * (dot(ax, ray) / (1.0 + to.z));
    origin = origin * to.z + cross(ax, origin) + ax * (dot(ax, origin) / (1.0 + to.z));
    origin.xy += CbDrift;
    origin = lerp(origin, origin1, byEnd);
    ray = normalize(lerp(ray, ray1, byEnd));
}

// A place's own way across (a unit vector): what lies to one side of it lies there; in the hall of a fork our branch's.
float2 CbTurnWay(int id, int seed)
{
    if ((id & 7) == CB_PARTING && CbForked.x < 9e4) return CbForked.zw / max(length(CbForked.zw), 1e-3);
    float a = TAU * CbHash(id >> 3, seed, 4, 31);
    return float2(cos(a), sin(a));
}
#define CB_CELLEND 2.1      // how much further a cluster of cells is drawn out at its two ends than in its cells (CbMacro)
float CbTight(int id) { int kind = id & 7; return kind == CB_SQUEEZE || kind == CB_CELLS ? 1.0 : 0.0; }   // (a tight place)
// ---- What a place is like ----
// Its own room: a tube along the way, round or drawn out into a slot (all within r of a line, h to both sides of its middle c), closed at both
// ends by the walls it shares with its neighbours, its corners rounded by k.
struct CbShape { float r; float2 h; float2 c; float k; };
CbShape CbShapeOf(int id, float L, float2 n, int seed)
{
    int kind = id & 7;
    float3 a = CbHash3(id >> 3, seed, 3, 21), b = CbMore(a, 17.7) - 0.5;
    float2 up = float2(-n.y, n.x), ax = Turn(up, (kind == CB_CANYON ? 0.5 : 0.8) * b.x), sd = Turn(n, 0.5 * b.x);
    CbShape s;
    s.r = min(7.0 + 6.5 * a.x * a.x, 0.34 * L); s.h = ax * (5.5 * a.y); s.c = up * (6.0 * b.y) - n * (0.42 * s.r); s.k = 7.0;   // (a cavern: most of it to one side of the way)
    if (kind == CB_CANYON) { s.r = 2.4 + 0.9 * a.x; s.h = ax * (6.5 + 4.5 * a.y); s.c = ax * (1.2 * b.y * (6.5 + 4.5 * a.y)) + sd * (0.8 * b.z); s.k = 3.5; }
    if (kind == CB_SQUEEZE) { s.r = 1.6 + 0.35 * a.x; s.h = ax * (1.3 + 1.3 * a.y); s.c = b.yz * 0.4; s.k = 1.5; }
    if (kind == CB_HALL) { s.r = min(9.0 + 2.5 * a.x, 0.36 * L); s.h = ax * (3.0 * a.y); s.c = up * (4.0 * b.y) - n * (0.33 * s.r); s.k = 7.0; }
    if (kind == CB_FOREST) { s.r = min(6.0 + 2.5 * a.x, 0.36 * L); s.h = ax * (3.5 * a.y); s.c = up * (5.0 * b.y) - n * (0.30 * s.r + 2.0 * b.z); s.k = 5.0; }
    if (kind == CB_SHAFT) { s.r = 3.3 + 1.6 * a.x; s.h = ax * (1.6 * a.y); s.c = b.yz * 2.4; s.k = 2.5; }
    if (kind == CB_CELLS) { s.r = 3.5 + 0.8 * a.x; s.h = ax * 0.9; s.c = float2(0.0, 0.0); s.k = 2.0; }
    if (kind == CB_PARTING) { s.r = 6.2 + 1.2 * a.x; s.h = n * 4.6; s.c = up * (3.0 * b.y) - n * 4.2; s.k = 6.0; }
    return s;
}
// How far a tight passage twists from its one end to the other (its cross-section, a slot, turning as it goes).
float CbTwist(int id, int seed) { float h = CbHash(id >> 3, seed, 3, 25) - 0.5; return 3.0 * h + (h < 0.0 ? -0.5 : 0.5); }
// The passage from one place into the next: an opening (all within r of a line, h to both sides of its middle c) through a wall that leans by t
// (its slope across the way) and is 2 g thick; or no wall at all, the two flowing into each other (g below 0); or a funnel, both narrowing to it
// over f; or two membranes that hang in from two sides, one behind the other, the way slipping between them (m: how far apart they hang, 0 for
// none; they come in along h's direction, here a unit one). tl: 1 / how far its lean may take it along the way, squared (CbLean); up: 1 / the length of
// the wall's own direction (1, t); hh, ff: 1 / h.h and 1 / f (0 for none). L: how long the shorter of the two places is: in a short one nothing of the
// passage reaches past its middle.
struct CbPass { float r; float2 h; float2 c; float tl; float g; float f; float m; float hh; float ff; };
CbPass CbPassOf(int idB, int id, float L, int seed)
{
    float3 a = CbHash3(id >> 3, seed, 7, 41), b = CbMore(a, 17.7), c = CbMore(a, 29.1);
    float an = TAU * b.x;
    float2 ax = float2(cos(an), sin(an));
    CbPass s;
    s.m = 0.0;
    s.r = 2.0 + 1.5 * a.y; s.g = 0.6 + 0.6 * a.z; s.f = 0.0;     // (a great egg-shaped hole in a leaning wall, the way slipping through by its rim)
    s.h = ax * (0.9 + 0.8 * c.x); s.c = ax * (s.r - 1.5) + s.h * 0.6;
    if (a.x < 0.36) { s.g = -2.5 - 1.0 * a.z; s.c = ax * (s.r - 1.5); s.r = 4.0; s.h = float2(0.0, 0.0); if (a.x > 0.22) { s.m = 1.6 + 1.0 * c.x; s.h = ax; } }       // (no wall; and in some of those the two membranes)
    else if (a.x < 0.57) { s.f = 7.0 + 6.0 * a.z; s.g = -2.5; s.r = 1.9 + 1.3 * a.y; s.h = ax * (1.4 + 2.0 * c.x * c.x); s.c = Turn(ax, 1.5708) * (s.r - 1.5) * (c.y < 0.5 ? -1.0 : 1.0); }   // (a funnel)
    else if (a.x < 0.75) { s.r = 1.55 + 0.45 * a.y; s.h = ax * (2.2 + 2.8 * c.x); s.c = ax * (1.5 * (c.y - 0.5) * (2.2 + 2.8 * c.x)); }   // (a tall slot, or a long one)
    else if (a.x < 0.89) { s.r = 3.0 + 1.2 * a.y; s.h = ax * (1.0 + 2.2 * c.x); s.c = (c.yz - 0.5) * 2.4; s.g = 0.4 + 0.5 * a.z; }        // (a great broken arch)
    if ((id & 7) == CB_PARTING || (idB & 7) == CB_PARTING) { s.g = -3.0; s.f = 0.0; s.m = 0.0; s.r = 4.0; }
    s.g = max(s.g, -0.2 * L); s.f = min(s.f, 0.45 * L);
    s.m = min(s.m, 0.16 * L - 0.9); s.m = s.m < 0.9 ? 0.0 : s.m;      // (however they lean, both membranes hang this side of its middle)
    s.tl = 1.0 / (min(4.7, 0.22 * L) * min(4.7, 0.22 * L));
    s.hh = 1.0 / max(dot(s.h, s.h), 1e-3);
    s.ff = s.f > 0.0 ? 1.0 / s.f : 0.0;
    return s;
}
// How that wall leans (its slope across the way): into the corner the way takes there, as a mitre does (somewhat to one side of it), so it faces the ship as that comes
// round, and closes off the corner's inside, where bent space ends. nA, nB: which way the places before and after it turn; idB, id: which they are.
float2 CbLeans(int idB, int id, float2 nA, float2 nB, int seed)
{
    float3 b = CbMore(CbHash3(id >> 3, seed, 7, 41), 17.7);                      // (CbPassOf's)
    float2 v = nB * (1.0 - 0.6 * CbTight(id)) - nA * (1.0 - 0.6 * CbTight(idB));
    return Turn(v / max(length(v), 1e-3), 1.2 * (b.y - 0.5)) * tan(0.45 + 0.50 * b.z);
}
// A wall's lean is felt near the way only: further out it runs on straight across, so it never reaches the middle of the place beyond.
float CbLean(float2 t, float2 q, float tl) { float x = dot(t, q); return x / sqrt(1.0 + x * x * tl); }
// How far a point off the way is from such a line (its own distance, to be taken from the radius); hh: 1 / h.h; l: which way out.
float CbSlot(float2 q, float2 c, float2 h, float hh, out float2 l)
{
    l = q - c;
    l -= h * clamp(dot(l, h) * hh, -1.0, 1.0);
    return length(l);
}
#define CB_HEARTAT 0.56   // how far along its place its heart stands
// A further space beside a place, which the way passes by: a cavern of its own behind the wall, and an opening into it as big as those the way
// takes, to the outside of its turn or across it (never to the inside, where bent space ends). which: 0 or 1. Its middle (off the way, along the trip)
// and its radius, 0 where there is none. In some places the heart itself (CbHeartAt) burns in the second of them, not in the place.
bool CbHeartAside(int id, float L, int seed) { return L > 18.5 && CbHash(id >> 3, seed, 3, 27) > 0.74; }   // (in a shorter one there is no room for it)
float4 CbAside(int id, int which, float s, float L, CbShape b, float2 n, int seed)
{
    int kind = id & 7;
    float3 a = CbHash3(id >> 3, seed, 8 + which, 51), c = CbMore(a, 17.7);
    float w = L * (which == 0 ? 0.28 + 0.18 * a.z : 0.72 - 0.18 * a.z);
    if (which == 1 && CbHeartAside(id, L, seed)) { w = CB_HEARTAT * L; a.x = 0.0; }
    float r = min(4.4 + 3.0 * c.x, min(w, L - w) - 5.0);
    float2 dir = Turn(-n, (which == 0 ? 1.0 : -1.0) * (0.15 + 1.45 * a.y));
    float wall = dot(b.c, dir) + abs(dot(b.h, dir)) + b.r;
    return float4(dir * (wall + 1.0 + 1.6 * c.y + r), s + w, r < 3.0 || a.x > (kind == CB_SQUEEZE ? 0.4 : (kind == CB_CELLS ? 0.5 : 0.92)) ? 0.0 : r);
}
// Where the opening into such a space (at) begins, inside the place, from that space's own middle; z: the opening's radius.
float3 CbAsideFrom(float4 at, CbShape b) { return float3(b.c + b.h * (dot(b.h, at.xy) < 0.0 ? -0.7 : 0.7) - at.xy, 1.9 + 1.3 * frac(at.w * 37.3)); }
// What reaches a place from beside it has closed by where it ends, the sponge behind its walls too: how much further it may be open, x before that.
float CbShut(float x) { x -= (CB_SHELL + 1.0) / 1.6; return x < 0.0 ? 1.6 * x : x; }
// All that is asked of the place a point lies in, step by step along a line of sight: worked out only as the line comes into it, or into its other
// half (CbEnter): of its two ends only the nearer one matters. (Kept small: all of it is held through the whole march.)
struct CbPlace
{
    int i, id, kind;       // which of the noted places it is, its number (CbId) and its kind
    float s, e;            // where along the trip it begins and ends
    bool first;            // whether the point is in its first half
    float2 n;              // which way the way turns there
    CbShape b;             // its room; 1 / its h.h; how far a tight passage has twisted at its far end
    float hh;
    float twist;
    float4 wA;             // the walls at both its ends: x, y how they lean (CbPass.t), z tl, w g
    float4 wB;
    float2 h;              // the passage at the nearer end (CbPass: its h, c, r, 1 / its h.h, m, and 1 / its f), and how steeply the place narrows into
    float2 c;              // it where it is a funnel
    float r, rh, m, ff, narrows;
    CbShape N;             // the place beyond, as it is right at that end (beyond it, it goes on just so); 1 / its h.h
    float hN;
    float shut;            // how open the passage may be right at that end: as much as the shorter of the two places allows (CbShut), so both answer alike there
    float4 at0;            // the further spaces beside it (CbAside)
    float4 at1;
};
CbPlace CbNowhere()
{
    CbPlace p;
    p.i = 0; p.id = 0; p.kind = 0; p.s = 1.0; p.e = 0.0; p.first = true; p.n = float2(0.0, 1.0);
    p.b.r = 1.0; p.b.h = float2(0.0, 0.0); p.b.c = float2(0.0, 0.0); p.b.k = 1.0;
    p.hh = 1.0; p.twist = 0.0; p.wA = float4(0.0, 0.0, 0.05, 0.0); p.wB = p.wA;
    p.h = float2(0.0, 0.0); p.c = float2(0.0, 0.0); p.r = 1.0; p.rh = 1.0; p.m = 0.0; p.ff = 0.0; p.narrows = 0.0;
    p.N = p.b; p.hN = 1.0; p.shut = 0.0; p.at0 = float4(0.0, 0.0, 0.0, 0.0); p.at1 = p.at0;
    return p;
}
bool CbLeaves(CbPlace p, float w) { return w < p.s || w >= p.e || (w - p.s < p.e - w) != p.first; }   // (whether w lies elsewhere than p was worked out for)
void CbEnter(inout CbPlace p, float w, int seed, WormholeLook look)
{
    p.i = CbPlaceAt(w, p.i);
    int id = CbId(p.i);
    p.id = id; p.kind = id & 7;
    p.s = CbBegin(p.i); p.e = CbBegin(p.i + 1); p.first = w - p.s < p.e - w;
    float L = p.e - p.s;
    // The place itself (c 0), then its two ends, the nearer one last (that one stays), and with each of them one of the two further spaces beside the
    // place. (A loop kept a loop: so all of it is there once.)
    for (int c = 0; c < 3 - int(look.dither * 0.5); c++)
    {
        bool A = (c == 2) == p.first;
        int j = c == 0 ? p.i : (A ? max(p.i - 1, 0) : p.i + 1), idN = CbId(j);
        float LN = CbBegin(j + 1) - CbBegin(j);
        CbShape N = p.b;
        float2 n = CbTurnWay(idN, seed);
        if (c != 1)
        {
            N = CbShapeOf(idN, LN, n, seed);
            if (c == 0)
            {
                p.n = n; p.b = N;
                p.hh = 1.0 / max(dot(N.h, N.h), 1e-3);
                p.twist = p.kind == CB_SQUEEZE ? CbTwist(id, seed) : 0.0;
                continue;
            }
        }
        CbPass P = CbPassOf(A ? idN : id, A ? id : idN, j == p.i ? L : min(L, LN), seed);
        if (A) p.wA = float4(CbLeans(idN, id, n, p.n, seed), P.tl, P.g); else p.wB = float4(CbLeans(id, idN, p.n, n, seed), P.tl, P.g);
        float4 at = CbAside(id, c - 1, p.s, L, p.b, p.n, seed);
        if (c == 1) { p.at0 = at; continue; }
        p.at1 = at;
        if ((idN & 7) == CB_CELLS) { N.r = 1.7; N.h *= CB_CELLEND; }
        if ((idN & 7) == CB_SQUEEZE && A) N.h = Turn(N.h, CbTwist(idN, seed));
        if (P.f > 0.0) { N.r = P.r; N.h = P.h; N.c = P.c; }
        // (a slot is the same turned half round: taken the way this place is drawn out)
        float2 h1 = A ? p.b.h : Turn(p.b.h, p.twist);
        if (P.m <= 0.0 && dot(P.h, h1) < 0.0) P.h = -P.h;
        p.N = N;
        p.h = P.h; p.c = P.c; p.r = P.r; p.rh = P.hh; p.m = P.m; p.ff = P.ff;
        p.narrows = 6.0 * P.ff * (abs(p.b.r - P.r) + length(p.b.c - P.c) + length(p.b.h - P.h));
        p.hN = 1.0 / max(dot(N.h, N.h), 1e-3);
        p.shut = CbShut(0.5 * min(L, LN));
    }
}
// The chain of places round the way, at q (off the way, and along the trip): its room (> 0 inside), distance-like. ring: how near the rim of an
// opening in a wall the point is (0..1): there the sponge closes into a clean rolled lip.
float CbMacro(float3 q, CbPlace p, out float ring)
{
    ring = 0.0;
    float w = q.z, wa = w - p.s, wb = p.e - w, L = p.e - p.s, wn = p.first ? wa : wb;
    // Its own room. (Into a funnel it narrows to the passage itself, over less than half its length.)
    float xn = p.ff > 0.0 ? saturate(1.0 - wn * p.ff) : 0.0, in2 = xn * xn * (3.0 - 2.0 * xn);
    float in1 = smoothstep(0.0, 5.0, wn);                                      // (what lives in it is still at its ends, so it meets its neighbour there)
    float slope = xn * (1.0 - xn) * p.narrows;
    float R = p.b.r;
    float2 C = p.b.c, H = p.b.h;
    float hh1 = p.hh;
    if (p.kind == CB_CELLS)
    {
        // (a string of round cells some 7 u apart, each off to its own side, the walls between them leaning now this way, now that)
        float cells = max(1.0, floor(L / 7.0 + 0.5)), wl = wa + in1 * 0.65 * CbLean(float2(cos(0.13 * w + p.b.r * 9.0), sin(0.13 * w + p.b.r * 9.0)), q.xy, 0.045);
        float x = saturate(wl / L) * cells, ci = min(floor(x), cells - 1.0), s1 = sin(3.14159 * (x - ci)), a1 = TAU * frac(ci * 0.381966 + p.b.r * 7.3);
        float s2 = s1 * s1 * (3.0 - 2.0 * s1);
        // (the opening in each wall between them is a pill of its own, lying its own way, and the way slips through near its one end: so no two follow each other
        // alike or in line, as a row of rings would; some of these walls are all but gone)
        float wall = floor(x + 0.5);
        float3 g = frac(wall * float3(0.618034, 0.754878, 0.569840) + p.b.r * float3(5.1, 9.7, 3.3));
        float2 hw = p.b.h * CB_CELLEND, cw = float2(0.0, 0.0);
        float rw = 1.7;
        if (wall > 0.5 && wall < cells - 0.5)
        {
            float a2 = TAU * g.y, len = 1.7 + 1.5 * g.z;
            float2 ax = float2(cos(a2), sin(a2));
            rw = 1.65 + 1.7 * g.x * g.x;
            hw = ax * len;
            cw = ax * (0.65 * len) + float2(-ax.y, ax.x) * (0.8 * (rw - 1.6));
        }
        R = lerp(rw, p.b.r, s2);
        H = lerp(hw, p.b.h, s2);
        C = lerp(cw, float2(cos(a1), sin(a1)) * 2.0, s2);
        hh1 = 1.0 / max(dot(H, H), 1e-3);
        slope += 1.9 * smoothstep(0.0, 1.2, wn);                                 // (none at its ends: its neighbour knows nothing of it, and they must agree there)
    }
    else if (p.kind == CB_SQUEEZE)
    {
        // (a slot that twists as it goes, wandering a little from side to side)
        float f = saturate(wa / L);
        H = Turn(H, p.twist * f * f * (3.0 - 2.0 * f));
        C += (0.40 * in1) * float2(sin(0.61 * w + p.b.r * 9.0), sin(0.47 * w + p.b.r * 17.0));
        R += (0.20 * in1) * sin(0.83 * w + p.b.r * 31.0);
        slope += 0.65 * in1;
    }
    R = lerp(R, p.r, in2);
    C = lerp(C, p.c, in2);
    H = lerp(H, p.h, in2);
    float2 l;
    float rl = CbSlot(q.xy, C, H, in2 > 0.0 ? 1.0 / max(dot(H, H), 1e-3) : hh1, l);
    // (it is no true tube: a lobe winds along it; and it swells and narrows at random, as if carved by a terrain generator)
    float p1 = 0.21 * w;
    float2 cs = rl > 0.0 ? l / rl : float2(1.0, 0.0);
    R += in1 * (R * 0.075 * ((2.0 * cs.x * cs.y) * cos(p1) + (cs.x * cs.x - cs.y * cs.y) * sin(p1))
              + min(0.13 * p.b.r, 1.1) * sin(dot(q, float3(0.31, 0.17, 0.23)) + p.b.r * 5.0) * sin(dot(q, float3(-0.12, 0.29, 0.19)) + p.b.r * 11.0));
    // (as steep as it narrows along the way a step may go only so far; but deep in the rock its depth is told as it is, so the places meet without a seam)
    float room = R - rl;
    room *= lerp(1.0, 1.0 / sqrt(1.0 + slope * slope), smoothstep(-2.5, -0.3, room));
    float upA = 1.0 / sqrt(1.0 + dot(p.wA.xy, p.wA.xy)), upB = 1.0 / sqrt(1.0 + dot(p.wB.xy, p.wB.xy));
    float da = (wa + CbLean(p.wA.xy, q.xy, p.wA.z)) * upA, db = (wb - CbLean(p.wB.xy, q.xy, p.wB.z)) * upB;       // (how far inside the middle of each of its end walls)
    room = SmoothMin3(SmoothMin3(room, da - p.wA.w * upA, p.b.k), db - p.wB.w * upB, p.b.k);
    if (p.kind == CB_HALL)
    {
        // The huge body the way winds round, on the inside of its turn: a great stem from wall to wall, or an egg.
        float h1 = frac(p.b.r * 13.7), h2 = frac(p.b.r * 29.3), h3 = frac(p.b.r * 47.9), rb = 3.4 + 1.6 * h1;
        float2 v2 = q.xy - p.n * (2.4 + rb);
        float hi = dot(v2, float2(-p.n.y, p.n.x));
        float3 v = float3(dot(v2, p.n), hi * (h3 < 0.5 ? 0.12 : 0.75), (wa - L * (0.46 + 0.10 * h2)) * 0.72);
        room = SmoothMin3(room, length(v) - rb * (1.0 + 0.10 * sin(0.5 * hi) + (h3 < 0.5 ? min(0.004 * hi * hi, 0.25) : 0.0)), 1.6);
    }
    // The place beyond the nearer end, and the way through to it (asked for only as far as the sponge behind their walls reaches, CB_SHELL; and none of it
    // goes on past this place's middle, where the other end takes over: lim).
    float dN = p.first ? -da : -db, gN = p.first ? p.wA.w * upA : p.wB.w * upB, lim = min(CbShut(0.5 * L - wn), p.shut + wn);
    if (dN > -abs(gN) - CB_SHELL - 3.1)
    {
        float2 lN;
        float roomN = p.N.r - CbSlot(q.xy, p.N.c, p.N.h, p.hN, lN);
        room = SmoothMax(room, min(SmoothMin3(roomN, dN - gN, p.N.k), lim), 1.2);
        if (p.m > 0.0)
        {
            // Two membranes hanging in from two sides, one a little before the other: each a sheet some 0.8 u thick that leaves the way 1.8 u.
            float x = dot(q.xy, p.h) + 0.5 * sin(0.45 * dot(q.xy, float2(-p.h.y, p.h.x)) + p.m * 21.0), dw = p.first ? da : -db;      // (their edges wave)
            room = SmoothMin3(room, SmoothMax(abs(dw - p.m) - 0.4, 1.8 - x, 0.9), 0.8);
            room = SmoothMin3(room, SmoothMax(abs(dw + p.m) - 0.4, 1.8 + x, 0.9), 0.8);
        }
        if (gN > 0.0)
        {
            float out1 = CbSlot(q.xy, p.c, p.h, p.rh, lN) - p.r, dp = abs(dN);
            room = SmoothMax(room, min(SmoothMin3(-out1, gN + 2.6 - dp, 1.0), lim), 0.9);
            ring = saturate(0.5 * L - wn) * (1.0 - smoothstep(1.0, 4.0, dp)) * smoothstep(-1.2, 1.0, out1) * (1.0 - smoothstep(CB_RINGW, CB_RINGW + 2.5, out1));
        }
    }
    // The further spaces beside it, through their own openings.
    if (room < 2.5)
    {
        float own = room;
        for (int which = 0; which < 2; which++)
        {
            float4 at = which == 0 ? p.at0 : p.at1;
            if (abs(w - at.z) > at.w * 1.25 + 8.5 || at.w <= 0.0) continue;
            float3 from = CbAsideFrom(at, p.b);
            float3 v = q - at.xyz, l3 = v - float3(from.xy * clamp(dot(v.xy, from.xy) / dot(from.xy, from.xy), 0.0, 1.0), 0.0);        // (the opening runs from the place's middle to the cavern's)
            float out2 = length(l3) - from.z;
            float cave = SmoothMin3((at.w - length(v * float3(1.0, 1.0, 0.8))) * 0.95, min(wa, wb) - CB_SHELL - 0.5, 3.0);      // (closing well before its place ends)
            room = SmoothMax(room, SmoothMax(cave, min(-out2, CbShut(min(wa, wb))), 1.4), 0.9);
            ring = max(ring, in1 * (1.0 - smoothstep(1.0, 3.5, abs(own))) * smoothstep(-1.2, 1.0, out2) * (1.0 - smoothstep(CB_RINGW, CB_RINGW + 2.5, out2)));
        }
    }
    return room;
}
// At a fork the way not taken leaves the parting hall on the other side: a hall of its own, drawn out to one side, winding away out of sight (so it is never looked down
// end on, as rings within rings) and swelling as it goes, closing some 50 u on in a cavern. w: along the trip. Its room; out2: how far outside its rim. (Off our way
// by as much as ours has turned away from straight on, and somewhat more.) (Asked at every step of the march: one sine for all of it.)
#define CB_FORKAT 14.0      // how far into our turn the two ways part
float2 CbOtherAt(float w, out float2 up, out float wave)
{
    float x = max(w - CbForked.x, 0.0), u = min(x / CbForked.y, 1.0), on = max(x - CB_FORKAT, 0.0), ph = CbForked.x * 0.37;
    up = float2(-CbForked.w, CbForked.z) * CbForkUp;
    wave = sin(0.19 * on + ph) * smoothstep(4.0, 22.0, on);
    return CbForked.zw * (-1.4 * (CbForked.y * u * u * u * (1.0 - 0.5 * u) + max(x - CbForked.y, 0.0))) + up * ((frac(ph) < 0.5 ? -0.0045 : 0.0045) * on * on + 1.5 * wave);
}
float2 CbOtherOff(float w) { float2 up; float wave; return CbOtherAt(w, up, wave); }
float CbOtherWay(float2 q, float w, out float out2)
{
    float x = w - CbForked.x - CB_FORKAT, wave, open1 = smoothstep(2.0, 16.0, x);
    float2 up, v = q - CbOtherAt(w, up, wave);
    float al = dot(v, up);
    v -= up * clamp(al, -(0.8 + 1.4 * open1), 0.8 + 1.4 * open1);
    float room = 2.3 + 0.7 * sin(1.1 * al + 0.35 * x + CbForked.x) + 0.9 * open1 - 0.9 * wave + 3.6 * smoothstep(22.0, 40.0, x) - length(v);
    out2 = -room;
    return SmoothMin3(SmoothMin3(room * 0.75, x + 12.0, 2.0), 56.0 - x, 5.0);
}
// The beams across a place: a stem, a bridge: a limb of membrane past the way at off to one side (nrm), running across it there (run: nrm turned by
// a right angle; both are given, for one compiler gets the turn of a turn wrong) and leaning along the trip by lean, its middle at wm; rb: how thick,
// flaring towards the walls, bent a little along the way (never nearer to it) and swelling here and there, as a gut. acr: a measure across it, for the silk on it.
float CbBeam(float3 q, float2 nrm, float2 run, float off, float lean, float wm, float rb, float ph, out float acr)
{
    float3 ax = float3(run, lean) / sqrt(1.0 + lean * lean), v = q - float3(nrm * off, wm);
    float al = dot(v, ax), wave = sin(al * 0.42 + ph);
    v.z -= 0.35 * wave * saturate(1.6 - 0.2 * abs(al));
    al = dot(v, ax);
    float girth = 1.0 + 0.18 * wave + min(0.012 * al * al, 0.7);
    acr = 0.55 * dot(v.xy, nrm);
    return (length(v - ax * al) - rb * girth) * 0.8;
}
// How near the closest of a place's beams is (> 0 outside it): stems all through a forest, arches across a canyon, a mega bridge or two in the great
// places; none by its ends, and none ever within the clear way. room: the room round the point without them (one further off than that is let be).
// What it answers holds for a while: until the line of sight has gone as far as that, none need be asked for again (CbBeamLow, at CbBeamT along it).
static float CbBeamLow = 0.0, CbBeamT = 0.0;
float2 CbLeanTo(float2 n, float a) { return (n + a * float2(-n.y, n.x)) / sqrt(1.0 + a * a); }      // (turned by about a: small ones only)
float CbBeams(float3 q, CbPlace p, float room, out float acr)
{
    float best = 1e3, low = min(q.z - p.s, p.e - q.z) + 2.4;
    acr = 0.0;
    CbBeamLow = p.kind == CB_SQUEEZE || p.kind == CB_CELLS || p.kind == CB_SHAFT ? low : 0.0;
    if (p.kind == CB_SQUEEZE || p.kind == CB_CELLS || p.kind == CB_SHAFT || room < 1.7 - length(q.xy)) return best;    // (nor any where the wall is nearer than they can be)
    float step1 = p.kind == CB_FOREST ? 3.9 : (p.kind == CB_CANYON ? 9.0 : 15.0);
    float2 grain = p.kind == CB_CANYON ? normalize(p.b.h) : Turn(p.n, 1.2 * (frac(p.b.r * 17.3) - 0.5));   // (the stems of a forest stand much the same way)
    float c0 = floor((q.z - p.s) / step1 - 0.5);
    float3 h0 = frac(p.b.r * float3(171.3, 293.7, 411.9));                       // (the place's own numbers)
    for (int i = 0; i < 2; i++)
    {
        float c = c0 + float(i);
        float3 h = frac(h0 + c * float3(0.618034, 0.754878, 0.569840));     // (spread evenly from one to the next, so no two alike follow each other)
        float wm = p.s + (c + 0.5 + 0.4 * (h.y - 0.5)) * step1;
        if (h.x > (p.kind == CB_FOREST ? 0.92 : (p.kind == CB_CANYON ? 0.65 : 0.30 + 0.07 * BRANCHES)) || wm < p.s + 4.5 || wm > p.e - 4.5) continue;
        float far1 = abs(q.z - wm) - 1.8 - 0.15 * length(q.xy);                  // (no nearer than this, by how far along the way it stands)
        if (far1 > room + 1.2) { low = min(low, far1); continue; }
        float3 g = CbMore(h, 17.7);
        float rb, off;
        float2 nrm = grain * (h.z < 0.5 ? -1.0 : 1.0);
        if (p.kind == CB_FOREST) { rb = 0.28 + 0.55 * g.x * g.x; off = 2.0 + 1.25 * rb + 0.15 + (g.y < 0.6 ? 3.0 * g.y : 3.5 + 8.0 * (g.y - 0.6)); nrm = CbLeanTo(nrm, 0.7 * (g.z - 0.5)); }
        else if (p.kind == CB_CANYON) { rb = 0.35 + 0.6 * g.x; off = 2.0 + 1.25 * rb + 0.3 + 4.5 * g.y * g.y; nrm = CbLeanTo(nrm, 0.5 * (g.z - 0.5)); }
        else { rb = 0.6 + 0.8 * g.x; off = 2.0 + 1.25 * rb + 0.4 + 2.4 * g.y; nrm = Turn(nrm, TAU * g.z); }
        far1 = abs(dot(q.xy, nrm) - off) - 1.7;                                  // (nor than this, by how far across it)
        if (far1 > room + 1.2) { low = min(low, far1); continue; }
        float a1, d = CbBeam(q, nrm, float2(-nrm.y, nrm.x), off, 0.30 * (frac(g.x * 7.0) - 0.5), wm, rb, TAU * g.z, a1);
        if (d < best) acr = a1;
        best = SmoothMin3(best, d, 0.5);
    }
    // (only the two rows nearest are asked: never further on than to where the next might stand)
    float x = (q.z - p.s) / step1 - c0;
    best = min(best, max(min(2.3 - x, x + 0.3) * step1 - 1.1 - 0.15 * length(q.xy), 0.8));
    CbBeamLow = min(best, low);
    return best;
}

static float2 CbLead = float2(0.0, 0.0);   // how the way slants at the point last asked about (CbRoom)
static int CbBarIn = -99999;               // the route's bridge in the stretch last asked about: which stretch that is, and what stands in it (BridgeIn)
static float4 CbBar = float4(0.0, 0.0, 0.0, 0.0);
static float CbCovered = 0.0;       // how far Classic's clouds cover this tunnel by its ends: its finest is not seen through them, and there both are drawn
static float CbFar = 0.0;           // how far along the line of sight the point asked about is
// How wide the clear way is at w (none of the structure ever comes nearer to it, moving or not): the ship's own room in tight places, more in
// the great ones; and wider by a bridge of the route's (bridge: 1 where there is one), where the ship swerves aside (route.drift).
float CbClear(float w, CbPlace p, float bridge)
{
    float r = 1.40 + (p.kind == CB_SQUEEZE || p.kind == CB_CELLS ? 0.0 : 0.60) * smoothstep(2.0, 9.0, min(w - p.s, p.e - w));
    float x = w - (floor(w / STRETCH) + 0.5) * STRETCH;
    return max(r, 1.35 + 0.46 * bridge * exp(-x * x / 72.0));
}

// The shape: the room round q (off the way, and along the trip; > 0 open) in the place pl it lies in (CbEnter), the clear way round the way itself carved
// into it last. Nothing in it changes on a trip but its windows (CbPulse), and it is the same for everyone. info: x the places' own room (macro), y the sponge's,
// z the lip (the blend of the two; below 0: a beam), w the field the silk's fibres follow.
float CbShapeAt(float3 q, CbPlace pl, WormholeLook look, out float4 info)
{
    int seed = int(look.routeSeed + 0.5) * 131 + 7;
    float w = q.z, rr = length(q.xy), ring;
    int stretch1 = int(floor(w / STRETCH));
    if (stretch1 != CbBarIn) { bool two; CbBar.xyz = BridgeIn(stretch1, look, two); CbBar.w = two ? 1.0 : 0.0; CbBarIn = stretch1; }
    float3 bar = CbBar.xyz;
    bool crossed = CbBar.w > 0.5;
    float clear1 = CbClear(w, pl, abs(bar.z)), macro = CbMacro(q, pl, ring);
    // At a fork the other way.
    float xo = w - CbForked.x - CB_FORKAT;
    if (xo > -14.0 && xo < 64.0)
    {
        float out2, other = CbOtherWay(q.xy, w, out2);
        ring = max(ring, smoothstep(-13.0, -9.0, xo) * (1.0 - smoothstep(54.0, 62.0, xo)) * (1.0 - smoothstep(1.0, 3.5, abs(macro))) * smoothstep(-1.2, 1.0, out2) * (1.0 - smoothstep(CB_RINGW, CB_RINGW + 2.5, out2)));
        macro = SmoothMax(macro, other, 1.0);
    }
    float room = macro, lat = 9.0, lip = 0.0;
    if (macro < 1.4)
    {
        float3 wq = CbWarp(q);
        float iso = CbIso(q.z);
        float ig;
        float depth = max(-macro, 0.0);
        // The wall right round each opening closes into a clean rolled ring 2-3 u wide, the sponge resuming beyond; and the sponge closes near the
        // clear way, so the carve never slices its thin sheets into blades.
        float neckClose = CB_RING * ring;
        float nearCorr = 1.0 - smoothstep(clear1 + 0.2, clear1 + 2.0, rr);
        float isoW = CbIsoAt(q, 0.0, iso, ig);
        float riseR = (ig - 0.09) * CB_PRISE;
        // (a bound on how fast the level changes here: the rise, and the ring and the clear way's closing where they act)
        ig = 2.0 * (riseR + 0.07) + 0.17 + 1.4 * sqrt(ring) + 0.6 * nearCorr;
        float isoF = CB_PISO + 2.0 * (isoW - CB_ISO0 + riseR * depth + neckClose + 0.35 * nearCorr);
        float a = CbSchwarzG(wq, CB_PA, isoF, ig);
        float b = CbSchwarzG(CbFrameB(wq), CB_PB, isoF + CB_BISO, ig);
        // Where an A and a B void overlap they merge (one long opening), except in patches where the pair stays split by a thin septum
        // (one may burn while the other is dark: the reference's yin-yang pairs). The septum is the sheet where the two fields are equal.
        float sm = 0.5 + 0.40 * sin(dot(q, float3(0.21, 0.14, 0.09)) + 0.7) * sin(dot(q, float3(-0.11, 0.17, 0.15)) + 2.9);
        float sept = (abs(a - b) - lerp(-0.7, 0.10 + 0.22 * sm, smoothstep(0.3, 0.7, sm))) * 0.5;
        float ab = SmoothMin3(SmoothMax(a, b, CB_PK), sept, 0.10);
        // Giants and pills (closing with depth as the foam does).
        float g = CbGiantRoom(wq, seed, ab - 0.7 + 0.55 * (isoF - CB_PISO)) - 0.55 * (isoF - CB_PISO);
        float big = SmoothMax(ab, g, 0.7);
        // Terrain: the voids' outlines eroded by a smooth noise (its size scaled to theirs), so no opening is a clean circle.
        big += CbRough(wq) + CbPulse(q, CbClock(look));
        // The skin: within 2 u behind the chamber's wall only voids that open decisively cut through, so the bowl stays a continuous
        // sheet and its windows are real openings, not dimples.
        big -= CB_SKIN * (1.0 - smoothstep(0.3, CB_SKIND, depth));
        lat = SmoothMin3(big, CB_SHELL + macro, 1.2);
        // The roll where the wall turns into a window: wide and round for the giants, tighter for small ones.
        float wG = smoothstep(-0.3, 0.3, g - ab) * smoothstep(-1.2, -0.3, g), wAB = smoothstep(-0.3, 0.3, a - b);
        float kLip = lerp(lerp(CB_K * 0.78, CB_K * 1.05, wAB), CB_K * 1.45, wG);
        room = SmoothMax(macro, lat * 0.8, kLip);
        lip = max(kLip - abs(macro - lat * 0.8), 0.0) / kLip;
    }
    // The field the membrane's fibres follow: the sponge's own (its contours wrap each window and run along the stems), taken to its value outside
    // the sponge before the sponge stops being asked, so the fibres never jump there.
    float latS = lerp(lat, 9.0, smoothstep(1.0, 1.4, macro)), fib = latS;
    // The beams across it, over the sponge: the silk runs along them.
    {
        float acr = 0.0, beam = 1e3;
        if (CbBeamLow - 1.3 * abs(CbFar - CbBeamT) < room + 1.2) { beam = CbBeams(q, pl, room, acr); CbBeamT = CbFar; }
        // (and a strut where the route has a bridge, which the ship swerves round: on the side away from that swerve)
        if (bar.z != 0.0 && abs(w - (float(stretch1) + 0.5) * STRETCH - 2.0) < room + 6.0)
        {
            for (int b = 0; b < 2; b++)
            {
                if (b == 1 && !crossed) break;
                float2 across = b == 0 ? bar.xy : Turn(bar.xy, 0.52);
                float h1 = CbHash(stretch1, seed, 4 + b, 51), h2 = CbHash(stretch1, seed, 4 + b, 52), rb = 0.35 + 0.25 * h1, a1;
                float2 nrm = float2(across.y * bar.z, -(across.x * bar.z));
                float d = CbBeam(q, nrm, across * bar.z, 1.75 + 1.25 * rb + 0.5 + 0.8 * h2, 0.25 * (h2 - 0.5), (float(stretch1) + 0.5) * STRETCH + 4.0 * float(b), rb, 6.0 * h2, a1);
                if (d < beam) acr = a1;
                beam = SmoothMin3(beam, d, 0.5);
            }
        }
        if (beam < room + 1.2)
        {
            // (going over softly at both ends: where it ended at once the fibres would turn on the spot, and the sky in the wall be cut along a line)
            float on = saturate((room - beam) / 1.2 + 0.5), on1 = saturate((room - beam) / 2.4 + 0.5);
            on = on * on * (3.0 - 2.0 * on);
            fib = lerp(fib, acr, on1 * on1 * (3.0 - 2.0 * on1));
            lip = lerp(lip, -1.0, on);                 // (below 0: no lip, but a beam, which has its silk as the lips do)
            room = SmoothMin3(room, beam, 0.9);
        }
    }
    info = float4(macro, latS, lip, fib);
    return SmoothMax(room, clear1 - rr, 0.6);
}

// The room round a point as this viewer has it, p from the ship along the main line; arc: the stretch of the way (CbArcAt). The shape, drawn together towards the ends of this viewer's own trip; info as there. All in real radii.
float CbRoom(float3 p, CbPlace pl, CbArc arc, WormholeLook look, float backZ, float frontZ, out float4 info)
{
    float2 qc = p.xy - CbOnArcBy(arc, p.z, CbLead);
#ifdef TUNNEL_FAR
    const float kS = 1.0;
#else
    // Towards the tunnel's ends the whole chain narrows, windows, passages, bridges and its clear way with them (its cross-section drawn in, never
    // below Classic's tube: so no passage is ever narrower than the way carved through it), so it is still itself as it meets Classic's throat;
    // only the last stretch gives way to the plain tube.
    float toEnd = min(p.z - backZ, frontZ - p.z), wallC = TUNNEL_WALL * Neck(toEnd), kS = lerp(0.58, 1.0, smoothstep(14.0, 55.0, toEnd));
#endif
    float3 q = float3(qc / kS, p.z + look.path);
    float room = CbShapeAt(q, pl, look, info) * kS;
    info.xy *= kS;
#ifndef TUNNEL_FAR
    float rq = length(qc), plain = smoothstep(5.0, 18.0, toEnd);
    room = SmoothMax(lerp(wallC - rq, room, plain), wallC - rq, 0.6 * plain + 0.001);
#endif
    // This viewer's own picture: an eye that stands off from its ship (a third-person camera) never stands inside the structure, however tight the
    // place: a little room round it, widening towards the ship, is always open.
    if (CbEye.w > 0.0 && p.z > CbEye.z - 1.2 && p.z < max(CbEye.z, 0.0) + 1.2)
        room = SmoothMax(room, lerp(1.25, 0.65, saturate(dot(p, CbEye.xyz) / dot(CbEye.xyz, CbEye.xyz))) - length(p - CbEye.xyz * saturate(dot(p, CbEye.xyz) / dot(CbEye.xyz, CbEye.xyz))), 0.5);
    // And so is the line behind it on which its convoy flies (straight in the game, while the way here falls away from it): room for a ship there.
    if (p.z < 0.0 && p.z > -9.0) room = SmoothMax(room, 0.9 * smoothstep(-9.0, -7.0, p.z) - length(p.xy - CbDrift - CbNose.xy * (p.z / CbNose.z)), 0.4);
    return room;
}

// What is the same for the whole frame, or as good as the same one pixel on, is worked out by one of the four pixels of a quad and read by the others
// (a host without such reads has all four worked out by each). Only while all four are there: before anything has branched, or where all branch alike.
#ifdef HOST_QUAD
#define CB_FOUR(make, a, b, c, d) { float4 own4 = make(QuadMine); CbQuadShare(own4, a, b, c, d); }
void CbQuadShare(float4 own, out float4 a, out float4 b, out float4 c, out float4 d)
{
    float4 x = QuadReadAcrossX(own), y = QuadReadAcrossY(own), z = QuadReadAcrossDiagonal(own);
    bool odd = (QuadMine & 1) != 0, low = QuadMine > 1;
    float4 h0 = odd ? x : own, h1 = odd ? own : x, v0 = odd ? z : y, v1 = odd ? y : z;
    a = low ? v0 : h0; b = low ? v1 : h1; c = low ? h0 : v0; d = low ? h1 : v1;
}
// Something of two kinds, half the four having worked out one and half the other (CB_AOMINE): both together, from those who met the same wall (same, one of
// each kind at least, or else this pixel's own stands for the other).
float4 CbBoth(float4 own, float4 same)
{
    float4 a, b, c, d;
    CbQuadShare(own, a, b, c, d);
    float2 many = float2(same.x + same.w, same.y + same.z);
    return (many.x > 0.0 ? (a * same.x + d * same.w) / many.x : own) + (many.y > 0.0 ? (b * same.y + c * same.z) / many.y : own);
}
#else
#define CB_FOUR(make, a, b, c, d) { a = make(0); b = make(1); c = make(2); d = make(3); }
#endif

// The heart of a place: a lamp off the way in its wider part, lit while the eye is far enough off and dimming as it nears, so the light is always
// a place ahead (none ever pops); its light gets out only through the passages at the place's ends. i: which of the noted places; we: where the eye
// is along the trip. hq: where it stands (off the way, along the trip). aside: whether it burns in a further space beside the place (there it burns on as the eye goes by).
float CbHeartAt(int i, int seed, float we, out float3 hq, out bool aside)
{
    int id = CbId(i), kind = id & 7;
    float s = CbBegin(i), e = CbBegin(i + 1);
    hq = float3(0.0, 0.0, lerp(s, e, CB_HEARTAT));
    float ahead = hq.z - we;
    float strong = kind == CB_SQUEEZE ? 0.25 : (kind == CB_CELLS ? 0.40 : (kind == CB_SHAFT || kind == CB_CANYON ? 0.65 : 1.1));   // (the nearer its walls, the less)
    aside = CbHeartAside(id, e - s, seed);
    if (aside) return 1.2 * smoothstep(-26.0, -10.0, ahead) * (1.0 - smoothstep(48.0, 64.0, ahead));
    return strong * (smoothstep(15.0, 30.0, ahead) * (1.0 - smoothstep(48.0, 64.0, ahead)) + 0.45 * smoothstep(16.0, 32.0, -ahead) * (1.0 - smoothstep(40.0, 58.0, -ahead)));
}
// How far off the way it stands: a little to one side of it, or in the further space beside the place, its light falling in through that opening. core: how
// much of a lamp there is to see (in some places it is only a glow in the gas).
float2 CbHeartIn(int id, int seed) { return 1.6 * CbTurnWay(id, seed); }
float2 CbHeartOff(int i, int seed, bool aside, WormholeLook look, out float core)
{
    int id = CbId(i);
    core = CbHash(id >> 3, seed, 3, 27) < 0.08 ? 0.0 : 1.0;
    float2 n = CbTurnWay(id, seed);
    if (!aside) return 1.6 * n;
    float L = CbBegin(i + 1) - CbBegin(i);
    return CbAside(id, 1, CbBegin(i), L, CbShapeOf(id, L, n, seed), n, seed).xy;
}
// How much of a light at lq reaches qp through the passage P at wb between them (soft on its rim), never through the wall round it.
float CbThrough(float3 qp, float3 lq, float wb, CbPass P)
{
    if (P.g < 0.0 && P.f <= 0.0) return 1.0;
    float s = saturate((wb - qp.z) / (abs(lq.z - qp.z) < 1e-3 ? 1e-3 : lq.z - qp.z));
    float2 l;
    return 1.0 - smoothstep(P.r - 0.6, P.r + 1.2, CbSlot(lerp(qp.xy, lq.xy, s), P.c, P.h, P.hh, l));
}
// How narrow it is at w (0 in the great places, 1 in the tight ones, going over softly where they meet): there more of the wells burn, so the walls
// that slide by close are alive with light.
float CbNarrowKind(int id) { int kind = id & 7; return kind == CB_SQUEEZE || kind == CB_CELLS || kind == CB_CANYON || kind == CB_SHAFT ? 1.0 : 0.0; }
float CbNarrow(CbPlace p, float w)
{
    float own = CbNarrowKind(p.kind);
    return own + 0.5 * (CbNarrowKind(CbId(p.first ? max(p.i - 1, 0) : p.i + 1)) - own) * (1.0 - smoothstep(0.0, 5.0, p.first ? w - p.s : p.e - w));
}

float3 CbFrameBBack(float3 v) { return float3(0.36 * v.x - 0.80 * v.y + 0.48 * v.z, 0.48 * v.x + 0.60 * v.y + 0.64 * v.z, -0.80 * v.x + 0.60 * v.z); }

// The colour spec's tone curve (Hable, white 11.2) carried over to the host's (its ACES fit, which AsMade undoes), so the spec's
// numbers hold as given.
float3 CbHable(float3 x) { return (x * (0.15 * x + 0.05) + 0.004) / (x * (0.15 * x + 0.50) + 0.06) - 0.02 / 0.30; }
float3 CbToHost(float3 x)
{
    float3 y = min(max(CbHable(max(x, float3(0.0, 0.0, 0.0))), float3(0.0, 0.0, 0.0)) / 0.72513, float3(0.935, 0.935, 0.935));
    float3 a = 2.51 - 2.43 * y, b = 0.03 - 0.59 * y, c = -0.14 * y;
    return (-b + sqrt(b * b - 4.0 * a * c)) / (2.0 * a);
}

// Fine lines a few pixels apart at any distance: the contours of a field (x), spaced by the pixel footprint (two octaves blended),
// broken into fibres of uneven length and brightness by a noise value (fr, 0..1).
float CbLines(float x, float spacing, float fr, float wob)
{
    float L = log2(max(spacing, 1e-4) / 0.01), o = floor(L), f = L - o;
    float s1 = 0.01 * exp2(o);
    // (each octave's lines wander by a share of their own spacing, so they bend, merge and part the same at any distance; both the same way,
    // so as one octave hands over to the next nothing jumps)
    float a = abs(frac(x / s1 + 0.37 * fr + 1.7 * wob) - 0.5) * 2.0, b = abs(frac(x / (2.0 * s1) + 0.37 * fr + 1.7 * wob) - 0.5) * 2.0;
    float w = 0.62 + 0.20 * fr;                                     // (some fibres thicker)
    return lerp(smoothstep(w, 0.97, a), smoothstep(w, 0.97, b), f) * smoothstep(0.05, 0.45, fr);
}

// ---- Thin lightning, now and then, far off in the walls' pockets and across the chambers ahead; in the dark passage some strike at the
// ship. Time is cut into slots (on Citizen's clock, the trip's, so everyone aboard sees the same bolts); in each, a bolt may fire (hash of the
// slot), anchored to where the ship was when it fired, so it never jumps. In the blue none ever crosses the clear way round the flight line;
// none burns at or past an end. Returns how bright it is now (0: none); a, b: its ends; strike: 1 if it runs to the ship.
float CbBoltAt(int k, WormholeLook look, int seed, float tc, float we, float backZ, float frontZ, out float3 a, out float3 b, out float strike)
{
    a = float3(0.0, 0.0, 0.0); b = float3(0.0, 0.0, 1.0); strike = 0.0;
    float span = lerp(1.15, 0.80, STORM) + 0.27 * float(k);
    float u = tc / span + 0.37 * float(k);
    int n = int(floor(u));
    if (CbHash(n, k, seed, 61) > lerp(0.26, 0.62, STORM) + 0.04 * BRANCHES) return 0.0;
    float age = (frac(u) - 0.55 * CbHash(n, k, seed, 62)) * span;              // seconds since it struck
    float life = 0.16 + 0.16 * CbHash(n, k, seed, 63);
    if (age < 0.0 || age > life) return 0.0;
    // (a triple strobe, as lightning flickers)
    float flick = exp(-age * 9.0) + 0.7 * exp(-abs(age - 0.09) * 40.0) + 0.45 * exp(-abs(age - 0.17) * 50.0);
    float bright = min(flick, 1.2) * (age < 0.015 ? age / 0.015 : 1.0);
    float w0 = look.path - age * TUNNEL_FLOW;                                    // (where the ship was as it fired)
    float h1 = CbHash(n, k, seed, 65), h2 = CbHash(n, k, seed, 66), h3 = CbHash(n, k, seed, 67), h4 = CbHash(n, k, seed, 68);
    // (a and b: off the way, and along the trip; CitizenTo finds where they stand from the eye)
    bool atShip = STORM > 0.5 && k == 0 && h4 < 0.30;
    float zs = 1.4 + 1.2 * h3, th = TAU * h1;
    float wb = atShip ? we + zs + 5.0 + 6.0 * h2 : w0 + 14.0 + 16.0 * h2;
    int at = CbPlaceAt(wb, 0), id = CbId(at);
    float from = CbBegin(at), to = CbBegin(at + 1);
    CbShape s = CbShapeOf(id, to - from, CbTurnWay(id, seed), seed);
    float2 out1 = float2(cos(th), sin(th)), side = s.h * (2.0 * h3 - 1.0);
    if (atShip)
    {
        // At the ship (about one strike every 3-5 s): from the wall of this place, a few ship lengths ahead, to the hull just ahead of the eye.
        a = float3(s.c + side + out1 * (s.r - 0.2), wb);
        b = float3(out1 * 0.35, look.path + zs);
        strike = 1.0;
        return bright * 1.2;
    }
    // Far off, 14-30 u ahead of where the ship was: arcing over the wall of the place there and down into its wells, or (now and then) across its
    // far space (in the blue, kept off the flight line); never near the ship.
    float wb2 = wb, th2 = th, f1 = 0.90, f2 = 0.97;
    if (h4 < 0.78) { th2 = th + (h3 - 0.5) * 1.6; wb2 = wb + (h3 - 0.5) * 9.0 + 2.0; f2 = 0.97 + 0.22 * h4; }
    else { th2 = th + 2.3 + 1.4 * h2; wb2 = wb + 6.0 + 8.0 * h3; f1 = 0.92; f2 = 0.92; }
    wb2 = clamp(wb2, from + 1.0, to - 1.0);                             // (both ends in one place)
    float2 c = s.c + side, ea = c + out1 * (s.r * f1), eb = c + float2(cos(th2), sin(th2)) * (s.r * f2);   // (off the way)
    if (STORM < 0.5)
    {
        // (the bolt moved out from the flight line until its straight way keeps off the clear way; any stroke that still wanders into it is faded
        // there by CbBoltGlow. Never pushed out through the wall: each end stays within 0.95 of the place's own radius)
        float2 dab = eb - ea;
        float2 m = ea + dab * saturate(-dot(ea, dab) / max(dot(dab, dab), 1e-6));
        float lm = length(m), push = max(CB_CORR + 1.5 - lm, 0.0);
        float2 o1 = lm > 1e-3 ? m / lm : float2(1.0, 0.0);
        float2 pa = ea + o1 * push - c, pb = eb + o1 * push - c;
        ea = c + pa * min(1.0, 0.95 * s.r / max(length(pa), 1e-3));
        eb = c + pb * min(1.0, 0.95 * s.r / max(length(pb), 1e-3));
    }
    a = float3(ea, wb);
    b = float3(eb, wb2);
    if (min(wb, wb2) < look.path + backZ + 2.0 || max(wb, wb2) > look.path + frontZ - 2.0) return 0.0;
    return bright;
}
// A bolt's corner i of 24 along its channel, crooked at three scales (most mid-way): side1, side2 across it, by up to amp.
float3 CbBoltCorner(float3 a, float3 b, float3 side1, float3 side2, float amp, int id, int i)
{
    if (i >= 24) return b;
    float u = float(i) / 24.0;
    float2 off = float2(CbHash(id, i, 3, 71), CbHash(id, i, 3, 72)) * 0.035 + float2(CbHash(id, i / 3, 3, 73), CbHash(id, i / 3, 3, 74)) * 0.07
               + float2(CbHash(id, i / 7, 3, 77), CbHash(id, i / 7, 3, 78)) * 0.12 - 0.1125;
    return lerp(a, b, u) + (side1 * off.x + side2 * off.y) * amp * sin(3.14159 * u);
}
// The bolt's light along the eye's ray: a jagged channel of 24 strokes, and two forks of 5 rooted on random corners of it, a pixel or two wide at any
// distance with a soft halo; hidden by whatever wall stands before it. A strike (which runs toward the eye, foreshortened) wanders less, so it never folds
// into a scribble. Channel and forks are each asked for only where the line of sight comes near enough to see their halo.
float CbBoltGlow(float3 o, float3 rd, float T, float3 a, float3 b, int id, float pixA, float strike, float2 wa, float2 wb)
{
    float3 e0 = b - a;
    float L = length(e0);
    // (how near the straight way from a to b comes to the line of sight: the channel lies within 0.16 L of it, the forks within 0.36 L)
    float sa = dot(a - o, rd), sb = dot(b - o, rd), forks = 0.36 * L;
    if (min(sa, sb) - forks >= T + 0.3) return 0.0;
    float3 s0 = o - a;
    float B0 = dot(rd, e0), E0 = dot(e0, s0);
    float3 q0 = a + e0 * saturate((E0 - B0 * dot(rd, s0)) / max(dot(e0, e0) - B0 * B0, 1e-6)) - o;
    float off0 = length(q0 - rd * dot(q0, rd)) - 45.0 * max(pixA * (max(sa, sb) + forks) * 0.8, 0.002);
    if (off0 > forks) return 0.0;
    float3 side1 = normalize(cross(e0, float3(0.31, 0.77, 0.55))), side2 = normalize(cross(e0, side1));
    float amp = lerp(1.0, 0.45, strike) * L, glow = 0.0;
    float3 prev = a, d1 = e0;
    for (int i = off0 > 0.16 * L ? 25 : 1; i <= 34; i++)
    {
        bool branch = i > 24, first = i <= 29;
        int vi = branch ? (first ? i - 24 : i - 29) : i;
        float3 pnt;
        if (!branch) pnt = CbBoltCorner(a, b, side1, side2, amp, id, i);
        else
        {
            if (vi == 1)
            {
                int root = first ? 4 + int(6.0 * CbHash(id, 1, 3, 76)) : 12 + int(7.0 * CbHash(id, 2, 3, 76));
                prev = CbBoltCorner(a, b, side1, side2, amp, id, root);
                d1 = normalize(normalize(prev - CbBoltCorner(a, b, side1, side2, amp, id, root - 1)) * 0.8 + (first ? side1 : -side2) * (0.45 + 0.5 * CbHash(id, first ? 1 : 2, 3, 75)));
            }
            pnt = prev + d1 * L * 0.035 + (side1 * (CbHash(id, vi + (first ? 40 : 60), 3, 71) - 0.5) + side2 * (CbHash(id, vi + (first ? 40 : 60), 3, 72) - 0.5)) * L * 0.025;
        }
        // nearest approach of the eye's ray to the stroke prev..pnt
        float3 e = pnt - prev, w0 = o - prev;
        float B = dot(rd, e), C = max(dot(e, e), 1e-6), D = dot(rd, w0), E = dot(e, w0);
        float uS = saturate((E - B * D) / max(C - B * B, 1e-6));
        float3 q1 = prev + e * uS;
        float sR = max(dot(q1 - o, rd), 0.0);
        float dist = length(o + rd * sR - q1);
        float wpx = max(pixA * sR * 0.8, 0.002);
        float vis = smoothstep(0.0, 0.5, T - sR + 0.3);
        // (in the blue nothing of it within the clear way round the flight line: the way taken straight between its ends, wa and wb)
        if (STORM < 0.5) vis *= smoothstep(CB_CORR - 0.4, CB_CORR + 0.8, length(q1.xy - lerp(wa, wb, saturate(dot(q1 - a, e0) / max(dot(e0, e0), 1e-6)))));
        float taper = branch ? 0.55 * (1.0 - 0.15 * float(vi)) : 1.0;
        glow += vis * (exp(-dist * dist / (wpx * wpx * 1.4)) + (0.06 - 0.035 * strike) * exp(-dist / (wpx * 7.0))) * taper;
        prev = pnt;
    }
    return glow;
}


// The angle (0..pi) of a way that goes x along and y up, y never below 0, to a thousandth or so (cheaper than atan).
float CbAngle(float y, float x)
{
    float ax = abs(x), r = min(ax, y) / max(max(ax, y), 1e-9), s = r * r;
    float a = ((-0.0464964749 * s + 0.15931422) * s - 0.327622764) * s * r + r;
    if (y > ax) a = 1.5707963 - a;
    return x < 0.0 ? 3.1415927 - a : a;
}
// A light in the thin gas, v from the eye. x: how much of its view the line of sight's first T units fill (an angle, 0..pi), y: how near the line
// passes it. The gas between shines toward the eye by the first over the second (closed form, so walls hide it).
float2 CbGas(float3 v, float3 rd, float T)
{
    float b = dot(v, rd), d2 = dot(v, v), h = sqrt(max(d2 - b * b, 1e-4));
    return float2(CbAngle(T * h, d2 - b * T), h);
}

// The silky streaks down a lit well: a noise drawn out toward its lamp. c: where the point is beside the axis of the lamp's throat, the same from
// both voids that joins, so the streaks run on from one into the next and hold still on the wall.
float CbStreak(float2 c)
{
    float r = length(c);
    return Cloud(float3(c / max(r, 0.3) * 1.6, r * 0.25) + float3(0.13, 0.71, 0.37));
}
// The two strongest lamps so far (x: how strong, yz: c of CbStreak).
void CbStrongest(float3 lamp, inout float3 one, inout float3 two)
{
    if (lamp.x > one.x) { two = one; one = lamp; }
    else if (lamp.x > two.x) two = lamp;
}
// Three lamps at once (a column each). What each gives (x of its light: the crescent hugging its throat, white by it, on the side that leans to the
// way ahead, falling off fast up the bowl, and a soft fill), and what is seen of the lamp itself where the line of sight passes it: a small white core
// (never under 1.5 pixels) with a fringe, hidden whole by any wall before it.
// d2: how far off, squared; va: that along its throat's axis; vw, wa: the same of the way ahead; vr: along the line of sight; pw: how strong it burns.
float3 CbLampLight(float3 d2, float3 dl, float3 va, float3 vw, float3 wa, float3 vr, float3 pw, float3 win, float t, float pixA, inout float core)
{
    float3 cres = smoothstep(-0.25, 0.55, (va * wa - vw) / sqrt(max((d2 - va * va) * (1.0 - wa * wa), 1e-6)));
    float3 b = t + vr, rc = max(1.6 * pixA * b, 0.15), rc2 = rc * rc, cr = rc2 / (max(d2 - vr * vr, 1e-6) + rc2);
    core += dot(pw * sqrt(win) * cr * sqrt(cr) * rc2 / 0.0225, smoothstep(-0.35, 0.15, -vr) * step(0.0, b) * (0.35 + 0.65 * cres));
    return pw * win * (CB_KW * 1.6 / (d2 + 0.05) * exp(-CB_FALL * dl) * (0.15 + 0.85 * cres) + CB_FILL / (d2 + 2.0) * (0.4 + 0.6 * cres));
}
// (a lamp burns only well behind the chamber's wall, and not past the sponge's end)
float3 CbLampDepth(float3 depth1) { return smoothstep(0.4, 1.4, depth1) * (1.0 - smoothstep(CB_SHELL - 1.5, CB_SHELL - 0.3, depth1)); }

// The wells' lamps. The void a lattice holds round a point (its nearest node) has six necks, throats into the next voids; one in so many holds a
// lamp, a little into one of the two voids it joins. A lamp lights its own void and the one beyond its throat (both hold it), so a lit throat glows
// from the space beyond; its light fades out toward the void's other faces, where the point would change voids, so no seam ever shows. The small
// voids' lattice burns more often: small windows are mostly lit, big ones mostly dark.
// Asked three at a time, those toward +x, +y, +z and those toward -x, -y, -z of their lattice, in its own frame: there each lamp stands on an axis of its
// own, and the three are the three columns of the same few sums.
// into: the way into the wall; from: adds up where the light comes from; Ew: how much falls on the wall, near: how much would if it faced it.
void CbWells(float3 wq, float2 lead, float narrow, float3 n, float3 ray, float3 into, float3 ahead, float t, float dd, float pixA, int seed, float dither, inout float3 from, out float Ew, out float near, out float streak, inout float core)
{
    float3 uB = CbFrameB(wq), cA = cos(TAU / CB_PA * wq), cB = cos(TAU / CB_PB * uB);
    float wA = smoothstep(-0.5, 0.5, cA.x + cA.y + cA.z - (cB.x + cB.y + cB.z - CB_BISO));   // (which lattice's void the wall belongs to: a lamp lights only its own lattice's walls)
    float3 one = float3(0.0, 0.0, 0.0), two = float3(0.0, 0.0, 0.0);
    // (all hangs on the way, which slants by lead: a lamp v off in the lattice's space truly lies at v.xy + lead * v.z: so each way it is measured along is turned
    // the other way instead, once for all of them)
    n.z += dot(lead, n.xy); ray.z += dot(lead, ray.xy); ahead.z += dot(lead, ahead.xy);
    float lead2 = dot(lead, lead);
    Ew = 0.0; near = 0.0;
    // (only the lattice the wall belongs to is asked, the same two rounds for every pixel; where the two meet each has faded out)
    bool small1 = wA < 0.5;
    float mine = smoothstep(0.5, 0.75, max(wA, 1.0 - wA));
    for (int g = 0; g < 2 - int(dither * 0.5); g++)
    {
        float sd = g == 0 ? 1.0 : -1.0, period = small1 ? CB_PB : CB_PA, share0 = small1 ? CB_SHB + 0.06 * BRANCHES : CB_SHA + 0.03 * BRANCHES, share = share0 + 0.015 + 0.105 * narrow;   // (more of them burn in the narrow places)
        float3 u = small1 ? uB / CB_PB : wq / CB_PA, N = floor(u + 0.5), l = u - N, a = abs(l);
        int x = int(N.x), y = int(N.y), z = int(N.z), m = sd < 0.0 ? 1 : 0, slot = (small1 ? 91 : 90) + seed;
        float3 h = float3(CbHash(x - m, y, z * 3, slot), CbHash(x, y - m, z * 3 + 1, slot), CbHash(x, y, (z - m) * 3 + 2, slot));
        float3 pw = (0.6 + 0.8 * h / share) * (1.0 - smoothstep(share - 0.03, share, h));
        float3 win = smoothstep(-0.5, -0.28, l * sd) * smoothstep(0.5, 0.30, max(a.yxx, a.zzy));
        if (dot(pw, win) <= 0.0) continue;
        float3 hs = float3(CbHash(x - m, y, z * 3, slot + 7), CbHash(x, y - m, z * 3 + 1, slot + 7), CbHash(x, y, (z - m) * 3 + 2, slot + 7));
        float3 s = 0.5 * sd + CB_LOFF * (2.0 * step(0.5, hs) - 1.0);   // where each stands along its axis
        float3 nf = small1 ? CbTurnB(n) : n, rf = small1 ? CbTurnB(ray) : ray, lf = small1 ? CbTurnB(into) : into, wf = small1 ? CbTurnB(ahead) : ahead;
        pw *= CbLampDepth(dd + (s * lf - dot(l, lf)) * period);
        float3 zf = small1 ? CbTurnB(float3(0.0, 0.0, 1.0)) : float3(0.0, 0.0, 1.0), xf = small1 ? CbTurnB(float3(lead, 0.0)) : float3(lead, 0.0);
        float3 vz = (s * zf - dot(l, zf)) * period, vx = (s * xf - dot(l, xf)) * period;
        float3 va = (s - l) * period, d2 = max((dot(l, l) + s * (s - 2.0 * l)) * period * period + vz * (2.0 * vx + lead2 * vz), 1e-4), dl = sqrt(d2);
        float3 e = CbLampLight(d2, dl, va, (s * wf - dot(l, wf)) * period, wf, (s * rf - dot(l, rf)) * period, pw, win, t, pixA, core) * mine;
        near += e.x + e.y + e.z;
        e *= saturate((s * nf - dot(l, nf)) * period / dl * 0.9 + 0.1);
        Ew += e.x + e.y + e.z;
        float3 give = e / dl, sum = (s * give - l * (give.x + give.y + give.z)) * period;
        from += small1 ? CbFrameBBack(sum) : sum;
        // (each lamp's own two ways across its axis)
        float3 k1 = small1 ? float3(0.99641, 0.99683, 0.72930) : float3(-0.64980, 0.68095, -0.73617), k2 = small1 ? float3(0.08468, -0.07947, 0.68415) : float3(0.76010, -0.73234, 0.67680);
        float3 k3 = small1 ? float3(0.08468, -0.07947, -0.68415) : float3(-0.76010, -0.73234, -0.67680), k4 = small1 ? float3(-0.99641, -0.99683, 0.72930) : float3(-0.64980, -0.68095, -0.73617);
        float3 c1 = (k1 * l.yxx + k2 * l.zzy) * period, c2 = (k3 * l.yxx + k4 * l.zzy) * period;
        CbStrongest(float3(e.x, c1.x, c2.x), one, two);
        CbStrongest(float3(e.y, c1.y, c2.y), one, two);
        CbStrongest(float3(e.z, c1.z, c2.z), one, two);
    }
    // (a giant's or a pill's lamp, rarely lit: deep at its far end)
    float3 N1 = floor(CbFrameG(wq) / CB_PG + 0.5);
    if (CbHash(int(N1.x), int(N1.y), int(N1.z), 39 + seed) < 0.30 + 0.02 * BRANCHES)
    {
        float gk;
        float4 gcell;
        float3 gax;
        float gf = CbGiant(wq, seed, gk, gcell, gax);
        if (gk > 0.5 && gcell.w > 0.5 && gf > -2.0)
        {
            float3 e = CbFrameGBack(gax);
            e *= dot(e, into) > 0.0 ? 1.0 : -1.0;
            float3 v = CbFrameGBack(gcell.xyz - CbFrameG(wq)) + e * (gk > 1.5 ? 2.6 : 1.8);
            float d2 = dot(v, v), dl = sqrt(d2);
            float pw = 1.6 * CbLampDepth(float3(dd + dot(v, into), 0.0, 0.0)).x;
            float e1 = CbLampLight(float3(d2, 1.0, 1.0), float3(dl, 1.0, 1.0), float3(dot(v, e), 0.0, 0.0), float3(dot(v, ahead), 0.0, 0.0), float3(dot(e, ahead), 0.0, 0.0), float3(dot(v, ray), 0.0, 0.0),
                                   float3(pw, 0.0, 0.0), float3(smoothstep(-1.0, 0.0, gf), 0.0, 0.0), t, pixA, core).x;
            near += e1;
            e1 *= saturate(dot(n, v) / dl * 0.9 + 0.1);
            Ew += e1;
            from += v * (e1 / dl);
            e *= dot(e, float3(0.31, 0.52, 0.79)) < 0.0 ? -1.0 : 1.0;
            float3 s1 = normalize(cross(e, float3(0.57, 0.62, 0.53)));
            CbStrongest(float3(e1, -dot(v, s1), -dot(v, cross(e, s1))), one, two);
        }
    }
    // (blended as the second comes up to the first: where two give alike no seam is left)
    streak = one.x > 0.0 ? lerp(CbStreak(one.yz), CbStreak(two.yz), 0.5 * smoothstep(0.5, 1.0, two.x / max(one.x, 1e-6))) : 0.5;
}

#ifdef HOST_QUAD
#define CB_KEEPLOOP [loop]
#define CB_HEARTS 2
#define CB_AOTAPS 2               // the occlusion's two taps shared over the quad
#define CB_AOMINE ((QuadMine ^ (QuadMine >> 1)) & 1)
#else
#define CB_KEEPLOOP
#define CB_HEARTS 3
#define CB_AOTAPS 1
#define CB_AOMINE 0
#endif
#ifndef HOST_SKY_MEAN
// How bright the whole sky is on average: its six faces' smallest mips.
float CbSkyMean()
{
    float mean = 0.0;
    for (int i = 0; i < 6; i++)
    {
        float sg = (i & 1) == 0 ? 1.0 : -1.0;
        float3 way = i < 2 ? float3(sg, 0.0, 0.0) : i < 4 ? float3(0.0, sg, 0.0) : float3(0.0, 0.0, sg);
        mean += dot(FarSkyLight(way, float3(4.0, 4.0, 4.0), float3(4.0, -4.0, 4.0)), float3(0.25, 0.45, 0.30)) / 6.0;
    }
    return mean;
}
#endif
float CbPow4(float x) { x *= x; return x * x; }
float CbPow16(float x) { return CbPow4(CbPow4(x)); }
float3 CitizenTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, out float clear, out float seen)
{
    clear = 0.0; seen = 0.0;
#ifndef HOST_PIXEL
    // How far off the middle of the view this pixel looks (the cosine), and how much of the view's plane, one off, it spans: from the pinhole's own derivatives.
    float3 rdx0 = ddx(ray), rdy0 = ddy(ray);
    float dc = max(length(cross(rdx0, rdy0)), 1e-12), sab = max((dot(rdx0, rdx0) + dot(rdy0, rdy0)) / dc, 2.0), cos0 = 0.5 * (sab - sqrt(max(sab * sab - 4.0, 0.0)));
    float2 px0 = float2(cos0, sqrt(dc / (cos0 * cos0 * cos0)));
#endif
    float tc = CbClock(look);
    // The way ahead (or behind) noted, and the ship flown along it: the eye and its line of sight from here on in the trip's own measure (z along its main
    // line, from the ship's place on the way).
    int seed = int(look.routeSeed + 0.5) * 131 + 7;
#ifdef HOST_QUAD
    bool ahead1 = QuadReadLaneAt(ray.z, 0) >= 0.0;          // (the four of a quad look the same way, so they note the same)
#else
    bool ahead1 = ray.z >= 0.0;
#endif
    CbNote(look.path + origin.z, ahead1, seed, look, backZ, frontZ);
    CbFlyRound(origin, ray, route, look, min(-backZ, frontZ));
    float we = origin.z + look.path;
    CbEye = float4(origin - float3(CbDrift, 0.0), 0.0);
    CbEye.w = dot(CbEye.xyz, CbEye.xyz) > 0.49 ? 1.0 : 0.0;
    CbOut = float3(0.0, 0.0, 0.0);
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    float tEnd = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z + lip / abs(ray.z) : 1e6;
    if (tEnd <= 0.0) tEnd = 1e6;
    // (the walls draw together towards an end over its last 55 u: one that is told only now, from 102 u, brings that along from beyond its place, or every wall far ahead
    // moved in that very frame)
    float backR = backZ - 55.0 * smoothstep(60.0, 102.0, -backZ), frontR = frontZ + 55.0 * smoothstep(60.0, 102.0, frontZ);
    // One loop: the march, then (once it meets the wall) seven taps there: 4 for the normal (and, their mean, what the point is), 3 for
    // the occlusion along the normal (and before them, on a sheet of the sponge that may be all but open, one on along the ray). So the
    // room is inlined once (and [loop] in the game keeps it so).
    float t = 0.05;
    bool hit = false;
    float4 info = float4(0.0, 0.0, 0.0, 0.0);
    int steps = 0, tap = -1;
    float3 pHit = origin, nAcc = float3(0.0, 0.0, 0.0), gAcc = float3(0.0, 0.0, 0.0), lAcc = float3(0.0, 0.0, 0.0);
    float aoAcc = 0.0;
    CbPlace pl = CbNowhere();
    CbArc arc = CbArcAt(origin.z, look);
    float dHit = 0.0, dLast = 0.0, sLast = 0.0;   // (the over-relaxed march: the room at the last step, and how far that step went; 0: none to go by)
    // (first on through the clear way round the ship, which is always open, for a few sums a step, till near its edge)
    for (int e = 0; e < 6 - int(look.dither * 0.5) && min(-backZ, frontZ) > 75.0; e++)
    {
        float3 pos = origin + ray * t;
        float2 v = ray.xy - CbSlope(arc, pos.z) * ray.z;
        float d = 1.38 - length(pos.xy - CbOnArc(arc, pos.z));
        if (d < 0.35 || CbPast(arc, pos.z)) break;
        t += d / max(sqrt(dot(v, v) + ray.z * ray.z), 0.9);
    }
    float detail = DETAIL * (1.0 - CbCovered), coarse = CB_MEET + CB_COARSE * (1.0 - detail);
    int total = CB_STEPS + 11 - int(look.dither * 0.5);
    for (int i = 0; i < total; i++)
    {
        float hAo = tap == 5 ? 0.45 : 2.2;
        float3 o = float3(tap == 0 ? 0.024 : 0.0, tap == 1 ? 0.024 : 0.0, tap == 2 ? 0.024 : 0.0);
        if (tap == 4) o = ray * (0.025 + 0.002 * t);
        if (tap > 4) o = normalize(nAcc + float3(0.0, 0.0, 1e-6)) * hAo;
        float3 pos = tap < 0 ? origin + ray * t : (tap > 6 ? pHit : pHit + o);
        // (the place the point lies in and the stretch of the way there, worked out anew only where it comes into another; and at the last turn, only those
        // it met the wall in)
        if (CbLeaves(pl, pos.z + look.path)) CbEnter(pl, pos.z + look.path, seed, look);
        if (CbPast(arc, pos.z)) arc = CbArcAt(pos.z, look);
        if (tap > 6) break;
        float4 i1;
        CbFar = t;
        float d = CbRoom(pos, pl, arc, look, backR, frontR, i1), dRoom = d;
        // (all hangs on the way, which slants: how fast a point of this line of sight moves in the way's own measure, and so how fast its room may fall)
        if (tap < 0) { float2 v = ray.xy - CbLead * ray.z; d /= max(sqrt(dot(v, v) + ray.z * ray.z), 0.9); d = min(d, 0.7 * d + 0.6); }   // (and a long step a little shorter: the walls' swells add up over it)
        float eps = (0.002 + 0.0016 * t + 0.00004 * t * t) * (1.0 + CB_RELAX * float(steps)) * coarse;   // (a grazing ray, many steps on, takes a coarser hit)
        if (tap == -1)
        {
            // (over-relaxed: where the room falls slowly along the ray, as it does down a chamber, a step goes up to CB_OMEGA times the safe
            // share of the room, as far as the safe spheres round the points before and after it still overlap, so nothing between is passed
            // by; where they do not, back to the safe step from the last point)
            if (sLast > 0.0 && sLast > CB_STEPK * (dLast + d)) { t -= sLast - CB_STEPK * dLast; sLast = 0.0; steps++; }
            else if (d < eps)
            {
                // (there: from here onto the surface itself by how fast the room fell over the last step, or by the room it has where that is not known)
                bool known = sLast > 0.0 && dLast > d;
                t += known ? d / clamp((dLast - d) / sLast, 0.35, 1.4) : d;
                hit = true; tap = known ? -2 : -3; info = i1; dLast = d;
            }
            else
            {
                // (how fast the room fell over the last step: 1 head-on; the step that keeps the spheres overlapping at that rate)
                float fall = saturate((dLast - d) / max(sLast, 1e-6));
                float om = sLast > 0.0 ? clamp(1.9 / (1.0 + CB_STEPK * fall), 1.0, CB_OMEGA) : 1.0;
                sLast = d * CB_STEPK * (t + d * CB_STEPK * om > min(CB_REACH, tEnd) ? 1.0 : om);   // (out to the reach or an end: a safe step)
                dLast = d;
                t += sLast;
                steps++;
                if (t > CB_REACH || t > tEnd) break;
                if (steps >= CB_STEPS - 4) { hit = true; tap = -3; info = i1; }   // (out of steps: deep in a throat, drawn as its wall)
            }
        }
        else if (tap < -1)
        {
            // (a step or two more onto the surface itself: fine lines on it must not jitter with the march. But a hit on the sponge's own sheets
            // (not a lip's rolled edge, whose grazing gives the lip its bright line) must be a surface: where the room there only dips close
            // to nothing and rises again behind, the ray has passed close by a septum or a skin that is all but open (melting away, or a
            // window opening or closing as the structure moves), and it goes on through, as through the opening it is, so no torn,
            // half-shaded film is drawn there. Seen as the room rising again under these steps (the ray then goes on by the room it has: a
            // safe step); or, where the room is still a fair share of the margin after them, by one tap a little way on along the ray. Each
            // such sheet costs the ray 8 of its steps, and none is gone through after its 56th, so a ray goes through a few at most.)
            bool sheet = info.y > -0.09 && steps < 56;
            if (d > dLast && dLast > 0.0 && sheet) { hit = false; tap = -1; t += d; sLast = 0.0; steps += 8; }
            else
            {
                // (the last of them is the point the taps are taken round: there its room is known, within a hair of nought)
                dLast = d;
                tap++;
                if (tap == -1) { pHit = origin + ray * t; tap = sheet && d > 0.35 * eps ? 4 : 0; info = i1; dHit = dRoom; }
                else t += d;
            }
        }
        else if (tap == 4)
        {
            if (d > dLast) { hit = false; tap = -1; t += 0.025 + 0.002 * t; sLast = 0.0; dLast = d; steps += 8; }
            else tap = 0;
        }
        else
        {
            if (tap < 3) { nAcc += o * (d - dHit); gAcc += o * (i1.x - info.x - 0.8 * (i1.y - info.y)); lAcc += o * (i1.w - info.w); }
            else aoAcc += (hAo - d) / hAo;
            tap = tap == 2 ? (detail > 0.1 ? 5 + CB_AOMINE : 7) : (tap > 4 ? tap + CB_AOTAPS : tap + 1);
        }
    }
#if CB_DEBUG > 0
    float3 pd = origin + ray * t;
    float3 nd = normalize(nAcc + float3(0.0, 0.0, 1e-6));   // (the march's own taps: the room is inlined once)
    float inc = saturate(dot(nd, -ray));
#if CB_DEBUG == 1
    return float3(min(t, CB_REACH) * 1e-5, float(steps) * 1e-5, hit ? (1.0 + inc) * 5e-4 : 0.0);
#elif CB_DEBUG == 3
    // Clay: a fixed light and the facing, tinted orange with depth behind the chamber's wall (down a window).
    float4 i3 = info;
    float dd3 = max(-i3.x, 0.0);
    float3 base = lerp(float3(0.62, 0.62, 0.66), float3(1.0, 0.55, 0.2), smoothstep(0.3, 3.0, dd3));
    float lam = 0.35 + 0.65 * saturate(dot(nd, normalize(float3(0.4, 0.7, -0.6))));
    return hit ? base * (0.12 + 0.88 * inc) * lam * 0.9 : float3(0.0, 0.0, 0.0);
#else
    float3 hue = t < 5.0 ? float3(1.0, 0.1, 0.1) : t < 8.0 ? float3(1.0, 0.5, 0.1) : t < 12.0 ? float3(0.9, 0.9, 0.1) : t < 16.0 ? float3(0.2, 0.9, 0.2) : t < 25.0 ? float3(0.1, 0.8, 0.9) : t < 45.0 ? float3(0.2, 0.3, 1.0) : float3(0.6, 0.2, 0.9);
    return hit ? hue * (0.15 + 0.85 * inc) * 0.5 : float3(0.0, 0.0, 0.0);
#endif
#else
    t = min(t, CB_REACH);
    bool wall = hit && t < tEnd;
    CbWallAt = wall ? t : 1e9;
    // (how far off the middle of the view this pixel looks, for the frame's dark corners, and the angle it spans, from its own place: only now, as
    // whatever is held through the march costs it room)
#ifdef HOST_PIXEL
    float2 px1 = HostPixel();
#else
    float2 px1 = px0;
#endif
    float spans = px1.y * px1.x * sqrt(0.5 + 0.5 * px1.x * px1.x);
    float vignette = 1.0 - 0.80 * smoothstep(0.40, 0.92, acos(clamp(px1.x, 0.0, 1.0))), pixA = clamp(2.0 * spans, 0.0005, 0.01) * 0.7;
    // How much there is of each of the few colours (a number each; the colours themselves come at the end): the light, the azure of far chambers, the
    // membrane, ultramarine shadow, silver sheen, white. hs: the membrane's tone.
    float cL = 0.0, cA = 0.0, cM = 0.0, cU = 0.0, cS = 0.0, cW = 0.0, hs = 0.0;
    float core = 0.0, ao = 1.0;                                                        // (the wells' lamps seen directly)
    float gasL = 0.0, gasA = 0.0;
#ifdef HOST_QUAD
    // (who of the four met the same wall; and the occlusion's other tap, from the neighbours that took it, where they did)
    float4 a0, a1, a2, a3;
    CbQuadShare(float4(wall ? t : -1e3, 0.0, 0.0, 0.0), a0, a1, a2, a3);
    float4 same = step(abs(float4(a0.x, a1.x, a2.x, a3.x) - t), float4(1.0, 1.0, 1.0, 1.0) * (0.02 * t + 0.02));
    aoAcc = CbBoth(float4(aoAcc, 0.0, 0.0, 0.0), same).x;
#endif
    float3 n = float3(0.0, 0.0, 1.0), q = n;
    float dd = 0.0, facing = 0.0, glt = 0.0;
    // (each light's share of what faces it, shines and shades: nothing jumps where another becomes the strongest; own: those of the place's own heart)
    float4 byN = float4(0.0, 0.0, 0.0, 0.0), byH = byN, ownH = byN;
    float ownE = 0.0;
    float En = 0.0, Eh = 0.0, Espill = 0.0, Eg = 0.0, Ew = 0.0, EwNear = 0.0, streak = 0.0, litSide = 0.0, sheen = 0.0, slant = 0.0, shadow = 0.0;
    if (wall)
    {
        float3 p = origin + ray * t;
        n = normalize(nAcc + float3(0.0, 0.0, 1e-6)); q = float3(p.xy - CbOnArc(arc, p.z), p.z + look.path);
        float2 lead = CbSlope(arc, p.z);                    // how the way slants here off the main line, and all that hangs on it with it
        dd = max(-info.x, 0.0); facing = saturate(-dot(n, ray));   // (how deep behind the chamber's wall: down a window)
        ao = saturate(1.0 - aoAcc * 0.45 * smoothstep(0.1, 0.5, detail));   // (with less detail less of it, till it need not be asked for)
        // (how fast the lip's field changes along the wall)
        float3 gl = gAcc / 0.000576;
        float gn = dot(gl, n);
        glt = sqrt(max(dot(gl, gl) - gn * gn, 0.0));
        // The blue shifts its tone over the walls: a greyer teal-navy here, ultramarine there (anchored to the trip: it never swims).

        // ---- The light that falls on it ----
        // (the wells first: they need the most room, and the least is held yet)
        float3 rr = reflect(ray, n), ahead = normalize(float3(CbWay(40.0, look), 40.0));
        {
            float2 rq;
            CbSlot(q.xy, pl.b.c, pl.b.h, pl.hh, rq);
            float2 rp1;
            CbSlot(q.xy, pl.c, pl.h, pl.rh, rp1);
            float wn1 = max(pl.first ? q.z - pl.s : pl.e - q.z, 0.0);
            float3 into = float3(lerp(rp1 / max(length(rp1), 1.5), rq / max(length(rq), 1.5), smoothstep(0.0, 4.0, wn1)), (pl.first ? -0.8 : 0.8) * smoothstep(5.0, 0.0, wn1) * smoothstep(0.0, 2.5, wn1));
            into /= max(length(into), 1.0);                       // (and it dies away towards the slot's own middle line, where it turns about)
            float3 from = into * 1e-6 + float3(0.0, 0.0, 1e-9);     // into the wall: where a well's light comes from
            CbWells(CbWarp(q), lead, CbNarrow(pl, q.z), n, ray, into, ahead, t, dd, pixA, seed, look.dither, from, Ew, EwNear, streak, core);
            streak = lerp(0.5, streak, smoothstep(0.10, 0.04, pixA * t));               // (calm where a pixel would hold many)
            // (a lamp's light stays in its window: on the plain wall outside only what pours over the lip)
            float inWin = 0.12 + 0.88 * smoothstep(0.05, 0.9, dd);
            Ew *= inWin;
            EwNear *= inWin;
            from.xy += lead * from.z;
            float3 lw = normalize(from);
            float s1 = saturate(dot(rr, lw));
            s1 *= s1; float s2 = s1; s1 *= s1; float s4 = s1; s1 *= s1;
            litSide += 1.5 * min(Ew, 6.0) * saturate(dot(n, lw) * 2.0 + 0.3); sheen += 0.3 * min(Ew, 4.0) * s1 * s4 * s2;
        }
        {
            // (what each is: the way's light through the passages at both ends of the place, the hearts', what spills out of the passages, the further spaces' own)
            float4 ends = float4(CbBegin(max(pl.i - 1, 0)), pl.s, pl.e, CbBegin(min(pl.i + 2, CB_NPLACE - 1)));
            float along = saturate((q.z - ends.y) / (ends.z - ends.y));
            // (its own heart, then the light from its two ends: one pixel of the four asks after this end, its neighbour after the other, so all go the same two rounds)
            for (int j2 = 0; j2 < CB_HEARTS - int(look.dither * 0.5); j2++)
            {
                int j = j2 == 0 ? 1 : (j2 == 2 || CB_AOMINE == 1 ? 2 : 0);
                int ip = max(pl.i + j - 1, 0);
                float wn = j == 0 ? ends.y : ends.z, part = j == 0 ? 1.0 - along : (j == 2 ? along : 1.0);
                bool aside;
                float3 hq;
                float ih = part * CbHeartAt(ip, seed, we, hq, aside);
                ih *= CbEndFade(hq.z - look.path, backZ, frontZ);
                if (j == 1) hq.xy = aside ? pl.at1.xy : CbHeartIn(pl.id, seed);                       // (the neighbours' as if on the way: their light comes through the passage between)
                else
                {
                    if (aside) ih *= 0.4;
                    int i1 = j == 0 ? ip : pl.i;
                    CbPass P = CbPassOf(CbId(i1), CbId(i1 + 1), ip == pl.i ? pl.e - pl.s : min(pl.e - pl.s, CbBegin(ip + 1) - CbBegin(ip)), seed);
                    for (int k = 0; k < 2; k++)
                    {
                        float wk = k == 0 ? wn : (j == 0 ? ends.x : ends.w);
                        float3 v = float3((k == 0 ? P.c : float2(0.0, 0.0)) + CbWay(wk - look.path, look), wk - look.path) - p;
                        float d2 = dot(v, v), rn = k == 0 ? P.r : 2.4;
                        float e = (k == 0 ? 1.0 : part) * (1.0 - smoothstep(28.0, 44.0, abs(v.z))) * rn * rn / (d2 + 0.5 * rn * rn) * saturate((dot(n, v / sqrt(d2)) + 0.5) / 1.5);
                        float nv = dot(n, v) / sqrt(d2), rv = saturate(dot(rr, v) / sqrt(d2));
                        byN += e * float4(saturate(2.0 * nv + 0.2), saturate(nv + 0.4), CbPow16(rv), 0.0);
                        En += e;
                    }
                    float2 l;
                    float out2 = max(CbSlot(q.xy, P.c, P.h, P.hh, l) - P.r, 0.0), side = abs(wn - q.z - (j == 0 ? CbLean(pl.wA.xy, q.xy, pl.wA.z) : CbLean(pl.wB.xy, q.xy, pl.wB.z)));
                    if (P.g > 0.0) Espill += ih * (exp(-out2 / 1.6) + 0.12 * exp(-out2 / 4.0)) * (1.0 - smoothstep(3.0, 7.0, side));
                    if (ih > 0.0) ih *= CbThrough(q, hq, wn, P);
                    float4 at = j == 0 ? pl.at0 : pl.at1;
                    float lit = frac(at.w * 91.7);
                    if (at.w > 0.0 && lit < 0.55)
                    {
                        float3 v = float3(at.xy + CbWay(at.z - look.path, look), at.z - look.path) - p;
                        float d1 = max(length(v), 1e-3);
                        Eg += (0.6 + 0.9 * frac(lit * 7.0)) * CbEndFade(at.z - look.path, backZ, frontZ) * at.w * at.w / (d1 * d1 + 0.35 * at.w * at.w)
                            * saturate((dot(n, v / d1) + 0.35) / 1.35) * (1.0 - smoothstep(at.w + 0.5, at.w + 4.0, d1));
                    }
                }
                if (ih <= 0.0) continue;
                float3 vh = float3(hq.xy + CbWay(hq.z - look.path, look), hq.z - look.path) - p;
                float dh = dot(vh, vh);
                float eh = ih * 14.0 * 9.0 / (dh + 9.0) * saturate((dot(n, vh / sqrt(dh)) + 0.4) / 1.4);
                float2 from = CbAsideFrom(pl.at1, pl.b).xy;
                if (j == 1 && aside)                                                                    // (one in a further space lights that, and through its opening what faces it)
                    eh *= max(1.0 - smoothstep(pl.at1.w, pl.at1.w + 2.0, sqrt(dh)), smoothstep(0.80, 0.94, -dot(vh.xy, from) / sqrt(dh * dot(from, from))));
                float nh = dot(n, vh) / sqrt(dh), rh = saturate(dot(rr, vh) / sqrt(dh));
                float4 by1 = eh * float4(saturate(2.0 * nh + 0.2), saturate(nh + 0.3), CbPow16(rh) * CbPow4(rh), saturate(2.0 * nh));
                if (j == 1) { ownH = by1; ownE = eh; }
                else { byH += by1; Eh += eh; }
            }
        }
    }
#ifdef HOST_QUAD
    {
        float4 e4 = CbBoth(float4(En, Eh, Eg, Espill), same);
        En = e4.x; Eh = e4.y; Eg = e4.z; Espill = e4.w;
        byN = CbBoth(byN, same); byH = CbBoth(byH, same);
    }
#endif
    Eh += ownE; byH += ownH;
    if (wall)
    {
        {
            float3 rr = reflect(ray, n);
            float byE = exp(-0.45 * dd) , byD = exp(-0.35 * dd);
            En *= byE; Eh *= byD; Eg *= byD; byN *= byE; byH *= byD;
            float many = min(1.0, 3.0 / max(Eh, 1e-4)), s1 = saturate(dot(rr, normalize(float3(CbWay(40.0, look), 40.0))));   // (the light ahead)
            s1 *= s1; float s2 = s1; s1 *= s1; float s4 = s1; s1 *= s1;
            litSide += byN.x + byH.x + 0.5 * Eg;
            slant = 0.06 + 0.30 * byN.y + 0.25 * many * byH.y;
            sheen += 0.35 * byN.z + 0.5 * many * byH.z + s1 * s4 * s2 * (0.03 + 0.10 * min(Eh, 3.0) + 0.10 * En);
            shadow = 0.8 * (1.0 - byH.w / max(Eh, 1e-4));
        }

    }
    // ---- The gas before it ----
    // Lit by the necks ahead and behind (walls hide what lies beyond them).
    // The hearts: the last one passed and the next few ahead of it (looking back: the other way round). A white-hot core some 0.04 of the frame's height; the azure
    // fringe round it; and the light each fills its place with, a glowing gas round it, which the walls before it hide.
    int here = CbPlaceAt(we, pl.i);
    for (int c = 0; c < 6 - int(look.dither * 0.5); c++)
    {
        int i = here + c - (ray.z < 0.0 ? 3 : 1);
        bool fork = c == 5;                                           // (the last of them: at a fork a glow deep in the way not taken, somewhere one might have gone)
        if (fork ? CbForked.x > 9e4 : i < 0 || i > CB_NPLACE - 3) continue;
        float3 hq = float3(0.0, 0.0, CbForked.x + CB_FORKAT + 36.0);
        bool aside = false;
        float pw = 0.0, lamp = 0.0;
        if (fork) { float zo = hq.z - we; pw = 0.35 * smoothstep(2.0, 14.0, zo) * smoothstep(95.0, 70.0, zo); }
        else pw = CbHeartAt(i, seed, we, hq, aside);
        float zl = hq.z - look.path;
        // (those the other way: hidden behind the walls, but for one just passed, going over within a dozen u: else its glow would go out at once)
        pw *= CbEndFade(zl, backZ, frontZ) * lerp(smoothstep(-0.6, -0.2, ray.z), smoothstep(0.3, -0.1, ray.z), smoothstep(-6.0, 6.0, we - hq.z));
        if (pw <= 0.0) continue;
        if (fork) hq.xy = CbOtherOff(hq.z);
        else hq.xy = CbHeartOff(i, seed, aside, look, lamp);
        float3 v = float3(hq.xy + CbWay(zl, look), zl) - origin;
        float2 gas = CbGas(v, ray, t);
        float b1 = dot(v, ray), th = gas.y / max(b1, 1.0), away = 0.25 * smoothstep(0.03, 0.15, th);     // (its size on screen holds: the angle off it)
        float glow = pw * lamp * (26.0 / (1.0 + th * th / 0.0014) + 0.03 * 3.14159 / gas.y + 70.0 * smoothstep(0.050, 0.026, th)) * gas.x / 3.14159 * smoothstep(0.55 * b1, 0.95 * b1, t);
        gasL += glow * (1.0 - away) + pw * 0.4 * gas.x / gas.y; gasA += glow * away;
    }
    // (the bolts: boltW what they light the wall with, boltB what is seen of them; the wind clouds: wind. A number each, and all before the wall itself is looked into: then nothing
    // of the way, the places and the eye has to be held meanwhile)
    if (!wall && tEnd < 1e5 && t >= tEnd) { CbOut = float3(origin.xy + ray.xy * ((endZ - origin.z) / ray.z) - CbWay(endZ, look), 1.0); }
    float boltW = 0.0, boltB = 0.0, wind = 0.0;
    // The bolts now (their ends and brightness): each lights the walls round it, and the gas, for a moment.
    for (int kb = 0; kb < 2; kb++)
    {
        float3 A0, B0;
        float sk;
        float bb = CbBoltAt(kb, look, seed, tc, we, backZ, frontZ, A0, B0, sk);
        if (bb <= 0.0) continue;
        // (from off the way, and along the trip, to where they stand)
        A0.z -= look.path; B0.z -= look.path;
        float2 wA = CbWay(A0.z, look), wB = CbWay(B0.z, look);
        A0.xy += wA; B0.xy += wB;
        // Its flash on the walls near it (a strike lights the wall it leaps from, close round it; a far bolt the walls round its middle),
        // seen through the haze as the wall is.
        if (wall)
        {
            float3 m0 = lerp(0.5 * (A0 + B0), A0, sk) - origin - ray * t;
            float k0 = lerp(4.0, 1.5, sk);
            boltW += bb * k0 / (dot(m0, m0) + k0);
        }
        int idb = kb == 0 ? 7 + int(floor(tc / lerp(1.15, 0.80, STORM))) : 13 + int(floor(tc / (lerp(1.15, 0.80, STORM) + 0.27) + 0.37));
        boltB += 14.0 * bb * CbBoltGlow(origin, ray, t, A0, B0, idb, pixA, sk, wA, wB);
        // (the gas it lights, far off: round its middle, in the blue round its end in the wall, off the flight line)
        float2 gas = CbGas((STORM < 0.5 ? A0 : 0.5 * (A0 + B0)) - origin, ray, t);
        gasL += 0.04 * bb * (1.0 - 0.85 * sk) * gas.x / gas.y;
        // Where it strikes the hull: a small white-hot spot, and the gas lit round it (not a flash over the whole passage).
        if (sk > 0.0)
        {
            float3 vb = B0 - origin;
            float bp = dot(vb, ray), hb2 = max(dot(vb, vb) - bp * bp, 0.0), hbs = sqrt(hb2 + 0.04);
            boltB += sk * bb * (6.0 * exp(-hb2 / 0.003) + 0.25 * exp(-hb2 / 0.05)) * step(0.0, bp); gasL += sk * bb * 0.012 * CbAngle(t * hbs, hbs * hbs + bp * bp - bp * t) / hbs * exp(-0.8 * hb2);
        }
    }
    // Wind clouds through the clear way: thin wisps drawn out along the flight (swirled a little so they never line up on the vanishing
    // point), streaming past faster than the walls, added as faint light (never a veil over what is behind them).
    {
        float wisp = 0.0, fineW = smoothstep(0.5, 0.95, detail);
        for (int k = 0; k < (fineW > 0.0 ? 4 : 0); k++)
        {
            float sk = 0.8 + 2.1 * (float(k) + 0.5) + 0.4 * (look.dither - 0.5);
            if (sk > t) break;
            float3 pk = origin + ray * sk;
            float2 qk = pk.xy - CbWay(pk.z, look);
            float rk = length(qk);
            float wk = pk.z + look.path + tc * 9.0;
            float2 sw = Turn(qk, wk * 0.05);
            wisp += smoothstep(0.62, 0.90, Cloud(float3(sw * 0.38, wk * 0.028))) * smoothstep(3.8, 1.6, rk) * smoothstep(0.3, 1.0, rk);
        }
        wind = wisp * fineW * 0.6 * CB_WINDX;
    }
    if (wall)
    {
        float gn;
        float3 rr = reflect(ray, n);
        // ---- What the wall is made of ----
        float swell, lines, vein = 0.0, skinB, starB = 0.0, reflB, strand = 0.6, close1 = exp(-t * t / 90.0), nearShip = close1 * smoothstep(0.3, 4.5, t);
        {
            // Slow noises, three to a read: how the walls are mottled, where the fibres are thick and thin, and what bends the veins so they branch.
            float3 slow = CbSwirl(q * 0.031 + 0.27), bent = CbSwirl(q * 0.075 + 0.63);
            float dens = 0.5 + slow.x;
            swell = saturate(0.5 + 1.8 * slow.z);
            hs = smoothstep(0.25, 0.65, 0.5 + slow.y);
            // (the fibres follow the sponge's field: its contours wrap each window and run along the stems; on the plain wall, where that
            // field is flat and would close into rings, a slow flow along the chamber takes over, so they run on like a stream)
            float2 fd = float2(cos(0.045 * q.z + 0.8), sin(0.045 * q.z + 0.8));
            float3 gF = lAcc / 0.000576 + float3(0.32 * fd, 0.0);
            gn = dot(gF, n);
            float wf = 0.6 * (1.0 - smoothstep(0.08, 0.35, sqrt(max(dot(gF, gF) - gn * gn, 0.0))));
            gF.xy += wf * fd;
            gn = dot(gF, n);
            float gT = sqrt(max(dot(gF, gF) - gn * gn, 0.0)), gLt = max(gT, 0.05), fibX = info.w + (0.32 + wf) * dot(q.xy, fd);
            // (the fibres with the detail: once they have faded, what they give on the whole. Of uneven length, fading in and out: dash; wandering: bent)
            float silk = smoothstep(0.05, 0.6, detail);
            // (silk where the wall rolls into a window and along the beams; on the plain walls next to none: there it would close into rings, like height lines;
            // close by, a lip's silk would lie on the wall as even lines: fainter there)
            float rolled = smoothstep(0.55, 1.0, glt) * smoothstep(0.15, 0.7, info.z), beam1 = smoothstep(0.15, 0.7, -info.z);
            lines = 0.1 * (1.0 - silk);
            if (silk > 0.0)
            {
                float dash = Cloud(float3(info.y * 0.3, swell * 0.2, 0.0) + q * 0.06);
                lines += silk * CbLines(fibX + 0.15 * swell, (3.5 + 5.0 * dens) * pixA * t / max(facing, 0.3) * gLt, dash, bent.x) * smoothstep(0.08, 0.3, gLt)
                       * (0.55 + 0.45 * exp(-abs(info.y) * 0.8)) * (1.0 - 0.75 * smoothstep(0.4, 2.0, dd)) * (1.0 - 0.6 * smoothstep(18.0, 60.0, t)) * smoothstep(0.08, 0.35, facing);   // (calm down a window, softer far off, gone edge-on)
            }
            lines *= 0.03 + 0.97 * max(rolled * lerp(0.3, 1.0, smoothstep(3.0, 11.0, t)), 0.6 * beam1);
            // The skin (CbSkinOf): the game's skybox (or a sky of its own where the world hides it), as bright as it is against the sky's own mean, so every world's
            // sky reads alike. Read as finely as the pixel's footprint there allows (the wall's length a pixel spans, times how fast the way turns along it: the
            // currents', and the wall's own turning, fastest on lips and down bowls), so no star sparkles or crawls.
            // (turned only by the lips and along the beams, as the silk is; and not where the fibres have no way along the wall)
            float drawn = max(rolled, beam1) * smoothstep(0.05, 0.40, gLt);
            float3 bend = cross(n, gF) / max(gT, 1e-4) * drawn * (CB_SKINW * sin(fibX * 0.9) + 0.5 * CB_SKINW * sin(fibX * 2.3 + 1.3));   // (along the wall, across the fibres)
            CbSkin s = CbSkinOf(q, n, bend, tc);
            float curv = 0.25 + 0.9 * max(info.z, 0.0) + 0.5 * smoothstep(0.2, 1.5, dd), foot = t / max(facing, 0.12);
            float kD = foot * (3.5 * CB_SKINF + 1.3 * CB_SKINN * curv + 1.4 * CB_SKINW * gLt), rg = 0.09 + pixA * foot * 2.0 * curv;
            // (the gloss ripples as the skin flows: the wall looks wet and alive though it stands)
            float3 rdx = normalize(cross(ray, float3(0.31, 0.77, 0.55))), rdy = cross(ray, rdx) * spans, rr = reflect(ray, normalize(n + 0.35 * s.swirl));
            rdx *= spans;
            // (the sky's own mean, the skin's measure. None where the world hides its sky: then the skin is a sky of its own, CbSpaceOwn)
#ifdef HOST_SKY_MEAN
            float mean = HOST_SKY_MEAN;
#else
            float mean = CbSkyMean();
#endif
            float skyInv = mean > 1e-5 ? 1.0 / mean : 0.0, reflL;
            float2 two;
            if (skyInv > 0.0)
            {
                two = float2(CbSkyRel(s.v0, rdx * (kD * s.l0), rdy * (kD * s.l0), skyInv), CbSkyRel(s.v1, rdx * (kD * s.l1), rdy * (kD * s.l1), skyInv));
                reflL = CbSkyRel(rr, float3(rg, rg, rg), float3(rg, -rg, 0.0), skyInv);   // (its gloss: the sky reflected, softly as a semi-gloss would)
            }
            else
            {
                two = float2(CbSpaceOwn(s.v0, 1.4 * spans * kD * s.l0), CbSpaceOwn(s.v1, 1.4 * spans * kD * s.l1));
                reflL = CbSpaceOwn(rr, rg);
            }
            // (where the two are half and half they would even each other out: drawn apart again, so the skin never pales and darkens in a beat)
            float skinL = max(1.0 + (lerp(two.x, two.y, s.part) - 1.0) / sqrt(s.part * s.part + (1.0 - s.part) * (1.0 - s.part)), 0.0);
            // (its stars: in patches, here and there)
            float fineStars = smoothstep(0.5, 0.95, detail);
            if (dens > 0.60 && fineStars > 0.0)
            {
                starB = max(CbSkinStars(q, n, tc, rdx, rdy, foot * (1.0 + 0.5 * curv), skyInv, look.dither) * smoothstep(0.60, 0.72, dens) - CB_STAR0, 0.0);
                starB = fineStars * (1.0 - 0.8 * close1) * starB / (1.0 + 0.35 * starB);
            }
            // (what slides by close: the ship's own faint light lies on it, so it is never black nor bare; and so near, a cloud of that sky would lie on the wall as a flat
            // patch of paint: a finer current runs through it, drawn out along the chamber, dark between its strands; and its black begins softly there: a cloud's rim is no cut)
            if (close1 > 0.02)
            {
                float3 sp = float3(q.xy, (q.z - tc * CB_SKINV) * 0.35) * 0.8 + 1.2 * bend + 3.0 * s.swirl;
                strand = smoothstep(0.30, 0.78, 0.62 * Cloud(sp * 0.13) + 0.38 * Cloud(sp * 0.35 + 0.31));
            }
            // (filtered: the sky's darks to black, its clouds and stars up, the brightest held, never burning)
            float over = skinL - CB_SKIN0 * (1.0 - 0.15 * nearShip), skinD = 0.5 * (over + sqrt(over * over + 0.04 + 0.08 * close1)) * CB_SKINC;
            skinB = skinD / (1.0 + 0.22 * skinD) * lerp(1.0, 1.7 * strand, close1); reflB = reflL / (1.0 + 0.12 * reflL);
            // Thin branching veins of light (lightning frozen in the throat): the network where a smooth noise crosses its middle, a pixel or two
            // wide at any distance, brightest by a lamp's throat; only here and there: a few veins, not a marble.
            float vPatch = smoothstep(0.02, 0.17, slow.z + 0.5 * bent.z) * smoothstep(0.1, 0.5, detail);
            if (vPatch > 0.0)
            {
                float3 vw = q + 4.2 * bent + 0.8 * s.swirl;
                float wide3 = pixA * t / max(abs(dot(n, ray)), 0.25) * 0.8, v1 = max(9.0 * 0.20 * wide3, 0.012), v2 = max(9.0 * 0.48 * wide3, 0.012);   // (the noise's change over about a pixel)
                float cv1 = (Cloud(vw * 0.20) - 0.5) / v1, cv2 = (Cloud(vw * 0.48 + 3.7) - 0.5) / v2;
                vein = vPatch * (exp(-cv1 * cv1) * smoothstep(0.30, 0.10, v1) * min(0.03 / v1, 1.0) + 0.35 * vPatch * exp(-cv2 * cv2) * smoothstep(0.30, 0.10, v2) * min(0.03 / v2, 1.0));
            }
        }

        // ---- Both together ----
        float far1 = smoothstep(18.0, 60.0, t), deep1 = smoothstep(0.3, 2.0, dd), dw = q.z - we, slope = 1.0 - facing, slope2 = slope * slope, slope4 = slope2 * slope2;
        float Elit = En + 0.25 * Eh + 0.05 * min(Ew, 4.0) + 0.5 * Eg;                // (what lights the plain wall)
        float mottle = (0.75 + 0.5 * swell) * (1.0 - CB_SKINM + CB_SKINM * min(skinB, 2.5));
        float fill = (0.55 + 0.45 * saturate(-n.z + 0.4)) * (1.0 + 0.4 * (smoothstep(14.0, 40.0, dw) + 0.4 * smoothstep(14.0, 40.0, -dw)));
        cM = (CB_FLOOR + ao * mottle * (CB_AMB * fill + 0.080 * Elit)) * (1.0 + CB_SILK * lines)   // (silk: brighter where light falls)
           + ao * (0.13 * nearShip * (0.30 + 0.70 * facing) * mottle) * (1.0 + 1.5 * lines)
           + lines * ao * (0.010 + 0.15 * min(Elit, 1.5));           // (and faintly where it does not)
        // (the heart's light, the further cavern's, and what pours out of the necks onto the walls round them, the end wall round the heart most: azure, silky)
        float a1 = Eh * ao * (0.45 + 0.9 * lines), a2 = Eg * ao * (0.10 + 0.5 * lines), a3 = 0.5 * (En * CB_NECKL + Espill * CB_SPILL) * ao * (0.6 + 0.8 * lines) * (1.0 - 0.6 * smoothstep(0.3, 1.5, dd));
        // (so near, the light that falls on the wall lies in the same strands: else it is one even blue)
        float flow1 = lerp(1.0, 0.40 + 1.0 * strand, close1);
        a1 *= flow1; a2 *= flow1; a3 *= flow1;
        cL = 0.4 * a1 + 0.6 * a2 + a3; cA = 0.6 * a1 + 0.4 * a2 + a3;
        // Shadow near a strong light turns ultramarine: facets near it that face away from it.
        float nearL = saturate(0.5 * Eh + 0.6 * EwNear + 0.3 * En), turns = saturate(nearL * shadow + saturate((EwNear - Ew) * 0.4));
        cU = 1.4 * turns * (cM * lerp(0.586 + 0.019 * hs, 0.292, STORM) + cL * lerp(0.6567, 0.2425, STORM) + cA * lerp(0.6233, 0.236, STORM));   // (how light each colour is)
        // Down a window: dark ultramarine with faint rings (never a black pit).
        float down = smoothstep(0.15, 1.3, dd), keeps = (1.0 - turns) * (1.0 - down);
        cM = cM * keeps + down * lines * 0.03 * ao; cL *= keeps; cA *= keeps;
        cU = lerp(cU, (0.055 + 0.03 * (0.5 + 0.5 * sin(dd * 4.0 + swell * 3.0))) * (0.6 + 0.4 * ao), down);
        // (the skin's own glow: the sky's light in the stuff of the walls, filtered to the membrane's deep black-blue, its brightest stars
        // and cores paler; it goes on down the windows, dimmer, and is shaded in the folds)
        // (faint where no light falls; where it does, the sky in the wall lights up with it: its clouds glow round the wells and lit lips)
        float pale = smoothstep(2.6, 4.2, skinB), skin = skinB * (CB_SKINE + CB_SKINL * min(Elit + 0.35 * EwNear + Espill + 0.3 * Eh + 0.4 * nearShip * facing * facing, 3.0)) * (0.35 + 0.65 * ao) * (1.0 - 0.55 * deep1);
        cM += skin * (1.0 - pale); cL += 0.5 * skin * pale; cS = 0.5 * skin * pale;
        // (and its stars: small points where the wall is near, in patches here and there, as bright as they stand above the sky round them but
        // never more than faint, tinted by the light (blue-white; the passage's own red in STORM))
        float stars = starB * CB_STARK * (0.5 + 0.5 * ao) * (1.0 - 0.6 * deep1);
        cW = 0.35 * (1.0 - STORM) * stars; cL += stars - cW;
        // A lamp's light, and the veins of it where it burns, only near a hot core; they run on out over the wall round a lit window, and over the walls
        // the heart's light falls on: a braided net.
        cL += Ew * (0.40 + 1.20 * streak) * (0.75 + 0.5 * lines) * (0.6 + 0.4 * ao) * (1.0 + 3.0 * vein * smoothstep(0.3, 2.0, Ew))
            + vein * ao * (0.45 * smoothstep(0.15, 1.5, EwNear) * (1.0 - smoothstep(0.3, 1.2, dd)) + 0.05 * min(Eh, 3.0) + 0.5 * min(Espill, 1.5));
        // Lips: a thin line where the wall rolls into a window, only on the side facing a light (fading round to nothing), a dark line
        // just inside it; a grazing highlight on the roll; the semi-gloss sheen of the lights on the curved membrane.
        float pxs = (info.x - 0.8 * info.y) / max(glt, 1e-3) / (pixA * t), px = abs(pxs);          // pixels from the crease (below 0: the window's side)
        float realLip = smoothstep(0.70, 1.15, glt) * smoothstep(0.15, 0.4, info.z);
        cL += (slope4 * slope2 * slope * smoothstep(0.1, 0.8, info.z) * (litSide + 2.0 * Espill) * 1.6 + (1.0 - smoothstep(0.25, 0.9, px)) * realLip * lerp(0.25, 1.0, smoothstep(4.0, 14.0, t)) * 2.2 * litSide) * (1.0 - 0.6 * far1);
        float line1 = 1.0 - 0.45 * exp(-(pxs + 1.8) * (pxs + 1.8)) * realLip * (1.0 - far1);
        cL *= line1; cA *= line1; cM *= line1; cU *= line1; cS *= line1; cW *= line1;
        // (stacked terraces: two or three faint steps of the lip's light just outside it, on its lit side)
        if (pxs >= 0.0)
            cL += (exp(-(px - 3.5) * (px - 3.5) * 0.8) + 0.6 * exp(-(px - 6.5) * (px - 6.5) * 0.6) + 0.35 * exp(-(px - 9.5) * (px - 9.5) * 0.5)) * realLip * litSide * 0.22 * (1.0 - far1);
        // Gloss, as the standard tunnel's glassy edge has it: the walls are a semi-gloss. The sky reflected in them, softly, strongest at a
        // slant (Fresnel: glassy at grazing); a silver-lavender sheen on lit lips seen at a slant; the sheen of the lights on the curved membrane (the light
        // ahead, the necks', the heart's, the wells'); and on the rolled lips a glassy sheen with a highlight that catches the light from one side and
        // slowly slides round.
        float fres = 0.04 + 0.96 * slope4 * slope, gloss = reflB * (fres + 0.25 * nearShip * strand) * CB_GLOSS * (0.4 + 0.6 * ao);
        float ang = tc * 0.23, c7 = saturate(dot(rr, float3(-0.43, 0.66, 0.62))), c14 = saturate(dot(rr, normalize(float3(0.6 * cos(ang), 0.6 * sin(ang), 0.8))));
        float c72 = c7 * c7;
        c14 *= c14; float c142 = c14 * c14;
        float glassy = smoothstep(0.12, 0.6, info.z) * (1.0 - 0.6 * far1) * (0.015 + 0.20 * (c72 * c72 * c72 * c7 + 0.6 * c142 * c142 * c142 * c14)) * (0.35 + 0.65 * fres) * (0.4 + 0.6 * ao);
        cM += 0.45 * gloss; cL += 0.4 * glassy;
        cS += 0.55 * gloss + 0.6 * glassy + slope4 * ao * slant + sheen * ao * (0.8 + 0.6 * lines) * (0.7 + 0.3 * min(skinB, 2.0));
    }
    gasL += CB_KCORE * core;
    // The palette (the colour spec), every colour a lerp on STORM: blue as it comes, blood red in the dark passage.
    float3 LC = lerp(float3(0.107, 0.451, 1.0), float3(1.0, 0.075, 0.04), STORM);     // the one light colour (x k)
    float3 UV = lerp(float3(0.035, 0.30, 1.0), float3(1.0, 0.04, 0.06), STORM);       // shadow near a light, inside dark windows
    float3 AZ = lerp(float3(0.024, 0.395, 1.0), float3(1.0, 0.07, 0.03), STORM);      // far chambers seen through the necks
    float3 SH = lerp(float3(0.37, 0.65, 1.0), float3(1.0, 0.45, 0.35), STORM);        // the silver sheen on lit lips
    float3 MR0 = lerp(float3(0.055, 0.37, 1.0), float3(1.25, 0.065, 0.045), STORM);   // the membrane, on the whole (red lifted to the blue's lightness)
    float3 MR = lerp(lerp(float3(0.06, 0.38, 0.92), float3(0.075, 0.30, 1.0), hs), float3(1.25, 0.065, 0.045), STORM);
    // Haze: red fades first, blacks lift with depth.
    float3 ext = exp(-t * float3(0.020, 0.015, 0.010));
    float3 col = wall ? LC * cL + AZ * cA + MR * cM + UV * cU + SH * cS + float3(0.85, 0.92, 1.0) * cW : MR0 * 0.022;
    float3 BL = lerp(float3(0.55, 0.85, 1.0), float3(1.0, 0.55, 0.40), STORM);       // a bolt's core, near white
    col = (col + LC * (1.6 * boltW * (0.4 + 0.6 * ao))) * ext + MR0 * 0.03 * (1.0 - ext.z) + LC * (gasL + 0.060 * wind) + AZ * gasA + BL * boltB + SH * (0.020 * wind);
    // (what gets through to an end the line of sight reaches: the haze's own light is in col already)
    if (!wall && tEnd < 1e5 && t >= tEnd) { clear = ext.z; seen = clear; }
    return CbToHost(col * lerp(vignette, 1.0, 0.45 * exp(-t * t / 90.0)));   // (the dark corners less dark where the wall there is near)
#endif
}

// The whole tunnel from a point inside it. backZ, frontZ: where its ends are, planes across the axis (far off when there are
// none). clear: how much of what is beyond an end gets through (0 where the ray meets the wall).
// lip: how far on past an end the wall is followed, for a line of sight that misses the torn edge there. seen: how much of the
// end's own ring is seen along it: what gets through the clouds, and nothing of it where the wall is in the way, round a bend.
float3 ClassicTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, float beside, out float clear, out float seen)
{
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    float tEnd = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z + lip / abs(ray.z) : 1e6;
    if (tEnd <= 0.0) tEnd = 1e6;

    // Walk out along the ray, cheaply (no noise), as far each time as there is clear room, to where it meets the wall or a
    // bridge; noting where it enters the clouds.
    float tIn = -1.0, tOut = -1.0, t0 = 0.0, seam = 0.0, tWas = 0.0, rWas = 0.0, side = 0.0, deep = 0.0;
    bool bridge = false;
    float2 q0;
    for (int i = 0; i < 84; i++)
    {
        float3 p = origin + ray * t0;
        float toWall;
        float R = TubeWeb(p, look, route, backZ, frontZ, q0, seam, toWall, side, deep);
        float toBar = Bridges(p, look, route, beside);
        if (tIn < 0.0 && R >= CLOUDS_FROM) tIn = i == 0 ? 0.0 : lerp(tWas, t0, saturate((CLOUDS_FROM - rWas) / max(R - rWas, 1e-4)));
        tWas = t0; rWas = R;
        float room = min(toWall * 0.80, toBar);
        if (room < 0.0012 + 0.0007 * t0) { tOut = t0; bridge = toBar < toWall; break; }
        t0 += room;
        if (t0 > TUNNEL_REACH || t0 > tEnd) { tOut = min(t0, TUNNEL_REACH); break; }
    }
    if (tOut < 0.0) tOut = t0;                                     // all but there: near enough
    if (tOut >= TUNNEL_REACH) seam = 0.0;
    if (tIn < 0.0) tIn = tOut;

    float3 light = float3(0.0, 0.0, 0.0);
    clear = 1.0;
    float3 white = lerp(float3(0.80, 0.92, 1.0), float3(0.42, 0.050, 0.020), STORM);   // embers, in the dark
    // Far down, everything melts into the light from round the next bend, so no bend ever shows an edge.
    float3 haze = look.rimTint * 0.085 + look.lightTint * 0.022 + lerp(float3(0.006, 0.012, 0.020), float3(0.006, 0.0005, 0.0005), STORM);
    float last = min(tOut, tEnd);
    const int STEPS = 16;
    float stride = (last - tIn) / float(STEPS);
    float unused;
    // How far into the branch not taken this line of sight ends: in there everything stands in its light, clouds too.
    float shine = 0.0;
    {
        float3 p = origin + ray * tOut;
        float ours = length(p.xy - OurWay(p.z, route, look)), theirs = length(p.xy - OtherWay(p.z, route, look));
        shine = smoothstep(-8.0, 12.0, p.z - route.forkZ) * smoothstep(-1.5, 1.3, ours - theirs);
        // And deep in a side branch the same: its far end is somewhere else, and its light comes back down it.
        if (BRANCHES > 0.0) shine = max(shine, 0.6 * deep);
        haze = lerp(haze, lerp(look.rimTint, white, 0.55) * 0.85, shine);
    }
    for (int m = 0; m < STEPS && stride > 0.0; m++)
    {
        float t = tIn + (float(m) + look.dither) * stride;
        float3 p = origin + ray * t;
        float toEnd = min(p.z - backZ, frontZ - p.z);
        float2 q;
        float ridge, room1, side1, deep1;
        float r = TubeWeb(p, look, route, backZ, frontZ, q, ridge, room1, side1, deep1);
        float flow = p.z + look.time * TUNNEL_FLOW;
        // Soft clouds: big billows, only a little longer along the tunnel than across, with wisps that drift over them.
        float2 w = Turn(q, flow * 0.075 + look.time * 0.04);
        float3 at = float3(w * 0.21, flow * 0.050);
        float body = Cloud(at);
        float fine = Cloud(at * float3(3.1, 3.1, 2.6) + float3(0.37, 0.11, look.time * 0.021));
        float depth = smoothstep(CLOUDS_FROM, CLOUDS_FROM + 0.22, r);
        float mass = saturate(body * 1.45 + fine * 0.95 - 1.38 + 0.12 * depth + 0.50 * STORM) * depth;
        if (mass > 0.002)
        {
            // Lit from within the tunnel: thin edges glow, thick hearts stay dusky, the hollows violet.
            float thin = exp(-mass * 2.2);
            float lit = thin * fine;
            float3 tint = lerp(look.deepTint * 0.16 + look.rimTint * 0.07, look.rimTint * 0.62 + look.deepTint * 0.18, saturate(0.10 + 1.05 * lit))
                        + lerp(look.rimTint, white, 0.55) * lit * lit * 0.75;
            float3 glow = lerp(tint * (0.62 + 0.5 * shine), haze, max(1.0 - exp(-t * t * 0.0042), 0.75 * shine * smoothstep(4.0, 18.0, t))) + look.rimTint * (exp(-max(toEnd, 0.0) * 1.2) * 0.8 + ThroatRing(toEnd, look, unused) * 0.20);
            // Seen along the tunnel the same cloud is far deeper than seen across it: evened out, so the way ahead stays open.
            float hides = 1.0 - exp(-mass * 6.5 * stride / (1.0 + 0.30 * t));
            light += clear * glow * hides;
            clear *= 1.0 - hides;
        }
    }

    seen = clear;
    // The wall, where the ray meets it: the sky beyond, warped, under the faintest skin of drawn-out gas.
    if (tEnd > tOut)
    {
        float3 p = origin + ray * tOut;
        if (tEnd < 1e5) seen *= exp(-3.0 * max((tEnd - tOut) * abs(ray.z) - lip, 0.0));   // (its glow lies on the wall close by it)
        float toEnd = min(p.z - backZ, frontZ - p.z);
        // Which way out: from the middle of our own tunnel, on over the web and into the other, and only well inside that from
        // its own middle, so nothing on the web between them comes to a point.
        float2 u = p.xy - OurWay(p.z, route, look);
        if (p.z - route.forkZ > 8.0)
        {
            float2 other = p.xy - OtherWay(p.z, route, look);
            u = lerp(u, other, smoothstep(8.0, 22.0, p.z - route.forkZ) * smoothstep(-0.5, 0.5, length(u) - length(other)));
        }
        if (BRANCHES > 0.0) u = lerp(u, q0, side);   // (in a side branch: from its own middle)
        u /= max(length(u), 1e-4);
        float flow = p.z + look.time * TUNNEL_FLOW * 0.8;
        float2 w = Turn(u, flow * 0.085);
        float hair = Threads(float3(w * 1.15, flow * 0.030), 4.0);
        float veil = Cloud(float3(w * 0.40, flow * 0.028 + 0.3));
        float far1 = 0.72 * (1.0 - exp(-tOut * tOut * 0.0042));   // never all of it: the sky still turns at the very end
        float lean;
        float ring = ThroatRing(toEnd, look, lean) * (0.10 + 1.3 * Cloud(float3(w * 0.45 + 0.2, toEnd * 0.06)));
        float3 sky = WarpedSky(u, p.z, flow, tOut, lean, look) * 2.9;
        float3 wall = sky
                    + lerp(look.rimTint, white, 0.22) * ring * 0.34
                    + look.rimTint * (0.004 + 0.030 * veil * veil + 0.050 * hair * veil)
                    + WallStars(w, flow, tOut) * exp(-tOut * 0.06) * 0.55
                    + look.rimTint * exp(-max(toEnd, 0.0) * 1.1) * 0.35;
        // The branch not taken shines from further in, and the web between the two catches its light.
        wall = wall * (1.0 + 0.5 * shine) + lerp(look.rimTint, white, 0.35) * shine * (0.10 + 0.22 * veil);
        far1 = max(far1, 0.55 * shine * smoothstep(4.0, 26.0, p.z - route.forkZ));
        wall += lerp(look.rimTint, white, 0.35) * seam * (0.10 + 0.34 * veil);
        if (BRANCHES > 0.0)
        {
            // Deep in a side branch its own light fills it; its mouth burns round its lip where it meets the wall.
            far1 = max(far1, 0.45 * deep);
            wall += lerp(look.rimTint, white, 0.5) * seam * side * (0.25 + 0.5 * veil);
        }
        if (bridge)
        {
            // A bridge is the same bent space as the wall it grows from: the sky runs on over it, turned by its curve, dusky
            // in the middle, its edges burning where you see along them, threads of gas streaming round it.
            float2 e = float2(0.012, -0.012);
            float3 n = normalize(e.xyy * Bridges(p + e.xyy, look, route, beside) + e.yyx * Bridges(p + e.yyx, look, route, beside)
                               + e.yxy * Bridges(p + e.yxy, look, route, beside) + e.xxx * Bridges(p + e.xxx, look, route, beside));
            float edge = pow(1.0 - saturate(dot(n, -ray)), 2.6);
            float join = smoothstep(0.75, 1.30, length(q0));                // it becomes the wall
            float2 bentU = normalize(u + n.xy * 0.55 * (1.0 - join));
            float3 sky = WarpedSky(bentU, p.z + n.z * 1.1 * (1.0 - join), flow, tOut, 0.0, look) * 2.9;
            float threads = Threads(float3(p.xy * 0.55 + n.xy * 0.12, flow * 0.045), 4.0);
            float uneven = 0.35 + 1.1 * Cloud(float3(p.xy * 0.40, flow * 0.06));
            float3 strut = sky * 0.55 + look.deepTint * 0.035
                         + lerp(look.rimTint, white, 0.42) * edge * uneven * 0.85
                         + look.rimTint * threads * 0.16;
            wall = lerp(strut, wall, join);
        }
        light += clear * lerp(wall * (1.0 - 0.86 * STORM), haze, far1);
        clear = 0.0;
    }
    light += Undercurrent(origin, ray, look);
    return light;
}
// The tunnel in its style. Citizen gives way to Classic's clouds, throat and light over the last lengths before an opening, so going
// in and coming out flow on from the openings, which are the same in both.
float3 TunnelTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, out float clear, out float seen)
{
#if defined(TUNNEL_CLASSIC)
    return ClassicTo(origin, ray, route, look, backZ, frontZ, lip, 0.0, clear, seen);
#elif defined(TUNNEL_OPENING)
    float3 cloud = ClassicTo(origin, ray, route, look, backZ, frontZ, lip, 0.0, clear, seen);
    if (CITIZEN > 0.5 && STORM < 0.5) cloud.g = min(cloud.g, max(cloud.b, cloud.r) * 0.65);   // (as below)
    return cloud;
#elif defined(TUNNEL_DEEP)
    return CitizenTo(origin, ray, route, look, backZ, frontZ, lip, clear, seen);
#else
    if (CITIZEN < 0.5)
        return ClassicTo(origin, ray, route, look, backZ, frontZ, lip, 0.0, clear, seen);
    float classic = smoothstep(26.0, 9.0, min(origin.z - backZ, frontZ - origin.z));
    CbCovered = classic;
    float clearC = 0.0, seenC = 0.0, clearK = 0.0, seenK = 0.0;
    float3 citizen = classic < 0.999 ? CitizenTo(origin, ray, route, look, backZ, frontZ, lip, clearC, seenC) : float3(0.0, 0.0, 0.0);
    // (Where its ship flies straight on, Classic's bridges stand as far aside as the ship else goes round them.)
    float3 cloud = classic > 0.001 ? ClassicTo(origin, ray, route, look, backZ, frontZ, lip, Calmly(look) ? ROUND_BRIDGE : 0.0, clearK, seenK) : float3(0.0, 0.0, 0.0);
    if (STORM < 0.5) cloud.g = min(cloud.g, max(cloud.b, cloud.r) * 0.65);   // (Citizen's blues all the way: no green or teal as it hands over)
    clear = lerp(clearC, clearK, classic);
    seen = lerp(seenC, seenK, classic);
    return lerp(citizen, cloud, classic);
#endif
}

float3 Tunnel(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, out float clear)
{
    float seen;
    return TunnelTo(origin, ray, route, look, backZ, frontZ, 0.0, clear, seen);
}

float3 Ride(float3 origin, float3 ray, WormholeLook look)
{
    float clear;
    Route route = PlanRoute(look);
    Steer(origin, ray, route, look);
    return Tunnel(origin, ray, route, look, -1e4, 1e4, clear);
}

// The tunnel on the way through, with its mouths as ends: the entrance behind (backZ < 0) from the moment the eye crosses it
// until it has dwindled away, the exit ahead (frontZ > 0) as it nears. Positions as the ride's, along the axis (z the way of
// travel). Through a mouth is open space: there it is transparent (alpha < 1), and the sky of wherever that mouth opens
// shows; round the hole, the rim as seen from inside, white-hot, with its glow. Near a mouth the tunnel runs straight, so
// the hole is in view; it winds as they fall away.
// lean: how the ripples on the opening's surface bend the way out; the sky is to be looked up along ray + lean.
float2 dir2(float a) { return float2(cos(a), sin(a)); }

float4 Passage(float3 origin, float3 ray, WormholeLook look, float backZ, float frontZ, out float2 lean)
{
    lean = float2(0.0, 0.0);
    look.bend = smoothstep(16.0, 90.0, min(-backZ, frontZ));
    float clear, seen;
    Route route = PlanRoute(look);
    CbShipEye = origin; CbShipRay = ray;   // (Citizen turns the view its own way: CbFlyRound)
    Steer(origin, ray, route, look);
    float hole = 0.0;
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    // Where the line of sight meets the end, and the torn edge there, never quite round. The wall ends a little outside of it, in
    // a true circle: a line that goes between the two follows the wall on as it closes in, so the tunnel reaches the edge all round.
#ifdef TUNNEL_FAR
    const float t = -1.0;      // (no end is near: said plainly, for no compiler works that out, and all that is kept for one falls away)
#else
    float t = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z : -1.0;
#endif
    float2 xy = float2(0.0, 0.0);
    float r = 0.0, around = 0.0, R = 0.9;
    if (t > 0.0)
    {
        xy = origin.xy + ray.xy * t - OurWay(endZ, route, look);
        r = length(xy);
        around = atan2(xy.y, xy.x);
        R = 0.9 + 0.05 * (Cloud(float3(cos(around) * 0.6, sin(around) * 0.6, look.time * 0.15)) - 0.5);
    }
    float3 light = TunnelTo(origin, ray, route, look, backZ, frontZ, t > 0.0 && r > R ? LIP : 0.0, clear, seen);
    if (CbOut.z > 0.5 && t > 0.0) { xy = CbOut.xy; r = length(xy); around = atan2(xy.y, xy.x); }   // (Citizen: its way may still wind before it runs straight into the end)
    {
        if (t > 0.0)
        {
            float soft = 0.006 + 0.0018 * t;
            hole = smoothstep(R + soft, R - soft, r);
            // The exit holds no light of its own: from the moment it comes into view its hole is open, and the host draws in it the sky
            // beyond (look.farSky: turned as the view will be once the ship is out, WormholePixel.hlsl FarSkyWay), with the surface's swell
            // and the ship's ripple over it as over the entrance seen from outside. Once the ship is put back into the world that sky lies
            // over what really stands beyond and fades away (FarCover), so stations, rocks and ships fade in out of it. (Until 0.8.16 a
            // white light filled it from afar and cleared only in the last seconds before the ship was out: you saw white, not the far side.)
            // Where that sky isn't known the hole shows what is really behind it: the lane's own sky until the ship is out, never white.
            float flick = 0.55 + 0.9 * Cloud(float3(cos(around) * 2.2, sin(around) * 2.2, look.time * 1.7));
            float line1 = exp(-(r - R) * (r - R) / (soft * soft * 2.0));
            float3 white = lerp(float3(0.85, 0.93, 1.0), float3(1.0, 0.55, 0.30), STORM);   // the rim's own light: ember in the dark passage
            // Its glow lies on the wall round it as well, dying away: cut off where the wall begins, it drew a second, perfect circle.
            light += seen * (white * line1 * flick * 3.2
                            + look.rimTint * exp(-abs(r - R) * 5.0 / (1.0 + 0.04 * t)) * (0.55 + 0.3 * flick) * (1.0 - 0.55 * hole) * smoothstep(0.0, 0.9, t))
                   + clear * (lerp(look.rimTint, white, 0.4) * smoothstep(0.60, 1.0, r / R) * 0.16 * hole * smoothstep(0.0, 0.9, t));   // (nothing of it at the eye: no veil to drop)
            // The surface seen from inside: the same slow swell, and the ring a ship's nose sends over it. (Right at the
            // eye it must let go, or the whole view would rock.)
            float height, off = smoothstep(0.0, 0.9, t);
            lean = Ripple(xy / 0.9, 0.0, look, height) * hole * off * 0.10;
            float crest = saturate(height);
            light += clear * hole * off * lerp(look.rimTint, white, 0.30) * crest * crest * 0.075;
        }
    }
    return float4(light, 1.0 - clear * hole);
}

// How far out the shock wave's front is, in radii: bursting out fast, slowing as it spreads.
float ShockFront(float k) { return 0.25 + 6.3 * (1.0 - pow(1.0 - k, 2.2)); }

// The shock wave travels in a plane of its own, tilted at random for each wormhole (its seed), so it reads as a vast sheet
// seen in perspective from far off. Given where the eye's ray crosses the mouth's plane, and the ray: how far out on the
// wave's plane that ray lands, and which way round (dir). Edge-on rays land nowhere (a large radius).
float ShockR(float2 xy, float3 ray, WormholeLook look, out float2 dir)
{
    float a = look.seed * 2.39996 + 0.7;
    float tilt = 0.18 + 0.22 * frac(look.seed * 0.618034);          // 10 to 22 degrees off the mouth's plane
    float3 n = normalize(float3(cos(a) * tilt, sin(a) * tilt, 1.0));
    float3 p0 = float3(xy, 0.0);
    float facing = dot(ray, n);
    dir = float2(1.0, 0.0);
    if (abs(facing) < 0.04) return 1e3;
    float3 q = p0 - ray * (dot(p0, n) / facing);
    float3 e1 = normalize(cross(n, float3(0.0, 1.0, 0.0)));
    float3 e2 = cross(n, e1);
    float2 onPlane = float2(dot(q, e1), dot(q, e2));
    float rs = length(onPlane);
    dir = onPlane / max(rs, 1e-4);
    return rs;
}

// The wave's plane: its normal and two directions in it, from the wormhole's seed (the same tilt as ShockR).
void ShockPlane(WormholeLook look, out float3 n, out float3 e1, out float3 e2)
{
    float a = look.seed * 2.39996 + 0.7;
    float tilt = 0.18 + 0.22 * frac(look.seed * 0.618034);
    n = normalize(float3(cos(a) * tilt, sin(a) * tilt, 1.0));
    e1 = normalize(cross(n, float3(0.0, 1.0, 0.0)));
    e2 = cross(n, e1);
}

// The shock wave as a volume, not a picture: a shell of cloudy gas around a surface that really moves out of its plane.
// Ripples run through it as height, points across it swing back and forth as it spreads, and its gas (the same 3D cloud
// noise as everything else) billows and thickens as it grows. Marched through a slab round the wave's plane, so it has
// depth and parallax, and seen edge on it is a rippling cloud bank. k: 0..1 through its life.
float3 ShockVolume3(float3 p0, float3 ray, float k, WormholeLook look, float side)
{
    float3 n; float3 e1; float3 e2;
    ShockPlane(look, n, e1, e2);
    float facing = dot(ray, n);
    float front = ShockFront(k);
    float fade = pow(1.0 - k, 1.5);
    float amp = 0.06 + 0.42 * k;                         // how far the surface swings out of its plane
    float shell = 0.05 + 0.20 * k;                       // how thick the gas around it is
    float half1 = amp + 2.5 * shell;
    // Where along the ray the slab starts and ends (grazing rays: a long stretch, capped).
    float tMid = abs(facing) > 1e-3 ? -dot(p0, n) / facing : 0.0;
    float span = min(half1 / max(abs(facing), 0.05), 6.0);
    // Cooling as it travels: white-hot at first, then the wormhole's blue, then a deep violet as it dies away.
    float3 hot = lerp(float3(1.0, 0.97, 0.92), look.rimTint * 1.4, smoothstep(0.0, 0.45, k));
    hot = lerp(hot, float3(0.42, 0.28, 0.85), smoothstep(0.45, 1.0, k));
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    const int STEPS = 14;
    float stride = 2.0 * span / float(STEPS);
    for (int i = 0; i < STEPS; i++)
    {
        float t = tMid - span + (float(i) + look.dither) * stride;
        if (t < look.sees.x || t > look.sees.y) continue;    // (not what lies behind the eye, nor behind a hull)
        float3 p = p0 + ray * t;
        float2 u = float2(dot(p, e1), dot(p, e2));
        float rs = length(u);
        float2 dir = u / max(rs, 1e-4);
        float behind = front - rs;
        if (behind < -4.0 * shell - 0.3) continue;
        // The surface: a swell that rolls round it, ripples travelling outwards behind the front, and slow sways.
        float sway = (Cloud(float3(dir * 0.14 + 0.2, k * 0.5 + look.time * 0.03)) - 0.5) * 2.0;
        float ripple = behind > 0.0 ? sin(behind * 11.0 / (1.0 + 1.3 * k) - look.time * 2.2) * exp(-behind / (0.6 + 1.4 * k)) : 0.0;
        float roll = sin(atan2(dir.y, dir.x) * 3.0 + look.time * 0.9 + rs * 1.2) * 0.35;
        float height = amp * (0.55 * sway + 0.6 * ripple + roll * smoothstep(0.0, 0.6, k));
        float off = dot(p, n) - height;
        float onSheet = exp(-off * off / (shell * shell));
        // Brightest at the front, a glowing wake of crests behind, nothing ahead of it.
        float frontBand = exp(-behind * behind / ((0.06 + 0.2 * k) * (0.06 + 0.2 * k)));
        float wake = behind > 0.0 ? exp(-behind / (0.7 + 1.6 * k)) * (0.35 + 0.65 * (0.5 + 0.5 * ripple)) : 0.0;
        // Cloudy gas: big soft billows with finer wisps, drifting outwards with the wave.
        float3 q = float3(u * 0.12, dot(p, n) * 0.25 - k * 0.6);
        float gas = Cloud(q + float3(dir * k * 0.15, look.time * 0.02));
        float wisp = Cloud(q * 3.1 + float3(0.4, 0.7, look.time * 0.05));
        float cloudy = saturate(gas * 1.35 - 0.3) * (0.55 + 0.75 * wisp);
        float density = onSheet * (frontBand * 2.2 + wake * 0.55) * cloudy * fade;
        float3 tint = lerp(lerp(look.rimTint * 0.8, hot * 0.6, k), hot, saturate(frontBand * 1.3));
        light += trans * tint * density * stride * 4.0;
        // Debris swept up in the front: sparse grains catching the flash, flickering, burning out as they fall behind.
        float2 g = u * 9.0;
        float2 cell = floor(g);
        float h = Hash(cell + look.seed * 3.7);
        if (h > 0.93 && behind > -0.05 && behind < 1.2 + 1.5 * k)
        {
            float2 spot = cell + float2(Hash(cell + 1.3), Hash(cell + 7.9)) * 0.8 + 0.1 - g;
            float grain = exp(-dot(spot, spot) * 60.0) * exp(-off * off / (shell * shell * 2.0));
            float flicker = 0.6 + 0.4 * sin(look.time * (9.0 + 13.0 * h) + h * 50.0);
            light += trans * lerp(float3(1.0, 0.85, 0.65), hot, k) * grain * flicker * exp(-max(behind, 0.0) * 1.6) * fade * 3.0 * stride;
        }
        trans *= exp(-density * stride * 2.2);
    }
    return light;
}
#define KNOTS 32

float SmoothK(float t) { return t * t * (3.0 - 2.0 * t); }

// Advances in jerks: stalls, then lurches on.
float Lurch(float u, float steps)
{
    float x = u * steps;
    float whole = floor(x);
    return whole >= steps ? 1.0 : (whole + SmoothK(saturate((x - whole - 0.35) / 0.65))) / steps;
}

// The radius one of the points holding the edge has reached by itself; moving = 1 while it is tearing or giving way.
float KnotAlone(int knot, float s, int seed, out float moving)
{
    moving = 0.0;
    if (s <= WARP_UNTIL || s >= 2.0) return 0.0;
    float steps = 4.0 + floor(KnotHash(seed, knot, 3) * 4.0);
    if (s < 1.0)
    {
        float k = (s - WARP_UNTIL) / (1.0 - WARP_UNTIL);
        float start = knot == seed % KNOTS ? 0.0 : 0.03 + 0.5 * KnotHash(seed, knot, 1);
        float len = min(0.22 + 0.3 * KnotHash(seed, knot, 2), 0.97 - start);
        float u = saturate((k - start) / len);
        moving = step(0.001, u) * step(u, 0.999);
        float p = Lurch(u, steps);
        float over = 0.10 * KnotHash(seed, knot, 4) * sin(p * 3.14159265);
        return max(0.07 * SmoothK(min(1.0, k / 0.12)), p * (1.0 + over));
    }
    float c = s - 1.0;
    float from = 0.15 + 0.45 * KnotHash(seed, knot, 5);
    float span = min(0.30 + 0.3 * KnotHash(seed, knot, 6), 0.97 - from);
    float v = saturate((c - from) / span);
    moving = step(0.001, v) * step(v, 0.999);
    return (1.0 - Lurch(v, steps)) * (1.0 - SmoothK(saturate((c - 0.90) / 0.07)));
}

// Its own radius, or more where its neighbours drag it open (MouthCycle.KnotRadius).
float KnotRadius(int knot, float s, int seed, out float moving)
{
    float m;
    float most = KnotAlone(knot, s, seed, m);
    float own = most;
    float nearMoving = 0.0;
    for (int step = 1; step <= 3; step++)
    {
        float pull = step == 1 ? 0.9 : step == 2 ? 0.78 : 0.66;
        float ma; float mb;
        float a = KnotAlone((knot + step) % KNOTS, s, seed, ma);
        float b = KnotAlone((knot + KNOTS - step) % KNOTS, s, seed, mb);
        most = max(most, pull * max(a, b));
        nearMoving = max(nearMoving, max(ma, mb) * pull);
    }
    moving = most > own ? max(m, 0.7 * nearMoving) : m;
    return most;
}

// -1..1, a point's own electric flicker: random values blended at about 17 a second, plus a faster shiver on top.
// 1 while it tears; easing down over the last stretch of opening, so it smooths out as it settles into the ring. Closing
// is left fully restless.
float Settling(float s) { return s < 1.0 ? 1.0 - 0.9 * smoothstep(0.62, 0.98, s) : 1.0; }

float Flutter(int knot, int seed, float time)
{
    float t = time * 17.0 + KnotHash(seed, knot, 7) * 50.0;
    float i = floor(t);
    float slow = lerp(Hash(float2(i, float(knot + seed * 40))), Hash(float2(i + 1.0, float(knot + seed * 40))), SmoothK(t - i));
    float u = time * 41.0 + float(knot) * 3.7;
    float j = floor(u);
    float quick = lerp(Hash(float2(j, float(knot) + 0.5)), Hash(float2(j + 1.0, float(knot) + 0.5)), u - j);
    return (slow * 2.0 - 1.0) * 0.75 + (quick * 2.0 - 1.0) * 0.25;
}

// The edge's radius this way round, blended smoothly between the points either side; moving likewise.
float EdgeRadius(float2 dir, WormholeLook look, out float moving)
{
    int seed = int(look.seed + 0.5);
    float turns = atan2(dir.y, dir.x) / TAU + KnotHash(seed, 99, 0);
    float f = frac(turns) * float(KNOTS);
    int i0 = int(floor(f));
    int i1 = (i0 + 1) % KNOTS;
    float w = SmoothK(f - floor(f));
    float m0; float m1;
    float r0 = KnotRadius(i0, look.stage, seed, m0);
    float r1 = KnotRadius(i1, look.stage, seed, m1);
    // While a point moves it flutters, flickering back and forth like the arcs, instead of stepping. Opening: either way
    // (no ship goes in yet). Closing: outwards only, so the rim never cuts inside what the server lets through.
    float f0 = Flutter(i0, seed, look.time);
    float f1 = Flutter(i1, seed, look.time);
    if (look.stage > 1.0) { f0 = abs(f0); f1 = abs(f1); }
    float calm = Settling(look.stage);
    r0 = max(0.0, r0 + m0 * 0.085 * f0 * calm);
    r1 = max(0.0, r1 + m1 * 0.085 * f1 * calm);
    moving = lerp(m0, m1, w);
    return lerp(r0, r1, w);
}

float Bump(float x, float at, float width, float height) { return height * max(0.0, 1.0 - abs(x - at) / width); }

// How hard it flares: building in the warp, a burst as space rips, a pulse as the ring completes, a blaze as it pinches.
float Flare(float s)
{
    float f = s < WARP_UNTIL ? 0.3 * s / WARP_UNTIL : 0.0;
    f += Bump(s, WARP_UNTIL + 0.01, 0.05, 1.0) + Bump(s, 1.0, 0.06, 0.35) + Bump(s, 1.975, 0.03, 1.2);
    return min(1.2, f);
}

// -1..1, straight between random points: kinked, like lightning, not smooth.
float Kinked(float x, float id)
{
    float i = floor(x);
    return lerp(Hash(float2(i, id)), Hash(float2(i + 1.0, id)), x - i) * 2.0 - 1.0;
}

// Where the tear really is at this angle: never quite round, and it flickers.
float Edge(float2 dir, WormholeLook look)
{
    float slow = CloudNoise(float3(dir * 0.16 + 0.5, look.time * 0.018)) - 0.70;
    float quick = CloudNoise(float3(dir * 0.62 + 0.5, look.time * 0.085)) - 0.70;
    return 1.0 + slow * 0.30 + quick * 0.075 * (1.0 + 3.0 * look.burst);
}

// Restless whenever it isn't simply holding open (the stage arrives packed, so 1 is only nearly 1); more where tearing.
float Unsettled(float moving, WormholeLook look) { return max(moving, abs(look.stage - 1.0) < 0.002 ? 0.0 : 0.35) * Settling(look.stage); }

// How far out the drawn edge stands from the points' radius here: never inwards, so the glowing rim is never inside the
// opening the server lets ships through (MouthCycle.Inscribed). Ragged and creased while it tears, trembling fast.
float Wobble(float2 dir, float unsettled, WormholeLook look)
{
    float ragged = (CloudNoise(float3(dir * 2.4 + 0.3, look.time * 0.7)) - 0.70) * 0.16
                 + (CloudNoise(float3(dir * 6.0 + 0.7, look.time * 1.9)) - 0.70) * 0.10
                 + (CloudNoise(float3(dir * 15.0 + 0.1, look.time * 3.1)) - 0.70) * 0.045;
    float tremor = (CloudNoise(float3(dir * 3.5 + 0.2, look.time * 4.5)) - 0.70) * 0.09
                 + sin(look.time * 47.0 + atan2(dir.y, dir.x) * 9.0) * 0.008;
    return 1.0 + abs(Edge(dir, look) - 1.0) + abs(ragged + tremor) * unsettled;
}

// It begins as dark energy: 1 from the first tremor until it has torn, gone as it heats to orange. Same curve as
// MouthCycle.Dark.
float Dark(float s) { return s < 1.0 ? 1.0 - smoothstep(0.43, 0.72, s) : 0.0; }

// White heat, where there is any: while it is dark the hottest there is is a deep red.
float3 Heat(float3 white, WormholeLook look) { return lerp(white, look.rimTint * 1.1 + float3(0.02, 0.0, 0.0), 0.97 * Dark(look.stage)); }

// One lightning bolt leaving the edge (Rules/ArcStorm.cs decides when and which way): a leader that races out, strikes,
// dims, strikes again and dies; one fork. Thin, white-hot, with a faint glow.
float3 Bolt(float2 xy, WormholeLook look)
{
    if (look.arcLife <= 0.0) return float3(0.0, 0.0, 0.0);
    float L = look.arcLife;
    float id = look.arcDir + look.seed * 64.0;
    float angle = (look.arcDir + 0.5) / 64.0 * TAU;
    float2 out1 = float2(cos(angle), sin(angle));
    float rootMoving;
    float root = max(EdgeRadius(out1, look, rootMoving) * Wobble(out1, Unsettled(rootMoving, look), look), 0.035);
    float t = dot(xy, out1) - root * 0.97;
    float side = dot(xy, float2(-out1.y, out1.x));
    float reach = 0.30 + 0.55 * Hash(float2(id, 7.1));
    float led = reach * saturate(L / 0.07);
    float strobe = 1.5 * exp(-L * 7.0) + Bump(L, 0.38, 0.07, 1.0) + Bump(L, 0.63, 0.05, 0.6) + 0.12 * (1.0 - L);
    float3 hot = Heat(float3(0.86, 0.93, 1.0), look);
    float3 light = look.rimTint * exp(-dot(xy - out1 * root, xy - out1 * root) / 0.0025) * 1.5 * strobe;
    if (t < -0.01 || t > led) return light;
    float k = saturate(t / reach);
    float lateral = Kinked(t * 34.0, id) * 0.016 + Kinked(t * 10.0, id + 3.0) * 0.055 * k + Kinked(t * 3.2, id + 5.0) * 0.11 * k;
    float off = abs(side - lateral);
    float width = 0.0028 * (1.0 - 0.6 * k);
    float fade = pow(1.0 - k, 0.7);
    light += (hot * 7.0 * exp(-off * off / (width * width)) + look.rimTint * exp(-off / 0.03) * 0.35) * fade * strobe;
    // The fork.
    float at = reach * (0.22 + 0.35 * Hash(float2(id, 2.3)));
    if (t > at)
    {
        float ka = at / reach;
        float baseLat = Kinked(at * 34.0, id) * 0.016 + Kinked(at * 10.0, id + 3.0) * 0.055 * ka + Kinked(at * 3.2, id + 5.0) * 0.11 * ka;
        float sway = (Hash(float2(id, 4.7)) > 0.5 ? 1.0 : -1.0) * (0.45 + 0.6 * Hash(float2(id, 5.9)));
        float u = t - at;
        float lat2 = baseLat + u * sway + Kinked(u * 30.0, id + 9.0) * 0.014 + Kinked(u * 9.0, id + 11.0) * 0.03;
        float off2 = abs(side - lat2);
        float k2 = saturate(u / (reach * 0.45));
        light += (hot * 4.0 * exp(-off2 * off2 / (width * width * 0.5)) + look.rimTint * exp(-off2 / 0.025) * 0.2) * (1.0 - k2) * (1.0 - k2) * strobe;
    }
    return light;
}

// The bang as it pinches shut, in space itself: after the blast a train of huge slow waves rolls out, far past it, the first
// the tallest, each bending the sky it runs under, until space lies still. rs: how far out on the wave's plane. 0 otherwise.
float BangWave(float rs, WormholeLook look)
{
    if (look.stage <= 2.0) return 0.0;
    float q = saturate((look.stage - 2.0) / (AFTER_UNTIL - 2.0));
    float x = rs - 13.0 * (1.0 - pow(1.0 - q, 1.8));
    float train = smoothstep(0.5, -0.7, x) * exp(min(x, 0.0) / 8.0);
    return -sin(x * 2.5) * train * smoothstep(0.0, 0.05, q) * pow(1.0 - q, 0.9);
}

// The light its crests catch.
float3 BangGlow(float2 xy, float3 ray, WormholeLook look)
{
    if (look.stage <= 2.0) return float3(0.0, 0.0, 0.0);
    float2 dir;
    float rs = ShockR(xy, ray, look, dir);
    float wave = BangWave(rs, look), crest = saturate(wave);
    // Not a band of light: a sheen on the steep side of each wave, broken up like light on a swell at sea.
    float slope = saturate((BangWave(rs + 0.12, look) - wave) * -2.2);
    float broken = Cloud(float3(dir * (0.9 + 0.12 * rs), rs * 0.10 - look.time * 0.03));
    broken *= 0.35 + 1.1 * Cloud(float3(dir * 0.30 + 0.4, look.time * 0.03));
    // Where the surface runs out it ends softly, and seen along it there is none: else it stops in a straight edge.
    broken *= smoothstep(12.0, 5.0, length(xy)) * smoothstep(0.04, 0.30, abs(ray.z));
    return lerp(look.rimTint, float3(0.70, 0.84, 1.0), 0.22) * (slope * slope * 0.95 + crest * crest * crest * 0.18) * broken;
}

// How far space looks pushed outwards here, in radii: a pull and rolling ripples while it forms, a slow breathing while
// open, and a shock ring racing out after it has shut. The host bends what is behind by it.
float Warp(float r, float rs, WormholeLook look)
{
    float s = look.stage;
    float build = s < WARP_UNTIL ? s / WARP_UNTIL : s <= 1.0 ? lerp(1.0, 0.55, saturate((s - WARP_UNTIL) / (1.0 - WARP_UNTIL))) : s < 2.0 ? 0.55 + 0.4 * (s - 1.0) : 0.0;
    float ripples = sin(r * 22.0 - look.time * 7.0) * exp(-r * 2.0) * 0.030 + exp(-r * r * 5.0) * 0.07;
    // While it stands open, a bubble of bent space round it: a lens just outside the rim that breathes and slowly ripples.
    float standing = smoothstep(0.55, 1.0, s) * (s < 2.0 ? 1.0 - smoothstep(1.7, 2.0, s) : 0.0);
    ripples += standing * (0.045 * exp(-(r - 1.25) * (r - 1.25) / 0.16) * (0.85 + 0.15 * sin(look.time * 0.9))
                         + 0.012 * sin(r * 9.0 - look.time * 1.6) * exp(-abs(r - 1.3) * 2.2)) / max(build, 0.3);
    float shock = 0.0;
    if (s >= 2.0)
    {
        // Where it was, space keeps wobbling and slowly settles; the shock races away in half a second.
        float settle = saturate((s - 2.0) / (AFTER_UNTIL - 2.0));
        build = 0.9 * (1.0 - settle) * (1.0 - settle);
        // The shock wave: a thick band of bent space racing out to seven radii, bending everything it passes.
        float k = saturate((s - 2.0) / SHOCK_SPAN);
        float front = ShockFront(k);
        float width = 0.18 + 0.55 * k;
        float behind = front - rs;
        shock = 0.26 * pow(1.0 - k, 1.4) * (exp(-behind * behind / (width * width)) * sign(behind + 0.05)
              + 0.4 * exp(-(behind - width * 1.6) * (behind - width * 1.6) / (width * width)));
    }
    return ripples * build + shock + 0.17 * BangWave(rs, look);
}

// How hard space bends round the tear while it forms, 0..1: rising as space gathers, strongest as it rips and the ring races
// open, and gone by the time it stands open, where Warp's gentle breathing round the rim is all there is.
float TearEnvelope(float s) { return s < 1.0 ? smoothstep(0.10, WARP_UNTIL + 0.02, s) * (1.0 - smoothstep(0.55, 0.97, s)) : 0.0; }

// Space round the forming tear bends light as a great mass does. Light passing close by is bent in towards it, so what is
// behind is seen pushed outwards and stretched round it into arcs; what lies straight behind it is smeared into a ring, and
// inside that ring it shows again, turned over. The spin drags it round as well, more the closer in. xy: a point of the
// mouth's plane; spin: which way the cloud turns (1 or -1); bend: 0..2 (effects.json TearBend).
// Returns how far to move that point to find what is seen there, in radii: none far out, so it never ends at the mesh's edge.
float2 TearShift(float2 xy, float spin, WormholeLook look, float bend)
{
    float k = TearEnvelope(look.stage) * bend;
    if (k <= 0.0) return float2(0.0, 0.0);
    float r = length(xy);
    float mass = 0.55 * k;                                   // the ring's radius squared, in radii: some three quarters at its height
    float reach = 1.0 - smoothstep(2.0, 6.0, r);             // a point mass would bend all the sky; this lets go well inside the mesh
    float inwards = mass * r / (r * r + 0.0225) * reach;     // softened in the middle (0.15 radii), where it would run to infinity
    float twist = spin * 0.45 * mass / (r * r + 0.35) * reach;
    float2 dir = xy / max(r, 1e-4);
    return Turn(dir, twist) * (r - inwards) - xy;
}

// The glowing tear itself. d = distance outside the edge, in radii.
float3 Rim(float d, float2 dir, WormholeLook look)
{
    // Plasma, not a neon tube: hot spots crawl along it.
    float c = Cloud(float3(dir * 0.9 + 0.5, look.time * 0.13));
    float flicker = 0.35 + 1.5 * c * c;
    float a = abs(d);
    float core = exp(-a * a / (0.0042 * 0.0042)) * 9.0;
    float body = exp(-a / 0.010) * 2.2;
    float glow = exp(-a / (d > 0.0 ? 0.060 : 0.045)) * 0.34;
    float3 white = Heat(lerp(look.rimTint, float3(1.0, 1.0, 1.0), 0.86), look);
    return (white * core + lerp(look.rimTint, white, 0.45) * body + look.rimTint * glow) * flicker * (1.0 + 1.6 * look.burst) * (1.0 - 0.87 * Dark(look.stage));
}

// Filaments thrown off the tear, swept round as they leave. d >= 0.
float3 Corona(float d, float2 dir, float sweep, WormholeLook look)
{
    float2 around = Turn(dir, d * sweep + look.time * 0.012);
    float hair = 0.6 * Threads(float3(around * 1.6 + 0.5, d * 0.80 - look.time * 0.035), 3.0)
               + 0.4 * Threads(float3(around * 3.3 + 0.2, d * 1.30 - look.time * 0.050), 4.0);
    float lock = Cloud(float3(around * 0.42 + 0.5, d * 0.10 - look.time * 0.022));
    float reach = 0.024 + 0.062 * lock * lock + 0.22 * look.burst;
    float fade = exp(-d / reach);
    float mist = lock * exp(-d / 0.11) * 0.10;
    return look.rimTint * (hair * (0.25 + 0.75 * lock) * fade * 1.9 + mist) + Heat(float3(0.6, 0.85, 1.0), look) * hair * hair * hair * fade * fade * 1.4;
}

// The whole mouth as seen at one point of its plane. xy: the point; ray: where the eye looks, in tunnel space.
// front: 1 when looking in, 0 when looking from behind, where the opening is only a lens.
// Returns light and, in w, how much of what is behind is covered.
// A slow storm of cloud spinning round the rim: a fat torus of the game's cloud noise, thicker outside, with feather
// streaks swept round it, glowing blue where the rim lights it. Marched along the eye's ray through a slab round the
// mouth's plane, starting where the ray crosses that plane, so it is a real volume seen from any side (all but nearly
// edge on, where the slab is out of the opening surface's reach). Returns light, and in w how much it hides behind it.

float4 CloudRing3(float3 o, float3 ray, WormholeLook look, float strength, float side)
{
    float2 xy = o.xy;
    if (strength <= 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    const float H = 1.1, REACH = 2.1;           // the slab holds every layer, tilt and wobble included
    // A ray that never comes within reach of the ring (seen across the plane) costs nothing.
    float across = length(ray.xy);
    if (across > 1e-4 && abs(xy.x * ray.y - xy.y * ray.x) / across > REACH + 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    // Across the slab |z| < H, wherever along the ray it starts (so any surface that starts it gives the same result).
    float tA = -9.0, tB = 9.0;
    if (abs(ray.z) > 1e-3)
    {
        float a = (-H - o.z) / ray.z, b = (H - o.z) / ray.z;
        tA = max(min(a, b), -30.0); tB = min(max(a, b), 30.0);
    }
    else if (abs(o.z) > H) return float4(0.0, 0.0, 0.0, 0.0);
    else { tA = -30.0; tB = 30.0; }
    // And only inside the cylinder the cloud fills: short steps, so its thin skins are never stepped over.
    if (across > 1e-4)
    {
        float mid = -dot(xy, ray.xy) / (across * across);
        float2 near1 = xy + ray.xy * mid;
        float half1 = sqrt(max((REACH + 0.9) * (REACH + 0.9) - dot(near1, near1), 0.0)) / across;
        tA = max(tA, mid - half1); tB = min(tB, mid + half1);
        if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    }
    // And only what is before the eye, and before anything solid: from inside a ship that flies through the ring, the hull hides
    // it, and it shows through the windows. (What lay behind the eye was added in as well.)
    tA = max(tA, look.sees.x); tB = min(tB, look.sees.y);
    if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    const int STEPS = 22;
    float stride = (tB - tA) / float(STEPS);
    float dirSpin = look.way < -0.5 ? -1.0 : 1.0;
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    for (int i = 0; i < STEPS; i++)
    {
        float t = tA + (float(i) + look.dither) * stride;
        float3 p = o + ray * t;
        float rhoW = length(p.xy);
        if (rhoW < 0.25 || rhoW > REACH + 0.9) continue;
        // One body, the same front and back: a torus of gas round the rim, centred on the mouth's plane, with twin flanges
        // curving from its top and bottom out to the plane. It is measured from the ring's own edge at this angle, so
        // while the ring tears open (or gives way) the torus follows its ragged points, and only rounds out as it steadies.
        float ringR = 1.0;
        if (abs(look.stage - 1.0) > 0.002)
        {
            float mv;
            ringR = EdgeRadius(p.xy / max(rhoW, 1e-3), look, mv);
            if (ringR < 0.06) continue;
        }
        float rho = rhoW / ringR;
        float zN = p.z / max(ringR, 0.35);
        if (rho < 0.80) continue;
        // Everything thins to nothing well before the march's outer reach: no edge line, however bright.
        // (From early on, and slowly: seen from the side it must end like smoke, never along a line.)
        float outer = 1.0 - smoothstep(1.15, REACH + 0.70, rho);
        outer *= outer * (1.0 - smoothstep(0.25, 0.80, abs(p.z)));
        float density = 0.0;
        float3 col = float3(0.0, 0.0, 0.0);
        const float TUBE = 0.27;
        float zf = zN;
        float glowR = exp(-(rho - 1.0) * 2.4) * (1.0 + 2.0 * look.burst);
        // The opening's ripples, come up over the rim: round the tube and out along the flanges, fading as they go.
        float turned = abs(atan2(zN, (1.0 + TUBE) - rho));                       // 0 at the rim, a quarter turn at the tube's top
        float way1 = turned < 1.5708 ? 1.0 + turned * TUBE : rho + 1.5708 * TUBE - TUBE;
        float wave;
        Ripple(p.xy, (way1 - rho) * ringR, look, wave);
        wave *= exp(-max(way1 - 1.0, 0.0) / 0.50);
        float glint = max(1.0 + 0.75 * wave, 0.2);
        // The torus: gas flowing round the tube (over the rim and into the throat at an entrance, out over it at an exit)
        // and swirling round the ring as it goes.
        {
            float2 tq = float2(rho - (1.0 + TUBE), zN);
            float shellOff = length(tq) - TUBE * (1.0 + 0.16 * wave);
            float lip = exp(-shellOff * shellOff / (0.05 * 0.05));
            if (lip > 0.01)
            {
                float around = atan2(tq.y, tq.x);
                float2 sw = Turn(p.xy / max(rhoW, 1e-3), look.time * 0.18 * dirSpin);
                float flowL = Threads(float3(sw * 0.38, around * 0.32 - look.time * 0.28 * dirSpin), 5.0);
                float bodyL = Cloud(float3(sw * 0.2 + 0.7, around * 0.25 - look.time * 0.12 * dirSpin));
                float d = lip * (0.3 + 0.7 * flowL) * saturate(bodyL * 1.6 - 0.4) * 1.1;
                density += d;
                float hotL = exp(-max(rho - 1.0, 0.0) * 3.0);
                col += lerp(look.deepTint, look.rimTint * 1.3, saturate(hotL)) * (0.35 + 1.8 * hotL) * d * 1.4 * glint
                     + lerp(look.rimTint, float3(0.8, 0.9, 1.0), 0.45) * flowL * lip * hotL * 0.45;
            }
        }
        if (rho < 0.98) { density *= strength * outer; light += trans * col * strength * outer * stride; trans *= exp(-density * stride * 2.4); continue; }
        // The funnel's skin: a thin sheet of gas with streaks spiralling down it into the hole (out of it at an exit).
        {
            // Twin flanges: from the torus's top and bottom, curving out and down to meet in the plane.
            float flangeH = TUBE * exp(-max(rho - (1.0 + TUBE), 0.0) / 0.42);
            float offF = abs(zN) - flangeH * (1.0 + 0.16 * wave);
            // A skin by the ring, loose gas further out: a thin sheet seen along its length shows as a hard edge.
            float loose = 0.06 + 0.22 * smoothstep(1.1, 1.9, rho);
            float sheet = exp(-offF * offF / (loose * loose)) * pow(0.05 / loose, 0.7) * exp(-(rho - 1.0) * 1.1) * smoothstep(1.0 + TUBE * 0.6, 1.0 + TUBE * 1.2, rho);
            if (sheet > 0.01)
            {
                float lr = log(rho);
                float2 sw = Turn(p.xy / rho, lr * 2.6 + look.time * 0.22 * dirSpin);
                float streak = Threads(float3(sw * 0.33, lr * 0.32 - look.time * 0.06 * dirSpin), 6.0);
                float body = Cloud(float3(sw * 0.18 + 0.4, lr * 0.2 - look.time * 0.03 * dirSpin));
                float d = sheet * (0.25 + 0.75 * streak) * saturate(body * 1.6 - 0.35) * 0.9;
                density += d;
                col += lerp(look.deepTint, look.rimTint * 1.2, saturate(glowR)) * (0.3 + 1.6 * glowR) * d * 1.4 * glint
                     + lerp(look.rimTint, float3(0.78, 0.9, 1.0), 0.4) * streak * sheet * glowR * 0.5;
            }
        }
        // Three bands of cloud, each its own torus: inner fast, outer slow, each tilted a little and slowly wobbling,
        // so the layers slide past one another as they spin.
        for (int L = 0; L < 3; L++)
        {
            float fl = float(L);
            float rc = 1.18 + 0.30 * fl;
            float thick = 0.13 + 0.05 * fl;
            float tiltA = look.time * (0.07 + 0.03 * fl) + fl * 2.1 + look.seed;
            float z = zf + dot(p.xy, float2(cos(tiltA), sin(tiltA))) * (0.04 + 0.03 * fl);
            float2 tor = float2(rho - rc, z * 1.3);
            float body = exp(-dot(tor, tor) / (thick * thick));
            if (body < 0.008) continue;
            float spin = look.time * (0.55 - 0.16 * fl) * dirSpin;
            float2 w = Turn(p.xy, -spin + z * 0.8 + fl * 1.7);
            float gas = Cloud(float3(w * (0.21 - 0.03 * fl) + fl * 0.37, z * 0.4 + look.time * 0.012));
            float feather = Threads(float3(Turn(w, rho * 1.6) * 0.42 + fl * 0.2, z * 0.3 + look.time * 0.01), 5.0);
            float d = body * saturate(gas * 1.7 - 0.6) * (1.0 - 0.18 * fl);
            float glow = exp(-(rho - 1.0) * 2.4) * (1.0 + 2.0 * look.burst);
            density += d;
            col += lerp(1.0, glint, 0.7) * (lerp(look.deepTint * 0.9, look.rimTint * 1.25, saturate(glow)) * (0.25 + 1.4 * glow) * d * 1.6
                  + lerp(look.rimTint, float3(0.75, 0.88, 1.0), 0.4) * feather * body * glow * (0.55 - 0.12 * fl));
        }
        density *= strength * outer;
        light += trans * col * strength * outer * stride;
        trans *= exp(-density * stride * 2.4);
    }
    return float4(light, 1.0 - trans);
}

// The filaments of the edge as seen at another point of view (another depth): for the layers that give the flare depth.
float3 CoronaLayer(float2 xy, float sweep, float gain, float shift, WormholeLook look)
{
    float r = max(length(xy), 1e-4);
    float2 dir = xy / r;
    float moving;
    float R = EdgeRadius(dir, look, moving);
    if (R < 0.3) return float3(0.0, 0.0, 0.0);
    float d = r - R * Wobble(dir, Unsettled(moving, look), look);
    if (d < 0.0 || d > 1.0) return float3(0.0, 0.0, 0.0);
    look.time += shift * 40.0;
    // (It rises softly from its own edge: that one isn't hidden under the bright line, seen from aside it stands well clear of it.)
    return Corona(d, Turn(dir, shift), sweep, look) * smoothstep(0.0, 0.09, d) * smoothstep(1.0, 0.3, d) * smoothstep(0.35, 1.0, R) * gain;
}

float4 CloudRing(float2 xy, float3 ray, WormholeLook look, float strength, float side) { return CloudRing3(float3(xy, 0.0), ray, look, strength, side); }
float3 ShockVolume(float2 xy, float3 ray, float k, WormholeLook look, float side) { return ShockVolume3(float3(xy, 0.0), ray, k, look, side); }

// ---- Dark dust drawn in ----
// An entrance (and a station gate) draws fine soot in out of the space round it: thin dark streaks that wind inwards along
// the same spiral as the funnel's own, faster the closer they come, and dive over the lip into the hole. An exit pours out
// and takes nothing in. The dust doesn't shine: it shows dark against the sky, and against the bright rim as it crosses it,
// and here and there a grain catches the ring's light and glints. It lies in a thin sheet in front of the opening that rises
// gently with the distance, so from the side it is a shallow funnel and not a disc.
#define DUST_REACH 6.5    // how far out it is drawn from, in radii (well inside both the opening's surface and the cards)
#define DUST_TOP 2.1      // and how far in front of the plane it may stand

// How much of it there is at a stage: none until the ring is nearly whole, thinning away as it gives way.
float DustOn(WormholeLook look)
{
    if (look.way < -0.5 || look.ride > 0.5) return 0.0;
    float s = look.stage;
    return s <= 1.0 ? smoothstep(0.50, 1.0, s) : s < 2.0 ? 1.0 - smoothstep(1.15, 1.80, s) : 0.0;
}

// Marched along the eye's ray like the cloud (o, ray as CloudRing3 has them, the true way the eye looks; the front, where the
// dust comes from, is z < 0), so whichever surface starts it gives the same. Returns the light of its glints, and in w how much
// of what is behind it hides. strength: 0..2 (effects.json Dust).
float4 DustVolume(float3 o, float3 ray, WormholeLook look, float strength)
{
    strength *= DustOn(look);
    if (strength <= 0.001) return float4(0.0, 0.0, 0.0, 0.0);
    float across = length(ray.xy);
    if (across > 1e-4 && abs(o.x * ray.y - o.y * ray.x) / across > DUST_REACH) return float4(0.0, 0.0, 0.0, 0.0);
    float tA = -40.0, tB = 40.0;
    if (abs(ray.z) > 1e-3)
    {
        float a = (-DUST_TOP - o.z) / ray.z, b = (0.05 - o.z) / ray.z;
        tA = max(min(a, b), -40.0); tB = min(max(a, b), 40.0);
    }
    else if (o.z < -DUST_TOP || o.z > 0.05) return float4(0.0, 0.0, 0.0, 0.0);
    if (across > 1e-4)
    {
        float mid = -dot(o.xy, ray.xy) / (across * across);
        float2 near1 = o.xy + ray.xy * mid;
        float half1 = sqrt(max(DUST_REACH * DUST_REACH - dot(near1, near1), 0.0)) / across;
        tA = max(tA, mid - half1); tB = min(tB, mid + half1);
    }
    // Only before the eye and before anything solid; and not the dust right at the eye, which would be a smudge on the screen.
    tA = max(tA, look.sees.x + 0.15); tB = min(tB, look.sees.y);
    if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    const int STEPS = 12;
    float stride = (tB - tA) / float(STEPS);
    float flow = look.time * 0.30;                            // inwards, in the log of the radius each second: faster further in
    float3 glints = lerp(look.rimTint, float3(1.0, 0.95, 0.88), 0.55);
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    for (int i = 0; i < STEPS; i++)
    {
        float t = tA + (float(i) + look.dither) * stride;
        float3 p = o + ray * t;
        float rho = length(p.xy);
        if (rho < 0.5 || rho > DUST_REACH) continue;
        float h = -p.z, out1 = max(rho - 1.0, 0.0);
        // The sheet: as thin as a veil by the ring, looser further out, the same amount of dust through it everywhere.
        float centre = 0.22 * max(rho - 0.85, 0.0), thick = 0.06 + 0.08 * out1;
        float sheet = exp(-(h - centre) * (h - centre) / (thick * thick)) * 0.10 / thick;
        float shape = sheet * (1.0 - smoothstep(DUST_REACH * 0.45, DUST_REACH * 0.95, rho)) * smoothstep(0.55, 0.95, rho) * smoothstep(-0.04, 0.02, h)
                    * smoothstep(0.15, 0.6, t - look.sees.x);
        if (shape < 0.01) continue;
        float lr = log(rho);
        // Along a streak the spiral's own angle stays the same (CloudRing3's funnel winds the same way), and the dust runs in down it.
        float2 sw = Turn(p.xy / rho, lr * 2.6);
        float v = lr + flow;
        float streak = Threads(float3(sw * 1.4 + 0.2, v * 0.16 + 0.37), 9.0);
        float clump = saturate(Cloud(float3(sw * 0.28 + 0.6, v * 0.06 + 0.11)) * 1.9 - 0.55);
        if (streak * clump < 0.01) continue;
        float grain = 0.5 + 0.5 * Cloud(float3(sw * 3.1 + 0.4, v * 0.85 + h * 0.6));
        float d = shape * streak * clump * grain * (0.45 + 0.55 * exp(-out1 * 0.7)) * strength;
        // The ring lights what is near it: a faint sheen on the dust, and the odd grain that flashes as it tumbles.
        float lit = exp(-out1 * 1.3);
        float2 at = float2(atan2(sw.y, sw.x) * 57.3, v * 55.0), f = frac(at) - 0.5;
        float luck = Hash(floor(at) + look.seed * 7.0);
        float glint = smoothstep(0.96, 1.0, luck) * exp(-dot(f, f) * 28.0) * (0.55 + 0.45 * sin(look.time * (4.0 + 40.0 * luck) + luck * 90.0));
        light += trans * (look.rimTint * 0.05 * d + glints * glint * streak * shape * strength * 6.0) * lit * stride;
        trans *= exp(-d * stride * 9.0);
    }
    return float4(light, 1.0 - trans);
}

// The dust with the rest of what one surface draws: in front of it for those who look in, behind it for those who look from its
// back. side: as MouthCore has it.
float4 WithDust(float4 v, float3 o, float3 ray, WormholeLook look, float strength, float side)
{
    if (strength <= 0.0) return v;
    float4 dust = DustVolume(o, ray, look, strength);
    float cover = 1.0 - (1.0 - v.w) * (1.0 - dust.w);
    return side > 0.0 ? float4(v.rgb * (1.0 - dust.w) + dust.rgb, cover) : float4(v.rgb + dust.rgb * (1.0 - v.w), cover);
}

// The cloud body and the shock wave are drawn exactly once along every line of sight: from the mouth's flat surface
// when the line crosses it steeply, and from two upright cards through the axis (FieldMesh.Cards) when it runs near
// edge on, where the flat surface can't reach both halves. The march gives the same result whichever surface starts
// it, so the hand-over is invisible.
#define CARD_SPLIT 0.25
// How much of it the flat surface draws for this line of sight; the cards draw the rest, so neither ends in a line.
float FromSurface(float rayZ) { return smoothstep(CARD_SPLIT - 0.06, CARD_SPLIT + 0.06, abs(rayZ)); }
// How much the opening may bend what is behind it, for this line of sight. What it bends it lays over the scene as a solid
// layer, and the game averages that with the cards' cloud instead of putting the cloud on top: a dark lens with an edge of its
// own, right through the cloud. So there is none of it left where the cards begin to draw.
float MayBend(float rayZ) { return smoothstep(CARD_SPLIT + 0.06, CARD_SPLIT + 0.50, abs(rayZ)); }   // (a long, gentle fade: seen nearly edge on it never pops)

// How much of the cloud body there is: a faint wisp when space first tears, thickening as the ring steadies, thinning as
// it gives way.
float Stood(WormholeLook look) { return look.stage <= 1.0 ? 0.06 + 0.94 * pow(smoothstep(WARP_UNTIL, 1.0, look.stage), 2.2) * step(WARP_UNTIL, look.stage) : 1.0 - smoothstep(1.2, 1.85, look.stage); }

// How unsteady it is at a stage, 0..1: burning orange while it is torn open, settling to blue as the ring steadies; going
// back through violet to orange as it fails. The bang itself is blue-white. Same curve as MouthCycle.Unsteady.
float Unsteady(float s) { return s < 1.0 ? 1.0 - smoothstep(0.58, 0.98, s) : s <= 2.0 ? smoothstep(1.08, 1.70, s) : 0.0; }

// Which parts of it turn first, 0 (first) .. 1: broad tongues swept round with the cloud, not spokes.
float Patch(float2 xy, WormholeLook look)
{
    float a = atan2(xy.y, xy.x) + 1.5 * length(xy) * (look.way < -0.5 ? -1.0 : 1.0) - look.time * 0.22 + look.seed;
    return saturate(0.5 + 0.30 * sin(a + 0.8 * sin(look.time * 0.31)) + 0.20 * sin(2.0 * a + 1.9 - look.time * 0.13)
                  + 0.35 * (Cloud(float3(xy * 0.22 + 0.4, look.time * 0.03)) - 0.5));
}

// Its colours. From the front, blue when steady and orange when not, the change licking round it in patches (dir: which way
// round); from behind always ember orange. Blended through the edge-on view; a station gate is the same both ways.
void SideTint(inout WormholeLook look, float trueRayZ, float patch1)
{
    float hot = Unsteady(look.stage);
    hot = smoothstep(0.0, 1.0, hot * 1.9 - patch1 * 0.9);
    float3 violet = float3(0.58, 0.32, 0.86), orange = float3(1.0, 0.40, 0.10);
    look.rimTint = hot < 0.5 ? lerp(look.rimTint, violet, hot * 2.0) : lerp(violet, orange, hot * 2.0 - 1.0);
    look.deepTint = lerp(look.deepTint, float3(0.20, 0.050, 0.025), hot);
    float toFront = abs(look.way) < 0.5 ? 1.0 : smoothstep(-0.12, 0.12, trueRayZ) * (1.0 - EMBER);
    look.rimTint = lerp(lerp(float3(1.0, 0.42, 0.12), float3(0.95, 0.15, 0.035), EMBER), look.rimTint, toFront);
    look.deepTint = lerp(float3(0.10, 0.025, 0.01), look.deepTint, toFront);
    // Before any of that, from every side: blood red, all but black.
    float blood = smoothstep(0.0, 1.0, Dark(look.stage) * 1.7 - patch1 * 0.7);
    look.rimTint = lerp(look.rimTint, float3(0.34, 0.004, 0.010), blood);
    look.deepTint = lerp(look.deepTint, float3(0.050, 0.002, 0.005), blood);
}

// The volumes seen from a point p of one of the cards (onYZ: the card in the plane x = 0, else y = 0), ray in the
// mouth's own frame (not mirrored). Only near edge on, and only on the card the ray crosses squarely.
float4 CardVolume(float3 p, float3 ray, WormholeLook look)
{
    float mine = 1.0 - FromSurface(ray.z);
    if (mine <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float side = abs(look.way) < 0.5 ? 1.0 : (ray.z >= 0.0 ? 1.0 : -1.0);
    SideTint(look, ray.z, 0.5);
    look.burst += Flare(look.stage);   // as the opening has it
    float3 o = p; float3 r = ray;
    if (abs(look.way) < 0.5 && ray.z < 0.0) { o.z = -o.z; r.z = -r.z; }   // a gate is the same from either side
    float4 v = CloudRing3(o, r, look, Stood(look) * mine, side);
    if (look.stage > 2.0 && look.sees.y > 0.0) v.rgb += ShockVolume3(o, r, saturate((look.stage - 2.0) / SHOCK_SPAN), look, side) * mine;
    return WithDust(v, o, r, look, DUST * mine, side);
}

float4 MouthCore(float2 xyPlane, float3 ray, float front, WormholeLook look, int steps)
{
    float side = front > 0.5 ? 1.0 : -1.0;
    // One body seen from either side: from behind it is the dark side, ember orange on black (cloud, glow, filaments; the
    // electric edge stays white-hot), blending smoothly through the edge-on view. A station gate is the same both ways.
    SideTint(look, ray.z * side, Patch(xyPlane, look));
    // Near edge on the cards draw the cloud body and the shock wave instead (CardVolume).
    float volumes = FromSurface(ray.z);
    float2 xy = xyPlane;
    // The cloud and the waves are one body in space, not a mirrored pair: they are looked through the way the eye really looks.
    float3 through = float3(ray.xy, ray.z * side);
    float r = max(length(xy), 1e-4);
    // The surface reaches far out for the shock wave and for side views of the cloud ring; until the shock comes, only
    // the ring is drawn out there.
    // The cloud storm grows with the ring: a faint wisp when space first tears, thickening as the ring steadies; it
    // thins away as the ring gives way.
    float stood = Stood(look) * volumes;
    // (Before the far part is told from the near: a standing ring flares a little all the time, and a cloud brighter on one
    // side of that line than on the other shows it as a hard circle.)
    float flare = Flare(look.stage) + look.burst;
    look.burst = flare;
    if (r > 2.05)
    {
        // Out here there is only the cloud ring and, once it has shut, the shock wave.
        float4 far1 = CloudRing(xyPlane, through, look, stood, side);
        if (look.stage > 2.0)
            far1.rgb += ShockVolume(xyPlane, through, saturate((look.stage - 2.0) / SHOCK_SPAN), look, side) * volumes + BangGlow(xyPlane, through, look);
        return WithDust(far1, float3(xyPlane, 0.0), through, look, DUST * volumes, side);
    }
    float2 dir = xy / r;

    // The edge, held by points that each tear at their own time: ragged where it is still tearing, d = outside it in radii.
    float moving;
    float R = EdgeRadius(dir, look, moving);
    // Restless whenever it isn't simply holding open (the stage arrives packed, so 1 is only nearly 1).
    float unsettled = Unsettled(moving, look);
    float open = step(0.002, R);
    float d = open > 0.0 ? r - R * Wobble(dir, unsettled, look) : r;
    float inside = open * smoothstep(0.006, -0.006, d);

    // Before it has torn, only a faint glow where space is gathering. Hottest where it is tearing.
    // Burning unevenly: stretches of the edge flare white while others smoulder, and the stretches crawl.
    float burn = Cloud(float3(dir * 2.2 + 0.4, look.time * 0.35 + r * 0.5));
    float uneven = lerp(1.0, 0.15 + 1.9 * burn * burn, unsettled > 0.0 ? 0.85 : 0.45);
    // (What is left once it has shut is a point with a faint halo, not a disc.)
    float left = look.stage > 1.0 ? exp(-r * r * 700.0) * 2.5 + exp(-r * 16.0) * 0.12 : exp(-r * r * 40.0) * 2.5;
    float3 light = open > 0.0 ? Rim(d, dir, look) * (0.55 + 1.6 * moving) * uneven : look.rimTint * left * flare * (1.0 - 0.80 * Dark(look.stage));
    light += Bolt(xy, look);
    light += look.rimTint * exp(-r * r * 9.0) * 0.10 * saturate(1.2 - look.stage) * smoothstep(0.0, WARP_UNTIL, look.stage);
    // Space being gathered: a faint, broken shimmer drawn inwards, strongest just before it tears.
    float s0 = look.stage;
    float gather = s0 < WARP_UNTIL ? s0 / WARP_UNTIL : s0 < 0.55 ? 1.0 - (s0 - WARP_UNTIL) / (0.55 - WARP_UNTIL) : 0.0;
    if (s0 > 2.0) gather = 0.6 * pow(1.0 - saturate((s0 - 2.0) / (AFTER_UNTIL - 2.0)), 2.0);   // the settling after it shuts
    if (gather > 0.0)
    {
        float bands = pow(0.5 + 0.5 * sin(r * 14.0 + look.time * 5.0 + CloudNoise(float3(dir * 0.8, look.time * 0.1)) * 7.0), 6.0);
        float broken = Cloud(float3(dir * 1.3 + 0.2, r * 1.5 - look.time * 0.25));
        light += look.rimTint * bands * broken * broken * exp(-r * 1.6) * smoothstep(1.5, 0.2, r) * gather * (0.30 + 0.45 * Dark(s0));
    }
    // The shock ring it leaves when it pinches shut.
    if (look.stage > 2.0)
    {
        // The shock wave as it pinches shut: a blinding flash, then a vast rippling sheet of cloudy gas tearing outwards
        // on its own tilted plane (ShockVolume).
        float k = saturate((look.stage - 2.0) / SHOCK_SPAN);
        // The flash is a small round core with a soft halo, by how near the line of sight passes the middle: drawn on the surface
        // itself it stood there as a flat white board, seen from the side. It comes in 0.1 s and is gone after 0.7 s.
        float past = length(cross(float3(xyPlane, 0.0), normalize(ray))), spent = saturate(k * 4.5);
        float flash = (exp(-past * past * (70.0 + 300.0 * k)) * 5.0 + exp(-past * 8.0) * 0.25) * smoothstep(0.0, 0.035, k)
                    * (1.0 - spent) * (1.0 - spent) * smoothstep(0.12, 0.55, abs(ray.z));
        light += lerp(look.rimTint, float3(0.85, 0.93, 1.0), 0.65) * flash + ShockVolume(xyPlane, through, k, look, side) * volumes + BangGlow(xyPlane, through, look);
    }
    float cover = saturate(dot(light, float3(0.2, 0.35, 0.45)));
    // Dark energy: it doesn't shine, it swallows. A ragged darkness gathers where it will tear and bleeds out round it,
    // putting out the stars behind, in slow tongues that reach and draw back.
    float dark = Dark(s0) * smoothstep(0.06, 0.34, s0);
    if (dark > 0.0)
    {
        float tongues = Cloud(float3(Turn(dir, r * 1.1 - look.time * 0.10) * 0.55 + 0.1, r * 0.35 - look.time * 0.09));
        float reach = 0.26 + 0.85 * tongues * tongues;
        cover = max(cover, dark * 0.94 * exp(-pow(max(d, 0.0) / reach, 1.4)) * (1.0 - smoothstep(1.5, 2.0, r)));
    }

    if (d < 0.012)
    {
        // From behind it looks the same, a funnel going in, but dark grey-red inside: the wrong side of a one-way door.
        WormholeLook inner = look;
        if (front < 0.5 || EMBER > 0.5)
        {
            inner.deepTint = float3(0.09, 0.015, 0.015);
            inner.rimTint = float3(0.30, 0.05, 0.04);
            inner.lightTint = float3(0.42, 0.08, 0.06);
        }
        // Seen through the surface across it: the ripples bend the way in, gather its light on their crests like water over
        // sand, and catch a breath of the ring's own light. By the ring it starts to turn up into the torus.
        float height;
        float2 lean = Ripple(xy, 0.0, look, height);
        float edge = min(d, 0.0);
        float2 tilt = lean + dir * 0.55 * exp(edge / 0.10);
        // (Right at the eye the surface lets go, or the whole view would rock as it is crossed.)
        float settled = smoothstep(0.0, 0.9, look.eyeOut);
        tilt *= settled; height *= settled;
        float3 bent = normalize(ray + float3(tilt * 0.060, 0.0));
        // From afar, a funnel of gas. As the eye comes up to it, the tunnel itself: the very one the ride shows, at the same
        // place, so going through the plane changes nothing.
        float near1 = front > 0.5 || FROM_BEHIND > 0.5 ? 1.0 - smoothstep(0.9, 3.1, look.eyeOut) : 0.0;
        float3 within = float3(0.0, 0.0, 0.0);
        if (near1 < 1.0) within = Interior(float3(xy + tilt * 0.022, 0.0), bent, inner, steps);
        if (near1 > 0.0)
        {
            WormholeLook ride = look;
            ride.ride = 1.0; ride.bend = 0.0; ride.burst = 0.0;
            if (STORM > 0.5) StormTints(ride);
            float gone;
            float2 from = IntoThroat(xy + tilt * 0.012);
            bent = normalize(ray + float3(tilt * 0.016, 0.0));   // far down a straight tunnel a little bending goes a long way
            // An entrance is the tunnel's back end; an exit its front end, and the tunnel lies the other way round.
            // Into its back one goes as into an entrance, seen the other way round.
            bool behind = FROM_BEHIND > 0.5 && front < 0.5, leaving = look.way < -0.5 && !behind;
            float3 at1 = float3(leaving || behind ? -from.x : from.x, from.y, look.tunnelZ);
            float3 to1 = leaving ? float3(-bent.x, bent.y, -bent.z) : float3(behind ? -bent.x : bent.x, bent.yz);
            float3 ahead1 = Tunnel(at1, to1, PlanRoute(ride), ride, leaving ? -1e4 : look.tunnelZ - 1e-3, leaving ? look.tunnelZ + 1e-3 : 1e4, gone);
            within = lerp(within, ahead1 * TUNNEL_GAIN, near1);
        }
        within = lerp(within, look.rimTint * dot(within, float3(0.5, 0.7, 0.6)) * 1.8, 0.96 * dark);   // nothing but red in there at first
        light += within * max(1.0 + 0.34 * height, 0.2) * inside * (front < 0.5 ? lerp(0.6, 1.0, near1) : 1.0) * (1.0 - 0.55 * dark);   // and darker from behind, and at first
        float crest = saturate(height);
        light += lerp(look.rimTint, Heat(float3(0.80, 0.92, 1.0), look), 0.30) * crest * crest * (0.016 + 0.055 * exp(edge / 0.40)) * inside;
        // Gloss: the inside of the edge is a curved, glassy surface. A sheen just inside it, and a highlight that catches
        // the light from one side and slowly slides round. (No second bright line: it read as a double ring.)
        if (d < 0.0)
        {
            float angle = atan2(dir.y, dir.x);
            float sheen = exp(d / 0.06) * inside;
            float catchLight = pow(saturate(dot(dir, float2(-0.55, 0.83)) * 0.5 + 0.5), 7.0)
                             + 0.6 * pow(0.5 + 0.5 * cos(angle - look.time * 0.23 - 2.0), 14.0);
            float3 gloss = lerp(look.rimTint, Heat(float3(0.92, 0.96, 1.0), look), 0.55);
            light += gloss * sheen * (0.08 + 0.75 * catchLight) * smoothstep(0.35, 1.0, R);
        }
        cover = max(cover, inside);
    }
    if (d > -0.004 && open > 0.0)
    {
        // The filaments grow where it has opened, and thrash as it closes.
        float thrash = look.stage > 1.0 ? 1.0 + 1.5 * (look.stage - 1.0) : 1.0;
        // Everything drawn only near the ring fades to nothing before the far zone begins (r 2.05): no seam, at any angle.
        float nearFade = 1.0 - smoothstep(1.55, 2.0, r);
        float3 corona = Corona(max(d, 0.0), dir, 0.9 * thrash, look) * smoothstep(1.0, 0.35, d) * smoothstep(0.35, 1.0, R) * 0.7 * nearFade;
        // Depth: two more veils of filaments a little behind the plane and a little in front, each seen along the eye's
        // ray, so they slide against each other as you move round it, dimmer and deeper-coloured the further back.
        if (abs(ray.z) > 0.15)
        {
            corona += CoronaLayer(xy + ray.xy / ray.z * 0.20, 1.6 * thrash, 0.20, 0.37, look) * lerp(float3(1.0, 1.0, 1.0), look.deepTint * 3.0, 0.35) * nearFade;
            corona += CoronaLayer(xy - ray.xy / ray.z * 0.10, -0.7 * thrash, 0.13, 0.71, look) * nearFade;
        }
        light += corona;
        cover = max(cover, saturate(dot(corona, float3(0.25, 0.35, 0.40))) * 0.6);
    }
    // The cloud storm round the rim, over everything behind it (only while the ring stands; it thins as it gives way).
    float4 storm = CloudRing(xyPlane, through, look, stood, side);
    light = light * (1.0 - storm.w) + storm.rgb;
    cover = 1.0 - (1.0 - cover) * (1.0 - storm.w);
    return WithDust(float4(light, cover), float3(xyPlane, 0.0), through, look, DUST * volumes, side);
}

// How far the opening's surface reaches (FieldMesh.Outer): what it draws fades out softly before that edge, so a wave or
// cloud seen at a grazing angle never ends in a hard line.
#define SURFACE_OUTER 14.0

// The whole mouth as seen at one point of its plane (MouthCore), faded out towards the edge of its surface.
float4 Mouth(float2 xy, float3 ray, float front, WormholeLook look, int steps)
{
    float edge = 1.0 - smoothstep(SURFACE_OUTER * 0.7, SURFACE_OUTER * 0.98, length(xy));
    return MouthCore(xy, ray, front, look, steps) * edge;
}

// ---- The streamers off a ship in the tunnel (Game/Effects/Streamers.cs) ----
// Where the middle of one is across its card at s along it (x), and how steeply it runs there (y): on the block where it
// begins, swinging wider the further it trails.
float2 StreamerAt(float s, float t, float seed)
{
    float a = s * 5.5 - t * 2.1 + seed, b = s * 10.5 - t * 3.3 + seed * 1.7, c = s * 18.0 - t * 4.7 + seed * 2.3;
    float waves = 0.62 * sin(a) + 0.28 * sin(b) + 0.10 * sin(c), bends = 3.41 * cos(a) + 2.94 * cos(b) + 1.80 * cos(c);
    float lean = 0.40 * pow(s, 0.3);
    return float2(lean * s * waves, lean * (1.3 * waves + s * bends));
}

// A smooth swing from 0 up to 1, down to -1 and back as x goes from 0 to 1: nearly a sine, and cheaper.
float Swing(float x) { return 10.4 * x * (1.0 - x) * (1.0 - 2.0 * x); }

// How close q is to the nearest of the threads, each this wide: 1 on one of them, falling away to 0.
float NearThread(float q, float3 threads, float width)
{
    float3 apart = abs(q - threads);
    float near = min(min(apart.x, apart.y), apart.z) / width;
    return exp(-near * near);
}

// Whether a spark is in its cell, softly: thick is how many cells have one there (0 to 1), luck the cell's own number (0 to 1).
// On average that lets in thick + 1/28 of them, and none at all where thick is 0. (Streamer's glow counts on just that.)
float SparkThere(float thick, float luck) { return saturate((thick - luck) * 14.0 + 1.0) * saturate(thick * 28.0); }

// Four numbers from 0 to 1 for one spark, from its cell (along, across) and its layer: integer maths as in KnotHash, cheap
// and the same wherever it is asked. Along it repeats every 1024 cells, as the flow in Streamer is wrapped.
float4 SparkHash(float along, float across, float layer)
{
    uint key = (uint(int(along)) & 1023u) | ((uint(int(across) + 64) & 127u) << 10u) | (uint(int(layer)) << 17u);
    uint h = key * 747796405u + 2891336453u;
    uint word = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    word = word ^ (word >> 22u);
    return float4(float(word & 255u), float((word >> 8u) & 255u), float((word >> 16u) & 255u), float(word >> 24u)) / 255.0;
}

#define SPARK_LAYERS 3

// s: how far along, 0..1; y: across, -1..1 (a quarter of its length); strength: 1 as made; burnt: 0 in the tunnel, 1 in
// the dark passage, where it is embers. sStep and yStep: how much s and y change to the next pixel to the right (x) and to the
// next one down (y), which tells how big a pixel is there. Returns light, and how much it covers; sparkle: how much of that
// light is the sparks', which move.
float4 Streamer(float s, float y, float t, float seed, float strength, float burnt, float2 sStep, float2 yStep, out float sparkle)
{
    sparkle = 0.0;
    // Clear at both ends and to both sides, whatever runs along it.
    float ends = smoothstep(0.0, 0.07, s) * pow(saturate(1.0 - s), 1.7), sides = smoothstep(1.0, 0.55, abs(y));
    float shown = ends * sides * strength;
    if (shown <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 mid = StreamerAt(s, t, seed);
    float off = y - mid.x, wide = 0.030 + 0.15 * s;
    float breath = 0.65 + 0.35 * sin(s * 9.0 - t * 2.6 + seed * 3.1);
    float haze = (exp(-off * off / (wide * wide)) * 0.65 + exp(-off * off / (wide * wide * 7.0)) * 0.35) * breath;
    float3 light = lerp(float3(0.10, 0.34, 1.0), float3(1.0, 0.16, 0.03), burnt) * haze * 0.13;
    float3 glow = lerp(float3(0.14, 0.42, 1.0), float3(1.0, 0.20, 0.03), burnt), heart = lerp(float3(0.60, 0.84, 1.0), float3(1.0, 0.66, 0.30), burnt);
    float cover = haze * 0.035;

    // The swarm: thousands of sparks, each a point of light a pixel or two wide, thick where they leave the block, flung wider
    // and thinner as they trail, and gathered in threads that wind round each other. They aren't drawn one by one: the streamer
    // is cut into cells that flow back along it, one spark in each, and a pixel looks only at its own cell and the eight round
    // it, in each of three layers of finer and coarser cells. So it costs the same however many there are.
    // Lengths are the streamer's own: across its card, where its middle is, how steeply that runs, and their change per pixel.
    float b = 0.25 * y, centre = 0.25 * mid.x, slope = 0.25 * mid.y;
    float2 bStep = 0.25 * yStep;
    // The swarm's half width, and the pixel's place in it: 0 in the middle, 1 at its edge. And how fast that changes per pixel.
    float spread = 0.010 + 0.055 * s, q = (b - centre) / spread;
    float2 qStep = (bStep - sStep * (slope + q * 0.055)) / spread;
    // Pixels to one length, across: the card is kept turned to the eye, so that way it is never foreshortened.
    float perLength = 1.0 / max(length(bStep), 1e-7);
    // Three threads that leave the block as one and part as they trail, each this wide; and how fast each moves across as s grows.
    float3 threadAt = float3(7.0, 9.3, 11.9) * s - float3(1.9, 2.5, 3.1) * t + seed * float3(0.37, 0.61, 0.83) + float3(0.0, 2.1, 4.2);
    float parting = saturate(s / 0.40), parted = 0.75 * parting * parting * (3.0 - 2.0 * parting), partSlope = 11.25 * parting * (1.0 - parting);
    float3 threads = parted * sin(threadAt), threadSlope = partSlope * sin(threadAt) + parted * float3(7.0, 9.3, 11.9) * cos(threadAt);
    float thread = 0.10 + 0.20 * s;
    // The sparks are thickest in the middle of the swarm and on its threads, and brighter there too. Where they are drawn as their
    // glow, a thread thinner than two and a half pixels on the screen is drawn that wide, and as much fainter as it is wider: so far
    // off it never turns into a hard flickering line, nor gives more light than its sparks would. (So that it keeps its light, the
    // share of a thread that goes with its square is made up for by how much wider it is, and how far it is from the middle of the
    // swarm is taken where the thread itself is.)
    float3 widened = max(float3(1.0, 1.0, 1.0), 2.5 / thread * float3(length(qStep - threadSlope.x * sStep), length(qStep - threadSlope.y * sStep), length(qStep - threadSlope.z * sStep)));
    float3 fromThread = abs(q - threads) / (thread * widened), onThread = exp(-fromThread * fromThread) / widened;
    float3 threadMiddle = exp(-threads * threads * 1.1), onThreadMiddle = threadMiddle * onThread, onThreadSquared = onThreadMiddle * widened * onThread;
    float nearHere = max(max(onThread.x, onThread.y), onThread.z);
    float nearMiddle = max(max(onThreadMiddle.x, onThreadMiddle.y), onThreadMiddle.z) + max(max(onThreadSquared.x, onThreadSquared.y), onThreadSquared.z);
    float middle = exp(-q * q * 1.1);
    float sum = 0.0, hot = 0.0;
    for (int i = 0; i < SPARK_LAYERS; i++)
    {
        float n = float(i);
        // Finer cells hold many small faint sparks, coarser ones fewer and brighter. Each layer runs back at its own pace and
        // sways its own way, so the three slide through each other.
        float along = n < 0.5 ? 420.0 : n < 1.5 ? 200.0 : 80.0;      // cells along the whole streamer
        float rows = n < 0.5 ? 14.0 : n < 1.5 ? 8.0 : 4.0;            // cells across half the swarm
        float pace = n < 0.5 ? 0.42 : n < 1.5 ? 0.50 : 0.36;          // how fast they flow back, in lengths a second
        float size = n < 0.5 ? 0.00035 : n < 1.5 ? 0.0005 : 0.0006;   // a spark's own size, in lengths
        float bright = n < 0.5 ? 1.8 : n < 1.5 ? 2.6 : 4.5;           // and how bright it is, close enough to be seen whole
        float fill = n < 0.5 ? 0.95 : n < 1.5 ? 0.70 : 0.40;          // how many of the cells have one, where they are thickest
        // (Further back they sway wider.)
        float swayAt = s * (6.0 + 2.0 * n) - t * (1.3 + 0.4 * n) + seed * 0.13 + 1.7 * n, swayBy = 0.12 + 0.20 * s;
        float sway = swayBy * sin(swayAt), swaySlope = 0.20 * sin(swayAt) + swayBy * (6.0 + 2.0 * n) * cos(swayAt);
        // The pixel among this layer's cells: along, flowing back (wrapped every 1024 cells, as SparkHash repeats, so nothing
        // jumps), and across. How far one cell is in pixels, either way.
        float2 cell = float2(s * along + 1024.0 * (1.0 - frac(t * pace * along / 1024.0)), (q + sway) * rows);
        float2 uStep = sStep * along, vStep = (qStep + sStep * swaySlope) * rows;
        float det = uStep.x * vStep.y - uStep.y * vStep.x;
        // A spark's size in pixels, never under about one: a smaller one keeps its light, spread over that. So none shimmers in
        // and out as it goes further off or comes nearer.
        float own = size * perLength, drawn = max(own, 0.55), gain = bright * own * own / (drawn * drawn);
        // Cells closer than about two pixels can't each be told apart: there the layer is drawn as the glow its sparks would give.
        float cellPx = 1.0 / max(max(length(uStep), length(vStep)), 1e-6);
        float sharp = saturate(cellPx / (1.6 * drawn) - 1.0);
        // (What the sparks below give on average: how many cells let one in (thick + 1/28) times how bright the thread makes it,
        // (0.5 + 0.5 near), written out so that a widened thread keeps its light; 0.29 for their own brightness and twinkle; the
        // disc each is spread over; and how many cells there are to a pixel.)
        float thin = 0.14 * fill * middle + 1.0 / 28.0;
        float even = (0.5 * thin * (1.0 + nearHere) + 0.43 * fill * nearMiddle) * saturate(28.0 * fill * middle * (0.14 + 0.86 * nearHere))
                   * 0.29 * 6.2832 * drawn * drawn * abs(det);
        float sparks = (1.0 - sharp) * even, hotter = 0.12 * sparks;   // (so many, so faint, they blur into their colour)
        if (sharp > 0.0 && abs(cell.y) < rows * 1.45 + 1.5)
        {
            float inv = 1.0 / (abs(det) > 1e-12 ? det : 1e-12);
            float2 alongPx = float2(vStep.y, -vStep.x) * inv, acrossPx = float2(-uStep.y, uStep.x) * inv;   // one cell either way, in pixels
            float2 home = floor(cell), inside = cell - home;
            float spot = 0.7213 / (drawn * drawn);
            for (int dj = -1; dj <= 1; dj++)
            {
                float row = home.y + float(dj);
                // How thick and bright the sparks are in that row, by its middle (so every pixel a spark touches agrees on it).
                float qRow = (row + 0.5) / rows - sway, near = NearThread(qRow, threads, thread);
                float rowThick = fill * exp(-qRow * qRow * 1.1) * (0.14 + 0.86 * near), rowBright = 0.5 + 0.5 * near;
                if (rowThick < 0.004) continue;
                for (int di = -1; di <= 1; di++)
                {
                    float4 h = SparkHash(home.x + float(di), row, seed * 3.0 + n);
                    float there = SparkThere(rowThick, h.x) * rowBright;   // (softly, so none blinks out as a thread moves off it)
                    if (there <= 0.0) continue;
                    // Where in its cell it is, wandering a little, and how far that is from the pixel.
                    float2 place = float2(0.15 + 0.7 * h.y + 0.13 * Swing(frac(t * (0.4 + 0.9 * h.w) + h.y)),
                                          0.15 + 0.7 * h.z + 0.13 * Swing(frac(t * (0.3 + 0.8 * h.z) + h.x)));
                    float2 d = float2(float(di), float(dj)) + place - inside;
                    float2 px = alongPx * d.x + acrossPx * d.y;
                    float lum = 0.30 + 0.70 * h.w * h.w;
                    float twinkle = 0.55 + 0.45 * Swing(frac(t * (0.8 + 2.2 * h.x) + 3.0 * h.z));
                    float e = there * lum * twinkle * exp2(-dot(px, px) * spot);
                    sparks += sharp * e;
                    hotter += sharp * e * lum * lum * lum;   // (only the brightest burn white)
                }
            }
        }
        sum += gain * sparks;
        hot += gain * hotter;
    }
    // The brightest of them white-hot, the rest their colour.
    light += glow * (sum - hot) + heart * hot;
    cover += 0.10 * sum;
    sparkle = sum * shown;
    return float4(light * shown, saturate(cover * shown));   // (never covering more than all of the pixel, at any strength)
}
// ---- end of Wormhole/WormholeField.hlsli ----

// ---- Solid things ----
// A mouth is a hole in space: what has gone through it is in there, seen through the opening and nowhere else, though the
// game still has it standing behind the opening. So the mouth, its shroud and the tunnel look themselves how far off the
// solid thing in a pixel is, and on which side of the opening.
#define NOTHING_THERE 1e6f
#define SHROUD_WIDTH 1.5f        // FieldMesh.Shroud
#define SHROUD_LENGTH 8.0f
#define SHIP_WIDTH 1.2f          // what passes through is never further from the axis than this
// Rock can't be told from a ship here. But it never moves: from where it begins behind the opening, nothing is taken for a ship.
static float RockAt = SHROUD_LENGTH;
// Seen past the edge a ship is hidden further than that: to where the rock itself does it, as far as the shroud hides it (RockFace.Closed).
static float HiddenTo = SHROUD_LENGTH;
// Those aboard have the rock out of their picture from this close before the opening on (RockFace.AllTheySee, Rocks.cs), in radii.
#define ROCK_GONE 0.35f

// How far off along the line of sight, in radii.
float SolidAt(float2 pixel, float3 screenRay, float radius)
{
#ifdef USES_DEPTH_BUFFER
    float hw = DepthBuffer[uint2(pixel)].r;
    if (hw > 0.0f)
        return ComputeZDepth(hw) * length(screenRay) / radius;
#endif
    return NOTHING_THERE;
}

// How little the game's upscaler may trust what it remembers of a pixel, 0..1. It goes by how solid things move, and our own
// surfaces have no such motion: where the tunnel's wall was and open space is now, it would keep rags of the wall.
static float Forget = 0.0f;
static bool Shielded = false;               // a station's shield is in front of it: counted for its real distance
// How much of a pixel our own picture covers: not what shows through or is bent by it, nor a ship in it.
// DLSS hears nothing of the above. All it is given of a pixel is how the solid thing in it moves and how far off that is; so
// where a rock stood behind the tunnel, its outline was left in it: the tunnel there was carried along with the rock, and all
// round it with the sky. Whatever is behind, what we cover moves as it does where there is nothing but sky.
static float Own = 0.0f;
static float Counts = 1.0f;                 // how much more than other see-through things at the same pixel (OverSky, and under a shield)
static float2 OwnMotion = float2(0.0f, 0.0f);
#ifdef WRITE_MOTION_VECTOR
// As PostProcess/SkyboxMotionVectorsPixel.hlsl has it: only the turning of the view moves the sky.
float2 SkyMotion(float2 pixel)
{
    float3 far1 = ComputeScreenRay(ScreenToUV(int2(pixel - 0.5f))) * 1e5f;
    float4x4 before = (float4x4)MatrixFromWorldTransform(PreviousCamera_.ViewTransform);
    float3 then = mul(mul(far1, (float3x3)Camera_.InvViewAt0Matrix), (float3x3)before);
    float4 clip1 = mul(float4(then, 1.0f), Camera_.ProjectionMatrix);
    return UVToScreen(clip1.xy / clip1.w * float2(0.5f, -0.5f) + 0.5f) - pixel + 0.5f;
}
#endif
// In a pixel where nothing of ours is drawn the game drops what we say: this much of the scene itself is drawn over it then.
#define BARELY 0.004f

// Ships further off than this in the tunnel are lost in the mist, in radii (Course.Mist).
float Mist(float radius) { return max(350.0f / radius, 5.0f); }
float Veil(float away, float radius)
{
    float mist = Mist(radius);
    return smoothstep(0.6f * mist, mist, away);
}

// ---- The light on a ship in the tunnel ----
// Bright gas streams back along the hull. No light of the game's reaches far enough for that, so it is laid over what is
// already drawn: from the depth of a pixel and of those beside it come the place of every bit of a ship and the way it faces.
float3 PlaceAt(int2 pixel)
{
#ifdef USES_DEPTH_BUFFER
    float hw = DepthBuffer[uint2(max(pixel, int2(0, 0)))].r;
    return (hw > 0.0f ? ComputeZDepth(hw) : 1e6f) * ComputeScreenRay(ScreenToUV(float2(pixel)));
#else
    return float3(0.0f, 0.0f, -1e6f);
#endif
}

// p: the place in the tunnel, its way of travel as z, in radii; away: how far off, in metres; scene: the pixel as the game has lit it.
float3 HullLight(float2 pixel, float3 p, float away, bool indoors, float3 scene, WormholeLook look)
{
    // Not in the cabin round the player's eyes, nor on their own hands.
    float there = indoors ? smoothstep(18.0f, 30.0f, away) : smoothstep(2.0f, 6.0f, away);
    if (there <= 0.0f) return float3(0.0f, 0.0f, 0.0f);
    int2 at = int2(pixel);
    float3 here = PlaceAt(at), left = PlaceAt(at - int2(1, 0)), right = PlaceAt(at + int2(1, 0)), up = PlaceAt(at - int2(0, 1)), down = PlaceAt(at + int2(0, 1));
    // Of each pair the one on the same face, or every edge would shine wrongly.
    float3 dx = abs(left.z - here.z) < abs(right.z - here.z) ? here - left : right - here;
    float3 dy = abs(up.z - here.z) < abs(down.z - here.z) ? here - up : down - here;
    float3 n = cross(dx, dy);
    n = length(n) > 1e-9f ? normalize(n) : -normalize(here);
    n = dot(n, here) > 0.0f ? -n : n;
    float facing = saturate(dot(n, -normalize(here)));
    float sideways = 1.0f - abs(dot(n, AxisAhead));                 // the bow and the stern stay dusky
    float stream = smoothstep(0.55f, 0.85f, CloudNoise(float3(p.xy * 0.55f, p.z * 0.32f + look.time * 1.9f)));
    float flash = pow(max(0.0f, sin(look.time * 1.7f) * sin(look.time * 2.9f + 1.0f)), 14.0f) * 3.0f;
    float edge = pow(1.0f - facing, 3.0f);
    // The hull's own paint, as far as the light on it tells.
    float bright = max(scene.r, max(scene.g, scene.b));
    float3 paint = lerp(float3(0.42f, 0.42f, 0.42f), scene / max(bright, 1e-4f) * 0.60f, 0.45f * saturate(bright * 200.0f));
    return there * (paint * (look.rimTint * (0.05f + 0.24f * sideways * stream + 0.5f * flash * sideways) + look.deepTint * 0.10f)
                    + look.rimTint * edge * (0.14f + 0.40f * stream));
}
// How much of the pixel itself goes into what is laid over it: next to nothing, but the game drops what covers nothing.
#define OVER 0.05f

// Where the mist inside hides a ship from those who look in, in radii (Doorway.Deep).
float Deep(float radius) { return min(4.0f, 240.0f / radius); }

// How deep behind an opening a ship that goes in can be, bow and all, in radii. The mask leaves room for it that far, and what
// stands further off is none of it.
float Pocket(float radius) { return min(Deep(radius) + 3.5f, RockAt); }

// Whether a solid thing (a point of it, with the opening at z = 0 and the tunnel along +z) belongs to a ship that has gone in.
bool GoneIn(float3 p, float side, float to) { p.z *= side; return p.z > 0.0f && p.z < to && dot(p.xy, p.xy) < SHIP_WIDTH * SHIP_WIDTH; }

// What to ask of the game for the mask to stand this far off (linear depth, in metres), at a pixel whose own surface is at w.
// The game's OffsetDepth turns a distance into a depth with the far plane's share the wrong way round (HWDepth in
// Common/Math/Projection.hlsli adds what LinearizeDepth adds too), so everything lands nearer, and the more the further off it
// is: the mask stood before the tunnel's own wall, and was lit as if it were a ship. Here that is taken off beforehand.
// And the pass the mask is drawn in has the surface's depth pushed nearer by MAGIC_Z_BIAS before it (Geometry/Template_Vertex.hlsli:
// z times 1.008 against z-fighting), which OffsetDepth reads back as the surface standing 0.8% nearer than it does: so the mask
// landed 0.8% of the surface's own distance short of where it was asked to stand. On the tunnel's far end wall, some 3.5 km off,
// that put the mask at the exit (0.5% and half a metre behind its plane) some 25 m before the plane instead: the see-through pass
// took it for a ship in there, lit it as a hull, and the end wall stood in the exit as a blue square while the far sky faded.
#define MASK_Z_BIAS 1.008f
float Further(float wanted, float w)
{
    float share = 2.0f * Camera_.ProjectionMatrix._33 / Camera_.ProjectionMatrix._43;
    return 1.0f / max(1.0f / wanted - share, 1e-7f) - w / MASK_Z_BIAS;
}

// How well a ship inside is seen through the opening: not at all when that is seen so near edge on that it is a sliver.
float Open(float rayZ) { return smoothstep(0.12f, 0.30f, abs(rayZ)); }

// Whether a line of sight goes through the opening on its way to something: within its torn edge, as that runs just now, and
// a little more. (Held against a true circle, the cloud had a step in it all round, just inside the edge.)
bool Through(float3 eye, float3 ray, float solidAt, float more, WormholeLook look)
{
    float plane = -eye.z / (abs(ray.z) > 1e-4f ? ray.z : 1e-4f);
    if (plane <= 0.0f || plane >= solidAt) return false;
    float2 hit = eye.xy + ray.xy * plane;
    float r = length(hit), stir;
    return r < 1.3f && r < EdgeRadius(hit / max(r, 1e-4f), look, stir) + more;
}

// How far the cloud round the ring is seen, along a line of sight from where it meets our surface (look.sees.y): up to the first
// solid thing, unless that isn't there for who looks. While a ship passes, what has gone in is hidden but through the opening
// (the shroud), and what is seen through it is only that: else what stands behind the opening is hidden, our own mask first of all.
float SeenUpTo(float3 eye, float3 ray, float solidAt, float surfaceAt, bool passing, float side, WormholeLook look)
{
    bool unseen = Through(eye, ray, solidAt, 0.03f, look);
    if (passing && GoneIn(eye + ray * solidAt, side, unseen ? RockAt : HiddenTo)) unseen = !unseen || Open(ray.z) <= 0.5f;
    return unseen ? 1e5f : solidAt - surfaceAt;
}

// Whether what a line of sight ends at has gone in and is seen past the edge of the opening, where it isn't there for who looks.
// (Not where the line goes through the opening, before that thing or after: the opening is drawn there, and covers it.)
bool PastEdge(float3 eye, float3 ray, float solidAt, float side, WormholeLook look)
{
    return solidAt < NOTHING_THERE * 0.5f && GoneIn(eye + ray * solidAt, side, HiddenTo) && !Through(eye, ray, NOTHING_THERE, 0.0f, look);
}

// Whether a line of sight meets the opening's flat surface, well within the reach of that (Mouth fades it out from 9.8 radii on).
bool Meets(float3 eye, float3 ray)
{
    float plane = -eye.z / (abs(ray.z) > 1e-4f ? ray.z : 1e-4f);
    return plane > 0.0f && length(eye.xy + ray.xy * plane) < SURFACE_OUTER * 0.7f;
}

// What has gone in and is hidden, behind the cloud round the ring and the glow of its rim: there one surface draws all of ours
// over the sky, and counts for all there is. That is the opening's surface, with the cards' share of the cloud as well, the two
// averaged as the game averages them beside the ship (ResolveOIT.hlsl); and the cards, where a line of sight doesn't meet it. The
// shroud's sky, the cloud and the rim would only be averaged (the game sorts nothing), and the ship would stand in them as its own
// pale shadow, with a gap in the bright line of the rim.
void OverSky(inout float4 ours, float4 cards, float2 uv, float emissivity)
{
    float open = (1.0f - ours.w) * (1.0f - cards.w);
    ours.rgb = (ours.rgb + cards.rgb) / max(ours.w + cards.w, 0.01f) * max(1.0f - open, 0.01f) + min(SampleSkyboxColor(uv) / emissivity, 4.0f) * open;
    ours.w = 1.0f;
    Own = 1.0f;
    Counts = 100.0f;
}

#ifdef USES_LBUFFER
// Whether the solid thing in a pixel, on the line of sight through a place on the screen, is of a ship that has gone in.
bool GoneThere(float2 pixel, float2 uv, float3 across, float3 upward, float3 normal, float3 eye1, float side1, float scale)
{
    float3 sight = ComputeScreenRay(uv);
    float there = SolidAt(pixel, sight, scale);
    sight = normalize(sight);
    return there < NOTHING_THERE * 0.5f && GoneIn(eye1 + float3(dot(sight, across), dot(sight, upward), -dot(sight, normal)) * there, side1, HiddenTo);
}

// What a mouth bends: the scene looked up along from (in view space) instead of straight through it. Not the opening itself,
// which stands in the scene as well (it would be seen a second time, beside itself), nor a ship that has gone in (it isn't
// there for those outside). eye1: the eye in the mouth's frame; across, upward, normal: its axes; w: the depth of the pixel.
float3 BentScene(float3 from, float2 screenUV, float w, float3 across, float3 upward, float3 normal, float3 eye1, float R, bool passing, float side1, float scale)
{
    float2 fromUV = ComputeUV(from / -from.z);
    // (Where what it bends lies off the screen there is nothing to show: it eases back to the scene as it is over the screen's outer
    // fifth, not a tenth, so turning the view never shows an edge.)
    float sound = ComputeRefractionFalloff(fromUV, w, 0.2f);
    float3 scene = ApplyRefractionFalloff(screenUV, LBuffer.SampleLevel(LinearSampler, fromUV, 0).rgb, sound);
    float3 fromRay = float3(dot(from, across), dot(from, upward), -dot(from, normal));
    float2 hits = eye1.xy - fromRay.xy * (eye1.z / (abs(fromRay.z) > 1e-4f ? fromRay.z : 1e-4f));
    float3 sky = SampleSkyboxColor(fromUV);
    if (passing)
    {
        // (The colour is mixed from four pixels, so all four are asked: the one alone was sky right beside the ship, and a thin bright
        // line was left all round it. And where the scene eases back to this pixel's own, that one is asked too, but only for its share:
        // what is bent to here may be hull that is still out.)
        float2 mixed = max(UVToScreen(saturate(fromUV)), 0.0f);
        bool gone = false;
        for (int k = 0; k < 4; k++)
            gone = gone || GoneThere(mixed + float2(float(k % 2), float(k / 2)), fromUV, across, upward, normal, eye1, side1, scale);
        if (gone) scene = sky;
        else if (sound < 1.0f && GoneThere(UVToScreen(screenUV) + 0.5f, screenUV, across, upward, normal, eye1, side1, scale))
            scene = lerp(SampleSkyboxColor(screenUV), LBuffer.SampleLevel(LinearSampler, fromUV, 0).rgb, sound);
    }
    return lerp(scene, min(sky, 4.0f), eye1.z * fromRay.z < 0.0f ? smoothstep(R + 0.22f, R + 0.12f, length(hits)) : 0.0f);
}
#endif

#if defined(TUNNEL_CLASSIC) || defined(TUNNEL_CITIZEN)
#define SURFACE 2.0f
#elif defined(TUNNEL_OPENING)
#define SURFACE (materialInstance.RefractiveIndex > 1.5f && materialInstance.RefractiveIndex < 2.5f ? 0.0f : materialInstance.RefractiveIndex)   // (never the tunnel)
#else
#define SURFACE materialInstance.RefractiveIndex
#endif

#ifdef PASS_UNLIT
#define NOTHING_HERE { discard; return; }
#else
#define NOTHING_HERE return
#endif

void __MaterialPixel(
    const in StageTransfer input,
    const in SafeZoneFieldMaterial materialInstance,
    const in ColorScaleCustomData entityInstanceCustomData,
    const in EmptyCustomData instanceCustomData,
    const in EmptyCustomData globalCustomData,
    inout MaterialOutputInterface output)
{
    // (The middle of the pixel. SV_Position has the half in it already: half a pixel off, the opening and the cards were not agreed on
    // which side of the edge a line of sight passes.)
    float2 screenUV = ScreenToUV(input.PositionScreenSpace.xy - 0.5f);
    float3 screenRay = ComputeScreenRay(screenUV);
    float3 eyeRay = normalize(screenRay);
    float3 normal = normalize(input.Custom.NormalView);
    float2 at = input.Custom.TexCoordFar;
    // How much that place changes to the next pixel to the right and to the next one down: the streamers draw their sparks a
    // pixel or two wide by it, however far off they are. (Taken here, before anything branches, where the pixels side by side
    // that it is worked out from are all still doing the same thing.)
    float2 atRight = ddx(at), atDown = ddy(at);
    int steps = (int)materialInstance.CollisionHighlightDistance;
    // For the mask: how much further off than this surface it stands, in metres.
    float further = 0.0f;
#ifdef PASS_UNLIT
    if (SURFACE > 2.5f || (SURFACE > 0.5f && SURFACE < 1.5f)) NOTHING_HERE;
    steps = max(8, steps / 2);   // (seen by itself only through a shield)
#endif

    uint packed = entityInstanceCustomData.PackedColor;
    WormholeLook look;
    look.rimTint = float3(materialInstance.UVScale.x, materialInstance.UVScale.y, materialInstance.HighlightStrength);
    look.deepTint = float3(0.20f, 0.13f, 0.42f);
    look.lightTint = float3(1.0f, 0.74f, 0.66f);
    float way = materialInstance.HighlightFalloffPower;
    look.begins = 0.0f;
    if (way > 3.5f)
    {
        float steps = floor(way * 0.25f);
        look.begins = steps / 32.0f;   // (Rules/TunnelRoute.cs PathSteps)
        way -= 4.0f * steps;
    }
    if (way < -1.5f)
    {
        EmberNow = 1.0f;   // the way out of the dark passage
        way = -1.0f;
    }
    look.time = fmod(Engine_.AnimationFrameTime, 3600.0f);
    look.burst = 0.0f;
    // (From 3072 up the mouth holds open, and the rest says how deep the ship passing through it reaches: Rules/MouthBits.cs.)
    bool heldOpen = (packed & 0xFFFu) >= 3072u;
    look.stage = heldOpen ? 1.0f : float(packed & 0xFFFu) / 3071.0f * 2.6f;
    float passingDeep = heldOpen ? float(((packed & 0xFFFu) - 3072u) & 63u) / 7.875f : 0.0f;
    float maskShare = float(((packed >> 12) & 3u) + 1u) * 0.25f;
    look.seed = float((packed >> 14) & 63u);
    look.arcDir = float((packed >> 20) & 63u);
    look.arcLife = float((packed >> 26) & 63u) / 63.0f;
    look.wakeAt = float2(0.0f, 0.0f);
    look.wakeAge = -1.0f;
    look.wakeAge2 = -1.0f;
    uint sizeBits = asuint(entityInstanceCustomData.Scale);
    bool isTunnel = SURFACE > 1.5f && SURFACE < 2.5f;
    bool passing = !isTunnel && (sizeBits & 0x200u) != 0u, aboard = !isTunnel && (sizeBits & 0x400u) != 0u;
    float side1 = !isTunnel && (sizeBits & 0x800u) != 0u ? -1.0f : 1.0f;   // which side of the opening they are on once in
    Shielded = !isTunnel && SURFACE < 3.5f && (sizeBits & 0x1000u) != 0u;   // (a bolt's or a streamer's size is a plain length: every other one had that bit set, and was all but gone)
    float said = side1 > 0.0f ? materialInstance.EdgeSmoothness : materialInstance.TransitionCloseDistance;
    if (!isTunnel && said > 0.5f)
    {
        HiddenTo = floor(said / 16.0f) / 7.875f;
        RockAt = clamp(fmod(said, 16.0f) - 1.0f, 0.02f, SHROUD_LENGTH);
    }
    // (And no further in than the ship reaches that goes through, where that is told: whatever else is behind the opening is seen. A ship
    // that only stood there was painted over by the opening's back and by the ring's cloud, all but its windows, and another opening, by
    // its mask, was taken for a ship as well and cleared away to the bare sky.)
    if (passing && passingDeep > 0.0f) HiddenTo = min(HiddenTo, passingDeep + 0.1f);
    // (Whole numbers below 2^24, so they come apart exactly.)
    float strengths = materialInstance.TransitionFarDistance;
    if (!isTunnel && SURFACE < 1.5f && strengths >= 0.0f && strengths < 1e6f)
    {
        // (And 262144 more for a Citizen tunnel, so what is seen of it through the opening is drawn so too: FieldMaterial.Strengths.)
        StyleNow = strengths >= 262144.0f ? 1.0f : 0.0f;
        strengths -= 262144.0f * StyleNow;
        TearBendNow = floor(strengths / 1024.0f) / 100.0f;
#ifndef PASS_UNLIT
        DustNow = fmod(strengths, 1024.0f) / 100.0f;   // (not in the mask: that stays exactly what stands behind the opening)
#endif
    }
#ifdef PASS_UNLIT
    if (isTunnel ? (sizeBits & 0x1FCu) != 0x100u : (sizeBits & 0x2000u) == 0u) NOTHING_HERE;   // (in the lanes)
#endif
    // In the tunnel those bits say how far along it is; its ends stand open. (Taken for a mouth only just forming, the waves on
    // the entrance's surface were gone from one frame to the next as the ship was moved.)
    if (isTunnel) look.stage = 1.0f;
    if (isTunnel && way > 2.0f)
    {
        StormNow = 1.0f;
        StormTints(look);
    }
    if (!isTunnel && (sizeBits & 7u) != 7u)
    {
        // (Rules/Wake.cs: where in bits 0-5, the first one's age in 23-31, how much younger the second is in 20-22 and 6-8.)
        look.wakeAt = (float2(float(sizeBits & 7u), float((sizeBits >> 3) & 7u)) - 3.0f) / 3.0f;
        look.wakeAge = float(packed >> 23) / 511.0f * 7.0f;
        uint gap = ((packed >> 20) & 7u) << 3 | ((sizeBits >> 6) & 7u);
        look.wakeAge2 = gap == 0u ? -1.0f : look.wakeAge - float(gap) * 7.0f / 63.0f;
        look.arcDir = 0.0f;
        look.arcLife = 0.0f;
    }
    // Shown as it was made the tunnel needs no lifting: 3 and 0.7 are guesses at what the game's eye would do to it.
    Strength = max(materialInstance.EmissivityStrength, 0.001f);
    Eye = Post_.Contrast > 500.0f ? exp2(Post_.Contrast - 1000.0f) : 0.0f;
    float lift = Eye > 0.0f ? 1.0f / 3.0f : 1.0f, stormLift = Eye > 0.0f ? 1.0f : 0.7f;
    TunnelGain = materialInstance.AnimationSpeed.x * lift * (isTunnel && StormNow > 0.5f ? stormLift : 1.0f);
    look.ride = 0.0f;
    look.way = way;
    look.bend = 1.0f;
    look.eyeOut = 99.0f;
    look.tunnelZ = 0.0f;
    look.path = -1.0f;
    look.cells = 0.0f;
    look.routeSeed = 0.0f;
    look.flies = 0.0f;
    look.clearAt = 0.0f;
    look.cleared = -1.0f;
    look.farSky = 0.0f;
    // A new pattern every frame: the game's own anti-aliasing then blends it away.
    look.dither = frac(52.9829189f * frac(dot(input.PositionScreenSpace.xy, float2(0.06711056f, 0.00583715f))) + float(Engine_.FrameId & 255u) * 0.618034f);
#ifdef PASS_UNLIT
    // An opening's mask comes and goes a quarter of its pixels at a time, never all at once (Rules/MaskFade.cs): a new pattern every
    // frame, which the game's anti-aliasing blends into an even share.
    if (!isTunnel && look.dither >= maskShare) NOTHING_HERE;
#endif

    float4 result;
    float3 across = normalize(input.Custom.TangentView.xyz);
    float3 upward = cross(normal, across);
    // The axis points at the viewer, and the tunnel runs the other way.
    float3 ray = float3(dot(eyeRay, across), dot(eyeRay, upward), -dot(eyeRay, normal));
    PixelAt = input.PositionScreenSpace.xy;
    // (told from where the first of the four stands, not by odd and even: where one run of the shader stands for 2 pixels or 4, all are odd)
    float2 quadAt = QuadReadLaneAt(input.PositionScreenSpace.xy, 0u);
    QuadMine = (input.PositionScreenSpace.x > quadAt.x + 0.25f ? 1 : 0) + (input.PositionScreenSpace.y > quadAt.y + 0.25f ? 2 : 0);
#if !defined(TUNNEL_CLASSIC) && !defined(TUNNEL_OPENING)
    SkySize = SkyFaceSize();
    SkyMeanNow = SkyMean();
#endif
    // The sky beyond a tunnel's exit (FarSkyWay), found here, before anything branches, so that the skybox is sampled as finely as the
    // game samples it. While the ship is in the lane the tunnel's material may say how it stands to the tunnel: three numbers of a turn,
    // none past 1 (else nothing is known). Once the ship is out (the same bits as "landed" below) it is the sky round the view itself.
    float3 farTurn = float3(materialInstance.EdgeSmoothness, materialInstance.TransitionCloseDistance, materialInstance.TransitionFarDistance);
    bool farKnown = isTunnel && max(abs(farTurn.x), max(abs(farTurn.y), abs(farTurn.z))) <= 1.0f;
    float3 farBy = farKnown && (sizeBits & 0x20FCu) != 0x2000u ? farTurn : float3(0.0f, 0.0f, 0.0f);
    float3 farWay = FarSkyWay(eyeRay, across, upward, normal, farBy);
    float3 farDX = ddx(farWay), farDY = ddy(farWay);
    float surfaceAt = input.PositionScreenSpace.w * length(screenRay) / entityInstanceCustomData.Scale;
    float solidAt = SolidAt(input.PositionScreenSpace.xy, screenRay, entityInstanceCustomData.Scale);
    look.sees = float2(-surfaceAt, solidAt - surfaceAt);
    output.NormalView = normal;
    output.Color = (ColorLinearPremultiplied)float4(0.0f, 0.0f, 0.0f, 0.0f);
    output.ColorOpacity = 0.0f;
    if (SURFACE > 4.5f)
    {
        // A streamer off a block at the back of the ship: a breath of blue haze that starts on the block, flutters and is gone
        // before it ends, with a swarm of tiny points of light running down it in threads. Drawn on the first card only, which
        // is kept turned to face the eye (Streamers.cs). x: how far along it, 0 to 1; y: across it, a quarter of its length to 1.
        result = float4(0.0f, 0.0f, 0.0f, 0.0f);
        float sparkle = 0.0f;
        if (at.x < 1.5f)
            result = Streamer(saturate(at.x), at.y, look.time, float((packed >> 8) & 0xFFu), float(packed & 0xFFu) / 255.0f * 3.0f, way > 2.0f ? 1.0f : 0.0f,
                              float2(atRight.x, atDown.x), float2(atRight.y, atDown.y), sparkle);
        result.rgb = AsMade(result.rgb);
        // (It moves in ways the game can't follow: remembered, it would smear and stutter. A spark covers next to nothing, so its
        // light says so as well: else the upscaler, holding on to past frames, would wipe the tiny moving points out or drag tails.)
        Forget = max(smoothstep(0.0f, 0.06f, result.w), smoothstep(0.0f, 0.10f, sparkle));
    }
    else if (SURFACE > 3.5f)
    {
        // A bolt: a jagged line that jumps to a new path twice as it flickers out, with finer ones branching off.
        float life = float(packed & 0xFFu) / 255.0f, seed1 = float((packed >> 8) & 0xFFu) + floor(life * 2.99f) * 17.0f;
        bool second = at.x > 1.5f;
        float s1 = second ? at.x - 2.0f : at.x;
        float ends = smoothstep(0.0f, 0.06f, s1) * smoothstep(1.0f, 0.90f, s1);
        float jag = 0.0f, size1 = 0.46f, often = 5.0f;
        for (int o1 = 0; o1 < 4; o1++)
        {
            float cell = s1 * often, k1 = floor(cell);
            float2 key = float2(k1 + 31.0f * float(o1), seed1 + (second ? 9.0f : 0.0f));
            jag += (lerp(Hash(key), Hash(key + float2(1.0f, 0.0f)), frac(cell)) - 0.5f) * size1;
            size1 *= 0.5f; often *= 2.3f;
        }
        float off1 = abs(at.y - jag * ends), glow1 = 0.0f;
        float fork = s1 * 3.0f, stem = floor(fork);
        float twig = abs(at.y - (jag * ends + (frac(fork) * (Hash(float2(stem, seed1 + 3.0f)) - 0.5f) * 1.5f + 0.08f * (Hash(float2(floor(s1 * 40.0f), seed1)) - 0.5f))));
        float bright = exp(-life * 2.6f) * (0.55f + 0.45f * Hash(float2(floor(life * 11.0f), seed1)));
        glow1 = exp(-off1 * off1 / 0.00045f) * 5.0f + exp(-off1 / 0.045f) * 0.55f + exp(-twig * twig / 0.00018f) * 1.3f * step(0.45f, Hash(float2(stem, seed1 + 8.0f)));
        glow1 *= bright * smoothstep(1.0f, 0.7f, abs(at.y));
        Forget = saturate(glow1);
        result = float4(AsMade(float3(0.72f, 0.70f, 1.0f) * glow1), saturate(glow1 * 0.5f));
    }
    else if (SURFACE > 2.5f)
    {
        // The shroud: where a ship that has gone in would be seen from outside, the sky that is behind it.
        float3 sky = SampleSkyboxColor(screenUV) / max(materialInstance.EmissivityStrength, 0.001f);
        float wall = floor((at.x + 8.0f) / 16.0f), u = at.x - wall * 16.0f;
        float3 p = wall < 0.5f ? float3(SHROUD_WIDTH, u, at.y) : wall < 1.5f ? float3(-SHROUD_WIDTH, u, at.y)
                 : wall < 2.5f ? float3(u, SHROUD_WIDTH, at.y) : wall < 3.5f ? float3(u, -SHROUD_WIDTH, at.y)
                 : float3(u, at.y, wall < 4.5f ? SHROUD_LENGTH : -SHROUD_LENGTH);
        // Each line of sight is drawn once, from the wall it leaves the box by.
        float leaves = wall < 0.5f ? ray.x : wall < 1.5f ? -ray.x : wall < 2.5f ? ray.y : wall < 3.5f ? -ray.y : wall < 4.5f ? ray.z : -ray.z;
        float3 eye = p - ray * surfaceAt;
        // Only the ship that goes through, as deep and as wide as it is (Wake.PackRoom): whoever else is about there is seen.
        float3 solid = eye + ray * solidAt;
        float roomDeep = float((packed >> 20) & 63u) / 7.875f, roomWide = float(packed >> 26) / 50.0f;
        // Masked from everyone outside, on whichever side of the opening they are, its own crew as well when their view is out there:
        // through the opening they see all of it, and nothing of it past the edge.
        bool hide = passing && leaves > 0.0f && solidAt < surfaceAt && GoneIn(solid, side1, SHROUD_LENGTH) && solid.z * side1 < roomDeep && length(solid.xy) < roomWide;
        if (hide && eye.z * ray.z < 0.0f)
        {
            // Through the opening it is seen, and the opening draws it; and where the opening is behind it, the opening covers it.
            float2 through = eye.xy - ray.xy * (eye.z / ray.z);
            float stir1;
            float2 way1 = through / max(length(through), 1e-4f);
            // (Its surface has a pin-hole in the very middle, where its triangles would meet: FieldMesh.Opening. From behind, a dot of the
            // ship showed there.)
            hide = length(through) > EdgeRadius(way1, look, stir1) || (eye.z * side1 > 0.0f && length(through) < 0.001f);
        }
        Forget = hide ? 1.0f : 0.0f;
        result = hide ? float4(min(sky, 4.0f), 1.0f) : float4(0.0f, 0.0f, 0.0f, 0.0f);
        Own = result.w;
        // (A station's shield draws the scene over again, with the ship in it, and that would be averaged with this.)
        if (hide && Shielded) Counts = 100.0f;
    }
    else if (SURFACE > 0.5f && SURFACE < 1.5f)
    {
        // A card: each line of sight is drawn from the one it crosses more squarely, so exactly once.
        bool second = at.x > 16.0f;
        float3 p = second ? float3(at.x - 32.0f, 0.0f, at.y) : float3(0.0f, at.x, at.y);
        bool mine = second ? abs(ray.y) > abs(ray.x) : abs(ray.x) >= abs(ray.y);
        bool gate = abs(way) < 0.5f;
        look.time *= gate && ray.z < 0.0f ? -1.0f : 1.0f;   // (which way an exit flows is look.way's to say)
        float3 eye = p - ray * surfaceAt;
        look.sees.y = SeenUpTo(eye, ray, solidAt, surfaceAt, passing, side1, look);
        bool hidden = passing && PastEdge(eye, ray, solidAt, side1, look);
        result = mine && !(hidden && Meets(eye, ray)) ? CardVolume(p, ray, look) : float4(0.0f, 0.0f, 0.0f, 0.0f);
        result.rgb = AsMade(result.rgb);
        if (hidden && result.w > 0.002f)
            OverSky(result, float4(0.0f, 0.0f, 0.0f, 0.0f), screenUV, max(materialInstance.EmissivityStrength, 0.001f));
    }
    else
    {
        if (SURFACE > 1.5f)
        {
            // The eye is inside: where it is, worked out from the place on the box it looks at.
            float far1 = surfaceAt;
            float wall = floor((at.x + 8.0f) / 16.0f), u = at.x - wall * 16.0f;
            float3 p = wall < 0.5f ? float3(1.5f, u, at.y) : wall < 1.5f ? float3(-1.5f, u, at.y)
                     : wall < 2.5f ? float3(u, 1.5f, at.y) : wall < 3.5f ? float3(u, -1.5f, at.y)
                     : float3(u, at.y, wall < 4.5f ? 32.0f : -32.0f);
            float3 eye = p - ray * far1;
            // The box stands on an end of the tunnel while that is near, else on the ship. held: where the end is in the gas.
            uint stands = sizeBits & 3u;
            // (With nothing along the way and yet "flies": the ship is out in the world again, its box on the exit itself, and the
            // field says how far the exit has cleared since, over ExitFade. Rules/TunnelRoute.cs PackOut.)
            // (TUNNEL_FAR: in the lane, and no end near enough to be told.)
#ifdef TUNNEL_FAR
            const bool landed = false;
#else
            bool landed = (sizeBits & 0x20FCu) == 0x2000u;
#endif
            bool farMask = false;   // (the far sky in the mask, below)
            // (On the way in through an opening that isn't at rest that field is its stage and its seed instead. Rules/TunnelRoute.cs PackStage.)
#ifdef TUNNEL_FAR
            const bool tinted = false;
            const float backZ = -1e4f, frontZ = 1e4f;
            if ((stands & 1u) == 0u) eye.z += float(packed >> 18) / 160.0f * (stands < 2u ? -1.0f : 1.0f);
#else
            bool tinted = (sizeBits & 0x22FCu) == 0x200u;
            float held = landed || tinted ? 0.0f : float(packed >> 18) / 160.0f * (stands < 2u ? -1.0f : 1.0f);
            if ((stands & 1u) == 0u) eye.z += held;
            bool far2 = !landed && !tinted && (packed >> 18) >= 16383u;
            float backZ = stands < 2u && !far2 ? held : -1e4f, frontZ = stands >= 2u && !far2 ? held : 1e4f;
#endif
            // Out in the world, with everything solid on the tunnel's own side out of the picture, only a line of sight that leaves by
            // its open end, past the hole, has anything behind the wall to keep out: there it is masked, as close as can be, at the
            // wall or where the line crosses the end's plane, whichever is nearer. Behind the walls on the tunnel's own side there is
            // nothing solid, so no mask, and the game's haze has nothing to lie on.
            bool outsideOnly = (sizeBits & 0x5FCu) == 0x500u;
            float endZ0 = ray.z < 0.0f ? backZ : frontZ;
            float leaves = abs(endZ0) < 900.0f && abs(ray.z) > 1e-5f ? (endZ0 - eye.z) / ray.z : -1.0f;
            // Where the sky laid over the exit's hole begins once the ship is out: at the exit's plane, or behind those who flew out before it
            // and were in sight all along (Rules/FlyOn.cs Spared). They stand before it, and nothing is laid over them.
            float covers = landed ? max(leaves, float(packed >> 25) / 127.0f * Mist(entityInstanceCustomData.Scale)) : leaves;
#ifdef PASS_UNLIT
            // (Along the end's plane the mask goes on a little way into the tunnel's own side, thinner and thinner, so that where it
            // stops is never a line on the wall: the haze it has there, as far off as the wall is, fades out instead.)
            float away = backZ > -900.0f ? ray.z : frontZ < 900.0f ? -ray.z : 1.0f;
            if (outsideOnly && leaves <= 0.0f && look.dither >= 1.0f - smoothstep(0.0f, 0.2f, away)) NOTHING_HERE;
#endif
            // Our own mask is nothing solid (it is drawn without the jitter this pass has, so it is never to the hair where it should be).
            if (solidAt > min(far1 * 0.99f, Mist(entityInstanceCustomData.Scale))) solidAt = NOTHING_THERE;
            float veil = 1.0f, hull = 0.0f;
            float3 p1 = eye + ray * solidAt;
            if (solidAt < far1)
            {
                // Something solid stands before the wall. In the tunnel it is simply there. Outside an end it shows through that
                // end only; past its edge the wall is in the way.
                float endZ = p1.z < backZ ? backZ : p1.z > frontZ ? frontZ : 0.0f;
                bool outside = p1.z < backZ || p1.z > frontZ;
                if (!outside) veil = Veil(solidAt, entityInstanceCustomData.Scale);
                hull = outside ? 0.0f : (1.0f - veil) * smoothstep(0.0f, 0.2f, min(p1.z - backZ, frontZ - p1.z));
                if ((outside && length(eye.xy + ray.xy * ((endZ - eye.z) / (abs(ray.z) > 1e-5f ? ray.z : 1e-5f))) < 0.9f))
                    NOTHING_HERE;
            }
            look.ride = 1.0f;
            // (Its web, 0..5, 16 more for Citizen, and 8 more there where the ship itself sways: Rules/TunnelRoute.cs Told.)
            float told = materialInstance.CollisionHighlightDistance;
            float coarser = floor(told / 32.0f);   // (thirty-seconds of its detail left out)
            told -= 32.0f * coarser;
            DetailNow = saturate(1.0f - coarser / 32.0f);
            StyleNow = told >= 15.5f ? 1.0f : 0.0f;
            told -= 16.0f * StyleNow;
            SwaysNow = told >= 7.5f ? 1.0f : 0.0f;
            BranchesNow = clamp(told - 8.0f * SwaysNow, 0.0f, 5.0f);
            look.cells = float((sizeBits >> 2) & 63u);
            if (look.cells > 0.5f) look.cells += floor(look.begins / STRETCH);   // (told from the one it begins in)
            look.routeSeed = float((sizeBits >> 8) & 15u);
            look.path = float(packed & 0x3FFFFu) / 32.0f;   // (Rules/TunnelRoute.cs PathSteps)
            look.flies = (sizeBits & 0x2000u) != 0u && !landed ? 1.0f : 0.0f;
            // (The Citizen walls run on by the picture's clock from the world's last step. But never far from what that step said: where the world stands,
            // so do they. The clock in milliseconds once it is so late that the other is no finer.)
#ifdef TUNNEL_CITIZEN
            if (materialInstance.RefractiveIndex > 1000.0f && look.flies < 0.5f && look.cells > 0.5f)
            {
                float hour = Engine_.AnimationFrameTime < 8192.0f ? fmod(Engine_.AnimationFrameTime, 3600.0f) : float(uint(Engine_.AnimationFrameTimeSpan) % 3600000u) * 0.001f;
                float on = hour * TUNNEL_FLOW + (materialInstance.RefractiveIndex - 16384.0f) - look.path;
                look.path += clamp(on - 3600.0f * TUNNEL_FLOW * floor(on / (3600.0f * TUNNEL_FLOW) + 0.5f), -1.0f, 1.5f);
            }
#endif
            if (landed) look.cleared = float((packed >> 18) & 127u) / 127.0f;
            look.clearAt = Deep(entityInstanceCustomData.Scale);
            look.farSky = farKnown ? 1.0f : 0.0f;
            // The ripple the ship sent over the entrance as it went in runs on behind it (Wake.Lasting: some 2.7 s old by now, as shown).
            if (look.cells > 0.5f && stands == 0u) look.wakeAge = 2.7f + max(look.path - look.begins, 0.0f) * 0.1f;
            if (look.cells < 0.5f)
            {
                // At a mouth's plane nothing lies ahead, and the field says how long ago a ship broke the surface.
                look.wakeAge = (packed & 0x3FFFFu) == 0u ? -1.0f : (float(packed & 0x3FFFFu) - 1.0f) / 1024.0f;
                look.path = -1.0f;
            }
            float dark1 = 0.0f;
            if (tinted && StormNow < 0.5f)
            {
                // Its colour goes in with the eye: as MouthCore has it, at the place where the eye passed.
                WormholeLook opening1 = look;
                opening1.stage = float((packed >> 18) & 255u) / 255.0f * 2.0f;
                opening1.seed = float(packed >> 26);
                SideTint(opening1, 1.0f, Patch(eye.xy, opening1));
                look.rimTint = opening1.rimTint; look.deepTint = opening1.deepTint;
                dark1 = Dark(opening1.stage) * smoothstep(0.06f, 0.34f, opening1.stage);
            }
            AxisAcross = across; AxisUpward = upward; AxisAhead = -normal;
            SkyGain = 1.0f / max(materialInstance.EmissivityStrength, 0.001f);   // the sky's own brightness, whatever the effect's
            float2 lean = float2(0.0f, 0.0f);
            result = float4(0.0f, 0.0f, 0.0f, 0.0f);
            // The light on the ships in it, worked out before the tunnel, so that what it is made of needn't be kept meanwhile; added after it.
            float4 hulls = float4(0.0f, 0.0f, 0.0f, 0.0f);
#ifdef USES_LBUFFER
            if (hull > 0.0f && materialInstance.AnimationSpeed.y > 0.0f)
            {
                float3 scene = LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb;
                // (Citizen: how far along by the eye, not by the box, which stands a hair elsewhere each time: Rules/Glide.cs.)
                float3 lit = AsMade(HullLight(input.PositionScreenSpace.xy, float3(p1.xy, p1.z - CITIZEN * eye.z), solidAt * entityInstanceCustomData.Scale, (sizeBits & 0x1000u) != 0u, scene, look) * TunnelGain * materialInstance.AnimationSpeed.y);
                hulls = float4((lit + scene * OVER / max(materialInstance.EmissivityStrength, 0.001f)) * hull, hull);
            }
#endif
            if (veil > 0.0f)
            {
            result = Passage(eye, ray, look, backZ, frontZ, lean);
            Own = result.w * veil;
            result.rgb = lerp(result.rgb, look.rimTint * dot(result.rgb, float3(0.5f, 0.7f, 0.6f)) * 1.8f, 0.96f * dark1) * (1.0f - 0.55f * dark1);
            result.rgb = AsMade(result.rgb * TunnelGain);
            // Wide open space: nothing of the wall that may have been here a moment ago.
            float open1 = 1.0f - result.w;
            Forget = max(0.2f, smoothstep(0.02f, 0.30f, open1));
#ifdef PASS_UNLIT
            // Once the ship is out, the sky drawn in the exit's hole lies over what really stands beyond it and fades away (FarCover):
            // the mask carries it too, on as many of the hole's pixels as it covers, standing where the line of sight crosses the exit's
            // plane. Else the game's haze lay over the far side's stations and rocks from the first frame out, pale shapes over that sky.
            // Where the see-through pass takes that mask for something solid out there (nearer than the mist, within the hole) it draws
            // nothing over it, and the mask is all the picture; elsewhere it is drawn over the mask, which is then only what lies behind.
            // (This pass has no depth to read: whatever is nearer than the mask keeps it out by the depth test, the ship's bow and those
            // still in the tunnel with it; what is out there beyond the plane fades in with the far side.)
            if (landed && farKnown && ray.z > 0.0f && leaves > 0.0f && open1 > 0.01f
                && look.dither < FarCover(landed, farKnown, look.cleared, frontZ - eye.z, look.clearAt))
            {
                bool alone = covers * 1.005f + 0.5f / entityInstanceCustomData.Scale <= min(far1 * 0.99f, Mist(entityInstanceCustomData.Scale))
                    && length(eye.xy + ray.xy * leaves) < 0.9f;
                float3 farLight = min(FarSkyLight(FarSkyWay(eyeRay + across * lean.x + upward * lean.y, across, upward, normal, farBy), farDX, farDY) / max(materialInstance.EmissivityStrength, 0.001f), 4.0f);
                result.rgb = alone ? result.rgb + farLight * open1 : farLight;
                result.w = 1.0f;
                Own = 1.0f;
                farMask = true;
            }
#endif
#ifndef PASS_UNLIT
            // Through the exit, what is open of its hole shows the sky beyond it (FarSkyWay), the ripples on its surface bending it as they
            // bend what is behind (below). Only here, over the scene: in the mask it would stand in the scene as something solid would.
            float farShare = ray.z > 0.0f && frontZ < 900.0f ? open1 * FarCover(landed, farKnown, look.cleared, frontZ - eye.z, look.clearAt) : 0.0f;
            if (farShare > 0.001f)
            {
                float3 farSight = eyeRay + across * lean.x + upward * lean.y;
                result.rgb += min(FarSkyLight(FarSkyWay(farSight, across, upward, normal, farBy), farDX, farDY) / max(materialInstance.EmissivityStrength, 0.001f), 4.0f) * farShare;
                result.w += farShare;
            }
#endif
            // Through an end is what really stands there: the stars, the ship's bow. The ripples on its surface bend it.
#ifdef USES_LBUFFER
            float away = (1.0f - result.w) * smoothstep(0.0f, 0.004f, length(lean));
            float3 bent = eyeRay + across * lean.x + upward * lean.y;
            if (away > 0.002f && bent.z < -0.01f)
            {
                float2 bentUV = ComputeUV(bent / -bent.z);
                float sound = ComputeRefractionFalloff(bentUV, input.PositionScreenSpace.w, 0.1f);
                result.rgb += ApplyRefractionFalloff(screenUV, LBuffer.SampleLevel(LinearSampler, bentUV, 0).rgb, sound) * away / max(materialInstance.EmissivityStrength, 0.001f);
                result.w += away;
            }
            if (result.w < BARELY)
            {
                result.rgb += LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb * (BARELY - result.w) / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = BARELY;
            }
#endif
            result *= veil;
            }
            if (hulls.w > 0.0f)
            {
                result += float4(hulls.rgb, OVER * hulls.w);
                Forget = max(Forget * veil, 0.35f * hulls.w);   // it runs, and the hull under it stands
            }
            if (result.w <= 0.0f) NOTHING_HERE;
            // A little behind the wall, or where the mist hides everything, if that is nearer: ships in here are nearer still.
            float mask = min(far1 * 1.005f + 0.5f / entityInstanceCustomData.Scale, Mist(entityInstanceCustomData.Scale) * 1.02f);
            if ((outsideOnly || farMask) && leaves > 0.0f) mask = min(mask, (farMask ? covers : leaves) * 1.005f + 0.5f / entityInstanceCustomData.Scale);
            further = Further(mask * entityInstanceCustomData.Scale / length(screenRay), input.PositionScreenSpace.w);
        }
        else
        {
            // A gate opens into its tunnel from either side; on the far side it streams out towards the eye.
            bool gate = abs(way) < 0.5f;
            // (Our own mask, as above. While a ship goes through it stands far behind, and the ship is to be told to the hair.)
            if (!passing && solidAt < surfaceAt && solidAt > surfaceAt * 0.99f) solidAt = surfaceAt * 1.005f;
            float3 thing = float3(at, 0.0f) + ray * (solidAt - surfaceAt);
            // How far in a ship is seen: to where the mist hides it, and no further than to the rock. Those aboard see all of it, by the time
            // the rock is out of their picture.
            float deep1 = min(Deep(entityInstanceCustomData.Scale), RockAt), clear2 = aboard ? 1.0f : 0.0f;
            if (aboard && RockAt < SHROUD_LENGTH)
            {
                float3 eye2 = float3(at, 0.0f) - ray * surfaceAt;
                clear2 = look.stage > 0.7f && look.stage < 1.5f ? smoothstep(ROCK_GONE, 0.5f * ROCK_GONE, abs(eye2.z)) * smoothstep(0.8f, 0.6f, length(eye2.xy)) : 0.0f;
                if (clear2 > 0.0f) RockAt = HiddenTo = SHROUD_LENGTH;
            }
            float pocket = Pocket(entityInstanceCustomData.Scale);
            // While a ship passes, just behind it, as deep as it reaches now, where that is told: nothing else is in there.
            if (passing && passingDeep > 0.0f) pocket = min(pocket, passingDeep + 0.1f);
            // Those aboard see another ship in there, ahead of them or behind (Game/Client/ShipsFlyOn.cs), as far off as they do from within: until the
            // mist has it. But only where nothing solid stands behind the opening that could be taken for one: there is no mask then. Else no
            // deeper than the mask leaves room.
            bool openSky = clear2 > 0.0f && (sizeBits & 0x2000u) == 0u;
            // (Before the opening it is only hidden: there the opening covers it.)
            bool inside = passing && solidAt < NOTHING_THERE * 0.5f
                && GoneIn(thing, side1, solidAt < surfaceAt ? min(Deep(entityInstanceCustomData.Scale) + 3.5f, HiddenTo) : openSky ? Mist(entityInstanceCustomData.Scale) : pocket);
            if (solidAt < surfaceAt && !inside)
                NOTHING_HERE;
            // Just behind the opening; while a ship goes through, behind that, and further by as much again as our own mask may be read
            // nearer than it stands (as above: meant half a metre and half a percent of the way behind, it is read up to a percent before
            // the opening). Standing just behind the ship without that, it was taken for a part of the ship in there, and the whole
            // opening was cleared over it: only the rim was left, and the sky showed through.
            float slack = passing ? 0.5f + 0.02f * input.PositionScreenSpace.w : 0.0f;
            // (From behind, the ship in there is before the opening, and what is still out beyond it: under a station's shield that is
            // masked as well, for the shield draws over again all it finds there.)
            float room1 = Shielded && ray.z * side1 < 0.0f ? 0.0f : pocket * 1.03f / max(abs(ray.z), 0.05f) * entityInstanceCustomData.Scale / length(screenRay);
            further = Further(input.PositionScreenSpace.w + slack + (passing ? room1 : 0.5f + 0.005f * input.PositionScreenSpace.w), input.PositionScreenSpace.w);
            look.sees.y = SeenUpTo(float3(at, 0.0f) - ray * surfaceAt, ray, solidAt, surfaceAt, passing, side1, look);
            float front = gate ? 1.0f : step(0.0f, ray.z);
            look.time *= gate && ray.z < 0.0f ? -1.0f : 1.0f;   // (which way an exit flows is look.way's to say)
            float3 seen = float3(ray.xy, abs(ray.z));
            // Close to, the opening shows the tunnel itself, with the sky in it.
            look.eyeOut = surfaceAt * abs(ray.z);
            // The tunnel's own axes: out of an exit, and into the back of any mouth but a gate's, it runs the other way round.
            bool back1 = !gate && front < 0.5f, turned1 = back1 || (!gate && way < -0.5f);
            BehindNow = back1 ? 1.0f : 0.0f;
            StormNow = back1 || EmberNow > 0.5f ? 1.0f : 0.0f;
            TunnelGain = materialInstance.AnimationSpeed.x * lift * (StormNow > 0.5f ? stormLift : 1.0f);
            AxisAcross = turned1 ? -across : across; AxisUpward = upward; AxisAhead = turned1 ? normal : -normal;
            SkyGain = 1.0f / max(materialInstance.EmissivityStrength, 0.001f);
            result = Mouth(at, seen, front, look, steps);
            result.rgb = AsMade(result.rgb);

            // The shield's refraction, as a lens: strongest at the tear, across the whole opening from behind, outside it only close by.
            // Space bends round it: the warp as it forms, closes and leaves its shock ring, and from behind a lens.
            float r = length(at);
            float moving;
            float R = EdgeRadius(at / max(r, 1e-4f), look, moving);
            if (inside && solidAt > surfaceAt && (front > 0.5f) == (side1 > 0.0f))
            {
                // A ship in there: clear to those aboard, fading into the mist for those who look in. (And for those aboard where they see no further:
                // it doesn't end at a line.)
                clear2 *= 1.0f - (openSky ? Veil(solidAt, entityInstanceCustomData.Scale) : smoothstep(0.85f, 1.0f, abs(thing.z) / (Deep(entityInstanceCustomData.Scale) + 3.5f)));
                float seen1 = max(clear2, 1.0f - smoothstep(0.30f * deep1, deep1, abs(thing.z)));
                float clear1 = seen1 * smoothstep(R, R - 0.06f, r) * Open(ray.z);
                result *= 1.0f - clear1;
#ifdef USES_LBUFFER
                if (clear1 > 0.0f && materialInstance.AnimationSpeed.y > 0.0f)
                {
                    WormholeLook within1 = look;
                    if (StormNow > 0.5f) StormTints(within1);
                    float3 scene = LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb;
                    float3 lit = HullLight(input.PositionScreenSpace.xy, turned1 ? float3(-thing.x, thing.y, -thing.z) : thing, solidAt * entityInstanceCustomData.Scale, false, scene, within1) * TunnelGain * materialInstance.AnimationSpeed.y;
                    lit = AsMade(lit * (aboard ? 1.0f : 1.7f));   // (seen from out in the sunlight it would look all but black)
                    clear1 *= smoothstep(0.0f, 0.2f, abs(thing.z));
                    result.rgb += (lit + scene * OVER / max(materialInstance.EmissivityStrength, 0.001f)) * clear1;
                    result.w += OVER * clear1;
                }
#endif
            }
            Own = result.w;
            if (Shielded && inside && solidAt < surfaceAt && Own > 0.99f) Counts = 100.0f;   // (as in the shroud: its back covers what has gone in)
            float lens = r < R ? (1.0f - front) * smoothstep(0.15f, 0.95f, r) * 0.6f : (1.0f - smoothstep(1.0f, 1.28f, r)) * step(0.8f, R) * 0.5f;
            float2 shockDir;
            float warp = Warp(r, ShockR(at, gate ? seen : ray, look, shockDir), look);
#ifdef USES_LBUFFER
            // What is behind is looked up where space was pushed from, by the same measure as in the preview. (The shield's own
            // refraction goes by the slope alone: far off, where a wave should hardly stir the stars, it stood there like glass.)
            // (Half what it was before 0.8.27: "a little more subtle, like half the effect", the operator.)
            float pull = (warp * 3.0f + lens * 0.10f) * 0.5f;
            // As it tears, far more: the stars round it pulled into arcs and dragged round with its spin (TearShift), easing into
            // the gentle bending above by the time it stands open.
            float2 tear = TearBendNow > 0.0f ? TearShift(at, way < -0.5f ? -1.0f : 1.0f, look, 0.5f * TearBendNow) : float2(0.0f, 0.0f);
            float bends = smoothstep(0.0015f, 0.020f, max(abs(pull), length(tear))) * MayBend(ray.z) * (1.0f - result.w);
            float3 outward = (across * at.x + upward * at.y) / max(r, 0.001f);
            float3 sideways = across * tear.x + upward * tear.y;
            float3 from = normalize(eyeRay * surfaceAt - outward * pull + sideways);
            if (bends > 0.004f && from.z < -0.01f)
            {
                float3 eye1 = float3(at, 0.0f) - ray * surfaceAt;
                float3 scene = BentScene(from, screenUV, input.PositionScreenSpace.w, across, upward, normal, eye1, R, passing, side1, entityInstanceCustomData.Scale);
                if (length(tear) > 0.004f)
                {
                    // Space is still being torn and wrenched round: what is seen through it is smeared along the way it is pulled,
                    // a short streak, longer the harder it is bent (four more looks, from a little less to a little more).
                    float taken = 1.0f;
                    float3 to = eyeRay * surfaceAt - outward * pull;
                    for (int k = 0; k < 4; k++)
                    {
                        float3 from1 = normalize(to + sideways * (0.85f + 0.075f * (float(k) + look.dither)));
                        if (from1.z < -0.01f)
                        {
                            scene += BentScene(from1, screenUV, input.PositionScreenSpace.w, across, upward, normal, eye1, R, passing, side1, entityInstanceCustomData.Scale);
                            taken += 1.0f;
                        }
                    }
                    scene /= taken;
                }
                result.rgb += scene * bends / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = saturate(result.w + bends);
            }
#endif
#ifndef PASS_UNLIT
            float3 eye2 = float3(at, 0.0f) - ray * surfaceAt;
            if (passing && Meets(eye2, ray) && PastEdge(eye2, ray, solidAt, side1, look))
            {
                float4 cards = CardVolume(float3(at, 0.0f), ray, look);
                cards.rgb = AsMade(cards.rgb);
                if (result.w + cards.w > 0.002f)
                    OverSky(result, cards, screenUV, max(materialInstance.EmissivityStrength, 0.001f));
            }
#endif
            // The rim is where the opening's picture ends and space begins: the same there.
            float band = smoothstep(0.85f, 0.97f, r / max(R, 0.05f)) * (1.0f - smoothstep(1.25f, 1.5f, r / max(R, 0.05f)));
            Forget = max(0.35f * result.w, 0.7f * band);   // (it has no motion of its own to go by, and the view flies past it)
#ifdef USES_LBUFFER
            if (band > 0.05f && result.w < BARELY)
            {
                result.rgb += LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb * (BARELY - result.w) / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = BARELY;
            }
#endif
        }
    }

#ifdef PASS_UNLIT
    if (Own < 0.99f) NOTHING_HERE;
    // (The pass takes the exposure off again: what is see-through is written without it.)
    output.Color = (ColorLinearPremultiplied)float4(result.rgb * materialInstance.EmissivityStrength * (Post_.EnableExposure == 1 ? GetFrameExposure() : 1.0f), 1.0f);
    output.ColorOpacity = 1.0f;
    output.LinearDepthOffset = further;
    return;
#endif
#ifdef WRITE_MOTION_VECTOR
    OwnMotion = SkyMotion(input.PositionScreenSpace.xy);
#endif
    // (The game adds it all up in half floats, which end at 65504: a hundred times the brightest of its stars is more than that.)
    if (Counts > 2.0f) result.rgb = min(result.rgb, 600.0f / max(materialInstance.EmissivityStrength, 0.001f));
    // The light is already what reaches the eye, so it isn't multiplied by the cover.
    output.NormalView = normal;
    output.Color = (ColorLinearPremultiplied)float4(result.rgb * materialInstance.EmissivityStrength * INVERSE_COLOR_BOOST, result.w);
    output.ColorOpacity = result.w;
}
#endif

// The game doesn't sort what is see-through: it averages it, and counts what is further off for less, a hundredth past some
// 150 m. Seen through a cockpit's glass a tunnel would all but vanish behind the glass's own faint sheen, and the soft glow of
// a distant mouth would be lost. Ours counts for what it covers, however far it is: unless a station's shield is in front of it,
// which then shows over it as it should, but for where ours hides a ship: the shield would show it.
#ifdef PASS_TRANSPARENT
#include <Common/TBuffer.hlsli>
void WormholeTBufferWrite(out TBufferOutput output, float3 color, float3 addColor, float alpha, float linearZ, float weightFactor
#ifdef WRITE_MOTION_VECTOR
    , float3 motion
#endif
    )
{
#ifdef WRITE_MOTION_VECTOR
    TBufferWrite(output, color, addColor, alpha, Shielded && Counts < 2.0f ? linearZ : 0.0f, weightFactor * Counts, motion);
#else
    TBufferWrite(output, color, addColor, alpha, Shielded && Counts < 2.0f ? linearZ : 0.0f, weightFactor * Counts);
#endif
#ifdef WRITE_MOTION_VECTOR
    output.MotionVector = float4(OwnMotion, 0.0f, Own >= 0.5f ? 1.0f : 0.0f);
#endif
#ifdef FSR_MASKS
    output.Reactive = Forget;
    output.TransComp = Forget;
#endif
}
#undef TBufferWrite
#define TBufferWrite WormholeTBufferWrite
#endif

#include <Geometry/Passes/Pass_Pixel.hlsli>
