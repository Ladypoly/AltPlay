// Waves that break into a tunnel. Every 20 seconds one comes in from the open sea, stands up, throws its lip and peels along the beach.
// All of it is worked out from the shared clock, so every player has the same wave. A height for each place cannot hang over: the tunnel is a
// mesh of its own (TubeWorld.shader), and under it the solver carries the same wave without its lip. When the tunnel falls in, the solver has
// the white water that is left, and runs it up the beach by itself.
#ifndef QUEST_WATER_TUBE
#define QUEST_WATER_TUBE
#include "Moses.hlsl"

#define TUBE_EVERY 20.0 // seconds; a whole number of them in the clock's hour
#define TUBE_FROM -80.0 // metres along the way of the swell where it starts to grow
#define TUBE_PACE 6.0
#define TUBE_MIDDLE 1.0 // across that way
#define TUBE_HALF 32.0
#define TUBE_S 56       // points of a cross-section, and cross-sections: as in WorldTube.cs
#define TUBE_L 80

struct TubeWave { float high, crest, side, start, number, rolls; };
float TubeDice(float n, float k) { return frac((n * 7.0 + k * 3.0 + 1.0) * 0.6180339887); }
TubeWave TubeNow()
{
    TubeWave t;
    float clock = SwellClock();
    t.number = floor(clock / TUBE_EVERY);
    t.crest = TUBE_FROM + TUBE_PACE * (clock - TUBE_EVERY * t.number);
    t.high = 4.2 * (1.0 - exp(-1.2 * SEA_WAVES)) * lerp(0.82, 1.0, TubeDice(t.number, 1.0)) * smoothstep(-78.0, -52.0, t.crest);
    if (_QWTsunami > 0.0) t.high = 0.0;
    t.high *= saturate(1.0 - _QWMosesU);
    t.side = fmod(t.number, 2.0) < 0.5 ? 1.0 : -1.0; // it peels one way, the next one the other way
    // What it leaves of white water dies down before the beach, or every wave would run over half the island and take the sand castles along.
    t.rolls = 0.36 * lerp(1.0, 0.06, smoothstep(-26.0, -16.0, t.crest));
    t.start = lerp(-50.0, -47.0, TubeDice(t.number, 2.0));
    return t;
}
float2 TubeRight() { return float2(_SwellHeading.y, -_SwellHeading.x); }
float TubeHigh(TubeWave t, float across) { return t.high * (1.0 - smoothstep(19.0, 31.0, abs(across - TUBE_MIDDLE))); }
float TubeCrest(TubeWave t, float across)
{
    float c = across - TUBE_MIDDLE;
    return t.crest - 0.004 * c * c + 0.3 * sin(0.41 * c + t.number) + 0.12 * sin(1.13 * c + 2.0 * t.number);
}
// How far it has broken: 0 where its face stands upright, 1 where the lip meets the water, up to 1.5 the tunnel runs, at 2.2 it is white water.
float TubeBreaks(TubeWave t, float across)
{
    float q = (t.crest - t.start - 0.75 * (t.side * (across - TUBE_MIDDLE) + 17.0)) / 4.5;
    q = max(q, (t.crest + 25.0) / 3.0); // near the beach the rest of it closes at once
    q = q < 1.0 ? q : q < 2.4 ? 1.0 + 0.35 * (q - 1.0) : q - 0.91;
    return min(q, 2.1 + 9.0 * smoothstep(-35.0, -28.0, t.crest)); // out where there is no solver yet, the mesh carries the white water too
}

float TubeHump(float x) { x = clamp(x, -9.0, 9.0); float c = 2.0 / (exp(x) + exp(-x)); return c * c; }

