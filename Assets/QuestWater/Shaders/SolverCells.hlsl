// The solver, one cell at a time. The host gives At, SandAt, FoamAt, CellPosition and _N, _Dx, _Dt, _FrameDt, _Domain.
#ifndef QUEST_WATER_CELLS
#define QUEST_WATER_CELLS

#define DRY 0.0004
#define G 9.81
#define WAVE_COURANT 0.66
#define FLOW_COURANT_THIN 0.45
#define FLOW_COURANT_DEEP 0.3

// Depth that can actually pass a face, taken from the upstream side.
float FaceDepth(float4 a, float4 b, float vel)
{
    float za = a.x + a.w, zb = b.x + b.w;
    float up = vel > 0.0 ? za : (vel < 0.0 ? zb : max(za, zb));
    return max(up - max(a.w, b.w), 0.0);
}
// Gravity on a face, lowered only where waves would outrun the time step.
float FaceGravity(float4 a, float4 b, float k)
{
    float h = max(max(a.x + a.w, b.x + b.w) - max(a.w, b.w), 1e-4);
    return min(G, WAVE_COURANT * WAVE_COURANT / (k * k * h));
}

float Friction(float speed, float hf)
{
    const float manning = 0.021;
    // hf^(-4/3)
    return 1.0 + _Dt * (G * manning * manning * speed * exp2(-1.3333333 * log2(hf)) + 3.0e-6 / (hf * hf));
}
float SpeedCap(float hf, float k)
{
    return min(lerp(FLOW_COURANT_THIN, FLOW_COURANT_DEEP, smoothstep(0.6, 1.5, hf)) / k, 3.2 * sqrt(G * (hf + 0.02)));
}

float4 MomentumCell(int2 i)
{
    float4 C = At(i), E = At(i + int2(1, 0)), W = At(i + int2(-1, 0)), S = At(i + int2(0, 1)), N = At(i + int2(0, -1));
    if (C.x + E.x + S.x < DRY) return float4(C.x, 0, 0, C.w);
    float4 EE = At(i + int2(2, 0)), SS = At(i + int2(0, 2)), SE = At(i + int2(1, 1)), NE = At(i + int2(1, -1)), SW = At(i + int2(-1, 1));

    float k = _Dt / _Dx;
    float headC = C.x + C.w;
    float qxW = FaceDepth(W, C, W.y) * W.y;
    float hE = FaceDepth(C, E, C.y);
    float qxC = hE * C.y;
    float qxE = FaceDepth(E, EE, E.y) * E.y;
    float qzN = FaceDepth(N, C, N.z) * N.z;
    float hS = FaceDepth(C, S, C.z);
    float qzC = hS * C.z;
    float qzS = FaceDepth(S, SS, S.z) * S.z;
    float qzE = FaceDepth(E, SE, E.z) * E.z;
    float qzNE = FaceDepth(NE, E, NE.z) * NE.z;
    float qxS = FaceDepth(S, SE, S.y) * S.y;
    float qxSW = FaceDepth(SW, S, SW.y) * SW.y;

    // Viscosity on converging flow alone: takes out the jitter of short waves.
    float calm = min(0.01, 0.07 * _Dx * _Dx / _Dt) * _Dt / (_Dx * _Dx);
    float outC = qxC - qxW + qzC - qzN;
    float outE = qxE - qxC + qzE - qzNE;
    float outS = qxS - qxSW + qzS - qzC;

    float u = 0.0;
    if (hE > DRY && i.x < _N - 1)
    {
        float hm = max(0.5 * (C.x + E.x), 0.5 * hE);
        float a = 0.5 * (qxW + qxC), b = 0.5 * (qxC + qxE), c = 0.5 * (qzN + qzNE), d = 0.5 * (qzC + qzE);
        float adv = max(a, 0.0) * (C.y - W.y) + min(b, 0.0) * (E.y - C.y) + max(c, 0.0) * (C.y - N.y) + min(d, 0.0) * (S.y - C.y);
        u = C.y - k * adv / max(hm, 0.004) - FaceGravity(C, E, k) * k * (E.x + E.w - headC)
          + calm * smoothstep(0.015, 0.12, min(C.x, E.x)) * (outE - outC) / max(hm, 0.004);
        float vm = 0.25 * (C.z + E.z + N.z + NE.z);
        float hf = max(hm, 0.002);
        u /= Friction(sqrt(u * u + vm * vm), hf);
        float cap = SpeedCap(hf, k);
        u = clamp(u, -cap, cap);
    }
    float v = 0.0;
    if (hS > DRY && i.y < _N - 1)
    {
        float hm = max(0.5 * (C.x + S.x), 0.5 * hS);
        float a = 0.5 * (qzN + qzC), b = 0.5 * (qzC + qzS), c = 0.5 * (qxW + qxSW), d = 0.5 * (qxC + qxS);
        float adv = max(a, 0.0) * (C.z - N.z) + min(b, 0.0) * (S.z - C.z) + max(c, 0.0) * (C.z - W.z) + min(d, 0.0) * (E.z - C.z);
        v = C.z - k * adv / max(hm, 0.004) - FaceGravity(C, S, k) * k * (S.x + S.w - headC)
          + calm * smoothstep(0.015, 0.12, min(C.x, S.x)) * (outS - outC) / max(hm, 0.004);
        float um = 0.25 * (C.y + S.y + W.y + SW.y);
        float hf = max(hm, 0.002);
        v /= Friction(sqrt(v * v + um * um), hf);
        float cap = SpeedCap(hf, k);
        v = clamp(v, -cap, cap);
    }
    return float4(C.x, u, v, C.w);
}

