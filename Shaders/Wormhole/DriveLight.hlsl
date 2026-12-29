// Everything on a drive that glows in the colour of its state: the mirror, the ring round it, the lamps along it, the displays; and on a
// station machine the ball with a small wormhole in it (DriveCore.hlsli).
//
// The mirror is an infinity mirror: one ring of lights that is seen again and again, each deeper, smaller and darker, until it fades to
// black just before the other end of the machine. Nothing is there but a flat glass. Which light a pixel shows is worked out from the way
// it is looked through, seen by the glass itself: along its own two sides and into it (LensLean). So it is right however the drive is
// mounted, wherever the ship turns to and whatever camera looks.
//
// A drive that wears this has a material of its own (Game/Client/DriveLights.cs), as the game's own LCD panels have, and is told by it
// what it shows. The sheet the surface takes its picture from is the one the drive has without us (tools/content/drives/light_sheet.py):
// where this can't be compiled, that is what is seen.

// The game's shader for such panels, all of it but its last line, which hands __MaterialPixel to the pass: that comes at the end.
#define PASS_PIXEL_H__
#define __MaterialPixel PanelAsItIs
#include <Geometry/Materials/LCDPixel.hlsl>
#undef __MaterialPixel
#undef PASS_PIXEL_H__

#include <Common/TimeSpan.hlsli>
#include <Wormhole/DriveCore.hlsli>

// The sheet, in pixels: left, top, side (tools/content/drives/light_places.py has the same numbers).
#define SHEET 1024.0f
static const float3 PANEL = float3(0, 0, 768), SMALL = float3(768, 0, 256), LENS = float3(768, 256, 256), RING = float3(768, 512, 256), WAVE = float3(768, 768, 256);
static const float3 BALL = float3(640, 768, 64);        // six sides of a cube, two next to one another, three high
static const float2 FIGURE = float2(64, 112);   // 0 to 9 from (0, 768), and under them KM, 144 wide
#define LEDS 40.0f
#define GAP 0.26f
#define EDGE 0.93f
#define TOGETHER 0.3f
#define BLACK 0.86f
#define DIAL 0.70f             // the dial in the mirror lies on the inside of the glass, which bulges out: how wide it is,
#define DOME 0.42f             // how far before the mirror the glass is in its middle,
#define ROUND_OFF 0.28f        // and how much nearer it comes to it further out
#define DIAL_MOVES 0.24f       // however it is looked at, the dial stays this near the middle: whole inside the rim

// How strongly 1 glows.
#define GLOW 25.0f

#define OFF 0
#define READY 1
#define ACTIVE 2
#define RECHARGING 3

// What the drive shows. Told in the number that turns the picture on a panel of the game's (Rules/DriveLight.cs, Told).
struct Told
{
    uint Lamp;
    float Full;         // 0 to 1: how much of the gauge is lit
    uint Km;            // how far its next jump goes
    bool OnGlass;       // the dial floats in the mirror too, not only on a panel
};

Told Read(uint n)
{
    Told t;
    t.Lamp = n & 3u; t.Full = ((n >> 2) & 63u) / 40.0f; t.Km = (n >> 8) & 131071u; t.OnGlass = ((n >> 25) & 1u) != 0u;
    return t;
}

float3 ColourOf(uint lamp)
{
    if (lamp == READY) return float3(0.05f, 0.36f, 1.0f);
    if (lamp == ACTIVE) return float3(1.0f, 0.30f, 0.03f);
    if (lamp == RECHARGING) return float3(1.0f, 0.03f, 0.015f);
    return 0;
}

// The game's film curve presses each of red, green and blue on its own, so what glows strongly drifts: orange to yellow, light blue to
// cyan. This is that curve the other way round, about, for all but the strongest of the three: the light keeps the colour it has here.
float3 SameHue(float3 light)
{
    float3 shown = light / (1.0f + max(light.r, max(light.g, light.b)));
    return shown / (1.0f - shown);
}

// An angle that goes round once in 6.283 s, for whatever runs a whole number of times in that. (By the game's own clock in whole
// milliseconds: it stays smooth however long the world has been open.)
float Clock() { return GetPeriodicTimeInSeconds(Engine_.AnimationFrameTimeSpan, 6.2831f) * (6.2831853f / 6.283f); }

