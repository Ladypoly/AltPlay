// Splashes: each drop is one small solid diamond, drawn out along its flight. No transparency, so next to no cost.
Shader "QuestWater/World/Drops"
{
    Properties { [NoScaleOffset] _Drops("Drops", 2D) = "black" {} }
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
            #include "Under.hlsl"
            TEXTURE2D_FLOAT(_Drops);
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int slot = (int)(v.pos.z + 0.5);
                float4 at = LOAD_TEXTURE2D_LOD(_Drops, int2(slot, 0), 0);
                float3 fly = LOAD_TEXTURE2D_LOD(_Drops, int2(slot, 1), 0).xyz;
                float pace = length(fly);
                float3 along = fly / max(pace, 0.01), side = cross(along, GetCameraPositionWS() - at.xyz);
                side /= max(length(side), 0.001);
                float size = at.w > 0.0 ? lerp(0.004, 0.011, frac(slot * 0.618)) * saturate(at.w * 8.0) : 0.0;
                bool sand = slot >= 192 && slot < 256;
                if (slot >= 192) size *= slot < 288 ? 1.5 : slot < 352 ? 2.4 : 1.5;
                if (!sand && UnderWater() > 0.0) size = 0.0; // seen from below they looked like crystals in the water
                o.cs = TransformWorldToHClip(at.xyz + (side * v.pos.x + along * v.pos.y * (1.0 + 0.5 * pace)) * size);
                o.colour = (sand ? half3(0.60, 0.47, 0.32) * (SUN_COLOR * 0.4h + SKY_AMBIENT) : SKY_AMBIENT * 1.5h + SUN_COLOR * 0.25h) * half(0.75 + 0.25 * v.pos.y);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                return half4(Tone(i.colour), 1.0h);
            }
            ENDHLSL
        }
    }
}
