// The weather, set on the sea board: 0 sunny, 1 sunset, 2 clouds, 3 storm, 4 night, and all between while it changes.
// Nothing set means sunny, the light that WorldLight.cs bakes. All of this depends on few numbers, so the chip works it out once for a draw.
#ifndef QUEST_WATER_WEATHER
#define QUEST_WATER_WEATHER
float _QWSetWeather, _QWFlash; // flash: lightning, 0 to 1
float _QWNight, _QWAuto; // when the day runs by itself, night falls over any weather
float _QWWeatherWas, _QWWeatherOld; // the weather before, and how much of it is left: one fades into the other, with none between
float WeatherNear(float mode) { return lerp(saturate(1.0 - abs(_QWSetWeather - mode)), saturate(1.0 - abs(_QWWeatherWas - mode)), _QWWeatherOld); }
#define STORM WeatherNear(3.0)
#define NIGHT max(WeatherNear(4.0), _QWNight)
float3 WeatherMix(float3 sunny, float3 sunset, float3 clouds, float3 storm, float3 night)
{
    return lerp(sunny * WeatherNear(0.0) + sunset * WeatherNear(1.0) + clouds * WeatherNear(2.0) + storm * WeatherNear(3.0) + night * WeatherNear(4.0), night, _QWNight);
}
#endif
