// Shared cheap lighting: no screen copies, no shadows, no post. Tone curve runs here so the eye buffer stays LDR.
#ifndef QUEST_WATER_LOOK
#define QUEST_WATER_LOOK
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#include "World/Weather.hlsl"
#include "World/FireConst.hlsl"

static const half3 SUN_DIR = half3(0.557, 0.371, -0.743);
// Sunny, sunset, clouds, storm, night. The first ones are also in WorldLight.cs; the whole table is in WorldWeather.cs for the light on avatars.
#define SUN_COLOR half3(WeatherMix(float3(2.9, 2.5, 1.95), float3(2.7, 1.2, 0.45), float3(0.75, 0.77, 0.78), float3(0.28, 0.31, 0.34), float3(0.16, 0.22, 0.36)))
#define SKY_AMBIENT half3(WeatherMix(float3(0.30, 0.40, 0.54), float3(0.34, 0.26, 0.36), float3(0.44, 0.48, 0.53), float3(0.20, 0.235, 0.27), float3(0.06, 0.09, 0.17)) + _QWFlash * float3(0.5, 0.55, 0.7))
#define SKY_HORIZON half3(WeatherMix(float3(0.46, 0.66, 0.80), float3(1.10, 0.44, 0.17), float3(0.55, 0.60, 0.64), float3(0.22, 0.26, 0.29), float3(0.05, 0.085, 0.15)) + _QWFlash * float3(0.5, 0.55, 0.7))
#define SKY_ZENITH half3(WeatherMix(float3(0.035, 0.20, 0.56), float3(0.09, 0.13, 0.42), float3(0.33, 0.38, 0.44), float3(0.09, 0.11, 0.135), float3(0.006, 0.012, 0.04)) + _QWFlash * float3(0.25, 0.28, 0.4))
// Towards the sun the horizon is warmer than away from it.
#define SKY_SIDE half3(WeatherMix(float3(0.10, 0.045, -0.01), float3(0.42, 0.03, -0.09), float3(0.03, 0.03, 0.02), float3(0, 0, 0), float3(0.012, 0.018, 0.03)))
// What is baked, or has its own colour, against a sunny day.
#define WEATHER_TINT ((SUN_COLOR * 0.45h + SKY_AMBIENT) / half3(1.605, 1.525, 1.4175))

half3 SkyColor(half3 dir)
{
    half up = saturate(dir.y);
    half to = dot(dir, SUN_DIR);
    return lerp(SKY_HORIZON + SKY_SIDE * to, SKY_ZENITH, sqrt(up)) + SUN_COLOR * 0.13h * pow(saturate(to), 12.0h);
}
// The campfire, at night: how strongly it burns, and its light on something near. It flickers softly.
#define FIRE (NIGHT * (0.86 + 0.08 * sin(fmod(_Time.y, 1256.6370614) * 9.0) + 0.06 * sin(fmod(_Time.y, 1256.6370614) * 14.5 + 1.0)))
half3 FireLight(float3 ws, half3 N)
{
    float3 d = FIRE_AT - ws;
    float q = dot(d, d);
    return half3(3.4, 1.25, 0.32) * half(FIRE * saturate(0.35 + 0.65 * dot(float3(N), d * rsqrt(q + 1e-4))) / (1.0 + 0.8 * q) * smoothstep(90.0, 25.0, q));
}
half3 Tone(half3 c)
{
    c = 1.0h - exp(-1.32h * c);
    c = lerp(dot(c, half3(0.30, 0.59, 0.11)).xxx, c, 1.12h); // a little richer
    return c * (0.78h + 0.24h * c); // and deeper in the shade
}
half3 Haze(half3 c, float3 fromEye, half amount)
{
    half3 d = half3(normalize(fromEye));
    return lerp(c, SkyColor(half3(d.x, 0.02h, d.z)), amount);
}
#include "World/Under.hlsl"
#endif
