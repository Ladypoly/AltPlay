// Where the reef lies and how its floor falls away. The same numbers are in WorldReef.cs, which also makes the floor from them.
#ifndef QUEST_WATER_REEF_CONST
#define QUEST_WATER_REEF_CONST
#define REEF_AT float2(58.0, 8.0)
#define REEF_WIDE 20.0
#define REEF_WADE -1.4
#define REEF_DEEP 4.8
float ReefBed(float2 xz) { return REEF_WADE - REEF_DEEP * smoothstep(19.5, 4.5, length(xz - REEF_AT)); }
#endif
