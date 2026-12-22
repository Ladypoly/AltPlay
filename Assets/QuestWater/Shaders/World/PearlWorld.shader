// Pearls: those that lie in the shell on the bar, and those that a player carries round the left wrist. See WorldParty.cs.
Shader "QuestWater/World/Pearl"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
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
            #include "TouchGlobals.hlsl"
            float _QWBowlShown, _QWPearlsMine;
            struct Attributes { float3 way : POSITION; float2 which : TEXCOORD0; float3 rest : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 n : TEXCOORD0; half3 v : TEXCOORD1; half glow : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = fmod(_Time.y, 628.3185307), i = v.which.x, size;
                float3 at;
                if (v.which.y < 0.5)
                {
                    float falls = saturate(_QWBowlShown - i); // one after another
                    at = TransformObjectToWorld(v.rest);
                    at.y += 0.6 * (1.0 - falls * falls) + _QWParty * (0.09 + 0.035 * sin(2.0 * t + 0.9 * i)); // at the party they float
                    size = 0.036 * step(0.001, falls);
                }
                else
                {
                    float turn = 0.6 * t + i * 0.8975979;
                    at = float3(_QWHand0X, _QWHand0Y, _QWHand0Z) + float3(cos(turn), 0.12 * sin(2.0 * t + i), sin(turn)) * 0.085;
                    size = 0.013 * step(i + 0.5, _QWPearlsMine);
                }
                float3 ws = at + v.way * size;
                o.n = half3(v.way);
                o.v = half3(normalize(GetCameraPositionWS() - ws));
                o.glow = half(0.10 + 0.16 * _QWParty + 0.10 * NIGHT);
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 N = normalize(i.n), V = normalize(i.v), R = reflect(-V, N);
                half edge = 1.0h - saturate(dot(N, V));
                half3 sheen = 0.5h + 0.5h * half3(sin(float3(0.0, 2.1, 4.2) + 5.0 * edge + 2.0 * N.y)); // mother of pearl
                half3 c = lerp(half3(0.80, 0.74, 0.70), sheen, 0.10h + 0.25h * edge);
                half3 lit = c * (SKY_AMBIENT * (0.8h + 0.3h * N.y) + SUN_COLOR * 0.42h * saturate(0.25h + 0.75h * dot(N, SUN_DIR)) + i.glow);
                lit += SkyColor(half3(R.x, abs(R.y), R.z)) * (0.06h + 0.5h * edge * edge * edge) + SUN_COLOR * 0.4h * half(pow(saturate(dot(R, SUN_DIR)), 40.0h));
                return half4(Tone(lit), 1.0h);
            }
            ENDHLSL
        }
    }
}
