// The beach as drawn, shared by the standalone app and the Altspace world.
#include "QuestLook.hlsl"
#include "Swell.hlsl"

TEXTURE2D(_QWSurf);  // drawn height, signed depth, slope
TEXTURE2D(_QWFoam);  // foam, wet sand, turbidity, breaking
TEXTURE2D(_QWSand);  // sand height, slope, stone (above zero) or shadow (below)
TEXTURE2D(_DetailTex);  SAMPLER(sampler_DetailTex);
TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
#ifdef QW_WORLD
    #define _QWDomain 72.0
    #define _QWTime SwellClock()
#else
    float _QWDomain, _QWTime;
#endif

#if defined(QW_WORLD) && !defined(FAR_SEA)
#include "World/Touch.hlsl"
TEXTURE2D(_QWDig); // sand added or taken, firmness, slope

// Dug sand is finer than the water: lays the water's level over it. Returns sand added, slope x, z; changes height and depth.
float3 LayOver(float2 xz, inout float height, inout float depth, float4 base)
{
    float inside = DigInside(xz);
    UNITY_BRANCH
    if (inside <= 0.0) return 0.0;
    float4 dig = SAMPLE_TEXTURE2D_LOD(_QWDig, sampler_LinearClamp, DigUV(xz), 0) * inside;
    float fine = base.x + dig.x, coarse = height - max(depth, 0.0);
    // Cells far from water only say "dry": a hole there must not look filled.
    float laid = depth + (coarse - fine) * (1.0 - saturate(base.w * 2.0 - 1.0)) - 20.0 * max(-depth - 0.03, 0.0);
    depth = lerp(depth, laid, inside);
    height = lerp(height, fine + max(laid, 0.0), inside * (1.0 - saturate(base.w * 2.0 - 1.0)));
    return float3(dig.x, dig.zw);
}
#endif

#ifdef QW_WORLD
    // Fast: plain water, no light on the floor. Normal: light and weed on the floor. Fine: light in the water itself, glitter, everything rounded.
    #define SMOOTH_EDGE (_QWSetQuality > -0.5)
    #define SMOOTH_ALL (_QWSetQuality > 0.5)
#else
    #define SMOOTH_EDGE true
    #define SMOOTH_ALL false
#endif
// Rounded off between the water's cells (cubic, from four soft reads): plain soft reads show the 14 cm squares as steps along a front.
float4 Rounded(Texture2D map, float2 uv)
{
    const float n = 512.0;
    float2 p = uv * n - 0.5, i = floor(p), f = p - i, g = 1.0 - f;
    float2 w0 = g * g * g / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, w3 = f * f * f / 6.0, w2 = 1.0 - w0 - w1 - w3;
    float2 low = w0 + w1, high = w2 + w3, a = (i - 0.5 + w1 / low) / n, b = (i + 1.5 + w3 / high) / n;
    return low.y * (low.x * SAMPLE_TEXTURE2D_LOD(map, sampler_LinearClamp, a, 0) + high.x * SAMPLE_TEXTURE2D_LOD(map, sampler_LinearClamp, float2(b.x, a.y), 0))
         + high.y * (low.x * SAMPLE_TEXTURE2D_LOD(map, sampler_LinearClamp, float2(a.x, b.y), 0) + high.x * SAMPLE_TEXTURE2D_LOD(map, sampler_LinearClamp, b, 0));
}

