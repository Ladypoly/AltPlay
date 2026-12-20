// The water wand. Pointed at water within reach it lifts a ball out of it, which grows as long as the sea gives; pointed elsewhere the
// ball floats ahead of it. A flick throws the ball, and where it comes down all its water floods the place.
Shader "QuestWater/World/OrbStep"
{
    SubShader
    {
        Lighting Off Blend Off ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "Orb"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            #pragma target 4.5
            #define _SelfTexture2D _SelfTexture2D_low
            #include "UnityCustomRenderTexture.cginc"
            #undef _SelfTexture2D
            sampler2D_float _SelfTexture2D;
            #define ORB_LOAD
            #include "Orb.hlsl"
            #include "SeaSet.hlsl"
            sampler2D_float _QWWater; // set by a graph: as a material texture it would close a circle of updates
            float _QWTool5X, _QWTool5Y, _QWTool5Z, _QWTool5A, _QWTool5U, _QWTool5B, _QWTool5H; // the wand's end, its up, whether it is held

            float4 Old(int k) { return tex2Dlod(_SelfTexture2D, float4((k + 0.5) / 8.0, 0.5, 0, 0)); }
            float4 Water(float2 p) { return tex2Dlod(_QWWater, float4((floor((clamp(p, -35.8, 35.8) / 72.0 + 0.5) * 512.0) + 0.5) / 512.0, 0, 0)); }
            float Top(float2 p) { float4 s = Water(p); return s.x + s.w; }

            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                float dt = min(unity_DeltaTime.x, 0.03);
                float4 ball = Old(ORB_HAND), speed = Old(ORB_SPEED), was = Old(ORB_TIP), fly = Old(ORB_FLY), flight = Old(ORB_FLIGHT), flood = Old(ORB_FLOOD), wand = Old(ORB_WAND);
                float3 tip = float3(_QWTool5X, _QWTool5Y, _QWTool5Z), way = -float3(_QWTool5A, _QWTool5U, _QWTool5B);
                bool there = dot(abs(tip), 1) > 0.0, before = dot(abs(was.xyz), 1) > 0.0;

                // Faster than 20 m/s is a teleport or a turn in one step, not an arm.
                float3 move = there && before ? (tip - was.xyz) / max(unity_DeltaTime.x, 0.004) : 0.0;
                if (dot(move, move) > 400.0) move = 0.0;
                float3 pace = lerp(wand.xyz, move, 1.0 - exp(-35.0 * dt));
                speed.w = there && (_QWTool5H > 0.5 || dot(move, move) > 1e-5) ? 0.0 : min(speed.w + dt, 9.0);

                float volume = ball.w, r = OrbRadius(volume);
                float4 ask = 0.0;
                float3 goal = tip + way * (0.3 + 1.3 * r);
                float churn = wand.w * exp(-1.5 * dt);
                if (there && speed.w < 2.0 && way.y < -0.2)
                {
                    float far = 0.0, level = SEA_LEVEL;
                    [loop] for (int i = 0; i < 4; i++) { far = max((tip.y - level) / -way.y, 0.0); level = Top(tip.xz + way.xz * min(far, 9.0)); }
                    float2 spot = tip.xz + way.xz * far;
                    if (far < 9.0 && Water(spot).x > 0.05)
                    {
                        // A few litres in the first moment, the largest after some seven seconds.
                        float from = max(r, 0.1), around = max(0.35, 1.6 * r);
                        ask = float4(spot, around, max(OrbVolume(min(from + (0.1 + 0.16 * from) * dt, ORB_MOST)) - volume, 0.0));
                        ask.w = min(ask.w, 30.0 * dt);
                        if (volume < 0.0005) { ball.xyz = float3(spot.x, level + 0.1, spot.y); speed.xyz = 0.0; }
                        const float cell = 72.0 / 512.0;
                        float2 middle = (floor(spot / cell) + 0.5) * cell;
                        int n = (int)ceil(1.5 * around / cell);
                        float got = 0.0;
                        [loop] for (int b = -n; b <= n; b++)
                            [loop] for (int a = -n; a <= n; a++)
                            {
                                float2 p = middle + float2(a, b) * cell;
                                got += OrbTake(p, ask, Water(p).x);
                            }
                        volume += got * cell * cell;
                        r = OrbRadius(volume);
                        goal = float3(spot.x, level + 0.2 + 1.15 * r, spot.y);
                        churn = max(churn, 1.0 - exp(-4.0 * dt) + churn * exp(-4.0 * dt));
                    }
                }
                // It follows as something heavy does.
                goal.y = max(goal.y, Top(goal.xz) + r + 0.05);
                float3 want = (goal - ball.xyz) * 7.0 / (1.0 + 0.3 * r);
                want *= min(1.0, 18.0 / max(length(want), 0.01));
                speed.xyz += (want - speed.xyz) * (1.0 - exp(-11.0 * dt));
                ball.xyz += speed.xyz * dt;
                if (volume < 0.0005) { ball.xyz = goal; speed.xyz = 0.0; }

                // Thrown at the fastest point of the flick; let go of, it falls.
                float peak = length(wand.xyz);
                bool flick = peak > 3.4 && length(pace) < peak, falls = speed.w >= 2.0;
                if (volume > 0.0005 && fly.w <= 0.0 && (flick || falls))
                {
                    fly = float4(ball.xyz, volume);
                    flight.xyz = flick ? wand.xyz / peak * clamp(peak * 1.8, 7.0, 16.0) + float3(0, 1.5, 0) : 0.0;
                    volume = 0.0;
                    ask.w = 0.0;
                }
                ball.w = volume;

                flood.w = 0.0;
                if (flight.w > 0.0)
                {
                    flood.w = flight.w < 0.002 ? flight.w : flight.w * (1.0 - exp(-10.0 * dt));
                    flight.w -= flood.w;
                }
                if (fly.w > 0.0)
                {
                    flight.y -= 9.8 * dt;
                    fly.xyz += flight.xyz * dt;
                    float size = OrbRadius(fly.w);
                    if (fly.y - 0.55 * size <= Top(fly.xz))
                    {
                        flood = float4(fly.xz, max(0.35, 1.3 * size), 0.0);
                        flight = float4(0, 0, 0, flight.w + fly.w);
                        fly.w = 0.0;
                    }
                }
                float4 now[8] = { ball, speed, ask, float4(tip, 0), fly, flight, flood, float4(pace, churn) };
                return now[min((int)(v.globalTexcoord.x * 8.0), 7)];
            }
            ENDHLSL
        }
    }
}
