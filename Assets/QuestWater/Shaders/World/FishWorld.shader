// All animals of the reef in one mesh. Where each one swims is worked out here from the clock, so all players see it at the same place and no
// graph moves anything. Shoals part before this player's head and hands.
Shader "QuestWater/World/Fish"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-4" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            #include "TouchGlobals.hlsl"
            #include "ReefConst.hlsl"
            #define TURNS(n) (6.2831853 * (n) / 3600.0)
            struct Attributes
            {
                float3 pos : POSITION; half3 n : NORMAL; half4 color : COLOR; // looks along +z; a: how much it flaps
                float4 who : TEXCOORD0; // which shoal, which one in it (0 to 1), kind (0 fish, 1 turtle, 2 manta), size
                float4 way : TEXCOORD1; // of its shoal: turns in an hour, how far from the middle, height, how far it strays
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 cs : SV_POSITION; half4 color : TEXCOORD0; half3 n : TEXCOORD1; half4 haze : TEXCOORD2; half3 toEye : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            float3 At(Attributes v, float3 dice, float t)
            {
                float a = t * TURNS(v.way.x) + v.who.x * 2.4, b = t * TURNS(17.0 + 6.0 * v.who.x) + v.who.x;
                float r = v.way.y + 3.0 * sin(b) + 1.2 * sin(3.0 * a);
                // Within the shoal each has its place, and drifts about it.
                float wander = t * TURNS(floor(150.0 + 260.0 * dice.z));
                float3 off = (dice * 2.0 - 1.0) * float3(1.0, 0.55, 1.0) * v.way.w + 0.3 * v.way.w * sin(wander + dice.zxy * 40.0) * float3(1.0, 0.6, 1.0);
                float3 p = float3(REEF_AT.x + r * cos(a), v.way.z + 0.35 * sin(2.0 * b), REEF_AT.y + r * sin(a)) + off;
                p.y = clamp(p.y, ReefBed(p.xz) + 0.7 + 0.4 * dice.x, -0.75);
                return p;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = SwellClock();
                float3 dice = frac(sin((v.who.y + 0.013) * float3(91.7, 47.3, 73.9) + v.who.x * 3.1) * 43758.5453);
                float3 at = At(v, dice, t), next = At(v, dice, t + 0.35);
                float3 dir = (next - at) / 0.35;
                float pace = length(dir);
                if (v.who.z < 0.5)
                {
                    float3 flee = 0.0, d;
                    d = at - float3(_QWMeX, _QWMeY - 0.3, _QWMeZ); flee += d * rsqrt(dot(d, d) + 0.01) * 1.9 * exp(-0.55 * dot(d, d));
                    d = at - float3(_QWHand0X, _QWHand0Y, _QWHand0Z); flee += d * rsqrt(dot(d, d) + 0.01) * 1.1 * exp(-1.6 * dot(d, d));
                    d = at - float3(_QWHand1X, _QWHand1Y, _QWHand1Z); flee += d * rsqrt(dot(d, d) + 0.01) * 1.1 * exp(-1.6 * dot(d, d));
                    at += flee;
                    at.y = min(at.y, -0.5);
                    dir += flee * 1.5;
                }
                dir.y *= 0.6;
                float3 f = normalize(dir + float3(1e-4, 0, 0)), side = normalize(cross(float3(0, 1, 0), f)), up = cross(f, side);
                float3 p = v.pos;
                half3 n = v.n;
                if (v.who.z < 0.5)
                {
                    float back = saturate(0.5 - p.z), beat = t * TURNS(floor(4200.0 + 3000.0 * dice.y)) - back * 5.0 + dice.x * 6.28;
                    p.x += sin(beat) * (0.03 + 0.15 * back * back);
                    n.x += half(0.5 * back * cos(beat));
                }
                else if (v.who.z < 1.5) // a turtle rows with its front legs
                {
                    float beat = t * TURNS(1100.0);
                    p.y += v.color.a * (0.42 * sin(beat) + 0.08 * sin(2.0 * beat + 1.0));
                    p.z += v.color.a * 0.16 * cos(beat);
                }
                else // a manta flies
                {
                    float beat = t * TURNS(860.0) - 1.1 * v.color.a;
                    p.y += v.color.a * 0.62 * sin(beat) + 0.05 * sin(beat + 2.2);
                    p.x *= 1.0 - 0.10 * v.color.a * abs(sin(beat));
                    n.x -= half(sign(p.x) * 0.5 * v.color.a * sin(beat));
                }
                float3 ws = at + (side * p.x + up * p.y + f * p.z) * v.who.w;
                o.n = half3(side * n.x + up * n.y + f * n.z);
                float3 fromEye = ws - GetCameraPositionWS();
                o.toEye = half3(normalize(-fromEye));
                o.haze = HazeOver(fromEye);
                o.color = half4(v.color.rgb * UnderTint(fromEye), v.who.z);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 N = normalize(i.n), V = normalize(i.toEye);
                N *= dot(N, V) < 0.0h ? -1.0h : 1.0h;
                half3 c = i.color.rgb * (SKY_AMBIENT * (0.85h + 0.35h * N.y) + SUN_COLOR * (0.12h + 0.55h * saturate(0.3h + 0.7h * N.y)));
                half shine = saturate(1.0h - i.color.a) * half(pow(saturate(dot(N, normalize(V + half3(0.1, 0.9, -0.3)))), 24.0h));
                c += shine * 0.5h * (SUN_COLOR * 0.5h + SKY_AMBIENT);
                c += i.color.rgb * NIGHT * 0.22h;
                return half4(Tone(c * i.haze.w + i.haze.rgb), 1.0h);
            }
            ENDHLSL
        }
    }
}
