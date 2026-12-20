// Rain round the head: thin solid streaks, no transparency. Nothing is drawn unless there is a storm. None falls under the bar's roof.
Shader "QuestWater/World/Rain"
{
    Properties { _Roof("Roof", Vector) = (0, 0, 0, 0) } // or the material does not keep it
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
            float4 _Roof; // middle x, z and radius of the bar's roof, height of the sand under it
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Both eyes use the point between them, or each would see rain of its own.
            #if defined(USING_STEREO_MATRICES)
                float3 eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
            #else
                float3 eye = GetCameraPositionWS();
            #endif
                const float3 box = float3(14, 8, 14);
                const float3 fall = float3(1.4, -9.5, 1.0);
                float n = v.pos.z;
                float3 at = frac(float3(n * 0.61803, n * 0.75488, n * 0.56984)) * box + fall * fmod(_Time.y, 56.0);
                at = eye + (frac((at - eye) / box) - 0.5) * box;
                at.y = at.y + 1.5;
                float3 along = normalize(fall), side = normalize(cross(along, GetCameraPositionWS() - at));
                float out_ = length(at.xz - _Roof.xy), high = at.y - _Roof.w, eaves = 3.57 - 0.465 * _Roof.z;
                // Where this drop passed the height of the eaves: the wind would carry it in from the side. Top of the roof as in WorldSport.cs.
                float2 came = at.xz - fall.xz * max(eaves - high, 0.0) / 9.5;
                bool dry = out_ < _Roof.z && high < 3.75 - 0.465 * out_ || high < eaves && length(came - _Roof.xy) < _Roof.z;
                bool falls = frac(n * 0.3819) < STORM && !dry && length(at - eye) > 0.7;
                float3 p = falls ? at + side * v.pos.x * 0.003 + along * v.pos.y * 0.17 : at;
                o.cs = TransformWorldToHClip(p);
                o.colour = SKY_HORIZON * 1.5h + SKY_AMBIENT * 0.7h;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