// The wave under the tunnel, as a height for each place: always a little below the mesh. In wave heights, as is u, the way ahead of its crest.
float TubeUnder(float u, float b, float high)
{
    float stands = min(0.92 * TubeHump(u / 1.7), 0.95 * (1.0 - smoothstep(-1.0, 0.05, u)));
    float rolls = high * min(TubeHump(u / 2.0), 1.0 - smoothstep(0.2, 1.7, u));
    return lerp(stands, rolls, smoothstep(1.45, 2.2, b));
}
// For the solver: how much it follows the wave here (0 to 1), and how high that stands.
float TubeHolds(float2 xz, out float rise, out float u, out float b)
{
    rise = 0.0; u = 9.0; b = -9.0;
    TubeWave t = TubeNow();
    float off = dot(xz, _SwellHeading.xy) - t.crest;
    [branch] if (t.high < 0.1 || off < -21.0 || off > 12.0) return 0.0; // most cells most of the time: no more work for them
    float across = dot(xz, TubeRight()), high = TubeHigh(t, across);
    if (high < 0.1) return 0.0;
    u = (dot(xz, _SwellHeading.xy) - TubeCrest(t, across)) / max(high, 0.6);
    if (u < -5.0 || u > 3.2) return 0.0;
    b = TubeBreaks(t, across);
    rise = high * TubeUnder(u, b, t.rolls);
    return smoothstep(-5.0, -3.0, u) * (1.0 - smoothstep(1.8, 3.2, u)) * (1.0 - smoothstep(2.1, 2.6, b)) * smoothstep(0.1, 0.5, high);
}
// What is left of it spends itself in foam: so much slower its water gets, each second.
float TubeSpends(float2 xz)
{
    TubeWave t = TubeNow();
    [branch] if (t.high < 0.1 || t.crest < -24.0 || t.crest > 10.0) return 0.0;
    float at = dot(xz, _SwellHeading.xy) - TubeCrest(t, dot(xz, TubeRight()));
    return 0.55 * t.high * smoothstep(-24.0, -17.0, t.crest) * (1.0 - smoothstep(4.0, 10.0, t.crest)) * smoothstep(-8.0, -4.0, at) * (1.0 - smoothstep(5.0, 9.0, at));
}
// Fresh foam: where the lip comes down, and all over what is left of it.
float TubeFoam(float u, float b)
{
    float lands = smoothstep(0.9, 1.05, b) * smoothstep(0.9, 1.35, u) * (1.0 - smoothstep(1.8, 2.5, u));
    float rolls = smoothstep(1.5, 1.9, b) * smoothstep(-0.5, 0.4, u) * (1.0 - smoothstep(1.5, 2.0, u));
    return max(0.6 * lands, 0.9 * rolls);
}

// ---- its cross-section. s runs from far behind it (0) over the crest (0.30) to the edge of the lip (0.50), back along the under side of the
// lip and down the wall (0.84), and out over the water ahead (1).
#define AT_CREST 0.30
#define AT_LIP 0.50
#define AT_FOOT 0.84
#define TUBE_BACK 6.0
#define TUBE_AHEAD 5.0
float2 LipFlies(float t) { return float2(0.12 + 1.45 * t, 0.985 + 0.10 * t - 1.08 * t * t); }
float2 Bent(float2 a, float2 b, float2 c, float2 d, float t) { float q = 1.0 - t; return q * q * q * a + 3.0 * q * q * t * b + 3.0 * q * t * t * c + t * t * t * d; }
float2 TubeShape(float s, float b, float ragged, float rolls)
{
    float back = -TUBE_BACK * pow(max(1.0 - s / AT_CREST, 0.0), 1.7);
    bool behind = s < AT_CREST;
    float f = saturate((s - AT_CREST) / (1.0 - AT_CREST));
    // Before it breaks: its face gets steeper and its top leans over.
    float u0 = behind ? back : TUBE_AHEAD * (0.42 * f + 0.58 * pow(f, 3.2));
    float y0 = TubeHump(u0 / (behind ? 1.7 : lerp(1.6, 0.62, smoothstep(-2.2, 0.1, b))));
    float trough = 0.05 * TubeHump((u0 - 2.2) / 1.2) * smoothstep(-1.5, 0.0, b);
    float2 p = float2(u0 + 0.32 * smoothstep(-0.9, 0.1, b) * y0 * y0, y0 - trough);
    [branch] if (b > -0.05)
    {
        float flown = clamp(b, 0.0, 1.0) * ragged;
        float2 q;
        if (behind) q = float2(back + 0.12 * TubeHump(back / 0.8), 0.985 * TubeHump(back / 1.7));
        else if (s < AT_LIP) q = LipFlies(flown * (s - AT_CREST) / (AT_LIP - AT_CREST));
        else if (s < AT_FOOT)
        {
            float c = (s - AT_LIP) / (AT_FOOT - AT_LIP), opens = smoothstep(0.0, 0.7, b);
            if (c < 0.36)
            {
                float t = flown * (1.0 - c / 0.36);
                float2 along = normalize(float2(1.45, 0.10 - 2.16 * t));
                q = LipFlies(t) + float2(along.y, -along.x) * lerp(0.20, 0.035, t);
            }
            else
            {
                float2 along = normalize(float2(1.45, 0.10)), root = LipFlies(0.0) + float2(along.y, -along.x) * 0.20;
                q = Bent(root, lerp(float2(0.22, 0.5), float2(-0.78, 0.78), opens), lerp(float2(0.35, -0.05), float2(-0.52, -0.12), opens), float2(1.05, -0.05), (c - 0.36) / 0.64);
            }
        }
        else { float a = (s - AT_FOOT) / (1.0 - AT_FOOT); q = float2(1.05 + (TUBE_AHEAD - 1.05) * pow(a, 1.3), -0.05 * (1.0 - a)); }
        p = lerp(p, q, smoothstep(-0.05, 0.4, b));
    }
    float falls = smoothstep(1.45, 2.2, b);
    float2 r;
    r.x = behind ? back : 1.5 * pow(f, 0.8) + (TUBE_AHEAD - 1.5) * f * f * f * f;
    r.y = (rolls + 0.03) * (behind ? TubeHump(r.x / 2.0) : 1.0 - smoothstep(0.2, 1.7, r.x));
    return lerp(p, r, falls);
}
#endif
