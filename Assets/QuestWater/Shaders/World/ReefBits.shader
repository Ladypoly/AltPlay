// What floats in the water of the reef: shafts of light, strings of bubbles, dust before the eyes, and the glitter where a pearl was taken.
// Quads whose corners are only told apart; all else is worked out here.
Shader "QuestWater/World/ReefBits"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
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
            #include "../QuestLook.hlsl"
            #include "ReefConst.hlsl"
            float _QWPearlX, _QWPearlY, _QWPearlZ, _QWPearlAt;
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; half kind : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            float4 Chance(float s) { return frac(sin(s * float4(12.99, 78.23, 37.72, 53.11) + float4(1, 2, 3, 4)) * 43758.5453); }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 r = Chance(v.seed.x);
                float3 eye = GetCameraPositionWS(), mid = MiddleEye(), at;
                float2 size;
                float3 up = float3(0, 1, 0);
                float t = _Time.y;
                o.uv = v.uv;
                o.kind = half(v.seed.y);
                half3 light = SKY_AMBIENT + SUN_COLOR * 0.35h;
                if (v.seed.y < 0.5) // a shaft: from the surface down, leaning with the sun
                {
                    float turn = 6.2831853 * r.x, away = 3.0 + 13.0 * sqrt(r.y);
                    at = float3(REEF_AT.x + away * cos(turn) + 0.8 * sin(t * 0.11 + 9.0 * r.z), -3.4, REEF_AT.y + away * sin(turn) + 0.8 * cos(t * 0.09 + 7.0 * r.w));
                    up = normalize(float3(0.24, 1.0, -0.32));
                    size = float2(0.35 + 0.8 * r.z, 3.6);
                    float glow = 0.55 + 0.45 * sin(t * (0.25 + 0.3 * r.w) + 20.0 * r.x);
                    glow *= smoothstep(1.5, 5.0, distance(eye.xz, at.xz)) * exp(-distance(eye, at) * UNDER_THICK);
                    o.color = half4(SUN_COLOR * half3(0.55, 0.95, 1.0) * half(0.075 * glow), 0);
                }
                else if (v.seed.y < 1.5) // a bubble, in one of some strings
                {
                    float4 q = Chance(floor(r.x * 7.0) + 40.0);
                    float2 from = REEF_AT + (4.0 + 10.0 * q.y) * float2(cos(6.2831853 * q.x), sin(6.2831853 * q.x));
                    float bed = ReefBed(from) + 0.2, high = -bed, rise = frac(t * 0.55 / high + r.y);
                    at = float3(from.x, bed + rise * high, from.y) + 0.10 * float3(sin(t * 3.1 + 30.0 * r.z), 0, cos(t * 2.7 + 30.0 * r.w)) * (0.4 + rise);
                    size = (0.012 + 0.022 * r.w) * (0.7 + 0.6 * rise) * float2(1.1, 0.9) * smoothstep(0.0, 0.03, rise) * smoothstep(1.0, 0.97, rise);
                    o.color = half4(light * 0.8h, 0.25h) * half(exp(-distance(eye, at) * UNDER_THICK));
                }
                else if (v.seed.y < 2.5) // dust, always round the eyes
                {
                    const float box = 7.0;
                    at = mid + (frac(r.xyz + (0.12 * t * float3(r.w - 0.5, 0.25, r.x - 0.5) - mid) / box) - 0.5) * box;
                    float away = distance(at, mid);
                    size = 0.0035 + 0.0045 * r.w;
                    o.color = half4(light, 0.3h) * half(0.42 * smoothstep(0.4, 1.0, away) * smoothstep(3.5, 2.4, away));
                }
                else // a pearl was taken
                {
                    float age = t - _QWPearlAt, turn = 6.2831853 * r.x;
                    at = float3(_QWPearlX, _QWPearlY, _QWPearlZ) + (float3(cos(turn) * (0.3 + r.y), 0.5 + 1.4 * r.z, sin(turn) * (0.3 + r.y)) * (1.0 - exp(-2.2 * max(age, 0.0))) * 0.6 + float3(0, 0.22 * age, 0));
                    float shows = age > 0.0 && age < 2.2 ? 1.0 - age / 2.2 : 0.0;
                    size = shows * (0.010 + 0.030 * r.w);
                    o.color = half4(half3(1.0, 0.86, 0.95) * half(0.6 + 0.9 * r.y), 0.1h) * half(shows);
                }
                float3 ahead = normalize(at - eye), side = normalize(cross(up, ahead));
                if (v.seed.y > 0.5) up = cross(ahead, side);
                float3 ws = at + side * (v.uv.x * size.x) + up * (v.uv.y * size.y);
                o.color.rgb = half3(Tone(o.color.rgb));
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half2 p = half2(i.uv);
                half far = length(p), shape;
                if (i.kind < 0.5h) { half s = 1.0h - p.x * p.x; shape = s * s * saturate(0.5h + 0.5h * p.y) * saturate((1.0h - p.y) * 6.0h); }
                else if (i.kind < 1.5h) shape = saturate((1.0h - far) * 6.0h) * (0.18h + 0.8h * far * far * far + 1.2h * saturate(1.0h - 5.0h * length(p - half2(-0.35h, 0.4h))));
                else shape = saturate(1.0h - far * far);
                return i.color * shape;
            }
            ENDHLSL
        }
    }
}
