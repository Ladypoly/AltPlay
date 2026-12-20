using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>Things made by Art/props_generator.py: the rack with the tools, the bench and the hammock to sit on, the buttons.</summary>
    public static partial class WorldSetup
    {
        static readonly Color Ink = new(0.2f, 0.1f, 0.05f);

        /// <summary>Something from the generators, in both its versions, unlit: WorldLight.cs lights and joins it.</summary>
        static Transform Made(string file, string name, Vector3 at, float yaw)
        {
            var o = new GameObject(name).transform;
            o.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            Parts(o, file);
            return o;
        }

        static void Parts(Transform o, string file, bool same = false)
        {
            foreach (var (name, mesh) in Hut(file))
            {
                string kind = name[..^2];
                var look = kind == "Hut wood" ? Prop("Hut wood", "Hut.png", new Color(0.74f, 0.69f, 0.66f), false, 2048)
                    : kind == "Hut thatch" ? Prop("Hut thatch", "Hut.png", new Color(0.85f, 0.8f, 0.78f), false, 2048)
                    : kind == "Hut stone" ? Prop("Hut stone", "FireStone.png", Color.white, false, 512)
                    : Prop("Hut glass", null, Color.white * 1.15f);
                if (kind == "Hut thatch") look.SetFloat("_Cull", 0);
                Draw(o, name, mesh, look);
                if (same) Draw(o, kind + " 1", mesh, look); // small things look the same from afar
            }
        }

        // ---------------------------------------------------------------- tools

        static void ToolBoard()
        {
            var at = OnSand(ColliderBake.ReadSand(), -11.198f, 4.15f); // its post stands right beside the post of the sea board
            var rack = Made("ToolBoard", "Tool board", at + Quaternion.Euler(0, -75, 0) * new Vector3(0, 0, 0.2f), -75);
            const float shelf = 0.745f, high = 1.37f, low = 1.15f, lowest = 0.93f, left = -0.9f, right = -0.25f;
            Block(rack, "Shelf", new Vector3(0, shelf - 0.018f, -0.165f), new Vector3(2.55f, 0.036f, 0.35f));
            Block(rack, "Board", new Vector3(0, 1.36f, 0.035f), new Vector3(2.5f, 1.12f, 0.06f));
            foreach (float x in new[] { -1.29f, 1.29f }) Block(rack, "Post", new Vector3(x, 0.8f, 0.025f), new Vector3(0.13f, 2.6f, 0.13f));
            foreach (float y in new[] { high, low, lowest })
                foreach (float x in new[] { left, right })
                {
                    Block(rack, "Peg", new Vector3(x, y - 0.014f, -0.055f), new Vector3(0.03f, 0.026f, 0.12f));
                    Block(rack, "Peg end", new Vector3(x, y + 0.01f, -0.1165f), new Vector3(0.03f, 0.07f, 0.02f));
                }

            var look = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            void Look(Transform tool, string file) => Draw(tool, "Look", Toy(file), look);

            // Shafts lie along the board: a lying shovel does not dig.
            var flat = Quaternion.Euler(0, 0, 90);
            var shovel = Tool(rack, "Shovel", new Vector3(-0.57f, high + 0.0225f, -0.052f), flat, 1);
            Look(shovel, "Shovel");
            var load = MaterialAt("Load", "QuestWater/World/Load");
            load.SetTexture("_Dig", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Dig.asset"));
            UnityEditor.EditorUtility.SetDirty(load);
            Shape(shovel, "Sand on it", Put(Mound(), $"{Folder}/Meshes/Mound.asset"), new Vector3(0, -0.57f, 0), load);
            Grip(shovel, Vector3.zero, Quaternion.identity, 0.9f, 0.022f);
            Tip(shovel, new Vector3(0, -0.68f, 0), "_QWTool0", true);

            var stick = Tool(rack, "Stick", new Vector3(-0.57f, low + 0.0185f, -0.052f), flat, 0.4f);
            Look(stick, "Stick");
            Grip(stick, new Vector3(0, 0.04f, 0), Quaternion.identity, 0.92f, 0.018f); // long enough to lie on both pegs
            Tip(stick, new Vector3(0, -0.5f, 0), "_QWTool1");

            // The wand: its end and which way it points. What it does with the water is worked out in OrbStep.shader.
            var wand = Tool(rack, "Water wand", new Vector3(-0.57f, lowest + 0.0175f, -0.052f), flat, 0.4f);
            Look(wand, "Waterwand");
            Grip(wand, new Vector3(0, 0.04f, 0), Quaternion.identity, 0.8f, 0.0175f);
            Box(wand, new Vector3(0, -0.47f, 0), Vector3.one * 0.08f);
            var end = new GameObject("Tip");
            end.transform.SetParent(wand, false);
            end.transform.localPosition = new Vector3(0, -0.47f, 0);
            Run(end, PointGraph("Water wand", "_QWTool5", "up", "up", true));
            var ball = MaterialAt("Water ball", "QuestWater/World/Orb");
            ball.SetTexture("_Orb", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Orb.asset"));
            UnityEditor.EditorUtility.SetDirty(ball);
            Draw(null, "Balls of water", Put(Balls(), $"{Folder}/Meshes/Balls.asset"), ball);

            foreach (var (name, x, touch) in new[] { ("Sand pail", 0.32f, "_QWTool2"), ("Water pail", 0.7f, "_QWTool3") })
            {
                const float tall = 0.22f;
                var pail = Tool(rack, name, new Vector3(x, shelf + 0.002f, -0.165f), Quaternion.identity, 0.6f);
                Look(pail, name.Replace(" ", ""));
                Box(pail, new Vector3(0, tall / 2, 0), new Vector3(0.19f, tall, 0.19f));
                Grip(pail, new Vector3(0, 0.33f, 0), Quaternion.Euler(0, 0, 90), 0.2f, 0.018f);
                Tip(pail, new Vector3(0, tall, 0), touch);
            }

            var trowel = Tool(rack, "Wall trowel", new Vector3(1.06f, shelf + 0.012f, -0.165f), Quaternion.identity, 0.5f);
            Look(trowel, "Trowel");
            Grip(trowel, new Vector3(0, 0.07f, 0), Quaternion.Euler(90, 0, 0), 0.16f, 0.018f);
            Box(trowel, Vector3.zero, new Vector3(0.12f, 0.02f, 0.26f));
            Tip(trowel, Vector3.zero, "_QWTool4");

            void Say(string text, float x, float y, float wide) =>
                Label(rack, text, new Vector3(x, y, -0.0135f), new Vector2(wide, 0.17f), 0.46f, Ink, TextAlignmentOptions.Center);
            Say("<b>SHOVEL</b>\n<b>scoop up sand, turn it over to drop it</b>", -0.58f, 1.625f, 0.96f);
            Say("<b>STICK: draw in the sand</b>", -0.58f, 1.265f, 0.6f);
            Say("<b>WAND: lift water, flick to throw it</b>", -0.58f, 1.045f, 0.96f);
            Say("<b>PAILS</b>\n<b>tip over to pour sand or water</b>", 0.51f, 1.27f, 0.73f);
            Say("<b>TROWEL</b>\n<b>draw walls</b>", 1.06f, 1.27f, 0.31f);

            Say("<b>RAKE: draw lines</b>\n<b>CASTLE KIT: turn over, press on the sand</b>\n<b>STAFF OF MOSES: green island, hold the trigger</b>", 0.66f, 1.59f, 1.1f);
            MoreTools(rack, Look);
        }

        /// <summary>Two balls in one mesh, told apart by their first UV. The shader puts them where the water is.</summary>
        static Mesh Balls()
        {
            const int round = 32, rings = 20;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int ball = 0; ball < 2; ball++)
            {
                int first = v.Count;
                for (int j = 0; j <= rings; j++)
                    for (int i = 0; i <= round; i++)
                    {
                        float a = 2 * Mathf.PI * i / round, b = Mathf.PI * j / rings;
                        v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)));
                        uv.Add(new Vector2(ball, 0));
                        if (j == rings || i == round) continue;
                        int p = first + j * (round + 1) + i, q = p + round + 1;
                        if (j > 0) t.AddRange(new[] { p, p + 1, q });
                        if (j < rings - 1) t.AddRange(new[] { p + 1, q + 1, q });
                    }
            }
            return new Mesh { vertices = v.ToArray(), uv = uv.ToArray(), triangles = t.ToArray(), bounds = new Bounds(Vector3.zero, new Vector3(WaterSim.Domain, 40, WaterSim.Domain)) };
        }

        /// <summary>A tool's mesh. Painted and metal parts use the plain patch of the texture and shine; wood does not.</summary>
        static Mesh Toy(string file)
        {
            var mesh = Hut(file)["Hut wood 0"];
            var uv = mesh.uv;
            mesh.colors = mesh.colors.Select((c, i) => { c.a = uv[i].x > 0.96f ? 0.35f : 0.05f; return c; }).ToArray();
            return Put(mesh, $"{Folder}/Meshes/Moving {file}.asset");
        }

        // ---------------------------------------------------------------- seats

        static SeatPose Sitting(float left, float right) => new()
        {
            pelvisPosition = new Vector3(0, 0.04f, 0), pelvisRotation = Quaternion.identity,
            leftFootPosition = new Vector3(-0.12f, left, 0.44f), leftFootRotation = Quaternion.identity,
            rightFootPosition = new Vector3(0.12f, right, 0.44f), rightFootRotation = Quaternion.identity,
            leftKneeHint = new Vector3(-0.14f, 0.15f, 0.45f), rightKneeHint = new Vector3(0.14f, 0.15f, 0.45f),
        };

        /// <summary>A place to sit: click it. Its origin is the top of the cushion, +z the way the player looks.</summary>
        static BSSeat Seat(Transform on, string name, Vector3 at, float yaw, Vector3 size)
        {
            var o = new GameObject(name) { layer = 5 }; // the pointer looks at this layer only
            o.transform.SetParent(on, false);
            o.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var box = o.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            box.center = new Vector3(0, size.y / 2 - 0.08f, 0);
            var seat = o.AddComponent<BSSeat>();
            Set(seat, "useExitPosition", p => p.boolValue = true);
            o.GetComponent<BSPointerRange>().Distance = 3;
            return seat;
        }

        static void Exit(BSSeat seat, Color[] sand, Vector3 way)
        {
            var world = seat.transform.TransformPoint(way);
            world.y = ColliderBake.Height(sand, world.x, world.z) + 0.05f;
            var at = seat.transform.InverseTransformPoint(world);
            Set(seat, "exitPosition", p => p.vector3Value = at);
        }

        static Transform Bench(Color[] sand)
        {
            const float high = 0.45f;
            var bench = Made("Bench", "Bench", OnSand(sand, 3.1f, 5.6f), 10);
            Block(bench, "Seat", new Vector3(0, high - 0.03f, 0), new Vector3(1.95f, 0.06f, 0.44f));
            Block(bench, "Back", new Vector3(0, high + 0.27f, 0.29f), new Vector3(1.95f, 0.5f, 0.1f)).localRotation = Quaternion.Euler(11, 0, 0);
            foreach (float x in new[] { -0.8f, 0.8f }) Block(bench, "Legs", new Vector3(x, high / 2 - 0.1f, 0), new Vector3(0.1f, high + 0.1f, 0.44f));
            for (int i = 0; i < 3; i++)
            {
                var seat = Seat(bench, "Seat " + (i + 1), new Vector3(0.62f * (i - 1), high, 0.02f), 180, new Vector3(0.58f, 0.75f, 0.5f));
                float Down(float x)
                {
                    var p = seat.transform.TransformPoint(new Vector3(x, 0, 0.44f));
                    return ColliderBake.Height(sand, p.x, p.z) - p.y;
                }
                seat.Pose = Sitting(Down(-0.12f), Down(0.12f));
                Exit(seat, sand, new Vector3(0, 0, 0.8f));
            }
            return bench;
        }

        static Transform Hammock(Color[] sand)
        {
            const float low = 0.5f;
            var hammock = Made("Hammock", "Hammock", OnSand(sand, 5.4f, 8.8f), 60);
            foreach (float side in new[] { -1f, 1f })
                Block(hammock, "Post", new Vector3(side * 1.72f, 0.6f, 0), new Vector3(0.17f, 2.2f, 0.17f)).localRotation = Quaternion.Euler(0, 0, side * -8);
            // The cloth and its ropes swing from the two rings. A thing of its own, as the posts stand still.
            const float ring = 1.44f;
            var swing = new GameObject("Hammock cloth").transform;
            swing.SetPositionAndRotation(hammock.TransformPoint(new Vector3(0, ring, 0)), hammock.rotation);
            foreach (var r in hammock.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                var (hangs, stands) = Part2(filter.sharedMesh, v => v.Min(p => Mathf.Abs(p.x)) < 1.1f);
                var moved = Draw(swing, r.name, hangs, r.sharedMaterial);
                moved.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                filter.sharedMesh = stands;
                if (stands.vertexCount == 0) UnityEngine.Object.DestroyImmediate(r.gameObject);
            }
            var body = swing.gameObject.AddComponent<Rigidbody>();
            (body.isKinematic, body.useGravity) = (true, false);
            Block(swing, "Cloth", new Vector3(0, low + 0.02f - ring, 0), new Vector3(1.5f, 0.08f, 0.8f));
            // Lying back, feet towards the sea, knees a little up.
            var seat = Seat(swing, "Lie down", new Vector3(-0.22f, low + 0.03f - ring, 0), 90, new Vector3(0.9f, 0.6f, 2f));
            seat.Pose = new SeatPose
            {
                pelvisPosition = new Vector3(0, 0.09f, 0), pelvisRotation = Quaternion.Euler(-42, 0, 0),
                leftFootPosition = new Vector3(-0.1f, 0.22f, 0.84f), leftFootRotation = Quaternion.Euler(-52, -8, 0),
                rightFootPosition = new Vector3(0.1f, 0.22f, 0.84f), rightFootRotation = Quaternion.Euler(-52, 8, 0),
                leftKneeHint = new Vector3(-0.13f, 0.6f, 0.42f), rightKneeHint = new Vector3(0.13f, 0.6f, 0.42f),
                chestHint = new Vector3(0, 0.42f, -0.36f),
            };
            Exit(seat, sand, new Vector3(-0.95f, 0, 0.2f));
            Run(swing.gameObject, SwingGraph(hammock.eulerAngles.y));
            var kept = swing.GetComponent<Variables>().declarations;
            kept.Set("seat", seat);
            kept.Set("wide", 1f);
            return hammock;
        }

        /// <summary>Takes apart what is not connected: pieces that fit a rule, and the rest.</summary>
        static (Mesh those, Mesh rest) Part2(Mesh mesh, Func<Vector3[], bool> rule)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            var spots = new Dictionary<Vector3Int, int>();
            var spot = v.Select(p => { var k = Vector3Int.RoundToInt(p * 2000); if (!spots.TryGetValue(k, out int n)) spots[k] = n = spots.Count; return n; }).ToArray();
            var up = Enumerable.Range(0, spots.Count).ToArray();
            int Top(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
            for (int i = 0; i < t.Length; i += 3) { up[Top(spot[t[i]])] = Top(spot[t[i + 1]]); up[Top(spot[t[i]])] = Top(spot[t[i + 2]]); }
            var fits = new HashSet<int>(Enumerable.Range(0, v.Length).GroupBy(i => Top(spot[i])).Where(g => rule(g.Select(i => v[i]).ToArray())).Select(g => g.Key));
            Mesh Of2(bool which)
            {
                var keep = Enumerable.Range(0, v.Length).Where(i => fits.Contains(Top(spot[i])) == which).ToArray();
                var number = keep.Select((old, i) => (old, i)).ToDictionary(p => p.old, p => p.i);
                var (n, uv, c) = (mesh.normals, mesh.uv, mesh.colors);
                var m = new Mesh { vertices = keep.Select(i => v[i]).ToArray(), normals = keep.Select(i => n[i]).ToArray(), uv = keep.Select(i => uv[i]).ToArray(), colors = keep.Select(i => c[i]).ToArray() };
                m.triangles = t.Where((_, i) => number.ContainsKey(t[i - i % 3])).Select(i => number[i]).ToArray();
                return m;
            }
            return (Of2(true), Of2(false));
        }

        /// <summary>
        /// The hammock swings: a breath in the wind, more in a storm, most with somebody in it or a hand on it. The beat comes from the clock
        /// all players share, so they see it swing together without anything being sent.
        /// </summary>
        static ScriptGraphAsset SwingGraph(float yaw)
        {
            var g = new FlowGraph { title = "Hammock swings", summary = "Swings the cloth: by the wind, by a guest, by a hand." };
            ControlInput after = null;
            var s = new Steps(g, Add(g, new Update(), -300, 600).trigger, 0);
            ValueOutput Seat(string what, float y) => Of(g, typeof(BSSeat), what, s.x - 300, y, Kept(g, "seat", s.x - 500, y));
            // How far it goes, in degrees. "to" is where that is heading.
            void Aim(ControlOutput when, ValueOutput degrees, float y)
            {
                var to = Keep(g, "to", degrees, s.x, y);
                when.ConnectToValid(to.assign);
                to.assigned.ConnectToValid(after);
            }
            var glide = Keep(g, "wide", Do(g, typeof(Mathf), "MoveTowards", 2600, 900, KeptAs(g, "wide", 2300, 900), KeptAs(g, "to", 2300, 1000), Times(g, Of(g, typeof(Time), "deltaTime", 2200, 1100), null, 2.5f, 2400, 1100)), 2800, 600);
            after = glide.assign;
            var mine = AskWhether(g, Seat("IsOccupiedByLocalPlayer", 900), s.x, 600);
            s.Next(mine.enter, mine.ifFalse);
            ValueOutput Degrees(float d, float y) => Add(g, new Literal(typeof(float), d), s.x - 200, y).output;
            Aim(mine.ifTrue, Degrees(5, 300), 200);
            s.x += 300;
            var theirs = AskWhether(g, Seat("IsOccupiedByOther", 900), s.x, 600);
            s.Next(theirs.enter, theirs.ifFalse);
            Aim(theirs.ifTrue, Degrees(5, 300), 200);
            foreach (int hand in new[] { 0, 1 })
            {
                s.x += 500;
                ValueOutput Off(string axis, float y) => Do(g, typeof(Mathf), "Abs", s.x - 200, y, Less(g, Global(g, $"_QWHand{hand}{axis.ToUpper()}", s.x - 600, y), Of(g, typeof(Vector3), axis, s.x - 600, y + 80, Of(g, typeof(Transform), "position", s.x - 800, y + 80)), s.x - 350, y));
                var far = Plus(g, Plus(g, Off("x", 900), Off("z", 1100), s.x - 100, 900), Off("y", 1300), s.x, 900); // the cloth hangs under the place it swings from
                var near = Ask(g, far, false, 1.35f, s.x, 600);
                s.Next(near.enter, near.ifFalse);
                Aim(near.ifTrue, Degrees(10, 300), 200);
            }
            s.x += 400;
            Aim(s.last, Sum(g, Storm(g, s.x - 700, 1600), 6, 1.3f, s.x - 150, 1600), 600);

            var next = new Steps(g, glide.assigned, 3100);
            var beat = Do(g, typeof(Mathf), "Repeat", 3300, 1000, Times(g, Global(g, "_QWClock", 3000, 1000), null, 1890f / 3600, 3150, 1000), 1f); // 1.9 s, as long as ropes of this length take
            var tilt = Times(g, Do(g, typeof(Mathf), "Sin", 3600, 1000, Times(g, beat, null, 2 * Mathf.PI, 3450, 1000)), KeptAs(g, "wide", 3500, 1200), 1, 3750, 1000);
            next.x = 3900;
            var turn = Triple(g, next.x, 600);
            tilt.ConnectToValid(turn.inputParameters[0]);
            Give(turn, 1, yaw);
            Give(turn, 2, 0f);
            next.Next(turn.enter, turn.exit);
            var set = Add(g, new SetMember(new Member(typeof(Transform), "eulerAngles")), next.x, 600);
            turn.result.ConnectToValid(set.input);
            next.Next(set.assign, set.assigned);
            return SaveGraph("Hammock swings", g);
        }
    }
}
