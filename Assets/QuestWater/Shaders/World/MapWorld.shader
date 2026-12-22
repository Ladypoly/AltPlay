// The map out of the bottle. Its picture shows the beach from above, the sea at the top; where the chest lies and where this player
// stands is drawn in here, with dashes between them.
Shader "QuestWater/World/Map"
{
    Properties { _MainTex("Picture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _QWChestX, _QWChestZ, _QWMeX, _QWMeZ;
            struct Attributes { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; half4 haze : TEXCOORD2; nointerpolation float4 marks : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            // As WorldTreasure.cs took the picture.
            float2 OnMap(float x, float z) { return float2(9.5 - x, 13.5 - z) / 24.0; }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.pos), fromEye = ws - GetCameraPositionWS();
                o.uv = v.uv;
                o.n = half3(TransformObjectToWorldNormal(v.n));
                o.haze = HazeOver(fromEye);
                o.marks = float4(OnMap(_QWChestX, _QWChestZ), saturate(OnMap(_QWMeX, _QWMeZ)));
                o.cs = TransformWorldToHClip(ws);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // The same picture on both sides, never mirrored.
                float2 uv = front ? i.uv : float2(1.0 - i.uv.x, i.uv.y);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                clip(t.a - 0.5h);
                half3 col = t.rgb;
                float2 chest = uv - i.marks.xy, me = uv - i.marks.zw, way = i.marks.xy - i.marks.zw;
                float far = max(length(way), 1e-4), along = dot(me, way / far), aside = abs(dot(me, float2(way.y, -way.x) / far));
                float soft = fwidth(uv.x) + 1e-5;
                float dash = max(aside - 0.004, abs(frac(along / 0.04) - 0.5) * 0.04 - 0.011);
                dash = max(dash, max(0.035 - along, along - far + 0.05));
                col = lerp(col, half3(0.32, 0.13, 0.05), 0.85h * half(saturate(0.5 - dash / soft)));
                float2 d = abs(float2(chest.x + chest.y, chest.x - chest.y)) * 0.7071;
                float cross_ = max(min(d.x, d.y) - 0.0075, max(d.x, d.y) - 0.04);
                col = lerp(col, half3(0.62, 0.03, 0.02), half(saturate(0.5 - cross_ / soft)));
                float ring = length(me) - 0.017;
                col = lerp(col, half3(0.9, 0.85, 0.7), half(saturate(0.5 - (ring - 0.006) / soft)));
                col = lerp(col, half3(0.03, 0.22, 0.45), half(saturate(0.5 - ring / soft)));
                half3 N = normalize(front ? i.n : -i.n);
                // Paper lets some light through: it is never dark on the side away from the sun.
                col *= SUN_COLOR * (0.25h + 0.55h * abs(dot(N, SUN_DIR))) + SKY_AMBIENT + 0.05h;
                return half4(Tone(col * i.haze.w + i.haze.rgb), 1);
            }
            ENDHLSL
        }
    }
}
