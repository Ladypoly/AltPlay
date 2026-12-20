// The campfire's wood. Its glowing cracks are painted on in orange: cold and grey by day, alight while the fire burns.
Shader "QuestWater/World/Ember"
{
    Properties { _MainTex("Texture", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "../QuestLook.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            CBUFFER_END
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; half glow : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.pos);
                half3 N = half3(TransformObjectToWorldNormal(v.n));
                o.uv = v.uv;
                o.light = SUN_COLOR * saturate(dot(N, SUN_DIR)) + SKY_AMBIENT * (0.7h + 0.3h * N.y);
                o.glow = half(FIRE * (1.5 + 0.5 * sin(fmod(_Time.y, 628.3185307) * 1.7 + 9.0 * ws.x + 7.0 * ws.y + 8.0 * ws.z)));
                o.cs = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                half hot = saturate((t.r - t.b) * 1.6h), grey = dot(t, half3(0.3, 0.5, 0.2));
                half3 wood = half3(0.17, 0.145, 0.125) * (0.55h + 1.3h * grey);
                return half4(Tone(wood * i.light + t * half3(2.2, 1.5, 1.0) * hot * i.glow), 1.0h);
            }
            ENDHLSL
        }
    }
}
