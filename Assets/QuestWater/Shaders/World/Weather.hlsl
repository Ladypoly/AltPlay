// The weather, set on the sea board: 0 sunny, 1 sunset, 2 clouds, 3 storm, 4 night, and all between while it changes: the graphs "SeaWeather" and
// "Daylight" tell what comes of it. Nothing set means sunny, the light that WorldLight.cs bakes.
#ifndef QUEST_WATER_WEATHER
#define QUEST_WATER_WEATHER
float _QWFlash; // lightning, 0 to 1
float _QWStorm, _QWDark; // how much there is of a storm, and of the night on the board
float _QWParty; // how much of a party there is, see WorldParty.cs
float _QWNight, _QWAuto; // when the day runs by itself, night falls over any weather
#define STORM _QWStorm
#define NIGHT max(_QWDark, _QWNight)
// For the sky, which has numbers of its own for each weather.
float _QWSetWeather, _QWWeatherWas, _QWWeatherOld; // the weather, the one before, and how much of that is left: one fades into the other, with none between
float WeatherNear(float mode) { return lerp(saturate(1.0 - abs(_QWSetWeather - mode)), saturate(1.0 - abs(_QWWeatherWas - mode)), _QWWeatherOld); }
float WeatherMix(float sunny, float sunset, float clouds, float storm, float night)
{
    return lerp(sunny * WeatherNear(0.0) + sunset * WeatherNear(1.0) + clouds * WeatherNear(2.0) + storm * WeatherNear(3.0) + night * WeatherNear(4.0), night, _QWNight);
}
#endif
