// The jets of all water guns: every drop's place follows from the time alone. It ends where the Touch map says that it lands.
Shader "QuestWater/World/Jet"
{
    Properties { [NoScaleOffset] _Touch("Touch", 2D) = "black" {} [NoScaleOffset] _Jets("Jets", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "../QuestLook.hlsl"
            #include "Touch.hlsl"
            TEXTURE2D_FLOAT(_Touch); TEXTURE2D_FLOAT(_Jets);
            #define JET_READ(x, y) LOAD_TEXTURE2D_LOD(_Jets, int2(x, y), 0)
            #include "JetTrail.hlsl"
            // For each gun, together JetDrops in WorldToys.cs: the stream itself, drops round it, and those that spring up where it lands.
            #define STREAM 112
            #define LOOSE 56
            #define BURST 40
            #define SLOTS (STREAM + LOOSE + BURST)
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            // Where the stream's water is that left the gun "age" seconds ago. It sways a little, all of it together, so that it stays one stream.
            float3 StreamAt(int gun, float age, out float4 from)
            {
                float3 way;
                JetThen(gun, age, from, way);
                float left = fmod(_Time.y, 1700.0) - age;
                float3 sway = sin(left * float3(19.0, 27.0, 23.0) + gun) + 0.6 * sin(left * float3(47.0, 41.0, 53.0));
                return from.xyz + (way * JET_SPEED(from.w) + 0.09 * sway) * age - float3(0, 4.9 * age * age, 0);
            }
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float slot = floor(v.pos.z + 0.5);
                int gun = min((int)(slot / SLOTS), JETS - 1);
                slot -= SLOTS * gun;
                float4 lands = LOAD_TEXTURE2D_LOD(_Touch, int2(JET_AT + gun, 1), 0), spot = LOAD_TEXTURE2D_LOD(_Touch, int2(JET_AT + gun, 0), 0);
                float4 from = 0; float3 way = 0, r, at = 0, fly = float3(0, 1, 0);
                float size = 0.0, longer = 1.0, white = 0.0, clock = fmod(_Time.y, 1700.0);
                if (slot < STREAM + LOOSE)
                {
                    bool stream = slot < STREAM;
                    float many = stream ? STREAM : LOOSE, n = stream ? slot : slot - STREAM;
                    // The stream's pieces leave one after the other at even times, so that each reaches the next.
                    float part = stream ? (n + 0.5) / many : frac(n * 0.6180340), age = JET_LONGEST * frac(part + clock / JET_LONGEST);
                    float turn = floor(part + clock / JET_LONGEST);
                    r = frac((n + 31.0 * fmod(turn, 32.0)) * float3(0.754878, 0.569840, 0.362437)) * 2.0 - 1.0;
                    JetThen(gun, age, from, way);
                    [branch] if (stream)
                    {
                        // From the middle of the piece before it to the middle of the next: no gap, however the gun is swung.
                        const float apart = JET_LONGEST / STREAM;
                        float4 fromA, fromB;
                        float ahead = max(age - apart, 0.0), behind = age + apart;
                        float3 a = StreamAt(gun, ahead, fromA), b = StreamAt(gun, behind, fromB);
                        float power = max(from.w, fromA.w), torn = smoothstep(0.45, 1.3, age); // far out it falls apart into drops
                        if (fromB.w <= 0.05) b = lerp(a, StreamAt(gun, age, from), from.w > 0.05 ? 1.0 : 0.0);
                        if (fromA.w > 0.05 && distance(a, b) < 1.6 && (lands.w <= 0.0 || ahead < lands.w))
                        {
                            at = lerp(a, b, 0.5) + r * 0.03 * torn;
                            fly = a - b;
                            size = (0.0065 + 0.0065 * power) * (0.8 + 0.7 * torn);
                            longer = lerp(0.5, 0.2, torn) * length(fly) / size;
                            white = 0.12 + 0.4 * torn;
                        }
                    }
                    else if (from.w > 0.05 && (lands.w <= 0.0 || age < lands.w))
                    {
                        fly = way * JET_SPEED(from.w) + r * 0.55 * (0.6 + 0.4 * from.w);
                        at = from.xyz + fly * age;
                        at.y -= 4.9 * age * age;
                        fly.y -= 9.8 * age;
                        size = lerp(0.003, 0.009, r.y * r.y) * (0.6 + 0.5 * from.w) * smoothstep(0.02, 0.2, age);
                        longer = 1.0 + 0.3 * length(fly);
                        white = 0.5;
                    }
                }
                else if (lands.w > 0.0)
                {
                    float n = slot - STREAM - LOOSE, life = 0.28 + 0.22 * frac(n * 0.377), turn = floor(clock / life + n * 0.618034), age = life * frac(clock / life + n * 0.618034);
                    r = frac((n + 31.0 * fmod(turn, 32.0)) * float3(0.754878, 0.569840, 0.362437));
                    float a = 6.2831853 * r.x, strong = 0.6 + 0.7 * spot.w;
                    fly = float3(cos(a), 0, sin(a)) * (0.4 + 1.1 * r.y) * strong + float3(lands.x, 0, lands.z) * 0.07;
                    fly.y = (0.8 + 1.5 * r.z) * strong;
                    at = spot.xyz + float3(0, 0.02, 0) + fly * age;
                    at.y -= 4.9 * age * age;
                    fly.y -= 9.8 * age;
                    size = lerp(0.005, 0.014, r.y * r.z) * strong * (1.0 - 0.6 * age / life);
                    longer = 1.0 + 0.35 * length(fly);
                    white = 0.8;
                }
                float pace = length(fly);
                float3 along = fly / max(pace, 0.01), side = cross(along, GetCameraPositionWS() - at);
                side /= max(length(side), 0.001);
                size *= smoothstep(0.25, 0.7, distance(at, GetCameraPositionWS())); // none right before the eyes of who is hit
                o.cs = TransformWorldToHClip(at + (side * v.pos.x + along * v.pos.y * longer) * size);
                // Clear water shows the sky on its upper side and is bluish below; broken up it is white.
                half lit = half(0.5 + 0.5 * v.pos.x * sign(side.y + 1e-4));
                half3 clear_ = lerp(half3(0.10, 0.32, 0.40), SKY_AMBIENT * 1.1h + SUN_COLOR * 0.22h, lit * lit);
                o.colour = lerp(clear_ * WEATHER_TINT, SKY_AMBIENT * 1.5h + SUN_COLOR * 0.28h, half(white));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