// The Quest's graphics chip places every triangle twice: first by a cut-down copy of the vertex shader, to sort it into the tiles of the
// screen, then to draw it. With the table of the swell in here the two did not agree, and where a tile missed a triangle the sky showed
// through, cut off along the tile. So the world's water takes its height from textures alone: worked out once, for both.
#if defined(QW_WORLD) && defined(FAR_SEA)
#include "World/ReefConst.hlsl"
float _QWReefOn;
TEXTURE2D_FLOAT(_QWFar); // a texel for each point of the mesh: height, slope
struct Attributes { float3 pos : POSITION; float2 point_ : TEXCOORD0; float4 plain : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID }; // plain: place and point on days without a great wave
#elif defined(TUBE)
TEXTURE2D_FLOAT(_QWTube); // see the pass "Tube" in WaterWorld.shader
#define TUBE_WIDE 57
struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
#elif defined(QW_WORLD)
struct Attributes { float3 pos : POSITION; float4 upX : TEXCOORD0; float4 upZ : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID }; // see Wider
#else
struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
#endif
struct Varyings
{
    float4 cs : SV_POSITION;
    float3 ws : TEXCOORD0;
#ifdef FAR_SEA
    half2 slope : TEXCOORD1;
#elif defined(TUBE)
    half4 faces : TEXCOORD1; // the way it faces, and how white it is
    float3 skin : TEXCOORD3; // place on the water's skin
#else
    half steep : TEXCOORD1;
#endif
#if defined(QW_WORLD) && !defined(FAR_SEA)
    half4 haze : TEXCOORD4; // of the air: colour to add, and what is left; its points lie close enough for it
#endif
#ifdef QW_WORLD
    half under : TEXCOORD2; // 1 while the eyes are under water: then the floor is drawn and not the water over it
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

#ifdef QW_WORLD
#define LACE_DRIFTS (_QWTsunami > 0.0 ? 0.03h : 0.15h) // the flood is rough: more would smear it
#else
#define LACE_DRIFTS 0.15h
#endif

// A wave never closes over the eyes: near them the water is pressed down to a hollow just below. The sea is one layer
// with nothing under it, so from below there would only be wrong colours. Both eyes use the point between them.
float BelowEyes(float3 p, float depth)
{
    float3 eye = MiddleEye();
    // Out at sea the points lie far apart, an eighth of the way to the middle: the hollow must reach the next ones, or a triangle between them
    // still closes over the eyes. The near sea does as the far one, so that they meet at the seam.
    float out_ = max(abs(eye.x), abs(eye.z)), rim = 0.5 * _QWDomain;
    float apart = 0.17 * out_ * smoothstep(rim - 1.0, rim + 0.5, out_);
    float rises = 0.4;
    #ifdef QW_WORLD
    float age = TsunamiAge();
    if (age > 0.0)
    {
        // As steep as the great wave while that comes: or it lay down before whoever stood in front of it.
        float comes = smoothstep(-9.0, 1.0, TsunamiAhead(dot(eye.xz, _SwellHeading.xy), age));
        rises = lerp(0.4, 1.8, comes);
        apart *= 1.0 - 0.6 * comes;
        depth *= 10.0;
    }
    #endif
    float top = eye.y - 0.25 + rises * max(length(p.xz - eye.xz) - apart, 0.0);
    return p.y - clamp(p.y - top, 0.0, max(depth, 0.0));
}

#if defined(QW_WORLD) && !defined(FAR_SEA)
// The fine square of sand that goes along with the player (FinePatch() in WorldTools.cs; its points have y = 1). It moves in steps of half a
// metre, so its points always fall on the same places of the beach, and its rim on points of the mesh below, to the last bit: no gaps.
// Returns its middle, and whether it is there.
#define PATCH_HALF 3.0
#ifndef LOD_PIXELS
#define LOD_PIXELS 100.0
#endif
float3 FinePatch()
{
    float2 off = MiddleEye().xz - DIG_CENTRE, away = abs(off);
    float2 at = DIG_CENTRE + clamp(round(off * 2.0) * 0.5, -7.0, 7.0);
    return float3(at, _QWFinePatch > 0.5 && max(away.x, away.y) < 0.5 * DIG_SIDE + PATCH_HALF ? 1.0 : 0.0);
}
// The Quest pays for whole blocks of pixels along the edge of each triangle: twelve metres off, where the triangles of the beach were two pixels
// high, half the time went there. So the further from the eyes, the more of its points move onto their neighbours: first every second one, then
// three of four, then seven of eight. What lies between them has no area and costs nothing; as each point knows its place by itself, there are no gaps.
// up: the places of those neighbours, and how far apart the points are here.
float Wider(float own, float4 up, float want)
{
    float3 goes = smoothstep(float3(1.3, 2.6, 5.2), float3(2.0, 4.0, 8.0), want / max(up.w, 0.01));
    return lerp(lerp(lerp(own, up.x, goes.x), up.y, goes.y), up.z, goes.z);
}
TEXTURE2D(_QWSmooth); // see the pass "Smooth" in WaterWorld.shader
float2 WiderPlace(float2 xz, float4 upX, float4 upZ, out float apart)
{
    float3 eye = MiddleEye();
    float2 off = xz - eye.xz;
    float want = dot(off, off) / (LOD_PIXELS * max(abs(eye.y - SEA_LEVEL), 1.2)); // metres of water that look about ten pixels high
    if (_QWSetQuality < -0.5) want = max(2.0 * want, 0.25);
    apart = max(want, upZ.w);
    return float2(Wider(xz.x, upX, want), Wider(xz.y, upZ, want));
}
#endif

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p = v.pos;
#if defined(TUBE)
    float4 at = LOAD_TEXTURE2D_LOD(_QWTube, int2(p.xy + 0.5), 0), faces = LOAD_TEXTURE2D_LOD(_QWTube, int2(p.x + TUBE_WIDE + 0.5, p.y + 0.5), 0);
    if (at.w < -0.5 || UnderWater() > 0.0) return o; // no wave: all its triangles without area
    p = at.xyz;
    float lies = floor(at.w / 4.0); // with how white it is, see LIES in Tube.hlsl
    o.faces = half4(faces.xyz, at.w - 4.0 * lies);
    float2 way = _SwellHeading.xy;
    o.skin.z = lies / 63.0;
    o.skin.xy = way * faces.w + float2(way.y, -way.x) * dot(p.xz, float2(way.y, -way.x));
#elif defined(FAR_SEA) && defined(QW_WORLD)
    // Beyond 160 m the sea is drawn flat: there most rings lie on others, but for the great wave, which needs them all.
    if (_QWTsunami <= 0.0) { p.xz = v.plain.xy; v.point_ = v.plain.zw; }
    float4 swell = LOAD_TEXTURE2D_LOD(_QWFar, int2(v.point_ + 0.5), 0);
    float hangs = p.y;
    p.y += swell.x;
    o.slope = half2(swell.yz);
    o.under = UnderWater() > 0.0 ? 1.0h : 0.0h;
    if (o.under > 0.5h)
    {
        // Goes on from the beach's own floor at the seam, and down from there.
        float2 rim = clamp(p.xz / _QWDomain + 0.5, 0.5 / 512.0, 1.0 - 0.5 / 512.0);
        p.y = lerp(SAMPLE_TEXTURE2D_LOD(_QWSand, sampler_LinearClamp, rim, 0).x + hangs, -4.7, smoothstep(36.0, 80.0, max(abs(p.x), abs(p.z)))); // p.y: the apron
        // The reef has a floor of its own, deeper than this one. Only while it is there: a graph puts it away else.
        if (_QWReefOn > 0.5 && length(p.xz - REEF_AT) < REEF_WIDE - 1.0) p.y = -14.0;
    }
    else { p.y = BelowEyes(p, 2.0); o.under = -half(swell.w); } // below nothing: foam, on the great wave alone
#elif defined(FAR_SEA)
    float away = max(max(abs(p.x), abs(p.z)) - 0.5 * _QWDomain, 0.0);
    float keep = exp(-away / 220.0);
    SeaSample s = SeaAt(p.xz);
    p.y += s.height * keep + SEA_LEVEL;
    o.slope = s.slope * keep;
    p.y = BelowEyes(p, 2.0);
#else
    #ifdef QW_WORLD
    float3 patch_ = FinePatch();
    bool fine = p.y > 0.5;
    float2 aside = abs(p.xz - patch_.xy);
    // Either the fine points or those they stand in for. A triangle with a corner at zero, w too, has no area: it is not drawn.
    if (fine ? patch_.z < 0.5 : patch_.z > 0.5 && max(aside.x, aside.y) < PATCH_HALF - 0.06) return o;
    if (fine) p = float3(p.x + patch_.x, 0.0, p.z + patch_.y);
    float apart = 0.0;
    if (!fine) p.xz = WiderPlace(p.xz, v.upX, v.upZ, apart);
    #endif
    float2 at = p.xz / _QWDomain + 0.5;
    float4 drawn;
    UNITY_BRANCH
    if (SMOOTH_EDGE) drawn = Rounded(_QWSurf, at);
    else drawn = SAMPLE_TEXTURE2D_LOD(_QWSurf, sampler_LinearClamp, at, 0);
    o.steep = half(smoothstep(0.2, 0.6, length(drawn.zw)));
    #ifdef QW_WORLD
    apart = smoothstep(0.3, 0.75, apart) * (1.0 - smoothstep(31.0, 33.5, max(abs(p.x), abs(p.z)))) * smoothstep(0.02, 0.15, drawn.y);
    UNITY_BRANCH
    if (apart > 0.0 && _QWTsunami <= 0.0)
    {
        float2 even = SAMPLE_TEXTURE2D_LOD(_QWSmooth, sampler_LinearClamp, at, 0).xy;
        float more = apart * smoothstep(0.2, 0.7, even.y) * (even.x / max(even.y, 0.05) - drawn.x);
        more = max(more, 0.02 - drawn.y);
        drawn.xy += more;
    }
    float4 sands = SAMPLE_TEXTURE2D_LOD(_QWSand, sampler_LinearClamp, at, 0);
    LayOver(p.xz, drawn.x, drawn.y, sands);
    #endif
    #ifdef QW_WORLD
    // Below the rim hangs an apron (y = -1): whoever swims out there looks at the seam from the other side.
    float apron = p.y * (_QWTsunami > 0.0 ? 9.0 : 1.0); // the great wave is steep there
    p.y = drawn.x;
    p.y = BelowEyes(p, drawn.y) + apron;
    o.under = UnderWater() > 0.0 ? 1.0h : 0.0h;
    // At the rim the water is as deep as the open sea's is drawn, not as it is: there the ground itself.
    if (o.under > 0.5h) { p.y = lerp(drawn.x - max(drawn.y, 0.0), sands.x, smoothstep(32.0, 33.5, max(abs(p.x), abs(p.z)))) + min(apron, 0.0) * 0.1; p = UnderRoof(p); }
    #else
    p.y = drawn.x;
    p.y = BelowEyes(p, drawn.y);
    #endif
#endif
    o.ws = p;
#if defined(QW_WORLD) && !defined(FAR_SEA)
    o.haze = HazeOver(p - GetCameraPositionWS());
#endif
    o.cs = TransformWorldToHClip(p);
    return o;
}

