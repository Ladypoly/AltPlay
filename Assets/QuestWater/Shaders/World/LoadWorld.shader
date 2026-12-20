// The sand on the shovel: a small mound that grows with what the blade took, on the face that carries it.
Shader "QuestWater/World/Load"
{
    Properties { [NoScaleOffset] _Dig("Dig", 2D) = "black" {} _PatternTex("Pattern", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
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
            #include "Touch.hlsl"
            TEXTURE2D(_Dig); TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 held = LOAD_TEXTURE2D_LOD(_Dig, int2(0, 0), 0).zw;
                float size = held.x > 0.05 ? pow(saturate(held.x / SHOVEL_HOLDS), 0.33) : 0.0, side = held.y < 0.0 ? -1.0 : 1.0;
                float lumps = 1.0 + 0.1 * sin(v.pos.x * 7.0 + 1.0) * sin(v.pos.y * 6.0) + 0.06 * sin(v.pos.x * 13.0 + v.pos.y * 11.0);
                float3 p = v.pos * lumps * size * float3(0.125, 0.16, 0.1 * side) + float3(0, 0, 0.004 * side);
                o.cs = TransformObjectToHClip(p);
                o.n = half3(TransformObjectToWorldDir(v.pos * float3(1, 0.8, 1.2 * side)));
                o.uv = v.pos.xy;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 grain = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.uv * 0.35).xyz;
                half3 sand = half3(0.60, 0.47, 0.32) * (0.62h + 0.42h * grain.y + 0.3h * (grain.z - 0.5h));
                return half4(Tone(sand * (SUN_COLOR * saturate(dot(normalize(i.n), SUN_DIR)) + SKY_AMBIENT)), 1.0h);
            }
            ENDHLSL
        }
    }
}
