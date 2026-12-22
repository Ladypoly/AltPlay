// The party of the seven pearls: fireworks over the sea, a fountain of light at the bowl; and the beam that shows the way there to whoever
// carries pearls. All of it is worked out from the clock that all share, so everybody sees the same. It only adds light.
Shader "QuestWater/World/Party"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+6" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcColor
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            #define EVERY 0.8   // seconds from burst to burst, ShellEvery in WorldParty.cs
            #define SHELLS 9.0
            #define SPARKS 96.0
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half2 uv : TEXCOORD0; half4 colour : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float4 Chance(float s) { return frac(sin(s * float4(12.99, 78.23, 37.72, 53.11) + float4(1, 2, 3, 4)) * 43758.5453); }
            half3 Hue(float x) { return half3(saturate(0.55 + 0.75 * cos(6.2831853 * (x + float3(0.0, 0.67, 0.33))))); }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float n = v.seed.x - 1.0, kind = v.seed.y, t = fmod(_Time.y, 1256.6370614);
                float4 r = Chance(v.seed.x);
                float3 at = TransformObjectToWorld(float3(0, 0, 0)), along = float3(0, 1, 0), eye = GetCameraPositionWS();
                float2 size = 0;
                half3 colour = 0;
                half round_ = 1.0h;
                if (kind < 1.5)
                {
                    bool climbs = kind > 0.5;
                    float m = climbs ? n - SHELLS * SPARKS : n, of = climbs ? 6.0 : SPARKS;
                    float shell = floor(m / of + 0.001), j = m - of * shell, all = EVERY * SHELLS;
                    float clock = SwellClock() - EVERY * shell + 3600.0, turn = floor(clock / all), age = clock - all * turn;
                    if (climbs) turn += 1.0;
                    turn = fmod(turn, 500.0); // as many go into the clock's hour
                    float4 q = Chance(1.0 + shell + SHELLS * turn), w = Chance(700.0 + shell + SHELLS * turn);
                    float3 burst = float3(-5.0 + 84.0 * (q.x - 0.5), 24.0 + 14.0 * q.y, -46.0 - 22.0 * q.z);
                    if (climbs)
                    {
                        float u = saturate((age - all + 1.7 - 0.05 * j) / 1.7);
                        at = float3(burst.x + 1.5 * (1.0 - u) * (q.w - 0.5), burst.y * (1.0 - (1.0 - u) * (1.0 - u)), burst.z);
                        size = float2(0.32, 1.1) * (1.0 - 0.13 * j) * step(0.001, u);
                        colour = half3(1.6, 0.9, 0.35) * half(1.0 - 0.14 * j);
                    }
                    else
                    {
                        float type = floor(w.x * 4.0), life = type > 2.5 ? 3.6 : 2.7, a = 2.3999632 * j, u = 1.0 - 2.0 * (j + 0.5) / SPARKS;
                        float ring = sqrt(1.0 - u * u), fast = 25.0 * (0.92 + 0.16 * r.x), falls = 1.1;
                        float3 way = float3(ring * cos(a), u, ring * sin(a));
                        half3 one = Hue(w.y) * 1.7h, two = Hue(w.y + 0.33 + 0.3 * w.z) * 1.7h;
                        if (type < 0.5) // a ball in a ball
                        {
                            bool inner = j > 63.5;
                            if (inner) { a = 2.3999632 * (j - 64.0); u = 1.0 - 2.0 * (j - 63.5) / 32.0; } else u = 1.0 - 2.0 * (j + 0.5) / 64.0;
                            ring = sqrt(1.0 - u * u);
                            way = float3(ring * cos(a), u, ring * sin(a));
                            fast *= inner ? 0.5 : 1.0;
                            colour = inner ? two : one;
                        }
                        else if (type < 1.5) // a ring, and something in the middle of it
                        {
                            float b = 6.2831853 * j / 72.0, lean = 1.9 * w.w - 0.95;
                            if (j < 71.5) { way = float3(cos(b), sin(b) * cos(lean), sin(b) * sin(lean)); fast = 25.0; colour = one; }
                            else { fast *= 0.35; colour = two; }
                        }
                        else if (type < 2.5) // a palm, for this is an island
                        {
                            float arm = floor(j / 12.0 + 0.001), p = (j - 12.0 * arm + 1.0) / 12.0, b = 0.7853982 * arm + 6.2831853 * w.w;
                            way = normalize(float3(cos(b), 0.95, sin(b)));
                            fast = 28.0 * p;
                            falls = 2.3;
                            colour = lerp(half3(1.7, 1.0, 0.3), half3(0.4, 1.7, 0.45), half(p));
                        }
                        else { fast *= 0.8; falls = 1.5; colour = half3(1.8, 1.05, 0.32); } // a willow of gold
                        float gone = age / life, far = 1.0 - exp(-1.9 * age);
                        at = burst + way * (fast * far / 1.9) - float3(0, falls * age * age, 0);
                        along = way * fast * (1.0 - far) - float3(0, 2.0 * falls * age, 0);
                        float twinkle = gone < 0.55 ? 1.0 : 0.55 + 0.45 * sin(30.0 * age + 6.2831853 * r.z);
                        size = float2(0.5, 0.55 + 0.15 * length(along)) * step(gone, 1.0) * sqrt(saturate(1.0 - gone));
                        colour = (colour + 1.5h * half(exp(-7.0 * age))) * half(saturate(1.6 * (1.0 - gone)) * twinkle);
                    }
                    colour *= half(_QWParty);
                    size *= step(0.01, _QWParty) * (1.0 + 0.012 * max(distance(eye, at) - 60.0, 0.0));
                }
                else if (kind < 2.5) // the fountain
                {
                    float life = 1.5 + 0.6 * r.x, age = frac(t / life + r.y) * life, a = 6.2831853 * r.z, fast = 0.45 + 0.5 * r.w;
                    along = float3(cos(a) * fast, 2.6 - 3.6 * age, sin(a) * fast);
                    at += float3(cos(a) * fast * age, 0.25 + 2.6 * age - 1.8 * age * age, sin(a) * fast * age);
                    size = float2(0.012, 0.024) * smoothstep(0.0, 0.1, age) * saturate((life - age) * 2.0);
                    colour = Hue(r.x + 0.1 * t) * half(1.6 * _QWParty);
                }
                else if (kind < 3.5) // the beam
                {
                    float off = distance(eye.xz, at.xz);
                    at.y += 8.0;
                    size = float2(0.35 + 0.012 * min(off, 80.0), 8.0);
                    colour = half3(1.5, 1.05, 1.15) * half((0.95 + 0.15 * sin(2.0 * t)) * smoothstep(1.2, 7.0, off));
                    round_ = 0.0h;
                }
                else // glitter over the bowl
                {
                    float age = frac(t * 0.5 + r.y), a = 6.2831853 * r.z + t;
                    at += float3(cos(a) * 0.2 * r.w, 0.15 + 0.6 * age, sin(a) * 0.2 * r.w);
                    size = 0.014 * sin(3.14159 * age) * (0.7 + 0.3 * sin(9.0 * t + a));
                    colour = half3(1.3, 1.05, 1.15);
                }
                float3 ahead = normalize(at - eye);
                if (round_ < 0.5h) ahead = normalize(float3(ahead.x, 0.0, ahead.z));
                float3 up = along - ahead * dot(along, ahead);
                up = dot(up, up) > 1e-6 ? normalize(up) : float3(0, 1, 0);
                float3 side = normalize(cross(up, ahead));
                o.cs = TransformWorldToHClip(at + side * (v.uv.x * size.x) + up * (v.uv.y * size.y));
                o.uv = half2(v.uv);
                o.colour = half4(colour, round_);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half dotted = saturate(1.0h - length(i.uv)), column = saturate(1.0h - abs(i.uv.x));
                half shape = i.colour.a > 0.5h ? dotted * (0.6h + 1.6h * dotted * dotted) : column * column * saturate(0.5h - 0.5h * i.uv.y);
                return half4(1.0h - exp(-1.3h * i.colour.rgb * shape), 1.0h);
            }
            ENDHLSL
        }
    }
}
