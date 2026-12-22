// What pushes water and works sand: players, hands and tools. Visual Scripting graphs write where each one is;
// the Touch texture keeps that with its speed, and the Tiles texture says which of them are near a place.
#ifndef QUEST_WATER_TOUCH
#define QUEST_WATER_TOUCH

#define BODIES 16
#define HANDS 2
#define TOOLS 5
#define OTHERS 8 // hands of other players: left and right of the first four in the space
#define TOUCHES 32
#define JET 31 // stands for all water guns where "near" is asked
// Behind the touches, one for each water gun: where its water lands, on the ground or on a player: place, strength; its speed there, seconds it flew.
#define JETS 6
#define JET_AT 32
#define TOUCH_WIDE 40 // points across the Touch map
#define ACTIVE (BODIES + HANDS + TOOLS + OTHERS + 1)
#define TILES 32
#define SHOVEL 18
#define STICK 19
#define SAND_PAIL 20
#define WATER_PAIL 21
#define TROWEL 22
#define TOUCH_REACH 0.95
#define JET_LONGEST 2.3 // seconds that water flies at most; Hits() and Meets() in WorldToys.cs know it as well
#define JET_GLOBALS(i) float _QWJet##i##X, _QWJet##i##Y, _QWJet##i##Z, _QWJet##i##A, _QWJet##i##U, _QWJet##i##B, _QWJet##i##H;
#define JET_FROM(i) float4(_QWJet##i##X, _QWJet##i##Y, _QWJet##i##Z, _QWJet##i##H)
#define JET_WAY(i) float3(_QWJet##i##A, _QWJet##i##U, _QWJet##i##B)
#define EACH_JET(of) of(0), of(1), of(2), of(3), of(4), of(5)
#define JET_SPEED(pressure) (3.0 + 8.0 * (pressure))

// Which of them are near a tile: eight to a channel, as a Quest reads these numbers at 16 bits and more would not fit.
float4 PackNear(uint near) { return float4(near & 255u, (near >> 8) & 255u, (near >> 16) & 255u, near >> 24); }
// Its first number has 256 more where the water wand lifts or drops water: so a tile of zeros has nothing at all.
uint UnpackNear(float4 t) { uint4 n = (uint4)(t + 0.5) & 255u; return n.x | (n.y << 8) | (n.z << 16) | (n.w << 24); }

#define DROPS 448 // 64 for each hand, 64 for bodies, 32 each for shovel, sand pail and water pail, 64 for the water wand, 96 for the jetty's posts

// The part of the beach that can be dug, finer than the water: 768 points over 20.25 m.
#define DIG_SIDE 20.25
#define DIG_DEEP 2.0 // metres below the beach as it was; upwards there is no limit
#define SAND_POUR 0.3 // metres: how wide the pails pour
#define WATER_POUR 0.42
static const float2 DIG_CENTRE = float2(-2.5, 1.5);
float2 DigUV(float2 p) { return (p - DIG_CENTRE) / DIG_SIDE + 0.5; }
float DigInside(float2 p) { float2 d = abs(p - DIG_CENTRE); return smoothstep(0.0, 0.5, 0.5 * DIG_SIDE - max(d.x, d.y)); }

// What lies on the shovel is kept in the first point of the Dig map, which no sand uses: z litres, w which face carries
// it (the sign) and whether it has been lifted level (2, not 1).
#define SHOVEL_HOLDS 24.0
#define SHOVEL_WIDE 0.2 // metres from the middle of the blade to its edge
// Sand slides off when the laden face is turned down, or the blade points down in the air. face: height of the blade's forward.
bool Pours(float4 blade, float face, float2 held, float over)
{
    return held.x > 0.0 && abs(held.y) > 1.5 && over > 0.03 && over < 2.5
        && (sign(held.y) * face < -0.2 || (blade.w > 0.85 && over > 0.25));
}
#endif
