Shader "QuestWater/Sky"
{
    Properties { [NoScaleOffset] _Clouds("Clouds (r), light on them (g), stars (b)", 2D) = "black" {}
        [NoScaleOffset] _DetailTex("Ripples (xy), caustics (z)", 2D) = "gray" {} }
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
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            float _QWMeX, _QWMeZ; // this player's head
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; float under : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.dir = v.pos;
                o.under = UnderWater();
                o.cs = TransformObjectToHClip(v.pos);
                return o;
            }
            // From under water: the whole sky in a round window overhead, beyond it the surface mirrors the deep.
            half3 Ceiling(float3 d, float deep)
            {
                if (d.y < 0.02) return UnderBody(half(d.y));
                float far = max(deep, 0.2) / d.y, t = fmod(_Time.y, 3600.0);
                float2 p = float2(_QWMeX, _QWMeZ) + d.xz * far;
                float lod = max(log2(0.2 * far / d.y), 0.0);
                half3 a = SAMPLE_TEXTURE2D_LOD(_DetailTex, sampler_DetailTex, p * 0.31 + t * float2(76.0, 122.0) / 3600.0, lod).xyz;
                half3 b = SAMPLE_TEXTURE2D_LOD(_DetailTex, sampler_DetailTex, p.yx * 0.11 + t * float2(-40.0, 58.0) / 3600.0, max(lod - 1.5, 0.0)).xyz;
                half2 s = (a.xy + b.xy - 1.0h) * 0.5h;
                float c = saturate(d.y + dot(float2(s), d.xz) + 0.12 * (a.x + b.y - 1.0));
                float3 out_ = float3(d.xz * 1.33 + s * 0.5, 0).xzy;
                out_.y = sqrt(max(1.0 - 1.77 * (1.0 - c * c), 0.0)) + 0.02;
                out_ = normalize(out_);
                half3 sky = SkyColor(half3(out_)) + SUN_COLOR * 5.0h * half(pow(saturate(dot(out_, float3(SUN_DIR))), 120.0));
                half3 mirror = UnderBody(half(-0.4 * d.y)) * 1.25h + SUN_COLOR * half3(0.02, 0.09, 0.09) * b.z;
                half3 colour = lerp(mirror, sky * half3(0.75, 0.95, 0.95), smoothstep(0.62h, 0.72h, half(c)));
                return UnderFog(colour, d * far);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                UNITY_BRANCH
                if (i.under > 0.0) return half4(Tone(Ceiling(normalize(i.dir), i.under)), 1.0h);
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
                half3 cloud = SKY_AMBIENT * (0.85h + 0.5h * light) + SUN_COLOR * (0.04h + 0.30h * light * light + (0.16h + 0.7h * cover * (1.0h - cover)) * pow(saturate(dot(d, SUN_DIR)), 8.0h)); // thin rims glow before the sun
                c = lerp(c, lerp(cloud, SKY_HORIZON, 0.45h * (1.0h - smoothstep(0.0h, 0.35h, d.y))), cover * 0.93h);
                return half4(Tone(c), 1.0h);
            }
            ENDHLSL
        }
    }
}
