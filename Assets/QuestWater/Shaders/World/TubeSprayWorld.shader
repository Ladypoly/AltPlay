// Spray of the waves that break into a tunnel: mist that the wind takes off the lip, and what is thrown up where it comes down. Each puff
// follows from the time and from where the tunnel's mesh is now (the texture that holds its points): no wave, no puffs, for next to nothing.
Shader "QuestWater/World/TubeSpray"
{
    Properties
    {
        [NoScaleOffset] _QWTube("Points of the tunnel's mesh", 2D) = "black" {}
        [NoScaleOffset] _PatternTex("Foam lace (x)", 2D) = "gray" {}
        _Rows("Cross-sections of each wave, waves", Vector) = (81, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" }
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
            TEXTURE2D_FLOAT(_QWTube);
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            float4 _Rows;
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half2 uv : TEXCOORD0; half4 colour : TEXCOORD1; half2 at : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float n = floor(v.pos.z + 0.5), life = 0.7 + 0.6 * frac(n * 0.3819), clock = fmod(_Time.y, 1800.0) / life + n * 0.6180340, part = frac(clock), age = life * part;
                float3 r = frac((n + 17.0 * fmod(floor(clock), 64.0)) * float3(0.754878, 0.569840, 0.362437)), q = frac(r.yzx * 7.31 + n * 0.217);
                if (_QWTsunami > 0.0) r.x = 0.5 + 0.56 * (r.x - 0.5); // where one looks
                int row = (int)(r.x * (_Rows.x - 1.0) + 0.5) + (int)_Rows.x * (int)fmod(n, _Rows.y);
                float4 crest = LOAD_TEXTURE2D_LOD(_QWTube, int2(17, row), 0), lip = LOAD_TEXTURE2D_LOD(_QWTube, int2(27, row), 0), foot = LOAD_TEXTURE2D_LOD(_QWTube, int2(50, row), 0);
                float high = crest.y - foot.y, white = lip.w - 4.0 * floor(lip.w / 4.0); // the rest of it: LIES in Tube.hlsl
                if (lip.w < -0.5 || high < 0.12) return o;
                float3 way = float3(_SwellHeading.x, 0.0, _SwellHeading.y), aside = float3(way.z, 0.0, -way.x), p;
                float big = sqrt(max(high, 0.5) / 2.0), size, alpha;
                if (fmod(floor(n / _Rows.y), 3.0) < 0.5)
                {
                    // Off the lip, blown back over the wave.
                    p = lerp(crest.xyz, lip.xyz, q.x) + float3(0.0, 0.1 * big, 0.0) - way * (1.5 + 2.5 * q.y) * big * age + float3(0.0, (1.3 * q.z + 0.3) * big * age - 0.9 * age * age, 0.0);
                    size = big * (0.14 + 0.55 * part) * (0.7 + 0.6 * q.z);
                    alpha = 0.34 * smoothstep(0.35, 0.9, white);
                }
                else
                {
                    // Thrown up where the lip meets the water.
                    float lands = smoothstep(0.55, 0.15, (lip.y - foot.y) / max(high, 0.5)) * smoothstep(0.3, 0.8, white);
                    p = lerp(lip.xyz, foot.xyz, 0.25 * q.x) + way * (0.4 + 1.9 * q.y) * big * age + aside * (q.x - 0.5) * 1.2 * age + float3(0.0, (1.4 + 2.6 * q.z) * big * age - 4.0 * age * age, 0.0);
                    size = big * (0.14 + 0.6 * part) * (0.6 + 0.8 * q.x);
                    // Some of it bursts up high over the lip.
                    float bursts = step(0.6, q.y) * step(0.8, high);
                    p.y += bursts * (2.6 * big * age - 1.2 * age * age);
                    size *= 1.0 + 0.7 * bursts;
                    alpha = 0.62 * lands;
                }
                [branch] if (_QWTsunami > 0.0)
                {
                    // The great wave: a long veil torn back off its crest, and what its foot throws up before it.
                    float3 at = lerp(crest.xyz, lip.xyz, q.x) + aside * (q.z - 0.5) * 3.0;
                    if (fmod(n, 5.0) < 2.5)
                    {
                        p = at + float3(0.0, 0.5 + (2.0 + 4.0 * q.z) * age - 1.6 * age * age, 0.0) - way * (3.0 + 9.0 * q.y) * age;
                        size = 1.4 + (3.0 + 3.4 * q.z) * part;
                        alpha = 0.42;
                    }
                    else
                    {
                        float before = 15.0 + 7.0 * q.x;
                        p = float3(crest.x, 0.0, crest.z) + aside * (q.z - 0.5) * 3.0 + way * (before + 4.0 * age);
                        p.y = SEA_LEVEL + TsunamiRise(dot(p.xz, way.xz), TsunamiAge()) + 0.3 + (2.0 + 5.0 * q.y) * age - 4.0 * age * age;
                        size = 0.8 + (1.6 + 1.6 * q.y) * part;
                        alpha = 0.5 * smoothstep(-150.0, -60.0, dot(crest.xz, way.xz));
                    }
                }
                // Nobody gets it in the face.
                float3 toEye = GetCameraPositionWS() - p;
                float off = length(toEye);
                alpha *= smoothstep(0.0, 0.12, part) * (1.0 - part) * smoothstep(0.7, 2.0, off);
                if (alpha < 0.01) return o;
                float3 right = normalize(cross(float3(0, 1, 0), toEye)), top = normalize(cross(toEye, right));
                float c, s;
                sincos(6.2831853 * q.x + part, s, c);
                o.cs = TransformWorldToHClip(p + (right * (c * v.pos.x - s * v.pos.y) + top * (s * v.pos.x + c * v.pos.y)) * size);
                o.uv = half2(v.pos.xy);
                o.at = half2(r.yz * 4.0 + v.pos.xy * 0.3);
                half3 light = half3(0.92, 0.95, 0.96) * (SKY_AMBIENT * 1.25h + SUN_COLOR * 0.26h);
                o.colour = half4(Tone(light), half(alpha));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half lumps = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.at).x, soft = saturate(1.0h - dot(i.uv, i.uv));
                soft = saturate(1.35h * soft - 0.75h * lumps); // a torn border: round ones looked like bubbles
                half a = i.colour.a * saturate(soft * 1.5h - 0.75h * (1.0h - lumps) * (1.0h - 0.4h * soft)) * soft;
                return half4(i.colour.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
