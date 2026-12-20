// The way that the staff opens through the sea. Set by the graph "Parted sea" (WorldVoyage.cs): where it begins, which way it runs, how far open.
#ifndef QUEST_WATER_MOSES
#define QUEST_WATER_MOSES
float _QWMosesX, _QWMosesZ, _QWMosesA, _QWMosesB, _QWMosesU;
#define MOSES_LONG 30.0
#define MOSES_WIDE 1.7
#define MOSES_WALL 0.8
#define MOSES_FLOOR -0.94 // a hand under the floor that players walk on out there
// Along the way and across it.
float2 PartedAt(float2 p)
{
    float2 q = p - float2(_QWMosesX, _QWMosesZ), way = float2(_QWMosesA, _QWMosesB);
    return float2(dot(q, way), dot(q, float2(way.y, -way.x)));
}
// x: on the way, y: in one of its walls. It runs open from the beach outwards, and shuts all at once.
float2 Parted(float2 p)
{
    float2 at = PartedAt(p);
    float b = abs(at.y), reach = MOSES_LONG * saturate(_QWMosesU * 1.15);
    float along = smoothstep(-1.5, 0.5, at.x) * (1.0 - smoothstep(reach - 3.0, reach, at.x)) * step(0.01, _QWMosesU);
    float rim = smoothstep(0.0, 4.0, 34.0 - max(abs(p.x), abs(p.y)));
    float open = smoothstep(0.0, 0.6, _QWMosesU);
    return float2(1.0 - smoothstep(MOSES_WIDE - 0.35, MOSES_WIDE, b), smoothstep(MOSES_WIDE - 0.1, MOSES_WIDE + 0.35, b) * (1.0 - smoothstep(MOSES_WIDE + 0.5, MOSES_WIDE + 2.6, b))) * along * rim * open;
}
#endif
