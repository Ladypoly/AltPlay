// One row of the board: a bead for each step, filled up to what is set. A ring marks the step the world starts with.
Shader "QuestWater/World/Meter"
{
    Properties { _Row("Row", Float) = 0 _Steps("Steps", Float) = 10 _Start("Start", Float) = 5 _Wide("Width over height", Float) = 8 _Only("Only the one that is on", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SeaSet.hlsl"
            float _Row, _Steps, _Start, _Wide, _Only; // only: a lamp for each step, and just the one that is on shines
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float at : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.cs = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.at = _Start + (_Row < 0.5 ? _QWSetWaves : _Row < 1.5 ? _QWSetPeriod : _Row < 2.5 ? _QWSetTide : _Row < 3.5 ? _QWSetWind : _Row < 4.5 ? _QWSetClear : _Row < 5.5 ? lerp(_QWSetWeather, 4.0, _QWNight) : _Row < 6.5 ? _QWSetQuality : _QWAuto);
                o.at = floor(o.at + 0.5) + 0.1; // only whole beads
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float beads = _Steps + 1.0, x = i.uv.x * beads, n = floor(x);
                float2 p = float2((x - n - 0.5) * _Wide / beads, i.uv.y - 0.5);
                float d = length(p), soft = fwidth(i.uv.y);
                half bead = half(1.0 - smoothstep(0.24 - soft, 0.24 + soft, d));
                half ring = half((1.0 - smoothstep(0.38 - soft, 0.38 + soft, d)) * smoothstep(0.31 - soft, 0.31 + soft, d)) * (abs(n - _Start) < 0.5 ? 1.0h : 0.0h);
                if (_Only > 0.5) { bead = 1.0h; ring = 0.0h; n += abs(n - floor(i.at)) < 0.5 ? 0.0 : 99.0; }
                half3 col = lerp(half3(0.07, 0.09, 0.11), lerp(half3(0.2, 0.25, 0.29), half3(0.25, 0.85, 1.0), half(step(n, i.at))), bead);
                return half4(lerp(col, half3(0.95, 0.85, 0.6), ring), 1.0h);
            }
            ENDHLSL
        }
    }
}
