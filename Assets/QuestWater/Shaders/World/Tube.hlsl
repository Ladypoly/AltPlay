// Waves that break into a tunnel. There are two kinds. The great ones here come only with the waves set as high as they go:
// every 30 seconds one rolls in from the open sea, stands up, throws its lip and peels to both sides, past the island. The others, "curls", are the solver's
// own waves: whichever of them gets high and steep enough is found and followed, and throws a lip of its own. See further down.
// All of it is worked out from the shared clock, so every player has the same wave. A height for each place cannot hang over: the tunnel is a
// mesh of its own (TubeWorld.shader), and under it the solver carries the same wave without its lip. When the tunnel falls in, the solver has
// the white water that is left, and runs it up the beach by itself.
#ifndef QUEST_WATER_TUBE
#define QUEST_WATER_TUBE
#include "Moses.hlsl"

#define TUBE_EVERY 30.0 // seconds; a whole number of them in the clock's hour
#define TUBE_FROM -80.0 // metres along the way of the swell where it starts to grow; it goes out behind the island
#define TUBE_PACE 6.0
#define TUBE_MIDDLE 0.0 // across that way
#define TUBE_HALF 48.0
#define TUBE_LANE 31.0  // so far from the middle its two ends run past the island
#define TUBE_RUNS 58.0  // metres from where it starts to break until they are there
#define TUBE_S 56       // points of a cross-section, and cross-sections: as in WorldTube.cs
#define TUBE_L 104

// It has one peak. There it breaks first, and from there to both sides: "open" is how far. What is highest is always the place that breaks
// next, the shoulders fall off softly, and inside only white water is left. So who rides it, goes out to one side and past the island.
struct TubeWave { float high, crest, peak, open, wide, number, rolls; };
float TubeDice(float n, float k) { return frac((n * 7.0 + k * 3.0 + 1.0) * 0.6180339887); }
TubeWave TubeNow()
{
    TubeWave t;
    float clock = SwellClock();
    t.number = floor(clock / TUBE_EVERY);
    t.crest = TUBE_FROM + TUBE_PACE * (clock - TUBE_EVERY * t.number);
    t.high = 4.2 * (1.0 - exp(-1.2 * SEA_WAVES)) * lerp(0.85, 1.0, TubeDice(t.number, 1.0)) * smoothstep(-78.0, -50.0, t.crest) * (1.0 - smoothstep(14.0, 36.0, t.crest));
    t.high *= saturate(_QWSetWaves - 5.0); // 6 is the highest step of the board
    if (_QWTsunami > 0.0) t.high = 0.0;
    t.high *= saturate(1.0 - _QWMosesU);
    // What it leaves of white water dies down before the beach, or every wave would run over half the island and take the sand castles along.
    t.rolls = 0.40 * lerp(1.0, 0.06, smoothstep(-22.0, -5.0, t.crest));
    float runs = t.crest - lerp(-45.0, -41.0, TubeDice(t.number, 2.0)), x = saturate(runs / TUBE_RUNS);
    t.open = runs < 0.0 ? 0.8 * runs : TUBE_LANE * (1.5 * x - 0.5 * x * x * x);
    t.wide = lerp(9.0, 5.0, sqrt(x)); // the first lip is a broad one
    t.peak = TUBE_MIDDLE + lerp(-6.0, 6.0, TubeDice(t.number, 3.0)) * (1.0 - x);
    return t;
}
float2 TubeRight() { return float2(_SwellHeading.y, -_SwellHeading.x); }
float TubeHump(float x) { x = clamp(x, -9.0, 9.0); float c = 2.0 / (exp(x) + exp(-x)); return c * c; }
float TubeHigh(TubeWave t, float across)
{
    float e = abs(across - t.peak) - max(t.open, 0.0);
    float shape = e > 0.0 ? lerp(0.22, 1.0, TubeHump(e / 14.0)) : lerp(0.62, 1.0, TubeHump(e / 13.0));
    return t.high * shape * (1.0 - smoothstep(TUBE_HALF - 14.0, TUBE_HALF - 2.0, abs(across - TUBE_MIDDLE)));
}
// The white water behind the tunnel, in wave heights: a tall wall where it has just fallen in, lower the longer ago that is.
float TubeRolls(TubeWave t, float across)
{
    float since = max(t.open - abs(across - t.peak) - 1.5 * t.wide, 0.0);
    return t.rolls * (1.0 + 0.85 * exp(-since / 11.0));
}
float TubeCrest(TubeWave t, float across)
{
    float c = across - TUBE_MIDDLE;
    return t.crest - 0.0035 * c * c + 0.3 * sin(0.41 * c + t.number) + 0.12 * sin(1.13 * c + 2.0 * t.number);
}
// How far it has broken: 0 where its face stands upright, 1 where the lip meets the water, up to 1.5 the tunnel runs, at 2.2 it is white water.
float TubeBreaks(TubeWave t, float across)
{
    float q = (t.open - abs(across - t.peak)) / t.wide;
    q = q < 1.0 ? q : q < 2.4 ? 1.0 + 0.35 * (q - 1.0) : q - 0.91;
    float2 p = _SwellHeading.xy * TubeCrest(t, across) + TubeRight() * across;
    return min(q, 2.9 + 9.0 * (1.0 - smoothstep(31.0, 35.0, max(abs(p.x), abs(p.y))))); // out where there is no solver, the mesh carries the white water too
}

