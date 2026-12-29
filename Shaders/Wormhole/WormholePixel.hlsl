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
#include <Wormhole/WormholeField.hlsli>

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