// How bright the light so many places further on is while they run: calm while it is ready, chasing one another while it holds a wormhole open.
// They run to where the places count up to: into the depth, away from whoever looks.
float Running(uint lamp, float at)
{
    float wave = 0.5f + 0.5f * sin(at - Clock() * (lamp == ACTIVE ? 9.0f : 2.0f));
    return lamp == ACTIVE ? 0.62f + 0.55f * wave * wave : 0.90f + 0.10f * wave;
}

// Where a gauge is, 0 to 1: from the top, clockwise for whoever stands before it. p: right and up.
float Round(float2 p) { return frac(atan2(p.x, p.y) / 6.2831853f + 1.0f); }

float Gauge(Told told, float at)
{
    if (told.Lamp != RECHARGING) return 1.0f;
    float ahead = (told.Full - at) * LEDS;
    return at < told.Full ? 1.0f + 0.7f * exp(-ahead * ahead * 0.5f) : 0.07f;
}

// [lean] How far a spot in the depth is moved against the glass, for each radius that it lies behind it. look: from the eye to the glass.
// Rules/InfinityMirror.cs has the same lines, and a test holds them against real rings of lights behind the glass.
float2 LensLean(float3 look, float3 normal, float4 tangent)
{
    float3 along = tangent.xyz;
    float3 down = cross(normal, along) * tangent.w;
    float deep = max(abs(dot(look, normal)), 0.05f);
    return float2(dot(look, along), dot(look, down)) / deep;
}
// [/lean]

// How bright the range is written here. p: from the middle of the line, right and up, in pixels of the sheet.
float Letters(LCDMaterial material, uint km, float2 p, float lod)
{
    uint count = km > 99999u ? 6u : km > 9999u ? 5u : km > 999u ? 4u : km > 99u ? 3u : km > 9u ? 2u : 1u;
    const float step = 52.0f, unit = 144.0f;
    float wide = count * step + unit, x = p.x + wide * 0.5f, y = FIGURE.y * 0.5f - p.y;
    if (x < 0.0f || x >= wide || y < 1.0f || y >= FIGURE.y - 1.0f) return 0.0f;
    float2 at;
    if (x < count * step)
    {
        uint i = (uint)(x / step), n = km;
        for (uint k = i + 1u; k < count; k++) n /= 10u;
        at = float2((n % 10u) * FIGURE.x + (FIGURE.x - step) * 0.5f + (x - i * step), 768.0f + y);
    }
    else at = float2(x - count * step, 880.0f + y);
    return SampleLOD(material.ExtensionsTexture, LinearSampler, at / SHEET, lod).y;
}

// The dial: a round picture whose marks and bar are gauges, with the range it is set to. p: from its middle, right and up, its sides at 0.5.
float Dial(LCDMaterial material, Told told, float2 p, float lod)
{
    float2 at = PANEL.xy + PANEL.z * (float2(p.x, -p.y) + 0.5f);
    float light = SampleLOD(material.ExtensionsTexture, LinearSampler, at / SHEET, lod).y, far = length(p);
    if (max(abs(p.x), abs(p.y)) > 0.488f) return 0.0f;           // (nothing is there: only what the sheet has next to it, seeping in)
    if (far > 0.405f) return light * Gauge(told, Round(p));                                         // the marks round it
    if (p.y < -0.30f && p.y > -0.36f) return light * Gauge(told, (p.x * 640.0f + 99.0f) / 198.0f);  // and the bar
    return max(light, Letters(material, told.Km, (p + float2(0, 0.165f)) * PANEL.z, lod));
}

// How a mark of a display glows, for what the sheet has there. The game shows a hundredth of full light as bright already: so what is faint
// is pressed down and what is strong stays. Else the haze behind the dial hides it, and the little that the sheet's compression leaves in
// the black between the marks stands out as blocks.
float3 Lit(uint lamp, float light)
{
    light = saturate(light);
    return (ColourOf(lamp) + max(light - 0.6f, 0.0f) * 0.55f) * (1.2f * light * 0.03f / (1.03f - light));
}