// The wave under the tunnel, as a height for each place: always a little below the mesh. In wave heights, as is u, the way ahead of its crest.
float TubeUnder(float u, float b, float high)
{
    float stands = min(0.92 * TubeHump(u / 1.7), 0.95 * (1.0 - smoothstep(-1.0, 0.05, u)));
    float rolls = high * min(TubeHump(u / 2.0), 1.0 - smoothstep(0.2, 1.7, u));
    return lerp(stands, rolls, smoothstep(1.45, 3.3, b));
}
// 1 on the beach and just before it, where its water has to come to rest.
float TubeLands(float2 xz) { return smoothstep(-15.0, -7.0, dot(xz, _SwellHeading.xy)) * (1.0 - smoothstep(15.0, 22.0, abs(dot(xz, TubeRight()) - TUBE_MIDDLE))); }
// For the solver: how much it follows the wave here (0 to 1), and how high that stands.
float TubeHolds(float2 xz, out float rise, out float u, out float b)
{
    rise = 0.0; u = 9.0; b = -9.0;
    [branch] if (_QWSetWaves <= 5.0) return 0.0; // only at the highest step of the board, see TubeNow
    TubeWave t = TubeNow();
    float off = dot(xz, _SwellHeading.xy) - t.crest;
    [branch] if (t.high < 0.1 || off < -21.0 || off > 12.0) return 0.0; // most cells most of the time: no more work for them
    float across = dot(xz, TubeRight()), high = TubeHigh(t, across);
    if (high < 0.1) return 0.0;
    u = (dot(xz, _SwellHeading.xy) - TubeCrest(t, across)) / max(high, 0.6);
    if (u < -5.0 || u > 3.2) return 0.0;
    b = TubeBreaks(t, across);
    rise = high * TubeUnder(u, b, TubeRolls(t, across));
    // Before the beach it lets go: it must not lay water on the sand.
    return (1.0 - TubeLands(xz)) * smoothstep(-5.0, -3.0, u) * (1.0 - smoothstep(1.8, 3.2, u)) * (1.0 - smoothstep(4.5, 6.5, b)) * smoothstep(0.1, 0.5, high);
}
// So far the sea keeps out of the way of the tunnel's mesh that lies over it. Both seas do so where they meet, or there is a step.
float TubeDips(float2 xz)
{
    float rise, u, b;
    if (TubeHolds(xz, rise, u, b) <= 0.0) return 0.0;
    return 0.8 * smoothstep(0.8, 1.8, TubeHigh(TubeNow(), dot(xz, TubeRight()))) * smoothstep(-3.6, -2.0, u) * (1.0 - smoothstep(1.5, 2.6, u));
}
// What is left of it spends itself in foam: so much slower its water gets, each second.
float TubeSpends(float2 xz)
{
    [branch] if (_QWSetWaves <= 5.0) return 0.0;
    TubeWave t = TubeNow();
    [branch] if (t.high < 0.1 || t.crest < -24.0 || t.crest > 34.0) return 0.0;
    float at = dot(xz, _SwellHeading.xy) - TubeCrest(t, dot(xz, TubeRight()));
    float lands = TubeLands(xz);
    return lerp(0.55, 4.0, lands) * t.high * smoothstep(-18.0, -12.0, t.crest) * (1.0 - smoothstep(10.0, 18.0, t.crest)) * smoothstep(-8.0 - 14.0 * lands, -4.0 - 14.0 * lands, at) * (1.0 - smoothstep(5.0, 9.0, at));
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
#define LEANS(b) smoothstep(-0.35, 0.65, b) // from the upright face over to the thrown lip: slowly, or there is a crease down the wall
float2 LipFlies(float t) { return float2(0.12 + 1.45 * t, 0.985 + 0.10 * t - 1.08 * t * t); }
float2 Bent(float2 a, float2 b, float2 c, float2 d, float t) { float q = 1.0 - t; return q * q * q * a + 3.0 * q * q * t * b + 3.0 * q * t * t * c + t * t * t * d; }
// Where the lip comes down the water is thrown up again.
float TubeSplash(float s, float b) { float a = (s - AT_FOOT - 0.045) / 0.028; return exp(-a * a) * smoothstep(0.92, 1.2, b) * (1.0 - smoothstep(1.75, 2.3, b)); }
// White water heaves and tumbles: added to the shape as it falls in.
float2 TubeBoils(float s, float across, float b, float rolls)
{
    float t = SwellClock(), on = smoothstep(1.15, 1.9, b) * smoothstep(0.16, 0.32, s) * (1.0 - smoothstep(0.66, 0.84, s)) * rolls;
    float a = sin(1.7 * across + 9.0 * s - 2.1 * t) * sin(0.73 * across - 14.0 * s + 1.3 * t + 1.0), c = sin(3.9 * across - 21.0 * s + 3.3 * t) * sin(2.6 * across + 17.0 * s - 2.7 * t);
    return on * float2(0.55 * a + 0.3 * c, 0.34 * a + 0.24 * c + 0.1);
}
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
    [branch] if (b > -0.35)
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
        else { float a = (s - AT_FOOT) / (1.0 - AT_FOOT); q = float2(1.05 + (TUBE_AHEAD - 1.05) * pow(a, 1.3), -0.05 * (1.0 - a) + 0.34 * TubeSplash(s, b)); }
        p = lerp(p, q, LEANS(b));
    }
    float falls = smoothstep(1.45, 3.3, b);
    float2 r;
    r.x = behind ? back : 1.5 * pow(f, 0.8) + (TUBE_AHEAD - 1.5) * f * f * f * f;
    r.y = (rolls + 0.03) * (behind ? TubeHump(r.x / 2.0) : 1.0 - smoothstep(0.2, 1.7, r.x));
    return lerp(p, r, falls);
}

