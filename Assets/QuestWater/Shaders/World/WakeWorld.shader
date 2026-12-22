// The surfboard's wake: a ribbon of foam that a trail lays behind it. The ribbon rides on the water as it is now, not as it was when the board came by.
Shader "QuestWater/World/Wake"
{
    Properties
    {
        [NoScaleOffset] _QWSurf("Surface", 2D) = "black" {}
        [NoScaleOffset] _PatternTex("Foam lace (x)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #include "../QuestLook.hlsl"
            #include "../Swell.hlsl"
            TEXTURE2D(_QWSurf);
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            struct Attributes { float3 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 xz : TEXCOORD0; half2 at : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.pos);
                float out_ = max(abs(p.x), abs(p.z));
                float4 near = SAMPLE_TEXTURE2D_LOD(_QWSurf, sampler_LinearClamp, p.xz / 72.0 + 0.5, 0);
                half there = 1.0h;
                float was = p.y;
                if (out_ < 35.5) { p.y = near.x; there = half(smoothstep(0.02, 0.12, near.y)); }
                else { SwellNow(); p.y = SEA_LEVEL + SeaAt(p.xz).height * FarKeep(p.xz); }
                there *= half(smoothstep(1.0, 0.3, was - p.y)); // none where it flew
                o.xz = p.xz;
                o.at = half2(v.uv.y, v.color.a * there);
                p.y += 0.015;
                o.cs = TransformWorldToHClip(p);
                // Drawn as if it were a little nearer: the sea between its points bends away from it by some centimetres.
                float4 nearer = TransformWorldToHClip(p + normalize(GetCameraPositionWS() - p) * 0.3);
                o.cs.z = nearer.z / nearer.w * o.cs.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half lace = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, i.xz * 0.62).x;
                half off = abs(i.at.x * 2.0h - 1.0h);
                // Churned in the middle while it is fresh, then two lines that run apart.
                half edge = smoothstep(0.55h, 0.8h, off) * smoothstep(1.0h, 0.88h, off), middle = (1.0h - smoothstep(0.2h, 0.7h, off)) * i.at.y * i.at.y;
                half thick = max(edge * 0.9h, middle) * i.at.y, open = 1.0h - 0.95h * thick;
                half white = smoothstep(open - 0.1h, open + 0.25h, lace) * smoothstep(0.02h, 0.2h, thick);
                return half4(Tone((SKY_AMBIENT * 1.15h + SUN_COLOR * 0.22h) * (0.75h + 0.35h * lace)), white * 0.9h);
            }
            ENDHLSL
        }
    }
}
