// The plane that a coconut has hit: a fireball, two halves of the nut, flame and smoke behind it, the splash where it falls into the sea, steam above it.
// Few and big pictures out of one small sheet (Textures/Fx.png, made by Art/make_fx.py): 4 x 2 cells.
// All of it worked out from the seconds since the hit; its way is the same as in WorldPlane.cs, and so are these numbers.
Shader "QuestWater/World/PlaneSmoke"
{
    Properties { _MainTex ("Sheet of effects", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+4" }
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
            #define EVERY 450.0
            #define TURNS 20.0
            #define ROUNDS 3.0
            #define PACE 15.0
            #define WIDE 36.0
            #define HIGH 22.0
            #define MIDDLE float2(-30.0, -52.0)
            #define FALLS 3.4
            #define DROP 1.9
            #define PUFFS 22.0
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _QWPlaneAt, _QWPlaneHit;
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float4 Chance(float s) { return frac(sin(s * float4(12.99, 78.23, 37.72, 53.11) + float4(1, 2, 3, 4)) * 43758.5453); }

            float3 PlaneAt(float since)
            {
                float spin = PACE / WIDE, u = _QWPlaneHit + since, turned = clamp(u, TURNS, TURNS + ROUNDS * 6.2831853 / spin), a = 1.5707963 + spin * (turned - TURNS), on = (u - turned) * PACE;
                return float3(MIDDLE.x + WIDE * cos(a) - on * sin(a), HIGH + 0.5 * sin(0.8 * u) - DROP * since * since, MIDDLE.y + WIDE * sin(a) + on * cos(a));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = fmod(SwellClock() - _QWPlaneAt + 7200.0, EVERY) - _QWPlaneHit;
                float4 r = Chance(v.seed.x);
                float turn = 6.2831853 * r.y, kind = v.seed.y, spin = 0.0, foot = 0.0, side_ = r.z > 0.5 ? 1.0 : -1.0;
                float3 at = 0;
                float2 size = 0, cell = 0;
                half4 colour = 0; // light on the picture, and how much of it covers
                half3 light = SUN_COLOR * 0.4h + SKY_AMBIENT + 0.15h;
                float3 wind = float3(0.5, 0.35, 0.8);
                if (kind < 0.5) // smoke, all along its fall
                {
                    float born = FALLS * v.seed.x / PUFFS, u = t - born, life = 4.5 + 3.0 * r.x, part = saturate(u / life);
                    at = PlaneAt(born) + float3(r.z - 0.5, r.w - 0.5, r.x - 0.5) * (0.5 + 2.0 * part) + wind * u;
                    size = (1.1 + 3.6 * sqrt(part) * (0.75 + 0.5 * r.w)) * step(0.0, u) * step(u, life);
                    cell = float2(floor(r.w * 2.99), 1.0);
                    spin = (r.y - 0.5) * 0.9 + 0.12 * u * side_;
                    half fresh = half(saturate(1.0 - u * 1.8));
                    colour = half4(lerp(half3(0.20, 0.19, 0.19), half3(0.62, 0.62, 0.64), half(part)) * light * 1.25h + half3(1.5, 0.50, 0.08) * fresh * fresh, 0.92 * (1.0 - part) * (1.0 - part) * saturate(u * 10.0));
                }
                else if (kind < 1.5) // the fireball, and the flame that it drags behind it
                {
                    cell = float2(0.0, 0.0);
                    if (v.seed.x < PUFFS + 1.5)
                    {
                        float late = t - 0.07 * (v.seed.x - PUFFS), x = saturate(late / 0.55);
                        at = PlaneAt(0.5 * t) + float3(cos(turn), r.z, sin(turn)) * 0.7;
                        size = (1.6 + 3.6 * sqrt(x)) * step(0.0, late) * step(late, 0.55);
                        spin = turn + late * side_;
                        colour = half4(lerp(half3(2.6, 2.3, 2.0), half3(0.9, 0.5, 0.35), half(x)), 1.0 - x * x);
                    }
                    else
                    {
                        float beat = floor(t * 14.0);
                        at = PlaneAt(max(t - 0.13, 0.0));
                        size = (1.0 + 0.45 * frac(sin(beat * 12.99) * 43758.5)) * step(0.25, t) * step(t, FALLS);
                        spin = beat * 2.4;
                        colour = half4(1.7, 1.4, 1.2, 0.9);
                    }
                }
                else if (kind < 2.5) // the two halves of the nut
                {
                    float3 way = float3(cos(turn), 0.9 + 0.8 * r.z, sin(turn));
                    at = PlaneAt(0.0) + way * (4.0 + 4.0 * r.w) * t - float3(0, 4.9 * t * t, 0);
                    size = 0.42 * step(t, 2.8) * step(0.2, at.y);
                    cell = float2(3.0, 0.0);
                    spin = t * (4.0 + 5.0 * r.x) * side_;
                    colour = half4(light * 1.3h, 1.0);
                }
                else
                {
                    float3 wet = PlaneAt(FALLS);
                    wet.y = 0.0;
                    float u = t - FALLS;
                    if (kind < 3.5) // the splash: up as if thrown, and down again
                    {
                        float w = u - 0.16 * frac(v.seed.x * 0.5) * 2.0, high = 9.5 * (0.8 + 0.4 * r.x), up = w * (2.0 - 0.80 * w);
                        at = wet + float3(cos(turn), 0.0, sin(turn)) * 1.4 * r.w;
                        size = float2(2.6 + 2.6 * saturate(w) + 0.6 * w, 0.5 * 1.35 * high * max(up, 0.0)) * step(0.0, w) * step(w, 2.5);
                        cell = float2(r.y > 0.5 ? 1.0 : 2.0, 0.0);
                        foot = 1.0;
                        colour = half4(light * 1.35h, 0.95 * saturate(2.5 - w) * saturate(w * 12.0));
                    }
                    else if (kind < 4.5) // mist round it
                    {
                        float away = 5.0 * (1.0 - exp(-1.2 * max(u, 0.0)));
                        at = wet + float3(cos(turn) * away, 0.9 + 0.5 * r.z, sin(turn) * away);
                        size = float2(2.6 + 1.6 * u, 1.5 + 0.7 * u) * step(0.0, u) * step(u, 3.4);
                        cell = float2(3.0, 1.0);
                        colour = half4(light * 1.3h, 0.75 * saturate(1.0 - u / 3.4) * saturate(u * 5.0));
                    }
                    else // steam
                    {
                        float every = 4.2, w = u - 0.6 - every * 0.25 * frac(v.seed.x * 0.25) * 4.0, part = frac(max(w, 0.0) / every);
                        at = wet + float3(r.z - 0.5, 0.0, r.w - 0.5) * 2.0 + wind * part * every * 1.2 + float3(0, 0.6 + 3.4 * part, 0);
                        size = (1.0 + 2.2 * part) * step(0.0, w);
                        cell = float2(floor(r.w * 2.99), 1.0);
                        spin = (r.y - 0.5) * 0.8;
                        colour = half4(light * 1.2h, 0.42 * (1.0 - part) * saturate(part * 5.0) * saturate((14.0 - u) * 0.3));
                    }
                }
                float3 eye = GetCameraPositionWS(), ahead = normalize(at - eye), side = normalize(cross(float3(0, 1, 0), ahead)), up = cross(ahead, side);
                // Nobody stands inside of a cloud.
                colour.a *= half(smoothstep(0.6, 3.0, distance(at, eye)));
                float c = cos(spin), s = sin(spin);
                float2 q = float2(v.uv.x, v.uv.y + foot) * size;
                q = float2(c * q.x - s * q.y, s * q.x + c * q.y);
                o.cs = TransformWorldToHClip(at + side * q.x + up * q.y);
                o.uv = (cell + 0.5 + 0.5 * float2(v.uv.x * side_, v.uv.y)) * float2(0.25, 0.5);
                o.colour = half4(Tone(colour.rgb), saturate(colour.a));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                c.a *= i.colour.a;
                return half4(c.rgb * i.colour.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
