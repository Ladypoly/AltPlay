using System;
using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Out to the other islands. A sling between two palms shoots players over the sea; the kraken does not always wake (WorldTentacle.cs), and on
    /// the open sea a shark may catch them and drag them home. And the staff that parts the sea.
    /// </summary>
    public static partial class WorldSetup
    {
        static readonly Vector2 HomeMiddle = new(-1, 6);
        static readonly (string name, Vector2 at, float size, float yaw, int seed)[] OtherIslands =
        {
            ("Palm island", new(-76, -93), 1, 0, 6), ("Shell island", new(52, -120), 0.92f, 140, 9),
        };
        // The green mountain behind the palm island: to be reached on foot from there, if the shark lets one.
        static readonly Vector2 GreatAt = new(-145, -215);
        const float SlingMost = 9; // metres it can be pulled, and no further
        // Metres a second for each metre it is pulled. All the way, the beach's ends in the sea some 15 m before the palm island; those of the islands reach home.
        static (float slingOut, float slingUp) Power(int number) => number switch { 0 => (2.8f, 2.3f), 1 => (3.25f, 2.66f), _ => (3.5f, 2.9f) };
        const string SlingWord = "beachsling", SharkWord = "beachshark", PartWord = "beachparts";

        static void Voyage()
        {
            var sand = ColliderBake.ReadSand();
            Physics.SyncTransforms();
            Sling(0, GameObject.Find("Leaning palm"), GameObject.Find("Palm by the boards"), new Vector3(-0.6f, 0, -0.8f));
            for (int i = 0; i < OtherIslands.Length; i++) Island(sand, i);
            GreatIsland(sand);
            Sharks();
            PartedSea();
            Steering();
            SoftGrips();
            Details();
        }

        // ---------------------------------------------------------------- islands

        static void Island(Color[] sand, int n)
        {
            var (name, at, size, yaw, seed) = OtherIslands[n];
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(new Vector3(at.x, 0, at.y), Quaternion.Euler(0, yaw, 0));
            var ground = Put(Hut("Shore")["Hut wood 0"], $"{Folder}/Meshes/Shore.asset");
            var look = MaterialAt("Shore", "QuestWater/World/Shore");
            look.SetTexture("_PatternTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Pattern.png"));
            EditorUtility.SetDirty(look);
            var land = Draw(root, "Sand", ground, look);
            land.localScale = Vector3.one * size;
            land.gameObject.AddComponent<MeshCollider>().sharedMesh = ground;
            Physics.SyncTransforms();
            Vector3 On(Vector3 p) => Physics.Raycast(new Vector3(p.x, 20, p.z), Vector3.down, out var hit, 40, 1) ? hit.point : new Vector3(p.x, 0, p.z);

            var home = new Vector3(HomeMiddle.x - at.x, 0, HomeMiddle.y - at.y).normalized;
            var side = Vector3.Cross(Vector3.up, home);
            var middle = root.position;
            var bark = Prop("Palm bark", "PalmBark.png", new Color(1.15f, 1.05f, 0.95f));
            var leaves = Prop("Palm leaves", "PalmLeaves.png", new Color(1.7f, 1.75f, 1.3f), false, 1024, true);
            var palms = new List<GameObject>();
            foreach (var (ahead, aside, tall, way) in new[] { (3.2f, -2.3f, 0.72f, 20f), (3.4f, 2.3f, 0.78f, 200f), (-3.5f, -6f, 0.8f, 100f) })
            {
                var palm = Palm(sand, "Palme", $"{name}, palm {palms.Count + 1}", 0, 0, tall, way, bark, leaves);
                palm.transform.position = On(middle + home * ahead + side * aside) + Vector3.down * 0.15f;
                MeshRenderer[] Level(int i) => palm.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.EndsWith(" " + i)).ToArray();
                int count = palms.Count;
                for (int i = 0; i < 2; i++)
                    foreach (var r in Level(i))
                    {
                        var f = r.GetComponent<MeshFilter>(); // the same for all palms of this kind
                        f.sharedMesh = Put(f.sharedMesh, $"{Folder}/Meshes/Island palm {r.name}.asset");
                    }
                Lods(palm, (0.28f, Level(0).Select(r => r.transform).ToArray()), (0.01f, Level(1).Select(r => r.transform).ToArray()));
                palms.Add(palm);
            }
            Physics.SyncTransforms();
            Sling(n + 1, palms[0], palms[1], home);

            // A log to sit on, looking home.
            var wood = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            var log = new GameObject(name + ", log").transform;
            log.SetPositionAndRotation(On(middle - home * 4.2f + side * 3f), Quaternion.LookRotation(-home));
            Draw(log, "Look", Put(Hut("Driftwood")["Hut wood 0"], $"{Folder}/Meshes/Island log.asset"), wood).localScale = new Vector3(1, 1.7f, 1.35f);
            Block(log, "Log", new Vector3(0, 0.15f, 0), new Vector3(2.2f, 0.42f, 0.4f));
            for (int i = 0; i < 2; i++)
            {
                var seat = Seat(log, "Seat " + (i + 1), new Vector3(i == 0 ? -0.45f : 0.35f, 0.37f, 0), 180, new Vector3(0.6f, 0.75f, 0.5f));
                seat.Pose = Sitting(-0.36f, -0.36f);
                Set(seat, "exitPosition", p => p.vector3Value = new Vector3(0, -0.3f, 0.8f));
            }

            // What grows and lies about, as one mesh.
            var dice = new System.Random(seed);
            float Any(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            Mesh Sways(string file, bool sways)
            {
                var m = Hut(file).Values.First();
                var v = m.vertices;
                m.colors = m.colors.Select((c, i) => { c.a = sways ? 0.22f * Mathf.Pow(Mathf.Clamp01(v[i].y / 0.7f), 1.5f) : 0; return c; }).ToArray();
                return m;
            }
            Mesh grass = Sways("Dunegrass", true), plant = Sways("Duneplant", true), shell = Sways("Shell", false), star = Sways("Starfish", false);
            var all = new List<CombineInstance>();
            void One(Mesh m, Vector3 p, float big) => all.Add(new CombineInstance { mesh = m, transform = root.worldToLocalMatrix * Matrix4x4.TRS(p, Quaternion.Euler(0, Any(0, 360), 0), Vector3.one * big) });
            for (int i = 0, tries = 0; i < 46 && tries < 2000; tries++)
            {
                float a = Any(0, 6.283f), r = Any(0.5f, 12);
                var off = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                float along = Vector3.Dot(off, home), across = Mathf.Abs(Vector3.Dot(off, side));
                if (along < 4 && across < 1.8f || (middle + off - log.position).magnitude < 2) continue; // the way back with the sling
                var p = On(middle + off);
                if (p.y < 0.1f) continue;
                i++;
                if (p.y < 0.55f) One(i % 5 == 0 ? star : shell, p, Any(0.9f, 1.9f));
                else One(i % 3 == 0 ? plant : grass, p, Any(0.8f, 1.5f));
            }
            var grows = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            grows.CombineMeshes(all.ToArray());
            Draw(root, "What grows here", Put(grows, $"{Folder}/Meshes/{name} plants.asset"), Prop("Plants", "Hut.png", new Color(0.95f, 0.95f, 0.95f), false, 2048)).GetComponent<MeshRenderer>().sharedMaterial.EnableKeyword("SWAY");
        }

        /// <summary>A mountain to climb, and the staff on its top. Its even way up begins where one arrives from the palm island.</summary>
        static void GreatIsland(Color[] sand)
        {
            var root = new GameObject("Green island").transform;
            root.position = new Vector3(GreatAt.x, 0, GreatAt.y);
            var look = MaterialAt("Shore", "QuestWater/World/Shore");
            var levels = Enumerable.Range(0, 2).Select(i => Draw(root, "Land " + i, Put(Hut("GreatIsland")["Hut wood " + i], $"{Folder}/Meshes/Green island {i}.asset"), look)).ToArray();
            levels[0].gameObject.AddComponent<MeshCollider>().sharedMesh = levels[0].GetComponent<MeshFilter>().sharedMesh;
            Lods(root.gameObject, (0.45f, new[] { levels[0] }), (0.001f, new[] { levels[1] }));
            Physics.SyncTransforms();
            Vector3 On(float x, float z) => Physics.Raycast(new Vector3(x, 60, z), Vector3.down, out var hit, 80, 1) ? hit.point : new Vector3(x, -2, z);

            var arrive = new Vector3(OtherIslands[0].at.x - GreatAt.x, 0, OtherIslands[0].at.y - GreatAt.y).normalized;
            var side = Vector3.Cross(Vector3.up, arrive);
            var bark = Prop("Palm bark", "PalmBark.png", new Color(1.15f, 1.05f, 0.95f));
            var leaves = Prop("Palm leaves", "PalmLeaves.png", new Color(1.7f, 1.75f, 1.3f), false, 1024, true);
            int count = 0;
            // Two by two along the way up, then along the beach.
            foreach (var (ahead, aside, tall, way) in new[] { (41f, -3.4f, 0.9f, 20f), (40.5f, 3.6f, 0.82f, 200f), (34f, -4.4f, 0.75f, 90f), (33f, 4.2f, 0.86f, 310f), (32f, 25f, 0.95f, 60f), (30f, -27f, 0.85f, 150f), (12f, -41f, 0.9f, 240f), (9f, 41f, 0.8f, 10f) })
            {
                var palm = Palm(sand, "Palme", "Green island, palm " + ++count, 0, 0, tall, way, bark, leaves);
                var at = root.position + arrive * ahead + side * aside;
                palm.transform.position = On(at.x, at.z) + Vector3.down * 0.2f;
                foreach (var r in palm.GetComponentsInChildren<MeshRenderer>())
                {
                    var f = r.GetComponent<MeshFilter>(); // the same for all palms of this kind
                    f.sharedMesh = Put(f.sharedMesh, $"{Folder}/Meshes/Island palm {r.name}.asset");
                }
                Transform[] Level(int i) => palm.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.EndsWith(" " + i)).Select(r => r.transform).ToArray();
                Lods(palm, (0.28f, Level(0)), (0.012f, Level(1)));
            }

            // A ring of stones on the top, and in its middle the staff, stuck in a flat one.
            Physics.SyncTransforms();
            var top = On(root.position.x, root.position.z);
            var stones = new List<CombineInstance>();
            void Stone(int kind, Vector3 at, Vector3 size, float yaw) => stones.Add(new CombineInstance { mesh = BeachMeshes.Rock(kind), transform = root.worldToLocalMatrix * Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), size) });
            for (int i = 0; i < 6; i++)
            {
                var out_ = Quaternion.Euler(0, 60 * i + 30, 0) * arrive; // open towards the way up
                var at = root.position + out_ * 2.1f;
                Stone(2 + i % 3, On(at.x, at.z) + Vector3.up * 0.1f, new Vector3(0.34f, i % 2 == 0 ? 0.95f : 0.7f, 0.3f), 77 * i);
            }
            var ring = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            ring.CombineMeshes(stones.ToArray());
            var seen = Draw(root, "Stones", Put(ring, $"{Folder}/Meshes/Green island stones.asset"), look);
            seen.gameObject.AddComponent<MeshCollider>().sharedMesh = seen.GetComponent<MeshFilter>().sharedMesh;

            // Without a collider, or it would push the staff out.
            var foot = Draw(root, "Stone of the staff", Put(BeachMeshes.Rock(1), $"{Folder}/Meshes/Staff stone.asset"), look);
            foot.SetPositionAndRotation(top + Vector3.down * 0.02f, Quaternion.Euler(0, 40, 0));
            foot.localScale = new Vector3(0.6f, 0.3f, 0.55f);

            var dice = new System.Random(12);
            float Any(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            Mesh Sways(string file, bool sways)
            {
                var m = Hut(file).Values.First();
                var v = m.vertices;
                m.colors = m.colors.Select((c, i) => { c.a = sways ? 0.22f * Mathf.Pow(Mathf.Clamp01(v[i].y / 0.7f), 1.5f) : 0; return c; }).ToArray();
                return m;
            }
            Mesh grass = Sways("Dunegrass", true), plant = Sways("Duneplant", true), shell = Sways("Shell", false), star = Sways("Starfish", false);
            var all = new List<CombineInstance>();
            void One(Mesh m, Vector3 p, float big) => all.Add(new CombineInstance { mesh = m, transform = root.worldToLocalMatrix * Matrix4x4.TRS(p, Quaternion.Euler(0, Any(0, 360), 0), Vector3.one * big) });
            for (int i = 0, tries = 0; i < 130 && tries < 6000; tries++)
            {
                // Along both sides of the way, and some on the top.
                float ahead = i < 12 ? Any(-5, 5) : Any(4, 50), aside = i < 12 ? Any(-5, 5) : (i % 2 == 0 ? 1 : -1) * (1.5f + 7 * Any(0, 1) * Any(0, 1));
                var at = root.position + arrive * ahead + side * aside;
                var p = On(at.x, at.z);
                if (p.y < 0.1f || i < 12 && new Vector2(ahead, aside).magnitude < 2.6f) continue;
                i++;
                if (p.y < 0.6f) One(i % 5 == 0 ? star : shell, p, Any(0.9f, 1.9f));
                else One(i % 3 == 0 ? plant : grass, p, Any(0.9f, 2f));
            }
            var grows = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            grows.CombineMeshes(all.ToArray());
            var plants = Draw(root, "What grows here", Put(grows, $"{Folder}/Meshes/Green island plants.asset"), Prop("Plants", "Hut.png", new Color(0.95f, 0.95f, 0.95f), false, 2048));
            plants.GetComponent<MeshRenderer>().sharedMaterial.EnableKeyword("SWAY");
            plants.SetParent(null, true);
            Lods(plants.gameObject, (0.22f, new[] { plants }));

            var wood = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            Staff(root, top - root.position + Vector3.up * 0.98f, (tool, file) => Draw(tool, "Look", Toy(file), wood));
        }

        // ---------------------------------------------------------------- sling

        /// <summary>Rope along a line of points, with the texture's twisted strands.</summary>
        static Mesh RopeMesh(IReadOnlyList<(Vector3 at, Vector3 up)> line, float radius, Color tint, bool close = false, int sides = 7)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            float far = 0;
            for (int i = 0; i < line.Count; i++)
            {
                var way = close ? line[(i + 1) % (line.Count - 1)].at - line[(i + line.Count - 2) % (line.Count - 1)].at : line[Mathf.Min(i + 1, line.Count - 1)].at - line[Mathf.Max(i - 1, 0)].at;
                var across = Vector3.Cross(way, line[i].up).normalized;
                var up = Vector3.Cross(across, way).normalized;
                if (i > 0) far += (line[i].at - line[i - 1].at).magnitude;
                for (int k = 0; k <= sides; k++)
                {
                    float a = 2 * Mathf.PI * k / sides;
                    var d = Mathf.Cos(a) * up + Mathf.Sin(a) * across;
                    v.Add(line[i].at + d * radius);
                    n.Add(d);
                    uv.Add(new Vector2(0.783f + 0.018f * k / sides, far * 1.5f / (radius * 60)));
                    c.Add(tint);
                    if (i == 0 || k == sides) continue;
                    int p = v.Count - 1, q = p - sides - 1;
                    t.AddRange(new[] { q, q + 1, p, q + 1, p + 1, p });
                }
            }
            return new Mesh { vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), colors = c.ToArray(), triangles = t.ToArray() };
        }

        /// <summary>Rope wound round a trunk just where its bark is, however it leans, with an eye for the band. Gives where the band begins.</summary>
        static (Mesh rope, Vector3 hook) Lashing(GameObject palm, float high, Vector3 to)
        {
            const float thick = 0.017f;
            const int turns = 6, round = 18;
            var f = palm.GetComponentsInChildren<MeshFilter>().First(m => m.name.StartsWith("Trunk") && m.name.EndsWith(" 0"));
            var skin = f.gameObject.AddComponent<MeshCollider>();
            skin.sharedMesh = f.sharedMesh;
            Physics.SyncTransforms();
            var (middle, around) = Trunk(palm, high);
            var axis = (Trunk(palm, high + 0.3f).middle - Trunk(palm, high - 0.3f).middle).normalized;
            Vector3 Bark(Vector3 from, Vector3 d) => skin.Raycast(new Ray(from + d * 1.2f, -d), out var hit, 1.2f) ? hit.point : from + d * around;
            var first = Vector3.ProjectOnPlane(to - middle, axis).normalized;
            var line = new List<(Vector3, Vector3)>();
            for (int i = 0; i <= turns * round; i++)
            {
                float s = i / (float)round;
                var d = Quaternion.AngleAxis(360 * s, axis) * first;
                float sink = i == 0 || i == turns * round ? -0.02f : 0.6f * thick; // its ends go under
                line.Add((Bark(middle + axis * ((s - turns / 2f) * thick * 1.9f), d) + d * sink, d));
            }
            // The end hangs down.
            var tint = new Color(1, 0.93f, 0.8f, 0.05f);
            var parts = new List<Mesh> { RopeMesh(line, thick, tint) };
            var side = Quaternion.AngleAxis(70, axis) * first;
            var from = Bark(middle - axis * (turns / 2f * thick * 1.9f), side) + side * thick;
            parts.Add(RopeMesh(Enumerable.Range(0, 8).Select(i => (from + side * (0.035f * Mathf.Sin(i * 0.45f)) + Vector3.down * 0.042f * i, side)).ToList(), thick * 0.85f, tint));
            // The eye: a loop round the rope, towards the pouch.
            var bark = Bark(middle, first);
            var eye = bark + first * 0.052f;
            parts.Add(RopeMesh(Enumerable.Range(0, 17).Select(i => { var d = Quaternion.AngleAxis(22.5f * i, Vector3.Cross(first, axis)) * first; return (eye + d * 0.046f, d); }).ToList(), 0.0125f, tint, true));
            UnityEngine.Object.DestroyImmediate(skin);
            var mesh = new Mesh();
            mesh.CombineMeshes(parts.Select(p => new CombineInstance { mesh = p, transform = Matrix4x4.identity }).ToArray());
            return (mesh, eye + first * 0.046f);
        }

        /// <summary>Middle and thickness of a palm's trunk so high above its foot.</summary>
        static (Vector3 middle, float radius) Trunk(GameObject palm, float high)
        {
            var f = palm.GetComponentsInChildren<MeshFilter>().First(m => m.name.StartsWith("Trunk") && m.name.EndsWith(" 0"));
            float y = palm.transform.position.y + high;
            var near = f.sharedMesh.vertices.Select(f.transform.TransformPoint).OrderBy(p => Mathf.Abs(p.y - y)).Take(24).ToArray();
            var lo = near.Aggregate(Vector3.Min);
            var hi = near.Aggregate(Vector3.Max);
            var middle = (lo + hi) / 2;
            return (new Vector3(middle.x, y, middle.z), Mathf.Min(0.35f, near.Average(p => new Vector2(p.x - middle.x, p.z - middle.z).magnitude)));
        }

        static void Sling(int number, GameObject one, GameObject two, Vector3 sea)
        {
            const float high = 1.35f;
            var (a, ra) = Trunk(one, high);
            var (b, rb) = Trunk(two, high);
            var way = Vector3.Cross(Vector3.up, b - a);
            way.y = 0;
            way = way.normalized * Mathf.Sign(Vector3.Dot(way, sea));
            var root = new GameObject("Sling of " + (number == 0 ? "the beach" : OtherIslands[number - 1].name)).transform;
            root.SetPositionAndRotation((a + b) / 2 - way * 0.35f - Vector3.up * 0.08f, Quaternion.LookRotation(way));

            var wood = Prop("Moving wood", "Hut.png", Color.white, false, 2048);
            var pouch = Tool(root, "Sling " + number, Vector3.zero, Quaternion.identity, 1);
            Draw(pouch, "Look", Toy("Slingpouch"), wood);
            Grip(pouch, new Vector3(0, 0, -0.16f), Quaternion.Euler(0, 0, 90), 0.36f, 0.02f);
            Box(pouch, new Vector3(0, 0, -0.06f), new Vector3(0.5f, 0.2f, 0.12f));
            var body = pouch.GetComponent<Rigidbody>();
            (body.useGravity, body.linearDamping, body.angularDamping) = (false, 3, 5);
            Set(pouch.GetComponent<BSSyncedObject>(), "resetAfterSeconds", p => p.floatValue = 20);
            // The bands give no more than so far.
            var ends = pouch.gameObject.AddComponent<ConfigurableJoint>();
            ends.autoConfigureConnectedAnchor = false;
            (ends.anchor, ends.connectedAnchor) = (Vector3.zero, pouch.position);
            ends.xMotion = ends.yMotion = ends.zMotion = ConfigurableJointMotion.Limited;
            ends.linearLimit = new SoftJointLimit { limit = SlingMost };
            Sound(pouch.gameObject, "Sling", 1, 3, 40, false, false);

            // The bands: two strands of rope twisted round each other, one metre of it, pulled as long as it takes.
            var cords = Enumerable.Range(0, 2).Select(k => RopeMesh(Enumerable.Range(0, 25).Select(i => { var d = Quaternion.Euler(0, 0, 180 * k + i * 45) * Vector3.up; return (d * 0.0115f + Vector3.forward * (i / 24f), d); }).ToList(), 0.0135f, new Color(0.95f, 0.62f, 0.42f, 0.12f), false, 6)).ToArray();
            var twist = new Mesh();
            twist.CombineMeshes(cords.Select(m => new CombineInstance { mesh = m, transform = Matrix4x4.identity }).ToArray());
            twist.uv = twist.uv.Select(p => new Vector2(p.x, p.y * 4)).ToArray(); // it is stretched to some metres
            twist = Put(twist, $"{Folder}/Meshes/Sling band.asset");
            var band = BandGraph();
            foreach (var (palm, from) in new[] { (one, a), (two, b) })
            {
                var to = new GameObject("End").transform;
                to.SetParent(pouch, false);
                to.localPosition = new Vector3(Vector3.Dot(from - root.position, root.right) > 0 ? 0.315f : -0.315f, 0, 0);
                var (rope, hook) = Lashing(palm, high, to.position);
                Draw(root, "Rope", Put(rope, $"{Folder}/Meshes/Sling {number} rope {(palm == one ? 1 : 2)}.asset"), wood).SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var o = new GameObject("Band").transform;
                o.SetParent(root, false);
                o.position = hook;
                Draw(o, "Rubber", twist, wood);
                o.LookAt(to.position);
                o.localScale = new Vector3(1, 1, Vector3.Distance(o.position, to.position));
                Run(o.gameObject, band);
                Vars(o.gameObject).Set("to", to);
            }
            Run(pouch.gameObject, SlingGraph(number));
            var kept = Vars(pouch.gameObject);
            kept.Set("home", pouch.position);
            kept.Set("turn", pouch.rotation);
            kept.Set("had", 0f);
            kept.Set("code", 0f);
            foreach (string n in new[] { "pull x", "pull z", "pull", "flies", "flies at" }) kept.Set(n, 0f);
            foreach (string n in new[] { "want", "flies from" }) kept.Set(n, Vector3.zero);
        }

        /// <summary>A band from its palm to the pouch, wherever that is.</summary>
        static ScriptGraphAsset BandGraph()
        {
            var g = new FlowGraph { title = "Rubber band", summary = "Reaches from the palm to the pouch." };
            ValueOutput To(float x, float y) => Of(g, typeof(Transform), "position", x, y, Kept(g, "to", x - 200, y));
            var s = new Steps(g, Add(g, new Update(), -300, 0).trigger, 0);
            var look = Call(g, typeof(Transform), "LookAt", s.x, 0, null, To(-200, 200));
            s.Next(look.enter, look.exit);
            var size = Triple(g, s.x, 0);
            Give(size, 0, 1f);
            Give(size, 1, 1f);
            Do(g, typeof(Vector3), "Distance", s.x - 150, 400, Of(g, typeof(Transform), "position", s.x - 350, 400), To(s.x - 350, 500)).ConnectToValid(size.inputParameters[2]);
            s.Next(size.enter, size.exit);
            var set = Add(g, new SetMember(new Member(typeof(Transform), "localScale")), s.x, 0);
            size.result.ConnectToValid(set.input);
            s.Next(set.assign, set.assigned);
            return SaveGraph("Rubber band", g);
        }

        static void Shove(FlowGraph g, Steps s, Action<InvokeMember> speeds, bool corrected = false)
        {
            var speed = Triple(g, s.x, 600);
            speeds(speed);
            s.Next(speed.enter, speed.exit);
            var push = Add(g, new AddPlayerForce(), s.x, 600);
            speed.result.ConnectToValid(push.force);
            push.forceMode.SetDefaultValue(ForceMode.VelocityChange);
            s.Next(push.inputTrigger, push.outputTrigger);
            if (!corrected) return;
            var want = Keep(g, "want", speed.result, s.x, 600);
            s.Next(want.assign, want.assigned);
            foreach (var (name, value) in new[] { ("flies", Plain(g, 1, s.x - 200, 900)), ("flies at", Of(g, typeof(Time), "time", s.x - 200, 1000)) })
            {
                var keep = Keep(g, name, value, s.x, 600);
                s.Next(keep.assign, keep.assigned);
            }
        }

        /// <summary>
        /// Ground under the feet takes a part of the push, each time another one. So a moment later, in the air, the speed is measured on the way
        /// made, and what lacks of the wanted one is added.
        /// </summary>
        static void Corrected(FlowGraph g, float x, float y)
        {
            const float after = 0.12f;
            ValueOutput Now(float at, float by) => Of(g, typeof(Time), "time", at, by);
            ValueOutput Me(float at, float by) => Add(g, new GetLocalUserState(), at, by).userPosition;
            var flies = Ask(g, KeptAs(g, "flies", x, y + 200), true, 0.5f, x + 300, y);
            Add(g, new Update(), x, y).trigger.ConnectToValid(flies.enter);
            var due = Ask(g, Less(g, Now(x + 300, y + 400), KeptAs(g, "flies at", x + 300, y + 500), x + 450, y + 400), true, after, x + 700, y);
            flies.ifTrue.ConnectToValid(due.enter);
            var second = Ask(g, KeptAs(g, "flies", x + 800, y + 200), true, 1.5f, x + 1100, y);
            due.ifTrue.ConnectToValid(second.enter);

            var first = new Steps(g, second.ifFalse, x + 1400);
            foreach (var (name, value) in new[] { ("flies", Plain(g, 2, x + 1300, y + 900)), ("flies from", Me(x + 1300, y + 1000)), ("flies at", Now(x + 1300, y + 1100)) })
            {
                var keep = Keep(g, name, value, first.x, y + 700);
                first.Next(keep.assign, keep.assigned);
            }

            var s = new Steps(g, second.ifTrue, x + 1400);
            var done = Keep(g, "flies", Plain(g, 0, s.x - 200, y - 300), s.x, y - 500);
            s.Next(done.assign, done.assigned);
            var lacks = Triple(g, s.x + 1400, y - 500);
            for (int i = 0; i < 3; i++)
            {
                string axis = i == 0 ? "x" : i == 1 ? "y" : "z";
                float at = y - 1000 - 500 * i;
                var pace = Add(g, new ScalarDivide(), s.x + 800, at);
                Less(g, Of(g, typeof(Vector3), axis, s.x + 300, at, Me(s.x, at)), Of(g, typeof(Vector3), axis, s.x + 300, at + 100, Kept(g, "flies from", s.x, at + 100)), s.x + 500, at).ConnectToValid(pace.dividend);
                Less(g, Now(s.x + 300, at + 200), KeptAs(g, "flies at", s.x + 300, at + 300), s.x + 500, at + 200).ConnectToValid(pace.divisor);
                var wish = Of(g, typeof(Vector3), axis, s.x + 600, at + 400, Kept(g, "want", s.x + 400, at + 400));
                if (i == 1) wish = Sum(g, wish, 1, -9.81f * 1.5f * after, s.x + 800, at + 400); // it falls meanwhile
                Less(g, wish, pace.quotient, s.x + 1100, at).ConnectToValid(lacks.inputParameters[i]);
            }
            s.x += 1400;
            s.Next(lacks.enter, lacks.exit);
            var push = Add(g, new AddPlayerForce(), s.x, y - 500);
            lacks.result.ConnectToValid(push.force);
            push.forceMode.SetDefaultValue(ForceMode.VelocityChange);
            s.Next(push.inputTrigger, push.outputTrigger);
        }

        /// <summary>Sends a word with a whole number behind it.</summary>
        static void SendCode(FlowGraph g, Steps s, string word, ValueOutput code)
        {
            var text = Add(g, new InvokeMember(new Member(typeof(int), "ToString", Type.EmptyTypes)), s.x, 600);
            Do(g, typeof(Mathf), "RoundToInt", s.x - 100, 1000, code).ConnectToValid(text.target);
            s.Next(text.enter, text.exit);
            var send = Add(g, new SendOneShot(), s.x, 600);
            Do(g, typeof(string), "Concat", s.x - 60, 900, Add(g, new Literal(typeof(string), word), s.x - 200, 900).output, text.result).ConnectToValid(send.data);
            s.Next(send.inputTrigger, send.outputTrigger);
        }

        /// <summary>Hears such a word, and keeps its number as "code".</summary>
        static Steps HearCode(FlowGraph g, string word, float x, float y)
        {
            var heard = Add(g, new OnOneShot(), x, y);
            var ours = Add(g, new InvokeMember(new Member(typeof(string), "StartsWith", new[] { typeof(string) })), x + 200, y);
            heard.result.ConnectToValid(ours.target);
            Give(ours, 0, word);
            heard.trigger.ConnectToValid(ours.enter);
            var yes = AskWhether(g, ours.result, x + 400, y);
            ours.exit.ConnectToValid(yes.enter);
            var bare = Add(g, new InvokeMember(new Member(typeof(string), "Replace", new[] { typeof(string), typeof(string) })), x + 600, y);
            heard.result.ConnectToValid(bare.target);
            Give(bare, 0, word);
            Give(bare, 1, "");
            yes.ifTrue.ConnectToValid(bare.enter);
            var number = Add(g, new InvokeMember(new Member(typeof(float), "Parse", new[] { typeof(string) })), x + 800, y);
            bare.result.ConnectToValid(number.inputParameters[0]);
            bare.exit.ConnectToValid(number.enter);
            var code = Keep(g, "code", number.result, x + 1000, y);
            number.exit.ConnectToValid(code.assign);
            return new Steps(g, code.assigned, x + 1300);
        }

        static ValueOutput Whole(FlowGraph g, ValueOutput a, float part, float x, float y) => Do(g, typeof(Mathf), "Floor", x + 150, y, Times(g, a, null, part, x, y));

        /// <summary>The pouch springs home when nobody holds it. Whoever let go flies, and everybody who stood beside them.</summary>
        static ScriptGraphAsset SlingGraph(int number)
        {
            string word = SlingWord + number + "x";
            var (slingOut, slingUp) = Power(number);
            var g = new FlowGraph { title = "Island sling", summary = "Shoots the player who lets go of it, and those beside them." };
            Type body = typeof(Rigidbody);
            ValueOutput At(float x, float y) => Of(g, typeof(Transform), "position", x, y);
            ValueOutput Gap(string axis, float x, float y) => Less(g, Of(g, typeof(Vector3), axis, x - 200, y, Kept(g, "home", x - 400, y)), Of(g, typeof(Vector3), axis, x - 200, y + 100, At(x - 400, y + 100)), x, y);

            // Let go?
            var mine = AskWhether(g, Add(g, new IsHeldByMe(), -800, 200).held, -600, 0);
            Add(g, new Update(), -800, 0).trigger.ConnectToValid(mine.enter);
            mine.ifTrue.ConnectToValid(Keep(g, "had", Plain(g, 1, -500, -300), -300, -400).assign);
            var had = Ask(g, KeptAs(g, "had", -500, 200), true, 0.5f, -200, 0);
            mine.ifFalse.ConnectToValid(had.enter);
            var s = new Steps(g, had.ifTrue, 100);
            void Holds(string name, ValueOutput value) { var keep = Keep(g, name, value, s.x, 600); s.Next(keep.assign, keep.assigned); s.x += 400; }
            Holds("had", Plain(g, 0, s.x - 200, 800));
            // No more than the bands give, even if a strong hand got it a little further.
            ValueOutput Ended(float x, float y) => Do(g, typeof(Vector3), "MoveTowards", x, y, Kept(g, "home", x - 400, y), At(x - 400, y + 100), SlingMost);
            ValueOutput Back(string axis, float x, float y) => Less(g, Of(g, typeof(Vector3), axis, x - 200, y, Kept(g, "home", x - 400, y)), Of(g, typeof(Vector3), axis, x - 200, y + 100, Ended(x - 400, y + 200)), x, y);
            Holds("pull x", Back("x", s.x - 100, 900));
            Holds("pull z", Back("z", s.x - 100, 900));
            Holds("pull", Do(g, typeof(Vector3), "Distance", s.x - 100, 900, Kept(g, "home", s.x - 300, 900), Ended(s.x - 300, 1000)));
            var enough = Ask(g, KeptAs(g, "pull", s.x - 300, 900), true, 0.6f, s.x, 600);
            s.Next(enough.enter, enough.ifTrue);
            s.x += 400;
            Shove(g, s, v =>
            {
                Times(g, KeptAs(g, "pull x", s.x - 300, 900), null, slingOut, s.x - 150, 900).ConnectToValid(v.inputParameters[0]);
                Times(g, KeptAs(g, "pull", s.x - 300, 1000), null, slingUp, s.x - 150, 1000).ConnectToValid(v.inputParameters[1]);
                Times(g, KeptAs(g, "pull z", s.x - 300, 1100), null, slingOut, s.x - 150, 1100).ConnectToValid(v.inputParameters[2]);
            }, true);
            s.x += 400;
            // The time of one's own shot, for the question below: before the word, which may come back at once.
            var when = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
            Give(when, 0, "_QWSlung");
            Of(g, typeof(Time), "time", s.x - 200, 800).ConnectToValid(when.inputParameters[1]);
            s.Next(when.enter, when.exit);
            // For the others: how far it was pulled, in steps of 5 cm.
            ValueOutput Twentieths(string name, float y) => Do(g, typeof(Mathf), "Clamp", s.x - 150, y, Do(g, typeof(Mathf), "Round", s.x - 300, y, Sum(g, KeptAs(g, name, s.x - 700, y), 20, 500, s.x - 500, y)), 0f, 999f);
            SendCode(g, s, word, Plus(g, Times(g, Twentieths("pull x", 1300), null, 1000, s.x, 1300), Twentieths("pull z", 1600), s.x + 200, 1300));
            var twang = Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), s.x, 600);
            s.Next(twang.enter, twang.exit);

            var h = HearCode(g, word, -800, 2400);
            var loud = Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), h.x, 2400);
            h.Next(loud.enter, loud.exit);
            var me = AskWhether(g, Add(g, new IsHeldByMe(), h.x - 200, 2600).held, h.x, 2400);
            h.Next(me.enter, me.ifFalse);
            h.x += 600;
            // Not twice: one's own word may come back, and then one is already on the way.
            var beside = Ask(g, Do(g, typeof(Vector3), "Distance", h.x - 250, 2700, Add(g, new GetLocalUserState(), h.x - 450, 2700).userPosition,
                Do(g, typeof(Vector3), "MoveTowards", h.x - 450, 2900, Kept(g, "home", h.x - 900, 2900), At(h.x - 900, 3000), 99f)), false, 1.5f, h.x, 2400);
            h.Next(beside.enter, beside.ifTrue);
            h.x += 400;
            var again = Ask(g, Less(g, Of(g, typeof(Time), "time", h.x - 500, 2700), Global(g, "_QWSlung", h.x - 500, 2800), h.x - 300, 2700), true, 2f, h.x, 2400);
            h.Next(again.enter, again.ifTrue);
            h.x += 400;
            ValueOutput High(float x, float y) => Whole(g, KeptAs(g, "code", x - 200, y), 0.001f, x, y);
            ValueOutput PullX(float y) => Sum(g, High(h.x - 700, y), 0.05f, -25, h.x - 300, y);
            ValueOutput PullZ(float y) => Sum(g, Less(g, KeptAs(g, "code", h.x - 900, y + 100), Times(g, High(h.x - 1000, y), null, 1000, h.x - 700, y), h.x - 500, y), 0.05f, -25, h.x - 300, y);
            Shove(g, h, v =>
            {
                Times(g, PullX(2800), null, slingOut, h.x - 100, 2800).ConnectToValid(v.inputParameters[0]);
                Times(g, Plus(g, Do(g, typeof(Mathf), "Abs", h.x - 250, 3100, PullX(3100)), Do(g, typeof(Mathf), "Abs", h.x - 250, 3300, PullZ(3300)), h.x - 200, 3100), null, 0.8f * slingUp, h.x - 100, 3100).ConnectToValid(v.inputParameters[1]);
                Times(g, PullZ(3600), null, slingOut, h.x - 100, 3600).ConnectToValid(v.inputParameters[2]);
            }, true);

            Corrected(g, -800, 6500);

            // Home again, like a spring.
            var theirs = AskWhether(g, Of(g, body, "isKinematic", -800, 4300), -600, 4100);
            Add(g, new FixedUpdate(), -800, 4100).trigger.ConnectToValid(theirs.enter);
            var held = AskWhether(g, Add(g, new HolderId(), -500, 4300).isHeld, -300, 4100);
            theirs.ifFalse.ConnectToValid(held.enter);
            var away = Ask(g, Do(g, typeof(Vector3), "Distance", -200, 4400, Kept(g, "home", -400, 4400), At(-400, 4500)), true, 0.015f, 0, 4100);
            held.ifFalse.ConnectToValid(away.enter);
            var f = new Steps(g, away.ifTrue, 800);
            var pull = Triple(g, f.x, 4100);
            foreach (var (axis, i) in new[] { ("x", 0), ("y", 1), ("z", 2) }) Times(g, Gap(axis, f.x - 250, 4300 + 220 * i), null, 80, f.x - 100, 4300 + 220 * i).ConnectToValid(pull.inputParameters[i]);
            f.Next(pull.enter, pull.exit);
            var go = Call(g, body, "AddForce", f.x, 4100, null, pull.result, ForceMode.Acceleration);
            f.Next(go.enter, go.exit);
            var turns = Call(g, body, "MoveRotation", f.x, 4100, null, Do(g, typeof(Quaternion), "Slerp", f.x - 150, 4300, Of(g, typeof(Transform), "rotation", f.x - 350, 4300), Kept(g, "turn", f.x - 350, 4400), 0.1f));
            f.Next(turns.enter, turns.exit);
            return SaveGraph("Island sling " + number, g);
        }

        // ---------------------------------------------------------------- shark

        const float SpitUp = 3, SpitOn = -0.1f; // metres a second up, and towards the far side for each metre of ShoreReach
        const float SharkSize = 0.6f, SharkFrom = 26, SharkComes = 13, SharkDrags = 17; // metres and metres a second
        const float SharkEvery = 5, SharkOdds = 0.13f; // about every second who wades all the way meets it
        const float OnLand = 1.3f; // eyes higher than this: no longer deep enough in the water for a shark
        static readonly Vector2 ShoreReach = new(26, 19); // from the island's middle to where the water is a metre deep
        // Home again it leaps over the island, spits the player out above the middle, and dives in on the other side.
        const float LeapHigh = 9.5f, LeapTakes = 2.8f, LeapSpits = 0.4f, LeapOver = 1.2f; // metres; seconds; share of the way; how far beyond the middle, 1 = as far as it began

        static void Sharks()
        {
            string path = $"{Props}/Shark.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.animationType != ModelImporterAnimationType.Generic || !importer.isReadable || importer.clipAnimations.Length != 2)
            {
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                var clips = importer.defaultClipAnimations;
                foreach (var c in clips) { c.name = c.name.Contains("Bite") ? "Bite" : "Swim"; c.loopTime = true; }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
            string at = Folder + "/Shark.controller";
            AssetDatabase.DeleteAsset(at);
            var moves = AnimatorController.CreateAnimatorControllerAtPath(at);
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).OrderByDescending(c => c.name)) moves.AddMotion(clip).name = clip.name;
            EditorUtility.SetDirty(moves);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var mesh = UnityEngine.Object.Instantiate(model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh);
            mesh.colors = Enumerable.Repeat(new Color(1, 1, 1, 0.5f), mesh.vertexCount).ToArray(); // wet: it shines
            string save = $"{Folder}/Meshes/Shark.asset";
            AssetDatabase.DeleteAsset(save); // copying over a mesh leaves out its bones
            mesh.name = "Shark";
            AssetDatabase.CreateAsset(mesh, save);
            var skin = Prop("Shark", "Shark.png", Color.white);

            GameObject One(string name)
            {
                var root = new GameObject(name);
                root.transform.position = new Vector3(0, -30, -60);
                var rig = new GameObject("Rig").transform;
                rig.SetParent(root.transform, false);
                var fish = UnityEngine.Object.Instantiate(model, rig, false);
                fish.name = "Fish";
                fish.transform.localScale *= SharkSize;
                var r = fish.GetComponentInChildren<SkinnedMeshRenderer>();
                r.sharedMesh = mesh;
                r.sharedMaterial = skin;
                r.quality = SkinQuality.Bone2;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (!fish.TryGetComponent<Animator>(out var animator)) animator = fish.AddComponent<Animator>();
                animator.runtimeAnimatorController = moves;
                animator.applyRootMotion = false;
                Sound(rig.gameObject, "Shark", 1, 6, 45, false, true);
                var kept = Vars(root);
                kept.Set("animator", animator);
                kept.Set("busy", false);
                kept.Set("goal", Vector3.zero);
                foreach (string n in new[] { "stage", "speed", "code", "ux", "uz", "tx", "tz", "far", "next look", "slot", "leap at", "leaps", "goes" }) kept.Set(n, 0f);
                var splash = new GameObject("Splash");
                splash.transform.SetParent(root.transform, false);
                kept.Set("splash", Sound(splash, "Sea closes", 0.8f, 8, 60, false, false));
                rig.gameObject.SetActive(false);
                return root;
            }
            var mine = One("Shark");
            var body = mine.AddComponent<Rigidbody>();
            (body.isKinematic, body.useGravity) = (true, false);
            var hold = mine.AddComponent<BSAttachedObject>();
            Set(hold, "attachmentType", p => p.intValue = (int)AttachmentType.Physics);
            Set(hold, "avatarAttachmentType", p => p.intValue = (int)AvatarAttachmentType.AvatarAttachTo);
            Set(hold, "attachmentPosition", p => p.vector3Value = new Vector3(0, -0.35f, 1.5f));
            Set(hold, "jointAvatar", p => p.boolValue = true);
            foreach (string off in new[] { "isSeat", "unseatOnMove", "unseatOnJump" }) Set(hold, off, p => p.boolValue = false);
            Run(mine, SharkGraph());
            var seen = SharkSeenGraph();
            for (int i = 0; i < OtherArms; i++)
            {
                var theirs = One("Shark for others " + (i + 1));
                Run(theirs, seen);
                Vars(theirs).Set("slot", (float)i);
            }
        }

        static void SharkSwims(FlowGraph g, bool mine, float y)
        {
            ValueOutput At(float x, float h) => Of(g, typeof(Transform), "position", x, h);
            ValueOutput Pace(float per, float x, float h) => Times(g, Of(g, typeof(Time), "deltaTime", x - 150, h), null, per, x, h);
            var on = Ask(g, KeptAs(g, "stage", -900, y + 250), true, 0.5f, -600, y);
            Add(g, new Update(), -900, y).trigger.ConnectToValid(on.enter);
            var s = new Steps(g, on.ifTrue, -200);
            if (mine)
            {
                // While it comes it follows the player; while it drags them the waves leave them alone.
                var hunts = Ask(g, KeptAs(g, "stage", s.x - 300, y + 250), false, 1.5f, s.x, y);
                s.last.ConnectToValid(hunts.enter);
                var there = Triple(g, s.x + 400, y);
                PlayerAxis(g, "x", s.x + 200, y + 300).ConnectToValid(there.inputParameters[0]);
                SwimAt(g, -0.55f, s.x + 100, y + 500).ConnectToValid(there.inputParameters[1]);
                PlayerAxis(g, "z", s.x + 200, y + 700).ConnectToValid(there.inputParameters[2]);
                hunts.ifTrue.ConnectToValid(there.enter);
                var goal = Keep(g, "goal", there.result, s.x + 700, y);
                there.exit.ConnectToValid(goal.assign);
                var rides = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x + 400, y - 400);
                Give(rides, 0, "_QWRides");
                Of(g, typeof(Time), "time", s.x + 200, y - 300).ConnectToValid(rides.inputParameters[1]);
                hunts.ifFalse.ConnectToValid(rides.enter);
                var both = Keep(g, "near", Plain(g, 0, s.x + 800, y + 200), s.x + 1000, y);
                goal.assigned.ConnectToValid(both.assign);
                rides.exit.ConnectToValid(both.assign);
                s.last = both.assigned;
                s.x += 1400;
            }
            var leaps = Ask(g, KeptAs(g, "stage", s.x - 300, y + 250), true, 3.5f, s.x, y);
            s.Next(leaps.enter, leaps.ifFalse);
            s.x += 400;
            ControlOutput flown;
            {
                var l = new Steps(g, leaps.ifTrue, s.x);
                float down = y + 2600;
                var part = Keep(g, "leaps", Do(g, typeof(Mathf), "Clamp01", l.x - 150, down + 200, Times(g, Less(g, Of(g, typeof(Time), "time", l.x - 600, down + 200), KeptAs(g, "leap at", l.x - 600, down + 300), l.x - 450, down + 200), null, 1 / LeapTakes, l.x - 300, down + 200)), l.x, down);
                l.Next(part.assign, part.assigned);
                l.x += 900;
                InvokeMember Over(float ahead)
                {
                    var at = Triple(g, l.x, down);
                    ValueOutput Share(float h) => Sum(g, KeptAs(g, "leaps", l.x - 800, h), 1, ahead, l.x - 650, h);
                    foreach (var (axis, i, reach, middle) in new[] { ("x", 0, ShoreReach.x, HomeMiddle.x), ("z", 2, ShoreReach.y, HomeMiddle.y) })
                        Sum(g, Times(g, KeptAs(g, "u" + axis, l.x - 500, down + 200 + 300 * i), Sum(g, Share(down + 300 + 300 * i), -(1 + LeapOver), 1, l.x - 500, down + 300 + 300 * i), reach, l.x - 300, down + 200 + 300 * i), 1, middle, l.x - 150, down + 200 + 300 * i).ConnectToValid(at.inputParameters[i]);
                    Plus(g, SwimAt(g, -0.35f, l.x - 500, down + 500), Times(g, Share(down + 600), Sum(g, Share(down + 700), -1, 1, l.x - 450, down + 700), 4 * LeapHigh, l.x - 300, down + 600), l.x - 150, down + 500).ConnectToValid(at.inputParameters[1]);
                    l.Next(at.enter, at.exit);
                    return at;
                }
                var here = Over(0);
                var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), l.x, down);
                here.result.ConnectToValid(put.input);
                l.Next(put.assign, put.assigned);
                l.x += 900;
                var next = Over(0.05f);
                var goal = Keep(g, "goal", next.result, l.x, down);
                l.Next(goal.assign, goal.assigned);
                flown = l.last;
            }
            var go = Add(g, new SetMember(new Member(typeof(Transform), "position")), s.x, y);
            Do(g, typeof(Vector3), "MoveTowards", s.x - 150, y + 250, At(s.x - 400, y + 250), Kept(g, "goal", s.x - 400, y + 350),
                Times(g, Of(g, typeof(Time), "deltaTime", s.x - 600, y + 450), KeptAs(g, "speed", s.x - 600, y + 550), 1, s.x - 350, y + 450)).ConnectToValid(go.input);
            s.Next(go.assign, go.assigned);
            s.x += 500;
            var far = Ask(g, Do(g, typeof(Vector3), "Distance", s.x - 200, y + 250, At(s.x - 400, y + 250), Kept(g, "goal", s.x - 400, y + 350)), true, 0.5f, s.x, y);
            s.Next(far.enter, far.ifTrue);
            flown.ConnectToValid(far.enter);
            s.x += 800;
            var ahead = Triple(g, s.x, y);
            foreach (var (axis, i) in new[] { ("x", 0), ("y", 1), ("z", 2) })
                Less(g, Of(g, typeof(Vector3), axis, s.x - 300, y + 250 + 200 * i, Kept(g, "goal", s.x - 500, y + 250 + 200 * i)), Of(g, typeof(Vector3), axis, s.x - 300, y + 350 + 200 * i, At(s.x - 500, y + 350 + 200 * i)), s.x - 100, y + 250 + 200 * i).ConnectToValid(ahead.inputParameters[i]);
            s.Next(ahead.enter, ahead.exit);
            var turn = Add(g, new SetMember(new Member(typeof(Transform), "rotation")), s.x + 300, y);
            Do(g, typeof(Quaternion), "RotateTowards", s.x + 150, y + 300, Of(g, typeof(Transform), "rotation", s.x - 100, y + 1000), Do(g, typeof(Quaternion), "LookRotation", s.x - 50, y + 900, ahead.result), Pace(260, s.x, y + 1150)).ConnectToValid(turn.input);
            s.Next(turn.assign, turn.assigned);
        }

        /// <summary>A height so far from the level of the sea, with its tide.</summary>
        static ValueOutput SwimAt(FlowGraph g, float off, float x, float y) => Sum(g, Global(g, "_QWSetTide", x, y), 0.1f, off, x + 200, y);

        static void SharkActs(FlowGraph g, Steps s, string what)
        {
            var play = Call(g, typeof(Animator), "CrossFadeInFixedTime", s.x, 600, Kept(g, "animator", s.x - 200, 760), what, 0.2f);
            s.Next(play.enter, play.exit);
        }

        static void SharkSplash(FlowGraph g, Steps s)
        {
            var play = Call(g, typeof(AudioSource), "Play", s.x, 600, Kept(g, "splash", s.x - 200, 800));
            s.Next(play.enter, play.exit);
        }

        /// <summary>Starts the leap, and goes on when it is time to spit.</summary>
        static void SharkLeap(FlowGraph g, Steps s)
        {
            s.x += 300;
            SharkNumber(g, s, "leap at", Of(g, typeof(Time), "time", s.x - 200, 800));
            SharkNumber(g, s, "stage", Plain(g, 4, s.x - 200, 800));
            SharkSplash(g, s);
            s.Wait(LeapTakes * LeapSpits);
        }

        /// <summary>Straight on, and down.</summary>
        static void SharkGoes(FlowGraph g, Steps s) =>
            SharkPut(g, s, false, axis => Plus(g, Times(g, KeptAs(g, "u" + axis, s.x - 900, axis == "x" ? 900 : 1200), KeptAs(g, "goes", s.x - 900, axis == "x" ? 980 : 1280), 1, s.x - 700, axis == "x" ? 900 : 1200), Of(g, typeof(Vector3), axis, s.x - 500, axis == "x" ? 1000 : 1300, Of(g, typeof(Transform), "position", s.x - 700, axis == "x" ? 1000 : 1300)), s.x - 300, axis == "x" ? 900 : 1200), -3.5f);

        static void SharkPut(FlowGraph g, Steps s, bool place, Func<string, ValueOutput> axis, float deep)
        {
            var at = Triple(g, s.x, 600);
            axis("x").ConnectToValid(at.inputParameters[0]);
            SwimAt(g, deep, s.x - 300, 1500).ConnectToValid(at.inputParameters[1]);
            axis("z").ConnectToValid(at.inputParameters[2]);
            s.Next(at.enter, at.exit);
            if (place)
            {
                var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), s.x, 600);
                at.result.ConnectToValid(put.input);
                s.Next(put.assign, put.assigned);
            }
            else
            {
                var keep = Keep(g, "goal", at.result, s.x, 600);
                s.Next(keep.assign, keep.assigned);
            }
            s.x += 600;
        }

        static void SharkNumber(FlowGraph g, Steps s, string name, ValueOutput value)
        {
            var keep = Keep(g, name, value, s.x, 600);
            s.Next(keep.assign, keep.assigned);
            s.x += 700;
        }

        /// <summary>From tx, tz: which way out that is from the island's middle, and how far from the shore.</summary>
        static void SharkWay(FlowGraph g, Steps s)
        {
            s.x += 600;
            ValueOutput Out(string axis, float y) => Sum(g, KeptAs(g, "t" + axis, s.x - 900, y), 1, axis == "x" ? -HomeMiddle.x : -HomeMiddle.y, s.x - 700, y);
            ValueOutput Share(string axis, float y)
            {
                var part = Add(g, new ScalarDivide(), s.x - 150, y);
                Out(axis, y).ConnectToValid(part.dividend);
                Do(g, typeof(Mathf), "Max", s.x - 250, y + 200, Do(g, typeof(Mathf), "Sqrt", s.x - 300, y + 200, Plus(g, Times(g, Out("x", y + 300), Out("x", y + 400), 1, s.x - 450, y + 300), Times(g, Out("z", y + 500), Out("z", y + 600), 1, s.x - 450, y + 500), s.x - 350, y + 300)), 1f).ConnectToValid(part.divisor);
                return part.quotient;
            }
            SharkNumber(g, s, "ux", Share("x", 900));
            SharkNumber(g, s, "uz", Share("z", 900));
            ValueOutput Left(string axis, float y) => Less(g, KeptAs(g, "t" + axis, s.x - 900, y), ShoreAt(g, axis, s.x - 900, y + 100), s.x - 600, y);
            SharkNumber(g, s, "far", Do(g, typeof(Mathf), "Sqrt", s.x - 200, 900, Plus(g, Times(g, Left("x", 900), Left("x", 1150), 1, s.x - 450, 900), Times(g, Left("z", 1400), Left("z", 1650), 1, s.x - 450, 1400), s.x - 300, 900)));
        }

        static ValueOutput ShoreAt(FlowGraph g, string axis, float x, float y) =>
            axis == "x" ? Sum(g, KeptAs(g, "ux", x, y), ShoreReach.x, HomeMiddle.x, x + 150, y) : Sum(g, KeptAs(g, "uz", x, y), ShoreReach.y, HomeMiddle.y, x + 150, y);

        static ScriptGraphAsset SharkGraph()
        {
            var g = new FlowGraph { title = "Shark", summary = "Now and then it catches this player on the open sea and drags them home." };
            // Out at sea, and not flying over it?
            {
                var s = new Steps(g, Often(g, "next look", SharkEvery, -2600, -2400), -1400);
                void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, s.x, -2400); s.Next(ask.enter, ask.ifTrue); s.x += 500; }
                ValueOutput Off(Vector2 from) => Do(g, typeof(Vector3), "Distance", s.x - 250, -2100, Add(g, new GetLocalUserState(), s.x - 450, -2100).userPosition, new Vector3(from.x, 1, from.y));
                var idle = AskWhether(g, Kept(g, "busy", s.x - 200, -2200), s.x, -2400);
                s.Next(idle.enter, idle.ifFalse);
                Must(Off(HomeMiddle), true, 42f);
                foreach (var island in OtherIslands) Must(Off(island.at), true, 19f);
                Must(Off(GreatAt), true, 42f);
                Must(PlayerAxis(g, "y", s.x - 200, -2200), false, OnLand);
                Must(Global(g, "_QWSurfs", s.x - 200, -2200), false, 0.5f);
                Must(Do(g, typeof(UnityEngine.Random), "Range", s.x - 200, -2200, 0f, 1f), false, SharkOdds);
                s.last.ConnectToValid(Tell(g, "hunt", null, s.x, -2400).enter);
            }
            {
                var go = Add(g, new CustomEvent { coroutine = true }, -1100, 600);
                go.name.SetDefaultValue("hunt");
                var s = new Steps(g, go.trigger, -800);
                void Stage(float n) => SharkNumber(g, s, "stage", Plain(g, n, s.x - 200, 800));
                void Speed(float n) => SharkNumber(g, s, "speed", Plain(g, n, s.x - 200, 800));
                void Here() { foreach (string axis in new[] { "x", "z" }) SharkNumber(g, s, "t" + axis, PlayerAxis(g, axis, s.x - 200, 900)); SharkWay(g, s); }
                void Send(float flag)
                {
                    s.x += 800;
                    ValueOutput Metres(string axis, float y) => Do(g, typeof(Mathf), "Round", s.x - 300, y, Sum(g, KeptAs(g, "t" + axis, s.x - 700, y), 1, 500, s.x - 500, y));
                    var whose = Do(g, typeof(Mathf), "Repeat", s.x - 400, 1900, Sum(g, Do(g, typeof(Mathf), "Max", s.x - 800, 1900, Global(g, "_QWRank", s.x - 1000, 1900), 1f), 1, -1, s.x - 600, 1900), (float)OtherArms);
                    SendCode(g, s, SharkWord, Plus(g, Sum(g, whose, 2e6f, flag * 1e6f, s.x - 200, 1900), Plus(g, Times(g, Metres("x", 1300), null, 1000, s.x - 150, 1300), Metres("z", 1600), s.x - 100, 1300), s.x, 1300));
                }
                s.Keeps("busy", true);
                Here();
                SharkPut(g, s, true, axis => Sum(g, KeptAs(g, "u" + axis, s.x - 700, axis == "x" ? 900 : 1200), SharkFrom, 0, s.x - 500, axis == "x" ? 900 : 1200) is var off ? Plus(g, off, KeptAs(g, "t" + axis, s.x - 400, axis == "x" ? 1000 : 1300), s.x - 200, axis == "x" ? 900 : 1200) : null, -0.75f);
                Speed(SharkComes);
                SharkNumber(g, s, "goes", Plain(g, 40, s.x - 200, 800));
                Stage(1);
                s.Rig(true);
                SharkActs(g, s, "Swim");
                Send(0);
                s.Wait(SharkFrom / SharkComes - 0.15f);
                // Out of the water by now? Then it goes without.
                var caught = Ask(g, PlayerAxis(g, "y", s.x - 200, 900), false, OnLand, s.x, 600);
                s.Next(caught.enter, caught.ifTrue);
                var missed = caught.ifFalse;
                Here();
                SharkActs(g, s, "Bite");
                var hold = Add(g, new AttachToPlayer(), s.x, 600);
                s.Next(hold.inputTrigger, hold.outputTrigger);
                Stage(2);
                Speed(SharkDrags);
                SharkPut(g, s, false, axis => ShoreAt(g, axis, s.x - 500, axis == "x" ? 900 : 1200), -0.35f);
                Send(1);
                var trip = Add(g, new WaitForSecondsUnit(), s.x, 600);
                Sum(g, KeptAs(g, "far", s.x - 500, 900), 1 / SharkDrags, 0.15f, s.x - 300, 900).ConnectToValid(trip.seconds);
                s.Next(trip.enter, trip.exit);
                SharkLeap(g, s);
                var free = Add(g, new DetachFromPlayer(), s.x, 600);
                s.Next(free.inputTrigger, free.outputTrigger);
                s.Wait(0.05f);
                s.x += 400;
                Shove(g, s, v =>
                {
                    Sum(g, KeptAs(g, "ux", s.x - 500, 900), SpitOn * ShoreReach.x, 0, s.x - 300, 900).ConnectToValid(v.inputParameters[0]);
                    Give(v, 1, SpitUp);
                    Sum(g, KeptAs(g, "uz", s.x - 500, 1200), SpitOn * ShoreReach.y, 0, s.x - 300, 1200).ConnectToValid(v.inputParameters[2]);
                });
                SharkActs(g, s, "Swim");
                s.Wait(LeapTakes * (1 - LeapSpits) - 0.05f);
                SharkSplash(g, s);
                SharkNumber(g, s, "goes", Plain(g, -40, s.x - 200, 800));
                var away = Plain(g, 3, s.x - 200, 800);
                var leaves = Keep(g, "stage", away, s.x, 600);
                s.last.ConnectToValid(leaves.assign);
                // Who got away stays where they are: the check below sets nobody down who was not far when caught.
                var safe = Keep(g, "far", Plain(g, 0, s.x - 400, 1400), s.x - 200, 1200);
                missed.ConnectToValid(safe.assign);
                safe.assigned.ConnectToValid(leaves.assign);
                s.last = leaves.assigned;
                s.x += 700;
                Speed(9);
                s.x += 600;
                SharkGoes(g, s);
                s.Wait(3);
                Stage(0);
                s.Rig(false);
                // Where a world may not move players: set down on the beach instead.
                var still = Ask(g, Times(g, KeptAs(g, "far", s.x - 500, 1000), Do(g, typeof(Mathf), "Clamp01", s.x - 300, 1200, Sum(g, Do(g, typeof(Vector3), "Distance", s.x - 700, 1200, Add(g, new GetLocalUserState(), s.x - 900, 1200).userPosition, new Vector3(HomeMiddle.x, 1, HomeMiddle.y)), 1, -44, s.x - 500, 1200)), 1, s.x - 200, 1000), true, 10f, s.x, 600);
                s.last.ConnectToValid(still.enter);
                var back = Add(g, new TeleportTo(), s.x + 260, 500);
                back.targetPosition.SetDefaultValue(new Vector3(LandAt.x, ColliderBake.Height(ColliderBake.ReadSand(), LandAt.x, LandAt.z) + 0.05f, LandAt.z));
                back.targetRotation.SetDefaultValue(158f);
                back.stopVelocity.SetDefaultValue(true);
                still.ifTrue.ConnectToValid(back.inputTrigger);
                var rest = Add(g, new WaitForSecondsUnit(), s.x + 520, 600);
                rest.seconds.SetDefaultValue(15f);
                back.outputTrigger.ConnectToValid(rest.enter);
                still.ifFalse.ConnectToValid(rest.enter);
                rest.exit.ConnectToValid(Keep(g, "busy", Add(g, new Literal(typeof(bool), false), s.x + 700, 760).output, s.x + 800, 600).assign);
            }
            SharkSwims(g, true, 4000);
            return SaveGraph("Shark", g);
        }

        /// <summary>The shark of another player: one word when it comes, one when it has them.</summary>
        static ScriptGraphAsset SharkSeenGraph()
        {
            var g = new FlowGraph { title = "Shark for others", summary = "Shows how another player is dragged home." };
            var s = HearCode(g, SharkWord, -3000, 0);
            // Put into the rows that the functions above use.
            var own = Ask(g, Do(g, typeof(Mathf), "Abs", s.x - 200, 900, Less(g, Whole(g, KeptAs(g, "code", s.x - 900, 900), 0.5e-6f, s.x - 700, 900), KeptAs(g, "slot", s.x - 700, 1100), s.x - 350, 900)), false, 0.5f, s.x, 600);
            s.Next(own.enter, own.ifTrue);
            s.x += 900;
            SharkNumber(g, s, "code", Less(g, KeptAs(g, "code", s.x - 700, 900), Times(g, KeptAs(g, "slot", s.x - 700, 1000), null, 2e6f, s.x - 500, 1000), s.x - 300, 900));
            SharkNumber(g, s, "caught", Whole(g, KeptAs(g, "code", s.x - 600, 900), 1e-6f, s.x - 400, 900));
            SharkNumber(g, s, "code", Less(g, KeptAs(g, "code", s.x - 700, 900), Times(g, KeptAs(g, "caught", s.x - 700, 1000), null, 1e6f, s.x - 500, 1000), s.x - 300, 900));
            SharkNumber(g, s, "tx", Sum(g, Whole(g, KeptAs(g, "code", s.x - 600, 900), 0.001f, s.x - 450, 900), 1, -500, s.x - 200, 900));
            SharkNumber(g, s, "tz", Sum(g, Do(g, typeof(Mathf), "Repeat", s.x - 400, 900, KeptAs(g, "code", s.x - 600, 900), 1000f), 1, -500, s.x - 200, 900));
            SharkWay(g, s);
            var has = Ask(g, KeptAs(g, "caught", s.x - 300, 900), true, 0.5f, s.x, 600);
            s.last.ConnectToValid(has.enter);
            has.ifFalse.ConnectToValid(Tell(g, "comes", null, s.x + 300, 800).enter);
            has.ifTrue.ConnectToValid(Tell(g, "drags", null, s.x + 300, 400).enter);

            Steps On(string name, float x)
            {
                var go = Add(g, new CustomEvent { coroutine = true }, x - 300, 600);
                go.name.SetDefaultValue(name);
                return new Steps(g, go.trigger, x);
            }
            var c = On("comes", 14000);
            SharkPut(g, c, true, axis => Plus(g, Sum(g, KeptAs(g, "u" + axis, c.x - 700, axis == "x" ? 900 : 1200), SharkFrom, 0, c.x - 500, axis == "x" ? 900 : 1200), KeptAs(g, "t" + axis, c.x - 400, axis == "x" ? 1000 : 1300), c.x - 200, axis == "x" ? 900 : 1200), -0.75f);
            SharkPut(g, c, false, axis => KeptAs(g, "t" + axis, c.x - 400, axis == "x" ? 1000 : 1300), -0.55f);
            SharkNumber(g, c, "speed", Plain(g, SharkComes, c.x - 200, 800));
            SharkNumber(g, c, "stage", Plain(g, 1, c.x - 200, 800));
            c.Rig(true);
            SharkActs(g, c, "Swim");
            c.Wait(5);
            var gone = Ask(g, KeptAs(g, "stage", c.x - 200, 900), false, 1.5f, c.x, 600);
            c.Next(gone.enter, gone.ifTrue);
            SharkNumber(g, c, "stage", Plain(g, 0, c.x - 200, 800));
            c.Rig(false);

            var d = On("drags", 26000);
            SharkPut(g, d, true, axis => KeptAs(g, "t" + axis, d.x - 400, axis == "x" ? 1000 : 1300), -0.35f);
            SharkPut(g, d, false, axis => ShoreAt(g, axis, d.x - 500, axis == "x" ? 900 : 1200), -0.35f);
            SharkNumber(g, d, "speed", Plain(g, SharkDrags, d.x - 200, 800));
            SharkNumber(g, d, "stage", Plain(g, 2, d.x - 200, 800));
            d.Rig(true);
            SharkActs(g, d, "Bite");
            var trip2 = Add(g, new WaitForSecondsUnit(), d.x, 600);
            Sum(g, KeptAs(g, "far", d.x - 500, 900), 1 / SharkDrags, 0.2f, d.x - 300, 900).ConnectToValid(trip2.seconds);
            d.Next(trip2.enter, trip2.exit);
            SharkLeap(g, d);
            SharkActs(g, d, "Swim");
            d.Wait(LeapTakes * (1 - LeapSpits));
            SharkSplash(g, d);
            SharkNumber(g, d, "goes", Plain(g, -40, d.x - 200, 800));
            SharkNumber(g, d, "stage", Plain(g, 3, d.x - 200, 800));
            SharkNumber(g, d, "speed", Plain(g, 9, d.x - 200, 800));
            d.x += 600;
            SharkGoes(g, d);
            d.Wait(3);
            SharkNumber(g, d, "stage", Plain(g, 0, d.x - 200, 800));
            d.Rig(false);
            SharkSwims(g, false, 4000);
            return SaveGraph("Shark for others", g);
        }

        // ---------------------------------------------------------------- the staff that parts the sea

        const float PartOpens = 2.5f, PartShuts = 1.2f; // seconds

        static void Staff(Transform rack, Vector3 at, Action<Transform, string> look)
        {
            var staff = Tool(rack, "Staff of Moses", at, Quaternion.Euler(4, 25, 3), 0.9f);
            Set(staff.GetComponent<BSSyncedObject>(), "resetAfterSeconds", p => p.floatValue = 300); // time to bring it home, and to show it
            look(staff, "Staff");
            Grip(staff, new Vector3(0, -0.1f, 0), Quaternion.identity, 1.5f, 0.02f);
            HeldBox(staff, new Vector3(0, 0.2f, 0), new Vector3(0, 0.82f, 0), new Vector3(0.2f, 0.2f, 0.06f));
            Run(staff.gameObject, RaiseGraph(Triggers(staff, staff.gameObject)));
            foreach (string name in new[] { "was", "next word" }) Vars(staff.gameObject).Set(name, 0f);
            Vars(staff.gameObject).Set("home", staff.position);
            staff.GetComponent<Rigidbody>().useGravity = false;
        }

        static void PartedSea()
        {
            var o = new GameObject("Parted sea");
            Sound(o, "Sea parts", 1, 6, 70, false, false);
            Run(o, PartGraph());
            var kept = Vars(o);
            foreach (string name in new[] { "until", "own", "code", "way", "roars" }) kept.Set(name, -100f);
            kept.Set("open", 0f);
            var shut = new GameObject("Closes");
            shut.transform.SetParent(o.transform, false);
            Sound(shut, "Sea closes", 1, 6, 70, false, false);
            kept.Set("shut", shut.GetComponent<AudioSource>());
            Vars(GameObject.Find("Staff of Moses")).Set("sea", o);

            const int drops = 700;
            var corners = new[] { new Vector3(0, -1), new Vector3(-1, 0), new Vector3(0, 1), new Vector3(1, 0) };
            Draw(null, "Spray of the parted sea", Put(new Mesh
            {
                vertices = Enumerable.Range(0, drops).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                triangles = Enumerable.Range(0, drops).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                bounds = new Bounds(Vector3.zero, new Vector3(WaterSim.Domain * 2, 24, WaterSim.Domain * 2)),
            }, $"{Folder}/Meshes/Parted spray.asset"), MaterialAt("Parted spray", "QuestWater/World/Moses"));
        }

        /// <summary>While the trigger of the hand that holds it is pulled the sea parts before whoever does it, the way they looked; let go, it shuts.</summary>
        static ScriptGraphAsset RaiseGraph(int handles)
        {
            var g = new FlowGraph { title = "Staff of Moses", summary = "Parts the sea while its trigger is held." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            var s = new Steps(g, Add(g, new Update(), -900, 0).trigger, -600);
            // Where it belongs it stands by itself; taken away from there it falls like anything else.
            var moved = Add(g, new Greater { numeric = true }, s.x - 100, 1200);
            Do(g, typeof(Vector3), "Distance", s.x - 300, 1200, Of(g, typeof(Transform), "position", s.x - 500, 1200), Kept(g, "home", s.x - 500, 1300)).ConnectToValid(moved.a);
            moved.b.SetDefaultValue(0.12f);
            var falls = Add(g, new SetMember(new Member(typeof(Rigidbody), "useGravity")), s.x, 600);
            moved.comparison.ConnectToValid(falls.input);
            s.Next(falls.assign, falls.assigned);
            float far = s.x + 1500;
            var last = Pulled(g, handles, s.last, ref far);
            s = new Steps(g, last[0], far + 500);
            var mine = Ask(g, KeptAs(g, "mine", s.x - 200, 800), true, 0.5f, s.x, 600);
            foreach (var l in last) l.ConnectToValid(mine.enter);
            // Let go of: it shuts.
            var did = Ask(g, KeptAs(g, "was", s.x + 100, 2500), true, 0.5f, s.x + 300, 2300);
            mine.ifFalse.ConnectToValid(did.enter);
            var over = Keep(g, "was", Plain(g, 0, s.x + 400, 2500), s.x + 600, 2300);
            did.ifTrue.ConnectToValid(over.assign);
            over.assigned.ConnectToValid(Tell(g, "shut", Kept(g, "sea", s.x + 700, 2500), s.x + 900, 2300).enter);
            s = new Steps(g, mine.ifTrue, s.x + 1400);
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, s.x, 600); s.Next(ask.enter, ask.ifTrue); s.x += 600; }
            // Only the sea of the beach can part: it has to be brought home.
            Must(PlayerAxis(g, "z", s.x - 200, 900), true, -38f);
            Must(Do(g, typeof(Mathf), "Abs", s.x - 200, 900, PlayerAxis(g, "x", s.x - 350, 900)), false, 38f);
            // Where they stand and look as they begin is where it stays.
            var begins = Ask(g, KeptAs(g, "was", s.x - 200, 900), false, 0.5f, s.x, 600);
            s.Next(begins.enter, begins.ifTrue);
            var was = Keep(g, "was", Plain(g, 1, s.x - 100, 900), s.x, 600);
            s.Next(was.assign, was.assigned);
            s.x += 1000;
            // Sixteen ways, and the place in steps of 10 cm.
            s.x += 1000;
            ValueOutput Tenths(string axis, float y) => Do(g, typeof(Mathf), "Clamp", s.x - 300, y, Do(g, typeof(Mathf), "Round", s.x - 450, y, Sum(g, PlayerAxis(g, axis, s.x - 900, y), 10, 400, s.x - 650, y)), 0f, 999f);
            var way = Do(g, typeof(Mathf), "Repeat", s.x - 300, 1700, Do(g, typeof(Mathf), "Round", s.x - 450, 1700, Times(g, Of(g, typeof(Vector3), "y", s.x - 750, 1700, Of(g, typeof(Quaternion), "eulerAngles", s.x - 900, 1700, Add(g, new GetLocalUserState(), s.x - 1100, 1700).userRotation)), null, 1 / 22.5f, s.x - 600, 1700)), 16f);
            var code = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
            Give(code, 0, "_QWPartCode");
            Plus(g, Times(g, way, null, 1e6f, s.x - 150, 1700), Plus(g, Times(g, Tenths("x", 1000), null, 1000, s.x - 150, 1000), Tenths("z", 1300), s.x - 100, 1200), s.x - 50, 1000).ConnectToValid(code.inputParameters[1]);
            s.Next(code.enter, code.exit);
            // The others hear of it twice a second while it lasts.
            var due = Ask(g, Now(s.x - 300, 900), true, KeptAs(g, "next word", s.x - 300, 1000), s.x, 600);
            begins.ifFalse.ConnectToValid(due.enter);
            s.Next(due.enter, due.ifTrue);
            var later = Keep(g, "next word", Sum(g, Now(s.x - 400, 900), 1, 0.5f, s.x - 250, 900), s.x, 600);
            s.Next(later.assign, later.assigned);
            SendCode(g, s, PartWord, Global(g, "_QWPartCode", s.x - 300, 1000));
            s.last.ConnectToValid(Tell(g, "part", Kept(g, "sea", s.x - 200, 900), s.x, 600).enter);
            return SaveGraph("Staff of Moses", g);
        }

        static ScriptGraphAsset PartGraph()
        {
            var g = new FlowGraph { title = "Parted sea", summary = "Opens a way through the water for as long as somebody holds the staff's trigger. The water itself is moved in WaterWorld.shader." };
            ValueOutput Now(float x, float y) => Of(g, typeof(Time), "time", x, y);
            var heard = HearCode(g, PartWord, -2600, 0);
            var told = Add(g, new CustomEvent(), -2600, 600);
            told.name.SetDefaultValue("part");
            var own = Keep(g, "code", Global(g, "_QWPartCode", -2400, 800), -2200, 600);
            told.trigger.ConnectToValid(own.assign);
            var since = Keep(g, "own", Now(-2100, 800), -1950, 600);
            own.assigned.ConnectToValid(since.assign);
            var theirs = Ask(g, Less(g, Now(heard.x - 200, 900), KeptAs(g, "own", heard.x - 200, 1000), heard.x - 100, 900), true, 2f, heard.x, 600); // one's own word may come back
            heard.last.ConnectToValid(theirs.enter);
            var s = new Steps(g, theirs.ifTrue, heard.x + 500);
            // Open already: the same way stays open a little longer. Another one waits until this has shut.
            var shut = Ask(g, KeptAs(g, "open", s.x - 200, 900), false, 0.02f, s.x, 600);
            since.assigned.ConnectToValid(shut.enter);
            s.Next(shut.enter, shut.ifTrue);
            SetVariable Longer(float x, float y) => Keep(g, "until", Sum(g, Now(x - 300, y + 200), 1, 0.9f, x - 150, y + 200), x, y);
            var same = Ask(g, Do(g, typeof(Mathf), "Abs", s.x - 200, 2300, Less(g, KeptAs(g, "code", s.x - 500, 2300), KeptAs(g, "way", s.x - 500, 2400), s.x - 350, 2300)), false, 0.5f, s.x, 2100);
            shut.ifFalse.ConnectToValid(same.enter);
            same.ifTrue.ConnectToValid(Longer(s.x + 600, 2100).assign);
            s.x += 600;
            var until = Longer(s.x, 600);
            s.Next(until.assign, until.assigned);
            var way = Keep(g, "way", KeptAs(g, "code", s.x - 200, 900), s.x, 600);
            s.Next(way.assign, way.assigned);
            var loud = Keep(g, "roars", Plain(g, 1, s.x - 100, 900), s.x, 600);
            s.Next(loud.assign, loud.assigned);
            void Say(string letter, ValueOutput value)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, "_QWMoses" + letter);
                value.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
                s.x += 700;
            }
            s.x += 600;
            ValueOutput Way(float y) => Times(g, Whole(g, KeptAs(g, "code", s.x - 800, y), 1e-6f, s.x - 600, y), null, 22.5f * Mathf.Deg2Rad, s.x - 300, y);
            ValueOutput Place(float x, float y) => Do(g, typeof(Mathf), "Repeat", x, y, KeptAs(g, "code", x - 200, y), 1e6f);
            Say("A", Do(g, typeof(Mathf), "Sin", s.x - 100, 900, Way(900)));
            Say("B", Do(g, typeof(Mathf), "Cos", s.x - 100, 900, Way(900)));
            Say("X", Sum(g, Whole(g, Place(s.x - 700, 900), 0.001f, s.x - 500, 900), 0.1f, -40, s.x - 200, 900));
            Say("Z", Sum(g, Do(g, typeof(Mathf), "Repeat", s.x - 400, 900, KeptAs(g, "code", s.x - 600, 900), 1000f), 0.1f, -40, s.x - 200, 900));
            // It sounds from the middle of the way.
            var middle = Triple(g, s.x, 600);
            foreach (var (letter, along, i) in new[] { ("X", "A", 0), ("Z", "B", 2) })
                Plus(g, Global(g, "_QWMoses" + letter, s.x - 500, 900 + 200 * i), Times(g, Global(g, "_QWMoses" + along, s.x - 500, 1000 + 200 * i), null, 9, s.x - 350, 1000 + 200 * i), s.x - 200, 900 + 200 * i).ConnectToValid(middle.inputParameters[i]);
            Give(middle, 1, 0.5f);
            s.Next(middle.enter, middle.exit);
            var put = Add(g, new SetMember(new Member(typeof(Transform), "position")), s.x, 600);
            middle.result.ConnectToValid(put.input);
            s.Next(put.assign, put.assigned);
            var roar = Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), s.x, 600);
            s.Next(roar.enter, roar.exit);

            var stop = Add(g, new CustomEvent(), -2600, 3000);
            stop.name.SetDefaultValue("shut");
            stop.trigger.ConnectToValid(Keep(g, "until", Now(-2500, 3200), -2300, 3000).assign);

            // How far open it is now.
            var u = new Steps(g, Add(g, new Update(), -2600, 5000).trigger, -1200);
            ValueOutput Held(float x, float y) => Do(g, typeof(Mathf), "Clamp01", x, y, Do(g, typeof(Mathf), "Ceil", x - 100, y, Less(g, KeptAs(g, "until", x - 400, y), Now(x - 400, y + 100), x - 200, y)));
            var open = Keep(g, "open", Do(g, typeof(Mathf), "MoveTowards", u.x - 100, 5300, KeptAs(g, "open", u.x - 300, 5200), Held(u.x - 300, 5400),
                Times(g, Of(g, typeof(Time), "deltaTime", u.x - 400, 5600), Do(g, typeof(Mathf), "Lerp", u.x - 400, 5700, 1 / PartShuts, 1 / PartOpens, Held(u.x - 600, 5700)), 1, u.x - 250, 5600)), u.x, 5000);
            u.Next(open.assign, open.assigned);
            // As it begins to shut the roar ends in a crash.
            var ends = Ask(g, Plus(g, Held(u.x - 300, 6200), Less(g, Plain(g, 1, u.x - 500, 6400), KeptAs(g, "roars", u.x - 500, 6500), u.x - 300, 6400), u.x - 150, 6200), false, 0.5f, u.x, 5000);
            u.Next(ends.enter, ends.ifFalse);
            var quiet = Keep(g, "roars", Plain(g, 0, u.x, 6200), u.x + 200, 6000);
            ends.ifTrue.ConnectToValid(quiet.assign);
            var hush = Add(g, new InvokeMember(new Member(typeof(AudioSource), "Stop", Type.EmptyTypes)), u.x + 500, 6000);
            quiet.assigned.ConnectToValid(hush.enter);
            hush.exit.ConnectToValid(Call(g, typeof(AudioSource), "Play", u.x + 800, 6000, Kept(g, "shut", u.x + 600, 6200)).enter);
            u.x += 900;
            var tell = SetGlobal(g, "SetGlobalFloat", typeof(float), u.x, 5000);
            Give(tell, 0, "_QWMosesU");
            KeptAs(g, "open", u.x - 200, 5200).ConnectToValid(tell.inputParameters[1]);
            u.Next(tell.enter, tell.exit);
            // Between the walls no wave pushes.
            void Must(ValueOutput a, bool above, object than) { var ask = Ask(g, a, above, than, u.x, 5000); u.Next(ask.enter, ask.ifTrue); u.x += 900; }
            Must(KeptAs(g, "open", u.x - 200, 5200), true, 0.3f);
            ValueOutput Off(string axis, float y) => Less(g, PlayerAxis(g, axis == "X" ? "x" : "z", u.x - 600, y), Global(g, "_QWMoses" + axis, u.x - 600, y + 100), u.x - 400, y);
            Must(Do(g, typeof(Mathf), "Abs", u.x - 100, 5300, Less(g, Times(g, Off("X", 5300), Global(g, "_QWMosesB", u.x - 400, 5500), 1, u.x - 300, 5300), Times(g, Off("Z", 5700), Global(g, "_QWMosesA", u.x - 400, 5900), 1, u.x - 300, 5700), u.x - 200, 5300)), false, 1.7f);
            Must(Plus(g, Times(g, Off("X", 5300), Global(g, "_QWMosesA", u.x - 400, 5500), 1, u.x - 300, 5300), Times(g, Off("Z", 5700), Global(g, "_QWMosesB", u.x - 400, 5900), 1, u.x - 300, 5700), u.x - 200, 5300), true, -1f);
            var calm = SetGlobal(g, "SetGlobalFloat", typeof(float), u.x, 5000);
            Give(calm, 0, "_QWRides");
            Now(u.x - 200, 5200).ConnectToValid(calm.inputParameters[1]);
            u.Next(calm.enter, calm.exit);
            return SaveGraph("Parted sea", g);
        }
    }
}
