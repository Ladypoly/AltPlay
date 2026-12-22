using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Buried treasure. Now and then a bottle drifts by, for a short while and never in the same place; who picks it up has a map in hand, and the
    /// chest lies under the cross. All who dig there help. A frost crystal is in it, see WorldIce.cs. It lasts ten minutes and gets smaller, then it
    /// bursts, and a bottle may drift by again, for a chest that lies elsewhere.
    /// One number is shared, 10 for each hunt and its stage (0: nobody has the bottle, 1: map out, 2: open, and then behind the point when that
    /// was, in thousandths of an hour); all else follows from it.
    /// </summary>
    public static partial class WorldSetup
    {
        const string ScoopWord = "beachscoop";
        const float ChestDeep = 0.515f, ChestShows = 0.12f; // its foot below the sand while buried: 10 cm lie on top of it; and once it is open
        const float PrizeLasts = 600, OpenTakes = 3; // seconds the crystal is there, and for coming up
        const float BottleEvery = 200, BottleStays = 120, BottleLuck = 0.5f; // seconds: in half of all such spells one drifts by, for so long
        const int ChestPlaces = 12;

        static void Treasure()
        {
            var sand = ColliderBake.ReadSand();
            Physics.SyncTransforms();
            var spots = TreasureSpots(sand);
            var shores = Shallows(sand);
            var wood = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            var bits = MaterialAt("Treasure bits", "QuestWater/World/Treasure");

            var root = new GameObject("Buried treasure");
            root.transform.position = spots[0] + Vector3.down * ChestDeep;
            Draw(root.transform, "Chest", Toy("Chest"), wood);
            var lid = Draw(root.transform, "Lid", Toy("Chestlid"), wood);
            lid.localPosition = new Vector3(0, 0.27f, -0.2f);
            var gold = Draw(root.transform, "Gold", Toy("Gold"), wood);
            Draw(gold, "Burst", Put(Bits(), $"{Folder}/Meshes/Treasure bits.asset"), bits);
            gold.gameObject.SetActive(false);
            var kept = Vars(root);
            foreach (string name in new[] { "target", "number", "stage", "up", "goal", "done", "gain", "by hand", "now", "left", "awake", "code" }) kept.Set(name, 0f);
            for (int i = 0; i < Diggers.Length; i++) kept.Set("in " + i, 0f);
            kept.Set("placed", -1f);
            kept.Set("heard", false);
            kept.Set("at", spots[0]);
            var list = new AotList();
            foreach (var spot in spots) list.Add(spot);
            kept.Set("spots", list);
            kept.Set("lid", lid);
            kept.Set("gold", gold.gameObject);
            kept.Set("knock", Sound(Place("Knock", Vector3.up * 0.4f, root.transform), "Knock", 1.4f, 1.5f, 14, false, false));
            kept.Set("opens", Sound(Place("Opens", Vector3.up * 0.4f, root.transform), "Treasure", 1.7f, 3, 40, false, false));

            var bottle = Tool(root.transform, "Message bottle", Vector3.zero, Quaternion.identity, 0.35f);
            bottle.SetPositionAndRotation(new Vector3(-9, -60, 0), Quaternion.Euler(0, 40, 78)); // until one drifts by
            bottle.GetComponent<Rigidbody>().useGravity = false;
            bottle.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            Draw(bottle, "Look", Toy("Bottle"), wood);
            Grip(bottle, new Vector3(0, 0.02f, 0), Quaternion.identity, 0.3f, 0.045f);
            Set(bottle.GetComponent<BSSyncedObject>(), "resetAfterSeconds", p => p.floatValue = 0);
            Draw(bottle, "Glint", Put(Glint(), $"{Folder}/Meshes/Glint.asset"), bits);
            var beam = Quads(new[] { 3f }, 1);
            beam.bounds = new Bounds(Vector3.zero, Vector3.one * 26);
            Draw(bottle, "Beam", Put(beam, $"{Folder}/Meshes/Bottle beam.asset"), bits); // the one that follows a party is easy to see
            var paper = MaterialAt("Treasure map", "QuestWater/World/Map");
            paper.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Props + "/Map.png");
            EditorUtility.SetDirty(paper);
            var map = Draw(bottle, "Map", Put(Sheet(), $"{Folder}/Meshes/Map.asset"), paper);
            map.localPosition = new Vector3(0, 0.36f, 0);
            map.gameObject.SetActive(false);
            var its = Vars(bottle.gameObject);
            foreach (string name in new[] { "hunt", "shown", "wanted", "moved at" }) its.Set(name, 0f);
            its.Set("free", 0f);
            its.Set("home", new Vector3(-9, -60, 0));
            its.Set("chest", root);
            its.Set("map", map.gameObject);
            its.Set("cork", Sound(bottle.gameObject, "Cork", 1.5f, 1.5f, 15, false, false));
            var beach = new AotList();
            foreach (var shore in shores) beach.Add(shore);
            its.Set("shores", beach);
            Run(bottle.gameObject, BottleGraph());

            var prizes = new AotList();
            var ice = new GameObject("All ice").transform;
            for (int i = 0; i < Crystals; i++) prizes.Add(Crystal(i, root, wood, ice, Burst()));
            IceCarries(ice);
            kept.Set("prizes", prizes);
            kept.Set("bottle", bottle.gameObject);
            Run(root, ShareGraph("Hunt"));
            Run(root, HuntGraph());
            SoftGrips();
        }

        // ---------------------------------------------------------------- places

        /// <summary>Dry sand that nothing stands on, far from one another, where it can be dug. Always the same ones.</summary>
        static Vector3[] TreasureSpots(Color[] sand)
        {
            var free = new List<Vector3>();
            var round = new[] { (0.5f, 0f), (-0.5f, 0f), (0f, 0.5f), (0f, -0.5f) };
            for (float x = -11.4f; x <= 6.4f; x += 0.4f)
                for (float z = -7.4f; z <= 10.4f; z += 0.4f)
                {
                    var at = OnSand(sand, x, z);
                    if (at.y < 0.45f || round.Any(o => Mathf.Abs(OnSand(sand, x + o.Item1, z + o.Item2).y - at.y) > 0.2f)) continue;
                    if (Physics.CheckBox(at + Vector3.up * 1.5f, new Vector3(0.75f, 1.2f, 0.75f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    free.Add(at);
                }
            if (free.Count < ChestPlaces) throw new InvalidOperationException($"Only {free.Count} places for the chest");
            var spots = new List<Vector3> { free.OrderBy(p => (p - new Vector3(-4, p.y, 3)).sqrMagnitude).First() };
            while (spots.Count < ChestPlaces) spots.Add(free.OrderByDescending(p => spots.Min(s => (s - p).sqrMagnitude)).First());
            float least = spots.SelectMany((a, i) => spots.Skip(i + 1).Select(b => (a - b).magnitude)).Min();
            Debug.Log($"Chest: {free.Count} places, nearest two {least:0.0} m apart: " + string.Join(" ", spots.Select(s => $"({s.x:0.0} {s.y:0.0} {s.z:0.0})")));
            return spots.ToArray();
        }

        /// <summary>Where a bottle washes ashore: at the foot of the beach.</summary>
        static Vector3[] Shallows(Color[] sand)
        {
            var free = new List<Vector3>();
            for (float x = -27; x <= 27; x += 1.5f)
                for (float z = -20; z <= -6; z += 1.5f) // where the waves come from: only there does it ride on them
                {
                    var at = OnSand(sand, x, z);
                    if (at.y > -0.6f || at.y < -1.3f || Physics.CheckBox(new Vector3(x, 0.1f, z), new Vector3(1.1f, 0.6f, 1.1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    free.Add(new Vector3(x, 0.05f, z));
                }
            if (free.Count < 14) throw new InvalidOperationException($"Only {free.Count} places for the bottle");
            var spots = new List<Vector3> { free.OrderBy(p => (p - new Vector3(-5, p.y, -12)).sqrMagnitude).First() };
            while (spots.Count < 14) spots.Add(free.OrderByDescending(p => spots.Min(q => (q - p).sqrMagnitude)).First());
            Debug.Log("Bottle: " + string.Join(" ", spots.Select(q => $"({q.x:0.0} {q.z:0.0})")));
            return spots.ToArray();
        }

        // ---------------------------------------------------------------- meshes

        /// <summary>Quads whose corners are only told apart: a number, and what it is (0 sand, 1 coin, 2 glint). The shader does the rest.</summary>
        static Mesh Quads(IEnumerable<float> kinds, float size)
        {
            var all = kinds.ToArray();
            var corner = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            return new Mesh
            {
                vertices = new Vector3[4 * all.Length],
                uv = all.SelectMany(_ => corner).ToArray(),
                uv2 = all.SelectMany((kind, i) => Enumerable.Repeat(new Vector2(i + 1, kind), 4)).ToArray(),
                triangles = all.SelectMany((_, i) => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => c + 4 * i)).ToArray(),
                bounds = new Bounds(Vector3.up * size / 3, Vector3.one * size),
            };
        }
        static Mesh Bits() => Quads(Enumerable.Range(0, 64).Select(i => i < 36 ? 0f : 1f), 5);
        static Mesh Glint() => Quads(new[] { 2f }, 1);

        /// <summary>What a crystal ends in. It is asleep until then.</summary>
        static GameObject Burst()
        {
            var kinds = Enumerable.Repeat(5f, 120).Concat(Enumerable.Repeat(0f, 56)).Concat(Enumerable.Repeat(1f, 130)).Concat(Enumerable.Repeat(2f, 70)).Append(3f).Concat(Enumerable.Repeat(4f, 120)); // the bands first, their numbers count
            var o = Draw(null, "Crystal bursts", Put(Quads(kinds, 32), $"{Folder}/Meshes/Burst.asset"), MaterialAt("Burst", "QuestWater/World/Burst")).gameObject;
            Sound(o, "Shatter", 2f, 4, 70, false, true);
            o.SetActive(false);
            return o;
        }

        /// <summary>A sheet that still curls at its ends, seen from both sides.</summary>
        static Mesh Sheet()
        {
            const float half = 0.2f;
            const int rows = 14;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= rows; i++)
            {
                float y = 2f * i / rows - 1, curl = Mathf.Max(0, Mathf.Abs(y) - 0.7f) / 0.3f;
                for (int side = 0; side < 2; side++)
                {
                    v.Add(new Vector3((2 * side - 1) * half, y * half * (1 - 0.04f * curl * curl), -0.05f * curl * curl));
                    uv.Add(new Vector2(side, 0.5f + 0.5f * y));
                }
                if (i < rows) t.AddRange(new[] { 0, 2, 1, 1, 2, 3 }.Select(c => c + 2 * i));
            }
            var m = new Mesh { vertices = v.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- graphs

        // What digs, and how much one stab of it does. The tools everybody sees and counts for themselves; of hands only one's own are known, so they are told.
        static readonly (string name, float does, bool hand)[] Diggers = { ("_QWTool0", 0.2f, false), ("_QWTool1", 0.1f, false), ("_QWTool4", 0.12f, false), ("_QWHand0", 0.08f, true), ("_QWHand1", 0.08f, true) };

        static ValueOutput Clamped(FlowGraph g, ValueOutput a, float x, float y) => Do(g, typeof(Mathf), "Clamp01", x, y, a);

        static ScriptGraphAsset HuntGraph()
        {
            var g = new FlowGraph { title = "Buried treasure", summary = "Where the chest lies, digging for it, how it opens, and the next hunt." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput Apart(string p, string q, float x, float y) => Do(g, typeof(Mathf), "Abs", x, y, Less(g, K(p, x - 400, y), K(q, x - 400, y + 100), x - 150, y));
            ValueOutput Spot(string axis, float x, float y) => Of(g, typeof(Vector3), axis, x, y, Kept(g, "at", x - 200, y));
            void Keeps(Steps q, string name, ValueOutput value, float y) { var keep = Keep(g, name, value, q.x, y); q.Next(keep.assign, keep.assigned); q.x += 250; }
            void Say(Steps q, string name, ValueOutput value, float y) { var set = SetGlobal(g, "SetGlobalFloat", typeof(float), q.x, y); Give(set, 0, name); value.ConnectToValid(set.inputParameters[1]); q.Next(set.enter, set.exit); q.x += 250; }
            void Must(Steps q, ValueOutput value, bool above, float than, float y) { q.x += 250; var ask = Ask(g, value, above, than, q.x, y); q.Next(ask.enter, ask.ifTrue); q.x += 250; }
            void Share(Steps q, ValueOutput value, float y, bool timed = false)
            {
                if (timed) value = Plus(g, value, Times(g, Do(g, typeof(Mathf), "Floor", q.x - 300, y + 700, Times(g, Global(g, "_QWClock", q.x - 700, y + 700), null, 1000f / (float)Hour, q.x - 500, y + 700)), null, 0.001f, q.x - 150, y + 700), q.x - 50, y + 500);
                Keeps(q, "target", value, y);
                var share = Tell(g, "share", null, q.x, y);
                q.Next(share.enter, share.exit);
            }
            ValueOutput Item(string list, ValueOutput which, float x, float y)
            {
                var item = Add(g, new GetListItem(), x, y);
                Kept(g, list, x - 200, y).ConnectToValid(item.list);
                Do(g, typeof(Mathf), "RoundToInt", x - 200, y + 150, which).ConnectToValid(item.index);
                return item.item;
            }

            // ---- its course: four times a second, and in every frame while something moves
            var s = new Steps(g, Lazy(g, "awake", Add(g, new Update(), -2600, 0).trigger, 0.25f, Beyond(g, Apart("goal", "up", -2700, 400), 0.001f, -2500, 400), -2300, 0), -1300);
            var parts = Add(g, new Sequence { outputCount = 3 }, s.x, 0);
            s.last.ConnectToValid(parts.enter);

            var a = new Steps(g, parts.multiOutputs[0], s.x + 300);
            Keeps(a, "number", Whole(g, Sum(g, K("target", a.x - 700, 300), 1, 0.01f, a.x - 500, 300), 0.1f, a.x - 350, 300), 0);
            Keeps(a, "stage", Less(g, K("target", a.x - 500, 300), Times(g, K("number", a.x - 700, 400), null, 10, a.x - 500, 400), a.x - 250, 300), 0);
            Say(a, "_QWHunt", K("stage", a.x - 300, 300), 0);
            Say(a, "_QWHuntNo", K("number", a.x - 300, 300), 0);
            // How long the crystal still lasts. Another player's clock may be a little ahead of this one.
            a.x += 1200;
            var gone = Do(g, typeof(Mathf), "Repeat", a.x - 500, 300, Sum(g, Less(g, Global(g, "_QWClock", a.x - 1100, 300), Sum(g, K("stage", a.x - 1200, 400), (float)Hour, -2 * (float)Hour, a.x - 1000, 400), a.x - 800, 300), 1, (float)Hour + 60, a.x - 650, 300), (float)Hour);
            Keeps(a, "left", Times(g, Do(g, typeof(Mathf), "Clamp", a.x - 250, 300, Sum(g, gone, -1, PrizeLasts + 60, a.x - 350, 300), 0f, PrizeLasts + 0f), Do(g, typeof(Mathf), "InverseLerp", a.x - 250, 500, 1.5f, 1.6f, K("stage", a.x - 450, 500)), 1, a.x - 100, 300), 0);
            Say(a, "_QWPrizeLeft", K("left", a.x - 300, 300), 0);
            // Where it lies now it stays until it is shut and down again.
            Must(a, Apart("placed", "number", a.x, 300), true, 0.5f, 0);
            Must(a, K("up", a.x, 300), false, 0.001f, 0);
            Keeps(a, "at", Item("spots", Do(g, typeof(Mathf), "Repeat", a.x - 350, 500, Times(g, K("number", a.x - 700, 500), null, 5, a.x - 500, 500), (float)ChestPlaces), a.x - 150, 300), 0);
            Keeps(a, "placed", K("number", a.x - 250, 300), 0);
            Keeps(a, "done", Plain(g, 0, a.x - 200, 300), 0);
            foreach (string axis in new[] { "x", "y", "z" }) Say(a, "_QWChest" + axis.ToUpper(), Spot(axis, a.x - 100, 300), 0);
            var turn = Triple(g, a.x, 300);
            Give(turn, 0, 5f);
            Times(g, K("number", a.x - 400, 500), null, 77, a.x - 200, 500).ConnectToValid(turn.inputParameters[1]);
            Give(turn, 2, -4f);
            var turned = Add(g, new SetMember(new Member(typeof(Transform), "localEulerAngles")), a.x + 200, 0);
            turn.result.ConnectToValid(turned.input);
            a.Next(turned.assign, turned.assigned);
            a.x += 300;
            var wakes = Tell(g, "lie", null, a.x, 0);
            a.Next(wakes.enter, wakes.exit);

            // ---- up and down
            var b = new Steps(g, parts.multiOutputs[1], s.x + 300);
            const float up = 2000;
            Keeps(b, "goal", Times(g, Clamped(g, Beyond(g, K("stage", b.x - 900, up + 300), 1.5f, b.x - 700, up + 300), b.x - 500, up + 300),
                Clamped(g, Sum(g, Apart("placed", "number", b.x - 900, up + 500), -1000, 500, b.x - 600, up + 500), b.x - 500, up + 500), 1, b.x - 300, up + 300), up);
            Must(b, Apart("goal", "up", b.x, up + 300), true, 0.0001f, up);
            var begins = Ask(g, Less(g, K("goal", b.x - 300, up + 300), Times(g, K("up", b.x - 500, up + 400), null, 1000, b.x - 300, up + 400), b.x - 150, up + 300), true, 0.5f, b.x, up); // it lies shut, and is to open
            b.last.ConnectToValid(begins.enter);
            var o = new Steps(g, begins.ifTrue, b.x + 300);
            var plays = Call(g, typeof(AudioSource), "Play", o.x, up - 400, Kept(g, "opens", o.x - 200, up - 200));
            o.Next(plays.enter, plays.exit);
            b.x += 1000;
            var on = Keep(g, "up", Do(g, typeof(Mathf), "MoveTowards", b.x - 200, up + 300, K("up", b.x - 500, up + 300), K("goal", b.x - 500, up + 400),
                Times(g, Of(g, typeof(Time), "deltaTime", b.x - 600, up + 550), null, 1 / OpenTakes, b.x - 400, up + 550)), b.x, up);
            begins.ifFalse.ConnectToValid(on.assign);
            o.last.ConnectToValid(on.assign);
            on.assigned.ConnectToValid(Tell(g, "lie", null, b.x + 300, up).enter);

            // ---- how it lies, by "up"
            const float low = 4000;
            var lies = Add(g, new CustomEvent(), -1000, low);
            lies.name.SetDefaultValue("lie");
            var l = new Steps(g, lies.trigger, -600);
            Say(l, "_QWChestAge", Times(g, K("up", l.x - 500, low + 300), K("goal", l.x - 500, low + 400), OpenTakes, l.x - 250, low + 300), low);
            ValueOutput Part(float from, float to, float x, float y) => Do(g, typeof(Mathf), "SmoothStep", x, y, 0f, 1f, Do(g, typeof(Mathf), "InverseLerp", x - 200, y, from, to, K("up", x - 400, y)));
            l.x += 600;
            var there = Triple(g, l.x - 200, low + 300);
            Spot("x", l.x - 500, low + 300).ConnectToValid(there.inputParameters[0]);
            Plus(g, Spot("y", l.x - 600, low + 400), Sum(g, Part(0.03f, 0.42f, l.x - 700, low + 550), ChestDeep - ChestShows, -ChestDeep, l.x - 500, low + 550), l.x - 350, low + 400).ConnectToValid(there.inputParameters[1]);
            Spot("z", l.x - 500, low + 700).ConnectToValid(there.inputParameters[2]);
            var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), l.x, low);
            there.result.ConnectToValid(put.input);
            l.Next(put.assign, put.assigned);
            l.x += 700;
            var hinge = Triple(g, l.x - 200, low + 300);
            Times(g, Part(0.36f, 0.7f, l.x - 500, low + 300), null, -108, l.x - 350, low + 300).ConnectToValid(hinge.inputParameters[0]);
            Give(hinge, 1, 0f);
            Give(hinge, 2, 0f);
            var opens = Add(g, new SetMember(new Member(typeof(Transform), "localEulerAngles")), l.x, low);
            Kept(g, "lid", l.x - 200, low + 200).ConnectToValid(opens.target);
            hinge.result.ConnectToValid(opens.input);
            l.Next(opens.assign, opens.assigned);
            l.x += 400;
            var filled = Add(g, new Greater { numeric = true }, l.x - 100, low + 300);
            K("up", l.x - 300, low + 300).ConnectToValid(filled.a);
            filled.b.SetDefaultValue(0.001f);
            var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), l.x + 100, low);
            Kept(g, "gold", l.x - 100, low + 200).ConnectToValid(show.target);
            filled.comparison.ConnectToValid(show.inputParameters[0]);
            l.Next(show.enter, show.exit);

            // ---- when the crystal has burst the first player here starts the next one
            var n = new Steps(g, parts.multiOutputs[2], s.x + 300);
            const float next = 6000;
            Must(n, K("up", n.x, next + 300), true, 0.999f, next);
            Must(n, Do(g, typeof(Mathf), "Abs", n.x + 150, next + 300, Sum(g, Global(g, "_QWRank", n.x - 150, next + 300), 1, -1, n.x, next + 300)), false, 0.5f, next); // nor before the place is known
            Must(n, K("stage", n.x, next + 300), true, 1.5f, next); // not while it goes down
            Must(n, K("left", n.x, next + 300), false, 0.001f, next);
            Share(n, Do(g, typeof(Mathf), "Repeat", n.x - 100, next + 300, Times(g, Sum(g, K("number", n.x - 700, next + 300), 1, 1, n.x - 500, next + 300), null, 10, n.x - 300, next + 300), 1200f), next);
            // ---- the bottle is opened, see BottleGraph
            const float open = 7500;
            var read = Add(g, new CustomEvent(), -1000, open);
            read.name.SetDefaultValue("read");
            var r = new Steps(g, read.trigger, -600);
            Must(r, K("stage", r.x, open + 300), false, 0.5f, open);
            Share(r, Sum(g, Times(g, K("number", r.x - 500, open + 300), null, 10, r.x - 300, open + 300), 1, 1, r.x - 150, open + 300), open);

            // ---- digging
            const float dig = 9000;
            var d = new Steps(g, Often(g, "next dig", 0.2f, -2600, dig), -1800);
            Must(d, K("stage", d.x, dig + 300), false, 1.5f, dig);
            Must(d, K("up", d.x, dig + 300), false, 0.001f, dig);
            ValueOutput Off(string who, string axis, float x, float y) => Do(g, typeof(Mathf), "Abs", x, y, Less(g, Global(g, who + axis.ToUpper(), x - 400, y), Spot(axis, x - 250, y + 80), x - 150, y));
            ValueOutput Aside(string who, float x, float y) => Do(g, typeof(Mathf), "Max", x, y, Off(who, "x", x - 200, y), Off(who, "z", x - 200, y + 200));
            Must(d, Aside("_QWMe", d.x, dig + 300), false, 3.5f, dig);
            Keeps(d, "gain", Plain(g, 0, d.x - 200, dig + 300), dig);
            Keeps(d, "by hand", Plain(g, 0, d.x - 200, dig + 300), dig);
            for (int i = 0; i < Diggers.Length; i++)
            {
                var (who, does, hand) = Diggers[i];
                d.x += 1200;
                // 1 while it is in the sand above the chest.
                var above = Less(g, Global(g, who + "Y", d.x - 1000, dig + 700), Spot("y", d.x - 1000, dig + 800), d.x - 700, dig + 700);
                var inside = Clamped(g, Do(g, typeof(Mathf), "Min", d.x - 350, dig + 300,
                    Sum(g, Aside(who, d.x - 700, dig + 300), -1000, 550, d.x - 500, dig + 300), Sum(g, above, -1000, 30, d.x - 500, dig + 700)), d.x - 200, dig + 300);
                Keeps(d, "now", inside, dig);
                d.x += 700;
                string sum = hand ? "by hand" : "gain";
                Keeps(d, sum, Plus(g, K(sum, d.x - 500, dig + 300), Times(g, Clamped(g, Less(g, K("now", d.x - 900, dig + 500), K("in " + i, d.x - 900, dig + 600), d.x - 700, dig + 500), d.x - 550, dig + 500), null, does, d.x - 400, dig + 500), d.x - 200, dig + 300), dig);
                Keeps(d, "in " + i, K("now", d.x - 200, dig + 300), dig);
            }
            var dug = Ask(g, K("by hand", d.x, dig + 300), true, 0.01f, d.x + 250, dig);
            d.last.ConnectToValid(dug.enter);
            var h = new Steps(g, dug.ifTrue, d.x + 700);
            Keeps(h, "gain", Plus(g, K("gain", h.x - 400, dig - 200), K("by hand", h.x - 400, dig - 100), h.x - 200, dig - 200), dig - 400);
            SendCode(g, h, ScoopWord, Times(g, K("by hand", h.x - 300, dig - 200), null, 100, h.x - 150, dig - 200));
            var got = Ask(g, K("gain", h.x + 200, dig + 300), true, 0.01f, h.x + 400, dig);
            dug.ifFalse.ConnectToValid(got.enter);
            h.last.ConnectToValid(got.enter);
            var f = new Steps(g, got.ifTrue, h.x + 900);
            Keeps(f, "done", Plus(g, K("done", f.x - 400, dig + 300), K("gain", f.x - 400, dig + 400), f.x - 200, dig + 300), dig);
            // Halfway down it sounds hollow, the closer the higher.
            Must(f, K("done", f.x, dig + 300), true, 0.45f, dig);
            var pitch = Add(g, new SetMember(new Member(typeof(AudioSource), "pitch")), f.x, dig);
            Kept(g, "knock", f.x - 200, dig + 200).ConnectToValid(pitch.target);
            Sum(g, K("done", f.x - 400, dig + 400), 0.6f, 0.4f, f.x - 200, dig + 400).ConnectToValid(pitch.input);
            f.Next(pitch.assign, pitch.assigned);
            f.x += 200;
            var knocks = Call(g, typeof(AudioSource), "Play", f.x, dig, Kept(g, "knock", f.x - 200, dig + 200));
            f.Next(knocks.enter, knocks.exit);
            Must(f, K("done", f.x, dig + 300), true, 0.99f, dig);
            Keeps(f, "done", Plain(g, 0, f.x - 200, dig + 300), dig);
            Share(f, Sum(g, Times(g, K("number", f.x - 500, dig + 300), null, 10, f.x - 300, dig + 300), 1, 2, f.x - 150, dig + 300), dig, true);
            f.x += 400;
            var wins = Tell(g, "won", Item("prizes", Do(g, typeof(Mathf), "Repeat", f.x - 400, dig + 400, K("number", f.x - 600, dig + 400), (float)Crystals), f.x - 200, dig + 300), f.x, dig);
            f.Next(wins.enter, wins.exit);

            // Others who dig with their hands. The last stab is always one's own.
            const float told = 11500;
            var others = HearCode(g, ScoopWord, -2600, told);
            Must(others, Aside("_QWMe", others.x, told + 300), false, 3.5f, told);
            Must(others, K("stage", others.x, told + 300), false, 1.5f, told);
            Keeps(others, "done", Do(g, typeof(Mathf), "Min", others.x - 100, told + 300,
                Plus(g, Times(g, K("code", others.x - 600, told + 300), null, 0.01f, others.x - 400, told + 300), K("done", others.x - 600, told + 400), others.x - 250, told + 300), 0.95f), told);
            return SaveGraph("Buried treasure", g);
        }

        static ScriptGraphAsset BottleGraph()
        {
            var g = new FlowGraph { title = "Message bottle", summary = "Who takes it up opens it: then the map shows, for everybody. Now and then it drifts by." };
            var parts = Add(g, new Sequence { outputCount = 4 }, -800, 0);
            Often(g, "next look", 0.3f, -1500, 0).ConnectToValid(parts.enter);
            // Its stage has changed: the map shows or goes.
            var a = new Steps(g, parts.multiOutputs[0], -100);
            var hunt = Keep(g, "hunt", Clamped(g, Sum(g, Do(g, typeof(Mathf), "Abs", -500, 300, Sum(g, Global(g, "_QWHunt", -900, 300), 1, -1, -700, 300)), -1000, 500, -350, 300), -200, 300), a.x, 0);
            a.Next(hunt.assign, hunt.assigned);
            a.x += 300;
            var other = Ask(g, Do(g, typeof(Mathf), "Abs", a.x - 100, 300, Less(g, KeptAs(g, "hunt", a.x - 400, 300), KeptAs(g, "shown", a.x - 400, 400), a.x - 200, 300)), true, 0.5f, a.x, 0);
            a.Next(other.enter, other.ifTrue);
            a.x += 200;
            var shown = Keep(g, "shown", KeptAs(g, "hunt", a.x - 200, 300), a.x, 0);
            a.Next(shown.assign, shown.assigned);
            a.x += 200;
            var yes = Add(g, new Greater { numeric = true }, a.x - 100, 300);
            KeptAs(g, "hunt", a.x - 300, 300).ConnectToValid(yes.a);
            yes.b.SetDefaultValue(0.5f);
            var show = Add(g, new InvokeMember(new Member(typeof(GameObject), "SetActive", new[] { typeof(bool) })), a.x + 100, 0);
            Kept(g, "map", a.x - 100, 200).ConnectToValid(show.target);
            yes.comparison.ConnectToValid(show.inputParameters[0]);
            a.Next(show.enter, show.exit);
            a.x += 400;
            var pops = Ask(g, KeptAs(g, "hunt", a.x - 200, 300), true, 0.5f, a.x, 0);
            a.Next(pops.enter, pops.ifTrue);
            a.x += 200;
            var pop = Call(g, typeof(AudioSource), "Play", a.x, 0, Kept(g, "cork", a.x - 200, 200));
            a.Next(pop.enter, pop.exit);

            var held = AskWhether(g, Add(g, new IsHeldByMe(), -600, 1700).held, -400, 1500);
            parts.multiOutputs[1].ConnectToValid(held.enter);
            var shut = Ask(g, Global(g, "_QWHunt", -200, 1700), false, 0.5f, 0, 1500);
            held.ifTrue.ConnectToValid(shut.enter);
            shut.ifTrue.ConnectToValid(Tell(g, "read", Kept(g, "chest", 100, 1700), 300, 1500).enter);

            // ---- far below it is held fast, elsewhere it is free: on every device, whoever may have it next
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);
            var fits = new Steps(g, parts.multiOutputs[2], -100);
            var isOut = M("InverseLerp", -500, 6300, -21f, -20f, Lies(g, "y", -700, 6300));
            var (turns, _) = Fork(fits, M("Abs", 100, 6300, Less(g, isOut, KeptAs(g, "free", -300, 6500), -100, 6300)), true, 0.5f, 6000);
            var (loosens, binds) = Fork(turns, KeptAs(g, "free", turns.x, 6300), false, 0.5f, 6000);
            Puts(loosens, typeof(Rigidbody), "constraints", RigidbodyConstraints.None, 6000);
            Holds(loosens, "free", 1, 6000);
            Puts(binds, typeof(Rigidbody), "constraints", RigidbodyConstraints.FreezeAll, 6800);
            Puts(binds, typeof(Rigidbody), "useGravity", false, 6800);
            Holds(binds, "free", 0, 6800);

            // ---- the first player here lets it drift by, by luck and by the clock, and takes it away again when nobody saw it
            const float luck = 8500;
            var (first, _) = Fork(new Steps(g, parts.multiOutputs[3], -100), Global(g, "_QWRank", 0, luck + 300), false, 1.5f, luck);
            var (mayMove, _) = Fork(first, M("Abs", first.x + 200, luck + 300, Sum(g, Global(g, "_QWHunt", first.x - 100, luck + 300), 1, -1, first.x + 50, luck + 300)), true, 0.6f, luck); // not while the map is out
            mayMove.x += 1200;
            var spells = Times(g, Global(g, "_QWClock", mayMove.x - 1300, luck + 300), null, 1 / BottleEvery, mayMove.x - 1100, luck + 300);
            var spell = M("Floor", mayMove.x - 950, luck + 300, spells);
            var chance = M("Repeat", mayMove.x - 350, luck + 300, Times(g, M("Sin", mayMove.x - 600, luck + 300, Plus(g, Times(g, spell, null, 12.9898f, mayMove.x - 850, luck + 300), Times(g, Global(g, "_QWHuntNo", mayMove.x - 1000, luck + 500), null, 4.1414f, mayMove.x - 850, luck + 500), mayMove.x - 720, luck + 300)), null, 4375.85f, mayMove.x - 480, luck + 300), 1f);
            var into = Times(g, Less(g, spells, spell, mayMove.x - 700, luck + 800), null, BottleEvery, mayMove.x - 550, luck + 800);
            Holds(mayMove, "wanted", M("Min", mayMove.x - 50, luck + 300, M("Min", mayMove.x - 150, luck + 300, M("Max", mayMove.x - 200, luck + 200, Global(g, "_QWPearls", mayMove.x - 450, luck + 200), M("InverseLerp", mayMove.x - 250, luck + 300, BottleLuck, BottleLuck - 0.001f, chance)), M("InverseLerp", mayMove.x - 250, luck + 600, 0.5f, 0.4f, Global(g, "_QWHunt", mayMove.x - 450, luck + 600))),
                M("Min", mayMove.x - 150, luck + 800, M("InverseLerp", mayMove.x - 250, luck + 800, 20f, 20.1f, into), M("InverseLerp", mayMove.x - 250, luck + 1000, 20 + BottleStays, 19.9f + BottleStays, into))), luck);
            var (differs, _) = Fork(mayMove, M("Abs", mayMove.x + 300, luck + 300, Less(g, KeptAs(g, "wanted", mayMove.x, luck + 300), isOut, mayMove.x + 150, luck + 300)), true, 0.5f, luck);
            var (rested, _) = Fork(differs, Less(g, Clock(g, differs.x, luck + 300), KeptAs(g, "moved at", differs.x, luck + 400), differs.x + 150, luck + 300), true, 3, luck);
            var hand = AskWhether(g, Add(g, new HolderId(), rested.x - 200, luck + 200).isHeld, rested.x, luck);
            rested.last.ConnectToValid(hand.enter);
            var goes = new Steps(g, hand.ifFalse, rested.x + 300);
            Holds(goes, "moved at", Clock(g, goes.x - 200, luck + 200), luck);
            var (drifts, leaves) = Fork(goes, KeptAs(g, "wanted", goes.x, luck + 300), true, 0.5f, luck);
            drifts.last.ConnectToValid(Tell(g, "ashore", null, drifts.x, luck).enter);
            leaves.last.ConnectToValid(Tell(g, "away", null, leaves.x, luck + 500).enter);
            var off = Add(g, new CustomEvent { coroutine = true }, -1000, 11000);
            off.name.SetDefaultValue("away");
            var w = new Steps(g, off.trigger, -600);
            var claims = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), w.x, 11000);
            w.Next(claims.enter, claims.exit);
            w.Wait(0.5f);
            Puts(w, typeof(Rigidbody), "constraints", RigidbodyConstraints.FreezeAll, 11000);
            Puts(w, typeof(Rigidbody), "position", Kept(g, "home", w.x - 200, 11200), 11000);

            var comes = Add(g, new CustomEvent { coroutine = true }, -1000, 3000);
            comes.name.SetDefaultValue("ashore");
            var c = new Steps(g, comes.trigger, -600);
            var ours = Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", Type.EmptyTypes)), c.x, 3000);
            c.Next(ours.enter, ours.exit);
            c.Wait(0.5f);
            c.x += 900;
            var item = Add(g, new GetListItem(), c.x - 200, 3300);
            Kept(g, "shores", c.x - 400, 3200).ConnectToValid(item.list);
            var many = Add(g, new CountItems(), c.x - 900, 3500);
            Kept(g, "shores", c.x - 1100, 3500).ConnectToValid(many.collection);
            Do(g, typeof(Mathf), "FloorToInt", c.x - 350, 3450, Do(g, typeof(UnityEngine.Random), "Range", c.x - 500, 3450, 0f, Sum(g, many.count, 1, -0.01f, c.x - 700, 3500))).ConnectToValid(item.index);
            var put = Add(g, new SetMember(new Member(typeof(Rigidbody), "position")), c.x, 3000);
            item.item.ConnectToValid(put.input);
            c.Next(put.assign, put.assigned);
            return SaveGraph("Message bottle", g);
        }
    }
}