bool Finite(float x) { return (asuint(x) & 0x7f800000u) != 0x7f800000u; }

#ifdef QW_WORLD
// The great wave does not use the solver at all: from just before its foot on until its last water is gone, the whole beach is told by the very
// formula that moves the open sea. Two workings of one wave never met at the rim, and water this deep breaks up in the solver.
// 1 where it is told, 0 where the solver goes on; between them a few metres before its foot, and the last seconds.
float TsunamiHolds(float2 at)
{
    float age = TsunamiAge();
    return age < 0.0 ? 0.0 : (1.0 - smoothstep(8.0, 22.0, TsunamiAhead(dot(at, _SwellHeading.xy), age))) * smoothstep(0.0, 3.0, TSUNAMI_LASTS - age);
}
bool Flooded(float2 at)
{
    [branch] if (_QWTsunami <= 0.0) return false;
    return TsunamiHolds(at) >= 1.0;
}
float4 TsunamiCell(float2 at, float bed)
{
    float age = TsunamiAge(), along = dot(at, _SwellHeading.xy), ahead = TsunamiAhead(along, age), rise = TsunamiRise(along, age);
    // Rough on its face and crest only; what it leaves behind is smooth. None at the rim, where it meets the open sea.
    float chop = smoothstep(-13.0, -4.0, ahead) * smoothstep(1.5, 8.0, 0.5 * _Domain - max(abs(at.x), abs(at.y)))
               * 0.6 * (0.16 * sin(1.9 * at.x + 0.7 * at.y + 2.3 * age) + 0.12 * sin(1.1 * at.y - 2.6 * at.x - 3.1 * age) + 0.09 * sin(4.3 * at.x + 3.7 * at.y + 4.0 * age));
    // It comes in with the wave, and runs off again behind it.
    float pace = min(0.9 * max(rise, 0.0), 5.0) * smoothstep(-30.0, -8.0, ahead) - 0.9 * saturate(rise) * smoothstep(-20.0, -45.0, ahead);
    return float4(max(SEA_LEVEL + rise + chop * saturate(rise) * 1.6 - bed, 0.0), pace * _SwellHeading.xy, bed);
}
#endif

