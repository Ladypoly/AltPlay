Shader "QuestWater/Rock"
{
    Properties { _PatternTex("Pattern", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "QuestLook.hlsl"
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.pos);
                o.n = half3(TransformObjectToWorldNormal(v.n));
                o.cs = TransformWorldToHClip(o.ws);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 N = normalize(i.n);
                half3 p = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.ws.xz * 0.6 + i.ws.y * float2(0.62, -0.55)).xyz;
                half wet = 1.0h - smoothstep(0.12h, 0.42h, half(i.ws.y) + 0.2h * (p.y - 0.5h));
                half3 albedo = half3(0.36, 0.30, 0.24) * (0.35h + 0.7h * p.y + 0.6h * p.z) * lerp(1.0h, 0.45h, wet);
                half3 fromEye = half3(i.ws - GetCameraPositionWS());
                half3 V = normalize(-fromEye);
                half3 col = albedo * (SUN_COLOR * saturate(dot(N, SUN_DIR)) + SKY_AMBIENT * (0.6h + 0.4h * N.y));
                half3 H = normalize(V + SUN_DIR);
                col += wet * SUN_COLOR * 0.25h * pow(saturate(dot(N, H)), 60.0h);
                return half4(Tone(col), 1.0h);
            }
            ENDHLSL
        }
    }
}
