// What the sea board sets, as steps from the middle, so nothing set means the sea as it was made.
// Graphs write these; every player has the same.
#ifndef QUEST_WATER_SEA_SET
#define QUEST_WATER_SEA_SET
#include "Weather.hlsl"
float _QWSetWaves, _QWSetPeriod, _QWSetTide, _QWSetWind, _QWSetClear;
float _QWFinePatch; // 1 while the fine square of sand around this player is there
float _QWRest; // 1 while this player dives at the reef: the sea at the beach, which nobody sees then, stands still
float _QWSetQuality; // -1 fast, 0 normal, 1 fine: for this player alone
#define SEA_WAVES min(max(1.0 + 0.25 * _QWSetWaves + 0.25 * max(_QWSetWaves, 0.0), 0.0) * (1.0 + 0.5 * STORM), 4.0) // of 0.42 m; the same in High() of WorldPush.cs
#define SEA_LEVEL (0.1 * _QWSetTide)
#define SEA_WIND (max(1.0 + 0.4 * _QWSetWind, 0.0) + 0.8 * STORM)
#define SEA_MURK exp2(-0.7 * _QWSetClear)
#endif
