using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// What players do to the beach: their bodies and hands push the water, five tools work sand and water.
    /// Nothing is sent for the tools but their place, which Altspace shares already: how a tool is held decides what it does.
    /// </summary>
    public static partial class WorldSetup
    {
        // The same numbers as in Shaders/World/Touch.hlsl.
        static readonly Vector2 DigCentre = new(-2.5f, 1.5f);
        const float DigSide = 20.25f;
        const int Bodies = 15; // and one place more for the player on this device

        // ---------------------------------------------------------------- mesh

        /// <summary>One grid over the whole square, so no seams: 12 cm where the sand can be dug, 28 cm beside it, wider and wider towards the edges.</summary>
        static void BeachPatches(Transform root, Material material)
        {
            foreach (string old in AssetDatabase.FindAssets("Beach t:Mesh", new[] { Folder + "/Meshes" })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(old));
            var across = Blocks(DigCentre.x, 0.8f, 0.8f); // crests run along x, so it needs few points
            var along = Blocks(DigCentre.y, 0.4f, 0.8f); // the surf comes from -z
            var fine = new GameObject("Fine").transform;
            fine.SetParent(root, false);
            // The neighbours onto which each point moves far from the eyes, see Wider in QuestBeach.hlsl. Crests run along x: along z the points stay closer.
            Dictionary<float, Vector4> Ups(List<float[]> blocks, float widest)
            {
                var at = blocks.SelectMany(b => b).Distinct().OrderBy(a => a).ToArray();
                var ups = new Dictionary<float, Vector4>();
                for (int i = 0; i < at.Length; i++)
                {
                    float step = i + 1 < at.Length ? at[i + 1] - at[i] : at[i] - at[i - 1];
                    var up = new Vector4(at[i], at[i], at[i], step);
                    for (int k = 0; k < 3; k++)
                    {
                        int to = i == at.Length - 1 ? i : i & ~((2 << k) - 1); // the rim stays
                        up[k] = step * (2 << k) <= widest ? at[to] : k > 0 ? up[k - 1] : at[i];
                    }
                    ups[at[i]] = up;
                }
                return ups;
            }
            Dictionary<float, Vector4> upX = Ups(across, 1.7f), upZ = Ups(along, 0.85f);
            Mesh Told(Mesh mesh)
            {
                mesh.SetUVs(0, mesh.vertices.Select(v => upX[v.x]).ToList());
                mesh.SetUVs(1, mesh.vertices.Select(v => upZ[v.z]).ToList());
                return mesh;
            }
            for (int j = 0; j < along.Count; j++)
                for (int i = 0; i < across.Count; i++)
                    Draw(fine, $"Beach {i} {j}", Put(Told(Grid2(across[i], along[j])), $"{Folder}/Meshes/Beach {i} {j}.asset"), material);
            Draw(root, "Fine patch", Put(FinePatch(), $"{Folder}/Meshes/Beach fine patch.asset"), material).gameObject.SetActive(false); // Details() as well
            // Its apron, see the vertex part of QuestBeach.hlsl: the same points as the rim, and a metre below them.
            var hangs = new List<Vector3>();
            var sides = new List<int>();
            const float edge = WaterSim.Domain / 2;
            void Side(IEnumerable<Vector3> points)
            {
                int first = hangs.Count;
                foreach (var p in points) { hangs.Add(p); hangs.Add(p + Vector3.down); }
                for (int i = first; i + 3 < hangs.Count; i += 2) sides.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
            }
            foreach (float side in new[] { -edge, edge })
            {
                Side(across.SelectMany(a => a).Distinct().Select(a => new Vector3(a, 0, side)));
                Side(along.SelectMany(a => a).Distinct().Select(a => new Vector3(side, 0, a)));
            }
            Draw(root, "Beach apron", Put(Told(new Mesh { vertices = hangs.ToArray(), triangles = sides.ToArray(), bounds = new Bounds(Vector3.zero, new Vector3(2 * edge, 8, 2 * edge)) }), $"{Folder}/Meshes/Beach apron.asset"), material);
        }

        /// <summary>
        /// 6 m square with a point every 6 cm, twice as fine as the beach, which the shader lays around the player in place of the beach's own
        /// points. Its rim has only the points that the beach has there. y = 1 tells the shader.
        /// </summary>
        static Mesh FinePatch()
        {
            const int quads = 96, n = quads + 1; // also PATCH_HALF in QuestBeach.hlsl
            var vertices = new Vector3[n * n];
            for (int i = 0; i < vertices.Length; i++) vertices[i] = new Vector3((i % n - quads / 2) * 0.0625f, 1, (i / n - quads / 2) * 0.0625f);
            int At(int x, int z)
            {
                if (z is 0 or quads) x &= ~1;
                if (x is 0 or quads) z &= ~1;
                // The long side of the triangle that the beach keeps in two corners has no point in its middle either.
                if (x == 1 && z == 1) (x, z) = (0, 2);
                if (x == quads - 1 && z == quads - 1) (x, z) = (quads - 2, quads);
                return z * n + x;
            }
            var indices = new List<int>();
            void Add(int a, int b, int c) { if (a != b && b != c && a != c) indices.AddRange(new[] { a, b, c }); }
            for (int z = 0; z < quads; z++)
                for (int x = 0; x < quads; x++)
                {
                    // In two corners the beach keeps a triangle: it has no point inside the square to hide it by.
                    int low = x + z, high = 2 * quads - 2 - x - z;
                    if (low > 1 && high > 0) Add(At(x, z), At(x, z + 1), At(x + 1, z));
                    if (low > 0 && high > 1) Add(At(x + 1, z), At(x, z + 1), At(x + 1, z + 1));
                }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt16, vertices = vertices };
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(new Vector3(DigCentre.x, 0, DigCentre.y), new Vector3(DigSide, 8, DigSide));
            return mesh;
        }

        static List<float[]> Blocks(float centre, float widestLow, float widestHigh)
        {
            const float half = WaterSim.Domain / 2, dig = DigSide / 2;
            float[] Outward(float length, float widest)
            {
                var at = new List<float> { 0 };
                for (float step = 0.28f; at[^1] < length; step = Mathf.Min(step * 1.03f, widest)) at.Add(at[^1] + step);
                return at.Select(a => a * length / at[^1]).ToArray();
            }
            float[] Even(float from, float to)
            {
                int n = Mathf.CeilToInt((to - from) / 0.125f);
                return Enumerable.Range(0, n + 1).Select(i => from + i * 0.125f).ToArray(); // exact, see FinePatch
            }
            return new List<float[]>
            {
                Outward(centre - dig + half, widestLow).Select(a => centre - dig - a).Reverse().ToArray(),
                Even(centre - dig, centre),
                Even(centre, centre + dig),
                Outward(half - centre - dig, widestHigh).Select(a => centre + dig + a).ToArray(),
            };
        }

        static Mesh Grid2(float[] xs, float[] zs)
        {
            var vertices = zs.SelectMany(z => xs.Select(x => new Vector3(x, 0, z))).ToArray();
            var indices = new List<int>();
            // From the island outwards: so the nearer wave is drawn first, and hides the next.
            int[] Outwards(float[] at, float from) => Enumerable.Range(0, at.Length - 1).OrderBy(i => Mathf.Abs((at[i] + at[i + 1]) / 2 - from)).ToArray();
            foreach (int z in Outwards(zs, DigCentre.y))
                foreach (int x in Outwards(xs, DigCentre.x))
                {
                    int a = z * xs.Length + x, n = xs.Length;
                    indices.AddRange(new[] { a, a + n, a + 1, a + 1, a + n, a + n + 1 });
                }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt16, vertices = vertices };
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            var size = new Vector3(xs[^1] - xs[0], 8, zs[^1] - zs[0]);
            mesh.bounds = new Bounds(new Vector3(xs[0] + size.x / 2, 0, zs[0] + size.z / 2), size);
            return mesh;
        }

        // ---------------------------------------------------------------- graphs

        static ScriptGraphAsset SaveGraph(string name, FlowGraph graph)
        {
            Trim(name, graph);
            string path = $"{Folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ScriptGraphAsset>(path);
            if (!asset) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<ScriptGraphAsset>(), path);
            asset.graph = graph;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static T Add<T>(FlowGraph graph, T unit, float x, float y) where T : Unit
        {
            unit.position = new Vector2(x, y);
            graph.units.Add(unit);
            return unit;
        }

        static InvokeMember SetGlobal(FlowGraph graph, string member, System.Type type, float x, float y) =>
            Add(graph, new InvokeMember(new Member(typeof(Shader), member, new[] { typeof(string), type })), x, y);

        /// <summary>Every frame: where each player's head is, for up to 15 players, as _QWBody0 to _QWBody14. Empty places are zero.</summary>
        static ScriptGraphAsset PlayersGraph()
        {
            var g = new FlowGraph { title = "Players push the water", summary = "Tells the water where every player stands." };
            var update = Add(g, new Update(), -900, 0);
            var users = Add(g, new GetUsers(), -900, 160);
            var keep = Add(g, new SetVariable { kind = VariableKind.Flow }, -660, 0);
            keep.name.SetDefaultValue("users");
            var list = Add(g, new GetVariable { kind = VariableKind.Flow }, -420, 320);
            list.name.SetDefaultValue("users");
            var loop = Add(g, new For(), -420, 0);
            loop.firstIndex.SetDefaultValue(0);
            // As many as there are, or were a moment ago: those who went are cleared once.
            Do(g, typeof(Mathf), "Max", -560, 500, CountOf(g, -900, 500), KeptAs(g, "were", -760, 600)).ConnectToValid(loop.lastIndex);
            loop.step.SetDefaultValue(1);
            var count = Add(g, new CountItems(), -180, 260);
            var less = Add(g, new Less { numeric = true }, 20, 160);
            var here = Add(g, new If(), 220, 0);
            var name = Add(g, new InvokeMember(new Member(typeof(string), "Concat", new[] { typeof(object), typeof(object) })), 220, 420);
            var prefix = Add(g, new Literal(typeof(string), "_QWBody"), 0, 420);
            var user = Add(g, new GetListItem(), 20, 560);
            var id = Add(g, new GetMember(new Member(typeof(BSUser), "id")), 220, 560);
            var place = Add(g, new GetUserState(), 420, 560);
            var set = SetGlobal(g, "SetGlobalVector", typeof(Vector4), 680, -60);
            var clear = SetGlobal(g, "SetGlobalVector", typeof(Vector4), 680, 160);

            update.trigger.ConnectToValid(keep.assign);
            users.info.ConnectToValid(keep.input);
            keep.assigned.ConnectToValid(loop.enter);
            loop.body.ConnectToValid(here.enter);
            list.value.ConnectToValid(count.collection);
            loop.currentIndex.ConnectToValid(less.a);
            count.count.ConnectToValid(less.b);
            less.comparison.ConnectToValid(here.condition);
            prefix.output.ConnectToValid(name.inputParameters[0]);
            loop.currentIndex.ConnectToValid(name.inputParameters[1]);
            list.value.ConnectToValid(user.list);
            loop.currentIndex.ConnectToValid(user.index);
            user.item.ConnectToValid(id.target);
            id.value.ConnectToValid(place.idOrName);
            // Asked for once, not for each of its numbers.
            var once = Add(g, new Unity.VisualScripting.Cache(), 440, -60);
            place.userPosition.ConnectToValid(once.input);
            here.ifTrue.ConnectToValid(once.enter);
            once.exit.ConnectToValid(set.enter);
            here.ifFalse.ConnectToValid(clear.enter);
            var were = Keep(g, "were", Sum(g, CountOf(g, -200, 900), 1, 0, 0, 900), 0, 760);
            loop.exit.ConnectToValid(were.assign);
            name.result.ConnectToValid(set.inputParameters[0]);
            name.result.ConnectToValid(clear.inputParameters[0]);
            // Put together from numbers: in the app a Vector3 wired straight into a Vector4 may not arrive.
            var four = Add(g, new InvokeMember(new Member(typeof(Vector4), ".ctor", new[] { typeof(float), typeof(float), typeof(float), typeof(float) })), 900, 420);
            int n = 0;
            foreach (string axis in new[] { "x", "y", "z" })
            {
                var number = Add(g, new GetMember(new Member(typeof(Vector3), axis)), 660, 420 + 110 * n);
                once.output.ConnectToValid(number.target);
                number.value.ConnectToValid(four.inputParameters[n++]);
            }
            four.valueInputs[four.inputParameters[3].key].SetDefaultValue(0f);
            four.result.ConnectToValid(set.inputParameters[1]);
            clear.valueInputs[clear.inputParameters[1].key].SetDefaultValue(Vector4.zero);
            return SaveGraph("Players", g);
        }
        /// <summary>How many the list of users has that this flow keeps, no more than there are places for.</summary>
        static ValueOutput CountOf(FlowGraph g, float x, float y)
        {
            var list = Add(g, new GetVariable { kind = VariableKind.Flow }, x, y);
            list.name.SetDefaultValue("users");
            var count = Add(g, new CountItems(), x + 100, y);
            list.value.ConnectToValid(count.collection);
            return Do(g, typeof(Mathf), "Min", x + 200, y, Sum(g, count.count, 1, 0, x + 150, y), (float)Bodies);
        }

        /// <summary>
        /// Every frame, as plain numbers: X, Y, Z of a place, U, the height of its up, and F, of its forward. One graph for each thing, with its
        /// names written in, so nothing has to be looked up or converted in the app.
        /// </summary>
        static ScriptGraphAsset TouchGraph(string name, bool player, bool face)
        {
            var g = new FlowGraph { title = "Touch " + name, summary = "Tells the beach where this is and which way it points." };
            var update = Add(g, new Update(), -300, 0);
            ValueOutput place;
            if (player) place = Add(g, new GetLocalUserState(), -300, 220).userPosition;
            else place = Add(g, new GetMember(new Member(typeof(Transform), "position")), -300, 220).value;
            // Hands and heads always move; a tool that lies there does not.
            var last = player || name.StartsWith("_QWHand") ? update.trigger : Moved(g, update.trigger, -200, -300);
            int n = 0;
            foreach (var (letter, axis) in new[] { ("X", "x"), ("Y", "y"), ("Z", "z"), ("U", "y"), ("F", "y") })
            {
                if (letter == "U" && player || letter == "F" && !face) break;
                var from = letter is "U" or "F" ? Add(g, new GetMember(new Member(typeof(Transform), letter == "U" ? "up" : "forward")), 300 * n - 200, 420).value : place;
                var number = Add(g, new GetMember(new Member(typeof(Vector3), axis)), 300 * n, 220);
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), 300 * n, 0);
                from.ConnectToValid(number.target);
                number.value.ConnectToValid(set.inputParameters[1]);
                set.valueInputs[set.inputParameters[0].key].SetDefaultValue(name + letter);
                last.ConnectToValid(set.enter);
                last = set.exit;
                n++;
            }
            return SaveGraph("Touch" + name, g);
        }

        /// <summary>Once: lets the sand see which parts are wet. As a material texture it would close a circle of updates.</summary>
        static ScriptGraphAsset WetGraph(Texture foam, Texture water)
        {
            var g = new FlowGraph { title = "Wet sand", summary = "Gives the sand the map of what the waves wet, the water wand the water, and the view how high it stands." };
            var last = Add(g, new Start(), -300, 0).trigger;
            foreach (var (name, texture, x) in new[] { ("_QWWet", foam, 0f), ("_QWWater", water, 300f), ("_QWView", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/FarSwell.asset"), 600f) })
            {
                var map = Add(g, new Literal(typeof(Texture), texture), x - 300, 140);
                var set = SetGlobal(g, "SetGlobalTexture", typeof(Texture), x, 0);
                Give(set, 0, name);
                map.output.ConnectToValid(set.inputParameters[1]);
                last.ConnectToValid(set.enter);
                last = set.exit;
            }
            return SaveGraph("WetSand", g);
        }

        const int HandsOf = 4; // players whose hands the others see working the sand: half of OTHERS in Touch.hlsl

        /// <summary>
        /// Each second: the how-manieth of all players this one is, by their ids, as _QWRank from 1 on. Everyone comes to the same order
        /// without a word, so each can have a tentacle and shared hands of their own.
        /// </summary>
        static ScriptGraphAsset RankGraph()
        {
            var g = new FlowGraph { title = "Place of this player", summary = "Which of the players this one is, in an order all agree on." };
            var users = Add(g, new GetUsers(), -600, 300);
            var all = Keep(g, "users", users.info, -600, 0);
            Every(g, 1, -1200, 0).ConnectToValid(all.assign);
            ControlOutput Each(ControlOutput last, float x, System.Func<ControlOutput, ValueOutput, float, object> act)
            {
                var loop = Add(g, new For(), x, 0);
                loop.firstIndex.SetDefaultValue(0);
                loop.step.SetDefaultValue(1);
                var count = Add(g, new CountItems(), x - 150, 250);
                Kept(g, "users", x - 350, 250).ConnectToValid(count.collection);
                count.count.ConnectToValid(loop.lastIndex);
                last.ConnectToValid(loop.enter);
                var item = Add(g, new GetListItem(), x + 150, 400);
                Kept(g, "users", x - 50, 400).ConnectToValid(item.list);
                loop.currentIndex.ConnectToValid(item.index);
                act(loop.body, item.item, x + 350);
                return loop.exit;
            }
            ValueOutput Its(ValueOutput user, string what, float x, float y) => Of(g, typeof(BSUser), what, x, y, user);
            var after = Each(all.assigned, -200, (body, user, x) =>
            {
                var local = AskWhether(g, Its(user, "isLocal", x, 300), x + 200, -200);
                body.ConnectToValid(local.enter);
                var own = Keep(g, "own", Its(user, "id", x + 200, 300), x + 450, -200);
                local.ifTrue.ConnectToValid(own.assign);
                return null;
            });
            var first = Keep(g, "rank", Add(g, new Literal(typeof(float), 1f), 900, 200).output, 1000, 0);
            after.ConnectToValid(first.assign);
            var done = Each(first.assigned, 1400, (body, user, x) =>
            {
                var order = Add(g, new InvokeMember(new Member(typeof(string), "CompareOrdinal", new[] { typeof(string), typeof(string) })), x + 150, -200);
                Its(user, "id", x, 300).ConnectToValid(order.inputParameters[0]);
                Kept(g, "own", x, 450).ConnectToValid(order.inputParameters[1]);
                body.ConnectToValid(order.enter);
                var before = Ask(g, Do(g, typeof(Mathf), "Sign", x + 300, 300, Add1(g, order.result, x + 250, 450)), false, 0f, x + 450, -200);
                order.exit.ConnectToValid(before.enter);
                var more = Keep(g, "rank", Sum(g, KeptAs(g, "rank", x + 450, 450), 1, 1, x + 550, 300), x + 750, -200);
                before.ifTrue.ConnectToValid(more.assign);
                return null;
            });
            var tell = SetGlobal(g, "SetGlobalFloat", typeof(float), 2900, 0);
            Give(tell, 0, "_QWRank");
            KeptAs(g, "rank", 2700, 200).ConnectToValid(tell.inputParameters[1]);
            done.ConnectToValid(tell.enter);
            var crowd = SetGlobal(g, "SetGlobalFloat", typeof(float), 3200, 0);
            Give(crowd, 0, "_QWCrowd");
            var many = Add(g, new CountItems(), 3000, 300);
            Kept(g, "users", 2850, 300).ConnectToValid(many.collection);
            Sum(g, many.count, 1, 0, 3100, 300).ConnectToValid(crowd.inputParameters[1]);
            tell.exit.ConnectToValid(crowd.enter);
            return SaveGraph("Place of this player", g);
        }
        /// <summary>A whole number as a number with a fraction, half a step up, so that 0 does not count as below.</summary>
        static ValueOutput Add1(FlowGraph g, ValueOutput whole, float x, float y)
        {
            var sum = Add(g, new ScalarSum(), x, y);
            whole.ConnectToValid(sum.multiInputs[0]);
            sum.multiInputs[1].SetDefaultValue(0.5f);
            return sum.sum;
        }

        /// <summary>One shared hand: the player it belongs to moves it along with theirs, for all others it tells the beach where it is.</summary>
        static ScriptGraphAsset HandGraph(int i)
        {
            var g = new FlowGraph { title = $"Shared hand {i + 1}", summary = "Lets the others see this player's hand work the sand." };
            ValueOutput Owns(float x, float y) => Do0(g, typeof(BSSyncedObject), "_DoIOwn", x, y);
            void Tell(Steps s, string letter, ValueOutput value, float plain)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, $"_QWOther{i}{letter}");
                if (value != null) value.ConnectToValid(set.inputParameters[1]); else Give(set, 1, plain);
                s.Next(set.enter, set.exit);
            }
            SetMember Put(float x, float y, ValueOutput at)
            {
                var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), x, y);
                if (at != null) at.ConnectToValid(put.input); else put.valueInputs[put.input.key].SetDefaultValue(new Vector3(0, -100, 0));
                return put;
            }
            var mine = Ask(g, Do(g, typeof(Mathf), "Abs", -700, 300, Sum(g, Global(g, "_QWRank", -1000, 300), 1, -(i / 2 + 1), -850, 300)), false, 0.5f, -400, 0);
            // While there are not that many players nobody sees it.
            Lazy(g, "awake", Add(g, new Update(), -1700, 0).trigger, 1, Beyond(g, Global(g, "_QWCrowd", -1900, 300), Mathf.Max(1, i / 2) + 0.5f, -1700, 300), -1500, 0).ConnectToValid(mine.enter);

            var own = AskWhether(g, Owns(-300, -300), -100, -400);
            mine.ifTrue.ConnectToValid(own.enter);
            var follow = Put(200, -500, Of(g, typeof(Transform), "position", 0, -350, Kept(g, "hand", -200, -600)));
            own.ifTrue.ConnectToValid(follow.assign);
            var quiet = new Steps(g, follow.assigned, 500);
            Tell(quiet, "Y", null, -100);
            var due = Ask(g, Of(g, typeof(Time), "time", 0, 0), true, KeptAs(g, "next claim", 0, 100), 200, -200);
            own.ifFalse.ConnectToValid(due.enter);
            var later = Keep(g, "next claim", Sum(g, Of(g, typeof(Time), "time", 300, 0), 1, 1, 400, 0), 500, -200);
            due.ifTrue.ConnectToValid(later.assign);
            later.assigned.ConnectToValid(Add(g, new InvokeMember(new Member(typeof(BSSyncedObject), "_TakeOwnership", System.Type.EmptyTypes)), 800, -200).enter);

            // Left over from somebody who went: out of the way.
            var left = AskWhether(g, Owns(-300, 900), -100, 400);
            mine.ifFalse.ConnectToValid(left.enter);
            var away = Put(200, 300, null);
            left.ifTrue.ConnectToValid(away.assign);
            var s = new Steps(g, left.ifFalse, 500);
            away.assigned.ConnectToValid(Tells(g, $"_QWOther{i}Y", -100, 500, 300).enter);
            foreach (var axis in new[] { "x", "y", "z" }) Tell(s, axis.ToUpper(), Of(g, typeof(Vector3), axis, s.x - 100, 900, Of(g, typeof(Transform), "position", s.x - 300, 900)), 0);
            Tell(s, "U", null, 1);
            return SaveGraph($"Shared hand {i + 1}", g);
        }
        static InvokeMember Tells(FlowGraph g, string name, float value, float x, float y)
        {
            var set = SetGlobal(g, "SetGlobalFloat", typeof(float), x, y);
            Give(set, 0, name);
            Give(set, 1, value);
            return set;
        }
        static ValueOutput Do0(FlowGraph g, System.Type type, string name, float x, float y) => Add(g, new InvokeMember(new Member(type, name, System.Type.EmptyTypes)), x, y).result;

        static void Run(GameObject o, ScriptGraphAsset graph) => o.AddComponent<ScriptMachine>().nest.SwitchToMacro(graph);

        static void Touches(GameObject o, string name, bool player = false, bool face = false) => Run(o, TouchGraph(name, player, face));

        // ---------------------------------------------------------------- scene

        static void AddTouch(Texture foam)
        {
            var players = new GameObject("Players push the water");
            Run(players, PlayersGraph());
            Vars(players).Set("were", 0f);
            Run(new GameObject("Wet sand"), WetGraph(foam, AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Water.asset")));
            AssetDatabase.DeleteAsset(Folder + "/Touching.asset");
            Touches(new GameObject("This player pushes the water"), "_QWMe", true);
            Run(new GameObject("Place of this player"), RankGraph());
            for (int i = 0; i < 2; i++)
            {
                // Rests far below until it is on the hand.
                var hand = new GameObject(i == 0 ? "Left hand" : "Right hand");
                hand.transform.position = new Vector3(0, -100 - i, 0);
                var attached = hand.AddComponent<BSAttachedObject>();
                int bone = (int)(i == 0 ? AvatarBoneName.LEFTARM_HAND : AvatarBoneName.RIGHTARM_HAND);
                Set(attached, "avatarAttachmentPoint", p => p.intValue = bone);
                Set(attached, "attachmentType", p => p.intValue = (int)AttachmentType.NonPhysics);
                Set(attached, "uid", p => p.stringValue = "me");
                Set(attached, "autoAttach", p => p.boolValue = true);
                Touches(hand, "_QWHand" + i);
            }
            // Other players' hands. Altspace tells a world only where their heads are, so each player moves two shared things along with theirs.
            for (int i = 0; i < 2 * HandsOf; i++)
            {
                var other = new GameObject($"Shared hand {i + 1}");
                other.transform.position = new Vector3(0, -100, 0);
                var sync = other.AddComponent<BSSyncedObject>();
                foreach (string off in new[] { "takeOwnershipOnProximity", "takeOwnershipOnCollision", "takeOwnershipOnGrab", "syncRotation" }) Set(sync, off, p => p.boolValue = false);
                Set(sync, "resetAfterSeconds", p => p.floatValue = 0);
                Run(other, HandGraph(i));
                var kept = other.GetComponent<Variables>().declarations;
                kept.Set("hand", GameObject.Find(i % 2 == 0 ? "Left hand" : "Right hand").transform);
                kept.Set("next claim", 0f);
            }
            SeaBoard();
            ToolBoard();
            Tentacle();
            PalmsAndBar();
            BarRoof();
            Ukulele(ColliderBake.ReadSand());
            Voyage();
            Planes();
            Volleyball();
            Weather();
            Sounds();
            WeatherSounds();
            Treasure();
            Pushes();
            Tsunami(GameObject.Find("Sea board").transform); // it takes along all that is loose
            Party();
            Reef(); // last: under water, all that is there by now is not drawn
        }

        static void Shape(Transform parent, string name, Mesh mesh, Vector3 position, Material material)
        {
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(parent, false);
            o.transform.localPosition = position;
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Half a ball, one unit across its middle; the shader gives it its size.</summary>
        static Mesh Mound()
        {
            const int round = 16, rings = 5;
            var v = new List<Vector3> { Vector3.forward };
            var t = new List<int>();
            for (int j = 1; j <= rings; j++)
                for (int i = 0; i < round; i++)
                {
                    float a = 2 * Mathf.PI * i / round, b = 0.5f * Mathf.PI * j / rings;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(b)));
                }
            for (int i = 0; i < round; i++)
            {
                int n = (i + 1) % round;
                t.AddRange(new[] { 0, 1 + i, 1 + n });
                for (int j = 0; j < rings - 1; j++)
                {
                    int a = 1 + j * round;
                    t.AddRange(new[] { a + i, a + round + i, a + n, a + n, a + round + i, a + round + n });
                }
            }
            return new Mesh { vertices = v.ToArray(), triangles = t.ToArray(), bounds = new Bounds(Vector3.zero, Vector3.one * 0.3f) };
        }

        static Material Plain(string name, Color color, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { color = color };
            m.SetFloat("_Smoothness", smooth);
            m.SetColor("_SpecColor", Color.white * smooth * 0.5f);
            return Put(m, $"{Folder}/{name}.mat");
        }

        static Transform Tool(Transform bench, string name, Vector3 position, Quaternion rotation, float mass)
        {
            var tool = new GameObject(name);
            tool.transform.SetPositionAndRotation(bench.TransformPoint(position), bench.rotation * rotation);
            var body = tool.AddComponent<Rigidbody>();
            body.mass = mass;
            body.angularDamping = 1;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            tool.AddComponent<BSWorldObject>();
            var sync = tool.AddComponent<BSSyncedObject>();
            Set(sync, "kinematicIfNotOwned", p => p.boolValue = true);
            Set(sync, "takeOwnershipOnProximity", p => p.boolValue = false);
            Set(sync, "takeOwnershipOnCollision", p => p.boolValue = false);
            Set(sync, "resetAfterSeconds", p => p.floatValue = 120); // Lost tools come back to the bench.
            return tool.transform;
        }

        static void Grip(Transform tool, Vector3 position, Quaternion rotation, float length, float radius, BSGrabType how = BSGrabType.Cylinder)
        {
            var grip = new GameObject("Grip") { layer = 20 };
            grip.transform.SetParent(tool, false);
            grip.transform.SetLocalPositionAndRotation(position, rotation);
            var shape = grip.AddComponent<CapsuleCollider>();
            shape.height = length;
            shape.radius = radius;
            var handle = grip.AddComponent<BSGrabHandle>();
            Set(handle, "grabType", p => p.intValue = (int)how);
            Set(handle, "grabRadius", p => p.floatValue = how == BSGrabType.Point ? 0.01f : radius);
        }

        /// <summary>
        /// All that is carried is held just where the hand touches it. Only the water guns and the frost crystal still lie in the hand in one way: they have to point ahead.
        /// </summary>
        static void SoftGrips()
        {
            foreach (var body in UnityEngine.Object.FindObjectsByType<BSSyncedObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool gun = body.name.StartsWith("Pistol") || body.name.StartsWith("Soaker") || body.name.StartsWith("Frost");
                foreach (var part in body.GetComponentsInChildren<Collider>(true))
                {
                    if (part.gameObject.layer != 20 || part.isTrigger) continue;
                    var handle = part.GetComponent<BSGrabHandle>();
                    if (gun && (!handle || handle.GrabType == BSGrabType.Point)) continue;
                    if (!handle) handle = part.gameObject.AddComponent<BSGrabHandle>();
                    Set(handle, "grabType", p => p.intValue = (int)BSGrabType.Soft);
                    Set(handle, "grabRadius", p => p.floatValue = 0.01f);
                }
            }
        }

        /// <summary>A body that is held at its handle wherever it is taken: the hand closes at "hand", its grip along Y, pointing along Z.</summary>
        static void HeldBox(Transform tool, Vector3 hand, Vector3 centre, Vector3 size)
        {
            var o = new GameObject("Body") { layer = 20 };
            o.transform.SetParent(tool, false);
            o.transform.localPosition = hand;
            var box = o.AddComponent<BoxCollider>();
            box.center = centre - hand;
            box.size = size;
            var handle = o.AddComponent<BSGrabHandle>();
            Set(handle, "grabType", p => p.intValue = (int)BSGrabType.Point);
            Set(handle, "grabRadius", p => p.floatValue = 0.01f);
        }

        /// <summary>Each handle of the tool tells this graph how far it is pulled: a controller's trigger, a pinch, or the mouse button.</summary>
        static int Triggers(Transform tool, GameObject graph)
        {
            int n = 0;
            foreach (var handle in tool.GetComponentsInChildren<BSGrabHandle>())
            {
                var held = handle.gameObject.AddComponent<BSHeldEvents>();
                foreach (string side in new[] { "blockLeftTrigger", "blockRightTrigger" }) Set(held, side, p => p.boolValue = true);
                Vars(graph).Set("handle " + n++, handle.gameObject);
            }
            foreach (string name in new[] { "left", "right", "mine" }) Vars(graph).Set(name, 0f);
            return n;
        }

        /// <summary>In each frame "mine" becomes 1 while the hand that holds the tool pulls the trigger, else 0. Returns where the graph goes on.</summary>
        static List<ControlOutput> Pulled(FlowGraph g, int handles, ControlOutput frame, ref float at)
        {
            for (int n = 0; n < handles; n++)
            {
                var pull = Add(g, new OnTrigger(), -900, -900 - 500 * n);
                Kept(g, "handle " + n, -1100, -900 - 500 * n).ConnectToValid(pull.banterHeldEvents);
                var isLeft = AskWhether(g, pull.isLeft, -500, -900 - 500 * n);
                pull.trigger.ConnectToValid(isLeft.enter);
                isLeft.ifTrue.ConnectToValid(Keep(g, "left", pull.input, -200, -1000 - 500 * n).assign);
                isLeft.ifFalse.ConnectToValid(Keep(g, "right", pull.input, -200, -800 - 500 * n).assign);
            }
            var held = Add(g, new IsHeldByMe(), at - 500, 300);
            var none = Keep(g, "mine", Plain(g, 0, at - 500, 150), at - 300, 0);
            frame.ConnectToValid(none.assign);
            var last = new List<ControlOutput> { none.assigned };
            foreach (var (name, hand) in new[] { ("left", held.left), ("right", held.right) })
            {
                var holds = AskWhether(g, hand, at, 0);
                foreach (var l in last) l.ConnectToValid(holds.enter);
                var free = Keep(g, name, Plain(g, 0, at + 150, -300), at + 300, -400); // let go of, it forgets how far it was pulled
                holds.ifFalse.ConnectToValid(free.assign);
                var pulls = Ask(g, KeptAs(g, name, at, 300), true, 0.3f, at + 300, 0);
                holds.ifTrue.ConnectToValid(pulls.enter);
                var yes = Keep(g, "mine", Plain(g, 1, at + 450, 200), at + 600, 0);
                pulls.ifTrue.ConnectToValid(yes.assign);
                last = new List<ControlOutput> { free.assigned, pulls.ifFalse, yes.assigned };
                at += 1000;
            }
            return last;
        }

        static void Tip(Transform tool, Vector3 position, string name, bool face = false)
        {
            var tip = new GameObject("Tip");
            tip.transform.SetParent(tool, false);
            tip.transform.localPosition = position;
            Touches(tip, name, false, face);
        }

        static void Box(Transform tool, Vector3 centre, Vector3 size)
        {
            var o = new GameObject("Body") { layer = 20 };
            o.transform.SetParent(tool, false);
            var box = o.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        static GameObject Part(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            var o = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(o.GetComponent<Collider>());
            o.transform.SetParent(parent, false);
            o.transform.SetLocalPositionAndRotation(position, rotation ?? Quaternion.identity);
            o.transform.localScale = scale;
            var r = o.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return o;
        }

        static void Label(Transform parent, string text, Vector3 position, Vector2 size, float font, Color color, TextAlignmentOptions align)
        {
            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            label.rectTransform.sizeDelta = size;
            label.text = text;
            label.fontSize = font;
            label.alignment = align;
            label.color = color;
        }
    }
}
