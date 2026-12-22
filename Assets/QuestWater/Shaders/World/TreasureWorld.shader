// What flies up as the chest comes out of the sand: sand first, then coins. And the glint on a bottle that waits to be found.
// All of it is worked out from the chest's age, nothing is kept.
Shader "QuestWater/World/Treasure"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _FOVEATED_RENDERING_NON_UNIFORM_RASTER
            #include "../QuestLook.hlsl"
            float _QWPearls, _QWChestX, _QWChestY, _QWChestZ, _QWChestAge, _QWHunt;
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; half kind : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            float4 Chance(float s) { return frac(sin(s * float4(12.99, 78.23, 37.72, 53.11) + float4(1, 2, 3, 4)) * 43758.5453); }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv = v.uv;
                o.kind = half(v.seed.y);
                float4 r = Chance(v.seed.x);
                float3 at, eye = GetCameraPositionWS();
                float2 size;
                if (v.seed.y > 2.5) // light that stands over the bottle after a party
                {
                    float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                    at = foot + float3(0, 6, 0);
                    float on = _QWPearls * step(-5.0, foot.y) * step(_QWHunt, 0.5) * smoothstep(2.0, 6.0, distance(eye.xz, foot.xz));
                    size = float2(0.22 + 0.006 * min(distance(eye, foot), 60.0), 6.0) * step(0.001, on);
                    o.color = half4(half3(1.0, 0.86, 0.55) * half(on * (0.75 + 0.15 * sin(fmod(_Time.y, 628.3185) * 2.0))), 0);
                }
                else if (v.seed.y > 1.5) // the glint
                {
                    at = TransformObjectToWorld(float3(0, 0.09, 0));
                    float beat = frac(_Time.y * 0.24);
                    size = 0.2 * smoothstep(0.0, 0.06, beat) * (1.0 - smoothstep(0.06, 0.2, beat)) * (_QWHunt < 0.5 ? 1.0 : 0.0) * (1.0 + 0.035 * min(distance(eye, at), 25.0));
                    o.color = half4(1, 0.95, 0.75, 0);
                }
                else
                {
                    bool coin = v.seed.y > 0.5;
                    float t = _QWChestAge - (coin ? 1.05 + 0.6 * r.x : 0.55 * r.x);
                    float turn = 6.2831853 * r.y;
                    float3 speed = coin ? float3(0.9 * r.z * cos(turn), 2.6 + 1.6 * r.w, 0.9 * r.z * sin(turn)) : float3(1.5 * cos(turn), 1.2 + 2.2 * r.w, 1.5 * sin(turn)) * (0.4 + 0.8 * r.z);
                    at = float3(_QWChestX, _QWChestY + (coin ? 0.2 : 0.0), _QWChestZ) + (coin ? 0.0 : 0.25 * float3(cos(turn), 0, sin(turn))) + speed * t - float3(0, 4.9 * t * t, 0);
                    float shows = t > 0.0 && at.y > _QWChestY - 0.08 && _QWChestAge < 2.95 ? 1.0 : 0.0;
                    float flip = cos(t * (9.0 + 9.0 * r.z) + turn);
                    size = shows * (coin ? float2(0.022, 0.022 * max(abs(flip), 0.15)) : (0.05 + 0.13 * r.y) * (0.6 + t));
                    half3 light = SUN_COLOR * 0.6h + SKY_AMBIENT;
                    o.color = coin ? half4(half3(1.0, 0.68, 0.16) * light * (0.7h + 1.6h * half(pow(abs(flip), 8.0))), 1) : half4(half3(0.62, 0.5, 0.34) * light, 1) * half(0.75 * saturate(1.3 - t));
                }
                float3 ahead = normalize(v.seed.y > 2.5 ? float3(at.x - eye.x, 0.0, at.z - eye.z) : at - eye), side = normalize(cross(float3(0, 1, 0), ahead)), up = cross(ahead, side);
                float3 ws = at + side * (v.uv.x * size.x) + up * (v.uv.y * size.y);
                o.color.rgb = half3(Tone(o.color.rgb));
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half far = half(length(i.uv));
                half shape = i.kind > 2.5h ? saturate(1.0h - abs(half(i.uv.x))) * saturate(1.0h - abs(half(i.uv.x))) * saturate(0.5h - 0.5h * half(i.uv.y)) : i.kind > 1.5h ? saturate(0.02h / (abs(half(i.uv.x)) * abs(half(i.uv.y)) + 0.012h) - 0.12h) * saturate(1.0h - far)
                    : i.kind > 0.5h ? saturate((1.0h - far) * 8.0h) : saturate(1.0h - far * far);
                return i.color * shape;
            }
            ENDHLSL
        }
    }
}
