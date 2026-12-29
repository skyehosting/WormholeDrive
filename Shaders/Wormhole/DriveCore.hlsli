// The core of a station machine: a small wormhole in a glass ball, with a disc of light that winds into it and threads of discharge
// between it and the glass. Nothing is there but the ball. Each look into it is followed in steps and bent by the pull of what is in
// its middle, as light is by a black hole: so the far side of the disc stands up over it, from wherever one looks.
//
// Few steps do, since nothing is looked for between them: where a look crosses the disc, and how much of a thread lies between two
// steps, is worked out. Units: radii of the ball. The disc lies across z.

#define CORE_STEPS 20

float3 CoreHash(float3 p)
{
    p = frac(p * float3(0.1031f, 0.1030f, 0.0973f));
    p += dot(p, p.yxz + 33.33f);
    return frac((p.xxy + p.yxx) * p.zyx) * 2.0f - 1.0f;
}

// Smooth chance, about -1 to 1.
float CoreNoise(float3 p)
{
    float3 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6.0f - 15.0f) + 10.0f);
    float2 e = float2(0.0f, 1.0f);
    float4 low = float4(dot(CoreHash(i), f), dot(CoreHash(i + e.yxx), f - e.yxx), dot(CoreHash(i + e.xyx), f - e.xyx), dot(CoreHash(i + e.yyx), f - e.yyx));
    float4 high = float4(dot(CoreHash(i + e.xxy), f - e.xxy), dot(CoreHash(i + e.yxy), f - e.yxy), dot(CoreHash(i + e.xyy), f - e.xyy), dot(CoreHash(i + e.yyy), f - e.yyy));
    float4 z = lerp(low, high, u.z);
    float2 y = lerp(z.xy, z.zw, u.y);
    return 1.6f * lerp(y.x, y.y, u.x);
}

float3 CoreSpin(float3 p, float a)
{
    float c = cos(a), s = sin(a);
    return float3(c * p.x - s * p.y, s * p.x + c * p.y, p.z);
}

// How much of exp(-sharp * |n|) lies between two steps, for an n that runs evenly from one to the other.
float CoreBetween(float from, float to, float sharp)
{
    float a = sign(from) * (1.0f - exp(-sharp * abs(from))), b = sign(to) * (1.0f - exp(-sharp * abs(to))), way = to - from;
    return abs(way) < 0.002f ? exp(-sharp * abs(from)) : (b - a) / (way * sharp);
}

// at: where the look enters the ball, way: where it goes. power: 0 at rest to 1 at work. turn: an angle that grows with time; it may start
// again after a whole turn. dots: how many points of noise fall on a pixel. Gives how much light is seen, and how much of it is white-hot.
float2 Core(float3 at, float3 way, float power, float turn, float dots)
{
    float hole = lerp(0.115f, 0.205f, power), inner = hole * 1.75f, outer = lerp(0.70f, 0.97f, power), thick = lerp(0.016f, 0.036f, power);
    float left = 1.0f, light = 0.0f, white = 0.0f, sharp = lerp(38.0f, 36.0f, power);
    float3 p = at, v = way, wander = 0.35f * float3(cos(turn), sin(turn), 0.0f);
    float across = length(cross(at, way));                      // how far from the middle it would pass
    float was = 9.0f;
    float3 fold = 0.0f;
    for (int i = 0; i < CORE_STEPS; i++)
    {
        float r = length(p);
        if (r < hole) { left = 0.0f; break; }                   // in it goes: black
        if (r > 1.0f && i > 2) break;                           // out of the ball again
        float go = lerp(0.050f, 0.150f, smoothstep(0.16f, 0.62f, r));
        float3 h = cross(p, v);
        v = normalize(v - 1.5f * hole * dot(h, h) * p / (r * r * r * r * r) * go);
        float3 next = p + v * go;
        if (p.z * next.z < 0.0f)
        {
            // Through the disc: streams that wind inwards, in two layers that turn at their own speed.
            float3 c = lerp(p, next, p.z / (p.z - next.z));
            float far = length(c.xy);
            if (far > inner * 0.8f && far < outer)
            {
                float deep = thick * (0.40f + far) * 1.77f / max(abs(v.z), 0.14f), wind = 5.4f * log(far / inner);
                float3 a = CoreSpin(c, wind + turn * 3.0f) * 3.3f, b = CoreSpin(c, wind * 0.74f + turn * 2.0f) * 4.6f;
                float fine = saturate(1.5f - dots * 14.0f);     // from afar only the broad streams
                float ridge = (1.0f - abs(CoreNoise(a)) + 0.5f * (1.0f - abs(CoreNoise(a * 2.03f + 7.1f))) + 0.25f * (1.0f - fine * abs(CoreNoise(a * 4.12f + 21.5f)) - 0.3f * (1.0f - fine))) / 1.75f;
                float cloud = 0.5f + 0.5f * CoreNoise(b) + 0.25f * CoreNoise(b * 2.1f + 3.7f) + 0.125f * fine * CoreNoise(b * 4.41f + 11.5f);
                float lanes = 1.7f * pow(saturate(ridge), 6.0f) + 0.9f * pow(saturate(cloud), 3.0f);
                float fall = pow(inner / max(far, inner), 1.45f) * smoothstep(inner * 0.8f, inner * 1.10f, far) * smoothstep(outer, outer * 0.60f, far);
                float near = pow(clamp(1.0f - 0.45f * dot(normalize(float3(-c.y, c.x, 0.0f)), v), 0.3f, 2.0f), 2.6f);   // what comes towards one is brighter
                float x = left * lanes * fall * near * deep * lerp(18.0f, 40.0f, power);
                light += x;
                white += x * smoothstep(inner * 2.1f, inner, far);
                left *= exp(-lanes * deep * 6.0f);
            }
        }
        // Threads of discharge, where two folds of chance cross.
        float out_ = length(next), there = smoothstep(0.42f, 0.78f, out_) * smoothstep(1.03f, 0.86f, out_), now = 9.0f;
        if (there > 0.0f)
        {
            float3 s = CoreSpin(next, 1.7f * out_ + turn) * lerp(1.7f, 2.3f, power) + wander;
            now = CoreNoise(s);
            float near_ = was * now < 0.0f ? 1.0f : saturate((0.12f - min(abs(was), abs(now))) * 20.0f);
            if (was < 8.0f && near_ > 0.0f)                     // (else none of the first is near)
            {
                float3 meet = lerp(fold, s, saturate(was / (abs(was - now) < 0.0001f ? 0.0001f : was - now)));
                light += left * there * near_ * go * CoreBetween(was, now, sharp * 0.67f) * exp(-sharp * 0.33f * abs(CoreNoise(meet * 2.03f + 7.1f))) * lerp(2.2f, 14.0f, power) * (0.25f + 0.75f * smoothstep(0.10f, 0.55f, across));
            }
            fold = s;
        }
        was = now;
        light += left * go * lerp(0.05f, 0.16f, power) * pow(hole / r, 1.2f);       // and the air in it glows
        p = next;
    }
    light += pow(1.0f - sqrt(saturate(1.0f - across * across)), 3.0f) * lerp(0.10f, 0.42f, power);     // the glass at its rim
    return float2(light, white * lerp(0.45f, 0.65f, power));
}