// The Quest's graphics chip keeps a coarse depth buffer (LRZ) of blocks of pixels, to turn away early what is hidden. Moving water filled it
// wrongly: the sea and the sky above its edge were turned away, in blocks that stayed in the camera's plain blue, with thin lines of sky
// along them. It never shows on a PC. So neither water may fill it, and the far sea, which writes its own depth, does not ask it either.
half4 Frag(Varyings i
#if defined(QW_WORLD) && defined(FAR_SEA)
    , out float ownDepth : SV_Depth
#endif
    ) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#ifdef QW_WORLD
    clip(i.ws.y + 1000.0); // never drops anything, but a shader that could does not fill it
    #ifdef FAR_SEA
    ownDepth = i.cs.z;
    #endif
#endif
    float3 fromEye = i.ws - GetCameraPositionWS();
    float dist = length(fromEye);
    half3 V = half3(-fromEye / dist);
    float2 xz = i.ws.xz;

    // How coarse a texel may be here, once for all reads: so they may stand in branches, and what nobody sees is not read. Over long blocks of
    // pixels the Quest's own way takes two reads for one; a little too sharp instead does as well.
#ifdef TUBE
    float2 skin = i.skin.xy;
#else
    #define skin xz
#endif
    float2 stepX = ddx(skin), stepY = ddy(skin);
    float texels = log2(max(sqrt(max(dot(stepX, stepX), dot(stepY, stepY))) * 512.0, 1e-6)) - 0.7;
