// A few gulls that circle over the island. Each point knows its bird (z) and how far out on the wing it is (x); everything moves here.
Shader "QuestWater/World/Gulls"
{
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
            struct Attributes { float3 pos : POSITION; float2 tint : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float n = floor(v.pos.z / 10.0 + 0.5), t = fmod(_Time.y, 3769.911184); // whole turns of all below
                float size = (1.0 - smoothstep(0.3, 0.9, saturate(STORM + WeatherNear(4.0)))) * (1.0 - _QWNight); // gone in storm and at night
                float r = 13.0 + 5.0 * n, pace = (n - 2.0 * floor(n / 2.0)) < 0.5 ? 0.15 : -0.12, a = pace * t + n * 1.9;
                float3 middle = float3(2.0 + 3.0 * sin(n * 2.0), 11.0 + 1.7 * n + 1.2 * sin(0.2 * t + n), -5.0 + 4.0 * cos(n * 3.0));
                float3 ahead = float3(-sin(a), 0, cos(a)) * sign(pace), out_ = float3(cos(a), 0, sin(a)) * sign(pace);
                // Beats its wings for a while, then glides.
                float beats = smoothstep(0.1, 0.5, sin(0.35 * t + n * 2.3)), wing = abs(v.pos.x);
                float lift = wing * (0.18 + 0.75 * beats * sin(7.0 * t + n - wing * 1.4)) + 0.25 * sign(pace) * v.pos.x * sign(pace);
                float3 p = middle + float3(cos(a), 0, sin(a)) * r + (out_ * v.pos.x + ahead * (v.pos.z - 10.0 * n) + float3(0, lift + v.pos.y, 0)) * size * 0.75;
                o.cs = TransformWorldToHClip(p);
                o.colour = v.tint.x * (SUN_COLOR * 0.22h + SKY_AMBIENT * 1.1h);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