// The level the mesh rests on, from a cell of the solver. Posts and stones are ground of it too, metres high: taken as they are they stood
// up through the mesh as spikes. Where it is dry the mesh goes out of sight below.
float RestOn(float4 cell) { return cell.x > 0.01 ? min(cell.x + cell.w, SEA_LEVEL + 3.0) : min(cell.w, SEA_LEVEL + 0.2) - 0.3; }

// How far a point of the mesh lies on the water around it (1) or stands clear (0), sent along with how white it is (0 to 3).
#define LIES(white, over) (min(white, 3.0) + 4.0 * floor(63.0 * (1.0 - smoothstep(0.02, 0.6, over)) + 0.5))

// ---- curls: waves of the solver that break into a tunnel. The pass "Curls" of WaterWorld.shader follows the front of each of the last two
// waves, in 49 places along the beach, and lets it break where it gets steep. In a texture of CURL_WIDE x 4, two rows for each of the two:
// first row: where its front is along the way of the swell, how high the tunnel stands, how far it has broken (as b above), the water's level before it;
// second row: which wave it is, how high the front is, how much of it may be seen. At CURL_ALL in the first row: from where to where they are, and whether there are any.
// Nothing of this goes back into the solver: its water runs on as it would.
#define CURL_L 48
#define CURL_M 72 // cross-sections of the mesh
#define CURL_MIDDLE 1.0
#define CURL_HALF 32.0
#define CURL_WIDE 52
#define CURL_ALL 50
#define CURL_FALLS(b) smoothstep(1.25, 1.95, b) // the lip is down and the tunnel falls in: the mesh sinks into the water, which carries the white water on
#define CURL_BACK 0.55  // the crest is so many heights behind the front
#ifdef CURLS
sampler2D_float CURLS;
float4 CurlTexel(int x, int y) { return tex2Dlod(CURLS, float4((x + 0.5) / CURL_WIDE, (y + 0.5) / 4.0, 0, 0)); }
float4 CurlHere(int slot, float across)
{
    float c = clamp((across - CURL_MIDDLE + CURL_HALF) / (2.0 * CURL_HALF), 0.0, 1.0) * CURL_L, i = min(floor(c), CURL_L - 1.0), f = c - i, g = 1.0 - f;
    // A soft curve through them: straight pieces showed as facets.
    return (g * g * g * CurlTexel(max((int)i - 1, 0), 2 * slot) + (4.0 - 6.0 * f * f + 3.0 * f * f * f) * CurlTexel((int)i, 2 * slot)
        + (4.0 - 6.0 * g * g + 3.0 * g * g * g) * CurlTexel((int)i + 1, 2 * slot) + f * f * f * CurlTexel(min((int)i + 2, CURL_L), 2 * slot)) / 6.0;
}
// The curl over this place. on: how much of one is here; lid: as high may the water be drawn, or it would show inside the tunnel.
float CurlOver(float2 xz, out float u, out float b, out float lid)
{
    u = 9.0; b = -9.0; lid = 99.0;
    float along = dot(xz, _SwellHeading.xy), on = 0.0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        float4 all_ = CurlTexel(CURL_ALL, 2 * k);
        [branch] if (all_.z > 0.5 && along > all_.x - 3.5 && along < all_.y + 5.0)
        {
            float4 c = CurlHere(k, dot(xz, TubeRight()));
            float scale = max(c.y, 0.35), at = (along - c.x) / scale + CURL_BACK, here = smoothstep(0.12, 0.4, c.y) * smoothstep(-2.2, -1.2, at) * (1.0 - smoothstep(2.2, 3.0, at));
            if (here > on) { on = here; u = at; b = c.z; lid = c.w + c.y * min(0.9 * TubeHump(at / 1.7), 0.95 * (1.0 - smoothstep(-1.0, 0.05, at))); }
        }
    }
    return on;
}
#endif
#endif
