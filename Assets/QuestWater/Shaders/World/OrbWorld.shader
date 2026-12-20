// The balls of water: the one on the wand and the one in the air. Solid, so cheap: what shows in them is worked out as a ball of glass
// would bend it, upside down, from the sky and the sea around.
Shader "QuestWater/World/Orb"
{
    Properties { [NoScaleOffset] _Orb("Orb", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" "DisableBatching" = "True" }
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
            #define ORB_LOAD
            #include "Orb.hlsl"
            TEXTURE2D_FLOAT(_Orb);
            float4 OrbAt(int k) { return LOAD_TEXTURE2D_LOD(_Orb, int2(k, 0), 0); }
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 fromEye : TEXCOORD1; nointerpolation half size : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            float3 Waves(float3 n, float t, float much)
            {
                return much * float3(sin(5.0 * n.y + 6.1 * t) + sin(9.0 * n.z - 7.3 * t), sin(5.5 * n.z + 5.2 * t) + sin(8.0 * n.x + 6.7 * t), sin(6.0 * n.x - 5.7 * t) + sin(9.5 * n.y + 7.9 * t));
            }
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int which = v.uv.x > 0.5 ? ORB_FLY : ORB_HAND;
                float4 ball = OrbAt(which);
                float3 speed = OrbAt(which + 1).xyz;
                float r = OrbRadius(ball.w), churn = which == ORB_FLY ? 0.6 : OrbAt(ORB_WAND).w, t = fmod(_Time.y, 628.3185307);
                float pace = length(speed), drawn = min(0.035 * pace, 0.35);
                float3 axis = pace > 0.05 ? speed / pace : float3(0, 1, 0);
                float3 p = v.pos * (1.0 + dot(Waves(v.pos, t, 0.012 + 0.02 * churn), v.pos));
                p += axis * dot(p, axis) * drawn - (p - axis * dot(p, axis)) * 0.4 * drawn;
                float3 ws = ball.xyz + p * (ball.w > 0.0005 ? r : 0.0);
                o.n = normalize(v.pos + Waves(v.pos, t, 0.03 + 0.05 * churn));
                o.fromEye = ws - GetCameraPositionWS();
                o.size = half(r);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 V = half3(-normalize(i.fromEye)), N = half3(normalize(i.n));
                half NV = saturate(dot(N, V)), inv = 1.0h - NV;
                half3 D = normalize(-V - 1.5h * (N - V * NV));
                half3 below = lerp(half3(0.05, 0.27, 0.29), half3(0.24, 0.36, 0.33), saturate(-1.5h * D.y));
                half3 col = lerp(below, SkyColor(half3(D.x, abs(D.y), D.z)), smoothstep(-0.12h, 0.12h, D.y));
                col *= exp(-i.size * NV * half3(0.9, 0.2, 0.16)) * half3(0.86, 0.97, 0.98);
                col += SUN_COLOR * 0.28h * pow(saturate(0.5h - 0.5h * dot(N, SUN_DIR)), 5.0h) * half3(0.6, 1, 0.95); // the sun, gathered on the far side
                half fresnel = 0.02h + 0.98h * inv * inv * inv * inv * inv;
                half3 R = reflect(-V, N);
                col = lerp(col, SkyColor(half3(R.x, abs(R.y), R.z)), fresnel);
                float lobe = saturate(dot(normalize(reflect(normalize(i.fromEye), normalize(i.n))), normalize(float3(SUN_DIR))));
                col += SUN_COLOR * 1.4h * half(pow(lobe, 260.0));
                return half4(Tone(Haze(col, i.fromEye, half(1.0 - exp(-length(i.fromEye) * 0.0016)))), 1.0h);
            }
            ENDHLSL
        }
    }
}
