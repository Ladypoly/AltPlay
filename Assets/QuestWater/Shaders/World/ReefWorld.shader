// The reef: rock, coral, weed, sand and clams, seen only from under water. Its light comes from above and dances; what it is made of is told by
// the colours on its points (a: how many metres the swell sways it) and by how rough it is.
Shader "QuestWater/World/Reef"
{
    Properties
    {
        _PatternTex("Pattern", 2D) = "gray" {}
        _DetailTex("Detail", 2D) = "gray" {}
        [Toggle(SAND)] _Sand("The floor", Float) = 0
        [Toggle(CLAM)] _Clam("Lids and pearls", Float) = 0
        [Toggle(THIN)] _Thin("Seen from both sides", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #pragma shader_feature_local SAND
            #pragma shader_feature_local CLAM
            #pragma shader_feature_local THIN
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            #include "TouchGlobals.hlsl"
            #include "ReefConst.hlsl"
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            float _QWPearlMask; // a bit for each pearl that is taken
            CBUFFER_START(UnityPerMaterial)
            float4 _PatternTex_ST, _DetailTex_ST;
            half _Sand, _Clam, _Thin, _Cull;
            CBUFFER_END
            struct Attributes
            {
                float3 pos : POSITION; half3 n : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0;
                #ifdef CLAM
                float4 hinge : TEXCOORD1; // the place it turns about, and which clam
                float4 axis : TEXCOORD2;  // what it turns about, and 1 for a pearl
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half4 color : TEXCOORD1; half4 n : TEXCOORD2; half4 haze : TEXCOORD3;
                #ifdef CLAM
                half pearl : TEXCOORD4;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = v.pos;
                half3 n = v.n;
                float t = SwellClock(); // the same for all players, and turns below are whole ones in its hour
                #ifdef CLAM
                // It opens to whoever comes near, and breathes.
                float open = smoothstep(5.0, 2.4, distance(float3(_QWMeX, _QWMeY, _QWMeZ), v.hinge.xyz));
                if (v.axis.w > 0.5)
                {
                    bool gone = (((int)(_QWPearlMask + 0.5) >> (int)(v.hinge.w + 0.5)) & 1) == 1;
                    ws = v.hinge.xyz + (ws - v.hinge.xyz) * (gone ? 0.0 : 1.0);
                    o.pearl = 1.0h;
                }
                else
                {
                    float turn = -(lerp(0.10, 0.85, open) + 0.035 * sin(t * (6.2831853 * 640.0 / 3600.0) + v.hinge.w * 1.7)), s = sin(turn), c = cos(turn);
                    float3 k = v.axis.xyz, p = ws - v.hinge.xyz;
                    ws = v.hinge.xyz + p * c + cross(k, p) * s + k * dot(k, p) * (1.0 - c);
                    n = half3(n * c + cross(k, float3(n)) * s + k * dot(k, float3(n)) * (1.0 - c));
                }
                #endif
                #ifndef SAND
                float surge = t * (6.2831853 / 3600.0) * 620.0 + 0.35 * ws.x + 0.22 * ws.z; // to and fro with the swell overhead, all of it together
                ws += v.color.a * float3(sin(surge) + 0.35 * sin(surge * 2.0 + ws.z), -0.25 * abs(sin(surge)), 0.7 * sin(surge + 1.1) + 0.3 * sin(surge * 3.0 + ws.x));
                #endif
                o.ws = ws;
                o.n = half4(n, v.uv.x);
                o.color = v.color;
                float3 fromEye = ws - GetCameraPositionWS();
                o.haze = HazeOver(fromEye);
                o.color.rgb *= UnderTint(fromEye);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 fromEye = i.ws - GetCameraPositionWS();
                float2 xz = i.ws.xz + i.ws.y * float2(0.3, -0.4); // the light comes in at a slant
                float t = SwellClock();
                #ifdef SAND
                // As the floor all round it, see QuestBeach.hlsl.
                xz = i.ws.xz;
                half3 ground = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, xz * 0.47).xyz;
                half3 wide = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, xz * 0.043).xyz;
                #endif
                half net = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, xz * 0.22 + t * (47.0 / 3600.0)).z;
                net *= SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, xz.yx * 0.17 - t * (33.0 / 3600.0)).z + 0.35h;
                net = lerp(net, 0.34h, 0.55h * half(saturate((-1.0 - i.ws.y) / 5.0))); // softer the deeper
                #ifdef SAND
                half rim = half(smoothstep(12.0, 19.3, length(xz - REEF_AT))); // bright in the basin, and out at its rim no other than the open floor
                half3 c = lerp(half3(0.42, 0.37, 0.27), half3(0.30, 0.27, 0.20), rim) * i.color.rgb * (0.72h + 0.42h * ground.y + 0.3h * (ground.z - 0.5h));
                c *= 1.0h - (0.35h + 0.25h * rim) * smoothstep(0.5h, 0.72h, wide.x * 0.6h + wide.y * 0.4h + 0.12h * (ground.x - 0.5h));
                c *= SKY_AMBIENT + SUN_COLOR * (0.25h + 1.7h * net) * lerp(saturate(0.4h + 0.6h * normalize(i.n.xyz).y), 1.0h, rim);
                #else
                half3 N = normalize(i.n.xyz), V = half3(normalize(-fromEye));
                #ifdef THIN
                N *= dot(N, V) < 0.0h ? -1.0h : 1.0h;
                #endif
                half3 p = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, (i.ws.xz + i.ws.y * float2(0.62, -0.55)) * 1.7).xyz;
                half3 c = i.color.rgb * (1.0h + i.n.w * (0.9h * (p.y - 0.5h) + 0.5h * (p.x - 0.5h)));
                half above = saturate(0.35h + 0.65h * N.y), edge = 1.0h - saturate(dot(N, V));
                half3 light = SKY_AMBIENT * (0.75h + 0.35h * N.y) + SUN_COLOR * above * (0.26h + 1.05h * net);
                c = c * light + i.color.rgb * edge * edge * 0.28h * (SKY_AMBIENT + SUN_COLOR * 0.2h); // light also comes through its rim
                c += i.color.rgb * NIGHT * 0.35h * (0.4h + 0.6h * edge); // and at night it glows
                #ifdef CLAM
                if (i.pearl > 0.5h)
                {
                    half gleam = 0.75h + 0.25h * half(sin(t * (6.2831853 * 1500.0 / 3600.0)));
                    c = lerp(c, half3(0.75, 0.78, 0.86) * light + half3(0.30, 0.16, 0.26) * edge, 0.6h) + half3(0.34, 0.36, 0.40) * gleam * (0.35h + edge * edge);
                }
                #endif
                #endif
                return half4(Tone(max(c, 0.0h) * i.haze.w + i.haze.rgb), 1.0h);
            }
            ENDHLSL
        }
    }
}
