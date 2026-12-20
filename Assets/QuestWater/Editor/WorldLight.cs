using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Light worked out ahead. Everything that stands still gets its finished light (sun with shadows, sky, glow from the
    /// sand) as a colour on each point, is joined into few meshes, and loses the triangles nobody can ever see.
    /// What moves is joined too, one mesh for each thing.
    /// </summary>
    public static partial class WorldSetup
    {
        const int LightLayer = 31, SkyRays = 48, SunRays = 8;
        static readonly Vector3 SunColor = new(2.9f, 2.5f, 1.95f), SkyAmbient = new(0.30f, 0.40f, 0.54f); // as in QuestLook.hlsl

        struct Point { public Vector3 at, n, tint; public Vector2 uv; public float extra; public bool leaf; }
        struct BakedVertex { public Vector3 at; public ushort r, g, b, a; public Vector2 uv; }

        /// <summary>The still world as walls for rays.</summary>
        sealed class LightRoom : IDisposable
        {
            readonly List<(Transform owner, int level, MeshCollider wall)> walls = new();
            readonly Dictionary<Collider, Texture2D> cut = new();
            readonly Color[] shade;
            readonly MeshCollider ground;
            readonly GameObject root = new("Light room");

            public LightRoom(Color[] sand, Texture2D map)
            {
                shade = map.GetPixels();
                const int n = 160;
                const float side = WaterSim.Domain;
                var v = Enumerable.Range(0, (n + 1) * (n + 1)).Select(i => OnSand(sand, (i % (n + 1) / (float)n - 0.5f) * side * 0.998f, (i / (n + 1) / (float)n - 0.5f) * side * 0.998f)).ToArray();
                var t = Enumerable.Range(0, n * n).SelectMany(i => { int a = i / n * (n + 1) + i % n; return new[] { a, a + n + 1, a + 1, a + 1, a + n + 1, a + n + 2 }; }).ToArray();
                ground = Wall(new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, triangles = t }, Matrix4x4.identity);
            }

            MeshCollider Wall(Mesh mesh, Matrix4x4 to)
            {
                var o = new GameObject("Wall") { layer = LightLayer };
                o.transform.SetParent(root.transform, false);
                o.transform.SetPositionAndRotation(to.GetPosition(), to.rotation);
                o.transform.localScale = to.lossyScale;
                var c = o.AddComponent<MeshCollider>();
                c.sharedMesh = mesh;
                return c;
            }

            public void Add(Transform owner, int level, MeshRenderer r)
            {
                var c = Wall(r.GetComponent<MeshFilter>().sharedMesh, r.transform.localToWorldMatrix);
                walls.Add((owner, level, c));
                if (!r.sharedMaterial.IsKeywordEnabled("LEAVES")) return;
                var picture = new Texture2D(2, 2);
                picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(r.sharedMaterial.mainTexture)));
                cut[c] = picture;
            }

            /// <summary>Each thing in its full version, but the one being lit in the version being lit.</summary>
            public void For(Transform owner, int level)
            {
                foreach (var w in walls) w.wall.enabled = w.level == (w.owner == owner ? level : 0);
                Physics.SyncTransforms();
            }

            public void Cast(int count, Func<int, (Vector3 from, Vector3 way, float far)> ray, Action<int, bool, RaycastHit> then)
            {
                const int most = 1 << 18;
                var ask = new QueryParameters(1 << LightLayer, false, QueryTriggerInteraction.Ignore, true);
                for (int first = 0; first < count; first += most)
                {
                    int n = Mathf.Min(most, count - first);
                    using var rays = new NativeArray<RaycastCommand>(n, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                    using var hits = new NativeArray<RaycastHit>(n, Allocator.TempJob);
                    var write = rays;
                    for (int i = 0; i < n; i++)
                    {
                        var (from, way, far) = ray(first + i);
                        write[i] = new RaycastCommand(from, way, ask, far);
                    }
                    RaycastCommand.ScheduleBatch(rays, hits, 512).Complete();
                    for (int i = 0; i < n; i++) then(first + i, hits[i].distance > 0, hits[i]);
                }
            }

            bool Open(bool hit, RaycastHit h)
            {
                if (!hit) return true;
                if (!cut.TryGetValue(h.collider, out var picture)) return false;
                var uv = h.textureCoord;
                return picture.GetPixelBilinear(uv.x, uv.y).a < 0.45f;
            }

            public Vector3[] Light(List<Point> points, Vector3[] spots, Color[] sand)
            {
                const int rays = SunRays + SkyRays;
                Vector3 Way(int k, Vector3 n)
                {
                    if (k < SunRays) return (ToSun + 0.03f * new Vector3(Mathf.Sin(k * 2.4f), Mathf.Sin(k * 4.1f), Mathf.Cos(k * 2.4f))).normalized;
                    k -= SunRays; // evenly over a ball, pushed along the normal: more rays where they count more
                    float y = 1 - 2 * (k + 0.5f) / SkyRays, a = k * 2.399963f, r = Mathf.Sqrt(1 - y * y);
                    return (n * 1.01f + new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a))).normalized;
                }
                // What is stuck in the sand takes the light just above it, or the dark would creep up the post.
                var place = spots.Select(p => { p.y = Mathf.Max(p.y, ColliderBake.Height(sand, p.x, p.z) + 0.04f); return p; }).ToArray();
                var sun = new float[points.Count];
                var sky = new Vector3[points.Count];
                var sandColor = new Vector3(0.56f, 0.44f, 0.30f);
                Cast(points.Count * rays, i =>
                {
                    var p = points[i / rays];
                    var way = Way(i % rays, p.n);
                    return (place[i / rays] + (p.leaf ? way * 0.06f : p.n * 0.012f), way, 60);
                }, (i, hit, h) =>
                {
                    int at = i / rays, k = i % rays;
                    bool open = Open(hit, h);
                    if (k < SunRays) { if (open) sun[at] += 1f / SunRays; return; }
                    var way = Way(k, points[at].n);
                    Vector3 light;
                    if (open) light = way.y > -0.02f ? SkyAmbient * (0.85f + 0.3f * way.y) : new Vector3(0.10f, 0.19f, 0.23f);
                    else if (h.collider == ground)
                    {
                        int x = Mathf.Clamp((int)((h.point.x / WaterSim.Domain + 0.5f) * Grid), 0, Grid - 1), z = Mathf.Clamp((int)((h.point.z / WaterSim.Domain + 0.5f) * Grid), 0, Grid - 1);
                        float lit = 1 - 0.85f * Mathf.Clamp01(-shade[z * Grid + x].a);
                        light = Vector3.Scale(sandColor, SunColor * (ToSun.y * lit) + SkyAmbient * 0.8f);
                    }
                    else light = new Vector3(0.13f, 0.105f, 0.08f);
                    sky[at] += light / SkyRays;
                });
                return points.Select((p, i) =>
                {
                    float side = Vector3.Dot(p.n, ToSun);
                    // A leaf is seen from both sides, one lit and one with the light shining through: halfway.
                    float facing = p.leaf ? 0.8f * Mathf.Abs(side) : Mathf.Max(0, side);
                    return Vector3.Scale(p.tint, SunColor * (facing * sun[i]) + sky[i]);
                }).ToArray();
            }

            public void Dispose()
            {
                foreach (var p in cut.Values) Object.DestroyImmediate(p);
                Object.DestroyImmediate(ground.sharedMesh);
                Object.DestroyImmediate(root);
            }
        }

        static Vector3 Rgb(Color c) => new(c.r, c.g, c.b);

        static (Vector3 tint, float gloss) Paint(Material m)
        {
            if (m.shader.name == "QuestWater/World/Prop") return (Rgb(m.GetColor("_Tint").linear), 0);
            return (Rgb(m.color.linear), m.GetFloat("_Smoothness") * 0.5f);
        }

        static bool Painted(MeshRenderer r) => r.sharedMaterial && r.sharedMaterial.shader.name is "QuestWater/World/Prop" or "Universal Render Pipeline/Simple Lit";

        /// <summary>The triangles of one thing as it stands in the world, both sides where both can be seen.</summary>
        static void Gather(MeshRenderer r, List<Point> points, List<int> tris, float longest)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var to = r.transform.localToWorldMatrix;
            var turn = to.inverse.transpose;
            var (tint, gloss) = Paint(r.sharedMaterial);
            bool leaf = r.sharedMaterial.IsKeywordEnabled("LEAVES") || r.sharedMaterial.IsKeywordEnabled("SWAY"), both = !leaf && r.sharedMaterial.HasFloat("_Cull") && r.sharedMaterial.GetFloat("_Cull") < 0.5f;
            var uv = mesh.uv;
            var colors = mesh.colors;
            var own = mesh.vertices.Select((p, i) => new Point
            {
                at = to.MultiplyPoint3x4(p), uv = uv.Length > 0 && r.sharedMaterial.mainTexture ? uv[i] : new Vector2(0.985f, 0.5f),
                tint = colors.Length > 0 ? Vector3.Scale(tint, Rgb(colors[i])) : tint, extra = leaf ? colors[i].a : gloss, leaf = leaf,
            }).ToArray();
            var normals = mesh.normals;
            for (int i = 0; i < own.Length; i++) own[i].n = turn.MultiplyVector(normals[i]).normalized;
            var t = mesh.triangles;
            for (int side = 0; side < (both ? 2 : 1); side++)
            {
                int first = points.Count;
                points.AddRange(side == 0 ? own : own.Select(p => { p.n = -p.n; return p; }));
                var todo = new Stack<(int, int, int)>();
                var middles = new Dictionary<(int, int), int>();
                for (int i = 0; i < t.Length; i += 3) todo.Push(side == 0 ? (t[i], t[i + 1], t[i + 2]) : (t[i], t[i + 2], t[i + 1]));
                while (todo.Count > 0)
                {
                    var (a, b, c) = todo.Pop();
                    float ab = (points[first + a].at - points[first + b].at).magnitude, bc = (points[first + b].at - points[first + c].at).magnitude, ca = (points[first + c].at - points[first + a].at).magnitude;
                    if (Mathf.Max(ab, bc, ca) <= longest) { tris.Add(first + a); tris.Add(first + b); tris.Add(first + c); continue; }
                    if (bc >= ab && bc >= ca) (a, b, c) = (b, c, a);
                    else if (ca >= ab) (a, b, c) = (c, a, b);
                    // a-b is the longest side now: cut there, so light has points to change at.
                    var key = (Mathf.Min(a, b), Mathf.Max(a, b));
                    if (!middles.TryGetValue(key, out int m))
                    {
                        Point p = points[first + a], q = points[first + b];
                        p.at = (p.at + q.at) / 2; p.uv = (p.uv + q.uv) / 2; p.n = (p.n + q.n).normalized;
                        middles[key] = m = points.Count - first;
                        points.Add(p);
                    }
                    todo.Push((a, m, c));
                    todo.Push((m, b, c));
                }
            }
        }

        /// <summary>Leaves only the triangles that some place where an eye can be sees.</summary>
        static List<int> Seen(LightRoom room, List<Point> points, List<int> tris, Vector3[] eyes)
        {
            var asks = new List<(int tri, int corner, int eye)>();
            (Vector3 at, Vector3 n) Spot(int tri, int corner)
            {
                Vector3 a = points[tris[3 * tri]].at, b = points[tris[3 * tri + 1]].at, c = points[tris[3 * tri + 2]].at, m = (a + b + c) / 3;
                var n = Vector3.Cross(b - a, c - a).normalized;
                return ((corner == 0 ? m : Vector3.Lerp(m, corner == 1 ? a : corner == 2 ? b : c, 0.85f)) + n * 0.003f, n);
            }
            var seen = new bool[tris.Count / 3];
            for (int corner = 0; corner < 4; corner++) // most are found at the first spot
            {
                asks.Clear();
                for (int i = 0; i < seen.Length; i++)
                {
                    if (seen[i]) continue;
                    var (at, n) = Spot(i, corner);
                    for (int e = 0; e < eyes.Length; e++) if (Vector3.Dot(eyes[e] - at, n) > 0) asks.Add((i, corner, e));
                }
                room.Cast(asks.Count, k =>
                {
                    var at = Spot(asks[k].tri, corner).at;
                    var way = eyes[asks[k].eye] - at;
                    return (at, way.normalized, way.magnitude);
                }, (k, hit, _) => { if (!hit) seen[asks[k].tri] = true; });
            }
            return Enumerable.Range(0, seen.Length).Where(i => seen[i]).SelectMany(i => new[] { tris[3 * i], tris[3 * i + 1], tris[3 * i + 2] }).ToList();
        }

        /// <summary>
        /// Where the light of each point is measured: a little way into its triangles. The corners of a wall stick in posts and frames; measured
        /// right there, they are dark, and large triangles spread that dark over all of the wall.
        /// </summary>
        static Vector3[] Spots(List<Point> points, List<int> tris)
        {
            var sum = new Vector3[points.Count];
            var weight = new float[points.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = points[tris[i]].at, b = points[tris[i + 1]].at, c = points[tris[i + 2]].at;
                float area = Vector3.Cross(b - a, c - a).magnitude;
                for (int k = 0; k < 3; k++) { sum[tris[i + k]] += (a + b + c) / 3 * area; weight[tris[i + k]] += area; }
            }
            return points.Select((p, i) => p.leaf || weight[i] < 1e-9f ? p.at : p.at + Vector3.ClampMagnitude((sum[i] / weight[i] - p.at) * 0.3f, 0.12f)).ToArray();
        }

        static void Forget(MeshRenderer r)
        {
            var o = r.gameObject;
            Object.DestroyImmediate(r);
            Object.DestroyImmediate(o.GetComponent<MeshFilter>());
            if (o.transform.childCount == 0 && o.GetComponents<Component>().Length == 1) Object.DestroyImmediate(o);
        }

        /// <summary>Joins still things into one mesh that carries its light.</summary>
        static Transform Bake(LightRoom room, Color[] sand, Transform parent, int level, string name, MeshRenderer[] from, Material look, Vector3[] eyes = null, float longest = 1000)
        {
            var points = new List<Point>();
            var tris = new List<int>();
            foreach (var r in from) Gather(r, points, tris, longest);
            if (look.IsKeywordEnabled("POSTS"))
                for (int i = 0; i < points.Count; i++) { var p = points[i]; p.extra = PostRow(p.at); points[i] = p; }
            room.For(parent, level);
            if (eyes != null) tris = Seen(room, points, tris, eyes);
            var number = new Dictionary<int, int>();
            var kept = new List<Point>();
            for (int i = 0; i < tris.Count; i++)
            {
                if (!number.TryGetValue(tris[i], out int n)) { number[tris[i]] = n = kept.Count; kept.Add(points[tris[i]]); }
                tris[i] = n;
            }
            var light = room.Light(kept, Spots(kept, tris), sand);
            var back = parent.worldToLocalMatrix;
            var mesh = new Mesh { indexFormat = kept.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertexBufferParams(kept.Count, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetVertexBufferData(kept.Select((p, i) => new BakedVertex
            {
                at = back.MultiplyPoint3x4(p.at), uv = p.uv, a = Mathf.FloatToHalf(p.extra),
                r = Mathf.FloatToHalf(light[i].x), g = Mathf.FloatToHalf(light[i].y), b = Mathf.FloatToHalf(light[i].z),
            }).ToArray(), 0, 0, kept.Count);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            foreach (var r in from) Forget(r);
            return Draw(parent, name, Put(mesh, $"{Folder}/Meshes/{parent.name} {name}.asset"), look);
        }

        /// <summary>Joins the parts of a thing that moves as one. The shader lights it as it turns.</summary>
        static void Join(Transform mover, MeshRenderer[] from, Material look, string save)
        {
            var points = new List<Point>();
            var tris = new List<int>();
            foreach (var r in from) Gather(r, points, tris, 1000);
            var back = mover.worldToLocalMatrix;
            var mesh = new Mesh
            {
                vertices = points.Select(p => back.MultiplyPoint3x4(p.at)).ToArray(),
                normals = points.Select(p => back.MultiplyVector(p.n).normalized).ToArray(),
                colors32 = points.Select(p => (Color32)new Color(p.tint.x, p.tint.y, p.tint.z, p.extra)).ToArray(),
                uv = points.Select(p => p.uv).ToArray(),
                triangles = tris.ToArray(),
            };
            mesh.RecalculateBounds();
            foreach (var r in from) Forget(r);
            Draw(mover, "Look", Put(mesh, $"{Folder}/Meshes/{save}.asset"), look);
        }

        /// <summary>Writing that never changes: one mesh in place of a text component for each label.</summary>
        static void JoinText(Transform parent)
        {
            var texts = parent.GetComponentsInChildren<TextMeshPro>(true);
            var back = parent.worldToLocalMatrix;
            List<Vector3> v = new(), n = new();
            var color = new List<Color32>();
            var uv = new List<Vector4>();
            var uv2 = new List<Vector2>();
            var tris = new List<int>();
            var look = texts[0].fontSharedMaterial;
            foreach (var text in texts)
            {
                text.ForceMeshUpdate(true, true);
                var m = text.mesh;
                var to = back * text.transform.localToWorldMatrix;
                List<Vector4> a = new();
                List<Vector2> b = new();
                m.GetUVs(0, a);
                m.GetUVs(1, b);
                var at = m.vertices;
                var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                    if (Vector3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]).sqrMagnitude > 1e-14f)
                        for (int k = 0; k < 3; k++) tris.Add(v.Count + t[i + k]);
                v.AddRange(at.Select(p => to.MultiplyPoint3x4(p)));
                n.AddRange(at.Select(_ => to.MultiplyVector(Vector3.back).normalized));
                color.AddRange(m.colors32);
                uv.AddRange(a);
                uv2.AddRange(b);
                Object.DestroyImmediate(text.gameObject);
            }
            var mesh = new Mesh { vertices = v.ToArray(), normals = n.ToArray(), colors32 = color.ToArray() };
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            Draw(parent, "Writing", Put(mesh, $"{Folder}/Meshes/{parent.name} writing.asset"), look);
        }

        /// <summary>Where eyes can be: around a thing, close and far, and in the air, thrown by the tentacle.</summary>
        static Vector3[] Eyes(Transform of, bool bar)
        {
            var eyes = new List<Vector3>();
            void Ring(float r, int n, params float[] heights)
            {
                foreach (float y in heights)
                    for (int i = 0; i < n; i++) eyes.Add(of.position + Quaternion.Euler(0, 360f * (i + 0.25f) / n, 0) * new Vector3(0, y, r));
            }
            if (of.name == "Jetty")
            {
                // All along it: on it, beside it and from the water.
                for (int k = 0; k <= 4; k++)
                {
                    var (at, deck, _) = JettyAt(k / 4f);
                    foreach (float y in new[] { 0.5f, 1.2f, deck + 1, deck + 1.7f })
                        for (int i = 0; i < 8; i++) eyes.Add(of.position + at + Quaternion.Euler(0, 45 * i, 0) * new Vector3(0, y, y > deck ? 0.4f : 1.4f));
                }
            }
            else if (bar)
            {
                Ring(0.1f, 1, 0.4f, 1.1f, 1.6f, 2f);
                Ring(1.2f, 10, 0.4f, 1.1f, 1.6f, 2f);
                Ring(2.75f, 16, 0.3f, 1.1f, 1.7f);
            }
            else
            {
                Ring(0.8f, 10, 0.2f, 1.1f, 1.8f);
                Ring(1.9f, 16, 0.2f, 1.1f, 1.8f);
            }
            Ring(4, 16, 0.3f, 1.1f, 1.7f, 4);
            Ring(9, 16, 0.5f, 1.7f, 4, 9);
            return eyes.ToArray();
        }

        static void LightAndJoin(Color[] sand, GameObject[] palms, Transform bar, Transform[] props)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Sand.asset");
            var solid = props.Append(bar).ToArray();
            CastShadows(sand, map, palms.Concat(solid.Select(b => b.gameObject)).ToArray());
            var hut = Prop("Baked hut", "Hut.png", Color.white, true, 2048);
            // The jetty's posts get wet by the waves.
            var jetty = Prop("Baked jetty", "Hut.png", Color.white, true, 2048);
            jetty.EnableKeyword("POSTS");
            jetty.SetFloat("_Posts", 1);
            jetty.SetTexture("_Stones", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Stones.asset"));
            jetty.SetTexture("_PatternTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Pattern.png"));
            EditorUtility.SetDirty(jetty);
            var stone = Prop("Baked stone", "FireStone.png", Color.white, true, 512);
            var bark = Prop("Baked bark", "PalmBark.png", Color.white, true);
            var leaves = Prop("Baked leaves", "PalmLeaves.png", Color.white, true, 1024, true);

            MeshRenderer[] Level(Transform o, int i) => o.GetComponentsInChildren<MeshRenderer>().Where(r => Painted(r) && r.name.EndsWith(" " + i)).ToArray();
            using (var room = new LightRoom(sand, map))
            {
                foreach (var o in palms.Select(p => p.transform).Concat(solid))
                    for (int i = 0; i < 2; i++)
                        foreach (var r in Level(o, i)) room.Add(o, i, r);
                foreach (var palm in palms)
                    Lods(palm, Enumerable.Range(0, 2).Select(i => (i == 0 ? 0.28f : 0.004f, Level(palm.transform, i).GroupBy(r => r.sharedMaterial.IsKeywordEnabled("LEAVES")).ToArray()
                        .Select(g => Bake(room, sand, palm.transform, i, (g.Key ? "Leaves " : "Trunk ") + i, g.ToArray(), g.Key ? leaves : bark)).ToArray())).ToArray());
                foreach (var o in solid)
                {
                    // Close up the full version, where its ropes and leaves can be told apart.
                    float near = o == bar ? 0.5f : 0.3f, fine = o == bar ? 1.2f : 0.6f;
                    Lods(o.gameObject, Enumerable.Range(0, 2).Select(i => (i == 0 ? near : 0.004f,
                        Level(o, i).GroupBy(r => r.sharedMaterial.name == "Hut stone").ToArray().Select(g => Bake(room, sand, o, i, (g.Key ? "Stones " : "All ") + i, g.ToArray(),
                            g.Key ? stone : o.name == "Jetty" ? jetty : hut, Eyes(o, o == bar), i == 0 ? fine : 1.2f)).ToArray())).ToArray());
                }
            }
            Dress(sand, map);
            foreach (var o in props) if (o.GetComponentInChildren<TextMeshPro>(true)) JoinText(o);
        }

        /// <summary>Meshes and materials of earlier versions that the world no longer uses.</summary>
        static void Tidy()
        {
            AssetDatabase.SaveAssets();
            var used = AssetDatabase.GetDependencies(ScenePath, true).ToHashSet();
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { Folder + "/Meshes" }).Concat(AssetDatabase.FindAssets("t:Material", new[] { Folder })))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!used.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
        }
    }
}
