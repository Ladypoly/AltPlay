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
        [NoScaleOffset] _Curls("Waves that curl over", 2D) = "black" {}
        [NoScaleOffset] _Swell("The swell now", 2D) = "black" {}
        [NoScaleOffset] _Rim("The swell at the rim", 2D) = "black" {}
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
        #define CURLS _Curls
        #include "Tube.hlsl"

        sampler2D_float _State, _Bed, _Touch, _Tiles;
        sampler2D _Foam, _Dig;
        #define _Domain 72.0
        #define RIM 6.0 // metres
        #define SEA_AT_RIM(p) tex2Dlod(_Rim, float4((p) / _Domain + 0.5, 0, 0))
        // The waves that make up the swell now, worked out once a frame by the pass "Swell now". Each cell of the rim did it for itself out of a table
        // of sixty: on a Quest that took longer than the waves themselves.
        sampler2D_float _Swell, _Rim;
        void SwellRead()
        {
            [unroll] for (int i = 0; i < SWELL_COUNT; i++)
            {
                _SwellWave[i] = tex2Dlod(_Swell, float4((i + 0.5) / SWELL_COUNT, 0.25, 0, 0));
                _SwellAmp[i] = tex2Dlod(_Swell, float4((i + 0.5) / SWELL_COUNT, 0.75, 0, 0));
            }
        }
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
            [branch] if (any(abs(uv - 0.5) > 0.5)) return 0.0;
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

        float4 Tile(float2 p) { return tex2Dlod(_Tiles, float4(p / _Domain + 0.5, 0, 0)); }
        float4 TouchRow(int k, float row) { return tex2Dlod(_Touch, float4((k + 0.5) / TOUCH_WIDE, (row + 0.5) / 2.0, 0, 0)); }
        // How much of the cell at p the body, hand or tool holds, 0 to 1, where it reaches into the water.
        float Grip(int k, float4 at, float2 p, float level)
        {
            float r = k < BODIES ? 0.34 : 0.2;
            float low = k < BODIES ? at.y - 1.65 : at.y - 0.06;
            return (1.0 - smoothstep(0.45 * r, r, length(p - at.xz))) * smoothstep(0.0, 0.08, level - low);
        }
        void Push(inout float4 s, float2 p, uint near)
        {
            [branch] if (near == 0) return;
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
            [branch] if (give.w <= 0.0 || d > 2.2) return;
            s.x += OrbGive(d, give);
            s.yz += off / max(length(off), 0.1) * 30.0 * _Dt * saturate(d) * exp(-d * d);
            float cap = 0.3 * _Dx / _Dt, speed = length(s.yz);
            if (speed > cap) s.yz *= cap / speed;
        }
        // The parted sea: the way runs dry to where one walks, and what was in it stands up on both sides.
        void Part(inout float4 s, float2 p)
        {
            [branch] if (_QWMosesU <= 0.0) return;
            float2 way = Parted(p);
            if (max(way.x, way.y) <= 0.0) return;
            s.x = lerp(s.x, min(s.x, max(MOSES_FLOOR - s.w, 0.0)), way.x * (1.0 - exp(-12.0 * _Dt)));
            if (s.x > 0.05) s.x += max(MOSES_WALL * saturate(-2.0 * s.w) * way.y + SEA_LEVEL - s.x - s.w, 0.0) * (1.0 - exp(-5.0 * _Dt)) * step(0.02, way.y);
            s.yz *= exp(-10.0 * _Dt * max(way.x, way.y));
        }
        float Churn(float2 p, float4 s)
        {
            float4 tile = Tile(p);
            [branch] if (_QWMosesU <= 0.0 && !any(tile > 0.5)) return 0.0;
            float4 give = OrbAt(ORB_FLOOD), ask = OrbAt(ORB_ASK);
            float fresh = give.w > 0.0 ? 4.5 * exp(-dot(p - give.xy, p - give.xy) / (give.z * give.z)) * _FrameDt : 0.0;
            if (ask.w > 0.0) fresh += 0.8 * exp(-2.0 * dot(p - ask.xy, p - ask.xy) / (ask.z * ask.z)) * _FrameDt;
            if (_QWMosesU > 0.0 && s.x > 0.05) { float2 way = Parted(p); float off = abs(PartedAt(p).y) - MOSES_WIDE - 0.15; fresh += 1.5 * way.y * exp(-off * off / 0.06) * _FrameDt; } // along its foot; the walls stay green
            uint near = UnpackNear(tile);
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
                int2 i = Begin(v);
                [branch] if (Flooded(CellPosition(i))) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                return MomentumCell(i);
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
                [branch] if (Flooded(CellPosition(i))) return TsunamiCell(CellPosition(i), BedAt(i));
                float4 s = ContinuityCell(i);
                float bed = BedAt(i);
                // A headset that slept can lose the texture: an empty cell starts again from still water.
                if (dot(abs(s), 1) == 0.0) return float4(max(SEA_LEVEL - bed, 0.0), 0.0, 0.0, bed);
                // Where sand was dug or heaped, the water keeps its depth and moves with the ground.
                s.w = bed;
                float4 tile = Tile(CellPosition(i));
                [branch] if (any(tile > 0.5)) // nobody and nothing near: that is most of the sea
                {
                    Push(s, CellPosition(i), UnpackNear(tile));
                    Wand(s, CellPosition(i));
                }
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
            #define DRY_LAND
            #include "../SolverCells.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target 
            {
                [branch] if (_QWRest > 0.5) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                float4 foam, surf;
                SurfaceCell(Begin(v), foam, surf);
                // A front that moves on fills its next cells over a few frames, not in one: that was the jitter along it.
                float4 was = tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                surf = dot(abs(was), 1) == 0.0 ? surf : lerp(was, surf, _QWTsunami > 0.0 ? 1.0 : 1.0 - exp(-40.0 * _FrameDt)); // the great wave runs a metre in that time
                // At its rim it takes the very height of the far sea, so that both meet.
                float2 p = CellPosition(Begin(v));
                float rim = smoothstep(34.0, 35.5, max(abs(p.x), abs(p.y)));
                [branch] if (rim > 0.0)
                {
                    SwellRead();
                    SeaSample sea = SeaAt(p);
                    sea.height -= TubeDips(p);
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
                    else if (TsunamiAge() > 0.0) level = max(level, SEA_LEVEL + TsunamiRise(dot(head, _SwellHeading.xy), TsunamiAge())); // whoever was washed out
                    float deep = level - _QWMeY;
                    bool under = water && deep > (before ? 0.0 : 0.1) && dot(abs(float3(head, _QWMeY)), 1) > 0.0;
                    return float4(level, 7.0, under ? 1.0 : 0.0, deep);
                }
                float i = at.x, r = at.y, t = 2.0 * fmod(i, side) / side - 1.0;
                int edge = at.x / 64;
                float2 p = edge == 0 ? float2(t, -1.0) : edge == 1 ? float2(1.0, t) : edge == 2 ? float2(-t, 1.0) : float2(-1.0, -t);
                p = lerp(p, normalize(p), max(r - 1.0, 0.0) / rings) * (at.y == 0 ? half_ - 0.5 : half_ * exp(log(reach / half_) * pow(max(r - 1.0, 0.0) / rings, 1.35)));
                SwellRead();
                SeaSample sea = SeaAt(p);
                float keep = exp(-max(max(abs(p.x), abs(p.y)) - half_, 0.0) / 220.0);
                sea.height *= FarKeep(p);
                sea.slope *= keep;
                // Out of the way of the tunnel's mesh, which lies over it.
                sea.height -= TubeDips(p);
                float breaks = AddTsunami(p, sea, max(abs(p.x), abs(p.y)) * 0.159 * pow(max(r - 1.0, 0.0) / rings, 0.35)); // so far its rings lie apart // the only foam out there
                if (at.y == 0 && _QWTsunami > 0.0) sea.height -= 9.0; // hangs down inside the seam: where the great wave crosses it, one saw the sky through
                return float4(sea.height + SEA_LEVEL, sea.slope, breaks);
            }
            ENDHLSL
        }
        Pass
        {
            // The tunnel wave: two texels for each point of its mesh. Left: place, and how white it is there; below nothing: no wave.
            // Right: which way it faces, and how far along the water's skin it lies.
            Name "Tube"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float RestAt(float2 p)
            {
                [branch] if (max(abs(p.x), abs(p.y)) > 35.0) { SwellRead(); return SeaAt(p).height * FarKeep(p) + SEA_LEVEL; }
                float4 here = tex2Dlod(_State, float4((floor((p / _Domain + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                return RestOn(here);
            }
            // The lip of the great wave, thrown from its crest over whoever rides it; the wave itself is the sea's mesh, and this has its ends in it.
            // b: how far it is thrown here, 0 to 1. It runs along the wave in lengths that come and go.
            #define LIP_HALF 130.0
            float3 GreatLip(float s, float across, out float b, out float skin)
            {
                float age = TsunamiAge(), crest = TSUNAMI_PACE * age - TSUNAMI_FROM;
                b = 0.5 + 0.3 * sin(0.05 * across + 0.3 * age) + 0.12 * sin(0.13 * across - 0.45 * age); // never closed nor torn off: that looked like paper
                b *= lerp(0.45, 1.0, smoothstep(-170.0, -60.0, crest)) * smoothstep(-230.0, -170.0, crest) * (1.0 - smoothstep(-8.0, 12.0, crest)) * (1.0 - smoothstep(0.75, 1.0, abs(across) / LIP_HALF));
                float ragged = 1.0 + 0.05 * sin(0.37 * across + age), far = b * ragged;
                float ahead, y, sinks = 1.4 * (1.0 - smoothstep(0.0, 0.2, b)), peak = 2.2 + 1.6 * b * sin(0.071 * across - 0.2 * age); // its top goes up and down along the wave
                if (s < 0.3)
                {
                    float q = s / 0.3;
                    ahead = -7.0 * (1.0 - q);
                    y = TsunamiRise(crest + ahead, age) + peak * q * q * q - 4.0 * (1.0 - q) * (1.0 - q);
                    skin = ahead;
                }
                else
                {
                    bool over = s < 0.62;
                    float q = over ? (s - 0.3) / 0.32 : 1.0 - (s - 0.62) / 0.3, t = far * max(q, 0.0);
                    ahead = 14.0 * t;
                    y = TsunamiRise(crest, age) + peak + 5.0 * t - 17.0 * t * t;
                    skin = 17.0 * far * (over ? max(q, 0.0) : 2.0 - max(q, 0.0));
                    if (!over)
                    {
                        float2 way = normalize(float2(14.0, 5.0 - 34.0 * t));
                        float2 under = float2(ahead, y) + float2(way.y, -way.x) * lerp(2.3, 0.25, saturate(q));
                        float into = smoothstep(0.86, 1.0, s);
                        // Its root lies deep in the wave: the solver's water stands a little lower than the formula, and one saw the sky between.
                        ahead = lerp(under.x, -5.0, into);
                        y = lerp(under.y, TsunamiRise(crest, age) - 11.0, into * into);
                    }
                }
                skin += crest;
                float2 p = _SwellHeading.xy * (crest + ahead) + TubeRight() * across;
                return float3(p.x, y + SEA_LEVEL - sinks, p.y);
            }
            // skin: metres along it, so that what drifts on the water runs up the wall and over.
            float3 TubePoint(TubeWave t, float s, float across, out float b, out float skin)
            {
                [branch] if (_QWTsunami > 0.0) return GreatLip(s, across, b, skin);
                float high = TubeHigh(t, across), c = across + 3.1 * t.number, scale = max(high, 0.6);
                b = TubeBreaks(t, across);
                float rolls = TubeRolls(t, across);
                float2 q = TubeShape(s, b, 0.98 + 0.05 * sin(0.9 * c) + 0.03 * sin(1.9 * c + 1.0), rolls) + TubeBoils(s, across, b, rolls);
                float crest = TubeCrest(t, across), broken = LEANS(b);
                float2 p = _SwellHeading.xy * (crest + q.x * scale) + TubeRight() * across;
                float over = s < AT_CREST ? 0.0 : s < AT_LIP ? 1.6 * (s - AT_CREST) / (AT_LIP - AT_CREST) : s < AT_FOOT ? 1.6 + 3.1 * (s - AT_LIP) / (AT_FOOT - AT_LIP) : q.x + 3.65;
                skin = crest + scale * (s < AT_CREST ? q.x : lerp(q.x + 0.8 * (1.0 - q.y), over, broken));
                // At its ends it dives under the water around it, and all of it does once the solver has the white water.
                float shows = smoothstep(0.12, 0.6, high) * smoothstep(0.0, 0.12, s) * (1.0 - smoothstep(0.90, 1.0, s));
                float dives = 0.02 - 0.15 * max(1.0 - smoothstep(0.0, 0.04, s), smoothstep(0.96, 1.0, s)) - 0.15 * (1.0 - smoothstep(0.05, 0.3, high));
                float sinks = smoothstep(3.1, 3.9, b) * (0.3 + 0.7 * high * rolls); // whole, not laid on the water: see CurlPoint
                return float3(p.x, lerp(min(RestAt(p), SEA_LEVEL + 0.4 + high) + dives, SEA_LEVEL + high * q.y, shows) - sinks, p.y);
            }
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                int2 at = int2(v.globalTexcoord.xy * float2(2 * (TUBE_S + 1), TUBE_L + 1));
                bool faces = at.x > TUBE_S;
                if (faces) at.x -= TUBE_S + 1;
                TubeWave t = TubeNow();
                float across = TUBE_MIDDLE + TUBE_HALF * (2.0 * at.y / TUBE_L - 1.0), s = at.x / (float)TUBE_S, b, skin;
                float lies = TSUNAMI_PACE * TsunamiAge() - TSUNAMI_FROM;
                bool great = _QWTsunami > 0.0 && lies > -230.0 && lies < 12.0;
                if (great) across = LIP_HALF * (2.0 * at.y / TUBE_L - 1.0);
                if (!great && t.high < 0.12) return float4(0.0, 0.0, 0.0, -1.0);
                float3 p = TubePoint(t, s, across, b, skin);
                if (faces)
                {
                    const float ds = 0.4 / TUBE_S;
                    float no, no2;
                    float3 way = TubePoint(t, min(s + ds, 1.0), across, no, no2) - TubePoint(t, max(s - ds, 0.0), across, no, no2);
                    float3 side = TubePoint(t, s, across + 0.3, no, no2) - TubePoint(t, s, across - 0.3, no, no2);
                    float3 n = cross(way, side);
                    return float4(dot(n, n) > 1e-12 ? normalize(n) : float3(0, 1, 0), skin);
                }
                if (great) return float4(p, 1.2 * exp(-pow((s - 0.62) / (s < 0.62 ? 0.045 : 0.075), 2.0)) + 0.36 * smoothstep(0.22, 0.6, s) * (1.0 - smoothstep(0.62, 0.72, s)));
                // White: the edge of the lip, streaks down its back, and all of it as it falls in.
                float lip = exp(-pow((s - AT_LIP) / 0.045, 2.0)) * smoothstep(0.05, 0.4, b);
                float throws = smoothstep(AT_CREST - 0.04, AT_LIP, s) * (1.0 - smoothstep(AT_LIP, AT_LIP + 0.10, s)) * smoothstep(0.2, 0.9, b);
                float falls = smoothstep(1.35, 1.9, b) * smoothstep(0.18, 0.32, s) * (1.0 - smoothstep(0.62, 0.76, s));
                return float4(p, LIES(max(max(max(1.1 * lip, 0.36 * throws), 1.2 * falls), TubeSplash(s, b)), p.y - RestAt(p.xz)));
            }
            ENDHLSL
        }
        Pass
        {
            // Finds the fronts of the solver's own waves, follows them and lets them break: see Tube.hlsl.
            // A front is where the water drops most within a metre. Which wave is meant tells the clock: the crests of the main swell are counted,
            // and one after the other is taken up as it comes in over the solver's rim, in one of the two pairs of rows.
            Name "Curls"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            #define CURL_BORN -35.0
            #define CURL_LEAST 0.40 // metres from trough to top: lower waves run out as they are
            float4 Was(int x, int y) { return tex2Dlod(_SelfTexture2D, float4((x + 0.5) / CURL_WIDE, (y + 0.5) / 4.0, 0, 0)); }
            // x: level, y: depth
            float2 LevelAt(float along, float across)
            {
                float2 p = _SwellHeading.xy * along + TubeRight() * across;
                float4 s = tex2Dlod(_State, float4((floor((clamp(p / _Domain, -0.499, 0.499) + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                return float2(s.x + s.w, s.x);
            }
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                int2 at = int2(v.globalTexcoord.xy * float2(CURL_WIDE, 4.0));
                int slot = at.y / 2, row = 2 * slot, x = at.x;
                bool second = at.y != row;
                [branch] if (_QWRest > 0.5 || x > CURL_ALL || (x == CURL_ALL && second)) return 0;
                [branch] if (x > CURL_L)
                {
                    float from = 99.0, to = -99.0, any_ = 0.0;
                    [loop] for (int i = 0; i <= CURL_L; i++)
                    {
                        float4 c = Was(i, row);
                        if (c.y > 0.1 && c.z > -1.15 && c.z < 2.7) { from = min(from, c.x); to = max(to, c.x); any_ = 1.0; }
                    }
                    return float4(from, to, any_, 0.0);
                }
                float dt = min(unity_DeltaTime.x, 0.66 * (_Domain / 512.0) / (sqrt(9.81 * 2.6) + 1.6)); // the solver's own time
                float across = CURL_MIDDLE + CURL_HALF * (2.0 * x / CURL_L - 1.0);
                float4 a = Was(x, row), z = Was(x, row + 1);
                // The latest of its waves that has come in.
                SwellRead();
                float4 w = _SwellWave[0];
                float2 k = float2(dot(w.xy, _SwellHeading.xy), dot(w.xy, TubeRight())); // of the main wave, along its way and across
                float at0 = clamp(2.0 + _QWSetPeriod, 0.0, SWELL_PERIODS - 1.0), t = SwellClock() / 3600.0, start = SWELL_WAVE[(int)(at0 + 0.5) * SWELL_COUNT].w;
                float turns = w.z * t - (start + k.y * CURL_MIDDLE) / 6.2831853;
                float n = floor(turns - k.x * CURL_BORN / 6.2831853);
                n -= abs(fmod(n - slot, 2.0));
                bool born = abs(z.x - n) > 0.5;
                if (born)
                {
                    a = float4((6.2831853 * (turns - n) - k.y * (across - CURL_MIDDLE)) / k.x + 2.0, 0.0, -1.2, SEA_LEVEL);
                    z = float4(n, 0.0, 0.0, 0.0);
                }
                [branch] if (a.z < 2.9)
                {
                    float4 one = Was(max(x - 1, 0), row), two = Was(min(x + 1, CURL_L), row);
                    if (born) one = two = a;
                    float2 before = LevelAt(a.x + 1.2, across);
                    a.x += sqrt(9.81 * clamp(before.y + 0.6 * z.y, 0.3, 4.0)) * dt;
                    // Look around for the front.
                    float sum = 0.0, place = 0.0, most = 0.0;
                    [loop] for (int j = -10; j <= 10; j++)
                    {
                        float off = 0.28 * j;
                        float2 up = LevelAt(a.x + off - 0.45, across), down = LevelAt(a.x + off + 0.55, across);
                        float drop = up.y > 0.05 && down.y > 0.05 ? max(up.x - down.x, 0.0) * (1.0 - 0.2 * abs(off)) : 0.0;
                        float much = drop * drop * drop * drop;
                        sum += much; place += much * off; most = max(most, drop);
                    }
                    if (most > 0.05) a.x += place / sum * (1.0 - exp(-9.0 * dt));
                    a.x = lerp(a.x, clamp(0.5 * (one.x + two.x), a.x - 1.0, a.x + 1.0), 1.0 - exp(-5.0 * dt)); // in one line with its neighbours
                    float top = -9.0, low = 9.0, deep = 9.0;
                    [loop] for (int i = 0; i < 8; i++)
                    {
                        float2 up = LevelAt(a.x - 0.1 - 0.35 * i, across), down = LevelAt(a.x + 0.2 + 0.3 * i, across);
                        if (up.y > 0.05) top = max(top, up.x);
                        if (down.y > 0.05) low = min(low, down.x);
                        if (i < 6) deep = min(deep, down.y);
                    }
                    float high = top > -8.0 && low < 8.0 ? clamp(top - low, 0.0, 3.0) : 0.0;
                    z.y = lerp(z.y, high, 1.0 - exp(-7.0 * dt));
                    if (low < 8.0) a.w = lerp(a.w, low, born ? 1.0 : 1.0 - exp(-7.0 * dt));
                    // Not beside a great one, not in the parted sea.
                    TubeWave great = TubeNow();
                    float sees = smoothstep(CURL_LEAST, CURL_LEAST + 0.15, z.y) * (1.0 - smoothstep(26.0, 31.0, abs(across - CURL_MIDDLE)));
                    if ((great.high > 0.3 && abs(a.x - great.crest) < 11.0) || _QWMosesU > 0.0) sees = 0.0;
                    z.z = lerp(z.z, sees, 1.0 - exp(-5.0 * dt));
                    a.y = 1.35 * z.y * z.z;
                    // It breaks where it stands steep, and beside where it has broken already: so it peels.
                    float others = max(one.z, two.z), least = min(one.z, two.z);
                    bool goes = a.z > -1.19 || (z.y > CURL_LEAST && most > 0.6 * z.y) || (others > a.z + 0.4 && others < 2.9);
                    if (goes) a.z += dt / (0.62 * sqrt(max(z.y, 0.45))) * (a.z > 1.0 && a.z < 1.5 ? 0.5 : 1.0) * (deep < 0.3 && a.z > 0.0 ? 2.5 : 1.0);
                    if (!born) a.z = min(a.z, max(least + 0.5, Was(x, row).z));
                    if (a.z > 2.7 || a.x > 2.0 || _QWTsunami > 0.0) a.yz = float2(0.0, 3.0);
                }
                return second ? z : a;
            }
            ENDHLSL
        }
        Pass
        {
            // The mesh of the curls, as that of the great tunnel above: CURL_M + 1 cross-sections for each of the two.
            Name "Curl points"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float RestAt(float2 p)
            {
                // Soft between the cells: the mesh lies close over the water here.
                float2 q = clamp((p / _Domain + 0.5) * 512.0 - 0.5, 0.0, 510.99), i = floor(q), f = q - i;
                #define QW_AT(x, y) RestOn(tex2Dlod(_State, float4((i + float2(x, y) + 0.5) / 512.0, 0, 0)))
                return lerp(lerp(QW_AT(0, 0), QW_AT(1, 0), f.x), lerp(QW_AT(0, 1), QW_AT(1, 1), f.x), f.y);
            }
            float3 CurlPoint(int slot, float s, float across, out float b, out float skin)
            {
                float4 c = CurlHere(slot, across);
                float scale = max(c.y, 0.35), crest = c.x - CURL_BACK * scale, m = across + 7.3 * slot;
                b = c.z;
                float falls = CURL_FALLS(b);
                float2 q = TubeShape(s, min(b, 1.44), 0.98 + 0.06 * sin(1.7 * m) + 0.04 * sin(3.7 * m + 1.0), 0.5);
                q.x += 0.35 * falls * smoothstep(AT_CREST, AT_LIP, s);
                float2 p = _SwellHeading.xy * (crest + q.x * scale) + TubeRight() * across;
                float broken = LEANS(b);
                float over = s < AT_CREST ? 0.0 : s < AT_LIP ? 1.6 * (s - AT_CREST) / (AT_LIP - AT_CREST) : s < AT_FOOT ? 1.6 + 3.1 * (s - AT_LIP) / (AT_FOOT - AT_LIP) : q.x + 3.65;
                skin = crest + scale * (s < AT_CREST ? q.x : lerp(q.x + 0.8 * (1.0 - q.y), over, broken));
                // It comes up out of the water as that begins to lean, and sinks back into it whole: laid on the water while it did, it took on the
                // solver's front, a cliff two cells wide, and its points jumped up and down that by turns.
                float grown = smoothstep(0.12, 0.4, c.y) * smoothstep(-1.1, -0.2, b) * (1.0 - falls);
                float y = c.w + c.y * q.y - (1.0 - grown) * (0.35 + 1.15 * c.y); // all of it, the highest too: where one cross-section was done before the next, what still stood out was a shard
                // Behind its crest it lies on the water, ahead of its foot it goes under. Never up on a stone or a pile: there it stood as a spike.
                float rest = min(RestAt(p), c.w + max(c.y, 0.2) + 0.1);
                y = lerp(y, max(y, rest + 0.01), grown * (1.0 - smoothstep(0.18, AT_CREST, s)));
                y = lerp(y, min(rest, c.w + 0.25) - 0.12, smoothstep(0.90, 1.0, s));
                y -= 0.12 * (1.0 - smoothstep(0.0, 0.05, s));
                return float3(p.x, y, p.y);
            }
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                int2 at = int2(v.globalTexcoord.xy * float2(2 * (TUBE_S + 1), 2 * (CURL_M + 1)));
                bool faces = at.x > TUBE_S;
                if (faces) at.x -= TUBE_S + 1;
                int slot = at.y / (CURL_M + 1);
                [branch] if (_QWRest > 0.5 || CurlTexel(CURL_ALL, 2 * slot).z < 0.5) return float4(0.0, 0.0, 0.0, -1.0);
                float across = CURL_MIDDLE + CURL_HALF * (2.0 * (at.y - slot * (CURL_M + 1)) / CURL_M - 1.0), s = at.x / (float)TUBE_S, b, skin;
                float3 p = CurlPoint(slot, s, across, b, skin);
                if (faces)
                {
                    const float ds = 0.4 / TUBE_S;
                    float no, no2;
                    float3 way = CurlPoint(slot, min(s + ds, 1.0), across, no, no2) - CurlPoint(slot, max(s - ds, 0.0), across, no, no2);
                    float3 side = CurlPoint(slot, s, across + 1.0, no, no2) - CurlPoint(slot, s, across - 1.0, no, no2);
                    float3 n = cross(way, side);
                    return float4(dot(n, n) > 1e-12 ? normalize(n) : float3(0, 1, 0), skin);
                }
                float lip = exp(-pow((s - AT_LIP) / 0.045, 2.0)) * smoothstep(0.05, 0.4, b);
                float throws = smoothstep(AT_CREST - 0.04, AT_LIP, s) * (1.0 - smoothstep(AT_LIP, AT_LIP + 0.10, s)) * smoothstep(0.2, 0.9, b);
                float falls = max(smoothstep(0.95, 1.4, b) * smoothstep(0.12, 0.3, s) * (1.0 - smoothstep(0.66, 0.84, s)), smoothstep(1.2, 1.35, b) * smoothstep(0.12, 0.3, s) * (1.0 - smoothstep(0.80, 0.90, s)));
                return float4(p, LIES(max(max(max(1.1 * lip, 0.5 * throws), 1.2 * falls), TubeSplash(s, b)) * smoothstep(0.12, 0.35, CurlHere(slot, across).y), p.y - RestAt(p.xz)));
            }
            ENDHLSL
        }
        Pass
        {
            // A column for each wave of the swell: how it runs and where it is now, how high it is and which way it goes. See SwellRead.
            Name "Swell now"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                SwellNow();
                int i = min((int)(v.globalTexcoord.x * SWELL_COUNT), SWELL_COUNT - 1);
                return v.globalTexcoord.y < 0.5 ? _SwellWave[i] : _SwellAmp[i];
            }
            ENDHLSL
        }
        Pass
        {
            // The open sea over the outer metres of the beach's water, which follow it (ContinuityCell): height and speed. Four cells to one here, for it
            // is a smooth thing; worked out by each cell it was the dearest part of the whole solver.
            Name "Swell at the rim"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                float2 p = (v.globalTexcoord.xy - 0.5) * _Domain;
                [branch] if (max(abs(p.x), abs(p.y)) < 0.5 * _Domain - RIM - 1.2) return 0.0;
                SwellRead();
                SeaSample sea = SeaAt(p);
                AddTsunami(p, sea);
                return float4(sea.height, sea.velocity, 0.0);
            }
            ENDHLSL
        }
        Pass
        {
            // The drawn water, evened out over a metre: for those points of its mesh that stand that far apart. A front is two cells wide; it fell
            // between them, and from the beach looked like the teeth of a saw. x: height times how much of it is water, y: how much is.
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                float2 cell = floor(v.globalTexcoord.xy * 512.0);
                float2 sum = 0.0;
                [unroll] for (int j = 0; j < 4; j++)
                    [unroll] for (int i = 0; i < 4; i++)
                    {
                        float2 off = 2.0 * float2(i, j) - 3.0, near = 1.0 - abs(off) / 5.0;
                        float4 s = tex2Dlod(_State, float4((cell + off) / 512.0, 0, 0)); // here the drawn surface: between four cells
                        float wet = near.x * near.y * smoothstep(0.03, 0.12, s.y);
                        sum += float2(s.x, 1.0) * wet;
                    }
                return float4(sum / 5.76, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
