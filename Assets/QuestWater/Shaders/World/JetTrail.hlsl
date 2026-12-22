// Where each water gun was and pointed in the last seconds, so that water once in the air goes its own way: who swings the gun draws a curve,
// and does not swing a stick. The Jets map is a ring: a column for each 1/JET_EACH of a second; two rows for each gun: its place and how hard
// it squirts, then its way. The one who includes this says how a point of it is read: JET_READ(column, row).
#ifndef QUEST_WATER_JET_TRAIL
#define QUEST_WATER_JET_TRAIL
#define JET_COLUMNS 64
#define JET_EACH 26.0
#define JET_CLOCK 1772.3076923 // seconds until the ring's own time begins anew: whole rounds of it
float JetClock() { return fmod(_Time.y, JET_CLOCK); }
// What the gun did "age" seconds ago.
void JetThen(int gun, float age, out float4 from, out float3 way)
{
    float now = JetClock() * JET_EACH, at = max(now - age * JET_EACH, 0.0), column = floor(at);
    // A column holds what was at the end of its time; the last one what is now.
    float part = (at - column) / max(min(now - column, 1.0), 0.001);
    int b = (int)fmod(column, JET_COLUMNS), a = b == 0 ? JET_COLUMNS - 1 : b - 1;
    float4 fromA = JET_READ(a, 2 * gun), fromB = JET_READ(b, 2 * gun), wayA = JET_READ(a, 2 * gun + 1), wayB = JET_READ(b, 2 * gun + 1);
    // Nothing between a gun that rests and one that squirts, nor between two far places.
    bool apart = fromA.w < 0.05 || distance(fromA.xyz, fromB.xyz) > 1.5;
    part = apart ? 1.0 : saturate(part);
    from = lerp(fromA, fromB, part);
    way = lerp(wayA.xyz, wayB.xyz, part);
    way /= max(length(way), 0.001);
}
#endif
