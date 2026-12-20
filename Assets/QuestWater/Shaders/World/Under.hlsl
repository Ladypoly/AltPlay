// The view under water, for every shader of the world. The point behind the far sea's points in the FarSwell map (pass "Far swell") holds
// whether this player's head is under water, worked out once a frame; a graph gives the map to all shaders as _QWView. No shader may work it out
// from its own camera: the sky is drawn with another one in a headset, and went under water while the sea and the islands did not.
#ifndef QUEST_WATER_UNDER
#define QUEST_WATER_UNDER
#include "SeaSet.hlsl"
TEXTURE2D_FLOAT(_QWView);
#define VIEW_MARK 7.0 // in its second number, to tell it from a map that is not there yet
// Both eyes use the point between them, so that they are never one above and one under the water.
float3 MiddleEye()
{
#if defined(USING_STEREO_MATRICES)
    return 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
#else
    return GetCameraPositionWS();
#endif
}
// Metres of water over the eyes, at least 2 cm; below 0 while they are in the air. The same for all that is drawn in a frame.
float UnderWater()
{
    float4 at = LOAD_TEXTURE2D_LOD(_QWView, int2(0, 38), 0);
    return abs(at.y - VIEW_MARK) < 0.1 && at.z > 0.5 ? max(at.w, 0.02) : -1.0;
}
#define UNDER_THICK (0.12 * SEA_MURK)
// What one sees where there is nothing but water: bright above, dark below.
half3 UnderBody(half up)
{
    half3 c = lerp(half3(0.015, 0.20, 0.27), half3(0.004, 0.065, 0.12), saturate(-up * 1.4h));
    return lerp(c, half3(0.06, 0.40, 0.44), smoothstep(0.0h, 0.9h, up)) * WEATHER_TINT;
}
half3 UnderFog(half3 c, float3 fromEye)
{
    float dist = length(fromEye);
    half3 through = half3(exp(-dist * UNDER_THICK * float3(2.2, 1.0, 0.85))); // red goes first
    return lerp(UnderBody(half(fromEye.y / max(dist, 1e-3))), c, through);
}
// Haze of the air, or of the water while the eyes are in it: colour to add, and what is left of the thing's own.
half4 HazeOver(float3 fromEye)
{
    float dist = length(fromEye);
    if (UnderWater() > 0.0)
    {
        half left = half(exp(-dist * UNDER_THICK));
        return half4(UnderBody(half(fromEye.y / max(dist, 1e-3))) * (1.0h - left), left);
    }
    half amount = half(1.0 - exp(-dist * 0.0016));
    half3 d = half3(fromEye / max(dist, 1e-3));
    return half4(SkyColor(half3(d.x, 0.02h, d.z)) * amount, 1.0h - amount);
}
#endif
