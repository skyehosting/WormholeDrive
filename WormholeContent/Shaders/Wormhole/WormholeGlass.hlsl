// The glass of a ship that goes through an opening, and of those aboard: windows, canopies, visors. The game's own glass to the
// letter, but cut off where it would be out of sight.
//
// What has gone in is hidden from those outside by the shroud (WormholePixel.hlsl), which draws the sky over it. That works for what
// is solid. Glass isn't: it leaves no depth for the shroud to find it by, and see-through things the game doesn't sort but averages.
// So whatever was laid over a window, the sky, the stars and the sun it mirrors went on shining through, on panes that hung in empty
// space. Here the glass itself is left out, pixel by pixel, by the rule the shroud goes by:
//   what has gone in   is seen through the opening, by those it stands open to, and by nobody else;
//   what is still out  is seen by all but those who have the back of the opening before it.
//
// Only those who go through wear it, and only while they do (Game/Client/PassingGlass.cs). Told of no opening, or of none that is in
// the way, it draws what the game's own shader draws.

// The game's shader file, all of it but its last line, which hands __MaterialPixel to the pass: that comes at the end of this one,
// with ours in its place. (It takes the material's constants for ones it knows. Ours are bound to the same place, and declared below.)
#undef USES_CUSTOM_GLOBAL_DATA
#define PASS_PIXEL_H__
#define __MaterialPixel GlassAsItIs
#include <Geometry/Materials/PBRTransparentPixel.hlsl>
#undef __MaterialPixel
#undef PASS_PIXEL_H__

// An opening that somebody goes through. Game/Effects/CutGlass.cs fills these in, laid out just so.
struct CutOpening
{
    double3 Stands;     // where it stands in the world
    float Radius;       // in metres; 0: there is none
    float Open;         // how far from its middle it is seen through, in metres: its radius, or less while it tears open or shuts
    float3 Way;         // from it to where the ship is hidden
    float Inside;       // 1: the eyes are of that ship. Once past the opening they are in the tunnel, and see all of it.
    float Deep;         // how far behind it all glass is of those who go through, in metres: further off it may be another's
};

cbuffer CutOpenings : register(b0, DEFAULT_SPACE)
{
    CutOpening Openings[8];     // Rules/GlassCut.cs Most
}

// Further from an opening's axis than this nothing is taken for a ship that has gone in, in radii (as the shroud has it: SHIP_WIDTH
// in WormholePixel.hlsl). The shroud has an end as well; a long ship reaches further in than that.
#define CUT_WIDE 1.2f

// Whether a spot on the glass is out of sight for the eye, both from the middle of the opening, in metres.
bool OutOfSight(float3 eye, float3 at, CutOpening o)
{
    float from = dot(eye, o.Way), to = dot(at, o.Way);
    if (o.Inside > 0.5f && from > 0.0f) return false;
    bool gone = to > 0.0f;
    bool through = gone != (from > 0.0f) && length(lerp(eye, at, from / (from - to))) < o.Open;
    if (!gone) return through;      // (the opening's back stands before it)
    return !through && to < o.Deep && length(at - o.Way * to) < CUT_WIDE * o.Radius;
}

void __MaterialPixel(
    const in StageTransfer input,
    const in PBRTransparentMaterial materialInstance,
    const in ColoringCustomData entityInstanceCustomData,
    const in EmptyCustomData instanceCustomData,
    const in EmptyCustomData globalCustomData,
    inout MaterialOutputInterface output)
{
#ifdef PASS_TRANSPARENT
    // (The middle of the pixel, as WormholePixel.hlsl has it, so that glass and hull end at the same line.)
    float3 seen = ViewToWorld(ComputeScreenRay(ScreenToUV(input.PositionScreenSpace.xy - 0.5f))) * input.PositionScreenSpace.w;
    for (int i = 0; i < 8 && Openings[i].Radius > 0.0f; i++) // (those there are come first)
    {
        float3 eye = (float3)(Camera_.InvViewTransform.Position - Openings[i].Stands);
        if (OutOfSight(eye, eye + seen, Openings[i])) discard;
    }
#endif
    GlassAsItIs(input, materialInstance, entityInstanceCustomData, instanceCustomData, globalCustomData, output);
}

#include <Geometry/Passes/Pass_Pixel.hlsli>
