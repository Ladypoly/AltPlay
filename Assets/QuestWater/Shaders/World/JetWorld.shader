// The jets of all water guns: every drop's place follows from the time alone. It ends where the Touch map says that it lands.
Shader "QuestWater/World/Jet"
{
    Properties { [NoScaleOffset] _Touch("Touch", 2D) = "black" {} }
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
            #include "Touch.hlsl"
            TEXTURE2D_FLOAT(_Touch);
            JET_GLOBALS(0) JET_GLOBALS(1) JET_GLOBALS(2) JET_GLOBALS(3) JET_GLOBALS(4) JET_GLOBALS(5)
            #define SLOTS 160 // drops of one gun, JetDrops in WorldToys.cs
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 muzzle[JETS] = { EACH_JET(JET_FROM) };
                float3 ways[JETS] = { EACH_JET(JET_WAY) };
                float slot = floor(v.pos.z + 0.5);
                int gun = min((int)(slot / SLOTS), JETS - 1);
                slot -= SLOTS * gun;
                float force = muzzle[gun].w, lands = LOAD_TEXTURE2D_LOD(_Touch, int2(JET_AT + gun, 1), 0).w;
                float age = JET_LONGEST * frac(slot * 0.6180340 + fmod(_Time.y, 1700.0) / JET_LONGEST);
                float3 r = frac(slot * float3(0.754878, 0.569840, 0.362437)) * 2.0 - 1.0;
                float3 fly = ways[gun] * JET_SPEED(force) + r * 0.22;
                float3 at = muzzle[gun].xyz + fly * age;
                at.y -= 4.9 * age * age;
                fly.y -= 9.8 * age;
                float pace = length(fly);
                float3 along = fly / max(pace, 0.01), side = cross(along, GetCameraPositionWS() - at);
                side /= max(length(side), 0.001);
                float size = force > 0.05 && age < (lands > 0.0 ? lands : JET_LONGEST) ? lerp(0.006, 0.0115, frac(slot * 0.277)) * (0.45 + 0.6 * force) * (1.0 + 0.8 * age) : 0.0;
                size *= smoothstep(0.4, 1.0, distance(at, GetCameraPositionWS())); // none right before the eyes of who is hit
                o.cs = TransformWorldToHClip(at + (side * v.pos.x + along * v.pos.y * (1.0 + 0.9 * pace)) * size);
                o.colour = (SKY_AMBIENT * 1.5h + SUN_COLOR * 0.25h) * half(0.78 + 0.22 * v.pos.y);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
