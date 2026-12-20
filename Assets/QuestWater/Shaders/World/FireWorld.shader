// The campfire's flames and sparks. All follow from the time alone; by day they have no size. They only add light.
Shader "QuestWater/World/Fire"
{
    Properties { [NoScaleOffset] _PatternTex("Pattern", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcColor
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "../QuestLook.hlsl"
            #define FLAMES 7.0
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 look : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float slot = floor(v.pos.z + 0.5), t = fmod(_Time.y, 1256.6370614);
                float3 r = frac((slot + 1.0) * float3(0.754878, 0.569840, 0.362437));
                float3 foot = FIRE_AT - float3(0, 0.36, 0), at;
                // Upright, turned to the point between the eyes: both see the same flame.
                #if defined(USING_STEREO_MATRICES)
                float3 eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                #else
                float3 eye = GetCameraPositionWS();
                #endif
                float2 way = eye.xz - foot.xz;
                way /= max(length(way), 0.01);
                float3 side = float3(-way.y, 0, way.x);
                if (slot < FLAMES)
                {
                    float round_ = slot * 2.39996, out_ = slot < 1.0 ? 0.0 : 0.13;
                    float tall = (slot < 1.0 ? 0.95 : 0.45 + 0.35 * r.x) * (1.0 + 0.14 * sin(t * (5.0 + 2.0 * r.y) + 6.0 * r.z));
                    at = foot + float3(cos(round_) * out_, 0.0, sin(round_) * out_) + side * v.pos.x * (slot < 1.0 ? 0.34 : 0.2);
                    at.y += v.pos.y * tall * (0.35 + 0.65 * FIRE);
                    at.x += 0.05 * v.pos.y * v.pos.y * sin(t * 3.1 + slot);
                    at.z += 0.05 * v.pos.y * v.pos.y * sin(t * 2.3 + 2.0 * slot);
                    o.look = half3(1.0, r.x, FIRE);
                }
                else
                {
                    float age = frac(t * (0.28 + 0.25 * r.x) + r.y), turn = 6.2831853 * r.z;
                    float3 rise = float3(cos(turn), 0, sin(turn)) * (0.1 + 0.4 * age) + float3(0.1 * sin(t * 2.0 + turn), 0.3 + 1.9 * age, 0.1 * sin(t * 1.7 + 2.0 * turn));
                    at = foot + rise + (side * v.pos.x + float3(0, v.pos.y * 2.0 - 1.0, 0)) * 0.009 * (1.0 - age);
                    o.look = half3(0.0, r.x, FIRE * (1.0 - age));
                }
                if (FIRE < 0.03) at = foot;
                o.cs = TransformWorldToHClip(at);
                o.uv = v.pos.xy;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = fmod(_Time.y, 600.0);
                half2 n = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, float2(i.uv.x * 0.22 + i.look.y * 5.0, i.uv.y * 0.3 - t * (0.45 + 0.2 * i.look.y))).yz - 0.5h;
                half y = half(i.uv.y), x = abs(half(i.uv.x) + n.x * 0.9h * y);
                // Widest a little above its foot, pointed at the top.
                half wide = 0.85h * sqrt(saturate(y * 5.0h)) * pow(saturate(1.0h - y), 0.75h);
                half body = saturate((wide - x + n.y * 0.5h * y) * 2.6h);
                half heat = body * (1.25h - 0.7h * y);
                half3 flame = half3(1.9, 0.62, 0.10) * heat + half3(0.5, 0.75, 0.35) * heat * heat * heat;
                half3 spark = half3(2.4, 0.9, 0.2);
                return half4(Tone((i.look.x > 0.5h ? flame : spark) * i.look.z), 1.0h);
            }
            ENDHLSL
        }
    }
}
