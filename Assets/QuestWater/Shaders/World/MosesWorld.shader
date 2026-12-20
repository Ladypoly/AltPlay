// Spray along both walls of the parted sea, and golden sparks over the way. Every drop's place follows from the time alone.
Shader "QuestWater/World/Moses"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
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
            #include "../QuestLook.hlsl"
            #include "Moses.hlsl"
            float _QWSetTide;
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float n = floor(v.pos.z + 0.5);
                bool gold = n >= 540.0;
                float life = gold ? 4.5 : 1.0, clock = fmod(_Time.y, 1800.0) / life + n * 0.6180340, turn = floor(clock), age = life * frac(clock);
                float3 r = frac((n + 17.0 * fmod(turn, 64.0)) * float3(0.754878, 0.569840, 0.362437));
                float2 way = float2(_QWMosesA, _QWMosesB), aside = float2(way.y, -way.x);
                float along = MOSES_LONG * r.x, side = fmod(n, 2.0) < 0.5 ? -1.0 : 1.0, across, high, size;
                if (gold)
                {
                    across = (r.y * 2.0 - 1.0) * 1.5 + 0.25 * sin(age * 2.0 + n);
                    high = -0.7 + 0.6 * age + 0.5 * r.z;
                    size = 0.012 * sin(3.14159 * age / life);
                }
                else
                {
                    float up = 1.4 + 2.6 * r.z;
                    across = side * (MOSES_WIDE + 0.15 + 0.5 * r.y + (r.y - 0.62) * 1.3 * age);
                    high = 0.45 + up * age - 4.9 * age * age;
                    size = lerp(0.008, 0.02, frac(n * 0.277)) * (1.0 - 0.6 * age);
                }
                float2 xz = float2(_QWMosesX, _QWMosesZ) + way * along + aside * across;
                bool sea = Parted(float2(_QWMosesX, _QWMosesZ) + way * along).x > 0.5 && (gold || along > 5.0);
                float3 at = float3(xz.x, high + 0.1 * _QWSetTide, xz.y), toEye = GetCameraPositionWS() - at;
                float3 right = normalize(cross(float3(0, 1, 0), toEye)), top = normalize(cross(toEye, right));
                o.cs = TransformWorldToHClip(at + (right * v.pos.x + top * v.pos.y * (gold ? 1.0 : 1.6)) * (sea ? size : 0.0));
                o.colour = gold ? half3(3.2, 2.0, 0.6) : SKY_AMBIENT * 1.6h + SUN_COLOR * 0.28h;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
