// The end of a frost crystal: a flash, splinters that fly, a ring of frost, bands of northern lights that wind up into the sky with stars about them,
// and snow for a while. All of it worked out from the seconds since it burst, by the clock that all share.
Shader "QuestWater/World/Burst"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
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
            float _QWBurst;
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half2 uv : TEXCOORD0; half4 colour : TEXCOORD1; half kind : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            float4 Chance(float s) { return frac(sin(s * float4(12.99, 78.23, 37.72, 53.11) + float4(1, 2, 3, 4)) * 43758.5453); }
            half3 Aurora(half x) { return x < 0.5h ? lerp(half3(0.15, 1.0, 0.62), half3(0.2, 0.75, 1.0), x * 2.0h) : lerp(half3(0.2, 0.75, 1.0), half3(0.72, 0.35, 1.0), x * 2.0h - 1.0h); }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = fmod(SwellClock() - _QWBurst + 3600.0, 3600.0);
                float4 r = Chance(v.seed.x);
                float turn = 6.2831853 * r.y, kind = v.seed.y, spin = turn;
                float3 at = 0;
                float2 size = 0;
                half4 colour = 0;
                bool band = kind > 4.5;
                half3 light = SUN_COLOR * 0.4h + SKY_AMBIENT + 0.15h;
                if (kind < 0.5) // splinters
                {
                    float3 way = normalize(float3(cos(turn), 0.25 + 1.3 * r.z, sin(turn)));
                    at = way * (3.0 + 6.5 * r.w) * (1.0 - exp(-1.6 * t)) / 1.6 - float3(0, 3.2 * t * t, 0);
                    size = float2(0.028, 0.13 + 0.14 * r.x) * step(t, 1.9) * (1.0 - 0.4 * t);
                    spin += t * (5.0 + 9.0 * r.z);
                    colour = half4(half3(0.75, 0.93, 1.0) * light * half(0.8 + 0.9 * pow(abs(cos(spin)), 6.0)), 0.9);
                }
                else if (kind < 1.5) // stars that wind up
                {
                    float u = t - 0.15 - 1.5 * r.x, life = 3.6 + 1.4 * r.z, part = saturate(u / life);
                    float wide = 0.25 + 2.4 * sqrt(part) * (0.55 + 0.6 * r.w), a = turn + 5.5 * part * (1.0 + 0.4 * r.z);
                    at = float3(cos(a) * wide, 12.0 * pow(part, 0.8), sin(a) * wide);
                    size = (0.08 + 0.17 * r.w * r.w) * (u > 0.0 ? sin(3.14159 * sqrt(part)) : 0.0) * (0.75 + 0.35 * sin(t * 13.0 + turn));
                    colour = half4(Aurora(half(saturate(part * 1.1))) * 1.35h, 0.0);
                }
                else if (kind < 2.5) // the ring
                {
                    float away = 9.5 * (1.0 - exp(-2.1 * t)) * (0.72 + 0.4 * r.x);
                    at = float3(cos(turn) * away, (1.7 * r.z - 0.9) * saturate(0.3 + 1.5 * t) , sin(turn) * away);
                    size = (0.10 + 0.22 * r.w * r.w) * (1.0 + 1.6 * t);
                    // Nobody gets it in the face.
                    half off = half(smoothstep(0.8, 3.0, distance(TransformObjectToWorld(at), GetCameraPositionWS())));
                    colour = half4(0.80, 0.94, 1.0, 1.0) * half4(light, 1) * half(0.34 * saturate(1.7 - t) * saturate(t * 12.0)) * off;
                }
                else if (kind < 3.5) // the flash
                {
                    size = 0.9 + 4.0 * t;
                    colour = half4(0.75, 0.93, 1.0, 0.0) * half(1.6 * saturate(1.0 - t / 0.45) * saturate(1.0 - t / 0.45));
                }
                else if (band) // three, of 40 pieces each
                {
                    float n = v.seed.x - 1.0, which = floor(n / 40.0), p = (n - 40.0 * which + 0.5 + 0.5 * v.uv.x) / 40.0;
                    float head = 1.9 * (1.0 - exp(-0.62 * max(t - 0.05 - 0.12 * which, 0.0))), u = head - 0.85 * (1.0 - p); // where on its way this piece is
                    float on = saturate(u), wide = 0.15 + 3.4 * pow(on, 0.7), a = 2.0943951 * which + 8.5 * on + 0.35 * sin(5.0 * on + 1.7 * t);
                    at = float3(cos(a) * wide, 13.0 * on * on + 1.2 * on + 0.25 * sin(9.0 * on - 2.3 * t + which), sin(a) * wide);
                    at.y += v.uv.y * (0.08 + 1.25 * on) * smoothstep(0.0, 0.25, p);
                    float3 look = normalize(TransformObjectToWorld(at) - GetCameraPositionWS());
                    float seen = smoothstep(0.02, 0.45, abs(dot(look, float3(cos(a), 0.0, sin(a))))); // gone where one looks along it
                    colour = half4(Aurora(half(saturate(on * 0.8 + 0.12 * which + 0.12 * v.uv.y))), 0.35)
                        * half(0.95 * seen * smoothstep(0.0, 0.45, p) * smoothstep(1.0, 0.9, p) * step(0.001, u) * smoothstep(1.0, 0.5, u) * saturate((5.5 - t) * 0.7));
                }
                else // snow
                {
                    float u = t - 0.8 - 5.0 * r.x, away = 11.0 * sqrt(r.w);
                    at = float3(cos(turn) * away + 0.4 * sin(1.3 * u + turn), 7.5 - 1.25 * u, sin(turn) * away + 0.4 * cos(1.1 * u + turn));
                    size = (0.025 + 0.035 * r.z) * (u > 0.0 ? 1.0 : 0.0) * smoothstep(-2.0, -0.6, at.y) * saturate(12.0 - t) * smoothstep(7.5, 6.6, at.y);
                    spin += u;
                    colour = half4(half3(0.95, 0.98, 1.0) * light, 0.9);
                }
                if (band) size = 0;
                float3 ws = TransformObjectToWorld(at), eye = GetCameraPositionWS(), ahead = normalize(ws - eye), side = normalize(cross(float3(0, 1, 0), ahead)), up = cross(ahead, side);
                float c = cos(spin), s = sin(spin);
                float2 q = v.uv * size;
                if (kind < 1.5 || kind > 3.5 && !band) q = float2(c * q.x - s * q.y, s * q.x + c * q.y);
                o.cs = TransformWorldToHClip(ws + side * q.x + up * q.y);
                o.uv = half2(v.uv);
                o.kind = half(kind);
                o.colour = half4(Tone(colour.rgb), colour.a);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half2 a = abs(i.uv);
                half far = length(i.uv), shape;
                if (i.kind > 4.5h) { shape = saturate((1.0h - a.y) * 1.4h) * (i.uv.y < 0.0h ? 1.0h : 1.0h - 0.55h * a.y); }
                else if (i.kind < 0.5h) shape = saturate((1.0h - a.x - a.y) * 6.0h);
                else if (i.kind < 1.5h) shape = saturate(0.03h / (a.x * a.y + 0.02h) - 0.14h) * saturate(1.0h - far);
                else if (i.kind < 3.5h) shape = saturate(1.0h - far) * saturate(1.0h - far);
                else shape = saturate((0.24h - a.x * a.y - 0.16h * far * far) * 12.0h);
                return i.colour * shape;
            }
            ENDHLSL
        }
    }
}
