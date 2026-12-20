// Sand and water in one opaque layer. The water is shaded over the sand it covers, so there is
// no transparency, no copy of the screen and no second layer of pixels.
Shader "QuestWater/Beach"
{
    Properties
    {
        _DetailTex("Ripples (xy), caustics (z)", 2D) = "gray" {}
        _PatternTex("Foam lace (x), sand tone (y), grain (z)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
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
            #pragma multi_compile_local _ FAR_SEA
            #include "QuestBeach.hlsl"
            ENDHLSL
        }
    }
}