// The mirror. p: where on the glass, right and up, 1 at its rim; lean: the way it is looked through, by the same two; blur: a pixel's size.
float3 Mirror(LCDMaterial material, Told told, float2 p, float2 lean, float blur)
{
    float3 colour = ColourOf(told.Lamp);
    float length_ = material.EmissivityMultiplier * BLACK;      // black before the machine ends (told in radii of the glass)
    float light = 0.0f, floor_ = 0.00024f + 0.15f * blur * blur, cut = 1.0f / (1.0f / 1150.0f + blur * blur), dim = cut / 1150.0f;
    float2 moved = lean * (DOME - ROUND_OFF * min(dot(p, p), 0.5f));   // (before anything is added to the lean)
    float2 dial = (p - moved / (1.0f + length(moved) / DIAL_MOVES)) / (2.0f * DIAL);
    lean += p * TOGETHER;                                       // rows run together into the depth, from afar too
    for (int k = 0; k < 40; k++)
    {
        float deep = k * GAP / length_;
        float2 q = p + lean * (GAP * k);
        float far = length(q);
        if (deep >= 1.0f || far > 1.0f) break;                  // (once past the wall of the tube, nothing deeper is seen there)
        float keep = (1.0f - deep) * exp(-3.4f * deep);
        float across = (frac(Round(q) * LEDS) - 0.5f) * 6.2831853f * EDGE / LEDS, out_ = far - EDGE, g = across * across + out_ * out_;
        light += 0.0010f / (g + floor_) * max(1.0f - g * cut, 0.0f) * dim * keep * Running(told.Lamp, k * 0.75f) * Gauge(told, Round(q));
    }
    float3 seen = (light * colour + max(light - 1.6f, 0.0f) * 0.22f) * 1.35f;
    if (told.OnGlass && length(dial) < 0.5f)
    {
        // The dial, a sheet of light that floats before the mirror; what is behind it is dimmed a little.
        float s = Dial(material, told, dial, log2(max(blur * PANEL.z / (2.0f * DIAL), 1.0f)));
        seen = seen * (0.75f - 0.6f * s) + 0.0006f * colour + Lit(told.Lamp, s);
    }
    return seen;
}

// The ball of a station machine: the place on it and the way it is looked through, by the axes of the machine itself. The sheet says which
// spot of the ball a pixel is; how that spot lies in the view, its normal and tangent do: so together they say how the ball is turned.
float3 Ball(float2 at, float3 look, float3 normal, float3 tangent, uint lamp, float power, float pixel)
{
    // Each side: which way it looks, and its picture's right and up (light_places.py, BALL_SIDES).
    const float3 OUT[6] = { float3(1, 0, 0), float3(-1, 0, 0), float3(0, 1, 0), float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1) };
    const float3 RIGHT[6] = { float3(0, 0, -1), float3(0, 0, 1), float3(1, 0, 0), float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0) };
    float2 field = (at - BALL.xy) / BALL.z, spot = frac(field) * 2.0f - 1.0f;
    uint side = min((uint)field.x + 2u * (uint)field.y, 5u);
    float3 out_ = OUT[side], right = RIGHT[side], q = normalize(out_ + right * spot.x - cross(out_, right) * spot.y);
    float3 along = normalize(right - q * dot(right, q)), up = cross(q, along);
    tangent = normalize(tangent - normal * dot(tangent, normal));
    float3 way = normalize(along * dot(look, tangent) + up * dot(look, cross(normal, tangent)) + q * min(dot(look, normal), -0.01f));
    // The disc lies across the spindle its caps turn round (gimbal.py, seen from the machine's front).
    const float3 SPINDLE = normalize(float3(-0.30f, 0.84f, 0.45f)), ACROSS = normalize(cross(float3(0, 1, 0), SPINDLE)), OTHER = cross(SPINDLE, ACROSS);
    float round_ = lamp == ACTIVE ? 11.0f : 32.0f, turn = GetPeriodicTimeInSeconds(Engine_.AnimationFrameTimeSpan, round_) * (6.2831853f / round_);
    float2 seen = Core(float3(dot(q, ACROSS), dot(q, OTHER), dot(q, SPINDLE)), float3(dot(way, ACROSS), dot(way, OTHER), dot(way, SPINDLE)), power, turn, pixel * 2.0f / BALL.z);
    if (lamp == ACTIVE) seen *= 1.0f + 0.10f * sin(Clock() * 47.0f) * sin(Clock() * 31.0f) * sin(Clock() * 5.0f);     // it strains
    float3 colour = ColourOf(lamp), hot = lerp(colour, 1.0f, 0.55f);
    return (lerp(colour * colour, colour, saturate(seen.x * 1.3f)) * seen.x + hot * seen.y + hot * max(seen.x - 1.6f, 0.0f) * 0.35f) * 1.25f;
}

