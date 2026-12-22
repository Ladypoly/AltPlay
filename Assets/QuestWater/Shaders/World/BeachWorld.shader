// Sand and water in one opaque layer. The water is shaded over the sand it covers, so there is
// no transparency, no copy of the screen and no second layer of pixels.
Shader "QuestWater/World/Beach"
{
    Properties
    {
        [NoScaleOffset] _QWSurf("Surface", 2D) = "black" {}
        [NoScaleOffset] _QWSmooth("Surface, evened out", 2D) = "black" {}
        [NoScaleOffset] _QWFar("Far sea", 2D) = "black" {}
        [NoScaleOffset] _QWFoam("Foam", 2D) = "black" {}
        [NoScaleOffset] _QWSand("Sand", 2D) = "black" {}
        [NoScaleOffset] _QWDig("Sand added or taken", 2D) = "black" {}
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
            #define QW_WORLD
            #include "../QuestBeach.hlsl"
            ENDHLSL
        }
    }
}
