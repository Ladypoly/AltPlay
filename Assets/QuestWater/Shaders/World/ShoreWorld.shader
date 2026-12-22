// Sand of the other islands: plain ground, lit like the beach, wet and foamy where the far sea stands at it.
Shader "QuestWater/World/Shore"
{
    Properties { _PatternTex("Foam lace (x), sand tone (y), grain (z)", 2D) = "gray" {}
        _DetailTex("Ripples (xy), caustics (z)", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-3" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 light : TEXCOORD1; half4 haze : TEXCOORD2; float2 sea : TEXCOORD3; half under : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                SwellNow();
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.pos);
                half3 N = half3(TransformObjectToWorldNormal(v.n));
                o.light = SUN_COLOR * saturate(dot(N, SUN_DIR)) + SKY_AMBIENT * (0.7h + 0.3h * N.y);
                SeaSample sea = SeaAt(o.ws.xz);
                sea.height *= FarKeep(o.ws.xz);
                AddTsunami(o.ws.xz, sea);
                o.sea = float2(SEA_LEVEL + sea.height, N.y);
                // From below the slope goes on down to the sea floor that is drawn there; the mesh ends above it.
                o.under = UnderWater() > 0.0 ? 1.0h : 0.0h;
                float3 at = UnderRoof(o.ws);
                if (o.under > 0.5h) at.y -= 3.6 * max(-0.9 - at.y, 0.0);
                float3 fromEye = at - GetCameraPositionWS();
                o.haze = HazeOver(fromEye);
                o.cs = TransformWorldToHClip(at);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 a = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.ws.xz * 0.9).xyz, b = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.ws.zx * 0.13).xyz;
                half3 sand = half3(0.60, 0.47, 0.32) * (0.60h + 0.28h * a.y + 0.24h * b.y + 0.26h * (a.z - 0.5h));
                half over = half(i.ws.y - i.sea.x) + 0.12h * (b.y - 0.5h);
                sand *= lerp(half3(0.52, 0.50, 0.50), half3(1, 1, 1), smoothstep(0.14h, 0.3h, over + 0.06h * half(i.sea.x)));
                // Higher up, on the mountain: grass, and bare rock where it is steep.
                half up = half(i.ws.y) + 2.2h * (b.y - 0.5h) + 0.8h * (a.y - 0.5h);
                half3 grass = lerp(half3(0.085, 0.15, 0.035), half3(0.20, 0.26, 0.07), saturate(0.15h + 0.9h * b.y * (0.6h + 0.8h * a.z)));
                half3 rock = half3(0.30, 0.265, 0.22) * (0.45h + 0.5h * a.y + 0.6h * b.z);
                sand = lerp(sand, lerp(rock, grass, smoothstep(0.70h, 0.80h, half(i.sea.y) + 0.12h * (b.y - 0.5h))), smoothstep(2.0h, 3.1h, up));
                half3 col = sand * i.light;
                UNITY_BRANCH
                if (i.under > 0.5h)
                {
                    // No foam from below, and the same floor as in QuestBeach.hlsl, so that the one goes over into the other.
                    float2 xz = i.ws.xz;
                    half3 ground = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, xz * 0.47).xyz, wide = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, xz * 0.043).xyz;
                    half net = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, xz * 0.22 + (wide.xy - 0.5h) * 0.1 + SwellClock() * (47.0 / 3600.0)).z;
                    net *= SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, xz.yx * 0.17 - SwellClock() * (33.0 / 3600.0)).z + 0.35h;
                    half3 c = half3(0.30, 0.27, 0.20) * (0.72h + 0.42h * ground.y + 0.3h * (ground.z - 0.5h));
                    c *= 1.0h - 0.6h * smoothstep(0.5h, 0.72h, wide.x * 0.6h + wide.y * 0.4h + 0.12h * (ground.x - 0.5h)) * half(smoothstep(-0.5, -1.2, i.ws.y));
                    c *= SKY_AMBIENT + SUN_COLOR * (0.25h + 1.7h * net);
                    col = lerp(c, col, smoothstep(-0.1h, 0.3h, over));
                    return half4(Tone(UnderFog(col, i.ws - GetCameraPositionWS())), 1.0h);
                }
                half foam = (1.0h - smoothstep(0.02h, 0.13h, over)) * smoothstep(0.3h, 0.65h, a.x + 0.35h * (1.0h - smoothstep(0.0h, 0.06h, over)));
                col = lerp(col, SKY_AMBIENT * 1.25h + SUN_COLOR * 0.2h, 0.85h * foam);
                return half4(Tone(col * i.haze.w + i.haze.rgb), 1.0h);
            }
            ENDHLSL
        }
    }
}
