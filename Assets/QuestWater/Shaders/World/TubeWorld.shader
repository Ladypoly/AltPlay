// A wave that breaks into a tunnel, over the water that the solver carries: see Tube.hlsl. Shaded as the water is.
Shader "QuestWater/World/Tube"
{
    Properties
    {
        [NoScaleOffset] _QWSurf("Surface", 2D) = "black" {}
        [NoScaleOffset] _QWTube("Its points", 2D) = "black" {}
        [NoScaleOffset] _QWFoam("Foam", 2D) = "black" {}
        [NoScaleOffset] _QWSand("Sand", 2D) = "black" {}
        [NoScaleOffset] _QWDig("Sand added or taken", 2D) = "black" {}
        _DetailTex("Ripples (xy), caustics (z)", 2D) = "gray" {}
        _PatternTex("Foam lace (x), sand tone (y), grain (z)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-1" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #define QW_WORLD
            #define TUBE
            #include "../QuestBeach.hlsl"
            ENDHLSL
        }
    }
}
