// Ice of the frost crystal (WorldIce.cs). Plain: the track, a ribbon that a trail lays, white and smooth in its middle with spikes along both
// edges. HANGS: a narrow ribbon under each edge, whose lower side is let down as icicles. SOLID: meshes, the crystal and the floe.
// a of the ribbons' colour: how far the ice has grown there, or how much of it is left.
Shader "QuestWater/World/Ice"
{
    Properties
    {
        [NoScaleOffset] _IceTex("Frost (x), clouds (y), glitter (z)", 2D) = "gray" {}
        [Toggle(HANGS)] _Hangs("Icicles", Float) = 0
        [Toggle(SOLID)] _Solid("A mesh", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-4" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #pragma shader_feature_local _ HANGS SOLID
            #include "../QuestLook.hlsl"
            TEXTURE2D(_IceTex); SAMPLER(sampler_IceTex);
            float _QWPrizeLeft; // seconds, 0: there is none
            CBUFFER_START(UnityPerMaterial)
            half _Hangs, _Solid;
            CBUFFER_END
            struct Attributes
            {
                float3 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0;
                #ifdef SOLID
                float3 n : NORMAL;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; half4 color : TEXCOORD2; half4 haze : TEXCOORD3; float3 toEye : TEXCOORD4; half3 tint : TEXCOORD5;
                #ifdef SOLID
                half3 n : TEXCOORD6;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            #define ICICLE 1.15 // metres, the longest

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.pos);
                #ifdef HANGS
                ws.y -= ICICLE * step(0.5, v.uv.y);
                #endif
                #ifdef SOLID
                o.n = half3(TransformObjectToWorldNormal(v.n));
                o.ws = v.pos * 1.7; // the pattern moves with it
                #else
                o.ws = ws;
                #endif
                o.uv = v.uv;
                o.color = v.color;
                float3 fromEye = ws - GetCameraPositionWS();
                o.haze = HazeOver(fromEye);
                o.tint = UnderTint(fromEye);
                o.toEye = -fromEye;
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half Hash(float n) { return half(frac(sin(n * 12.9898) * 43758.5453)); }
            // Teeth along a line: how far each reaches at s, 0 to 1.
            half Teeth(float s, half sharp)
            {
                float cell = floor(s);
                half x = half(s - cell) * 2.0h - 1.0h, lean = (Hash(cell + 7.0) - 0.5h) * 0.9h;
                x = x > lean ? (x - lean) / (1.0h - lean) : (lean - x) / (1.0h + lean);
                return (0.3h + 0.7h * Hash(cell)) * pow(max(1.0h - x, 0.0h), sharp);
            }

            half Bumps(float s) { float cell = floor(s); half x = half(s - cell); return lerp(Hash(cell), Hash(cell + 1.0), x * x * (3.0h - 2.0h * x)); }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 V = half3(normalize(i.toEye)), col;
                half alpha = 1.0h, glint;
                half3 deep = half3(0.10, 0.42, 0.66), clear = half3(0.42, 0.74, 0.90), snow = half3(0.88, 0.95, 1.0);
                #if defined(HANGS)
                float s = i.uv.x;
                half down = half(i.uv.y), grown = i.color.a;
                half reach = max(Teeth(s * 1.7, 0.75h), max(0.62h * Teeth(s * 4.3 + 31.0, 0.8h), 0.11h)) * grown;
                alpha = saturate((reach - down) / max(fwidth(reach - down), 0.004h) + 0.5h);
                clip(alpha - 0.05h);
                half3 t = SAMPLE_TEXTURE2D(_IceTex, sampler_IceTex, float2(s * 0.9, i.ws.y * 0.22)).xyz;
                half thin = saturate(down / max(reach, 0.01h));
                col = lerp(lerp(snow, clear, smoothstep(0.0h, 0.2h, down)), deep, 0.75h * smoothstep(0.1h, 0.75h, down) * (1.0h - 0.6h * thin * thin));
                col *= 0.72h + 0.5h * t.y;
                // Light falls through it: bright towards the sun.
                col *= SUN_COLOR * (0.36h + 0.4h * saturate(-dot(V, SUN_DIR))) + SKY_AMBIENT * 0.95h;
                glint = t.z * 0.7h;
                #elif defined(SOLID)
                half3 N = normalize(i.n);
                half3 t = SAMPLE_TEXTURE2D(_IceTex, sampler_IceTex, float2(i.ws.x + 0.37 * i.ws.y, i.ws.z + 0.21 * i.ws.y)).xyz;
                half rim = 1.0h - saturate(dot(N, V)), up = saturate(N.y);
                half frost = saturate(up * up * (0.55h + 0.6h * t.x) + 0.25h * t.x);
                col = lerp(lerp(deep, clear, saturate(0.35h + rim * 0.8h + 0.4h * N.y)), snow, frost) * i.color.rgb;
                half through = saturate(dot(-N, SUN_DIR)) * 0.35h;
                col *= SUN_COLOR * (saturate(dot(N, SUN_DIR)) * 0.75h + through + 0.12h) + SKY_AMBIENT * (0.75h + 0.25h * N.y);
                col += SkyColor(reflect(-V, N)) * (0.05h + 0.4h * rim * rim * rim);
                col += SUN_COLOR * 0.7h * pow(saturate(dot(normalize(V + SUN_DIR), N)), 60.0h);
                if (NIGHT > 0.02) col += clear * i.color.a * 0.5h * NIGHT * (0.4h + 0.6h * rim); // it glows
                // In its last half minute it beats, ever faster.
                if (_QWPrizeLeft > 0.0 && _QWPrizeLeft < 30.0) { half late = half(1.0 - _QWPrizeLeft / 30.0), beat = half(0.5 + 0.5 * sin(late * late * 260.0)); col += half3(0.35, 0.85, 1.0) * beat * beat * (0.25h + 0.9h * late); }
                glint = t.z;
                #else
                half off = abs(half(i.uv.y) * 2.0h - 1.0h), grown = i.color.a;
                float s = i.uv.x + (i.uv.y > 0.5 ? 57.0 : 0.0);
                half reach = grown * (0.80h + 0.14h * Bumps(s * 1.1) + 0.06h * Bumps(s * 3.7 + 11.0)); // a soft lip of snow
                alpha = saturate((reach - off) / max(fwidth(reach - off), 0.004h) + 0.5h);
                clip(alpha - 0.05h);
                half3 a = SAMPLE_TEXTURE2D(_IceTex, sampler_IceTex, i.ws.xz * 0.31).xyz, b = SAMPLE_TEXTURE2D(_IceTex, sampler_IceTex, float2(i.uv.y * 1.7, i.uv.x * 0.045)).xyz; // b: drawn long by those who slid
                half edge = smoothstep(reach - 0.42h, reach - 0.12h, off);
                half white = saturate(0.30h + 0.45h * (a.y - 0.35h) + 0.6h * edge + 0.3h * a.x + 0.55h * (b.x + b.y - 0.75h));
                col = lerp(clear, snow, white);
                // Which way the ribbon looks: its front face says little, for it climbs and turns.
                float3 flat = cross(ddx(i.toEye), ddy(i.toEye));
                flat *= (flat.y < 0.0 ? -1.0 : 1.0) / max(length(flat), 1e-9);
                half3 N = normalize(half3(flat) + half3((a.y - 0.5h) * 0.3h, 0.0h, (b.y - 0.5h) * 0.3h));
                glint = a.z;
                if (dot(flat, i.toEye) > 0.0)
                {
                    col *= SUN_COLOR * saturate(dot(N, SUN_DIR)) + SKY_AMBIENT;
                    half inv = 1.0h - saturate(dot(N, V));
                    col += SkyColor(reflect(-V, N)) * (0.03h + 0.35h * inv * inv * inv * inv) * (1.0h - 0.6h * white);
                    col += SUN_COLOR * 0.35h * pow(saturate(dot(normalize(V + SUN_DIR), N)), 90.0h);
                }
                else col = lerp(deep, clear, white * 0.8h) * (SUN_COLOR * 0.42h + SKY_AMBIENT * 0.8h);
                if (NIGHT > 0.02) col += FireLight(GetCameraPositionWS() - i.toEye, N) * white;
                #endif
                // Crystals of frost that flash as one moves by.
                half flash = saturate(glint * 3.0h - 1.6h + sin(dot(float3(V), float3(47, 61, 53)) + glint * 40.0h));
                col += (SUN_COLOR * 0.55h + 0.12h) * flash * smoothstep(0.5h, 0.9h, glint);
                return half4(Tone(col * i.tint * i.haze.w + i.haze.rgb), alpha);
            }
            ENDHLSL
        }
    }
}
