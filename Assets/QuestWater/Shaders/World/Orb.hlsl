// The ball of water on the water wand. Eight numbers-of-four keep all of it; every headset works them out from how the wand moves.
#ifndef QUEST_WATER_ORB
#define QUEST_WATER_ORB
#define ORB_HAND 0   // place, cubic metres
#define ORB_SPEED 1  // its speed, seconds that the wand has lain still
#define ORB_ASK 2    // where water is lifted: x, z, how far around, cubic metres in this frame
#define ORB_TIP 3    // the wand's end in the last frame
#define ORB_FLY 4    // a thrown one: place, cubic metres
#define ORB_FLIGHT 5 // its speed; cubic metres still to come down where one burst
#define ORB_FLOOD 6  // where it burst: x, z, how far around, cubic metres in this frame
#define ORB_WAND 7   // the wand's speed, how much the ball churns
#define ORB_MOST 1.0 // radius of the largest, 4200 litres
float OrbRadius(float volume) { return pow(max(volume, 0.0) * 0.238732, 0.3333333); }
float OrbVolume(float radius) { return 4.18879 * radius * radius * radius; }
// Metres of water lifted at p in this frame. The ball sums up the same, so nothing is made or lost.
float OrbTake(float2 p, float4 ask, float depth)
{
    float r2 = ask.z * ask.z;
    return min(ask.w * exp(-2.0 * dot(p - ask.xy, p - ask.xy) / r2) / (1.5708 * r2), 0.5 * max(depth - 0.02, 0.0));
}
// d: distance as a share of the flood's size.
float OrbGive(float d, float4 give) { return give.w * exp(-d * d) / (3.14159 * give.z * give.z); }
#ifndef ORB_LOAD
sampler2D_float _Orb;
float4 OrbAt(int k) { return tex2Dlod(_Orb, float4((k + 0.5) / 8.0, 0.5, 0, 0)); }
#endif
#endif
