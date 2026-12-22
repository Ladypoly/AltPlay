// The solver as Custom Render Textures: they run themselves, so the world needs no C# and no compute shader.
// Passes 0 and 1 step the water, 2 writes foam and wet sand, 3 writes what the beach shader draws.
Shader "QuestWater/World/Water"
{
    Properties
    {
        [NoScaleOffset] _State("Water state", 2D) = "black" {}
        [NoScaleOffset] _Foam("Foam", 2D) = "black" {}
        [NoScaleOffset] _Bed("Sand (x), sand with stones (y)", 2D) = "black" {}
        [NoScaleOffset] _Dig("Sand added or taken", 2D) = "black" {}
        [NoScaleOffset] _Touch("Touch", 2D) = "black" {}
        [NoScaleOffset] _Tiles("Tiles", 2D) = "black" {}
        [NoScaleOffset] _Orb("Water on the wand", 2D) = "black" {}
        _Roof("Dry in the rain: middle and radius", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Lighting Off Blend Off ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        // Declared again at full precision: phones read a plain sampler2D at 16 bits, too coarse for thin water.
        #define _SelfTexture2D _SelfTexture2D_low
        #include "UnityCustomRenderTexture.cginc"
        #undef _SelfTexture2D
        sampler2D_float _SelfTexture2D;
        #define QW_WORLD
        #include "../Swell.hlsl"

        #include "Touch.hlsl"
        #include "Orb.hlsl"
        #include "Moses.hlsl"

        sampler2D_float _State, _Bed, _Touch, _Tiles;
        sampler2D _Foam, _Dig;
        #define _Domain 72.0
        float4 _Roof;
        static int _N;
        static float _Dx, _Dt, _FrameDt;

        int2 Begin(v2f_customrendertexture i)
        {
            _N = (int)_CustomRenderTextureWidth;
            _Dx = _Domain / _N;
            // Never longer than waves can stand: under 72 frames a second the water slows down instead of blowing up.
            _Dt = _FrameDt = min(unity_DeltaTime.x, 0.66 * _Dx / (sqrt(9.81 * 2.6) + 1.6));
            return int2(i.globalTexcoord.xy * _N);
        }
        float2 CellPosition(int2 i) { return (float2(i) + 0.5 - 0.5 * _N) * _Dx; }
        float4 Cell(int2 i) { return float4((clamp(i, 0, _N - 1) + 0.5) / _N, 0, 0); }
        float DugAt(int2 i)
        {
            float2 uv = DigUV(CellPosition(i));
            if (any(abs(uv - 0.5) > 0.5)) return 0.0;
            // Four soft reads cover the cell's 14 cm.
            const float e = 0.035 / DIG_SIDE;
            return 0.25 * (tex2Dlod(_Dig, float4(uv + float2(e, e), 0, 0)).x + tex2Dlod(_Dig, float4(uv + float2(-e, e), 0, 0)).x
                         + tex2Dlod(_Dig, float4(uv + float2(e, -e), 0, 0)).x + tex2Dlod(_Dig, float4(uv - float2(e, e), 0, 0)).x);
        }
        float SandAt(int2 i) { return tex2Dlod(_Bed, Cell(i)).x + DugAt(i); }
        float BedAt(int2 i)
        {
            float2 b = tex2Dlod(_Bed, Cell(i)).xy;
            float sand = b.x + DugAt(i);
            return b.y > b.x + 0.001 ? max(b.y, sand) : sand;
        }

        uint Near(float2 p) { return UnpackNear(tex2Dlod(_Tiles, float4(p / _Domain + 0.5, 0, 0))); }
        float4 TouchRow(int k, float row) { return tex2Dlod(_Touch, float4((k + 0.5) / TOUCH_WIDE, (row + 0.5) / 2.0, 0, 0)); }
        // How much of the cell at p the body, hand or tool holds, 0 to 1, where it reaches into the water.
        float Grip(int k, float4 at, float2 p, float level)
        {
            float r = k < BODIES ? 0.34 : 0.2;
            float low = k < BODIES ? at.y - 1.65 : at.y - 0.06;
            return (1.0 - smoothstep(0.45 * r, r, length(p - at.xz))) * smoothstep(0.0, 0.08, level - low);
        }
        void Push(inout float4 s, float2 p)
        {
            uint near = Near(p);
            if (near == 0) return;
            float2 was = s.yz;
            for (int k = 0; k < ACTIVE; k++)
            {
                if (((near >> k) & 1u) == 0) continue;
                float4 at = TouchRow(k, 0);
                float2 off = p - at.xz;
                float d = length(off);
                if (k == WATER_PAIL && at.w < 0.2 && at.y - (s.x + s.w) > 0.2 && at.y - s.w < 2.5)
                    s.x += 0.7 * _Dt * exp(-d * d / (WATER_POUR * WATER_POUR));
                if (k == JET)
                {
                    for (int j = JET_AT; j < JET_AT + JETS; j++)
                    {
                        float4 jet = TouchRow(j, 0);
                        float falls = exp(-dot(p - jet.xz, p - jet.xz) / (0.22 * 0.22)) * jet.w;
                        s.x += 0.28 * _Dt * falls;
                        if (s.x > 0.01) s.yz += 0.9 * TouchRow(j, 1).xz * _Dt * falls;
                    }
                    continue;
                }
                float grip = Grip(k, at, p, s.x + s.w);
                if (grip <= 0.0 || s.x < 0.01) continue;
                float3 v = TouchRow(k, 1).xyz;
                v.xz *= min(1.0, 2.6 / max(length(v.xz), 0.01));
                s.yz = lerp(s.yz, v.xz, (1.0 - exp(-14.0 * _Dt)) * grip);
                // Going in, it drives the water aside.
                s.yz += off / max(d, 0.05) * clamp(-v.y, 0.0, 3.0) * (k < BODIES ? 5.0 : 10.0) * _Dt * grip;
            }
            float cap = 0.3 * _Dx / _Dt, speed = length(s.yz);
            if (any(s.yz != was) && speed > cap) s.yz *= cap / speed;
        }
        // What the wand lifts out, and what comes down where its water bursts.
        void Wand(inout float4 s, float2 p)
        {
            float4 ask = OrbAt(ORB_ASK), give = OrbAt(ORB_FLOOD);
            if (ask.w > 0.0) s.x -= OrbTake(p, ask, s.x);
            float2 off = p - give.xy;
            float d = length(off) / max(give.z, 0.1);
            if (give.w <= 0.0 || d > 2.2) return;
            s.x += OrbGive(d, give);
            s.yz += off / max(length(off), 0.1) * 30.0 * _Dt * saturate(d) * exp(-d * d);
            float cap = 0.3 * _Dx / _Dt, speed = length(s.yz);
            if (speed > cap) s.yz *= cap / speed;
        }
        // The parted sea: the way runs dry to where one walks, and what was in it stands up on both sides.
        void Part(inout float4 s, float2 p)
        {
            if (_QWMosesU <= 0.0) return;
            float2 way = Parted(p);
            if (max(way.x, way.y) <= 0.0) return;
            s.x = lerp(s.x, min(s.x, max(MOSES_FLOOR - s.w, 0.0)), way.x * (1.0 - exp(-12.0 * _Dt)));
            if (s.x > 0.05) s.x += max(MOSES_WALL * saturate(-2.0 * s.w) * way.y + SEA_LEVEL - s.x - s.w, 0.0) * (1.0 - exp(-5.0 * _Dt)) * step(0.02, way.y);
            s.yz *= exp(-10.0 * _Dt * max(way.x, way.y));
        }
        float Churn(float2 p, float4 s)
        {
            float4 give = OrbAt(ORB_FLOOD), ask = OrbAt(ORB_ASK);
            float fresh = give.w > 0.0 ? 4.5 * exp(-dot(p - give.xy, p - give.xy) / (give.z * give.z)) * _FrameDt : 0.0;
            if (ask.w > 0.0) fresh += 0.8 * exp(-2.0 * dot(p - ask.xy, p - ask.xy) / (ask.z * ask.z)) * _FrameDt;
            if (_QWMosesU > 0.0 && s.x > 0.05) { float2 way = Parted(p); float off = abs(PartedAt(p).y) - MOSES_WIDE - 0.15; fresh += 1.5 * way.y * exp(-off * off / 0.06) * _FrameDt; } // along its foot; the walls stay green
            uint near = Near(p);
            float foam = 0.0;
            if (near == 0 || s.x < 0.01) return fresh;
            for (int k = 0; k < ACTIVE; k++)
            {
                if (((near >> k) & 1u) == 0) continue;
                float4 at = TouchRow(k, 0);
                if (k == JET)
                {
                    for (int j = JET_AT; j < JET_AT + JETS; j++) { float4 jet = TouchRow(j, 0); foam += 1.1 * jet.w * exp(-dot(p - jet.xz, p - jet.xz) / 0.06); }
                    continue;
                }
                float3 v = TouchRow(k, 1).xyz;
                foam += Grip(k, at, p, s.x + s.w) * (max(length(v.xz - s.yz) - 0.35, 0.0) * 1.8 + min(k < BODIES ? max(-v.y, 0.0) : abs(v.y), 3.0) * 1.5) * (k < BODIES ? 1.0 : 1.8);
            }
            return min(foam, 6.0) * _FrameDt + fresh;
        }
        // Where a pass finds the water and the foam: in the texture it is writing, or in another one.
        #define SOURCES(water, foam) \
            float4 At(int2 i) { return tex2Dlod(water, Cell(i)); } \
            float4 FoamAt(float2 uv) { return tex2Dlod(foam, float4(uv, 0, 0)); }
        ENDHLSL

        Pass
        {
            Name "Momentum"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            SOURCES(_SelfTexture2D, _Foam)
            #include "../SolverCells.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                return MomentumCell(Begin(v));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Continuity"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            SOURCES(_SelfTexture2D, _Foam)
            #include "../SolverCells.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                int2 i = Begin(v);
                float2 place = abs(CellPosition(i));
                [branch] if (max(place.x, place.y) > 0.5 * _Domain - 6.0) SwellNow(); // only the rim follows the swell
                float4 s = ContinuityCell(i);
                float bed = BedAt(i);
                // A headset that slept can lose the texture: an empty cell starts again from still water.
                if (dot(abs(s), 1) == 0.0) return float4(max(SEA_LEVEL - bed, 0.0), 0.0, 0.0, bed);
                // Where sand was dug or heaped, the water keeps its depth and moves with the ground.
                s.w = bed;
                Push(s, CellPosition(i));
                Wand(s, CellPosition(i));
                Part(s, CellPosition(i));
                return s;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Foam"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            SOURCES(_State, _SelfTexture2D)
            #include "../SolverCells.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target { [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0)); float4 foam, surf; int2 i = Begin(v); SurfaceCell(i, foam, surf); foam.x = min(foam.x + Churn(CellPosition(i), At(i)), 2.0); return foam; }
            ENDHLSL
        }
        Pass
        {
            Name "Surface"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            SOURCES(_State, _Foam)
            #include "../SolverCells.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target 
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                float4 foam, surf;
                SurfaceCell(Begin(v), foam, surf);
                // A front that moves on fills its next cells over a few frames, not in one: that was the jitter along it.
                float4 was = tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                surf = dot(abs(was), 1) == 0.0 ? surf : lerp(was, surf, 1.0 - exp(-40.0 * _FrameDt));
                // At its rim it takes the very height of the far sea, so that both meet.
                float2 p = CellPosition(Begin(v));
                float rim = smoothstep(34.0, 35.5, max(abs(p.x), abs(p.y)));
                [branch] if (rim > 0.0)
                {
                    SwellNow();
                    SeaSample sea = SeaAt(p);
                    AddTsunami(p, sea);
                    surf = lerp(surf, float4(sea.height + SEA_LEVEL, 2.0, sea.slope), rim);
                }
                return surf;
            }
            ENDHLSL
        }
        Pass
        {
            // Around each stone (x: direction, y: which stone): how high it is wet, and the water's level there now.
            Name "Stones"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            #include "StoneConst.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                float4 stone = STONES[min((int)(v.globalTexcoord.y * STONE_COUNT), STONE_COUNT - 1)];
                float a = v.globalTexcoord.x * 6.2831853, dt = min(unity_DeltaTime.x, 0.05);
                float2 way = float2(cos(a), sin(a)), was = tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0)).xy;
                // Outwards from the middle to the first water.
                float level = -9.0, splash = 0.0;
                [loop] for (int k = 0; k < 16; k++)
                {
                    float2 p = stone.xz + way * stone.w * (0.2 + 0.085 * k);
                    float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                    if (s.x > 0.01) { level = s.x + s.w; splash = (stone.w < 0.3 ? 0.14 : 0.06) * min(length(s.yz), 2.0); break; }
                }
                // Wets at once, dries from the top down: 2 cm a second.
                // In bites, now and then: at 16 bits so small a step every frame would be lost.
                float dry = frac(sin(_Time.y * 91.7) * 437.58) < 0.125 ? 0.16 * dt : 0.0;
                return float4(max(level + splash, was.x - dry), lerp(level, was.y, exp(-12.0 * dt)), 0, 0);
            }
            ENDHLSL
        }
        Pass
        {
            // Drops of water, one to a column. Row 0: place and seconds left, row 1: speed.
            Name "Drops"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            #include "StoneConst.hlsl"
            float Hash(float n) { return frac(sin(n) * 43758.5453); }
            // Sand or water falling from the shovel and the pails, until it lands.
            float4 Poured(int slot, bool first, float dt)
            {
                int k = slot < 224 ? SHOVEL : slot < 256 ? SAND_PAIL : WATER_PAIL;
                float4 from = TouchRow(k, 0);
                float dice = slot * 5.31 + frac(_Time.y * 0.41) * 293.3;
                if (dot(abs(from.xyz), 1) == 0.0 || Hash(dice + 9.3) > 20.0 * dt) return 0;
                float3 r = float3(Hash(dice), Hash(dice + 1.7), Hash(dice + 4.1)) * 2.0 - 1.0;
                float2 p = from.xz + r.xy * (k == SHOVEL ? 0.1 : 0.2);
                float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                float over = from.y - s.x - s.w;
                bool pours = k == SHOVEL ? Pours(from, TouchRow(k, 1).w, tex2Dlod(_Dig, float4(0.5 / 768.0, 0.5 / 768.0, 0, 0)).zw, over)
                                         : from.w < 0.2 && over > 0.2 && over < 2.5;
                if (!pours || over < 0.02) return 0;
                return first ? float4(p.x, from.y, p.y, (sqrt(0.16 + 19.6 * over) - 0.4) / 9.8) : float4(0.25 * r.x, -0.4, 0.25 * r.y, 0);
            }
            // Drops that fly up to the ball while it fills, and out of it where it bursts.
            float4 Lifted(int slot, bool first, float dt)
            {
                float4 ask = OrbAt(ORB_ASK), give = OrbAt(ORB_FLOOD), ball = OrbAt(ORB_HAND);
                float dice = slot * 3.77 + frac(_Time.y * 0.43) * 271.9;
                float3 r = float3(Hash(dice), Hash(dice + 1.7), Hash(dice + 4.1)) * 2.0 - 1.0;
                int gun = JET_AT + slot % JETS;
                float4 jet = TouchRow(gun, 0);
                if (jet.w > 0.3 && Hash(dice + 9.3) < 45.0 * dt)
                {
                    float3 v = TouchRow(gun, 1).xyz;
                    return first ? float4(jet.x + 0.08 * r.x, jet.y + 0.03, jet.z + 0.08 * r.y, 0.3 + 0.12 * r.z) : float4(1.1 * r.x + 0.12 * v.x, 1.6 + 0.8 * r.z, 1.1 * r.y + 0.12 * v.z, 0);
                }
                if (give.w > 0.0 && Hash(dice + 9.3) < 40.0 * dt)
                {
                    float2 p = give.xy + r.xy * 0.6 * give.z;
                    float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                    return first ? float4(p.x, s.x + s.w + 0.25 * give.z, p.y, 0.7 + 0.25 * r.z) : float4(3.2 * r.x, 3.2 + 1.6 * r.z, 3.2 * r.y, 0);
                }
                if (ask.w <= 0.0 || Hash(dice + 9.3) > 6.0 * dt) return 0;
                float2 p = ask.xy + r.xy * 0.35 * ask.z;
                float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                float level = s.x + s.w, up = sqrt(19.6 * max(ball.y - level, 0.1));
                return first ? float4(p.x, level, p.y, up / 9.8) : float4((ball.xz - p) * 9.8 / up, up, 0).xzyw;
            }
            // Spray where a wave runs into a post of the jetty: up the side it comes from, and round to both sides.
            float4 Broken(int slot, bool first, float dt)
            {
                float2 post = STONES[ROCK_COUNT + slot % POST_COUNT].xz;
                float dice = slot * 4.91 + frac(_Time.y * 0.39) * 307.1, a = 6.2831853 * Hash(dice);
                float3 r = float3(Hash(dice + 1.7), Hash(dice + 4.1), Hash(dice + 6.3)) * 2.0 - 1.0;
                float2 way = float2(cos(a), sin(a)), p = post + way * 0.22;
                float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                float into = min(-dot(way, s.yz), 3.5), strength = saturate((into - 0.5) / 1.5);
                if (s.x < 0.04 || Hash(dice + 9.3) > strength * 45.0 * dt) return 0;
                float2 flat_ = way * (0.25 + 0.2 * into) + float2(-way.y, way.x) * r.x * (0.3 + 0.4 * into);
                return first ? float4(post + way * 0.12, s.x + s.w + 0.06 * r.y, 0.4 + 0.12 * into + 0.15 * r.z).xzyw : float4(flat_.x, 0.8 + into * (0.9 + 0.5 * r.z), flat_.y, 0);
            }
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                float x = (floor(v.globalTexcoord.x * DROPS) + 0.5) / DROPS, dt = min(unity_DeltaTime.x, 0.03);
                int slot = (int)(x * DROPS);
                bool first = v.globalTexcoord.y < 0.5;
                float4 at = tex2Dlod(_SelfTexture2D, float4(x, 0.25, 0, 0)), fly = tex2Dlod(_SelfTexture2D, float4(x, 0.75, 0, 0));
                if (at.w > 0.0)
                {
                    fly.y -= 9.8 * dt;
                    at.xyz += fly.xyz * dt;
                    at.w -= dt;
                    return first ? at : fly;
                }
                if (slot >= 352) return Broken(slot, first, dt);
                if (slot >= 288) return Lifted(slot, first, dt);
                if (slot >= 192) return Poured(slot, first, dt);
                int k = slot < 128 ? BODIES + slot / 64 : (slot - 128) % BODIES;
                float4 from = TouchRow(k, 0);
                float3 speed = TouchRow(k, 1).xyz;
                if (dot(abs(from.xyz), 1) == 0.0) return 0;
                // Both rows throw the same dice.
                float dice = slot * 7.13 + frac(_Time.y * 0.37) * 311.7;
                float3 r = float3(Hash(dice), Hash(dice + 1.7), Hash(dice + 4.1)) * 2.0 - 1.0;
                float2 p = from.xz + r.xy * (k < BODIES ? 0.22 : 0.07);
                float4 s = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                float level = s.x + s.w, pace = length(speed);
                bool through = k < BODIES ? from.y - 1.65 < level : abs(from.y - level) < 0.16;
                float strength = saturate((pace - 0.5) / 2.0);
                if (s.x < 0.03 || !through || Hash(dice + 9.3) > strength * 14.0 * dt) return 0;
                pace = min(pace, 4.0);
                float3 out_ = float3(0.4 * speed.x, 0.9 + 0.65 * pace * (0.6 + 0.4 * r.z), 0.4 * speed.z) + float3(r.x, 0.0, r.y) * (0.35 + 0.35 * pace);
                return first ? float4(p.x, level + 0.02, p.y, 0.45 + 0.25 * r.z + 0.08 * pace) : float4(out_, 0);
            }
            ENDHLSL
        }
        Pass
        {
            // The far sea: a texel for each point of its mesh, the same places as in FarSea() of BeachMeshes.cs.
            Name "Far swell"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float _QWMeX, _QWMeY, _QWMeZ;
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                const float side = 64.0, rings = 36.0, half_ = 0.5 * _Domain, reach = 2500.0;
                int2 at = int2(v.globalTexcoord.xy * float2(_CustomRenderTextureWidth, _CustomRenderTextureHeight));
                if (at.y == 38)
                {
                    // For Under.hlsl: is this player's head under water? Measured against the still sea, or the view would change over with every
                    // wave; the sea is pressed down before the eyes then (BelowEyes). It takes 10 cm to go under, and the surface to come up.
                    // x: the still level, y: a mark that this is here, z: 1 under water, w: how deep.
                    float2 head = float2(_QWMeX, _QWMeZ);
                    float4 was = tex2Dlod(_SelfTexture2D, float4(0.5 / _CustomRenderTextureWidth, 38.5 / _CustomRenderTextureHeight, 0, 0));
                    bool before = abs(was.y - 7.0) < 0.1 && was.z > 0.5, water = true;
                    float level = SEA_LEVEL;
                    if (max(abs(head.x), abs(head.y)) < 35.5) // not in a dry pit
                    {
                        float4 here = tex2Dlod(_State, float4((floor((head / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                        water = here.x > 0.05;
                        if (TsunamiAge() > 0.0) level = max(level, here.x + here.w); // the flood stands over the still sea
                    }
                    float deep = level - _QWMeY;
                    bool under = water && deep > (before ? 0.0 : 0.1) && dot(abs(float3(head, _QWMeY)), 1) > 0.0;
                    return float4(level, 7.0, under ? 1.0 : 0.0, deep);
                }
                float i = at.x, r = at.y, t = 2.0 * fmod(i, side) / side - 1.0;
                int edge = at.x / 64;
                float2 p = edge == 0 ? float2(t, -1.0) : edge == 1 ? float2(1.0, t) : edge == 2 ? float2(-t, 1.0) : float2(-1.0, -t);
                p = lerp(p, normalize(p), max(r - 1.0, 0.0) / rings) * (at.y == 0 ? half_ - 0.5 : half_ * pow(reach / half_, (r - 1.0) / rings));
                SwellNow();
                SeaSample sea = SeaAt(p);
                float keep = exp(-max(max(abs(p.x), abs(p.y)) - half_, 0.0) / 220.0);
                sea.height *= FarKeep(p);
                sea.slope *= keep;
                float breaks = AddTsunami(p, sea); // the only foam out there
                return float4(sea.height + SEA_LEVEL, sea.slope, breaks);
            }
            ENDHLSL
        }
    }
}
