// Eight lamps on the tool sign, green when the step works on this device: 1 clock, 2 this player, 3 all players,
// 4 hands, 5 tools, 6 the Touch texture, 7 the shovel in the Tiles texture, 8 the sand it digs in.
Shader "QuestWater/World/Check"
{
    Properties { [NoScaleOffset] _Touch("Touch", 2D) = "black" {} [NoScaleOffset] _Tiles("Tiles", 2D) = "black" {} [NoScaleOffset] _Dig("Dig", 2D) = "black" {} }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Touch.hlsl"
            #include "TouchGlobals.hlsl"
            TEXTURE2D_FLOAT(_Touch); TEXTURE2D_FLOAT(_Tiles); TEXTURE2D(_Dig);
            float _QWClock;
            float4 _QWBody0;
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.cs = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                return o;
            }
            bool Set(float4 v) { return dot(abs(v.xyz), 1.0) > 0.0 && v.y > -50.0; }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float x = i.uv.x * 8.0;
                int lamp = clamp((int)x, 0, 7);
                float4 tool = TOUCH_OF(_QWTool0);
                bool good = lamp == 0 ? _QWClock > 0.0 : lamp == 1 ? Set(TOUCH_OF(_QWMe)) : lamp == 2 ? Set(_QWBody0)
                    : lamp == 3 ? Set(TOUCH_OF(_QWHand0)) && Set(TOUCH_OF(_QWHand1)) : lamp == 4 ? Set(tool)
                    : lamp == 5 ? Set(LOAD_TEXTURE2D(_Touch, int2(SHOVEL, 0)))
                    : lamp == 6 ? ((UnpackNear(LOAD_TEXTURE2D(_Tiles, int2((tool.xz / 72.0 + 0.5) * TILES))) >> SHOVEL) & 1u) != 0
                    : LOAD_TEXTURE2D(_Dig, int2(384, 384)).y > 0.0; // the firmness there grows as soon as the sand runs
                float2 at = float2(frac(x) - 0.5, (i.uv.y - 0.5));
                half3 colour = good ? half3(0.05, 0.75, 0.15) : half3(0.85, 0.05, 0.03);
                return half4(dot(at, at) < 0.16 ? colour : half3(0.1, 0.09, 0.08), 1.0);
            }
            ENDHLSL
        }
    }
}
