// Swell at the rim of the solver and on the open sea around it.
// Ported from Swash (https://github.com/Zicore/swash, MIT, see LICENSE-Swash.txt): ocean/seaSample.ts, scenes/beach.ts.
#ifndef QUEST_WATER_SWELL
#define QUEST_WATER_SWELL

#define SWELL_COUNT 12
#define SWELL_PEAK 0.15
#define SHELF_DEPTH 2.2

#ifdef QW_WORLD
#include "World/SeaSet.hlsl"
#include "World/SwellConst.hlsl"
#else
#undef SEA_LEVEL
#undef SEA_WIND
#undef SEA_MURK
#define SEA_LEVEL 0.0
#define SEA_WIND 1.0
#define SEA_MURK 1.0
float4 _SwellWave[SWELL_COUNT]; // kx, kz, omega, phase now
float4 _SwellAmp[SWELL_COUNT];  // amplitude * gain, c / h, direction x, z
float4 _SwellHeading;           // travel direction x, z
#endif

// The cay shelters the water behind it: 1 in the open, down to 0.2 in its lee.
float SwellShelter(float2 xz)
{
    float2 heading = _SwellHeading.xy;
    float2 r = xz - float2(1.0, 9.5);
    float along = dot(r, heading);
    float across = abs(dot(r, float2(-heading.y, heading.x)));
    float width = 19.0 + 0.12 * max(along, 0.0);
    float shade = smoothstep(2.0, 16.0, along) * (1.0 - smoothstep(width * 0.55, width * 1.25, across)) * exp(-max(along, 0.0) / 120.0);
    return 1.0 - 0.8 * shade;
}

// What is left of the swell's height on the far sea. Beyond some 150 m the mesh has too few points for waves: there they are only shaded.
float FarKeep(float2 xz)
{
    float away = max(max(abs(xz.x), abs(xz.y)) - 36.0, 0.0);
    return exp(-away / 220.0) * (1.0 - smoothstep(40.0, 160.0, away));
}

struct SeaSample { float height; float2 velocity; float2 slope; };

// Components summed into one wave with local amplitude and phase, then given the cnoidal profile:
// peaked crests, flat troughs. Shelf depth everywhere; Swash also deepens the far sea.
SeaSample SeaAt(float2 xz)
{
    float2 z = 0, zx = 0, zz = 0, vel = 0;
    [unroll] for (int i = 0; i < SWELL_COUNT; i++)
    {
        float4 w = _SwellWave[i];
        float4 a = _SwellAmp[i];
        float s, c;
        sincos(dot(w.xy, xz) + w.w, s, c);
        float2 e = a.x * float2(c, s);
        z += e;
        zx += w.x * float2(-e.y, e.x);
        zz += w.y * float2(-e.y, e.x);
        vel += (e.x * a.y) * a.zw;
    }
    SeaSample o = (SeaSample)0;
    float gain = SwellShelter(xz);
    float A = length(z);
    A = max(A, 1e-6);

    float k = length(_SwellWave[0].xy);
    float L = 6.2831853 / k;
    float ursell = 2.0 * A * gain * L * L / (SHELF_DEPTH * SHELF_DEPTH * SHELF_DEPTH);
    float q = min(lerp(ursell / 210.0, exp(-19.7392088 / sqrt(3.0 * max(ursell, 1e-6))), smoothstep(10.0, 40.0, ursell)), SWELL_PEAK);
    float q2 = q * q, q3 = q2 * q, q4 = q2 * q2;
    float s2 = 1.0 - q2;
    // Four of the six harmonics: at q = 0.15 the rest is under 0.5 %.
    float4 wn = float4(1.0, 2.0 * q * s2 / (1.0 - q4), 3.0 * q2 * s2 / (1.0 - q3 * q3), 4.0 * q3 * s2 / (1.0 - q4 * q4));
    wn /= wn.x + wn.z;

    float2 c1 = z / A;
    float2 dA = float2(dot(c1, zx), dot(c1, zz));
    float2 dP = float2(c1.x * zx.y - c1.y * zx.x, c1.x * zz.y - c1.y * zz.x) / A;
    float2 h = c1;
    float height = 0;
    float2 slope = 0;
    [unroll] for (int n = 0; n < 4; n++)
    {
        height += wn[n] * A * h.x;
        slope += wn[n] * (dA * h.x - (n + 1) * A * h.y * dP);
        h = float2(h.x * c1.x - h.y * c1.y, h.y * c1.x + h.x * c1.y);
    }
    float kd = length(dP);
    float2 along = (kd > 0.5 * k && kd < 2.0 * k) ? dP / max(kd, 1e-6) : _SwellHeading.xy;
    o.height = height * gain;
    o.slope = slope * gain;
    o.velocity = (wn.x * vel + (height - wn.x * z.x) * _SwellAmp[0].y * along) * gain;
    return o;
}
#endif
