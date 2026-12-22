// Pass 0: where players, hands and tools are, and how fast. Pass 1: which are near each 2.25 m tile. Pass 2: the sand they work. Pass 3: what the water guns did.
Shader "QuestWater/World/Touch"
{
    Properties
    {
        [NoScaleOffset] _Touch("Touch", 2D) = "black" {}
        [NoScaleOffset] _Tiles("Tiles", 2D) = "black" {}
        [NoScaleOffset] _Sand("Sand as it was", 2D) = "black" {}
        [NoScaleOffset] _Orb("Water on the wand", 2D) = "black" {}
        [NoScaleOffset] _Jets("Jets", 2D) = "black" {}
    }
    SubShader
    {
        Lighting Off Blend Off ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #define _SelfTexture2D _SelfTexture2D_low
        #include "UnityCustomRenderTexture.cginc"
        #undef _SelfTexture2D
        sampler2D_float _SelfTexture2D, _Touch, _Tiles, _Sand, _Jets;
        #include "Touch.hlsl"
        #include "Orb.hlsl"
        float4 Row(sampler2D_float map, int k, float row) { return tex2Dlod(map, float4((k + 0.5) / TOUCH_WIDE, (row + 0.5) / 2.0, 0, 0)); }
        ENDHLSL

        Pass
        {
            Name "Touch"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float4 _QWBody0, _QWBody1, _QWBody2, _QWBody3, _QWBody4, _QWBody5, _QWBody6, _QWBody7,
                   _QWBody8, _QWBody9, _QWBody10, _QWBody11, _QWBody12, _QWBody13, _QWBody14;
            #include "TouchGlobals.hlsl"
            #define JET_READ(x, y) tex2Dlod(_Jets, float4(((x) + 0.5) / JET_COLUMNS, ((y) + 0.5) / (2.0 * JETS), 0, 0))
            #include "JetTrail.hlsl"
            sampler2D_float _QWWater; // set by a graph, as _QWWet below

            // Where the jet of a water gun comes down on sand or water, or meets a player.
            float4 Jet(int gun, bool first)
            {
                // Only heads are known: a body is what hangs below one. Who holds the gun is behind its muzzle.
                float4 heads[BODIES - 1] = { _QWBody0, _QWBody1, _QWBody2, _QWBody3, _QWBody4, _QWBody5, _QWBody6, _QWBody7,
                    _QWBody8, _QWBody9, _QWBody10, _QWBody11, _QWBody12, _QWBody13, _QWBody14 };
                // Along the water that is in the air now, from the muzzle on, until it meets something.
                const float stride = JET_LONGEST / 32.0;
                float4 from; float3 way;
                float3 was = 0.0; bool had = false;
                [loop] for (int i = 0; i <= 32; i++)
                {
                    float t = i * stride;
                    JetThen(gun, t, from, way);
                    if (from.w < 0.05) { had = false; continue; }
                    float3 speed = way * JET_SPEED(from.w), p = from.xyz + speed * t;
                    p.y -= 4.9 * t * t;
                    speed.y -= 9.8 * t;
                    if (had)
                    {
                        float3 step_ = p - was;
                        float flat_ = max(dot(step_.xz, step_.xz), 1e-4), part = 9.0, level = 0.0;
                        [loop] for (int b = 0; b < BODIES - 1; b++)
                        {
                            float3 head = heads[b].xyz;
                            if (dot(abs(head), 1) == 0.0) continue;
                            float at = saturate(dot(head.xz - was.xz, step_.xz) / flat_);
                            float3 q = was + step_ * at;
                            if (t - stride * (1.0 - at) < 0.03 || distance(q.xz, head.xz) > 0.3 || q.y > head.y + 0.25 || q.y < head.y - 1.6 || at >= part) continue;
                            part = max(at - 0.2 / sqrt(flat_), 0.0);
                            level = was.y + step_.y * part;
                        }
                        float4 s = tex2Dlod(_QWWater, float4((floor((clamp(p.xz, -35.8, 35.8) / 72.0 + 0.5) * 512.0) + 0.5) / 512.0, 0, 0));
                        float ground = s.x + s.w, over = was.y - ground;
                        if (p.y < ground)
                        {
                            float at = saturate(over / max(was.y - p.y, 1e-3));
                            if (at < part) { part = at; level = ground; }
                        }
                        if (part < 2.0)
                        {
                            float3 q = was + step_ * part;
                            return first ? float4(q.x, level, q.z, from.w) : float4(speed, max(t - stride * (1.0 - part), 0.01));
                        }
                    }
                    was = p;
                    had = true;
                }
                return 0;
            }

            // Place, and how upright it is held.
            float4 Now(int k)
            {
                float4 at[TOUCHES] = { _QWBody0, _QWBody1, _QWBody2, _QWBody3, _QWBody4, _QWBody5, _QWBody6, _QWBody7,
                    _QWBody8, _QWBody9, _QWBody10, _QWBody11, _QWBody12, _QWBody13, _QWBody14, TOUCH_OF(_QWMe),
                    TOUCH_OF(_QWHand0), TOUCH_OF(_QWHand1), TOUCH_OF(_QWTool0), TOUCH_OF(_QWTool1), TOUCH_OF(_QWTool2),
                    TOUCH_OF(_QWTool3), TOUCH_OF(_QWTool4),
                    TOUCH_OF(_QWOther0), TOUCH_OF(_QWOther1), TOUCH_OF(_QWOther2), TOUCH_OF(_QWOther3),
                    TOUCH_OF(_QWOther4), TOUCH_OF(_QWOther5), TOUCH_OF(_QWOther6), TOUCH_OF(_QWOther7), float4(0, 0, 0, 0) };
                // This player also comes in the list of all players: once is enough.
                if (k < BODIES - 1 && distance(at[k].xyz, at[BODIES - 1].xyz) < 0.4) return 0;
                return at[k];
            }
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                int k = (int)(v.globalTexcoord.x * TOUCH_WIDE);
                if (k >= JET_AT + JETS) return 0;
                if (k >= JET_AT) return Jet(k - JET_AT, v.globalTexcoord.y < 0.5);
                float4 now = Now(k);
                float face = k == SHOVEL ? _QWTool0F : 0.0;
                if (v.globalTexcoord.y < 0.5) return now;
                float3 was = Row(_SelfTexture2D, k, 0).xyz, way = now.xyz - was;
                // Arriving, leaving and teleporting are not pushes.
                if (dot(abs(was), 1) == 0.0 || dot(abs(now.xyz), 1) == 0.0 || dot(way, way) > 0.5) return float4(0, 0, 0, face);
                float3 speed = way / max(unity_DeltaTime.x, 0.004);
                return float4(lerp(Row(_SelfTexture2D, k, 1).xyz, speed, 0.4), face);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Tiles"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                const float side = 72.0 / TILES;
                float2 centre = (floor(v.globalTexcoord.xy * TILES) + 0.5) * side - 36.0;
                uint near = 0;
                for (int k = 0; k < ACTIVE; k++)
                {
                    float3 t = Row(_Touch, k, 0).xyz;
                    float2 d = abs(t.xz - centre);
                    if (dot(abs(t), 1) > 0.0 && max(d.x, d.y) < 0.5 * side + TOUCH_REACH) near |= 1u << k;
                }
                for (int j = 0; j < JETS; j++)
                {
                    float4 t = Row(_Touch, JET_AT + j, 0);
                    float2 d = abs(t.xz - centre);
                    if (t.w > 0.0 && max(d.x, d.y) < 0.5 * side + TOUCH_REACH) near |= 1u << JET;
                }
                float4 lifts = OrbAt(ORB_ASK), falls = OrbAt(ORB_FLOOD), all_ = PackNear(near);
                float2 a = abs(lifts.xy - centre), b = abs(falls.xy - centre);
                if (lifts.w > 0.0 && max(a.x, a.y) < 0.5 * side + 2.2 * lifts.z || falls.w > 0.0 && max(b.x, b.y) < 0.5 * side + 2.2 * falls.z) all_.x += 256.0;
                return all_;
            }
            ENDHLSL
        }
        Pass
        {
            // x: sand added or taken, y: firmness (0 dry, 1 damp, 2 packed wall), zw: slope of x
            Name "Dig"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            float _QWRakeX, _QWRakeY, _QWRakeZ, _QWRakeA, _QWRakeU, _QWRakeB;
            #define MOULD(i) float _QWMould##i##X, _QWMould##i##Y, _QWMould##i##Z, _QWMould##i##A, _QWMould##i##U, _QWMould##i##B;
            MOULD(0) MOULD(1) MOULD(2) MOULD(3)
            #undef MOULD
            sampler2D _QWWet; // the foam map, set by a graph: as a material texture it would close a circle of updates

            float4 Sand(float2 uv) { return tex2Dlod(_SelfTexture2D, float4(uv, 0, 0)); }
            // What a mould or the trowel packed keeps its shape to the millimetre, whatever lies beside it, until water or feet soften it.
            #define PACKED 1.5
            // Steepest slope that stands: 32 degrees dry, 52 damp, nearly upright when packed.
            float Holds(float firm) { return firm < 1.0 ? lerp(0.62, 1.3, firm) : lerp(1.3, 9.0, firm - 1.0); }
            // Sand sliding in from one side. Both sides work out the same amount, so none is lost.
            float Slide(float4 here, float4 there, float cell)
            {
                float d = there.x - here.x;
                if ((d > 0.0 ? there.y : here.y) > PACKED) return 0.0;
                return 0.2 * sign(d) * max(abs(d) - cell * 0.5 * (Holds(here.y) + Holds(there.y)), 0.0);
            }
            float Hash(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }

            float _QWFlood; // 1 while the great wave runs over the beach
            float4 Ground(float2 p) { return tex2Dlod(_Sand, float4(p / 72.0 + 0.5, 0, 0)); }
            // The castle kit: how high a mould fills the sand at p, or far below when it does not. at: its opening, way: its right, up: 1 with the
            // opening up. 0 square tower, 1 round tower with a pointed roof, 2 wall, 3 gate. A piece keeps to the points of the sand's mesh, 12.5 cm
            // apart, or its battlements would fall between them; walls turn in steps of 45 degrees, so that they meet.
            float Moulded(int kind, float2 p, float3 at, float2 way, float up)
            {
                const float no = -99.0;
                if (up > -0.8 || length(p - at.xz) > 0.65) return no;
                float turn = kind < 2 ? 0.0 : round(atan2(way.y, way.x) / 0.7853982) * 0.7853982;
                way = float2(cos(turn), sin(turn));
                float2 over = float2(-way.y, way.x), middle = DIG_CENTRE + round((at.xz - DIG_CENTRE) / 0.125) * 0.125, q = p - middle;
                q = abs(float2(dot(q, way), dot(q, over)));
                // Every edge lies midway between points of the sand's meshes, 12.5 cm apart and around the player 6 cm: on a point it would come out ragged.
                float2 edge = kind < 2 ? float2(0.4, 0.4) : float2(0.56, 0.34);
                bool2 tooth = abs(q - 0.25 * round(q / 0.25)) < 0.09;
                float high = no, r = length(q);
                if (kind == 0 && max(q.x, q.y) < 0.281) high = 0.3 + (max(q.x, q.y) > 0.16 && all(tooth) ? 0.11 : 0.0);
                if (kind == 1 && r < 0.296) high = 0.4 + 0.24 * saturate(1.0 - r / 0.2);
                if (kind == 2 && q.x < 0.466 && q.y < 0.216) high = 0.28 + (q.y > 0.094 && tooth.x ? 0.11 : 0.0);
                if (kind == 3 && q.x > 0.156 && q.x < 0.466 && q.y < 0.216) high = 0.42 + (q.y > 0.094 ? 0.11 : 0.0);
                if (high < 0.0) return no;
                // Pressed on the sand? Measured beside it, at the lowest place: next to it may already stand another piece.
                float ground = 99.0;
                for (int c = 0; c < 4; c++)
                {
                    float2 s = middle + way * edge.x * (c < 2 ? 1.0 : -1.0) + over * edge.y * (c % 2 ? 1.0 : -1.0);
                    ground = min(ground, Ground(s).x + Sand(DigUV(s)).x);
                }
                float gap = at.y - ground;
                return gap < 0.11 && gap > -0.35 ? at.y + high : no;
            }
            // 0 while a pail or the shovel pours over a mould that stands with its opening up: then all of it stays in there (the graph "Fills with sand").
            float Open(float4 from)
            {
                #define MOULD(i) if (_QWMould##i##U > 0.7 && from.y > _QWMould##i##Y - 0.05 && distance(from.xz, float2(_QWMould##i##X, _QWMould##i##Z)) < 0.5) return 0.0;
                MOULD(0) MOULD(1) MOULD(2) MOULD(3)
                #undef MOULD
                return 1.0;
            }
            // Sand poured beside something packed leaves it alone; only right on top it buries it.
            float Lands(float firm, float off) { return firm > PACKED ? smoothstep(0.6, 0.3, off) : 1.0; }
            // Metres of sand the blade takes at p in this frame. A full shovel takes no more.
            float Scoop(float2 p, float added, float4 t, float litres, float dt)
            {
                const float r = SHOVEL_WIDE;
                float d = length(p - t.xz), ground = Ground(p).x, top = ground + added;
                float blade = max(t.y - 0.05 + 0.1 * d * d / (r * r), ground - DIG_DEEP);
                if (t.w < 0.5 || d > r || top < blade) return 0.0;
                return (top - blade) * (1.0 - exp(-20.0 * dt)) * DigInside(p) * saturate((SHOVEL_HOLDS - litres) * 0.5);
            }
            float Over(float4 t) { float2 uv = DigUV(t.xz); return t.y - Ground(t.xz).x - (all(abs(uv - 0.5) < 0.49) ? Sand(uv).x : 0.0); }

            // What the shovel carries: exactly what its blade took from the points around it.
            float4 Carried(float2 held, float e, float cell, float dt)
            {
                float4 t = Row(_Touch, SHOVEL, 0);
                float face = Row(_Touch, SHOVEL, 1).w, over = Over(t);
                if (dot(abs(t.xyz), 1) == 0.0) return float4(0, 0, held);
                if (Pours(t, face, held, over))
                {
                    held.x *= exp(-5.0 * dt);
                    return float4(0, 0, held.x < 0.05 ? float2(0, 0) : held);
                }
                float2 middle = (floor(DigUV(t.xz) / e) + 0.5) * e;
                float taken = 0.0;
                if (t.w > 0.5 && over < 0.3)
                    [loop] for (int j = -8; j <= 8; j++)
                        [loop] for (int i = -8; i <= 8; i++)
                        {
                            float2 at = middle + float2(i, j) * e;
                            if (all(abs(at - 0.5) < 0.5)) taken += Scoop((at - 0.5) * DIG_SIDE + DIG_CENTRE, Sand(at).x, t, held.x, dt);
                        }
                taken *= cell * cell * 1000.0;
                held.x += taken;
                // The face that comes up with the sand carries it.
                if (held.x < 0.05 || taken > 0.01 || abs(held.y) < 1.5)
                {
                    float side = abs(face) > 0.1 ? sign(face) : (held.y < 0.0 ? -1.0 : 1.0);
                    held.y = side * (held.x > 0.05 && taken < 0.01 && over > 0.03 && abs(face) > 0.5 ? 2.0 : 1.0);
                }
                return float4(0, 0, held);
            }

            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                float2 uv = v.globalTexcoord.xy;
                float2 p = (uv - 0.5) * DIG_SIDE + DIG_CENTRE;
                float e = 1.0 / _CustomRenderTextureWidth, cell = DIG_SIDE * e;
                float dt = min(unity_DeltaTime.x, 0.03);
                float4 C = Sand(uv), E = Sand(uv + float2(e, 0)), W = Sand(uv - float2(e, 0)), S = Sand(uv + float2(0, e)), N = Sand(uv - float2(0, e));
                if (all(uv < e)) return Carried(C.zw, e, cell, dt);
                uint near = UnpackNear(tex2Dlod(_Tiles, float4(p / 72.0 + 0.5, 0, 0)));
                // Most of the beach is as it was, and nothing is near: there only the damp is followed. That is what keeps this map cheap.
                float2 rake = p - float2(_QWRakeX, _QWRakeZ), m0 = p - float2(_QWMould0X, _QWMould0Z), m1 = p - float2(_QWMould1X, _QWMould1Z), m2 = p - float2(_QWMould2X, _QWMould2Z), m3 = p - float2(_QWMould3X, _QWMould3Z);
                float gap_ = min(dot(rake, rake), min(min(dot(m0, m0), dot(m1, m1)), min(dot(m2, m2), dot(m3, m3))));
                [branch]
                if (near == 0 && gap_ > 0.49 && C.y <= 1.0 && max(max(abs(C.x), abs(E.x)), max(abs(W.x), max(abs(S.x), abs(N.x)))) < 1e-4)
                {
                    float damp = tex2Dlod(_QWWet, float4(p / 72.0 + 0.5, 0, 0)).y;
                    return float4(0, damp > 0.995 ? lerp(C.y, 0.35, 1.0 - exp(-1.5 * dt)) : lerp(C.y, damp, 1.0 - exp(-2.0 * dt)), 0, 0);
                }
                float added = C.x + Slide(C, E, cell) + Slide(C, W, cell) + Slide(C, S, cell) + Slide(C, N, cell);
                float firm = C.y;

                float wet = tex2Dlod(_QWWet, float4(p / 72.0 + 0.5, 0, 0)).y;
                if (firm > 1.0)
                {
                    // Water that runs round its foot gets into it as well.
                    const float o = 0.22 / 72.0;
                    float2 w = p / 72.0 + 0.5;
                    wet = max(wet, max(max(tex2Dlod(_QWWet, float4(w + float2(o, 0), 0, 0)).y, tex2Dlod(_QWWet, float4(w - float2(o, 0), 0, 0)).y),
                                       max(tex2Dlod(_QWWet, float4(w + float2(0, o), 0, 0)).y, tex2Dlod(_QWWet, float4(w - float2(0, o), 0, 0)).y)));
                }
                bool washed = wet > 0.995;
                if (washed) firm = lerp(firm, 0.35, 1.0 - exp(-1.5 * dt));
                else if (firm < 1.0) firm = lerp(firm, wet, 1.0 - exp(-2.0 * dt));

                // The sea levels it in a minute or so, the wind in a quarter of an hour; not what is packed. Seldom and in
                // bites of 2 %: smaller steps get lost at 16 bits, or grow to many times their size, as the device rounds.
                float chance = sqrt(50.0 * dt / (washed ? _QWFlood > 0.5 ? 2.5 : 45.0 : 900.0)); // two throws: one is too coarse for so rare a thing
                float3 dice = float3(floor(uv / e), frac(_Time.y) * 977.0);
                if (washed && _QWFlood > 0.5) firm = min(firm, 1.0); // the great wave leaves no castle
                if ((washed || firm < PACKED) && Hash(dice) < chance && Hash(dice.yxz + 37.7) < chance) added *= 0.98;

                if (near != 0)
                {
                    float ground = tex2Dlod(_Sand, float4(p / 72.0 + 0.5, 0, 0)).x;
                    float inside = DigInside(p);
                    float around = 0.25 * (Sand(uv + float2(0.24 / DIG_SIDE, 0)).x + Sand(uv - float2(0.24 / DIG_SIDE, 0)).x + Sand(uv + float2(0, 0.24 / DIG_SIDE)).x + Sand(uv - float2(0, 0.24 / DIG_SIDE)).x);
                    for (int k = 0; k < ACTIVE; k++)
                    {
                        if (((near >> k) & 1u) == 0) continue;
                        float4 t = Row(_Touch, k, 0);
                        float d = length(p - t.xz), top = ground + added;
                        if (k < BODIES)
                        {
                            // Only the head is known. Who walks leaves a footprint each step, left and right in turn; who sits or lies, a hollow.
                            // Shallow against the sand around, so it does not dig on, and what was built stays.
                            float high = t.y - top;
                            float3 v = Row(_Touch, k, 1).xyz;
                            float speed = length(v.xz), deep = 0.0;
                            if (high > 0.2 && high < 1.0) deep = 0.05 * saturate(1.5 - 1.5 * d * d / (0.3 * 0.3)) * step(d, 0.3);
                            else if (high >= 1.0 && high < 2.3 && speed > 0.25)
                            {
                                float2 way = v.xz / speed, side = float2(-way.y, way.x);
                                float steps = frac(dot(t.xz, way) / 1.3) * 2.0;
                                float2 q = p - t.xz - side * (steps < 1.0 ? -0.09 : 0.09);
                                float m = length(float2(dot(q, way) / 0.12, dot(q, side) / 0.06));
                                if (frac(steps) < 0.16 && m < 1.0) deep = 0.035 * (1.0 - 0.4 * m * m);
                            }
                            float floor_ = max(ground + around - deep, ground - 0.12);
                            if (deep > 0.0 && top > floor_ && added - around < 0.1)
                            {
                                added += (floor_ - top) * (1.0 - exp(-(high < 1.0 ? 4.0 : 60.0) * dt)) * inside;
                                firm = max(firm, 0.6);
                            }
                            // Who walks right through something built treads it down. Not who leans over it at work.
                            if (d < 0.25 && added - around > 0.04 && speed > 0.8 && t.y - ground > 1.1 && high < 2.3)
                            {
                                added -= (added - max(around, 0.0)) * (1.0 - exp(-6.0 * dt)) * inside;
                                firm = lerp(firm, min(firm, 0.5), 1.0 - exp(-12.0 * dt));
                            }
                        }
                        else if (k == JET)
                        {
                            // A jet of water washes sand away, and what was built firm grows soft under it.
                            float wash = 0.0;
                            for (int j = 0; j < JETS; j++) { float4 jet = Row(_Touch, JET_AT + j, 0); float2 off = p - jet.xz; wash += exp(-dot(off, off) / (0.15 * 0.15)) * jet.w; }
                            firm = lerp(firm, min(firm, 0.35), 1.0 - exp(-5.0 * dt * wash));
                            if (added > -0.35) added -= 0.3 * dt * wash * inside;
                        }
                        else if (k < SHOVEL || k > TROWEL)
                        {
                            // A palm on the sand sinks in and packs it. The ground stops the hand, so this stays shallow.
                            float palm = max(t.y - 0.1 + 0.04 * d * d / (0.08 * 0.08), ground - 0.3);
                            if (d < 0.08 && top > palm && top - t.y < 0.3)
                            {
                                added += (palm - top) * (1.0 - exp(-10.0 * dt)) * inside;
                                firm = max(firm, 0.8);
                            }
                        }
                        else if (k == SHOVEL)
                        {
                            float2 held = Sand(0.5 * e).zw;
                            added -= Scoop(p, C.x, t, held.x, dt);
                            if (d < 0.6 && Pours(t, Row(_Touch, k, 1).w, held, Over(t)))
                            {
                                // The same litres spread over a small round patch; they run down into a heap.
                                const float r = 0.19;
                                float pour = exp(-d * d / (r * r)) * inside * Open(t) * Lands(firm, d / r);
                                added += held.x * 0.001 * (held.x * exp(-5.0 * dt) < 0.05 ? 1.0 : 1.0 - exp(-5.0 * dt)) * pour / (3.14159 * r * r);
                                firm = lerp(firm, min(firm, 0.5), saturate(4.0 * dt * pour));
                            }
                        }
                        else if (k == STICK)
                        {
                            // The point takes what stands above it, while the stick points down.
                            const float r = 0.075;
                            float blade = max(t.y - 0.06 + 0.05 * d * d / (r * r), ground - DIG_DEEP);
                            if (t.w > 0.5 && d < r && top > blade) added += (blade - top) * (1.0 - exp(-14.0 * dt)) * inside;
                        }
                        else if (k == SAND_PAIL)
                        {
                            float over = t.y - top;
                            if (t.w < 0.2 && over > 0.2 && over < 2.5)
                            {
                                float pour = exp(-d * d / (SAND_POUR * SAND_POUR)) * inside * Open(t) * Lands(firm, d / SAND_POUR);
                                added += 1.5 * dt * pour;
                                firm = lerp(firm, min(firm, 0.5), saturate(4.0 * dt * pour));
                            }
                        }
                        else if (k == TROWEL)
                        {
                            // A wall grows up to the trowel as it is drawn along, and what stands a little higher is pressed down to it.
                            float speed = length(Row(_Touch, k, 1).xz), gap = t.y - 0.02 - top;
                            if (speed > 0.04 && d < 0.15 && gap < 0.9 && gap > -0.35)
                            {
                                added += (gap > 0.0 ? min(6.0 * dt, gap) : gap * (1.0 - exp(-12.0 * dt))) * inside;
                                firm = 2.0;
                            }
                        }
                    }
                }
                // Rake: five tines draw lines, and what lies uneven is smoothed between them.
                {
                    float2 q = p - float2(_QWRakeX, _QWRakeZ), way = float2(_QWRakeA, _QWRakeB);
                    way /= max(length(way), 0.001);
                    float a = dot(q, way), b = dot(q, float2(-way.y, way.x)), gap = _QWRakeY - Ground(p).x - added;
                    if (_QWRakeU > 0.2 && abs(a) < 0.25 && abs(b) < 0.05 && gap < 0.05 && gap > -0.2)
                    {
                        const float o = 0.24 / DIG_SIDE;
                        float around = 0.25 * (Sand(uv + float2(o, 0)).x + Sand(uv - float2(o, 0)).x + Sand(uv + float2(0, o)).x + Sand(uv - float2(0, o)).x);
                        added += (around - 0.013 * cos(a * 62.8319) - added) * (1.0 - exp(-30.0 * dt)) * DigInside(p);
                        firm = max(firm, 0.6);
                    }
                }
                {
                    #define MOULD(i) Moulded(i, p, float3(_QWMould##i##X, _QWMould##i##Y, _QWMould##i##Z), float2(_QWMould##i##A, _QWMould##i##B), _QWMould##i##U)
                    float filled = max(max(MOULD(0), MOULD(1)), max(MOULD(2), MOULD(3)));
                    if (filled > -50.0)
                    {
                        added += max(filled - Ground(p).x - added, 0.0) * (1.0 - exp(-15.0 * dt)) * DigInside(p);
                        firm = 2.0;
                    }
                }
                return float4(added, firm, (E.x - W.x) / (2.0 * cell), (S.x - N.x) / (2.0 * cell));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Jets"
            HLSLPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment Frag
            JET_GLOBALS(0) JET_GLOBALS(1) JET_GLOBALS(2) JET_GLOBALS(3) JET_GLOBALS(4) JET_GLOBALS(5)
            #define JET_READ(x, y) 0
            #include "JetTrail.hlsl"
            float4 Frag(v2f_customrendertexture v) : SV_Target
            {
                int x = (int)(v.globalTexcoord.x * JET_COLUMNS), y = (int)(v.globalTexcoord.y * 2.0 * JETS), gun = y / 2;
                float now = JetClock() * JET_EACH;
                // This frame's column, and those that went by since the last one.
                float behind = fmod(fmod(floor(now), JET_COLUMNS) - x + JET_COLUMNS, JET_COLUMNS);
                if (behind > 0.0 && behind > now - floor(now - unity_DeltaTime.x * JET_EACH) - frac(now)) return tex2Dlod(_SelfTexture2D, float4(v.globalTexcoord.xy, 0, 0));
                float4 muzzle[JETS] = { EACH_JET(JET_FROM) };
                float3 ways[JETS] = { EACH_JET(JET_WAY) };
                return y - 2 * gun == 0 ? muzzle[gun] : float4(ways[gun], 0);
            }
            ENDHLSL
        }
    }
}
