using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// What lies in the buried chest: a frost crystal. While its trigger is pulled, ice grows from under this player's feet to where the crystal
    /// points, over the sea, up into the air and down again, and they slide along on it. Let go of low down it ends in a floe one can stand on;
    /// high up they fly on without it, and land in the sea or on new ice. The ice bears everybody and carries them along, and melts from its end.
    /// Only one thing is synced, an unseen sled under the rider. Each device lays the ice behind it by itself, so nothing else is sent.
    /// </summary>
    public static partial class WorldSetup
    {
        const int Crystals = 1, IcePieces = 230;
        const float IceLong = 2.8f, IceLasts = 25; // metres of one solid piece; seconds until it melts
        const float IceBank = 38; // degrees that a tight curve leans, at most
        const float IceCruise = 20; // metres a second on the level; downhill there is no end to it
        const float IceFront = 1.1f; // so far ahead of the feet it grows

        /// <summary>One crystal and all that belongs to it. It waits far below until a chest gives it out, see WorldTreasure.cs.</summary>
        static GameObject Crystal(int i, GameObject chest, Material wood, Transform all, GameObject burst)
        {
            var ice = MaterialAt("Ice", "QuestWater/World/Ice");
            var hangs = MaterialAt("Icicles", "QuestWater/World/Ice");
            var solid = MaterialAt("Ice solid", "QuestWater/World/Ice");
            hangs.EnableKeyword("HANGS");
            hangs.SetFloat("_Hangs", 1);
            solid.EnableKeyword("SOLID");
            solid.SetFloat("_Solid", 1);
            foreach (var m in new[] { ice, hangs, solid }) { m.SetTexture("_IceTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Props + "/Ice.png")); EditorUtility.SetDirty(m); }
            var frost = MaterialAt("Frost", "QuestWater/World/Frost");

            var tool = Tool(chest.transform, "Frost crystal " + (i + 1), Vector3.zero, Quaternion.identity, 0.5f);
            tool.SetPositionAndRotation(new Vector3(-6 + 1.5f * i, -60, 0), Quaternion.identity);
            var body = tool.GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            Set(tool.GetComponent<BSSyncedObject>(), "resetAfterSeconds", p => p.floatValue = 0);
            var looks = Place("Looks", new Vector3(0, 0.055f, 0.05f), tool).transform;
            var grip = Toy("Frostgrip");
            grip.colors = grip.colors.Select(c => { if (c.a > 0.3f) c.a = 1.5f; return c; }).ToArray(); // its fittings are metal
            Draw(looks, "Look", grip, wood).localPosition = -looks.localPosition;
            var shards = Draw(Place("Melts", Vector3.zero, looks).transform, "Shards", Toy("Frostshards"), solid);
            shards.localPosition = -looks.localPosition;
            var hand = new Vector3(0, -0.03f, 0);
            Grip(tool, hand, Quaternion.identity, 0.13f, 0.03f, BSGrabType.Point);
            HeldBox(tool, hand, new Vector3(0, 0.03f, 0.1f), new Vector3(0.13f, 0.22f, 0.32f));
            var mist = Draw(tool, "Mist", Put(Quads(Enumerable.Repeat(0f, 30), 4), $"{Folder}/Meshes/Mist.asset"), frost);
            mist.localPosition = new Vector3(0, 0.055f, 0.27f);
            mist.gameObject.SetActive(false);
            Run(tool.gameObject, TriggerGraph(Triggers(tool, tool.gameObject)));
            Run(tool.gameObject, PrizeGraph());
            var own = Vars(tool.gameObject);
            foreach (string v in new[] { "holds", "free", "misses", "warned" }) own.Set(v, 0f);
            own.Set("home", tool.position);
            own.Set("looks", looks.gameObject);
            own.Set("melts", shards.parent);
            own.Set("burst", burst);
            own.Set("warns", Sound(tool.gameObject, "Frost", 0.8f, 1.5f, 15, false, false));
            own.Set("chest", chest);

            // The sled: a place to stand on, and what the ice grows from.
            var (sled, seat) = Sled("Ice sled " + (i + 1), new Vector3(3 * i, -60, 0));
            Set(seat, "viewMode", p => p.intValue = (int)SeatViewMode.UprightIndependent); // one goes where one points, and looks where one likes

            var kept = Vars(sled.gameObject);
            var front = Place("Front", new Vector3(0, 0, IceFront), sled).transform;
            // What is seen of the ice is one ribbon. Its shader lays it through the places that the graph below writes down in a picture, and on to where
            // the ribbon itself is: right ahead of the feet, in every frame.
            var ring = new Texture2D(IceRing, 2, GraphicsFormat.R32G32B32A32_SFloat, TextureCreationFlags.None) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            ring.SetPixels(new Color[2 * IceRing]);
            ring.Apply(false);
            ring = Put(ring, $"{Folder}/Ice track {i + 1}.asset");
            foreach (var m in new[] { ice, hangs }) { m.SetTexture("_Ring", ring); EditorUtility.SetDirty(m); }
            var ribbon = Draw(front, "Ribbon", Put(IceRibbon(), $"{Folder}/Meshes/Ice ribbon.asset"), ice);
            ribbon.GetComponent<MeshRenderer>().sharedMaterials = new[] { ice, hangs };
            ribbon.gameObject.SetActive(false);
            kept.Set("ring", ring);
            kept.Set("ribbon", ribbon.gameObject);
            var puff = Draw(front, "Puff", Put(Quads(Enumerable.Repeat(1f, 34), 5), $"{Folder}/Meshes/Ice puff.asset"), frost);
            puff.gameObject.SetActive(false);

            // What one stands on. It is not drawn, the trails are.
            var pool = new GameObject("Ice pieces " + (i + 1)).transform;
            pool.SetParent(all, false);
            for (int n = 0; n < IcePieces; n++)
            {
                var piece = new GameObject("Ice");
                piece.transform.SetParent(pool, false);
                piece.transform.position = Vector3.down * 70;
                piece.AddComponent<BoxCollider>().size = new Vector3(1.8f, 0.3f, 1);
            }
            var floe = Draw(null, "Floe " + (i + 1), Toy("Icefloe"), solid);
            var under = floe.gameObject.AddComponent<BoxCollider>();
            under.size = new Vector3(3.1f, 0.3f, 3.1f);
            under.center = new Vector3(0, -0.15f, 0);
            floe.gameObject.SetActive(false);

            Run(sled.gameObject, SlideGraph());
            Run(sled.gameObject, GrowGraph());
            Run(sled.gameObject, SwellGraph(false));
            foreach (string v in new[] { "pull", "pulled", "edge", "state", "since", "ended", "sat", "brake", "flying", "flat", "speed", "heading", "pitch", "ground", "floor", "rise",
                "pace", "slope", "at", "lays", "quiet", "piece", "tail", "alive", "stirs", "bank", "yaw", "knot", "along", "kind", "floe at", "_QWSwellOpen", "_QWSwellUnder", "_QWSwellSlope", "next swell" }) kept.Set(v, 0f);
            foreach (string v in new[] { "a", "b", "from", "to", "knot at", "knot was" }) kept.Set(v, Vector3.zero);
            foreach (string v in new[] { "was", "last", "home" }) kept.Set(v, sled.position);
            kept.Set("crystal", tool.gameObject);
            kept.Set("seat", seat);
            kept.Set("leans", seat.transform);
            kept.Set("times", new AotList());
            kept.Set("front", front);
            kept.Set("pool", pool);
            kept.Set("all ice", all.gameObject);
            kept.Set("floe", floe.gameObject);
            kept.Set("mist", mist.gameObject);
            kept.Set("puff", puff.gameObject);
            kept.Set("hiss", Sound(sled.gameObject, "Ice", 0, 3, 45, true, false));
            kept.Set("chime", Sound(front.gameObject, "Frost", 1.1f, 3, 45, false, false));
            return tool.gameObject;
        }

        const int IceRing = 256; // places of the ice that are remembered, somewhat more than there are solid pieces

        /// <summary>Two ribbons: the ice, and the icicles under both its edges. x: which place, y: how far on from it, z: the side, uv.y: across, or down.</summary>
        static Mesh IceRibbon()
        {
            const int rows = 5;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            int[] Strips(float side, float other)
            {
                var all = new List<int>();
                for (int k = 0; k < IceRing; k++)
                    for (int r = 0; r < rows; r++)
                    {
                        int at = points.Count;
                        foreach (var (z, v) in new[] { (side, 0f), (other, 1f) }) { points.Add(new Vector3(k, r / (rows - 1f), z)); uvs.Add(new Vector2(0, v)); }
                        if (r < rows - 1) all.AddRange(new[] { at, at + 2, at + 1, at + 1, at + 2, at + 3 });
                    }
                return all.ToArray();
            }
            var top = Strips(-1, 1);
            var under = Strips(-1, -1).Concat(Strips(1, 1)).ToArray();
            var mesh = new Mesh { subMeshCount = 2 };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(top, 0, false);
            mesh.SetTriangles(under, 1, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000); // it reaches far back from where it is
            return mesh;
        }

        static void IceCarries(Transform ice)
        {
            var o = new GameObject("Ice carries this player");
            Run(o, CarryGraph());
            foreach (string v in new[] { "slide", "way", "on", "stands" }) Vars(o).Set(v, 0f);
            Vars(o).Set("sleds", IceSleds(ice));
        }

        // ---------------------------------------------------------------- graphs

        static void Puts(Steps s, Type type, string member, object value, float y, ValueOutput target = null)
        {
            var set = Add(s.g, new SetMember(new Member(type, member)), s.x, y);
            target?.ConnectToValid(set.target);
            (value as ValueOutput ?? Add(s.g, new Literal(value.GetType(), value), s.x - 200, y + 200).output).ConnectToValid(set.input);
            s.Next(set.assign, set.assigned);
        }

        static void Holds(Steps s, string name, ValueOutput value, float y) { var keep = Keep(s.g, name, value, s.x, y); s.Next(keep.assign, keep.assigned); }
        static void Holds(Steps s, string name, float value, float y) => Holds(s, name, Plain(s.g, value, s.x - 150, y + 200), y);

        static void Turned(Steps s, string what, bool on, float y)
        {
            var show = Call(s.g, typeof(GameObject), "SetActive", s.x, y, Kept(s.g, what, s.x - 200, y + 200), on);
            s.Next(show.enter, show.exit);
        }

        /// <summary>Two ways on: when so, and when not.</summary>
        static (Steps yes, Steps no) Fork(Steps s, ValueOutput value, bool above, float than, float y)
        {
            s.x += 300;
            var ask = Ask(s.g, value, above, than, s.x, y);
            s.last.ConnectToValid(ask.enter);
            return (new Steps(s.g, ask.ifTrue, s.x + 300), new Steps(s.g, ask.ifFalse, s.x + 300));
        }

        /// <summary>Goes on where any of these ended.</summary>
        static Steps Joined(FlowGraph g, float y, params Steps[] ways)
        {
            float x = ways.Max(w => w.x);
            var all = Add(g, new Sequence { outputCount = 1 }, x + 200, y);
            foreach (var w in ways) w.last.ConnectToValid(all.enter);
            return new Steps(g, all.multiOutputs[0], x + 500);
        }

        static ValueOutput Clock(FlowGraph g, float x, float y) => Of(g, typeof(Time), "time", x, y);
        static ValueOutput Along(FlowGraph g, ValueOutput vector, string axis, float x, float y) => Of(g, typeof(Vector3), axis, x, y, vector);
        static ValueOutput Lies(FlowGraph g, string axis, float x, float y) => Along(g, Of(g, typeof(Transform), "position", x - 150, y), axis, x, y);

        static InvokeMember Below(FlowGraph g, ValueOutput from, float deep, float x, float y)
        {
            var ray = Add(g, new InvokeMember(new Member(typeof(Physics), "Raycast", new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(float), typeof(int) })), x, y);
            from.ConnectToValid(ray.inputParameters[0]);
            Give(ray, 1, Vector3.down);
            Give(ray, 3, deep);
            Give(ray, 4, 1);
            return ray;
        }

        /// <summary>Out of the chest it jumps; until then it hangs far below. Whoever holds one keeps it.</summary>
        static ScriptGraphAsset PrizeGraph()
        {
            var g = new FlowGraph { title = "Prize", summary = "Jumps out of the chest that was found, gets smaller while its time runs, and bursts." };
            Type body = typeof(Rigidbody);
            ValueOutput Left(float x, float y) => Global(g, "_QWPrizeLeft", x, y);
            // Out or not: on every device, whoever may take it next.
            var (isOut, below) = Fork(new Steps(g, Often(g, "next look", 0.3f, -1800, 0), -1200), Lies(g, "y", -1100, 300), true, -20, 0);
            var (lasts, over) = Fork(isOut, Left(isOut.x, 300), true, 0, 0);
            var (comes, there) = Fork(lasts, KeptAs(g, "free", lasts.x, 300), false, 0.5f, 0);
            Puts(comes, body, "constraints", RigidbodyConstraints.None, 0);
            Puts(comes, body, "useGravity", true, 0);
            Holds(comes, "free", 1, 0);
            var t = Joined(g, 0, comes, there);
            Holds(t, "misses", 0, 0);
            t.x += 600;
            var size = Triple(g, t.x, 0);
            for (int c = 0; c < 3; c++) Do(g, typeof(Mathf), "Lerp", t.x - 200, 300 + 150 * c, 0.45f, 1f, Times(g, Left(t.x - 600, 300 + 150 * c), null, 1f / PrizeLasts, t.x - 400, 300 + 150 * c)).ConnectToValid(size.inputParameters[c]);
            t.Next(size.enter, size.exit);
            Puts(t, typeof(Transform), "localScale", size.result, 0, Kept(g, "melts", t.x - 200, 700));
            var (soon, _) = Fork(t, Left(t.x, 300), false, 31, 0);
            var (again, _) = Fork(soon, Less(g, Clock(g, soon.x, 300), KeptAs(g, "warned", soon.x, 400), soon.x + 150, 300), true, 4.5f, 0);
            Holds(again, "warned", Clock(g, again.x - 200, 300), 0);
            var warns = Call(g, typeof(AudioSource), "Play", again.x, 0, Kept(g, "warns", again.x - 200, 200));
            again.Next(warns.enter, warns.exit);
            // Its time is over; three looks, for the word of that and the thing itself do not come together.
            Holds(over, "misses", Sum(g, KeptAs(g, "misses", over.x - 300, 1000), 1, 1, over.x - 150, 1000), 800);
            var (done, _) = Fork(over, KeptAs(g, "misses", over.x, 1000), true, 2.5f, 800);
            var (ends, _) = Fork(done, KeptAs(g, "free", done.x, 1000), true, 0.5f, 800);
            ends.last.ConnectToValid(Tell(g, "burst", null, ends.x, 800).enter);
            Holds(below, "misses", 0, 1300);
            var (binds, _) = Fork(below, KeptAs(g, "free", below.x, 1500), true, 0.5f, 1300);
            Puts(binds, body, "constraints", RigidbodyConstraints.FreezeAll, 1300);
            Puts(binds, body, "useGravity", false, 1300);
            Holds(binds, "free", 0, 1300);

            var bursts = Add(g, new CustomEvent { coroutine = true }, -1800, 4000);
            bursts.name.SetDefaultValue("burst");
            var b = new Steps(g, bursts.trigger, -1400);
            Holds(b, "free", 0, 4000);
            Puts(b, typeof(Transform), "position", Of(g, typeof(Transform), "position", b.x - 200, 4200), 4000, Of(g, typeof(GameObject), "transform", b.x - 200, 4300, Kept(g, "burst", b.x - 400, 4300)));
            var since = SetGlobal(g, "SetGlobalFloat", typeof(float), b.x, 4000);
            Give(since, 0, "_QWBurst");
            Global(g, "_QWClock", b.x - 200, 4200).ConnectToValid(since.inputParameters[1]);
            b.Next(since.enter, since.exit);
            Turned(b, "burst", true, 4000);
            Turned(b, "looks", false, 4000);
            var mine = AskWhether(g, Add(g, new IsHeldByMe(), b.x - 200, 4200).held, b.x, 4000);
            b.last.ConnectToValid(mine.enter);
            var drop = Add(g, new ReleaseGrab(), b.x + 300, 3700);
            Add(g, new This(), b.x + 100, 3900).self.ConnectToValid(drop.target);
            mine.ifTrue.ConnectToValid(drop.inputTrigger);
            b = Joined(g, 4000, new Steps(g, drop.outputTrigger, b.x + 600), new Steps(g, mine.ifFalse, b.x + 600));
            b.Wait(0.4f);
            var (chief, others) = Fork(b, Global(g, "_QWRank", b.x, 4200), false, 1.5f, 4000);
            var takes = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), chief.x, 4000);
            chief.Next(takes.enter, takes.exit);
            b = Joined(g, 4000, chief, others);
            b.Wait(0.4f);
            Puts(b, body, "constraints", RigidbodyConstraints.FreezeAll, 4000);
            Puts(b, body, "useGravity", false, 4000);
            Puts(b, body, "position", Kept(g, "home", b.x - 200, 4200), 4000);
            b.Wait(1);
            Turned(b, "looks", true, 4000);
            b.Wait(11);
            Turned(b, "burst", false, 4000);

            var won = Add(g, new CustomEvent { coroutine = true }, -1800, 2000);
            won.name.SetDefaultValue("won");
            var held = AskWhether(g, Add(g, new HolderId(), -1600, 2200).isHeld, -1400, 2000);
            won.trigger.ConnectToValid(held.enter);
            var p = new Steps(g, held.ifFalse, -1000);
            void Claim() { var claim = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), p.x, 2000); p.Next(claim.enter, claim.exit); }
            Claim();
            p.Wait(1.9f); // the lid is open
            Claim();
            Puts(p, body, "isKinematic", false, 2000);
            Puts(p, body, "constraints", RigidbodyConstraints.None, 2000);
            Puts(p, body, "useGravity", true, 2000);
            p.x += 600;
            var from = Triple(g, p.x - 200, 2300);
            for (int c = 0; c < 3; c++)
                Sum(g, Along(g, Of(g, typeof(Transform), "position", p.x - 700, 2300 + 100 * c, Kept(g, "chest", p.x - 900, 2300 + 100 * c)), "xyz"[c].ToString(), p.x - 500, 2300 + 100 * c), 1, c == 1 ? 0.45f : 0, p.x - 350, 2300 + 100 * c).ConnectToValid(from.inputParameters[c]);
            Puts(p, body, "position", from.result, 2000);
            p.x += 400;
            var speed = Triple(g, p.x - 200, 2300);
            Do(g, typeof(UnityEngine.Random), "Range", p.x - 400, 2300, -0.5f, 0.5f).ConnectToValid(speed.inputParameters[0]);
            Give(speed, 1, 4.4f);
            Do(g, typeof(UnityEngine.Random), "Range", p.x - 400, 2450, 0.4f, 0.8f).ConnectToValid(speed.inputParameters[2]);
            Puts(p, body, "linearVelocity", speed.result, 2000);
            Puts(p, body, "angularVelocity", new Vector3(0, 9, 0), 2000);
            return SaveGraph("Prize", g);
        }

        /// <summary>Only where the crystal is held: fetches the sled, stands this player on it and drives it.</summary>
        static ScriptGraphAsset SlideGraph()
        {
            var g = new FlowGraph { title = "Ice slide", summary = "Drives the sled where the crystal points while its trigger is pulled." };
            Type body = typeof(Rigidbody);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Since(string what, float x, float y) => Less(g, Clock(g, x - 200, y), K(what, x - 200, y + 100), x, y);
            ValueOutput Points(string axis, float x, float y) => Along(g, Of(g, typeof(Transform), "forward", x - 150, y, Of(g, typeof(GameObject), "transform", x - 250, y, Kept(g, "crystal", x - 400, y))), axis, x, y);
            ValueOutput Wished(float x, float y) => Times(g, M("Atan2", x - 200, y, Points("x", x - 400, y), Points("z", x - 400, y + 150)), null, Mathf.Rad2Deg, x, y);
            ValueOutput Me(string axis, float x, float y) => PlayerAxis(g, axis, x, y);
            // The solid ground below a place, or nothing for a long way: "ground".
            Steps Ground(Steps q, Func<float, ValueOutput> x, Func<float, ValueOutput> top, Func<float, ValueOutput> z, float deep, float y)
            {
                q.x += 900;
                var from = Triple(g, q.x, y);
                x(y + 300).ConnectToValid(from.inputParameters[0]);
                top(y + 700).ConnectToValid(from.inputParameters[1]);
                z(y + 1000).ConnectToValid(from.inputParameters[2]);
                q.Next(from.enter, from.exit);
                var ray = Below(g, from.result, deep, q.x, y);
                q.Next(ray.enter, ray.exit);
                var hit = AskWhether(g, ray.result, q.x, y);
                q.last.ConnectToValid(hit.enter);
                Steps yes = new(g, hit.ifTrue, q.x + 400), no = new(g, hit.ifFalse, q.x + 400);
                Holds(yes, "ground", Along(g, Of(g, typeof(RaycastHit), "point", yes.x - 300, y + 200, ray.outputParameters[2]), "y", yes.x - 150, y + 200), y);
                Holds(no, "ground", -99, y + 400);
                return Joined(g, y, yes, no);
            }
            ValueOutput Water(ValueOutput z, float x, float y) => Plus(g, M("Lerp", x, y, Level(g, Rolls(g, z, x - 2600, y), z, x - 1300, y), K("_QWSwellUnder", x - 300, y + 200), K("_QWSwellOpen", x - 300, y + 300)), Global(g, "_QWSurge", x - 100, y + 400), x + 150, y);

            var s = new Steps(g, Often(g, "next ice", SurfTick, -4000, 0, slower: M("Lerp", -4100, 300, 0.1f, SurfTick, K("state", -4300, 300))), -3000);
            {
                var mine = Add(g, new GetVariable { kind = VariableKind.Object }, s.x - 300, 200);
                mine.name.SetDefaultValue("mine");
                Kept(g, "crystal", s.x - 500, 200).ConnectToValid(mine.@object);
                Holds(s, "pull", Sum(g, mine.value, 1, 0, s.x - 150, 200), 0);
            }
            {
                // Whoever holds the trigger is on a sled of their own, and not on one that follows, see WorldIceRide.cs.
                var says = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(says, 0, "_QWIceLead");
                M("Lerp", s.x - 50, 200, Global(g, "_QWIceLead", s.x - 300, 200), Clock(g, s.x - 300, 300), M("Max", s.x - 200, 400, K("pull", s.x - 400, 400), M("Min", s.x - 300, 500, K("state", s.x - 450, 500), 1f))).ConnectToValid(says.inputParameters[1]);
                s.Next(says.enter, says.exit);
            }
            Holds(s, "edge", Less(g, K("pull", s.x - 400, 200), K("pulled", s.x - 400, 300), s.x - 200, 200), 0);
            Holds(s, "pulled", K("pull", s.x - 200, 200), 0);

            var (pressed, waits) = Fork(s, K("edge", s.x, 200), true, 0.5f, 0);
            var (free, busy) = Fork(pressed, M("Abs", pressed.x + 200, -800, Sum(g, K("state", pressed.x - 100, -800), 1, -2, pressed.x, -800)), true, 1.5f, -1000);
            {
                // Off it goes: as fast as they still are from the last slide.
                const float y = -1000;
                Holds(free, "speed", M("Max", free.x - 100, y + 200, Times(g, K("speed", free.x - 500, y + 200), M("InverseLerp", free.x - 400, y + 350, 4f, 3.9f, Since("ended", free.x - 600, y + 350)), 1, free.x - 250, y + 200), 9f), y);
                Holds(free, "heading", Wished(free.x - 100, y + 200), y);
                foreach (string v in new[] { "pitch", "sat", "brake", "flying" }) Holds(free, v, 0, y);
                Holds(free, "since", Clock(g, free.x - 200, y + 200), y);
                Holds(free, "state", 1, y);
                var takes = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), free.x, y);
                free.Next(takes.enter, takes.exit);
            }

            var on = Joined(g, 0, waits, busy);
            var (_, runs) = Fork(on, K("state", on.x, 200), false, 0.5f, 0);
            var (claims, later) = Fork(runs, K("state", runs.x, 200), false, 1.5f, 0);
            {
                // The sled comes under their feet: on the water, on the sand, or in the air.
                const float y = -4000;
                var not = AskWhether(g, Of(g, body, "isKinematic", claims.x - 200, y + 200), claims.x, y);
                claims.last.ConnectToValid(not.enter);
                var (gives, _) = Fork(new Steps(g, not.ifTrue, claims.x + 300), Since("since", claims.x + 500, y - 300), true, 1.5f, y - 500);
                Holds(gives, "state", 0, y - 500);
                var c = new Steps(g, not.ifFalse, claims.x + 300);
                c = Ground(c, by => Me("x", c.x - 200, by), by => Sum(g, Me("y", c.x - 400, by), 1, -0.3f, c.x - 200, by), by => Me("z", c.x - 200, by), 2.4f, y);
                c.x += 3000;
                Holds(c, "floor", M("Max", c.x - 100, y + 200, Sum(g, K("ground", c.x - 500, y + 200), 1, 0.06f, c.x - 300, y + 200), Sum(g, Water(Me("z", c.x - 3200, y + 600), c.x - 500, y + 600), 1, 0.25f, c.x - 250, y + 600)), y);
                var feet = Triple(g, c.x, y);
                Me("x", c.x - 200, y + 200).ConnectToValid(feet.inputParameters[0]);
                M("Max", c.x - 100, y + 350, Sum(g, Me("y", c.x - 500, y + 350), 1, -1.55f, c.x - 300, y + 350), K("floor", c.x - 300, y + 500)).ConnectToValid(feet.inputParameters[1]);
                Me("z", c.x - 200, y + 650).ConnectToValid(feet.inputParameters[2]);
                c.Next(feet.enter, feet.exit);
                Puts(c, body, "position", feet.result, y);
                Puts(c, body, "rotation", Do(g, typeof(Quaternion), "Euler", c.x - 200, y + 300, 0f, K("heading", c.x - 400, y + 300), 0f), y);
                Puts(c, body, "linearVelocity", Vector3.zero, y);
                Holds(c, "since", Clock(g, c.x - 200, y + 200), y);
                Turned(c, "all ice", false, y); // for whoever rides there is none: they would catch on older tracks
                Holds(c, "state", 2, y);
            }

            var (rides, after) = Fork(later, K("state", later.x, 200), false, 3, 0);
            {
                const float y = 2500;
                // It goes back to where nobody sees it.
                var (goes, _) = Fork(after, Since("since", after.x + 200, y + 700), true, 1.3f, y + 500);
                Puts(goes, body, "position", Kept(g, "home", goes.x - 200, y + 700), y + 500);
                Holds(goes, "state", 0, y + 500);
            }

            // ---- on the sled
            var (sits, stood) = Fork(rides, K("sat", rides.x, 200), false, 0.5f, 0);
            {
                var (due, _) = Fork(sits, Since("since", sits.x + 200, -1800), true, 0.05f, -2000);
                Holds(due, "sat", 1, -2000);
                var sit = Call(g, typeof(BSSeat), "_Sit", due.x, -2000, Kept(g, "seat", due.x - 200, -1800));
                due.Next(sit.enter, sit.exit);
            }
            void Ends(Steps q, float y)
            {
                var end = Tell(g, "ends", null, q.x, y);
                q.Next(end.enter, end.exit);
            }
            // Jumped off.
            var seated = AskWhether(g, Of(g, typeof(BSSeat), "IsOccupiedByLocalPlayer", stood.x - 200, 200, Kept(g, "seat", stood.x - 400, 200)), stood.x, 0);
            stood.last.ConnectToValid(seated.enter);
            var (gone, early) = Fork(new Steps(g, seated.ifFalse, stood.x + 300), Since("since", stood.x + 500, 1200), true, 0.7f, 1000);
            Ends(gone, 1000);
            s = Joined(g, 0, new Steps(g, seated.ifTrue, stood.x + 300), early);

            void Tilts(Steps q, float angle, float y) => Puts(q, body, "rotation", Do(g, typeof(Quaternion), "Euler", q.x - 200, y + 300, angle, Along(g, Of(g, typeof(Transform), "eulerAngles", q.x - 500, y + 300), "y", q.x - 350, y + 300), 0f), y);
            // The trigger let go of: low down it comes to rest, high up they fly off, until it is pulled again or the water is there. By the
            // tilt of the sled all others see that it flies, and lay no ice.
            var (keeps, lets) = Fork(s, M("Max", s.x + 100, 200, K("pull", s.x - 200, 200), M("InverseLerp", s.x - 100, 350, 0.4f, 0.39f, Since("since", s.x - 300, 350))), true, 0.5f, 0);
            Holds(keeps, "brake", 0, 0);
            var (catches, stays) = Fork(keeps, K("flying", keeps.x, 200), true, 0.5f, 0);
            {
                const float y = -1500;
                Holds(catches, "pitch", M("Clamp", catches.x - 100, y + 200, Times(g, M("Atan2", catches.x - 350, y + 200, K("rise", catches.x - 550, y + 200), K("flat", catches.x - 550, y + 300)), null, Mathf.Rad2Deg, catches.x - 200, y + 200), -50f, 35f), y);
                Holds(catches, "speed", M("Sqrt", catches.x - 100, y + 200, Plus(g, Times(g, K("rise", catches.x - 550, y + 200), K("rise", catches.x - 550, y + 300), 1, catches.x - 400, y + 200), Times(g, K("flat", catches.x - 550, y + 400), K("flat", catches.x - 550, y + 500), 1, catches.x - 400, y + 400), catches.x - 250, y + 200)), y);
                Holds(catches, "flying", 0, y);
                Tilts(catches, 0, y);
            }
            var (flies, falls) = Fork(lets, K("flying", lets.x, 1200), true, 0.5f, 1000);
            var (high, low) = Fork(falls, Less(g, Lies(g, "y", falls.x, 1400), K("floor", falls.x, 1600), falls.x + 200, 1400), true, 1.4f, 1200);
            Holds(high, "flying", 1, 1200);
            Holds(high, "rise", Sum(g, K("rise", high.x - 300, 1400), 1, 4.5f, high.x - 150, 1400), 1200);
            Tilts(high, 5, 1200);
            Holds(low, "brake", 1, 1800);
            s = Joined(g, 0, catches, stays, flies, high, low);

            // Where to: it turns after the crystal, only a little in the air.
            s.x += 1000;
            Holds(s, "heading", M("MoveTowardsAngle", s.x - 100, 200, K("heading", s.x - 400, 200),
                M("LerpAngle", s.x - 250, 350, K("heading", s.x - 500, 350), Wished(s.x - 500, 450), Sum(g, K("brake", s.x - 500, 700), -0.2f, 0.2f, s.x - 400, 700)), M("Lerp", s.x - 250, 900, 5f, 1.8f, K("flying", s.x - 400, 900))), 0);
            s.x += 300;
            var (air, slides) = Fork(s, K("flying", s.x, 200), true, 0.5f, 0);
            Holds(air, "rise", Sum(g, K("rise", air.x - 300, -800), 1, -9.8f * SurfTick, air.x - 150, -800), -1000);
            s = slides;
            // Close above the water or the ground it only goes along it, and it climbs less the higher it is.
            s.x += 900;
            var down = M("Lerp", s.x - 300, 500, 0f, -50f, M("InverseLerp", s.x - 450, 500, 0.15f, 1.6f, Less(g, Lies(g, "y", s.x - 800, 500), K("floor", s.x - 800, 650), s.x - 600, 500)));
            var up = M("Lerp", s.x - 300, 800, 38f, 0f, M("InverseLerp", s.x - 450, 800, 35f, 60f, Lies(g, "y", s.x - 700, 800)));
            Holds(s, "pitch", M("MoveTowards", s.x - 50, 200, K("pitch", s.x - 300, 200), M("Clamp", s.x - 150, 350, Times(g, Times(g, Points("y", s.x - 600, 350), null, 62, s.x - 450, 350), Sum(g, K("brake", s.x - 600, 950), -1, 1, s.x - 450, 950), 1, s.x - 300, 350), down, up), 2.6f), 0);
            s.x += 900;
            // Uphill costs next to nothing, downhill gives a lot.
            var steep = M("Sin", s.x - 500, 400, Times(g, K("pitch", s.x - 800, 400), null, Mathf.Deg2Rad, s.x - 650, 400));
            var weighs = Plus(g, Times(g, M("Max", s.x - 420, 300, steep, 0f), null, -2, s.x - 350, 300), Times(g, M("Min", s.x - 420, 400, steep, 0f), null, -15, s.x - 350, 400), s.x - 250, 400);
            var gains = Plus(g, Plus(g, Times(g, M("Max", s.x - 500, 600, Sum(g, K("speed", s.x - 800, 600), -1, IceCruise, s.x - 650, 600), 0f), null, 2.4f, s.x - 350, 600), Times(g, M("Max", s.x - 500, 800, Sum(g, K("speed", s.x - 800, 800), 1, -IceCruise, s.x - 650, 800), 0f), null, -0.12f, s.x - 350, 800), s.x - 250, 600), weighs, s.x - 150, 500);
            Holds(s, "speed", M("Max", s.x - 50, 200, Plus(g, K("speed", s.x - 300, 200), Times(g, M("Lerp", s.x - 100, 1000, gains, -22f, K("brake", s.x - 300, 1000)), null, SurfTick, s.x + 50, 1000), s.x - 150, 200), Sum(g, K("brake", s.x - 300, 1200), -5, 5, s.x - 150, 1200)), 0);
            Holds(s, "flat", Times(g, K("speed", s.x - 600, 200), M("Cos", s.x - 450, 300, Times(g, K("pitch", s.x - 750, 300), null, Mathf.Deg2Rad, s.x - 600, 300)), 1, s.x - 350, 200), 0);
            s = Joined(g, 0, air, s);

            // What lies ahead, seen from above the knees: it goes over that.
            ValueOutput Heads(string what, float x, float y) => M(what, x, y, Times(g, K("heading", x - 300, y), null, Mathf.Deg2Rad, x - 150, y));
            ValueOutput Ahead(string axis, string what, float y) => Plus(g, Lies(g, axis, s.x - 300, y), Times(g, Heads(what, s.x - 500, y + 100), Sum(g, K("speed", s.x - 700, y + 250), 0.16f, 1, s.x - 500, y + 250), 1, s.x - 300, y + 100), s.x - 150, y);
            s = Ground(s, by => Ahead("x", "Sin", by), by => Sum(g, Lies(g, "y", s.x - 400, by), 1, 1.7f, s.x - 200, by), by => Ahead("z", "Cos", by), 6, 0);
            s.x += 3200;
            Holds(s, "floor", M("Max", s.x - 100, 200, Sum(g, K("ground", s.x - 500, 200), 1, 0.08f, s.x - 300, 200), Sum(g, Water(Lies(g, "z", s.x - 3300, 600), s.x - 500, 600), 1, 0.25f, s.x - 250, 600)), 0);
            var (lands, along_) = Fork(s, Times(g, K("flying", s.x - 100, 200), M("Min", s.x - 100, 400, M("InverseLerp", s.x - 300, 400, 0.4f, 0.39f, Less(g, Lies(g, "y", s.x - 700, 400), K("floor", s.x - 700, 500), s.x - 500, 400)), M("InverseLerp", s.x - 300, 600, 0f, -0.1f, K("rise", s.x - 500, 600))), 1, s.x + 100, 300), true, 0.5f, 0);
            Ends(lands, 1500);
            var (floats, glides) = Fork(along_, K("flying", along_.x, 200), true, 0.5f, 0);
            s = glides;
            s.x += 900;
            Holds(s, "rise", M("Clamp", s.x - 50, 200, M("Max", s.x - 200, 200, M("Lerp", s.x - 280, 200, Times(g, K("speed", s.x - 600, 200), M("Sin", s.x - 450, 300, Times(g, K("pitch", s.x - 750, 300), null, Mathf.Deg2Rad, s.x - 600, 300)), 1, s.x - 350, 200), Sum(g, Less(g, K("floor", s.x - 700, 800), Lies(g, "y", s.x - 700, 950), s.x - 500, 800), 3, 0, s.x - 350, 800), K("brake", s.x - 400, 1100)),
                Sum(g, Less(g, K("floor", s.x - 700, 500), Lies(g, "y", s.x - 700, 650), s.x - 500, 500), 7, 0, s.x - 350, 500)), -60f, 40f), 0);
            s = Joined(g, 0, floats, s);
            s.x += 800;
            var goesAt = Triple(g, s.x, 0);
            var flat = K("flat", s.x - 350, 200);
            Times(g, flat, Heads("Sin", s.x - 350, 450), 1, s.x - 150, 200).ConnectToValid(goesAt.inputParameters[0]);
            K("rise", s.x - 200, 600).ConnectToValid(goesAt.inputParameters[1]);
            Times(g, flat, Heads("Cos", s.x - 350, 750), 1, s.x - 150, 700).ConnectToValid(goesAt.inputParameters[2]);
            s.Next(goesAt.enter, goesAt.exit);
            Puts(s, body, "linearVelocity", goesAt.result, 0);
            s.x += 500;
            var turns = Triple(g, s.x, 0);
            Give(turns, 0, 0f);
            M("Clamp", s.x - 100, 300, Times(g, M("DeltaAngle", s.x - 400, 300, Along(g, Of(g, typeof(Transform), "eulerAngles", s.x - 750, 300), "y", s.x - 600, 300), K("heading", s.x - 600, 450)), null, 8 * Mathf.Deg2Rad, s.x - 250, 300), -6f, 6f).ConnectToValid(turns.inputParameters[1]);
            Give(turns, 2, 0f);
            s.Next(turns.enter, turns.exit);
            Puts(s, body, "angularVelocity", turns.result, 0);
            // Tentacle and shark leave them alone, and the waves push nobody who slides.
            foreach (string word in new[] { "_QWAfloat", "_QWUnderWay", "_QWRides" })
            {
                var says = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 0);
                Give(says, 0, word);
                Clock(g, s.x - 200, 200).ConnectToValid(says.inputParameters[1]);
                s.Next(says.enter, says.exit);
            }
            var (rests, _) = Fork(s, K("speed", s.x, 200), false, 1.2f, 0);
            Ends(rests, 0);

            var ending = Add(g, new CustomEvent(), -4000, 7000);
            ending.name.SetDefaultValue("ends");
            var e = new Steps(g, ending.trigger, -3500);
            Holds(e, "state", 4, 7000);
            foreach (string v in new[] { "since", "ended" }) Holds(e, v, Clock(g, e.x - 200, 7200), 7000);
            Turned(e, "all ice", true, 7000);
            Puts(e, body, "linearVelocity", Vector3.zero, 7000);
            Puts(e, body, "angularVelocity", Vector3.zero, 7000);
            var rises = Call(g, typeof(BSSeat), "_Stand", e.x, 7000, Kept(g, "seat", e.x - 200, 7200));
            e.Next(rises.enter, rises.exit);
            return SaveGraph("Ice slide", g);
        }

        /// <summary>On every device: ice grows where the sled goes, bears whoever steps on it, and melts.</summary>
        static ScriptGraphAsset GrowGraph()
        {
            var g = new FlowGraph { title = "Ice grows", summary = "Lays ice where the sled goes, and lets it melt." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            ValueOutput Here(float x, float y) => Of(g, typeof(Transform), "position", x, y);
            ValueOutput Apart(ValueOutput a, ValueOutput b, float x, float y) => Do(g, typeof(Vector3), "Distance", x, y, a, b);
            ValueOutput Part(ValueOutput a, ValueOutput b, float x, float y) { var d = Add(g, new ScalarDivide(), x, y); a.ConnectToValid(d.dividend); b.ConnectToValid(d.divisor); return d.quotient; }
            ValueOutput Floe(float x, float y) => Of(g, typeof(GameObject), "transform", x, y, Kept(g, "floe", x - 200, y));
            void Tells(Steps q, string what, float y) { var tell = Tell(g, what, null, q.x, y); q.Next(tell.enter, tell.exit); }
            void Lays(Steps q, string from, string to, float y)
            {
                Holds(q, "from", Kept(g, from, q.x - 200, y + 200), y);
                Holds(q, "to", Kept(g, to, q.x - 200, y + 200), y);
                Tells(q, "lay", y);
            }
            // kind: 1 the first place of a track, 2 the last, 0 one between.
            void Marks(Steps q, ValueOutput at, float kind, float y)
            {
                Holds(q, "knot at", at, y);
                Holds(q, "kind", kind, y);
                Tells(q, "mark", y);
            }
            void Trails(Steps q, bool on, float y)
            {
                if (on) Turned(q, "ribbon", true, y);
                foreach (string what in new[] { "mist", "puff" }) Turned(q, what, on, y);
                var hiss = Call(g, typeof(AudioSource), on ? "Play" : "Stop", q.x, y, Kept(g, "hiss", q.x - 200, y + 200));
                q.Next(hiss.enter, hiss.exit);
            }

            var s = new Steps(g, Often(g, "next growth", SurfTick, -4000, 0, slower: M("Lerp", -4100, 300, 0.25f, SurfTick, K("stirs", -4300, 300))), -3000);
            ValueOutput Tilt(float x, float y) => M("Abs", x, y, M("DeltaAngle", x - 150, y, 0f, Along(g, Of(g, typeof(Transform), "eulerAngles", x - 450, y), "x", x - 300, y)));
            ValueOutput Yaw(float x, float y) => Along(g, Of(g, typeof(Transform), "eulerAngles", x - 200, y), "y", x, y);
            Holds(s, "stirs", M("Max", s.x - 100, 200, M("InverseLerp", s.x - 300, 200, -21f, -20f, Lies(g, "y", s.x - 500, 200)), M("InverseLerp", s.x - 300, 400, 0f, 0.1f, Less(g, K("alive", s.x - 700, 400), Clock(g, s.x - 700, 500), s.x - 500, 400))), 0);
            var (awake, sleeps) = Fork(s, K("stirs", s.x, 200), true, 0.5f, 0);
            Holds(sleeps, "was", Here(sleeps.x - 200, 700), 500);
            Holds(sleeps, "at", Clock(g, sleeps.x - 200, 700), 500);
            Holds(sleeps, "yaw", Yaw(sleeps.x - 200, 700), 500);
            Turned(sleeps, "ribbon", false, 500);
            s = awake;
            s.x += 600;
            var took = M("Max", s.x - 300, 500, Less(g, Clock(g, s.x - 700, 500), K("at", s.x - 700, 600), s.x - 500, 500), 0.005f);
            Holds(s, "pace", Part(Apart(Here(s.x - 500, 200), Kept(g, "was", s.x - 500, 300), s.x - 300, 200), took, s.x - 100, 200), 0);
            // Curves lean, the more the tighter and the faster: the ice, and whoever lays it.
            s.x += 600;
            var turns = Part(M("DeltaAngle", s.x - 500, 200, K("yaw", s.x - 700, 200), Yaw(s.x - 700, 300)), took, s.x - 350, 200);
            Holds(s, "bank", M("Lerp", s.x - 50, 200, K("bank", s.x - 200, 100), M("Clamp", s.x - 100, 300, Times(g, turns, K("pace", s.x - 400, 400), 0.022f, s.x - 200, 300), -IceBank, IceBank), 0.2f), 0);
            Holds(s, "yaw", Yaw(s.x - 200, 200), 0);
            foreach (string leans in new[] { "front", "leans" })
                Puts(s, typeof(Transform), "localRotation", Do(g, typeof(Quaternion), "Euler", s.x - 100, 300, 0f, 0f, Times(g, K("bank", s.x - 400, 300), null, -1, s.x - 250, 300)), 0, Kept(g, leans, s.x - 200, 200));
            // Nought while it slides. Not when it is fetched or sent away: that is far too fast.
            s.x += 800;
            var slidesNow = M("Min", s.x - 300, 400, M("InverseLerp", s.x - 500, 400, 0.7f, 0.8f, K("pace", s.x - 700, 400)), M("Min", s.x - 400, 550, M("InverseLerp", s.x - 550, 550, 111f, 110f, K("pace", s.x - 700, 550)), M("Min", s.x - 450, 700, M("InverseLerp", s.x - 550, 900, 2.6f, 2.5f, Tilt(s.x - 700, 900)), M("InverseLerp", s.x - 550, 700, -21f, -20f, Lies(g, "y", s.x - 700, 700)))));
            // It has ended when it flies, is sent away, or its rider got off it here. Where it only stands still, the net may have a hitch: then the track goes on.
            var surely = Sum(g, M("Min", s.x - 500, 1300, M("InverseLerp", s.x - 650, 1300, 2.6f, 2.5f, Tilt(s.x - 800, 1300)), M("Min", s.x - 550, 1450, M("InverseLerp", s.x - 650, 1450, -21f, -20f, Lies(g, "y", s.x - 800, 1450)), M("InverseLerp", s.x - 650, 1600, 3.9f, 3.8f, K("state", s.x - 800, 1600)))), -0.4f, 0.4f + SurfTick, s.x - 350, 1300);
            Holds(s, "quiet", Times(g, Plus(g, K("quiet", s.x - 500, 200), surely, s.x - 350, 200), Sum(g, slidesNow, -1, 1, s.x - 200, 400), 1, s.x - 50, 200), 0);
            s.x += 1000;
            var level = Do(g, typeof(Vector3), "Magnitude", s.x - 600, 800, Do(g, typeof(Vector3), "ProjectOnPlane", s.x - 750, 800, Do(g, typeof(Vector3), "op_Subtraction", s.x - 900, 800, Here(s.x - 1100, 800), Kept(g, "was", s.x - 1100, 900)), Vector3.up));
            var climbs = M("Clamp", s.x - 200, 500, Part(Less(g, Lies(g, "y", s.x - 800, 500), Along(g, Kept(g, "was", s.x - 950, 600), "y", s.x - 800, 600), s.x - 600, 500), M("Max", s.x - 500, 800, level, 0.03f), s.x - 350, 500), -1.2f, 1.2f);
            Holds(s, "slope", M("Lerp", s.x - 50, 200, K("slope", s.x - 300, 200), climbs, 0.3f), 0);
            Holds(s, "was", Here(s.x - 200, 200), 0);
            Holds(s, "at", Clock(g, s.x - 200, 200), 0);

            var (slides, rests) = Fork(s, K("quiet", s.x, 200), false, 0.01f, 0);
            Steps melts;
            {
                // The ice grows ahead of the feet, up or down as it goes.
                var ahead = Triple(g, slides.x, 0);
                Give(ahead, 0, 0f);
                Times(g, K("slope", slides.x - 300, 200), null, IceFront, slides.x - 150, 200).ConnectToValid(ahead.inputParameters[1]);
                Give(ahead, 2, IceFront);
                slides.Next(ahead.enter, ahead.exit);
                Puts(slides, typeof(Transform), "localPosition", ahead.result, 0, Kept(g, "front", slides.x - 200, 200));
                Holds(slides, "last", Here(slides.x - 200, 200), 0);
                Holds(slides, "alive", Sum(g, Clock(g, slides.x - 300, 200), 1, IceLasts + 3, slides.x - 150, 200), 0);
                var there = SetGlobal(g, "SetGlobalFloat", typeof(float), slides.x, 0);
                Give(there, 0, "_QWIce");
                K("alive", slides.x - 200, 200).ConnectToValid(there.inputParameters[1]);
                slides.Next(there.enter, there.exit);
                Puts(slides, typeof(AudioSource), "volume", Times(g, M("InverseLerp", slides.x - 250, 300, 0f, 14f, K("pace", slides.x - 450, 300)), null, 0.9f * Loud, slides.x - 100, 300), 0, Kept(g, "hiss", slides.x - 200, 200));
                var (begins, goes) = Fork(slides, K("lays", slides.x, 200), false, 0.5f, 0);
                Holds(begins, "lays", 1, 0);
                Holds(begins, "slope", 0, 0);
                Holds(begins, "bank", 0, 0);
                foreach (string v in new[] { "a", "b" }) Holds(begins, v, Here(begins.x - 200, 200), 0);
                Trails(begins, true, 0);
                Marks(begins, Here(begins.x - 200, 200), 1, 0);
                var chime = Call(g, typeof(AudioSource), "Play", begins.x, 0, Kept(g, "chime", begins.x - 200, 200));
                begins.Next(chime.enter, chime.exit);
                var (far, near) = Fork(goes, Apart(Here(goes.x - 100, 700), Kept(g, "b", goes.x - 100, 800), goes.x + 100, 700), true, IceLong, 500);
                Lays(far, "a", "b", 500);
                Holds(far, "a", Kept(g, "b", far.x - 200, 700), 500);
                Holds(far, "b", Here(far.x - 200, 700), 500);
                Marks(far, Kept(g, "b", far.x - 200, 700), 0, 500);

                var (stops, idle) = Fork(rests, Times(g, K("lays", rests.x - 100, 1700), M("InverseLerp", rests.x - 100, 1800, 0.4f, 0.401f, K("quiet", rests.x - 300, 1800)), 1, rests.x + 100, 1700), true, 0.5f, 1500);
                Holds(stops, "lays", 0, 1500);
                Trails(stops, false, 1500);
                Lays(stops, "a", "b", 1500);
                Lays(stops, "b", "last", 1500);
                Marks(stops, Kept(g, "last", stops.x - 200, 1700), 2, 1500);
                // Low down it ends in a floe.
                var (floe, none) = Fork(stops, Along(g, Kept(g, "last", stops.x - 100, 1700), "y", stops.x + 100, 1700), false, 1.8f, 1500);
                Turned(floe, "floe", true, 1500);
                Puts(floe, typeof(Transform), "position", Kept(g, "last", floe.x - 200, 1700), 1500, Floe(floe.x - 200, 1800));
                Holds(floe, "floe at", Clock(g, floe.x - 200, 1700), 1500);
                melts = Joined(g, 0, begins, far, near, idle, floe, none);
            }

            // ---- melting: the oldest piece first
            {
                ValueOutput Many(float x, float y) { var many = Add(g, new CountItems(), x, y); Kept(g, "times", x - 200, y).ConnectToValid(many.collection); return Sum(g, many.count, 1, 0, x + 150, y); }
                // The floe grows fast, and shrinks at its end.
                var size = Triple(g, melts.x + 700, 0);
                var age = Less(g, Clock(g, melts.x - 200, 300), K("floe at", melts.x - 200, 400), melts.x, 300);
                var full = Times(g, M("SmoothStep", melts.x + 300, 300, 0.05f, 1f, M("InverseLerp", melts.x + 150, 300, 0f, 0.35f, age)), M("SmoothStep", melts.x + 300, 500, 0.01f, 1f, M("InverseLerp", melts.x + 150, 500, IceLasts, IceLasts - 6, age)), 1, melts.x + 450, 300);
                full.ConnectToValid(size.inputParameters[0]);
                M("Sqrt", melts.x + 550, 600, full).ConnectToValid(size.inputParameters[1]);
                full.ConnectToValid(size.inputParameters[2]);
                melts.x += 700;
                melts.Next(size.enter, size.exit);
                Puts(melts, typeof(Transform), "localScale", size.result, 0, Floe(melts.x - 200, 200));
                var (over, still) = Fork(melts, age, true, IceLasts, 0);
                Turned(over, "floe", false, 500);
                melts = Joined(g, 0, over, still);
                var (any, _) = Fork(melts, Many(melts.x, 200), true, 0.5f, 0);
                var oldest = Add(g, new GetListItem(), any.x, 300);
                Kept(g, "times", any.x - 200, 300).ConnectToValid(oldest.list);
                oldest.index.SetDefaultValue(0);
                var (old, _) = Fork(any, M("Max", any.x + 400, 300, Sum(g, Less(g, Clock(g, any.x, 500), Sum(g, oldest.item, 1, 0, any.x, 400), any.x + 200, 400), 1, -IceLasts, any.x + 300, 400), Sum(g, Many(any.x, 700), 1, 2 - IcePieces, any.x + 300, 700)), true, 0, 0);
                Tells(old, "melt", 0);

                var melt = Add(g, new CustomEvent(), -4000, 5000);
                melt.name.SetDefaultValue("melt");
                var q = new Steps(g, melt.trigger, -3500);
                var piece = Call(g, typeof(Transform), "GetChild", q.x, 5000, Kept(g, "pool", q.x - 200, 5200), M("RoundToInt", q.x - 200, 5300, K("tail", q.x - 400, 5300)));
                q.Next(piece.enter, piece.exit);
                Puts(q, typeof(Transform), "position", Vector3.down * 70, 5000, piece.result);
                Holds(q, "tail", M("Repeat", q.x - 100, 5200, Sum(g, K("tail", q.x - 400, 5200), 1, 1, q.x - 250, 5200), (float)IcePieces), 5000);
                var takes = Add(g, new RemoveListItemAt(), q.x, 5000);
                Kept(g, "times", q.x - 200, 5200).ConnectToValid(takes.listInput);
                takes.index.SetDefaultValue(0);
                q.Next(takes.enter, takes.exit);
            }

            // ---- one place written down: where and when, how much it leans, how far along, and its kind
            {
                var mark = Add(g, new CustomEvent(), -4000, 8000);
                mark.name.SetDefaultValue("mark");
                var k = new Steps(g, mark.trigger, -3500);
                Holds(k, "along", M("Lerp", k.x - 50, 8200, Plus(g, K("along", k.x - 400, 8200), Apart(Kept(g, "knot at", k.x - 600, 8300), Kept(g, "knot was", k.x - 600, 8400), k.x - 400, 8300), k.x - 200, 8200), 0f, M("InverseLerp", k.x - 200, 8500, 0.4f, 0f, M("Abs", k.x - 350, 8500, Sum(g, K("kind", k.x - 650, 8500), 1, -1, k.x - 500, 8500)))), 8000);
                Holds(k, "knot was", Kept(g, "knot at", k.x - 200, 8200), 8000);
                void Writes(int row, params ValueOutput[] four)
                {
                    var color = Add(g, new InvokeMember(new Member(typeof(Color), ".ctor", new[] { typeof(float), typeof(float), typeof(float), typeof(float) })), k.x, 8000);
                    for (int n = 0; n < 4; n++) four[n].ConnectToValid(color.inputParameters[n]);
                    k.Next(color.enter, color.exit);
                    var set = Add(g, new InvokeMember(new Member(typeof(Texture2D), "SetPixel", new[] { typeof(int), typeof(int), typeof(Color) })), k.x, 8000);
                    Kept(g, "ring", k.x - 200, 8200).ConnectToValid(set.target);
                    M("RoundToInt", k.x - 200, 8300, K("knot", k.x - 400, 8300)).ConnectToValid(set.inputParameters[0]);
                    Give(set, 1, row);
                    color.result.ConnectToValid(set.inputParameters[2]);
                    k.Next(set.enter, set.exit);
                    k.x += 400;
                }
                ValueOutput At(string axis) => Along(g, Kept(g, "knot at", k.x - 400, 8200), axis, k.x - 200, 8200);
                k.x += 400;
                Writes(0, At("x"), At("y"), At("z"), Clock(g, k.x - 200, 8600));
                Writes(1, Times(g, K("bank", k.x - 400, 8600), null, Mathf.Deg2Rad, k.x - 200, 8600), K("along", k.x - 200, 8700), K("kind", k.x - 200, 8800), Plain(g, 0, k.x - 200, 8900));
                var shows = Add(g, new InvokeMember(new Member(typeof(Texture2D), "Apply", Type.EmptyTypes)), k.x, 8000);
                Kept(g, "ring", k.x - 200, 8200).ConnectToValid(shows.target);
                k.Next(shows.enter, shows.exit);
                Holds(k, "knot", M("Repeat", k.x - 100, 8200, Sum(g, K("knot", k.x - 400, 8200), 1, 1, k.x - 250, 8200), (float)IceRing), 8000);
            }

            // The places of an earlier session may still be in it: the editor keeps them.
            {
                var start = new Steps(g, Add(g, new Start(), -4000, 9500).trigger, -3500);
                var loop = Add(g, new For(), start.x, 9500);
                loop.firstIndex.SetDefaultValue(0);
                loop.lastIndex.SetDefaultValue(IceRing);
                loop.step.SetDefaultValue(1);
                start.Next(loop.enter, loop.exit);
                var wipe = Add(g, new InvokeMember(new Member(typeof(Texture2D), "SetPixel", new[] { typeof(int), typeof(int), typeof(Color) })), start.x, 9900);
                Kept(g, "ring", start.x - 200, 10100).ConnectToValid(wipe.target);
                loop.currentIndex.ConnectToValid(wipe.inputParameters[0]);
                Give(wipe, 1, 0);
                Give(wipe, 2, Color.clear);
                loop.body.ConnectToValid(wipe.enter);
                var shows = Add(g, new InvokeMember(new Member(typeof(Texture2D), "Apply", Type.EmptyTypes)), start.x + 300, 9500);
                Kept(g, "ring", start.x + 100, 9700).ConnectToValid(shows.target);
                start.Next(shows.enter, shows.exit);
            }

            // ---- one solid piece
            {
                var lay = Add(g, new CustomEvent(), -4000, 6000);
                lay.name.SetDefaultValue("lay");
                ValueOutput Long(float x, float y) => Apart(Kept(g, "from", x - 200, y), Kept(g, "to", x - 200, y + 100), x, y);
                var (l, _) = Fork(new Steps(g, lay.trigger, -3500), Long(-3500, 6200), true, 0.4f, 6000);
                var piece = Call(g, typeof(Transform), "GetChild", l.x, 6000, Kept(g, "pool", l.x - 200, 6200), M("RoundToInt", l.x - 200, 6300, K("piece", l.x - 400, 6300)));
                l.Next(piece.enter, piece.exit);
                l.x += 500;
                var turn = Do(g, typeof(Quaternion), "LookRotation", l.x - 200, 6500, Do(g, typeof(Vector3), "op_Subtraction", l.x - 400, 6500, Kept(g, "to", l.x - 600, 6500), Kept(g, "from", l.x - 600, 6600)), Of(g, typeof(Transform), "up", l.x - 400, 6700, Kept(g, "front", l.x - 600, 6700)));
                var middle = Do(g, typeof(Vector3), "op_Addition", l.x - 200, 6200, Do(g, typeof(Vector3), "Lerp", l.x - 400, 6200, Kept(g, "from", l.x - 600, 6200), Kept(g, "to", l.x - 600, 6300), 0.5f), Vector3.down * 0.16f);
                var put = Call(g, typeof(Transform), "SetPositionAndRotation", l.x, 6000, piece.result, middle, turn);
                l.Next(put.enter, put.exit);
                l.x += 300;
                var size = Triple(g, l.x, 6000);
                Give(size, 0, 1f);
                Give(size, 1, 1f);
                Sum(g, Long(l.x - 300, 6200), 1, 0.3f, l.x - 150, 6200).ConnectToValid(size.inputParameters[2]);
                l.Next(size.enter, size.exit);
                Puts(l, typeof(Transform), "localScale", size.result, 6000, piece.result);
                Holds(l, "piece", M("Repeat", l.x - 100, 6200, Sum(g, K("piece", l.x - 400, 6200), 1, 1, l.x - 250, 6200), (float)IcePieces), 6000);
                var adds = Add(g, new AddListItem(), l.x, 6000);
                Kept(g, "times", l.x - 200, 6200).ConnectToValid(adds.listInput);
                Clock(g, l.x - 200, 6300).ConnectToValid(adds.item);
                l.Next(adds.enter, adds.exit);
            }
            return SaveGraph("Ice grows", g);
        }

        /// <summary>
        /// Whoever steps on the ice slides along it, the way they look: on a sled of their own, see WorldIceRide.cs. Until that has come, and
        /// where more players are than sleds, the belt under their feet does it, see BeltGraph.
        /// </summary>
        static ScriptGraphAsset CarryGraph()
        {
            var g = new FlowGraph { title = "Ice carries players", summary = "Slides this player along the ice they stand on." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            void Leans(Steps q, string axis, ValueOutput value, float y)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), q.x, y);
                Give(set, 0, "_QWLean" + axis);
                value.ConnectToValid(set.inputParameters[1]);
                q.Next(set.enter, set.exit);
            }
            // Only while there is ice anywhere, and not for those who ride.
            var there = M("InverseLerp", -2700, 300, 0f, 0.1f, Less(g, Global(g, "_QWIce", -3100, 300), Clock(g, -3100, 400), -2900, 300));
            var (some, none) = Fork(new Steps(g, Often(g, "next slide", 0.05f, -3000, 0, slower: M("Lerp", -3100, 200, 0.4f, 0.05f, there)), -2500), Times(g, there, M("InverseLerp", -2600, 500, 0.4f, 0.5f, Afloat(g, -2800, 500)), 1, -2400, 300), true, 0.5f, 0);
            var from = Triple(g, some.x, 0);
            PlayerAxis(g, "x", some.x - 200, 200).ConnectToValid(from.inputParameters[0]);
            Sum(g, PlayerAxis(g, "y", some.x - 300, 300), 1, -0.7f, some.x - 150, 300).ConnectToValid(from.inputParameters[1]);
            PlayerAxis(g, "z", some.x - 200, 400).ConnectToValid(from.inputParameters[2]);
            some.Next(from.enter, from.exit);
            var ray = Below(g, from.result, 1.4f, some.x, 0);
            some.Next(ray.enter, ray.exit);
            var hits = AskWhether(g, ray.result, some.x, 0);
            some.last.ConnectToValid(hits.enter);
            float x = some.x + 600;
            ValueOutput Piece(float at, float y) => Of(g, typeof(RaycastHit), "transform", at, y, ray.outputParameters[2]);
            var named = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), x, 0);
            Of(g, typeof(Transform), "name", x - 200, 300, Piece(x - 350, 300)).ConnectToValid(named.target);
            Give(named, 0, "Ice");
            hits.ifTrue.ConnectToValid(named.enter);
            var ice = AskWhether(g, named.result, x + 300, 0);
            named.exit.ConnectToValid(ice.enter);

            var s = new Steps(g, ice.ifTrue, x + 1200);
            ValueOutput Way(string axis, float at, float y) => Along(g, Of(g, typeof(Transform), "forward", at - 150, y, Piece(at - 300, y)), axis, at, y);
            var looks = Do(g, typeof(Vector3), "Dot", s.x - 200, 200, Of(g, typeof(Transform), "forward", s.x - 400, 200, Piece(s.x - 550, 200)), Do(g, typeof(Quaternion), "op_Multiply", s.x - 400, 400, Add(g, new GetLocalUserState(), s.x - 600, 400).userRotation, Vector3.forward));
            Holds(s, "way", M("Sign", s.x - 50, 200, looks), 0);
            s.x += 500;
            var goal = M("Clamp", s.x - 200, 400, Sum(g, Times(g, Way("y", s.x - 600, 400), K("way", s.x - 600, 550), 1, s.x - 450, 400), -20, 11, s.x - 300, 400), 9f, 26f);
            Holds(s, "slide", M("MoveTowards", s.x - 50, 200, K("slide", s.x - 300, 200), goal, 0.5f), 0);
            Holds(s, "on", 1, 0);
            s.x += 400;
            foreach (string axis in new[] { "x", "z" }) Leans(s, axis.ToUpper(), Times(g, Way(axis, s.x - 400, 200), Times(g, K("slide", s.x - 400, 350), K("way", s.x - 400, 450), 1, s.x - 250, 350), 1, s.x - 100, 200), 0);
            Holds(s, "stands", Sum(g, K("stands", s.x - 300, 200), 1, 0.05f, s.x - 150, 200), 0);
            var which = Call(g, typeof(Transform), "GetSiblingIndex", s.x, 0, Piece(s.x - 200, 200));
            s.Next(which.enter, which.exit);
            Says(s, "_QWIceAt", Sum(g, which.result, 1, 0, s.x - 100, 200), 0);
            Says(s, "_QWIceWay", K("way", s.x - 200, 200), 0);
            Says(s, "_QWIceSlide", K("slide", s.x - 200, 200), 0);
            // The sled that is theirs by their place among the players comes for them; not just after they jumped off one.
            var calls = Fork(s, M("Min", s.x + 200, 200, M("InverseLerp", s.x, 200, 0.1f, 0.12f, K("stands", s.x - 200, 200)), M("Min", s.x + 100, 400, M("InverseLerp", s.x, 400, 1.2f, 1.3f, Afloat(g, s.x - 200, 400, "_QWIceOff")), M("InverseLerp", s.x, 550, 0.8f, 0.9f, Afloat(g, s.x - 200, 550, "_QWIceLead")))), true, 0.5f, 0).yes;
            var theirs = Add(g, new GetListItem(), calls.x - 100, 300);
            Kept(g, "sleds", calls.x - 300, 300).ConnectToValid(theirs.list);
            M("RoundToInt", calls.x - 250, 500, M("Repeat", calls.x - 400, 500, Sum(g, M("Max", calls.x - 700, 500, Global(g, "_QWRank", calls.x - 850, 500), 1f), 1, -1, calls.x - 550, 500), (float)Followers)).ConnectToValid(theirs.index);
            calls.x += 200;
            calls.last.ConnectToValid(Tell(g, "ride", theirs.item, calls.x, 0).enter);

            // Off the ice the belt stops, once: the slings use it too.
            var was = Ask(g, K("on", x + 200, 1300), true, 0.5f, x + 500, 1000);
            none.last.ConnectToValid(was.enter);
            hits.ifFalse.ConnectToValid(was.enter);
            ice.ifFalse.ConnectToValid(was.enter);
            var o = new Steps(g, was.ifTrue, x + 900);
            foreach (string axis in new[] { "X", "Z" }) Leans(o, axis, Plain(g, 0, o.x - 200, 1200), 1000);
            Holds(o, "slide", 0, 1000);
            Holds(o, "on", 0, 1000);
            Holds(o, "stands", 0, 1000);
            return SaveGraph("Ice carries players", g);
        }
    }
}
