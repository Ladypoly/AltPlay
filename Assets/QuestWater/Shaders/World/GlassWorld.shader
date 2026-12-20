// Drinking glasses: clear from the front, a pale rim of sky where they are seen from the side.
Shader "QuestWater/World/Glass"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "../QuestLook.hlsl"
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 toEye : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.pos);
                o.n = half3(TransformObjectToWorldNormal(v.n));
                o.toEye = GetCameraPositionWS() - ws;
                o.cs = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 V = half3(normalize(i.toEye)), N = normalize(i.n);
                N = dot(N, V) < 0.0h ? -N : N;
                half inv = 1.0h - saturate(dot(N, V));
                half alpha = 0.14h + 0.5h * inv * inv;
                half lobe = half(saturate(dot(normalize(float3(V) + float3(SUN_DIR)), float3(N))));
                half3 col = (SKY_AMBIENT * 1.6h + SUN_COLOR * 0.12h) * alpha + SUN_COLOR * 0.5h * pow(lobe, 70.0h);
                return half4(Tone(col), alpha);
            }
            ENDHLSL
        }
    }
}
