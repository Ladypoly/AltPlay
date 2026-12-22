using System;
using System.Collections.Generic;
using System.Linq;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// A reef east of the island, in a basin deep enough to dive in: coral, shoals that part, a turtle, a manta, and seven clams with a pearl each.
    /// Whoever has all seven sees the message bottle come for certain. A pole with fishing floats marks the place from the beach.
    /// It is there only while this player's head is under water near it; and while it is under water anywhere, what stands in the air is not drawn.
    /// So neither ever pays for the other.
    /// </summary>
    public static partial class WorldSetup
    {
        internal static readonly Vector2 ReefAt = new(58, 8); // these are also in ReefConst.hlsl
        const float ReefWide = 20, ReefDeep = 4.8f;
        const float ReefShows = 46, ReefClear = 30;           // metres from its middle: from where on it is there, and its water clears
        const float ReefBoards = 30;                          // nearer than this it is there for those who stand on a board too: they fall in
        const float SeeUnder = 40;                            // further than this nothing shows through the water
        const int PearlCount = 7;

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        /// <summary>The floor, as walked on. Outside the basin it is the flat ground of the open sea.</summary>
        static float ReefBed(float x, float z)
        {
            float r = Vector2.Distance(new Vector2(x, z), ReefAt);
            float bumps = (Mathf.PerlinNoise(x * 0.17f + 7, z * 0.17f + 3) - 0.5f) * 0.9f + (Mathf.PerlinNoise(x * 0.5f, z * 0.5f) - 0.5f) * 0.22f;
            return ColliderBake.Wade - ReefDeep * Smooth(19.5f, 4.5f, r) + bumps * Smooth(19.5f, 12, r);
        }

        /// <summary>Last of all: it looks at everything that is there.</summary>
        static void Reef()
        {
            var dice = new Random(11);
            float Any(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var solid = MaterialAt("Reef", "QuestWater/World/Reef");
            Material Kind(string name, string keyword, string flag, bool thin)
            {
                var m = MaterialAt(name, "QuestWater/World/Reef");
                m.EnableKeyword(keyword);
                m.SetFloat(flag, 1);
                if (thin) m.SetFloat("_Cull", 0);
                EditorUtility.SetDirty(m);
                return m;
            }
            var floorLook = Kind("Reef floor", "SAND", "_Sand", false);
            var thinLook = Kind("Reef weed", "THIN", "_Thin", true);
            var clamLook = Kind("Reef clams", "CLAM", "_Clam", true);

            // ---- the ground, always there: who wades in may not fall through it
            var ground = new GameObject("Reef ground");
            var basin = ground.AddComponent<MeshCollider>();
            basin.sharedMesh = Put(ReefFloor(false, null), $"{Folder}/Meshes/Reef ground.asset");
            var root = new GameObject("Reef").transform;

            var rocks = new List<(Vector3 at, float size)>();
            var marks = new List<(Vector3 at, float wide)>(); // what stands on the floor, to darken the sand round it
            var pieces = new ReefPieces();
            Vector3 On(float angle, float away) => new(ReefAt.x + Mathf.Cos(angle * Mathf.Deg2Rad) * away, 0, ReefAt.y + Mathf.Sin(angle * Mathf.Deg2Rad) * away);
            Mesh Of(string what) => Hut("Reef" + what)["Hut wood 0"];

            void Rock(string file, Vector3 at, Quaternion turn, float size, bool hollow)
            {
                var mesh = Of(file);
                pieces.Add(mesh, Matrix4x4.TRS(at, turn, hollow ? Vector3.one * size : new Vector3(size, 1.35f * size, size)), null, 1, false, crust: true);
                var o = new GameObject("Rock");
                o.transform.SetParent(ground.transform, false);
                o.transform.SetPositionAndRotation(at, turn);
                o.transform.localScale = hollow ? Vector3.one * size : new Vector3(size, 1.35f * size, size);
                var c = o.AddComponent<MeshCollider>();
                var bare = new Mesh { vertices = mesh.vertices, triangles = mesh.triangles };
                c.sharedMesh = Put(bare, $"{Folder}/Meshes/Reef rock {file}.asset");
                c.convex = false; // it never moves
                if (!hollow) marks.Add((at, size * 1.15f));
            }
            var gate = On(100, 6.5f);
            gate.y = ReefBed(gate.x, gate.z) - 0.35f;
            Rock("arch", gate, Quaternion.Euler(0, 25, 0), 1.05f, true);
            foreach (float side in new[] { -1f, 1f }) marks.Add((gate + Quaternion.Euler(0, 25, 0) * new Vector3(2.5f * side, 0, 0), 1.5f));
            foreach (var (angle, away, size) in new[]
                     {
                         (10f, 7f, 1.7f), (24f, 8.6f, 1.1f), (48f, 13f, 1.5f), (78f, 14.5f, 1.2f), (135f, 11f, 1.6f), (147f, 12.6f, 1.0f), (180f, 6f, 1.2f), (205f, 14f, 1.4f),
                         (232f, 9.5f, 1.9f), (246f, 11.5f, 1.2f), (275f, 14.5f, 1.3f), (300f, 6.5f, 1.4f), (318f, 11.5f, 1.8f), (330f, 13f, 1.0f), (352f, 15.5f, 1.2f), (65f, 3f, 0.9f),
                     })
            {
                var at = On(angle, away);
                at.y = ReefBed(at.x, at.z) - 0.12f * size;
                Rock(dice.Next(2) == 0 ? "boulder" : "bouldertwo", at, Quaternion.Euler(Any(-9, 9), Any(0, 360), Any(-9, 9)), size, false);
                rocks.Add((at, size));
            }
            Physics.SyncTransforms();

            // ---- clams, on open sand, looking at the middle
            var spots = new AotList();
            var clams = new List<(Vector3 hinge, Vector3 axis, Mesh mesh, Matrix4x4 at, bool pearl)>();
            var presses = new List<Vector3>();
            foreach (var (angle, away) in new[] { (350f, 4f), (35f, 11f), (110f, 11.5f), (165f, 9f), (215f, 5.5f), (262f, 8.5f), (340f, 9.5f) })
            {
                var at = On(angle, away);
                at.y = ReefBed(at.x, at.z);
                var inwards = new Vector3(ReefAt.x - at.x, 0, ReefAt.y - at.z);
                var turn = Quaternion.LookRotation(-inwards.normalized) * Quaternion.Euler(-10, Any(-25, 25), 0);
                const float size = 1.35f;
                // Its bowl lies on the sand, and none of that comes up through its middle.
                float low = -(turn * new Vector3(0, -0.24f, -0.30f) * size).y;
                var place = Matrix4x4.TRS(at + Vector3.up * (low + 0.05f), turn, Vector3.one * size);
                pieces.Add(Of("clam"), place, null, 1, false);
                clams.Add((place.GetPosition(), -(turn * Vector3.right), Of("lid"), place, false));
                var pearl = place.MultiplyPoint(new Vector3(0, -0.085f, -0.30f));
                clams.Add((pearl, Vector3.up, Of("pearl"), Matrix4x4.TRS(pearl, Quaternion.identity, Vector3.one * 1.9f), true));
                presses.Add(pearl);
                spots.Add(pearl);
                marks.Add((at, 0.9f));
            }

            // ---- what grows there
            var taken = new List<(Vector3 at, float wide)>();
            int Grow(string what, int many, float small, float big, float wide, float high, float[] hues, bool thin, float onRocks, Func<Vector3> where = null, float lean = 0.5f)
            {
                var mesh = Of(what);
                int done = 0;
                for (int tries = 0; done < many && tries < many * 60; tries++)
                {
                    Vector3 from;
                    if (where != null) from = where();
                    else if (Any(0, 1) < onRocks)
                    {
                        var (at, broad) = rocks[dice.Next(rocks.Count)];
                        from = at + Quaternion.Euler(0, Any(0, 360), 0) * Vector3.forward * (broad * Mathf.Sqrt(Any(0, 1)) * 1.75f);
                    }
                    else from = On(Any(0, 360), 19.6f * Mathf.Sqrt(Any(0.02f, 1)));
                    from.y = -0.5f;
                    if (!Physics.Raycast(from, Vector3.down, out var hit, 8, 1)) continue;
                    float size = Any(small, big), w = wide * size;
                    if (hit.normal.y < 0.45f || hit.point.y + high * size > -0.55f) continue;
                    if (presses.Any(p => (p - hit.point).sqrMagnitude < (0.75f + w) * (0.75f + w)) || taken.Any(t => (t.at - hit.point).magnitude < 0.75f * (t.wide + w))) continue;
                    var up = Vector3.Slerp(Vector3.up, hit.normal, lean);
                    var turn = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Any(0, 360), 0);
                    float hue = hues == null ? -1 : hues[dice.Next(hues.Length)] + Any(-0.02f, 0.02f), light = Any(0.8f, 1.2f);
                    pieces.Add(mesh, Matrix4x4.TRS(hit.point - up * 0.03f, turn, Vector3.one * size), c => Hued(c, hue, light), size, thin, high);
                    taken.Add((hit.point, w));
                    if (w > 0.2f && hit.collider == basin) marks.Add((hit.point, w));
                    done++;
                }
                return done;
            }
            var count = new List<string>();
            void Say(string what, int n) => count.Add($"{n} {what}");
            Say("table", Grow("table", 17, 0.6f, 1.6f, 0.85f, 0.8f, new[] { 0.22f, 0.09f, 0.48f, 0.80f }, false, 0.6f, lean: 0.25f));
            Say("brain", Grow("brain", 30, 0.35f, 1.4f, 0.5f, 0.55f, new[] { 0.16f, 0.32f, 0.04f, 0.90f }, false, 0.45f));
            Say("staghorn", Grow("staghorn", 78, 0.8f, 1.9f, 0.34f, 0.65f, new[] { 0.08f, 0.72f, 0.58f, 0.95f, 0.13f }, false, 0.75f));
            Say("sponge", Grow("sponge", 14, 0.5f, 1.3f, 0.3f, 1f, new[] { 0.09f, 0.14f, 0.97f, 0.05f }, false, 0.8f, lean: 0.35f));
            Say("anemone", Grow("anemone", 11, 0.6f, 1.05f, 0.4f, 0.5f, new[] { 0.86f, 0.45f, 0.06f }, false, 0.7f, lean: 0.8f));
            Say("fan", Grow("fan", 44, 0.9f, 1.7f, 0.42f, 0.8f, new[] { 0.92f, 0.79f, 0.04f, 0.12f }, true, 0.75f));
            Say("kelp", Grow("kelp", 26, 0.65f, 1.15f, 0.28f, 2.75f, null, true, 0, () => On(Any(50, 88), Any(8, 16)), 0.1f)
                + Grow("kelp", 14, 0.6f, 1.0f, 0.28f, 2.75f, null, true, 0, () => On(Any(285, 312), Any(7, 14)), 0.1f));
            Say("grass", Grow("grass", 90, 0.6f, 1.15f, 0.2f, 0.7f, null, true, 0, () => On(Any(0, 360), 19.8f - 6 * Any(0, 1) * Any(0, 1)), 0.3f));

            Draw(root, "Floor", Put(ReefFloor(true, marks), $"{Folder}/Meshes/Reef floor.asset"), floorLook);
            int points = pieces.Draw(root, solid, thinLook);
            Draw(root, "Lids and pearls", Put(ClamMesh(clams), $"{Folder}/Meshes/Reef clams.asset"), clamLook);
            Draw(root, "Animals", Put(ReefAnimals(dice, Of), $"{Folder}/Meshes/Reef animals.asset"), MaterialAt("Reef animals", "QuestWater/World/Fish"));
            var bits = Quads(Enumerable.Repeat(0f, 9).Concat(Enumerable.Repeat(1f, 56)).Concat(Enumerable.Repeat(2f, 90)).Concat(Enumerable.Repeat(3f, 34)), 1);
            bits.bounds = new Bounds(new Vector3(ReefAt.x, -3, ReefAt.y), new Vector3(110, 12, 110)); // its dust goes along with the eyes
            Draw(root, "Light and bubbles", Put(bits, $"{Folder}/Meshes/Reef bits.asset"), MaterialAt("Reef bits", "QuestWater/World/ReefBits"));
            Run(root.gameObject, SwimGraph());
            foreach (string name in new[] { "x0", "y0", "z0", "x1", "y1", "z1", "dx", "dy", "dz", "px", "py", "pz", "pull0", "pull1", "does", "was", "falls", "turn" }) Vars(root.gameObject).Set(name, 0f);

            // ---- pearls: a click on one counts as well, for those without hands in there
            var pearls = new GameObject("Pearls");
            var kept = Vars(pearls);
            foreach (string name in new[] { "target", "now", "mask", "clam", "weight", "key" }) kept.Set(name, 0f);
            kept.Set("heard", false);
            kept.Set("spots", spots);
            kept.Set("bell", Sound(Place("Bell", Vector3.zero, pearls.transform), "Pearl", 1f, 0, 0, false, false));
            kept.Set("all", Sound(Place("All", Vector3.zero, pearls.transform), "Treasure", 1f, 0, 0, false, false));
            Run(pearls, ShareGraph("Pearls"));
            Run(pearls, PearlGraph());
            for (int i = 0; i < presses.Count; i++)
            {
                var o = new GameObject($"Pearl {i}") { layer = 5 };
                o.transform.SetParent(root, false);
                o.transform.position = presses[i];
                o.AddComponent<BoxCollider>().size = Vector3.one * 0.3f;
                Vars(o).Set("clam", (float)i);
                Run(o, PearlPressGraph());
            }

            var pole = Draw(null, "Reef marker", Toy("Reefmarker"), Prop("Moving wood", "Hut.png", Color.white, false, 2048));
            pole.SetPositionAndRotation(new Vector3(38.2f, 0, 4.5f), Quaternion.Euler(0, 200, 4));

            // ---- what is drawn when
            var hum = Place("Sound under water", Vector3.zero);
            Sound(hum, "Below", 0.9f, 0, 0, true, true, true);
            hum.SetActive(false);
            root.gameObject.SetActive(false);
            var above = new AotList();
            var near = new AotList();
            var airOnly = new HashSet<string> { "Rain", "Gulls that circle", "Flames", "Balls of water", "Jets of water", "Spray of the parted sea", "Drops before the eyes" };
            bool Airs(Renderer r) => airOnly.Contains(r.transform.root.name) || r.name.EndsWith(" spray");
            foreach (var o in ground.scene.GetRootGameObjects().Where(o => o != root.gameObject))
                foreach (var r in o.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name is "Far sea" or "Splashes") continue;
                    bool loose = r.GetComponentInParent<Rigidbody>(true);
                    if (Airs(r) || !loose && r.gameObject.activeInHierarchy && r.bounds.min.y > 0.3f) above.Add(r);
                    else near.Add(r);
                }
            var heard = new AotList();
            foreach (string name in new[] { "Sounds", "Sounds of the weather" })
                foreach (var a in GameObject.Find(name).GetComponentsInChildren<AudioSource>(true)) heard.Add(a);
            var under = new GameObject("Under water");
            var its = Vars(under);
            foreach (string name in new[] { "under", "looks", "index", "away", "reef on", "turn" }) its.Set(name, 0f);
            its.Set("above", above);
            its.Set("near", near);
            its.Set("sounds", heard);
            its.Set("reef", root.gameObject);
            its.Set("hum", hum);
            Run(under, UnderGraph(near.Count));
            Run(under, ReefGraph());
            Debug.Log($"Reef: {string.Join(", ", count)}; {points} points in rock and coral, {root.GetComponentsInChildren<MeshFilter>(true).Sum(f => (int)f.sharedMesh.GetIndexCount(0) / 3)} triangles in all. Under water {above.Count} things are not drawn, {near.Count} only when near, {heard.Count} not heard.");
        }

        static Color Hued(Color c, float hue, float light)
        {
            if (hue < 0) return c * light;
            Color.RGBToHSV(new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b)), out _, out float s, out float v);
            var made = Color.HSVToRGB(Mathf.Repeat(hue, 1), Mathf.Clamp01(s * 0.74f + 0.06f), Mathf.Clamp01(v * light * 0.9f));
            return new Color(made.r, made.g, made.b, c.a);
        }

        // ---------------------------------------------------------------- meshes

        /// <summary>Rock, coral and weed, put together by eighths of the reef, so that what is behind the back is not drawn.</summary>
        sealed class ReefPieces
        {
            readonly List<Vector3>[] v = new List<Vector3>[16], n = new List<Vector3>[16];
            readonly List<Vector2>[] uv = new List<Vector2>[16];
            readonly List<Color32>[] c = new List<Color32>[16];
            readonly List<int>[] t = new List<int>[16];

            public ReefPieces()
            {
                for (int i = 0; i < 16; i++) (v[i], n[i], uv[i], c[i], t[i]) = (new(), new(), new(), new(), new());
            }

            public void Add(Mesh mesh, Matrix4x4 at, Func<Color, Color> tint, float size, bool thin, float high = 0, bool crust = false)
            {
                var p = at.GetPosition();
                float angle = Mathf.Repeat(Mathf.Atan2(p.z - ReefAt.y, p.x - ReefAt.x) / (2 * Mathf.PI), 1);
                int k = Mathf.Min((int)(angle * 8), 7) + (thin ? 8 : 0), first = v[k].Count;
                Vector3[] points = mesh.vertices, ways = mesh.normals;
                var u = mesh.uv;
                var colors = mesh.colors;
                for (int i = 0; i < points.Length; i++)
                {
                    v[k].Add(at.MultiplyPoint3x4(points[i]));
                    n[k].Add(at.MultiplyVector(ways[i]).normalized);
                    uv[k].Add(new Vector2(u[i].y, 0));
                    var color = tint == null ? colors[i] : tint(colors[i]);
                    if (high > 0) color *= Mathf.Lerp(0.42f, 1, Mathf.Clamp01(points[i].y / high * 1.7f)); // little light comes in between
                    if (crust)
                    {
                        // Old rock is grown over, in patches: rose, ochre, olive.
                        var w = v[k][^1];
                        float Patch(float off) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 0.68f, Mathf.PerlinNoise(w.x * 0.9f + w.y * 0.7f + off, w.z * 0.9f - w.y * 0.5f + off)));
                        color = Color.Lerp(color, new Color(0.46f, 0.17f, 0.24f), 0.75f * Patch(11));
                        color = Color.Lerp(color, new Color(0.50f, 0.30f, 0.10f), 0.7f * Patch(37));
                        color = Color.Lerp(color, new Color(0.17f, 0.24f, 0.10f), 0.8f * Patch(73));
                        color *= Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01(n[k][^1].y * 0.6f + 0.5f));
                    }
                    color.a = Mathf.Clamp01(u[i].x * size * 0.5f);
                    c[k].Add(color);
                }
                t[k].AddRange(mesh.triangles.Select(i => first + i));
            }

            public int Draw(Transform root, Material solid, Material thin)
            {
                for (int k = 0; k < 16; k++)
                {
                    if (v[k].Count == 0) continue;
                    var m = new Mesh();
                    m.SetVertices(v[k]);
                    m.SetNormals(n[k]);
                    m.SetUVs(0, uv[k]);
                    m.SetColors(c[k]);
                    m.SetTriangles(t[k], 0);
                    m.RecalculateBounds();
                    var b = m.bounds;
                    b.Expand(1.2f); // it sways
                    m.bounds = b;
                    WorldSetup.Draw(root, (k < 8 ? "Coral " : "Weed ") + k % 8, Put(m, $"{Folder}/Meshes/Reef part {k}.asset"), k < 8 ? solid : thin);
                }
                return v.Sum(l => l.Count);
            }
        }

        /// <summary>Rings round the middle. As seen, it runs out under the floor of the open sea; as walked on, it goes on flat over the gap in that.</summary>
        static Mesh ReefFloor(bool seen, List<(Vector3 at, float wide)> marks)
        {
            const int round = 72;
            var rings = Enumerable.Range(0, 27).Select(i => 0.75f * i).Append(20.4f).Concat(seen ? new[] { 21.5f, 23.5f, 26, 29, 33 } : new[] { 24f, 30f }).ToArray();
            var v = new List<Vector3>();
            var c = new List<Color32>();
            var t = new List<int>();
            foreach (float r in rings)
                for (int i = 0; i < round; i++)
                {
                    float a = 2 * Mathf.PI * i / round, x = ReefAt.x + r * Mathf.Cos(a), z = ReefAt.y + r * Mathf.Sin(a);
                    var p = new Vector3(x, r <= 20 ? ReefBed(x, z) : ColliderBake.Wade - (seen ? 5 * Smooth(20, 33, r) : 0), z);
                    float light = 1;
                    if (marks != null)
                        foreach (var (at, wide) in marks) light *= 1 - 0.5f * Mathf.Clamp01(1.35f - new Vector2(p.x - at.x, p.z - at.z).magnitude / Mathf.Max(wide, 0.01f));
                    v.Add(p);
                    c.Add(Color.white * Mathf.Max(light, 0.3f));
                }
            for (int j = 0; j < rings.Length - 1; j++)
                for (int i = 0; i < round; i++)
                {
                    int a = j * round + i, b = j * round + (i + 1) % round;
                    if (j > 0) t.AddRange(new[] { a, b, a + round });
                    t.AddRange(new[] { b, b + round, a + round });
                }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            if (seen) { m.SetColors(c); m.SetUVs(0, new Vector2[v.Count]); }
            return m;
        }

        static Mesh ClamMesh(List<(Vector3 hinge, Vector3 axis, Mesh mesh, Matrix4x4 at, bool pearl)> parts)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color32>();
            var hinge = new List<Vector4>();
            var axis = new List<Vector4>();
            var t = new List<int>();
            for (int k = 0; k < parts.Count; k++)
            {
                var part = parts[k];
                int first = v.Count;
                v.AddRange(part.mesh.vertices.Select(p => part.at.MultiplyPoint3x4(p)));
                n.AddRange(part.mesh.normals.Select(p => part.at.MultiplyVector(p).normalized));
                uv.AddRange(part.mesh.uv.Select(p => new Vector2(p.y, 0)));
                c.AddRange(part.mesh.colors.Select(p => { p.a = 0; return (Color32)p; }));
                hinge.AddRange(Enumerable.Repeat(new Vector4(part.hinge.x, part.hinge.y, part.hinge.z, k / 2), part.mesh.vertexCount));
                axis.AddRange(Enumerable.Repeat(new Vector4(part.axis.x, part.axis.y, part.axis.z, part.pearl ? 1 : 0), part.mesh.vertexCount));
                t.AddRange(part.mesh.triangles.Select(i => first + i));
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetUVs(1, hinge);
            m.SetUVs(2, axis);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(2);
            m.bounds = b;
            return m;
        }

        /// <summary>Every animal once, at zero; the shader takes each to its place, see FishWorld.shader.</summary>
        static Mesh ReefAnimals(Random dice, Func<string, Mesh> of)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            var who = new List<Vector4>();
            var way = new List<Vector4>();
            var t = new List<int>();
            int shoal = 0;
            void Swim(string what, int kind, int many, float size, int turns, float away, float high, float strays)
            {
                var mesh = of(what);
                var uv = mesh.uv;
                for (int k = 0; k < many; k++)
                {
                    int first = v.Count;
                    float own = size * (0.8f + 0.4f * (float)dice.NextDouble());
                    v.AddRange(mesh.vertices);
                    n.AddRange(mesh.normals);
                    c.AddRange(mesh.colors.Select((q, i) => { q.a = kind == 0 ? 0 : uv[i].x; return (Color32)q; }));
                    who.AddRange(Enumerable.Repeat(new Vector4(shoal, (k + 1f) / many, kind, own), uv.Length));
                    way.AddRange(Enumerable.Repeat(new Vector4(turns, away, high, strays), uv.Length));
                    t.AddRange(mesh.triangles.Select(i => first + i));
                }
                shoal++;
            }
            Swim("slimfish", 0, 40, 0.30f, 58, 8, -2.7f, 1.7f);
            Swim("slimfish", 0, 34, 0.28f, -52, 11, -2.0f, 1.5f);
            Swim("slimfish", 0, 30, 0.23f, 76, 5, -4.1f, 1.2f);
            Swim("butterflyfish", 0, 10, 0.32f, 19, 6.5f, -4.4f, 1.4f);
            Swim("butterflyfish", 0, 8, 0.30f, -15, 11, -3.2f, 1.2f);
            Swim("butterflyfish", 0, 9, 0.27f, 23, 13, -2.6f, 1.2f);
            Swim("turtle", 1, 1, 0.85f, 24, 8, -2.6f, 0);
            Swim("manta", 2, 1, 0.95f, -31, 10, -1.9f, 0);
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, who);
            m.SetUVs(1, way);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(new Vector3(ReefAt.x, -3, ReefAt.y), new Vector3(42, 8, 42));
            return m;
        }

        // ---------------------------------------------------------------- graphs

        static void Says(Steps s, string name, ValueOutput value, float y)
        {
            var set = SetGlobal(s.g, "SetGlobalFloat", typeof(float), s.x, y);
            Give(set, 0, name);
            value.ConnectToValid(set.inputParameters[1]);
            s.Next(set.enter, set.exit);
            s.x += 250;
        }

        /// <summary>Metres of still water over this player's eyes; far below zero while the great wave is about, for then nothing may be missing.</summary>
        static ValueOutput Submerged(FlowGraph g, float x, float y) => Less(g, Sum(g, Global(g, "_QWSetTide", x, y), 0.1f, 0, x + 200, y),
            Plus(g, Global(g, "_QWMeY", x, y + 200), Times(g, Do(g, typeof(Mathf), "Max", x + 200, y + 350, Global(g, "_QWTsunami", x, y + 350), Global(g, "_QWFlood", x, y + 450)), null, 1000, x + 350, y + 350), x + 500, y + 200), x + 650, y);

        /// <summary>
        /// Goes on in every frame while the eyes are under water, and looks ten times a second else. Down only after a while, up at once and a hand's
        /// breadth too early: whoever comes up finds everything in its place.
        /// </summary>
        static ScriptGraphAsset UnderGraph(int near)
        {
            var g = new FlowGraph { title = "Under water", summary = "Under water, what stands in the air is not drawn nor heard, above it is the other way round." };
            Type look = typeof(Renderer);
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            void Each(Steps s, string list, Type type, string member, bool value, float y)
            {
                var each = Add(g, new ForEach(), s.x, y);
                Kept(g, list, s.x - 200, y + 200).ConnectToValid(each.collection);
                s.Next(each.enter, each.exit);
                Puts(new Steps(g, each.body, s.x), type, member, value, y - 400, each.currentItem);
                s.x += 300;
            }
            var (below, over) = Fork(new Steps(g, Add(g, new Update(), -1500, 0).trigger, -1200), K("under", -1200, 300), true, 0.5f, 0);

            // ---- above: is it time to go down?
            {
                const float y = 5000;
                var clock = Add(g, new Cooldown(), over.x, y);
                clock.duration.SetDefaultValue(0.1f);
                over.Next(clock.enter, clock.exitReady);
                over.x += 800;
                var (deep, shallow) = Fork(over, Submerged(g, over.x - 800, y + 400), true, 0.35f, y);
                Holds(shallow, "looks", 0, y + 900);
                // A metre down no wave has done it: then at once, so that the water brakes who falls in.
                Holds(deep, "looks", Plus(g, Sum(g, K("looks", deep.x - 400, y + 300), 1, 1, deep.x - 200, y + 300),
                    Times(g, Do(g, typeof(Mathf), "InverseLerp", deep.x - 400, y + 600, 0.8f, 0.9f, Submerged(g, deep.x - 1200, y + 600)), null, 3, deep.x - 250, y + 600), deep.x - 100, y + 300), y);
                var (down, _) = Fork(deep, K("looks", deep.x, y + 300), true, 3.5f, y);
                Holds(down, "under", 1, y);
                Holds(down, "looks", 0, y);
                Turned(down, "hum", true, y);
                Each(down, "sounds", typeof(AudioSource), "mute", true, y);
                Each(down, "above", look, "forceRenderingOff", true, y);
            }
            // ---- below: coming up?
            below.x += 800;
            var (stays, comesUp) = Fork(below, Submerged(g, below.x - 800, 400), true, 0.17f, 0);
            {
                const float y = 2500;
                Holds(comesUp, "under", 0, y);
                Each(comesUp, "above", look, "forceRenderingOff", false, y);
                Each(comesUp, "near", look, "forceRenderingOff", false, y);
                Each(comesUp, "sounds", typeof(AudioSource), "mute", false, y);
                Turned(comesUp, "hum", false, y);
            }
            // In each frame, one thing: is it near enough to show through the water?
            var s = stays;
            s.x += 900;
            Holds(s, "index", Do(g, typeof(Mathf), "Repeat", s.x - 150, 3300, Sum(g, K("index", s.x - 500, 3300), 1, 1, s.x - 300, 3300), (float)near), 3000);
            var item = Add(g, new GetListItem(), s.x, 3300);
            Kept(g, "near", s.x - 300, 3300).ConnectToValid(item.list);
            Do(g, typeof(Mathf), "FloorToInt", s.x - 200, 3500, K("index", s.x - 400, 3500)).ConnectToValid(item.index);
            var me = Triple(g, s.x, 3000);
            foreach (var (axis, k) in new[] { ("X", 0), ("Y", 1), ("Z", 2) }) Global(g, "_QWMe" + axis, s.x - 300, 3800 + 150 * k).ConnectToValid(me.inputParameters[k]);
            s.Next(me.enter, me.exit);
            var far = Add(g, new Greater { numeric = true }, s.x + 400, 3300);
            Call(g, typeof(Bounds), "SqrDistance", s.x + 250, 3300, Of(g, look, "bounds", s.x + 100, 3300, item.item), me.result).result.ConnectToValid(far.a);
            far.b.SetDefaultValue(SeeUnder * SeeUnder);
            s.x += 600;
            Puts(s, look, "forceRenderingOff", far.comparison, 3000, item.item);
            return SaveGraph("Under water", g);
        }

        /// <summary>
        /// How far the reef's middle is, and all that hangs on that. The reef is there before the eyes go under: from a metre above the still sea on,
        /// and close by from three and a half.
        /// The sea hides it until then.
        /// </summary>
        static ScriptGraphAsset ReefGraph()
        {
            const float y = 0, low = -1;
            var g = new FlowGraph { title = "Reef near", summary = "Shows the reef to those who swim or dive near it, and clears the water there." };
            ValueOutput K(string name, float x, float at) => KeptAs(g, name, x, at);
            var start = new Steps(g, Add(g, new Start(), -1500, -1800).trigger, -1200);
            foreach (string name in new[] { "_QWReef", "_QWReefOn", "_QWRest" }) Says(start, name, Plain(g, 0, start.x - 200, -1600), -1800);
            var s = new Steps(g, Often(g, "next reef", 0.08f, -1900, y), -900);
            var flat = Triple(g, s.x, y);
            Global(g, "_QWMeX", s.x - 300, 300).ConnectToValid(flat.inputParameters[0]);
            Give(flat, 1, 0f);
            Global(g, "_QWMeZ", s.x - 300, 500).ConnectToValid(flat.inputParameters[2]);
            s.Next(flat.enter, flat.exit);
            Holds(s, "away", Do(g, typeof(Vector3), "Distance", s.x - 100, 300, flat.result, new Vector3(ReefAt.x, 0, ReefAt.y)), y);
            ValueOutput Within(float from, float to, float x) => Do(g, typeof(Mathf), "InverseLerp", x - 150, 300, from, to, K("away", x - 400, 300));
            Says(s, "_QWReef", Within(ReefClear, ReefWide - 1, s.x), y);
            Says(s, "_QWRest", Times(g, Within(ReefWide + 7.1f, ReefWide + 7, s.x), K("under", s.x - 400, 500), 1, s.x - 50, 300), y);
            s.x += 900;
            // Once it is there it stays three metres longer, and half a metre higher.
            var wants = Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 100, 300, ReefShows + 0.1f, ReefShows,
                    Plus(g, K("away", s.x - 600, 300), Sum(g, K("reef on", s.x - 600, 500), -3, 0, s.x - 400, 500), s.x - 250, 300)),
                Do(g, typeof(Mathf), "InverseLerp", s.x - 100, 700, low - 0.02f, low, Plus(g, Submerged(g, s.x - 1000, 700),
                    Plus(g, Sum(g, K("reef on", s.x - 600, 900), 0.5f, 0, s.x - 400, 900), Times(g, Do(g, typeof(Mathf), "InverseLerp", s.x - 600, 1100, ReefBoards + 2, ReefBoards, K("away", s.x - 800, 1100)), null, 2.5f, s.x - 400, 1100), s.x - 320, 900), s.x - 250, 700)), 1, s.x + 50, 300);
            var (turns, _) = Fork(s, Do(g, typeof(Mathf), "Abs", s.x + 350, 300, Less(g, wants, K("reef on", s.x - 100, 500), s.x + 200, 300)), true, 0.5f, y);
            var (shows, hides) = Fork(turns, K("reef on", turns.x, 300), false, 0.5f, y);
            foreach (var (way, on) in new[] { (shows, true), (hides, false) })
            {
                Turned(way, "reef", on, on ? 0 : 900);
                Holds(way, "reef on", on ? 1 : 0, on ? 0 : 900);
                Says(way, "_QWReefOn", Plain(g, on ? 1 : 0, way.x - 200, on ? 200 : 1100), on ? 0 : 900);
            }
            return SaveGraph("Reef near", g);
        }

        /// <summary>
        /// In the basin one sinks slowly and a jump goes far up; and hands swim: what they pull from the front down to the hips moves the
        /// body the other way. Reaching out again costs nothing.
        /// </summary>
        static ScriptGraphAsset SwimGraph()
        {
            const float lifts = 0.84f, pulls = 3.2f; // part of the weight that the water carries; metres a second for each metre a hand pulls
            var g = new FlowGraph { title = "Swimming", summary = "The water of the reef carries this player, and hands pull them along." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            var s = new Steps(g, Add(g, new Update(), -1500, 0).trigger, -900);
            Holds(s, "does", Times(g, Global(g, "_QWReef", s.x - 500, 300), Do(g, typeof(Mathf), "InverseLerp", s.x - 200, 500, 0.12f, 0.45f, Submerged(g, s.x - 1000, 500)), 1, s.x - 100, 300), 0);
            foreach (string axis in new[] { "x", "z" }) Holds(s, "p" + axis, 0, 0);
            // Water brakes a fall: whoever drops in from above does not hit the ground like a stone. Slower than this, as when crouching, it does nothing.
            const float slow = 0.6f, brakes = 3;
            s.x += 700;
            var pace = Times(g, Less(g, K("was", s.x - 900, 300), Global(g, "_QWMeY", s.x - 900, 450), s.x - 700, 300),
                Do(g, typeof(Mathf), "Pow", s.x - 550, 500, Do(g, typeof(Mathf), "Max", s.x - 700, 500, Of(g, typeof(Time), "deltaTime", s.x - 900, 600), 0.004f), -1f), 1, s.x - 400, 300);
            Holds(s, "falls", Do(g, typeof(Mathf), "Lerp", s.x - 100, 300, K("falls", s.x - 400, 500), Do(g, typeof(Mathf), "Clamp", s.x - 250, 300, pace, 0f, 8f), 0.2f), 0);
            Holds(s, "was", Global(g, "_QWMeY", s.x - 200, 300), 0);
            s.x += 500;
            Holds(s, "py", Times(g, Do(g, typeof(Mathf), "Max", s.x - 300, 300, Sum(g, K("falls", s.x - 600, 300), 1, -slow, s.x - 450, 300), 0f), Of(g, typeof(Time), "deltaTime", s.x - 450, 500), brakes, s.x - 150, 300), 0);
            // The hands take turns, one in each frame.
            Holds(s, "turn", Sum(g, K("turn", s.x - 300, 300), -1, 1, s.x - 100, 300), 0);
            var (left, right) = Fork(s, K("turn", s.x, 300), true, 0.5f, 0);
            for (int h_ = 0; h_ < 2; h_++)
            {
                int h = h_;
                s = h == 0 ? left : right;
                s.x += 600;
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    var off = Less(g, Global(g, $"_QWHand{h}{axis.ToUpper()}", s.x - 500, 300), Global(g, "_QWMe" + axis.ToUpper(), s.x - 500, 450), s.x - 300, 300);
                    Holds(s, "d" + axis, Do(g, typeof(Mathf), "Clamp", s.x - 50, 300, Less(g, off, K(axis + h, s.x - 300, 500), s.x - 150, 300), -0.25f, 0.25f), 0);
                    Holds(s, axis + h, off, 0);
                    s.x += 300;
                }
                // Towards the hips, and as fast as a stroke is?
                ValueOutput Part(string axis, float x, float y) => Times(g, K("d" + axis, x, y), axis == "y" ? Sum(g, K("y" + h, x, y + 100), 1, 0.7f, x + 100, y + 100) : K(axis + h, x, y + 100), 1, x + 250, y);
                ValueOutput Square(string axis, float x, float y) => Times(g, K("d" + axis, x, y), K("d" + axis, x, y + 100), 1, x + 200, y);
                s.x += 900;
                var towards = Plus(g, Plus(g, Part("x", s.x - 900, 300), Part("y", s.x - 900, 600), s.x - 500, 300), Part("z", s.x - 900, 900), s.x - 350, 300);
                var fast = Plus(g, Plus(g, Square("x", s.x - 900, 1200), Square("y", s.x - 900, 1500), s.x - 500, 1200), Square("z", s.x - 900, 1800), s.x - 350, 1200);
                var paced = Times(g, fast, Do(g, typeof(Mathf), "Pow", s.x - 350, 1500, Do(g, typeof(Mathf), "Max", s.x - 500, 1500, Times(g, Of(g, typeof(Time), "deltaTime", s.x - 800, 1500), null, 2, s.x - 650, 1500), 0.008f), -2f), 1, s.x - 200, 1200);
                Holds(s, "pull" + h, Do(g, typeof(Mathf), "Min", s.x - 50, 300, Do(g, typeof(Mathf), "InverseLerp", s.x - 200, 300, 0f, -1e-5f, towards), Do(g, typeof(Mathf), "InverseLerp", s.x - 200, 700, 0.35f, 0.9f, paced)), 0);
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    Holds(s, "p" + axis, Less(g, K("p" + axis, s.x - 300, 300), Times(g, K("d" + axis, s.x - 500, 500), K("pull" + h, s.x - 500, 600), pulls, s.x - 200, 500), s.x - 100, 300), 0);
                    s.x += 200;
                }
            }
            s = Joined(g, 0, left, right);
            var (swims, _) = Fork(s, K("does", s.x, 300), true, 0.01f, 0);
            Shove(g, swims, v =>
            {
                for (int i = 0; i < 3; i++)
                {
                    string axis = "xyz"[i].ToString();
                    var by = K("p" + axis, swims.x - 600, 900 + 300 * i);
                    if (i == 1) by = Plus(g, by, Sum(g, Of(g, typeof(Time), "deltaTime", swims.x - 700, 1350), 9.81f * lifts, 0, swims.x - 550, 1350), swims.x - 400, 1200);
                    Times(g, by, K("does", swims.x - 500, 1000 + 300 * i), 1, swims.x - 200, 900 + 300 * i).ConnectToValid(v.inputParameters[i]);
                }
            });
            return SaveGraph("Swimming", g);
        }

        static ScriptGraphAsset PearlPressGraph()
        {
            var g = new FlowGraph { title = "Pearl", summary = "A click on it takes it, see Pearls." };
            var s = new Steps(g, Add(g, new OnClick(), -600, 0).trigger, -300);
            Says(s, "_QWPearlAsk", Sum(g, KeptAs(g, "clam", -700, 300), 1, 1, -500, 300), 0);
            return SaveGraph("Pearl", g);
        }

        /// <summary>
        /// One number is shared: 128 for each hunt, and a bit for each pearl taken since. While a map is out, or the crystal is, they already count
        /// for the next hunt. One clam is looked at in each frame, and only at the reef.
        /// </summary>
        static ScriptGraphAsset PearlGraph()
        {
            var g = new FlowGraph { title = "Pearls", summary = "Which pearls are taken, and by whose hand the next one is." };
            ValueOutput K(string name, float x, float y) => KeptAs(g, name, x, y);
            ValueOutput M(string name, float x, float y, params object[] with) => Do(g, typeof(Mathf), name, x, y, with);

            var start = new Steps(g, Add(g, new Start(), -1500, -1500).trigger, -1200);
            Says(start, "_QWPearlAt", Plain(g, -100, start.x - 200, -1300), -1500);
            Says(start, "_QWPearlAsk", Plain(g, 0, start.x - 200, -1300), -1500);

            // ---- once in a while: what holds now
            var a = new Steps(g, Often(g, "next look", 0.5f, -1800, 0), -900);
            Holds(a, "key", Times(g, Plus(g, Global(g, "_QWHuntNo", a.x - 700, 300), M("InverseLerp", a.x - 500, 450, 0.5f, 0.6f, Global(g, "_QWHunt", a.x - 700, 450)), a.x - 350, 300), null, 128, a.x - 200, 300), 0);
            a.x += 700;
            var had = Less(g, K("target", a.x - 700, 300), K("key", a.x - 700, 450), a.x - 500, 300);
            var fits = M("Min", a.x - 250, 500, M("InverseLerp", a.x - 400, 500, -0.6f, -0.5f, had), M("InverseLerp", a.x - 400, 700, 127.6f, 127.5f, had));
            Holds(a, "mask", M("Round", a.x - 50, 300, Times(g, had, fits, 1, a.x - 150, 300)), 0);
            Says(a, "_QWPearlMask", K("mask", a.x - 300, 300), 0);
            Says(a, "_QWPearls", M("InverseLerp", a.x - 150, 300, 126.5f, 126.6f, K("mask", a.x - 400, 300)), 0);

            // ---- at the reef
            const float y = 2500;
            var (there, _) = Fork(new Steps(g, Add(g, new Update(), -1500, y).trigger, -1200), Global(g, "_QWReef", -1200, y + 300), true, 0.01f, y);
            Holds(there, "clam", M("Repeat", there.x - 150, y + 300, Sum(g, K("clam", there.x - 500, y + 300), 1, 1, there.x - 300, y + 300), (float)PearlCount), y);
            Holds(there, "weight", M("Round", there.x - 50, y + 300, M("Pow", there.x - 200, y + 300, 2f, M("Floor", there.x - 350, y + 300, K("clam", there.x - 600, y + 300)))), y);
            there.x += 700;
            var bit = M("Repeat", there.x - 150, y + 300, M("Floor", there.x - 300, y + 300, Times(g, K("mask", there.x - 800, y + 300), M("Pow", there.x - 650, y + 500, K("weight", there.x - 800, y + 500), -1f), 1, there.x - 450, y + 300)), 2f);
            var (free, _) = Fork(there, bit, false, 0.5f, y);
            var item = Add(g, new GetListItem(), free.x, y + 300);
            Kept(g, "spots", free.x - 300, y + 300).ConnectToValid(item.list);
            M("FloorToInt", free.x - 200, y + 500, K("clam", free.x - 400, y + 500)).ConnectToValid(item.index);
            ValueOutput Reach(int hand)
            {
                var at = Triple(g, free.x, y);
                foreach (var (axis, k) in new[] { ("X", 0), ("Y", 1), ("Z", 2) }) Global(g, $"_QWHand{hand}{axis}", free.x - 300, y + 900 + 150 * k).ConnectToValid(at.inputParameters[k]);
                free.Next(at.enter, at.exit);
                free.x += 200;
                return Do(g, typeof(Vector3), "Distance", free.x + 200, y + 400 + 200 * hand, at.result, item.item);
            }
            var nearest = M("Min", free.x + 900, y + 400, Reach(0), Reach(1));
            free.x += 1000;
            var asked = M("Abs", free.x - 200, y + 700, Less(g, Global(g, "_QWPearlAsk", free.x - 600, y + 700), Sum(g, K("clam", free.x - 700, y + 850), 1, 1, free.x - 500, y + 850), free.x - 350, y + 700));
            var (takes, _) = Fork(free, M("Min", free.x - 50, y + 400, nearest, asked), false, 0.27f, y);
            Says(takes, "_QWPearlAsk", Plain(g, 0, takes.x - 200, y + 200), y);
            Holds(takes, "mask", Plus(g, K("mask", takes.x - 400, y + 300), K("weight", takes.x - 400, y + 450), takes.x - 200, y + 300), y);
            Holds(takes, "target", Plus(g, K("key", takes.x - 400, y + 300), K("mask", takes.x - 400, y + 450), takes.x - 200, y + 300), y);
            var share = Tell(g, "share", null, takes.x, y);
            takes.Next(share.enter, share.exit);
            Says(takes, "_QWPearlMask", K("mask", takes.x - 300, y + 300), y);
            foreach (string axis in new[] { "x", "y", "z" }) Says(takes, "_QWPearl" + axis.ToUpper(), Along(g, item.item, axis, takes.x - 200, y + 300), y);
            Says(takes, "_QWPearlAt", Clock(g, takes.x - 200, y + 300), y);
            var (last, one) = Fork(takes, K("mask", takes.x, y + 300), true, 126.5f, y);
            foreach (var (way, sound) in new[] { (last, "all"), (one, "bell") })
            {
                var play = Call(g, typeof(AudioSource), "Play", way.x, sound == "all" ? y : y + 700, Kept(g, sound, way.x - 200, y + 900));
                way.Next(play.enter, play.exit);
            }
            return SaveGraph("Pearls", g);
        }
    }
}
