using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>The bar's roof to sit on, and volleyball that helps: whoever touches the ball in the air sends it over the net to another player.</summary>
    public static partial class WorldSetup
    {
        // ---------------------------------------------------------------- roof

        static float RoofAt(float r) => 3.57f - 0.465f * r; // top of the thatch, as made by the generator
        const float RoofWide = 2.9f;

        static void BarRoof()
        {
            var sand = ColliderBake.ReadSand();
            var bar = GameObject.Find("Beach bar").transform;
            var roof = new GameObject("Roof of the bar").transform;
            roof.SetPositionAndRotation(bar.position, bar.rotation);

            // Two cones, one for feet above and one for heads below.
            const int round = 20;
            var v = new List<Vector3> { new(0, RoofAt(0), 0), new(0, RoofAt(0) - 0.2f, 0) };
            var t = new List<int>();
            for (int i = 0; i < round; i++)
            {
                float a = 2 * Mathf.PI * i / round;
                var rim = new Vector3(Mathf.Sin(a) * RoofWide, RoofAt(RoofWide), Mathf.Cos(a) * RoofWide);
                v.Add(rim);
                v.Add(rim + Vector3.down * 0.12f);
                int p = 2 + 2 * i, q = 2 + 2 * ((i + 1) % round);
                t.AddRange(new[] { 0, p, q, 1, q + 1, p + 1, p, p + 1, q + 1, p, q + 1, q });
            }
            var shell = new Mesh { vertices = v.ToArray(), triangles = t.ToArray() };
            shell.RecalculateBounds();
            var top = new GameObject("Thatch collider");
            top.transform.SetParent(roof, false);
            top.AddComponent<MeshCollider>().sharedMesh = Put(shell, $"{Folder}/Meshes/Roof collider.asset");

            foreach (var (angle, i) in new[] { 130f, 165f, 200f, 235f }.Select((a, i) => (a, i))) // towards the sea
            {
                const float r = 2.3f;
                var seat = Seat(roof, "Roof seat " + (i + 1), Quaternion.Euler(0, angle, 0) * new Vector3(0, RoofAt(r) + 0.02f, r), angle, new Vector3(0.6f, 0.6f, 0.6f));
                seat.GetComponent<BSPointerRange>().Distance = 5; // also from the ground
                seat.Pose = Sitting(-0.4f, -0.4f);
                Exit(seat, sand, new Vector3(0, 0, 1.6f));
            }
        }

        // ---------------------------------------------------------------- volleyball

        const float CourtLong = 3.6f, CourtWide = 2.35f, Flight = 1.5f; // half its length and width, metres; seconds over the net

        static void Volleyball()
        {
            var sand = ColliderBake.ReadSand();
            var net = GameObject.Find("Net").transform;

            // Lines of rope, lying on the sand.
            var v = new List<Vector3>();
            var t = new List<int>();
            void Line(Vector2 a, Vector2 b)
            {
                const int parts = 24;
                var across = new Vector2(b.y - a.y, a.x - b.x).normalized * 0.03f;
                for (int i = 0; i <= parts; i++)
                    foreach (var side in new[] { across, -across })
                    {
                        var p = net.TransformPoint(Flat3(Vector2.Lerp(a, b, (float)i / parts) + side));
                        v.Add(new Vector3(p.x, ColliderBake.Height(sand, p.x, p.z) + 0.025f, p.z));
                        if (i == parts || side == across) continue;
                        int n = v.Count;
                        t.AddRange(new[] { n - 2, n - 1, n, n - 1, n + 1, n });
                    }
            }
            Line(new(-CourtWide, -CourtLong), new(CourtWide, -CourtLong));
            Line(new(-CourtWide, CourtLong), new(CourtWide, CourtLong));
            foreach (float x in new[] { -CourtWide, CourtWide }) Line(new(x, -CourtLong), new(x, CourtLong));
            var mesh = new Mesh { vertices = v.ToArray(), triangles = t.ToArray(), normals = v.Select(_ => Vector3.up).ToArray(), uv = v.Select(_ => Vector2.zero).ToArray(), colors = v.Select(_ => new Color(1, 1, 1, 0)).ToArray() };
            mesh.RecalculateBounds();
            var rope = Prop("Court line", null, new Color(0.16f, 0.42f, 0.5f));
            rope.SetFloat("_Cull", 0);
            Draw(null, "Court lines", Put(mesh, $"{Folder}/Meshes/Court lines.asset"), rope);

            var ball = GameObject.Find("Beach ball");
            var body = ball.GetComponent<Rigidbody>();
            (body.linearDamping, body.angularDamping) = (0.05f, 1.2f);
            Run(ball, VolleyGraph());
            var kept = ball.GetComponent<Variables>().declarations;
            kept.Set("net", net);
            kept.Set("left", GameObject.Find("Left hand").transform);
            kept.Set("right", GameObject.Find("Right hand").transform);
            kept.Set("ready", 0f);
            foreach (var (name, value) in new[] { ("until", -9f), ("awake", 1f), ("claim", 0f), ("side", 1f), ("steer", -9f), ("hit at", -9f), ("age", 99f), ("mine", 0f), ("shown", 0f), ("who", 0f), ("n0", 0f), ("n1", 0f), ("n2", 0f) }) kept.Set(name, value);
            foreach (string name in new[] { "aim", "from", "off" }) kept.Set(name, Vector3.zero);
            kept.Set("text", "");
            var real = ball.transform.Find("Look").GetComponent<MeshRenderer>();
            var twin = Draw(null, "Beach ball in flight", real.GetComponent<MeshFilter>().sharedMesh, real.sharedMaterial);
            twin.position = ball.transform.position;
            twin.localScale = real.transform.lossyScale;
            twin.GetComponent<MeshRenderer>().enabled = false;
            kept.Set("look", real);
            kept.Set("twin", twin);
            kept.Set("twin look", twin.GetComponent<MeshRenderer>());
            kept.Set("users", new List<BSUser>());
        }
        static Vector3 Flat3(Vector2 p) => new(p.x, 0, p.y);

        const string FlyWord = "beachfly";

        /// <summary>
        /// Touched in the air by a hand or a head, the ball flies over the net: to a player there if there is one, or else somewhere into that
        /// half. Only the touch counts, not how well it was hit. On the ground it can be picked up, to serve.
        /// Altspace shows a ball late after it has changed hands, and a rally changes hands at every hit. So a hit is told to all in one word:
        /// from where, to where. Everybody works out the same flight from that and sees a second ball fly it, while the real one is handed over
        /// out of sight. Whoever is hit at can hit that one too, without owning it first.
        /// </summary>
        static ScriptGraphAsset VolleyGraph()
        {
            var g = new FlowGraph { title = "Volleyball", summary = "Aims the ball over the net; everybody flies it on their own device." };
            Type body = typeof(Rigidbody), v3 = typeof(Vector3);
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            ValueOutput Spot(float x, float y) => Of(g, typeof(Transform), "position", x, y);
            ValueOutput TwinAt(float x, float y) => Of(g, typeof(Transform), "position", x, y, Kept(g, "twin", x - 200, y));
            // The ball that one sees: the real one, or the one in flight.
            ValueOutput Seen(float x, float y) => Do(g, v3, "Lerp", x, y, Spot(x - 250, y), TwinAt(x - 250, y + 80), KeptAs(g, "shown", x - 250, y + 160));
            ValueOutput Far(ValueOutput to, float x, float y) => Do(g, v3, "Distance", x, y, Seen(x - 200, y), to);
            ValueOutput Head(float x, float y) => Add(g, new GetLocalUserState(), x, y).userPosition;
            // A place as seen from the net: x along it, y above the sand, z across.
            ValueOutput FromNet(string axis, ValueOutput place, float x, float y)
            {
                var call = Add(g, new InvokeMember(new Member(typeof(Transform), "InverseTransformPoint", new[] { v3 })), x, y);
                Kept(g, "net", x - 200, y - 60).ConnectToValid(call.target);
                place.ConnectToValid(call.inputParameters[0]);
                return Of(g, v3, axis, x + 200, y, call.result);
            }
            ValueOutput Ball(string axis, float x, float y) => FromNet(axis, Seen(x - 200, y + 60), x, y);
            SetVariable Later(string name, float by, float x, float y) => Keep(g, name, Sum(g, Now(x - 300, y + 250), 1, by, x - 150, y + 250), x, y);
            ValueOutput Axis(string name, string axis, float x, float y) => Of(g, v3, axis, x, y, Kept(g, name, x - 200, y));
            ValueOutput Kinematic(float x, float y) => Of(g, body, "isKinematic", x, y);
            InvokeMember Claim(float x, float y) => Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), x, y);

            // Where the ball is on its way, and how fast, "age" seconds after the hit.
            void Arc(Steps s, Func<string, ValueOutput> value, out ValueOutput made)
            {
                var all = Triple(g, s.x, 600);
                foreach (var (axis, i) in new[] { ("x", 0), ("y", 1), ("z", 2) }) value(axis).ConnectToValid(all.inputParameters[i]);
                s.Next(all.enter, all.exit);
                made = all.result;
            }
            ValueOutput Way(string axis, float x, float y) => Less(g, Axis("aim", axis, x - 300, y), Axis("from", axis, x - 300, y + 90), x, y);
            float Row(string axis) => axis == "x" ? 900 : axis == "y" ? 1300 : 1900;
            ValueOutput On(string axis, float x)
            {
                float y = Row(axis);
                var on = Plus(g, Axis("from", axis, x - 500, y - 100), Times(g, Way(axis, x - 700, y), KeptAs(g, "age", x - 700, y + 180), 1 / Flight, x - 400, y), x - 200, y);
                if (axis != "y") return on;
                return Plus(g, on, Times(g, KeptAs(g, "age", x - 700, y + 300), Sum(g, KeptAs(g, "age", x - 900, y + 400), -1, Flight, x - 700, y + 400), 4.905f, x - 400, y + 300), x - 60, y);
            }
            ValueOutput Pace(string axis, float x)
            {
                float y = Row(axis);
                var pace = Times(g, Way(axis, x - 700, y), null, 1 / Flight, x - 400, y);
                return axis == "y" ? Plus(g, pace, Sum(g, KeptAs(g, "age", x - 700, y + 300), -9.81f, 4.905f * Flight, x - 400, y + 300), x - 200, y) : pace;
            }
            void Show(Steps s, bool twin)
            {
                foreach (var (name, on) in new[] { ("twin look", twin), ("look", !twin) })
                {
                    var set = Add(g, new SetMember(new Member(typeof(Renderer), "enabled")), s.x, 600);
                    Kept(g, name, s.x - 150, 760).ConnectToValid(set.target);
                    set.valueInputs[set.input.key].SetDefaultValue(on);
                    s.Next(set.assign, set.assigned);
                }
                var keep = Keep(g, "shown", Plain(g, twin ? 1 : 0, s.x - 150, 760), s.x, 600);
                s.Next(keep.assign, keep.assigned);
            }
            SetMember TwinTo(Steps s, ValueOutput at)
            {
                var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), s.x, 600);
                Kept(g, "twin", s.x - 150, 760).ConnectToValid(put.target);
                at.ConnectToValid(put.input);
                s.Next(put.assign, put.assigned);
                return put;
            }

            var held = AskWhether(g, Add(g, new HolderId(), -2000, 200).isHeld, -1800, 0);
            // It rests while nobody plays: this player far from it, and it not on its way.
            Lazy(g, "awake", Add(g, new Update(), -2900, 0).trigger, 0.15f, Most(g, -2800, 300, Within(g, Spot(-3300, 300), 12, -3000, 300), KeptAs(g, "shown", -3000, 500),
                Beyond(g, Less(g, KeptAs(g, "until", -3300, 600), Now(-3300, 700), -3150, 600), 0, -3000, 600)), -2600, 0).ConnectToValid(held.enter);
            {
                var carried = new Steps(g, held.ifTrue, -1400);
                var rest = Later("ready", 0.35f, carried.x, -2500); // so letting go of it is not yet a hit
                carried.Next(rest.assign, rest.assigned);
                var ends = Keep(g, "until", Plain(g, -9, carried.x - 200, -2300), carried.x, -2500);
                carried.Next(ends.assign, ends.assigned);
                var twin = Ask(g, KeptAs(g, "shown", carried.x - 200, -2300), true, 0.5f, carried.x, -2500);
                carried.Next(twin.enter, twin.ifTrue);
                Show(carried, false);
            }

            // ---- where it is seen
            var old = Keep(g, "age", Less(g, Now(-1700, 400), KeptAs(g, "hit at", -1700, 500), -1500, 400), -1300, 0);
            held.ifFalse.ConnectToValid(old.assign);
            var air = Ask(g, Now(-1200, 300), false, KeptAs(g, "until", -1200, 400), -1000, 0);
            old.assigned.ConnectToValid(air.enter);
            var theirs = AskWhether(g, Kinematic(-800, 300), -600, 0);
            air.ifTrue.ConnectToValid(theirs.enter);
            var wait = Later("steer", 0.06f, -300, 300); // the moment it is ours, it is put on its course
            theirs.ifTrue.ConnectToValid(wait.assign);
            var ours = Ask(g, KeptAs(g, "mine", -400, 200), true, 0.5f, -200, 0);
            theirs.ifFalse.ConnectToValid(ours.enter);

            var low = Ask(g, Ball("y", 12000, 150), false, 0.45f, 12400, 0); // where all of these go on
            var ease = Ask(g, KeptAs(g, "shown", 6000, 200), true, 0.5f, 6200, 0);
            air.ifFalse.ConnectToValid(ease.enter);
            {
                var s = new Steps(g, ours.ifTrue, 600);
                var steer = Ask(g, Now(s.x - 300, 250), false, KeptAs(g, "steer", s.x - 300, 350), s.x, 0);
                s.Next(steer.enter, steer.ifTrue);
                steer.ifFalse.ConnectToValid(ease.enter);
                s.x += 1000;
                Arc(s, axis => On(axis, s.x), out var at);
                var put = Add(g, new SetMember(new Member(body, "position")), s.x, 600);
                at.ConnectToValid(put.input);
                s.Next(put.assign, put.assigned);
                s.x += 1000;
                Arc(s, axis => Pace(axis, s.x), out var pace);
                var fly = Add(g, new SetMember(new Member(body, "linearVelocity")), s.x, 600);
                pace.ConnectToValid(fly.input);
                s.Next(fly.assign, fly.assigned);
                s.last.ConnectToValid(ease.enter);
            }
            {
                var s = new Steps(g, null, 600);
                var first = Ask(g, KeptAs(g, "shown", s.x - 300, 3300), true, 0.5f, s.x, 3000);
                wait.assigned.ConnectToValid(first.enter);
                ours.ifFalse.ConnectToValid(first.enter);
                var shows = new Steps(g, first.ifFalse, s.x + 400);
                Show(shows, true);
                s.x += 3000;
                var goes = Triple(g, s.x, 600);
                first.ifTrue.ConnectToValid(goes.enter);
                shows.last.ConnectToValid(goes.enter);
                // It slides over from where it was seen last, within a quarter of a second.
                foreach (var (axis, i) in new[] { ("x", 0), ("y", 1), ("z", 2) })
                    Plus(g, On(axis, s.x - 400), Times(g, Axis("off", axis, s.x - 500, Row(axis) + 2000), Do(g, typeof(Mathf), "Clamp01", s.x - 400, Row(axis) + 2200, Sum(g, KeptAs(g, "age", s.x - 800, Row(axis) + 2200), -4, 1, s.x - 600, Row(axis) + 2200)), 1, s.x - 250, Row(axis) + 2000), s.x - 100, Row(axis)).ConnectToValid(goes.inputParameters[i]);
                s.last = goes.exit;
                s.x += 300;
                TwinTo(s, goes.result);
                var rolls = Call(g, typeof(Transform), "Rotate", s.x, 600, Kept(g, "twin", s.x - 200, 800), 3f, 1.5f, 0.5f);
                s.Next(rolls.enter, rolls.exit);
                s.last.ConnectToValid(low.enter);
            }
            {
                // The flight is over, or the real one has caught up: back to that.
                var s = new Steps(g, ease.ifTrue, 6800);
                ease.ifFalse.ConnectToValid(low.enter);
                TwinTo(s, Do(g, v3, "MoveTowards", s.x - 100, 900, TwinAt(s.x - 400, 900), Spot(s.x - 400, 1000), Times(g, Of(g, typeof(Time), "deltaTime", s.x - 600, 1100), null, 20, s.x - 300, 1100)));
                s.x += 400;
                var near = Ask(g, Do(g, v3, "Distance", s.x - 200, 900, TwinAt(s.x - 400, 900), Spot(s.x - 400, 1000)), false, 0.03f, s.x, 600);
                s.Next(near.enter, near.ifTrue);
                near.ifFalse.ConnectToValid(low.enter);
                Show(s, false);
                s.last.ConnectToValid(low.enter);
            }

            // ---- a hit: in the air, near the net, by a hand or the head
            var t = new Steps(g, low.ifFalse, 12900);
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, t.x, 0); t.Next(ask.enter, ask.ifTrue); t.x += 900; }
            Must(Now(t.x - 300, 150), true, KeptAs(g, "ready", t.x - 400, 250));
            ValueOutput Hand(string which, float y) => Far(Of(g, typeof(Transform), "position", t.x - 800, y, Kept(g, which, t.x - 1000, y)), t.x - 500, y);
            Must(Do(g, typeof(Mathf), "Min", t.x - 200, 150, Do(g, typeof(Mathf), "Min", t.x - 300, 200, Hand("left", 200), Hand("right", 450)), Far(Head(t.x - 700, 700), t.x - 500, 700)), false, 0.38f);
            Must(Do(g, typeof(Mathf), "Abs", t.x - 150, 150, Ball("x", t.x - 500, 150)), false, 4f);
            Must(Do(g, typeof(Mathf), "Abs", t.x - 150, 150, Ball("z", t.x - 500, 150)), false, 6f);
            void Do1(SetVariable set) { t.Next(set.assign, set.assigned); t.x += 600; }
            Do1(Later("ready", 0.45f, t.x, 0));
            Do1(Keep(g, "side", Do(g, typeof(Mathf), "Sign", t.x - 100, 200, Ball("z", t.x - 500, 200)), t.x, 0));
            // Somewhere into the other half...
            {
                var spot = Triple(g, t.x, 0);
                Do(g, typeof(UnityEngine.Random), "Range", t.x - 200, 200, -1.4f, 1.4f).ConnectToValid(spot.inputParameters[0]);
                Give(spot, 1, 0.3f);
                Times(g, KeptAs(g, "side", t.x - 400, 400), Do(g, typeof(UnityEngine.Random), "Range", t.x - 400, 500, -2.9f, -1.4f), 1, t.x - 200, 400).ConnectToValid(spot.inputParameters[2]);
                t.Next(spot.enter, spot.exit);
                var there = Add(g, new InvokeMember(new Member(typeof(Transform), "TransformPoint", new[] { v3 })), t.x, 0);
                Kept(g, "net", t.x - 200, 200).ConnectToValid(there.target);
                spot.result.ConnectToValid(there.inputParameters[0]);
                t.Next(there.enter, there.exit);
                Do1(Keep(g, "aim", there.result, t.x, 0));
            }
            // ...but to a player, if one stands there: to their forehead, where hands reach it.
            Do1(Keep(g, "users", Add(g, new GetUsers(), t.x - 150, 200).info, t.x, 0));
            {
                var loop = Add(g, new For(), t.x, 0);
                loop.firstIndex.SetDefaultValue(0);
                loop.step.SetDefaultValue(1);
                var count = Add(g, new CountItems(), t.x - 150, 250);
                Kept(g, "users", t.x - 350, 250).ConnectToValid(count.collection);
                count.count.ConnectToValid(loop.lastIndex);
                t.Next(loop.enter, loop.exit);
                float x = t.x, y = 1200;
                var item = Add(g, new GetListItem(), x, y + 200);
                Kept(g, "users", x - 200, y + 200).ConnectToValid(item.list);
                loop.currentIndex.ConnectToValid(item.index);
                var local = AskWhether(g, Of(g, typeof(BSUser), "isLocal", x + 150, y + 200, item.item), x + 350, y);
                loop.body.ConnectToValid(local.enter);
                var where = Add(g, new GetUserState(), x + 300, y + 400);
                Of(g, typeof(BSUser), "id", x + 150, y + 400, item.item).ConnectToValid(where.idOrName);
                var last = local.ifFalse;
                void Only(ValueOutput a, bool above, float than) { var ask = Ask(g, a, above, than, x, y); last.ConnectToValid(ask.enter); last = ask.ifTrue; }
                x += 1000;
                Only(Times(g, FromNet("z", where.userPosition, x - 500, y + 300), KeptAs(g, "side", x - 400, y + 500), 1, x - 200, y + 300), false, -0.4f);
                x += 900;
                Only(Do(g, typeof(Mathf), "Abs", x - 200, y + 300, FromNet("z", where.userPosition, x - 500, y + 300)), false, 5f);
                x += 900;
                Only(Do(g, typeof(Mathf), "Abs", x - 200, y + 300, FromNet("x", where.userPosition, x - 500, y + 300)), false, 3.5f);
                last.ConnectToValid(Keep(g, "aim", where.userPosition, x + 400, y).assign);
            }
            t.x += 600;
            Do1(Keep(g, "from", Seen(t.x - 200, 200), t.x, 0));
            Do1(Keep(g, "off", Add(g, new Literal(v3, Vector3.zero), t.x - 200, 200).output, t.x, 0));
            Do1(Keep(g, "mine", Plain(g, 1, t.x - 200, 200), t.x, 0));
            Do1(Keep(g, "hit at", Now(t.x - 200, 200), t.x, 0));
            Do1(Later("until", Flight, t.x, 0));
            Do1(Later("steer", 0.12f, t.x, 0));
            {
                // To the others: who hit it, from where and to where, seven numbers of four digits. Places in centimetres from -50 m on.
                Do1(Keep(g, "text", Add(g, new Literal(typeof(string), FlyWord), t.x - 200, 200).output, t.x, 0));
                void Write(ValueOutput number)
                {
                    var digits = Add(g, new InvokeMember(new Member(typeof(int), "ToString", new[] { typeof(string) })), t.x, 0);
                    Do(g, typeof(Mathf), "RoundToInt", t.x - 100, 200, Do(g, typeof(Mathf), "Clamp", t.x - 250, 200, number, 0f, 9999f)).ConnectToValid(digits.target);
                    Give(digits, 0, "0000");
                    t.Next(digits.enter, digits.exit);
                    var both = Add(g, new InvokeMember(new Member(typeof(string), "Concat", new[] { typeof(string), typeof(string) })), t.x, 0);
                    Kept(g, "text", t.x - 200, 200).ConnectToValid(both.inputParameters[0]);
                    digits.result.ConnectToValid(both.inputParameters[1]);
                    t.Next(both.enter, both.exit);
                    Do1(Keep(g, "text", both.result, t.x, 0));
                }
                Write(Global(g, "_QWRank", t.x - 400, 400));
                foreach (string name in new[] { "from", "aim" })
                    foreach (string axis in new[] { "x", "y", "z" }) Write(Sum(g, Axis(name, axis, t.x - 600, 400), 100, 5000, t.x - 400, 400));
                var send = Add(g, new SendOneShot(), t.x, 0);
                Kept(g, "text", t.x - 200, 200).ConnectToValid(send.data);
                t.Next(send.inputTrigger, send.outputTrigger);
            }
            {
                var mine = AskWhether(g, Kinematic(t.x - 200, 200), t.x, 0);
                t.Next(mine.enter, mine.ifTrue);
                Do1(Later("claim", 0.5f, t.x, 0));
                t.last.ConnectToValid(Claim(t.x, 0).enter);
            }

            // ---- somebody else hit it
            {
                var heard = Add(g, new OnOneShot(), -2000, 8000);
                var fly = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), -1800, 8000);
                heard.result.ConnectToValid(fly.target);
                Give(fly, 0, FlyWord);
                heard.trigger.ConnectToValid(fly.enter);
                var yes = AskWhether(g, fly.result, -1600, 8000);
                fly.exit.ConnectToValid(yes.enter);
                var h = new Steps(g, yes.ifTrue, -1300);
                var said = Keep(g, "text", heard.result, h.x, 600);
                h.Next(said.assign, said.assigned);
                void Reads(string name, int n, float per, float plus)
                {
                    var part = Add(g, new InvokeMember(new Member(typeof(string), "Substring", new[] { typeof(int), typeof(int) })), h.x, 600);
                    heard.result.ConnectToValid(part.target);
                    Give(part, 0, FlyWord.Length + 4 * n);
                    Give(part, 1, 4);
                    h.Next(part.enter, part.exit);
                    var number = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), h.x, 600);
                    part.result.ConnectToValid(number.inputParameters[0]);
                    h.Next(number.enter, number.exit);
                    var keep = Keep(g, name, Sum(g, number.result, per, plus, h.x - 100, 900), h.x, 600);
                    h.Next(keep.assign, keep.assigned);
                }
                Reads("who", 0, 1, 0);
                // One's own word may come back.
                var other = Ask(g, Do(g, typeof(Mathf), "Abs", h.x - 150, 900, Less(g, KeptAs(g, "who", h.x - 500, 900), Global(g, "_QWRank", h.x - 500, 1000), h.x - 300, 900)), true, 0.5f, h.x, 600);
                h.Next(other.enter, other.ifTrue);
                h.x += 300;
                void Place(string name, int n)
                {
                    for (int i = 0; i < 3; i++) Reads("n" + i, n + i, 0.01f, -50);
                    var all = Triple(g, h.x, 600);
                    for (int i = 0; i < 3; i++) KeptAs(g, "n" + i, h.x - 250, 900 + 100 * i).ConnectToValid(all.inputParameters[i]);
                    h.Next(all.enter, all.exit);
                    var keep = Keep(g, name, all.result, h.x, 600);
                    h.Next(keep.assign, keep.assigned);
                }
                var was = Keep(g, "off", Seen(h.x - 200, 900), h.x, 600);
                h.Next(was.assign, was.assigned);
                Place("from", 1);
                Place("aim", 4);
                h.x += 400;
                var off = Triple(g, h.x, 600);
                foreach (var (axis, i) in new[] { ("x", 0), ("y", 1), ("z", 2) }) Less(g, Axis("off", axis, h.x - 400, 900 + 250 * i), Axis("from", axis, h.x - 400, 1000 + 250 * i), h.x - 150, 900 + 250 * i).ConnectToValid(off.inputParameters[i]);
                h.Next(off.enter, off.exit);
                void Sets(SetVariable set) { h.Next(set.assign, set.assigned); h.x += 300; }
                Sets(Keep(g, "off", Do(g, v3, "ClampMagnitude", h.x - 150, 900, off.result, 2f), h.x, 600));
                Sets(Keep(g, "mine", Plain(g, 0, h.x - 200, 800), h.x, 600));
                Sets(Later("hit at", -0.05f, h.x, 600)); // about as long as the word was on its way
                Sets(Later("ready", 0.25f, h.x, 600));
                Sets(Later("until", Flight, h.x, 600));
            }

            // ---- whoever is near gets the ball, to play it without a wait; but not in its flight: every change of hands shows
            {
                var his = AskWhether(g, Kinematic(-1800, 14200), -1600, 14000);
                Awake(g, new Update(), -2300, 14000).ConnectToValid(his.enter);
                var free = AskWhether(g, Add(g, new HolderId(), -1500, 14200).isHeld, -1300, 14000);
                his.ifTrue.ConnectToValid(free.enter);
                var flies = Ask(g, Now(-1200, 14200), false, KeptAs(g, "until", -1200, 14300), -1000, 14000);
                free.ifFalse.ConnectToValid(flies.enter);
                var hit = Ask(g, KeptAs(g, "mine", -800, 13700), true, 0.5f, -600, 13500);
                flies.ifTrue.ConnectToValid(hit.enter);
                var near = Ask(g, Do(g, v3, "Distance", -700, 14300, Spot(-900, 14300), Head(-900, 14400)), false, 1.7f, -500, 14000);
                flies.ifFalse.ConnectToValid(near.enter);
                var due = Ask(g, Now(0, 14200), true, KeptAs(g, "claim", 0, 14300), 200, 14000);
                hit.ifTrue.ConnectToValid(due.enter);
                near.ifTrue.ConnectToValid(due.enter);
                var claim = Later("claim", 0.5f, 500, 14000);
                due.ifTrue.ConnectToValid(claim.assign);
                claim.assigned.ConnectToValid(Claim(800, 14000).enter);
            }
            return SaveGraph("Volleyball", g);
        }
        // ---------------------------------------------------------------- springboard

        /// <summary>
        /// The plank answers a jump, and only a jump: it notices the head going up fast above it. Jumping on it again and again loads it,
        /// a little higher each time; a jump from its last part throws out over the sea with all of that.
        /// </summary>
        static ScriptGraphAsset BoardGraph(Vector3 way)
        {
            var g = new FlowGraph { title = "Springy plank", summary = "Throws this player up when they jump on it, and out when they jump from its end." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            ValueOutput Local(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x + 160, y, OfOwn(g, typeof(Transform), "InverseTransformPoint", x, y, Add(g, new GetLocalUserState(), x - 250, y).userPosition));
            var s = new Steps(g, Often(g, "next look", 0.05f, -1600, 0), 0);
            void Keeps(string name, ValueOutput value) { var keep = Keep(g, name, value, s.x, 0); s.Next(keep.assign, keep.assigned); s.x += 400; }
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, s.x, 0); s.Next(ask.enter, ask.ifTrue); s.x += 500; }
            // Metres up in a second.
            var over = Add(g, new ScalarDivide(), -100, 300);
            Less(g, PlayerAxis(g, "y", -500, 300), KeptAs(g, "was", -500, 400), -300, 300).ConnectToValid(over.dividend);
            Do(g, typeof(Mathf), "Max", -200, 500, Less(g, Now(-500, 500), KeptAs(g, "at", -500, 600), -350, 500), 0.02f).ConnectToValid(over.divisor);
            Keeps("rise", over.quotient);
            Keeps("was", PlayerAxis(g, "y", s.x - 200, 300));
            Keeps("at", Now(s.x - 200, 300));
            Must(KeptAs(g, "rise", s.x - 300, 300), true, 1.5f);
            Must(KeptAs(g, "rise", s.x - 300, 300), false, 8f); // a teleport is no jump
            foreach (var (axis, above, than) in new[] { ("z", true, -2.6f), ("z", false, 0.6f), ("x", true, -0.45f), ("x", false, 0.45f), ("y", true, 0.6f), ("y", false, 2.9f) })
                Must(Local(axis, s.x - 300, 300), above, than);
            Must(Now(s.x - 300, 300), true, KeptAs(g, "ready", s.x - 300, 400));
            Keeps("ready", Sum(g, Now(s.x - 300, 300), 1, 0.45f, s.x - 150, 300));
            // Again within three seconds: it gathers.
            var again = Do(g, typeof(Mathf), "Clamp01", s.x - 100, 500, Do(g, typeof(Mathf), "Ceil", s.x - 200, 500, Sum(g, Less(g, Now(s.x - 600, 500), KeptAs(g, "last", s.x - 600, 600), s.x - 450, 500), -1, 3, s.x - 350, 500)));
            Keeps("power", Do(g, typeof(Mathf), "Min", s.x, 300, Times(g, Sum(g, KeptAs(g, "power", s.x - 500, 300), 1, 1, s.x - 350, 300), again, 1, s.x - 100, 300), 4f));
            Keeps("last", Now(s.x - 200, 300));

            var end = Ask(g, Local("z", s.x - 300, 300), true, -0.35f, s.x, 0);
            s.Next(end.enter, end.ifTrue);
            AddPlayerForce Push(Steps on, float forward, float up, float y)
            {
                var speed = Triple(g, on.x, y);
                Give(speed, 0, way.x * forward);
                Sum(g, KeptAs(g, "power", on.x - 300, y + 200), 0.9f, up, on.x - 150, y + 200).ConnectToValid(speed.inputParameters[1]);
                Give(speed, 2, way.z * forward);
                on.Next(speed.enter, speed.exit);
                var push = Add(g, new AddPlayerForce(), on.x, y);
                speed.result.ConnectToValid(push.force);
                push.forceMode.SetDefaultValue(ForceMode.VelocityChange);
                on.Next(push.inputTrigger, push.outputTrigger);
                return push;
            }
            Push(new Steps(g, end.ifFalse, s.x), 0, 1.6f, 600);
            Push(s, 3.6f, 3.6f, 0);
            s.last.ConnectToValid(Tell(g, "dive", null, s.x, 0).enter);

            var dive = Add(g, new CustomEvent { coroutine = true }, 0, 1400);
            dive.name.SetDefaultValue("dive");
            var wait = Add(g, new WaitForSecondsUnit(), 500, 1400);
            Sum(g, KeptAs(g, "power", 0, 1600), 0.17f, 1.25f, 200, 1600).ConnectToValid(wait.seconds); // up and down again to the sea
            dive.trigger.ConnectToValid(wait.enter);
            wait.exit.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), 800, 1400).enter);
            return SaveGraph("Springy plank", g);
        }
    }
}