float4 ContinuityCell(int2 i)
{
    float4 C = At(i), E = At(i + int2(1, 0)), S = At(i + int2(0, 1)), W = At(i + int2(-1, 0)), N = At(i + int2(0, -1));
    if (i.x == 0) W.y = 0.0;
    if (i.y == 0) N.z = 0.0;
    float flow = FaceDepth(C, E, C.y) * C.y - FaceDepth(W, C, W.y) * W.y + FaceDepth(C, S, C.z) * C.z - FaceDepth(N, C, N.z) * N.z;
    float4 s = C;
    s.x = max(C.x - _Dt / _Dx * flow, 0.0);
    // Sand above the sea drinks what stands on it, 2 mm a second: without this a thin film ran down the beach for ever.
    s.x = max(s.x - 0.002 * _Dt * smoothstep(0.02, 0.3, C.w - SEA_LEVEL), 0.0);

#ifdef QW_WORLD
    // Where the great wave goes over from the solver's water to its own, see TsunamiCell.
    [branch] if (_QWTsunami > 0.0)
    {
        float2 at = CellPosition(i);
        float holds = TsunamiHolds(at);
        [branch] if (holds > 0.0) s.xyz = lerp(s.xyz, TsunamiCell(at, s.w).xyz, holds * holds);
    }
#endif
#ifdef QW_WORLD
    // A wave that breaks into a tunnel, see Tube.hlsl: carried as told until it falls in, then its white water runs on by itself.
    [branch] if (_QWSetWaves > 5.0)
    {
        float rise, u, b, holds = TubeHolds(CellPosition(i), rise, u, b);
        if (holds > 0.0)
        {
            float deep = max(SEA_LEVEL + rise - s.w, 0.0), f = holds * (1.0 - exp(-60.0 * _Dt));
            s.x = lerp(s.x, deep, f);
            s.yz = lerp(s.yz, _SwellHeading.xy * TUBE_PACE * saturate(TubeNow().rolls / 0.36) * rise / max(deep, 0.4), f * smoothstep(0.05, 0.4, deep));
        }
        s.yz *= exp(-_Dt * TubeSpends(CellPosition(i)));
    }
#endif
    // The rim follows the swell and swallows outgoing waves.
#ifdef QW_WORLD
    const float rim = RIM;
#else
    const float rim = 6.0;
#endif
    float2 p = CellPosition(i);
    float e = 0.5 * _Domain - max(abs(p.x), abs(p.y));
    [branch] if (e < rim)
    {
        float q = 1.0 - e / rim;
        float f = (1.0 - exp(-_Dt * 14.0 * q * q)) * smoothstep(0.1, 0.6, -C.w);
#ifdef QW_WORLD
        float4 told = SEA_AT_RIM(p);
        SeaSample w = (SeaSample)0;
        w.height = told.x;
        w.velocity = told.yz;
#else
        SeaSample w = SeaAt(p);
#endif
        s.x = lerp(s.x, max(w.height + SEA_LEVEL - s.w, 0.0), f);
        s.yz = lerp(s.yz, w.velocity, f);
    }
    // No wave stands 30 m deep: that is water that blew up, and it would stay.
    if (!(Finite(s.x) && Finite(s.y) && Finite(s.z)) || s.x > 30.0) s = float4(max(SEA_LEVEL - s.w, 0.0), 0, 0, s.w);
    return s;
}

#ifdef QW_WORLD
// White water heaves and tumbles: how much higher or lower than its mean, from about -1 to 1.
float Heaps(float2 p, float t)
{
    p += 0.45 * float2(sin(1.3 * p.y + 0.7 * t), sin(1.1 * p.x - 0.6 * t));
    return 0.6 * sin(2.7 * p.x + 0.9 * p.y + 1.7 * t) * sin(3.1 * p.y - 0.6 * p.x - 1.3 * t) + 0.4 * sin(6.1 * p.x - 2.3 * p.y - 2.9 * t) * sin(5.3 * p.y + 2.1 * p.x + 2.3 * t);
}
#endif

