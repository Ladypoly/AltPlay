// Notes that rise from the ukulele: one for each strum, for a good two seconds. WorldUkulele.cs says where and when each began.
Shader "QuestWater/World/Notes"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+2" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            float4 _QWNote0, _QWNote1, _QWNote2, _QWNote3, _QWNote4, _QWNote5; // place, and when on the shared clock
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : TEXCOORD1; half pair : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int n = (int)(v.pos.z + 0.5);
                float4 all[6] = { _QWNote0, _QWNote1, _QWNote2, _QWNote3, _QWNote4, _QWNote5 };
                float4 note = all[n];
                float age = SwellClock() - note.w, part = age / 2.2;
                if (note.w <= 0.0 || part <= 0.0 || part >= 1.0) return o; // no size: not drawn
                float turn = n * 2.399963 + 3.0 * frac(note.w * 0.37);
                float3 p = note.xyz + float3(0.0, 0.42 * age - 0.05 * age * age, 0.0) + (0.10 * age + 0.03 * sin(3.1 * age + n)) * float3(cos(turn), 0.0, sin(turn));
                float3 toEye = GetCameraPositionWS() - p;
                float3 right = normalize(cross(float3(0, 1, 0), toEye)), top = normalize(cross(toEye, right));
                float size = 0.052 * smoothstep(0.0, 0.12, part), s, c;
                sincos(0.22 * sin(2.3 * age + n), s, c);
                p += size * ((v.pos.x * c - v.pos.y * s) * right + (v.pos.x * s + v.pos.y * c) * top);
                o.cs = TransformWorldToHClip(p);
                o.uv = v.pos.xy;
                o.pair = n % 3 == 1 ? 1.0 : 0.0;
                half3 tint = n % 3 == 0 ? half3(1.0, 0.80, 0.36) : n % 3 == 1 ? half3(0.42, 0.90, 0.84) : half3(1.0, 0.55, 0.46);
                o.colour = half4(tint, 1.0 - smoothstep(0.55, 1.0, part));
                return o;
            }
            float Head(float2 p) { p = float2(0.94 * p.x + 0.34 * p.y, 0.94 * p.y - 0.34 * p.x); return (length(p * float2(1.0, 1.45)) - 0.27) * 0.8; }
            float Bar(float2 p, float2 a, float2 b, float r) { p -= a; b -= a; return length(p - b * saturate(dot(p, b) / dot(b, b))) - r; }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv;
                float d;
                if (i.pair > 0.5)
                    d = min(min(min(Head(p - float2(-0.48, -0.62)), Head(p - float2(0.42, -0.50))), min(Bar(p, float2(-0.26, -0.55), float2(-0.26, 0.58), 0.05), Bar(p, float2(0.64, -0.43), float2(0.64, 0.70), 0.05))), Bar(p, float2(-0.24, 0.55), float2(0.62, 0.67), 0.11));
                else
                    d = min(min(Head(p - float2(-0.16, -0.60)), Bar(p, float2(0.06, -0.52), float2(0.06, 0.74), 0.05)), min(Bar(p, float2(0.08, 0.68), float2(0.42, 0.26), 0.075), Bar(p, float2(0.42, 0.26), float2(0.38, -0.02), 0.05)));
                half inside = saturate(0.5 - d / max(fwidth(d), 1e-4)), rim = saturate(0.5 - (d - 0.07) / max(fwidth(d), 1e-4));
                half a = rim * i.colour.a;
                return half4(lerp(half3(0.10, 0.06, 0.04), i.colour.rgb, inside) * a, a);
            }
            ENDHLSL
        }
    }
}
