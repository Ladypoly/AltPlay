// Spray of the surfboard at speed: fans off both rails, stronger on the outside of a turn, and a tail. Each drop is one small solid
// diamond whose place follows from the time, the board's place and its speed alone: no transparency, next to no cost, the same for everyone.
Shader "QuestWater/World/Spray"
{
    Properties { [NoScaleOffset] _QWSurf("Surface", 2D) = "black" {} _QWBoardPace("Pace", Float) = 0 _QWBoardTurn("Turn", Float) = 0 _QWBoardLands("Lands", Float) = 0 }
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
            TEXTURE2D(_QWSurf);
            CBUFFER_START(UnityPerMaterial) float _QWBoardPace, _QWBoardTurn, _QWBoardLands; CBUFFER_END // metres a second ahead, radians a second to the right: smoothed, set by the graph "Board leans", for each board its own
            struct Attributes { float3 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; half3 colour : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 board = TransformObjectToWorld(float3(0, 0, 0));
                float2 uv = board.xz / 72.0 + 0.5;
                float2 sea = SAMPLE_TEXTURE2D_LOD(_QWSurf, sampler_LinearClamp, uv, 0).xy;
                bool wet = any(abs(uv - 0.5) > 0.49) ? board.y < 1.1 : sea.y > 0.04 && board.y - sea.x < 0.5; // not in the air
                float pace = clamp(_QWBoardPace, 0.0, 12.0) + 5.0 * _QWBoardLands, strong = saturate((pace - 1.5) / 4.0); // it throws up more when it comes down from a jump
                float n = floor(v.pos.z + 0.5), life = 0.45 + 0.35 * frac(n * 0.3819), clock = fmod(_Time.y, 1800.0) / life + n * 0.6180340, age = life * frac(clock);
                float3 r = frac((n + 17.0 * fmod(floor(clock), 64.0)) * float3(0.754878, 0.569840, 0.362437));
                float side = fmod(n, 2.0) < 0.5 ? -1.0 : 1.0, most, size = lerp(0.010, 0.030, frac(n * 0.277) * frac(n * 0.277));
                float3 from, speed;
                if (n < 112.0)
                {
                    most = saturate(strong * (0.85 - 0.6 * side * clamp(_QWBoardTurn, -1.5, 1.5)));
                    from = float3(0.2 * side, 0.02, lerp(-0.75, 0.45, r.x));
                    speed = float3(side * (0.5 + 0.17 * pace) * (0.35 + 0.9 * r.y), (0.7 + 0.24 * pace) * (0.4 + 0.8 * r.z), -0.6 * pace);
                }
                else
                {
                    most = strong;
                    from = float3(0.14 * (r.x * 2.0 - 1.0), 0.02, -0.9);
                    speed = float3(0.5 * (r.x * 2.0 - 1.0), (0.8 + 0.3 * pace) * (0.35 + 0.8 * r.y), -(0.6 + 0.25 * r.z) * pace);
                }
                float3 p = from + speed * age;
                p.x -= 0.5 * _QWBoardTurn * pace * age * age; // what flies no longer turns with the board
                p = TransformObjectToWorld(p);
                p.y -= 4.9 * age * age;
                size *= wet && r.y * 0.97 < most ? 1.0 - 0.5 * age / life : 0.0;
                float3 toEye = GetCameraPositionWS() - p, right = normalize(cross(float3(0, 1, 0), toEye)), top = normalize(cross(toEye, right));
                o.cs = TransformWorldToHClip(p + (right * v.pos.x + top * v.pos.y * 1.5) * size);
                o.colour = (SKY_AMBIENT * 1.5h + SUN_COLOR * 0.27h) * half(0.8 + 0.2 * v.pos.y);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(Tone(i.colour), 1.0h); }
            ENDHLSL
        }
    }
}
