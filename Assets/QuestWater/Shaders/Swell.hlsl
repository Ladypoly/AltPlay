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

#ifdef QW_WORLD
// The great wave, let loose at _QWTsunami by the clock that all share (WorldTsunami.cs). First the sea draws back, then it comes: a wall from the
// horizon that grows as the sea gets shallow, runs on over the whole island and leaves high water behind it. Worked out from the time alone, so
// everybody has the same. The solver could not carry it, its water may not run that fast: while the wave passes it follows this too (ContinuityCell).
float _QWTsunami;
#define TSUNAMI_FROM 320.0 // metres out to sea where it starts; these three also stand in WorldTsunami.cs
#define TSUNAMI_PACE 11.0
#define TSUNAMI_LASTS 62.0
float TsunamiAge()
{
    if (_QWTsunami <= 0.0) return -1.0;
    float age = SwellClock() - _QWTsunami;
    if (age < -1800.0) age += 3600.0;
    return age < TSUNAMI_LASTS ? age : -1.0;
}
#define TSUNAMI_HIGH 17.0 // its crest at the edge of the beach
float TsunamiAhead(float along, float age) { return along + TSUNAMI_FROM - TSUNAMI_PACE * age; }
float TsunamiHigh(float along) { return TSUNAMI_HIGH * lerp(0.55, 1.0, smoothstep(-300.0, -60.0, along)) * lerp(1.0, 0.36, smoothstep(-14.0, 22.0, along)); }
// Where on the wave one is: 0 its crest, 1 half way down its face, 2.5 its foot; below 0 its back.
float TsunamiAt(float along, float ahead)
{
    float wide = 14.0 + 0.05 * max(-along - 36.0, 0.0); // the far sea's points lie wide apart
    return ahead / (ahead > 0.0 ? 0.6 * wide : 1.5 * wide);
}
// 1 on its crest, falling off steeply ahead of it.
float TsunamiCrest(float along, float ahead)
{
    float to = 1.0 / cosh(clamp(TsunamiAt(along, ahead), -12.0, 12.0));
    return to * to;
}
float TsunamiRise(float along, float age)
{
    float ahead = TsunamiAhead(along, age), high = TsunamiHigh(along), crest = TsunamiCrest(along, ahead);
    float rest = ahead > 0.0 ? -1.2 * smoothstep(0.0, 10.0, age) * smoothstep(0.0, 14.0, ahead) : 0.33 * high * exp(ahead / 90.0); // high water stands behind it
    return (high * smoothstep(0.0, 7.0, age) * crest + rest * (1.0 - crest)) * (1.0 - smoothstep(0.7 * TSUNAMI_LASTS, TSUNAMI_LASTS, age));
}
// Where it is white: the lip that is about to break, and what it rolls before its foot. Its face is water.
float TsunamiFoam(float along, float age)
{
    float ahead = TsunamiAhead(along, age), crest = TsunamiCrest(along, ahead), grown = smoothstep(4.0, 12.0, age);
    float lip = smoothstep(0.72, 0.95, crest) * smoothstep(-7.0, -0.5, ahead), foot = ahead > 0.0 ? smoothstep(0.03, 0.08, crest) * (1.0 - smoothstep(0.12, 0.26, crest)) : 0.0;
    // Behind it the sea is laced with foam for a while.
    float left = ahead < 0.0 ? 0.5 * smoothstep(0.0, -8.0, ahead) * exp(ahead / 30.0) : 0.0;
    return grown * max(max(lip, foot * smoothstep(-170.0, -60.0, along)), left);
}
// Adds it to the sea at xz. Returns how much of its foam is there, 0 to 1. apart: metres between the points it is asked for; then its crest is
// as broad as that, or it would pass between two of them and stand lower there.
float AddTsunami(float2 xz, inout SeaSample o, float apart = 0.0)
{
    float age = TsunamiAge();
    if (age < 0.0) return 0.0;
    float2 way = _SwellHeading.xy;
    float along = dot(xz, way), ahead = TsunamiAhead(along, age);
    float rise = TsunamiRise(along, age + (ahead - sign(ahead) * max(abs(ahead) - 0.5 * apart, 0.0)) / TSUNAMI_PACE), steep = (TsunamiRise(along + 0.5, age) - TsunamiRise(along - 0.5, age));
    o.height += rise;
    o.slope += steep * way;
    o.velocity += 1.25 * rise * way;
    return TsunamiFoam(along, age);
}
#endif
#endif
