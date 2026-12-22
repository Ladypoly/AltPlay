// Snow that the frost crystal blows out, and what flies off where the ice grows. Each flake is a small solid star whose place follows from
// the time and its number alone, as in Spray.
Shader "QuestWater/World/Frost"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+11" }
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
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half2 uv : TEXCOORD0; half3 colour : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float n = v.seed.x;
                bool puff = v.seed.y > 0.5;
                float life = puff ? 0.55 + 0.45 * frac(n * 0.3819) : 0.4 + 0.3 * frac(n * 0.3819);
                float clock = fmod(_Time.y, 1800.0) / life + n * 0.6180340, part = frac(clock), age = life * part;
                float3 r = frac((n + 17.0 * fmod(floor(clock), 64.0)) * float3(0.754878, 0.569840, 0.362437));
                float turn = 6.2831853 * r.x, wide = sqrt(r.y);
                float3 p;
                if (puff)
                {
                    float side = fmod(n, 2.0) < 0.5 ? -1.0 : 1.0;
                    p = float3(side * (0.75 + 0.4 * r.x), 0.0, 0.2 * r.z) + float3(side * (0.6 + 1.6 * r.y), 0.7 + 1.9 * r.z, -7.0) * age;
                    p.y -= 2.4 * age * age;
                }
                else
                {
                    p = float3(cos(turn), sin(turn), 0) * wide * (0.012 + 0.75 * age) + float3(0, 0, (4.2 + 2.0 * r.z) * age * (1.0 - 0.45 * part));
                    p.y -= 0.8 * age * age;
                }
                float3 ws = TransformObjectToWorld(p), toEye = GetCameraPositionWS() - ws;
                float size = (puff ? lerp(0.016, 0.045, r.z * r.z) : lerp(0.005, 0.02, r.z)) * (1.0 - part * part);
                float3 right = normalize(cross(float3(0, 1, 0), toEye)), top = normalize(cross(toEye, right));
                float a = turn + 4.0 * age, c = cos(a), s = sin(a);
                float2 q = float2(c * v.uv.x - s * v.uv.y, s * v.uv.x + c * v.uv.y) * size;
                o.cs = TransformWorldToHClip(ws + right * q.x + top * q.y);
                o.uv = half2(v.uv);
                o.colour = half3(0.85, 0.95, 1.0) * (SKY_AMBIENT * 1.3h + SUN_COLOR * 0.3h);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(0.2h - abs(i.uv.x) * abs(i.uv.y) - 0.12h * dot(i.uv, i.uv)); // a star with four points
                return half4(Tone(i.colour), 1.0h);
            }
            ENDHLSL
        }
    }
}