#if defined(QW_WORLD) && !defined(TUBE) && !defined(FAR_SEA)
    float3 wholeX = ddx(i.ws), wholeY = ddy(i.ws); // the same along the face of a wave
    float texelsWhole = log2(max(sqrt(max(dot(wholeX, wholeX), dot(wholeY, wholeY))) * 512.0, 1e-6)) - 0.7;
#endif
    #define READ(map, uv, scale) SAMPLE_TEXTURE2D_LOD(map, sampler##map, uv, texels + log2(scale))

    #ifdef QW_WORLD
    UNITY_BRANCH
    if (i.under > 0.5h)
    {
        // The floor, with the light that the waves gather on it.
        half3 ground_ = READ(_PatternTex, xz * 0.47, 0.47).xyz;
        half3 wide = READ(_PatternTex, xz * 0.043, 0.043).xyz;
        half net = READ(_DetailTex, xz * 0.22 + (wide.xy - 0.5h) * 0.1 + _QWTime * (47.0 / 3600.0), 0.22).z;
        net *= READ(_DetailTex, xz.yx * 0.17 - _QWTime * (33.0 / 3600.0), 0.17).z + 0.35h;
        half3 c = half3(0.30, 0.27, 0.20) * (0.72h + 0.42h * ground_.y + 0.3h * (ground_.z - 0.5h));
        c *= 1.0h - 0.6h * smoothstep(0.5h, 0.72h, wide.x * 0.6h + wide.y * 0.4h + 0.12h * (ground_.x - 0.5h)) * half(smoothstep(-0.5, -1.2, i.ws.y));
        c *= SKY_AMBIENT + SUN_COLOR * (0.25h + 1.7h * net);
        return half4(Tone(UnderFog(c, fromEye)), 1.0h);
    }
    #endif


#ifdef TUBE
    float4 base = SAMPLE_TEXTURE2D(_QWSand, sampler_LinearClamp, xz / _QWDomain + 0.5);
    half depth = half(max(i.ws.y - base.x, 0.1));
    half2 slope = 0.0h, sandSlope = 0.0h;
    // Where it lies flat it carries the foam of the water around it: so its rim does not show.
    half within = half(step(max(abs(xz.x), abs(xz.y)), 35.9));
    half around = SAMPLE_TEXTURE2D_LOD(_QWFoam, sampler_LinearClamp, xz / _QWDomain + 0.5, 0).x * within;
    // How far it stands clear of the water that it goes over into: there it must have that water's colour.
    float4 below = SAMPLE_TEXTURE2D_LOD(_QWSurf, sampler_LinearClamp, xz / _QWDomain + 0.5, 0);
    half clears = lerp(1.0h - half(i.skin.z), half(smoothstep(0.02, 0.6, i.ws.y - below.x)), _QWTsunami > 0.0 ? 0.0h : within); // the great wave stands over its own lip: a jagged border
    // Its ripples are laid along the wave, up the wall and over. Where it lies on the sea it must have the sea's own, or its rim shows as a seam.
    half owns = max(clears, saturate(2.0h - 2.2h * i.faces.y));
    half ragged = _QWTsunami > 0.0 ? 1.0h : 0.12h + 0.88h * smoothstep(0.0h, 0.5h, clears); // its white thins out to lace where it meets the water: no line along its foot
    half foam = max(max(i.faces.w, 0.0h) * ragged, around * max(smoothstep(0.55h, 0.9h, i.faces.y), 1.0h - ragged)), wet = 1.0h, turbid = 0.0h, grain = 0.5h, contact = 0.0h, lit = 1.0h;
    half veins = 0.5h;
    UNITY_BRANCH
    if (_QWTsunami > 0.0)
    {
        // The great wave's lip: water drawn out in threads by the throw.
        float2 way_ = _SwellHeading.xy;
        veins = READ(_PatternTex, float2(dot(skin, float2(way_.y, -way_.x)) * 0.17, dot(skin, way_) * 0.028), 0.17).x;
        foam += 0.55h * smoothstep(0.5h, 0.85h, veins) * (0.35h + foam);
    }
#elif defined(FAR_SEA)
    half depth = 2.2h + half(SEA_LEVEL);
    half2 slope = i.slope;
    #ifdef QW_WORLD
    half foam = 1.6h * max(-i.under, 0.0h);
    #else
    half foam = 0.0h;
    #endif
    half wet = 1.0h, turbid = 0.0h;
    half2 sandSlope = 0.0h;
    half grain = 0.5h, contact = 0.0h, lit = 1.0h;
    half drop = 1.0h;
