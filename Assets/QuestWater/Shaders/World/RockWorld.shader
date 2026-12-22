// Stones: baked cracks and crevices, and wet as high as the last waves reached.
Shader "QuestWater/World/Rock"
{
    Properties
    {
        _PatternTex("Pattern", 2D) = "gray" {}
        [NoScaleOffset] _Relief("Relief (rgb: lean, a: open to the sky)", 2D) = "gray" {}
        [NoScaleOffset] _Stones("Wet height round each stone", 2D) = "black" {}
    }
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
            #include "../QuestLook.hlsl"
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D_FLOAT(_Stones);
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; float2 which : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float3 os : TEXCOORD2; nointerpolation float which : TEXCOORD3; half2 water : TEXCOORD4; half under : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.pos);
                o.n = half3(v.n);
                o.os = v.pos;
                o.which = v.which.x;
                o.under = UnderWater() > 0.0 ? 1.0h : 0.0h;
                o.cs = TransformWorldToHClip(UnderRoof(o.ws));
                // Read here, not for every pixel: the wet line is smooth.
                float2 way = TransformObjectToWorldDir(v.pos).xz;
                float x = frac(atan2(way.y, way.x + 1e-5) / 6.2831853) * 64.0 - 0.5, f = x - floor(x);
                int a = ((int)floor(x) + 64) & 63, b = (a + 1) & 63, row = (int)(v.which.x + 0.5);
                o.water = half2(lerp(LOAD_TEXTURE2D_LOD(_Stones, int2(a, row), 0).xy, LOAD_TEXTURE2D_LOD(_Stones, int2(b, row), 0).xy, f));
                return o;
            }

            // Each stone has a square of the relief map: the whole round surface folded flat.
            half4 Relief(float3 d, float which)
            {
                d = normalize(d);
                float size = max(length(ddx(d)), length(ddy(d)));
                float2 p = d.xz / (abs(d.x) + abs(d.y) + abs(d.z));
                if (d.y < 0.0) p = (1.0 - abs(p.yx)) * (p.xy >= 0.0 ? 1.0 : -1.0);
                float2 uv = (p * 0.5 + 0.5) * (496.0 / 512.0) + 8.0 / 512.0;
                float2 cell = float2(fmod(which, 4.0), floor(which / 4.0));
                return SAMPLE_TEXTURE2D_LOD(_Relief, sampler_Relief, (cell + uv) / float2(4, 2), clamp(log2(size / 0.0069) - 0.3, 0.0, 4.0));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 relief = Relief(i.os, round(i.which));
                half3 N = normalize(half3(TransformObjectToWorldDir(normalize(i.n) + (relief.xyz * 2.0h - 1.0h) * 1.4h)));
                half3 p = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.ws.xz * 0.6 + i.ws.y * float2(0.62, -0.55)).xyz;
                half open = relief.a;
                half y = half(i.ws.y) + 0.14h * (p.y - 0.5h);
                half wet = 1.0h - smoothstep(-0.05h, 0.07h, y - i.water.x);
                wet = max(wet, 0.85h * half(STORM) * smoothstep(0.0h, 0.5h, N.y));

                half3 albedo = half3(0.40, 0.335, 0.265) * (0.45h + 0.55h * p.y + 0.5h * p.z) * (0.35h + 0.65h * open);
                albedo = lerp(albedo, albedo * (0.30h + 0.62h * albedo), wet); // wet: darker and richer
                half3 V = half3(normalize(GetCameraPositionWS() - i.ws));
                half3 col = albedo * (SUN_COLOR * saturate(dot(N, SUN_DIR)) * (0.5h + 0.5h * open) + SKY_AMBIENT * (0.6h + 0.4h * N.y) * open);

                // A film of water: sky at low angles, and the sun.
                half inv = 1.0h - saturate(dot(N, V));
                half3 R = reflect(-V, N);
                half film = wet * open * (0.03h + 0.55h * inv * inv * inv * inv);
                col = lerp(col, SkyColor(half3(R.x, abs(R.y), R.z)), film);
                float lobe = saturate(dot(normalize(float3(V) + float3(SUN_DIR)), float3(N)));
                col += SUN_COLOR * (wet * open * 0.55h * half(pow(lobe, 110.0)));

                // Foam clings where the water stands.
                half line_ = (1.0h - smoothstep(0.0h, 0.035h, abs(y - i.water.y - 0.01h))) * smoothstep(0.45h, 0.8h, p.x);
                col = lerp(col, SKY_AMBIENT * 1.2h + SUN_COLOR * 0.18h, 0.45h * line_);
                UNITY_BRANCH
                if (i.under > 0.5h) col = UnderFog(col, i.ws - GetCameraPositionWS());
                return half4(Tone(col), 1.0h);
            }
            ENDHLSL
        }
    }
}