bool In(float3 box, float2 at) { return all(at >= box.xy) && all(at < box.xy + box.z); }

void __MaterialPixel(
    const in StageTransfer input,
    const in LCDMaterial materialInstance,
    const in EmptyCustomData entityInstanceCustomData,
    const in EmptyCustomData instanceCustomData,
    const in EmptyCustomData globalCustomData,
    inout MaterialOutputInterface output)
{
    PanelAsItIs(input, materialInstance, entityInstanceCustomData, instanceCustomData, globalCustomData, output);
#if !defined(PASS_DEPTH) && !defined(PASS_DEPTH_CASCADE) && !defined(PASS_DEPTH_HOLOGRAM)
    Told told = Read(materialInstance.Orientation);
    float2 at = input.Custom.TexCoord0 * SHEET, step_ = fwidth(at);
    float pixel = max(step_.x, step_.y);                        // one on the screen, in pixels of the sheet
    float3 light = 0;
    if (told.Lamp != OFF)
    {
        if (In(LENS, at))
        {
            float3 look = normalize(ComputeScreenRay(ScreenToUV(input.PositionScreenSpace.xy)));
            float2 p = (at - LENS.xy) / LENS.z * 2.0f - 1.0f, lean = LensLean(look, normalize(input.Custom.NormalView), input.Custom.TangentView);
            light = Mirror(materialInstance, told, p * float2(1, -1), lean * float2(1, -1), pixel * 2.0f / LENS.z);
        }
        else if (In(RING, at))
        {
            float2 p = ((at - RING.xy) / RING.z * 2.0f - 1.0f) * float2(1, -1);
            light = ColourOf(told.Lamp) * 3.2f * Gauge(told, Round(p));
        }
        else if (In(WAVE, at))
        {
            float along = (at.x - WAVE.x) / WAVE.z;             // 0 at the mirror, 1 at the other end
            light = ColourOf(told.Lamp) * 3.2f * Running(told.Lamp, along * 9.0f) * Gauge(told, along);
        }
        else if (at.x >= BALL.x && at.x < BALL.x + 2.0f * BALL.z && at.y >= BALL.y && at.y < BALL.y + 3.0f * BALL.z)
        {
            float3 look = normalize(ComputeScreenRay(ScreenToUV(input.PositionScreenSpace.xy)));
            light = Ball(at, look, normalize(input.Custom.NormalView), input.Custom.TangentView.xyz, told.Lamp, saturate(materialInstance.EmissivityMultiplier), pixel);
        }
        else
        {
            float lod = log2(max(pixel, 1.0f));
            light = Lit(told.Lamp, In(PANEL, at) ? Dial(materialInstance, told, ((at - PANEL.xy) / PANEL.z - 0.5f) * float2(1, -1), lod)
                : SampleLOD(materialInstance.ExtensionsTexture, LinearSampler, at / SHEET, lod).y);
        }
    }
    // The renderer keeps a colour up to 1 and how strongly it glows. What glows faintly is nearly black glass, not faintly lit paint.
    light = SameHue(light);
    float most = max(light.r, max(light.g, light.b)), strength = max(most, 0.05f);
    output.Color = (ColorLinearPremultiplied)float4(light / strength + 0.002f, 1);
    output.SpecularColor = (ColorLinear)float4(0.04f, 0.04f, 0.04f, 1);
    output.ColorOpacity = 1;
    output.Metalness = 0;
    output.Emissivity = strength * GLOW;
    output.AO = 1;
    output.Roughness = 0.12f;
#endif
}

#include <Geometry/Passes/Pass_Pixel.hlsli>
