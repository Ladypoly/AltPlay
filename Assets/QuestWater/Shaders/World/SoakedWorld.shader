// Drops before the eyes of whoever a water gun has hit. They hang in front of the head, run down and dry. Nothing is drawn while dry.
Shader "QuestWater/World/Soaked"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "../QuestLook.hlsl"
            float _QWSoaked;
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half2 uv : TEXCOORD0; half wet : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            #if defined(USING_STEREO_MATRICES)
                float3 eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
            #else
                float3 eye = GetCameraPositionWS();
            #endif
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, ahead = -UNITY_MATRIX_V[2].xyz;
                float n = v.pos.z;
                float3 r = frac((n + 1.0) * float3(0.754878, 0.569840, 0.362437));
                float wet = saturate(_QWSoaked * 1.5 - r.z * 0.9);
                // Round the middle, which stays clear; the fat ones run down.
                float a = r.x * 6.2832, far = lerp(0.16, 0.46, sqrt(r.y)), size = lerp(0.007, 0.019, frac(r.x * 7.3)) * wet;
                float down = frac(_Time.y * 0.13 * (0.3 + r.z) + r.y) * 0.16 * step(0.013, size);
                float2 at = float2(cos(a) * far * 1.15, sin(a) * far - down) + v.pos.xy * size * float2(1.0, 1.25);
                float3 p = eye + ahead * 0.62 + right * at.x + up * at.y;
                o.cs = TransformWorldToHClip(p);
                o.uv = half2(v.pos.xy);
                o.wet = half(wet);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half d = dot(i.uv, i.uv);
                // Like a small lens: the sky stands in its lower half, its rim is dark, and it glints.
                half3 colour = lerp(SKY_AMBIENT * 0.45h, SKY_HORIZON * 1.15h + SUN_COLOR * 0.15h, smoothstep(0.5h, -0.8h, i.uv.y));
                half2 g = i.uv - half2(-0.35h, 0.45h);
                colour += (SUN_COLOR * 0.6h + SKY_AMBIENT) * smoothstep(0.06h, 0.0h, dot(g, g));
                half alpha = smoothstep(1.0h, 0.75h, d) * (0.22h + 0.5h * d) * i.wet;
                return half4(Tone(colour), alpha);
            }
            ENDHLSL
        }
    }
}