#else
    float2 uv = xz / _QWDomain + 0.5;
    float4 base = SAMPLE_TEXTURE2D(_QWSand, sampler_LinearClamp, uv);
    // The water's cells are 14 cm wide and show as steps along the waterline: shift the lookup by a
    // fixed noise, so the edge wanders like a real one. Costs one texture read, no overdraw.
    half3 ragged = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, xz * 0.19).xyz;
    half grain = ragged.x;
    uv += (float2)(ragged.yz - 0.5h) * (0.26 / _QWDomain) * smoothstep(-0.45, -0.1, base.x) * (1.0h - i.steep); // only where waves run out, and not on a front: there it tore the edge to dots
    float4 surf = SAMPLE_TEXTURE2D_LOD(_QWSurf, sampler_LinearClamp, uv, 0);
    half4 state = half4(SAMPLE_TEXTURE2D_LOD(_QWFoam, sampler_LinearClamp, uv, 0));
    UNITY_BRANCH
    if (SMOOTH_ALL)
    {
        surf = Rounded(_QWSurf, uv);
        state = half4(Rounded(_QWFoam, uv));
    }
    else if (SMOOTH_EDGE && surf.y > -0.06 && surf.y < 0.3) // only beside a waterline, so that open water and dry sand cost nothing more
        surf = lerp(Rounded(_QWSurf, uv), surf, smoothstep(0.2, 0.3, surf.y));
    half foam = state.x, wet = state.y, turbid = state.z;
    half2 sandSlope = half2(base.yz);
    half contact = 0.0h, lit = 1.0h;
    #ifdef QW_WORLD
    lit = half(1.0 - 0.85 * saturate(-base.w)); // baked: shadow of palms and bar
    contact = half(saturate(base.w * 2.0)); // baked: close to a stone
    wet = max(wet, 0.7h * contact);
    float3 dug = LayOver(xz, surf.x, surf.y, base);
    sandSlope += half2(dug.yz);
    wet = max(wet, half(0.65 * smoothstep(0.02, 0.15, -dug.x))); // damp below the surface
    #endif
    half depth = half(surf.y);
    half2 slope = half2(surf.zw);
#endif
#ifndef FAR_SEA
    half drop = half(smoothstep(0.3, 0.88, -base.x)); // of the ground, not of the water: else the floor would heave with each wave
#endif
    half deep = max(depth, 0.0h);
    // The ground players walk on lies under a metre down. The floor one sees falls away further: 4 m off the beach, 8 m in the open sea.
    // Each eye looks it up for itself, so in a headset it does lie that deep.
    float sunk = deep + drop * (3.2 + 4.0 * smoothstep(17.0, 36.0, length(xz))) * smoothstep(0.0h, 0.3h, deep);
    // Thin water fades into the wet sand instead of ending in a line.
    // On a steep front that is less than a pixel: then over a pixel and a half.
    half cover = smoothstep(0.0h, 0.03h + min(1.5h * fwidth(depth), 0.12h), depth - 0.008h * grain);

    half tall = 0.0h; // on the face of the great wave
#if defined(QW_WORLD) && !defined(TUBE)
    UNITY_BRANCH
    if (_QWTsunami > 0.0)
    {
        // Told for each pixel, by the same formula near and far: between the far sea's points its white came and went, and the solver's covered
        // its whole face. It is a wall of clear water, white where its lip comes off and where its foot rolls the sea up before it.
        float2 way = _SwellHeading.xy;
        float age = TsunamiAge(), along = dot(xz, way), across = dot(xz, float2(way.y, -way.x)), ahead = TsunamiAhead(along, age), u = TsunamiAt(along, ahead);
        UNITY_BRANCH
        if (age > 0.0 && u > -3.6 && u < 3.2)
        {
            float crest = along - ahead;
            half at_ = half(u), told = smoothstep(-3.6h, -2.4h, at_) * (1.0h - smoothstep(2.8h, 3.2h, at_)), grown = half(smoothstep(2.0, 12.0, age)), comes = half(smoothstep(-170.0, -60.0, crest));
            #ifdef FAR_SEA
            slope = lerp(slope, half2(way * (TsunamiRise(along + 0.5, age) - TsunamiRise(along - 0.5, age))), told);
            #endif
            half rise = half(TsunamiCrest(along, ahead));
            tall = grown * rise * smoothstep(-0.25h, 0.35h, at_);
            half3 lumps = READ(_PatternTex, float2(across, along - 0.6 * crest) * 0.031, 0.031).xyz - 0.5h;
            half streaks = READ(_PatternTex, float2(across * 0.17, along * 0.028), 0.17).x;
            // Its foot: always there once it has come up, and climbing as the ground does; on the beach it is all that is left of the wave.
            half climbs = lerp(lerp(2.35h, 1.45h, comes), 0.8h, half(smoothstep(-22.0, 12.0, crest)));
            half rolls = smoothstep(0.0h, 0.35h, comes) * smoothstep(climbs - 0.2h, climbs + 0.3h, at_ + 0.9h * lumps.y + 0.45h * (streaks - 0.5h)) * (1.0h - smoothstep(2.55h, 2.9h, at_ + 0.6h * lumps.z));
            half falls = smoothstep(0.42h, 0.05h, at_ + 0.7h * lumps.z + 0.4h * (streaks - 0.5h)) * smoothstep(-0.5h, -0.1h, at_);
            half back = at_ < 0.0h ? 0.62h * exp(0.9h * at_) : 0.0h;
            half drawn = 0.42h * tall * smoothstep(0.55h, 0.85h, streaks);
            turbid *= 1.0h - told;
            foam = lerp(foam, grown * max(max(1.15h * rolls, 0.95h * falls), max(back, drawn)), told);
        }
    }
