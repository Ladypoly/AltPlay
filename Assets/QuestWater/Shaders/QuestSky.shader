Shader "QuestWater/Sky"
{
    Properties { [NoScaleOffset] _Clouds("Clouds (r), light on them (g), stars (b)", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "QuestLook.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.dir = v.pos;
                o.cs = TransformObjectToHClip(v.pos);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 d = half3(normalize(i.dir));
                half3 c = SkyColor(d) + SUN_COLOR * 12.0h * half(smoothstep(0.0173, 0.0145, length(normalize(float3(i.dir)) - float3(SUN_DIR))) * (1.0 - WeatherNear(3.0)) * (1.0 - WeatherNear(2.0)));
                // Clouds on a flat ceiling, so they come together at the horizon. Two reads, drifting apart slowly.
                float2 up = d.xz / (max(d.y, 0.0h) + 0.14), drift = fmod(_Time.y, 4000.0) * float2(0.00075, 0.0005);
                half2 a = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, up * 0.11 + drift).rg, b = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, up * 0.29 + drift * 2.0).rg;
                half thick = 0.72h * a.r + 0.28h * b.r;
                half clear = half(WeatherMix(0.53, 0.50, 0.22, 0.08, 0.60).x);
                half cover = smoothstep(clear, clear + 0.22h, thick) * smoothstep(0.015h, 0.13h, d.y);
                UNITY_BRANCH
                if (NIGHT > 0.02)
                    c += (1.0h - cover) * half(NIGHT) * 1.6h * SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, d.xz / (max(d.y, 0.0h) + 0.5) * 2.1).b * smoothstep(0.02h, 0.25h, d.y);
                half light = 0.7h * a.g + 0.3h * b.g;
                half3 cloud = SKY_AMBIENT * (0.85h + 0.5h * light) + SUN_COLOR * (0.04h + 0.30h * light * light + 0.16h * pow(saturate(dot(d, SUN_DIR)), 8.0h));
                c = lerp(c, lerp(cloud, SKY_HORIZON, 0.45h * (1.0h - smoothstep(0.0h, 0.35h, d.y))), cover * 0.93h);
                return half4(Tone(c), 1.0h);
            }
            ENDHLSL
        }
    }
}