void SurfaceCell(int2 i, out float4 foamOut, out float4 surfOut)
{
    float4 C = At(i), E = At(i + int2(1, 0)), S = At(i + int2(0, 1)), W = At(i + int2(-1, 0)), N = At(i + int2(0, -1));
    float sand = SandAt(i);
#ifdef DRY_LAND
    // Dry sand with dry sand around it, a third of the map: nothing to work out.
    [branch] if (max(C.x, max(max(E.x, W.x), max(S.x, N.x))) <= DRY) { foamOut = 0.0; surfOut = float4(sand, -0.05, 0, 0); return; }
#endif
    float h = C.x, z = C.x + C.w;
    float2 vel = 0.5 * float2(W.y + C.y, N.z + C.z);
    float speed = length(vel);
    float4 wet = float4(E.x > DRY, W.x > DRY, S.x > DRY, N.x > DRY);
    float4 level = float4(E.x + E.w, W.x + W.w, S.x + S.w, N.x + N.w);
    float4 beside = lerp(z.xxxx, level, wet);
    float2 slope = float2(beside.x - beside.y, beside.z - beside.w) / (2.0 * _Dx);

    float height = z, depth = h;
    if (h <= DRY)
    {
        // The level next door carries on into dry cells, so the drawn waterline runs between cells.
        float count = dot(wet, 1.0);
        float around = count > 0.0 ? dot(wet, level) / count : sand;
        bool stone = C.w > sand + 0.001;
        depth = stone ? around - sand : min(around - sand, 0.0);
        depth = count > 0.0 ? depth : -0.05;
        height = sand + max(depth, 0.0);
        slope = 0.0;
    }

    float rise = -(FaceDepth(C, E, C.y) * C.y - FaceDepth(W, C, W.y) * W.y + FaceDepth(C, S, C.z) * C.z - FaceDepth(N, C, N.z) * N.z) / _Dx;
    float celerity = sqrt(G * max(h, 0.03));
    float breaking = smoothstep(0.10, 0.36, rise / celerity) * smoothstep(0.10, 0.34, length(slope)) * smoothstep(0.004, 0.03, h);
#ifdef QW_WORLD
    // The face of the great wave is water; only its lip and its foot are foam.
    float great = 0.0;
    if (_QWTsunami > 0.0)
    {
        float2 here = CellPosition(i);
        great = h > DRY ? TsunamiFoam(dot(here, _SwellHeading.xy), TsunamiAge()) : 0.0;
        breaking = max(0.12 * breaking, great);
    }
    float rolls, tubeU, tubeB, calms = TubeHolds(CellPosition(i), rolls, tubeU, tubeB);
    calms *= 1.0 - smoothstep(1.4, 1.8, tubeB); // the wall inside a tunnel is steep, but water
    breaking = max(breaking * (1.0 - calms), h > DRY && tubeB > 0.0 ? TubeFoam(tubeU, tubeB) : 0.0);
    // The solver's own wave, curling over: its water is drawn no higher than the wall of the tunnel, and foams where the lip comes down.
    float curlU, curlB, lid, curls = CurlOver(CellPosition(i), curlU, curlB, lid);
    [branch] if (curls > 0.0 && h > DRY)
    {
        float open_ = curls * smoothstep(-0.05, 0.3, curlB) * (1.0 - CURL_FALLS(curlB)) * smoothstep(-1.3, -0.8, curlU) * (1.0 - smoothstep(1.3, 1.9, curlU));
        float down = open_ * max(height - max(lid, C.w), 0.0);
        height -= down;
        depth -= down;
        slope *= 1.0 - open_;
        float calm_ = curls * smoothstep(-1.1, -0.6, curlB) * (1.0 - smoothstep(1.4, 1.8, curlB));
        calms = max(calms, calm_);
        breaking = max(breaking * (1.0 - calm_), curlB > 0.0 ? curls * max(TubeFoam(curlU, curlB), smoothstep(1.0, 1.3, curlB) * smoothstep(0.3, 0.8, curlU) * (1.0 - smoothstep(1.7, 2.3, curlU))) : 0.0); // what is thrown ahead of its foot as well
    }
#endif
    float into = max(max(W.y, 0.0) * smoothstep(0.02, 0.10, E.w - z), max(-C.y, 0.0) * smoothstep(0.02, 0.10, W.w - z))
               + max(max(N.z, 0.0) * smoothstep(0.02, 0.10, S.w - z), max(-C.z, 0.0) * smoothstep(0.02, 0.10, N.w - z));
    float slam = smoothstep(0.45, 1.6, into) * smoothstep(0.01, 0.05, h);
    float tip = (dot(1.0 - wet, 1.0) > 0.5 && h > DRY && rise > 0.0) ? smoothstep(0.25, 0.9, speed) : 0.0;

#ifdef QW_WORLD
    // Beside a post of the jetty, the only thing that stands so high out of the water, running water turns to foam.
    slam *= 1.0 - calms;
    tip *= 1.0 - calms;
    float4 tall = float4(E.w, W.w, S.w, N.w) - z;
    float post = max(max(tall.x, tall.y), max(tall.z, tall.w)) > 1.5 ? smoothstep(0.2, 1.0, speed) * smoothstep(0.02, 0.08, h) : 0.0;
#else
    float post = 0.0;
#endif

    float2 uv = (float2(i) + 0.5) / _N;
    float2 back = uv - vel * (1.0 + 0.12 * breaking) * _FrameDt / _Domain;
    float4 f = max(FoamAt(back), 0.0);
    float wetSand = FoamAt(uv).y;
#ifdef QW_WORLD
    // All of the flood runs fast: it would be one white sheet. The water has to show through, only the crest is white.
    float most = _QWTsunami > 0.0 ? 0.42 + 1.1 * great : 2.0;
    if (rolls > 0.05 && tubeB > 0.5) most = 0.3 + 1.0 * breaking; // white where the wave rolls, laced behind it
    if (_QWTsunami > 0.0) { slam *= 0.35; tip *= 0.6; f.x *= exp(-0.5 * _FrameDt); }
#else
    const float most = 2.0;
#endif
#ifdef QW_WORLD
    // Out where it is deep a crest does not whiten all along at once: that made one straight white line across the sea.
    float2 spot = CellPosition(i);
    breaking *= lerp(1.0, smoothstep(-0.15, 0.55, sin(0.52 * spot.x + 0.31 * spot.y + 1.3 * sin(0.23 * spot.y)) * sin(0.37 * spot.y - 0.19 * spot.x + 0.21 * SwellClock())), smoothstep(1.0, 1.6, h) * (1.0 - curls));
#endif
    f.x += (breaking * 6.0 + slam * 1.6 + tip * 0.9 + post * 2.5) * _FrameDt;
    f.z += smoothstep(0.35, 1.5, speed) * smoothstep(0.6, 0.03, h) * smoothstep(DRY, 0.01, h) * 1.1 * _FrameDt;
    float pace = lerp(2.2, 1.0, smoothstep(0.0, 0.05, h));
    f.x = min(f.x, max(most, 0.97 * FoamAt(back).x));
#ifdef QW_WORLD
    // Its border spreads and it goes in patches, or what a wave leaves behind ends as if cut out.
    [branch] if (f.x > 0.02 && _QWTsunami <= 0.0 && _QWSetQuality > -0.5)
    {
        const float wide = 3.5 / _N;
        float beside_ = 0.25 * (FoamAt(back + float2(wide, 0.0)).x + FoamAt(back - float2(wide, 0.0)).x + FoamAt(back + float2(0.0, wide)).x + FoamAt(back - float2(0.0, wide)).x);
        f.x = lerp(f.x, beside_, (1.0 - exp(-5.0 * _FrameDt)) * (1.0 - 0.8 * breaking));
        pace *= 1.35 + 0.95 * Heaps(0.62 * spot, 0.35 * SwellClock());
    }
#endif
    f.x = max(f.x * exp(-_FrameDt * pace * (0.11 + 0.45 * f.x)) - 0.012 * _FrameDt, 0.0);
#ifdef QW_WORLD
    // At once, as out at sea: the great wave comes in over the rim. Behind it no more than out there either, or the beach's square shows.
    if (_QWTsunami > 0.0 && TsunamiAge() > 0.0) f.x = min(f.x, lerp(1.6 * great, 2.0, smoothstep(-26.0, -8.0, TsunamiAhead(dot(CellPosition(i), _SwellHeading.xy), TsunamiAge()))));
    f.x = max(f.x, 1.6 * great);
#endif
    f.z = min(f.z, 1.0) * exp(-_FrameDt / lerp(1.2, 5.0, smoothstep(0.02, 0.5, h)));
#ifdef QW_WORLD
    // Dries in bites, one frame in eight: at 16 bits the small steps of every frame can get lost, and the sand would stay dark.
    float bite = frac(sin(dot(float2(i), float2(12.9898, 78.233)) + frac(_Time.y * 0.731) * 91.7) * 43758.5453) < 0.125 ? 8.0 * _FrameDt : 0.0;
    float dries = max(wetSand * exp(-bite / 22.0) - 0.004 * bite, 0.0);
    // Rain wets all but the sand under the bar's roof. Less than full: full means washed by the sea, which levels what was dug.
    if (length(CellPosition(i) - _Roof.xy) > _Roof.z) dries = lerp(dries, max(dries, 0.93), STORM * (1.0 - exp(-bite / 7.0)));
    f.y = h > DRY ? 1.0 : dries;
#else
    f.y = h > DRY ? 1.0 : wetSand * exp(-_FrameDt / 30.0);
#endif
    f.w = max(breaking, 0.8 * slam);

    // None at the rim: the far sea has no foam, and what gathered in the last cells stood there as a white line.
    float2 place = CellPosition(i);
    float inside = smoothstep(1.0, 6.0, 0.5 * _Domain - max(abs(place.x), abs(place.y)));
#ifdef QW_WORLD
    if (_QWTsunami > 0.0) inside = max(inside, saturate(2.0 * great)); // but the great wave's runs on across it
#endif
    f.xz = min(f.xz, float2(2.0, 1.0) * inside);
    f.w *= inside;

#ifdef QW_WORLD
    // The solver's front is a step two cells wide, and drawn like that it is a wall. Where it is white, it is rounded off and heaves: the higher the front, the more.
    [branch] if (_QWSetQuality > -0.5 && _QWTsunami <= 0.0 && h > 0.03 && calms < 0.99)
    {
    // The still water just ahead of it as well, or it keeps a wall below.
    const float aside_ = 3.5 / _N;
    float near_ = max(max(FoamAt(uv + float2(aside_, aside_)).x, FoamAt(uv - float2(aside_, aside_)).x), max(FoamAt(uv + float2(aside_, -aside_)).x, FoamAt(uv + float2(-aside_, aside_)).x));
    float heaves = smoothstep(0.4, 1.1, max(f.x, near_)) * (1.0 - calms) * smoothstep(0.03, 0.25, h) * inside;
    [branch] if (heaves > 0.0 && depth > 0.0)
    {
        // How high the front is; the higher, the further around it is rounded.
        const int2 cross_[4] = { int2(6, 0), int2(-6, 0), int2(0, 6), int2(0, -6) };
        const float2 ring[8] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1), float2(1.6, 1.6), float2(-1.6, 1.6), float2(1.6, -1.6), float2(-1.6, -1.6) };
        float sum = 2.0 * z, count = 2.0, low = z, top = z, squares = 0.0;
        float2 leans = 0.0;
        int k;
        [unroll] for (k = 0; k < 4; k++)
        {
            float4 c = At(i + cross_[k]);
            float there = c.x > DRY ? c.x + c.w : z;
            sum += there; count += 1.0; low = min(low, there); top = max(top, there);
            leans += (float2)cross_[k] * (there - z);
        }
        float reach = lerp(2.0, 7.0, smoothstep(0.35, 1.1, top - low));
        [unroll] for (k = 0; k < 8; k++)
        {
            int2 off_ = (int2)round(ring[k] * reach);
            float4 c = At(i + off_);
            float there = c.x > DRY ? c.x + c.w : z;
            sum += there; count += 1.0; low = min(low, there); top = max(top, there);
            leans += (float2)off_ * (there - z);
            squares += off_.x * off_.x;
        }
        float tall = saturate(top - low), t = SwellClock(), most_ = heaves * (0.015 + 0.2 * tall);
        float own = Heaps(place, t), change = heaves * 0.9 * (sum / count - z) + most_ * own;
        change = max(change, 0.02 - depth);
        height += change;
        depth += change;
        slope = lerp(slope, leans / ((72.0 + squares) * _Dx), 0.8 * heaves) + most_ * 4.0 * float2(Heaps(place + float2(0.25, 0.0), t) - own, Heaps(place + float2(0.0, 0.25), t) - own);
    }
    }
#endif
    foamOut = f;
    surfOut = float4(height, depth, slope);
}
#endif