#endif
    // Dry sand needs nothing of the water, and deep water nothing of its floor.
    bool water_ = depth > -0.005h || foam > 0.05h;
    float up = max(V.y, 0.0h);
    half path = half(sunk) * (1.0h + 1.0h / (half(up) + 0.35h));
    half3 through = saturate(exp(-path * half(SEA_MURK) * half3(0.62, 0.135, 0.10)) * 1.03h - 0.03h);
    bool floor_ = cover < 1.0h || through.z > 0.0h;

    // Sand, looked up where the bent ray meets the bottom.
    float2 lean = (float2)V.xz * (0.75 / sqrt(0.4375 + 0.5625 * up * up)); // sideways for each metre down, as water bends it
    float2 bent = xz - lean * sunk;
    half3 pattern = 0.5h, sandN = half3(0.0, 1.0, 0.0), sandLit = 0.0h;
    UNITY_BRANCH
    if (floor_)
    {
        pattern = READ(_PatternTex, bent * 0.47, 0.47).xyz;
        half3 sand = half3(0.60, 0.47, 0.32) * (0.72h + 0.42h * pattern.y + 0.22h * (pattern.z - 0.5h));
        sand = lerp(sand, sand * (0.27h + 0.38h * sand), saturate(wet)); // wet: darker and richer
        sand *= 1.0h - 0.5h * contact * contact;
        #if defined(QW_WORLD) && !defined(FAR_SEA) && !defined(TUBE)
        // Dry sand close by: ripples that the wind left, in patches; where someone dug or walked they are gone.
        UNITY_BRANCH
        if (dist < 7.8)
        {
            half blown = half(saturate(1.25 - dist * 0.16) * saturate(1.0 - 30.0 * abs(dug.x))) * saturate(1.0h - 2.5h * wet) * smoothstep(0.42h, 0.62h, ragged.z);
            half crest_ = half(sin(dot(xz, float2(21.0, 47.0)) + 7.0 * (pattern.y - 0.5) + 9.0 * (ragged.y - 0.5)));
            sandSlope += half2(0.41, 0.91) * (0.20h * blown * crest_);
            sand *= 1.0h + 0.05h * blown * crest_;
        }
        #endif
        sandN = normalize(half3(-sandSlope.x - 0.25h * (pattern.y - 0.5h), 1.0h, -sandSlope.y - 0.25h * (pattern.z - 0.5h)));
        sandLit = sand * (SUN_COLOR * lit * saturate(dot(sandN, SUN_DIR)) + SKY_AMBIENT);
        #if defined(QW_WORLD) && !defined(FAR_SEA)
        UNITY_BRANCH
        if (NIGHT > 0.02) sandLit += sand * FireLight(i.ws, sandN);
        #endif
    }

    half3 water = 0.0h, foamLit = 0.0h, ground = 0.0h;
    half white = 0.0h;

    UNITY_BRANCH
    if (water_)
    {
        half2 r1 = READ(_DetailTex, skin * 0.31 + _QWTime * float2(76.0 / 3600.0, 122.0 / 3600.0), 0.31).xy * 2.0h - 1.0h;
        half2 r2 = r1.yx * half2(-0.7h, 0.7h);
        UNITY_BRANCH
        if (SMOOTH_EDGE) r2 = READ(_DetailTex, skin.yx * 0.083 + _QWTime * float2(-40.0 / 3600.0, 58.0 / 3600.0), 0.083).xy * 2.0h - 1.0h;
#ifdef TUBE
        r1 = lerp(READ(_DetailTex, xz * 0.31 + _QWTime * float2(76.0 / 3600.0, 122.0 / 3600.0), 0.31).xy * 2.0h - 1.0h, r1, owns);
        if (SMOOTH_EDGE) r2 = lerp(READ(_DetailTex, xz.yx * 0.083 + _QWTime * float2(-40.0 / 3600.0, 58.0 / 3600.0), 0.083).xy * 2.0h - 1.0h, r2, owns);
        else r2 = r1.yx * half2(-0.7h, 0.7h);
#endif
        half ripple = 0.16h * smoothstep(0.0h, 0.35h, deep) * half(SEA_WIND);
        half2 s = slope + (r1 * 0.6h + r2) * ripple;
        half caustic = 0.3h, weed = 0.0h, shafts = 0.0h, glitter = 0.0h;
        UNITY_BRANCH
        if (SMOOTH_EDGE && floor_)
        {
            caustic = READ(_DetailTex, bent * 0.22 + s * 0.2 + _QWTime * (47.0 / 3600.0), 0.22).z;
            // Dark beds of weed and stone: something down there for the eyes to hold on to.
            half2 beds = READ(_PatternTex, bent * 0.043 + s * 0.02, 0.043).xy;
            weed = smoothstep(0.5h, 0.72h, beds.x * 0.6h + beds.y * 0.4h + 0.12h * (pattern.x - 0.5h)) * drop;
        }
        UNITY_BRANCH
        if (SMOOTH_ALL)
        {
            // The same light again at two heights on its way down, so the water between has a body.
            shafts = READ(_DetailTex, (xz - lean * (sunk * 0.3)) * 0.13 + s * 0.1 - _QWTime * (21.0 / 3600.0), 0.13).z;
            shafts += READ(_DetailTex, (xz - lean * (sunk * 0.6)).yx * 0.17 + s * 0.1 + _QWTime * (33.0 / 3600.0), 0.17).z;
            half2 r3 = READ(_DetailTex, skin * 1.3 - _QWTime * float2(190.0 / 3600.0, 110.0 / 3600.0), 1.3).xy * 2.0h - 1.0h;
#ifdef TUBE
            r3 = lerp(READ(_DetailTex, xz * 1.3 - _QWTime * float2(190.0 / 3600.0, 110.0 / 3600.0), 1.3).xy * 2.0h - 1.0h, r3, owns);
#endif
            glitter = saturate(1.0h - half(dist) * 0.03h);
            s += r3 * ripple * 0.45h * glitter;
        }
#ifdef TUBE
        // In plain steps and at full precision: folded into one line the compiler for Windows made stripes of it.
        float own = max(owns, 1.0 - within); // out at sea its points have the slope of the water already
        float3 out_ = normalize(float3(-below.z, 1.0, -below.w) * (1.0 - own) + float3(i.faces.xyz) * own);
        float3 right = float3(_SwellHeading.y, 0.0, -_SwellHeading.x);
        float2 tilt = float2(dot(float2(s), _SwellHeading.xy), dot(float2(s), right.xz));
        half3 N = half3(normalize(out_ - tilt.x * cross(right, out_) - tilt.y * right));
#else
        half3 N = normalize(half3(-s.x, 1.0h, -s.y));
#endif
        // A ripple tilted away from the eye cannot be seen; left as it is, it mirrors the dark sky overhead in full.
        N = normalize(N + V * max(0.08h - dot(N, V), 0.0h));
        half NV = saturate(dot(N, V));
        half inv = 1.0h - NV;
        half fresnel = 0.02h + 0.98h * inv * inv * inv * inv * inv;
        half3 R = reflect(-V, N);
        R.y = abs(R.y);

        half3 floorLit = sandLit * (0.75h + 1.1h * caustic * smoothstep(0.03h, 0.3h, deep) * exp(-0.6h * deep));
        floorLit *= 1.0h - half3(0.82, 0.66, 0.74) * weed;
        // Turquoise where it is shallow, dark blue over the deep.
        half gone = 1.0h - exp(-0.3h * half(sunk));
        half3 body = lerp(lerp(half3(0.02, 0.23, 0.25), half3(0.004, 0.066, 0.145), gone), half3(0.33, 0.29, 0.20), 0.6h * turbid) * WEATHER_TINT;
        body *= 1.0h + 0.55h * (shafts * 0.8h - 0.4h) * smoothstep(0.3h, 1.5h, half(sunk)) * glitter;
#ifdef TUBE
        // Daylight comes through the wall where it is thin, and most of all up in the lip.
        half high = half(saturate((i.ws.y - SEA_LEVEL) * 0.42)) * clears, stands = half(1.0 - abs(out_.y));
        UNITY_BRANCH
        if (_QWTsunami > 0.0) body *= 0.45h + 1.1h * half(saturate(dot(out_, float3(_SwellHeading.x, 0.0, _SwellHeading.y)) * 0.5 + 0.5)) * (0.5h + veins); // the hollow under the lip
        body += half3(0.03, 0.42, 0.38) * (_QWTsunami > 0.0 ? 0.4h : 1.0h) * (high * (0.3h + 0.7h * stands)) * (0.82h + 0.22h * caustic) * WEATHER_TINT;
        through *= 1.0h - 0.9h * high;
#else
        body += half3(0.012, 0.33, 0.28) * (tall * (0.25h + 0.85h * tall)) * (0.7h + 0.5h * caustic) * WEATHER_TINT; // thin at the top: there the light comes through
        through *= 1.0h - 0.9h * tall;
#endif
        water = lerp(body, floorLit, through);
        // Full precision: so narrow a lobe shows steps in 16 bits.
        float lobe = saturate(dot(normalize(float3(R)), normalize(float3(SUN_DIR))));
        half sun = half(pow(lobe, 900.0));
        water = lerp(water, SkyColor(R), fresnel) + SUN_COLOR * 1.6h * sun;

        // Foam: density decides how far the lace closes.
#ifndef FAR_SEA
        // A lip of foam rides on the very edge of the water.
        foam += 0.38h * smoothstep(-0.004h, 0.006h, depth) * (1.0h - smoothstep(0.012h, 0.045h, depth)) * smoothstep(0.9h, 1.0h, wet);
#endif
        UNITY_BRANCH
        if (foam > 0.05h)
        {
            half steep = smoothstep(0.25h, 0.8h, length(slope)), calmer = 1.0h - 0.75h * steep;
            // On the face of a breaker it is laid along the face, not on from above, which drew it out into streaks.
            float2 laid_ = skin;
            float coarse_ = texels;
#if defined(QW_WORLD) && !defined(TUBE) && !defined(FAR_SEA)
            half stands_ = smoothstep(0.55h, 1.1h, length(slope));
            laid_ += (float2)slope * (stands_ / max(length((float2)slope), 0.01)) * (i.ws.y - SEA_LEVEL);
            coarse_ = lerp(texels, texelsWhole, (float)stands_);
#endif
            half lace = SAMPLE_TEXTURE2D_LOD(_PatternTex, sampler_PatternTex, laid_ * 0.62 + s * (LACE_DRIFTS * (1.0h - steep)) + (r1 + r2) * 0.07, coarse_ + log2(0.62)).x;
#ifdef TUBE
            lace = lerp(READ(_PatternTex, xz * 0.62 + s * 0.15 + (r1 + r2) * 0.07, 0.62).x, lace, owns);
#endif
            half blur = 0.17h * half(saturate(exp2(texels + 0.7) * 0.62)); // as far as it changes from pixel to pixel
            half open = 1.0h - min(foam * 0.95h, 0.9h); // even thick foam keeps its bubbles
#ifdef QW_WORLD
            steep *= 0.45h;
#endif
            lace = lerp(lace, 0.55h, 0.8h * steep);
            white = smoothstep(open - 0.2h * steep - blur, open + 0.28h + 0.3h * steep + blur, lace) * smoothstep(0.05h, 0.35h, foam);
            // It lies in heaps: lit on the side to the sun, and dark between them.
            half3 heaps = normalize(N + half3(r1.x + r2.x, 0.0h, r1.y + r2.y) * 0.9h * calmer); // the ripples are streaks on a steep face
            foamLit = half3(0.90, 0.92, 0.92) * (0.42h + 0.52h * lace + 0.2h * pattern.y) * (SUN_COLOR * 0.5h * saturate(dot(heaps, SUN_DIR) * 0.85h + 0.3h) + SKY_AMBIENT); // some light comes through from behind
#ifdef QW_WORLD
            // Thick foam is lumps upon lumps: round ones, bright towards the sun, dark in the folds.
            half thick = smoothstep(0.7h, 1.3h, foam);
            UNITY_BRANCH
            if (SMOOTH_EDGE && thick > 0.0h)
            {
                float2 at_ = laid_ * 0.27 + (r1 + r2) * 0.03;
                float soft = max(coarse_ + log2(0.27), 3.8);
                half fold = SAMPLE_TEXTURE2D_LOD(_PatternTex, sampler_PatternTex, at_, soft).x, fold2 = SAMPLE_TEXTURE2D_LOD(_PatternTex, sampler_PatternTex, at_ + float2(0.018, -0.024), soft).x;
                foamLit *= lerp(1.0h, clamp(1.0h - 0.45h * (fold - 0.45h) + 1.0h * (fold2 - fold), 0.74h, 1.16h), thick);
            }
#endif
        }
#ifdef QW_WORLD
        // The party (WorldParty.cs): the sea glows where it is stirred, in slow bands of colour.
        UNITY_BRANCH
        if (_QWParty > 0.0)
        {
            half3 hue = half3(0.12, 0.62, 0.75) + half3(0.48, 0.40, 0.25) * half3(sin(float3(0.0, 2.1, 4.2) + dot(xz, float2(0.07, 0.10)) + _QWTime * (6.2831853 * 300.0 / 3600.0)));
            half stirred = smoothstep(0.35h, 1.0h, abs(r1.x + r2.y) + 1.6h * length(slope));
            hue *= half(_QWParty);
            water += hue * (0.05h + 0.42h * stirred);
            foamLit = foamLit * (0.5h + 0.5h * hue) + hue * (0.10h + 1.5h * foamLit.y); // the lace stays to be seen
        }
#endif
    }

    // Wet sand keeps a thin film of sky.
    UNITY_BRANCH
    if (cover < 1.0h) // not where water hides it
    {
        half filmInv = 1.0h - saturate(dot(sandN, V));
        half shine = saturate(wet * 1.4h - 0.5h) * (1.0h - 0.5h * contact);
        shine *= saturate(sandN.y * 1.6h - 0.3h); // water runs off a steep side
        half film = shine * (0.02h + 0.8h * filmInv * filmInv * filmInv * filmInv);
        half3 mirrored = reflect(-V, sandN);
        ground = lerp(sandLit, SkyColor(half3(mirrored.x, abs(mirrored.y), mirrored.z)), film);
        ground += SUN_COLOR * (lit * shine * 0.22h * half(pow(saturate(dot(normalize(float3(mirrored)), normalize(float3(SUN_DIR)))), 60.0)));

    }

    half3 col = lerp(ground, water, cover);
    col = lerp(col, foamLit, white * 0.94h);
#if defined(QW_WORLD) && !defined(FAR_SEA)
    col = col * i.haze.w + i.haze.xyz;
#else
    col = Haze(col, fromEye, half(1.0 - exp(-dist * 0.0016)));
#endif
    return half4(Tone(col), 1.0h);
}
