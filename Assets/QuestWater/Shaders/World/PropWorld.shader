// Everything solid that is not a stone. BAKED: light worked out by WorldLight.cs, as a colour on each point (a: how far the
// wind moves it); the pixel only multiplies it with the texture. Else: things that move, lit as they turn (a: gloss).
Shader "QuestWater/World/Prop"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        [Toggle(BAKED)] _Baked("Light is in the colours", Float) = 0
        [Toggle(POSTS)] _Posts("Wet by waves: the jetty", Float) = 0
        [NoScaleOffset] _Stones("Wet height round each post", 2D) = "black" {}
        [NoScaleOffset] _PatternTex("Pattern", 2D) = "gray" {}
        [Toggle(LEAVES)] _Leaves("Cut out, moved by wind", Float) = 0
        [Toggle(SWAY)] _Sway("Grows in the sand: wind, and follows digging", Float) = 0
        [NoScaleOffset] _QWDig("Sand added or taken", 2D) = "black" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle] _Soft("Soft cut-out edges", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_Soft]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #pragma shader_feature_local BAKED
            #pragma shader_feature_local LEAVES
            #pragma shader_feature_local POSTS
            #pragma shader_feature_local SWAY
            #include "../QuestLook.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            #ifdef SWAY
            #include "Touch.hlsl"
            TEXTURE2D(_QWDig); SAMPLER(sampler_QWDig);
            #endif
            #ifdef POSTS
            #include "StoneConst.hlsl"
            TEXTURE2D_FLOAT(_Stones);
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            #endif
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Tint;
            half _Baked, _Leaves, _Cull, _Soft, _Posts, _Sway;
            CBUFFER_END
            struct Attributes
            {
                float3 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0;
                #ifndef BAKED
                float3 n : NORMAL;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; half4 haze : TEXCOORD2;
                #ifndef BAKED
                half3 n : TEXCOORD3; float3 toEye : TEXCOORD4;
                #endif
                #ifdef POSTS
                float3 ws : TEXCOORD5; half2 water : TEXCOORD6;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.pos);
                #ifdef SWAY
                ws.y += SAMPLE_TEXTURE2D_LOD(_QWDig, sampler_QWDig, DigUV(ws.xz), 0).x * DigInside(ws.xz);
                #endif
                #if defined(LEAVES) || defined(SWAY)
                float t = fmod(_Time.y, 628.3185307); // whole turns of every wave below
                float gust = 0.6 + 0.4 * sin(0.31 * t + 0.1 * ws.x) + 0.9 * STORM;
                ws += v.color.a * gust * float3(0.13 * sin(1.1 * t + 0.5 * ws.z), 0.16 * sin(1.7 * t + 0.9 * ws.x + 0.7 * ws.z), 0.10 * sin(1.3 * t + 0.6 * ws.x));
                #endif
                o.uv = v.uv;
                o.color = v.color;
                #ifdef BAKED
                o.color.rgb *= WEATHER_TINT;
                half3 fire = NIGHT > 0.02 ? 0.3h * FireLight(ws, normalize(half3(FIRE_AT - ws))) : half3(0, 0, 0); // which way it faces is not known any more
                #ifdef SWAY
                fire *= saturate(2.2h * v.color.rgb); // plants have their own colour in the points
                #endif
                o.color.rgb += fire;
                #endif
                #ifdef POSTS
                // a: the post's row in the map, plus one. Read here, not for every pixel: the wet line is smooth.
                o.ws = ws;
                o.water = -9.0h;
                int row = (int)(v.color.a + 0.5) - 1;
                if (row >= 0)
                {
                    float2 way = ws.xz - STONES[row].xz;
                    float x = frac(atan2(way.y, way.x + 1e-5) / 6.2831853) * 64.0 - 0.5, f = x - floor(x);
                    int a = ((int)floor(x) + 64) & 63, b = (a + 1) & 63;
                    o.water = half2(lerp(LOAD_TEXTURE2D_LOD(_Stones, int2(a, row), 0).xy, LOAD_TEXTURE2D_LOD(_Stones, int2(b, row), 0).xy, f));
                }
                #endif
                ws = UnderRoof(ws);
                float3 fromEye = ws - GetCameraPositionWS();
                o.haze = HazeOver(fromEye);
                o.color.rgb *= UnderTint(fromEye);
                #ifndef BAKED
                o.n = half3(TransformObjectToWorldNormal(v.n));
                o.toEye = -fromEye;
                #endif
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half alpha = 1.0h;
                #ifdef LEAVES
                alpha = saturate((t.a - 0.45h) / max(fwidth(t.a), 0.01h) + 0.5h);
                clip(alpha - 0.05h);
                #endif
                half3 col = t.rgb * i.color.rgb;
                #ifndef BAKED
                half3 V = half3(normalize(i.toEye)), N = normalize(i.n);
                col *= _Tint.rgb * (SUN_COLOR * saturate(dot(N, SUN_DIR)) + SKY_AMBIENT * (0.7h + 0.3h * N.y) + (NIGHT > 0.02 ? FireLight(GetCameraPositionWS() - i.toEye, N) : half3(0, 0, 0)));
                half lobe = half(saturate(dot(normalize(float3(V) + float3(SUN_DIR)), float3(N))));
                half inv = 1.0h - saturate(dot(N, V));
                #ifdef LEAVES
                i.color.a = 0.06h; // there it says how much they sway
                #endif
                col += i.color.a * (SUN_COLOR * 0.6h * pow(lobe, 70.0h) + SkyColor(reflect(-V, N)) * (0.04h + 0.5h * inv * inv * inv * inv));
                #endif
                #ifdef POSTS
                // Wet as high as the last waves reached, and foam where the water stands.
                half3 p = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, (i.ws.xz + i.ws.y * float2(0.62, -0.55)) * 1.9).xyz;
                half y = half(i.ws.y) + 0.10h * (p.y - 0.5h);
                half wet = 1.0h - smoothstep(-0.04h, 0.05h, y - i.water.x);
                col *= lerp(1.0h, half3(0.36, 0.37, 0.38), wet);
                half line_ = 1.0h - smoothstep(0.0h, 0.045h, abs(y - i.water.y - 0.01h));
                col = lerp(col, SKY_AMBIENT * 1.2h + SUN_COLOR * 0.18h, 0.6h * line_ * smoothstep(0.45h, 0.75h, p.x));
                #endif
                return half4(Tone(col * i.haze.w + i.haze.rgb), alpha);
            }
            ENDHLSL
        }
    }
}
