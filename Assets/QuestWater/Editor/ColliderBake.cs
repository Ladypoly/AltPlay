using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Real colliders for the sand, the rocks and the edge, saved in the scene. The beach itself is lifted by its
    /// shader, so it has no shape physics could use. Nothing here needs a script at run time.
    /// </summary>
    public static class ColliderBake
    {
        internal const string Folder = "Assets/QuestWater/Colliders";
        const string RootName = "Colliders";
        internal const string SeaFloor = "Sea floor";
        const int Grid = 512, Patches = 4, Quads = 32; // 0.56 m between points
        internal const float Wade = -1.4f;             // As deep as a visitor wades, up to the neck: the floor goes no lower.
        const float Edge = 300f;                       // the world ends far behind the other islands
        const int Walkable = 0, Invisible = 21;        // Altspace layers: Default is ground, 21 is an unseen wall

        [MenuItem("QuestWater/3 Bake colliders")]
        public static void Bake()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying) { Debug.LogError("QuestWater: stop Play mode before baking colliders"); return; }
            AddTo(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        internal static void AddTo(Scene scene)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/QuestWater", RootName);
            foreach (var old in scene.GetRootGameObjects().Where(o => o.name == RootName).ToArray()) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            var floor = Child(root, SeaFloor, Walkable);

            var sand = ReadSand();
            float side = WaterSim.Domain / Patches;
            for (int z = 0; z < Patches; z++)
                for (int x = 0; x < Patches; x++)
                {
                    var mesh = BeachMeshes.Patch(new Vector2(x - Patches / 2, z - Patches / 2) * side, side, Quads);
                    mesh.vertices = mesh.vertices.Select(v => new Vector3(v.x, Mathf.Max(Height(sand, v.x, v.z), Wade), v.z)).ToArray();
                    var (points, all) = (mesh.vertices, mesh.triangles);
                    foreach (bool wet in new[] { false, true })
                    {
                        // Whole squares, so both keep the same edge.
                        var some = Enumerable.Range(0, all.Length / 6).Where(q => Enumerable.Range(0, 6).Average(k => points[all[q * 6 + k]].y) < 0 == wet)
                            .SelectMany(q => Enumerable.Range(0, 6).Select(k => all[q * 6 + k])).ToArray();
                        string name = $"{(wet ? "Floor" : "Ground")} {x} {z}";
                        if (some.Length == 0) { AssetDatabase.DeleteAsset($"{Folder}/{name}.asset"); continue; }
                        var used = some.Distinct().OrderBy(i => i).ToArray();
                        var part = new Mesh { vertices = used.Select(i => points[i]).ToArray(), triangles = some.Select(i => System.Array.BinarySearch(used, i)).ToArray() };
                        part.RecalculateBounds();
                        Add(wet ? floor : root, name, part);
                    }
                    Object.DestroyImmediate(mesh);
                }
            for (int i = 0; i < QuestBeach.Rocks.Length; i++)
            {
                var rock = Add(root, $"Rock {i}", BeachMeshes.Rock(i));
                rock.SetLocalPositionAndRotation(QuestBeach.Rocks[i], Quaternion.Euler(0, i * 77, 0));
                rock.localScale = Vector3.one * QuestBeach.Rocks[i].w;
            }
            for (int i = 0; i < 4; i++)
            {
                var wall = Child(root, $"Edge {i}", Invisible).AddComponent<BoxCollider>();
                wall.transform.SetLocalPositionAndRotation(Quaternion.Euler(0, 90 * i, 0) * new Vector3(0, 45, Edge + 0.5f), Quaternion.Euler(0, 90 * i, 0));
                wall.size = new Vector3(2 * Edge + 2, 100, 1);
                // The open sea is as deep as one wades, all the way: four strips round the square of the island.
                const float half = WaterSim.Domain / 2;
                bool ends = i % 2 == 0;
                var deep = Child(floor, $"Open sea {i}", Walkable).AddComponent<BoxCollider>();
                deep.center = Quaternion.Euler(0, 90 * i, 0) * new Vector3(0, 0, (Edge + half) / 2) + Vector3.up * (Wade - 0.5f);
                deep.size = ends ? new Vector3(2 * Edge, 1, Edge - half) : new Vector3(Edge - half, 1, 2 * half);
                if (i != 1) continue;
                // The one to the east has a gap for the basin of the reef, see WorldReef.cs: a piece on each side of it.
                const float gap = 21;
                Vector2 at = WorldSetup.ReefAt;
                void Piece(BoxCollider c, float x0, float x1, float z0, float z1) { c.center = new Vector3((x0 + x1) / 2, Wade - 0.5f, (z0 + z1) / 2); c.size = new Vector3(x1 - x0, 1, z1 - z0); }
                Piece(deep, half, at.x - gap, -half, half);
                Piece(deep.gameObject.AddComponent<BoxCollider>(), at.x + gap, Edge, -half, half);
                Piece(deep.gameObject.AddComponent<BoxCollider>(), at.x - gap, at.x + gap, -half, at.y - gap);
                Piece(deep.gameObject.AddComponent<BoxCollider>(), at.x - gap, at.x + gap, at.y + gap, half);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("QuestWater: colliders baked");
        }

        static Transform Add(GameObject root, string name, Mesh mesh)
        {
            string path = $"{Folder}/{name}.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (saved) { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); mesh = saved; }
            else AssetDatabase.CreateAsset(mesh, path);
            var o = Child(root, name, Walkable);
            o.AddComponent<MeshCollider>().sharedMesh = mesh;
            o.isStatic = !o.GetComponentInParent<Rigidbody>();
            return o.transform;
        }

        static GameObject Child(GameObject root, string name, int layer)
        {
            var o = new GameObject(name) { layer = layer, isStatic = true };
            o.transform.SetParent(root.transform, false);
            return o;
        }

        internal static Color[] ReadSand()
        {
            var solver = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/QuestWater/Shaders/QuestWater.compute");
            var sim = new WaterSim(solver, new Swell(), Grid, QuestBeach.Rocks);
            try { return sim.ReadSand(); }
            finally { sim.Dispose(); }
        }

        internal static float Height(Color[] sand, float x, float z)
        {
            float u = Mathf.Clamp((x / WaterSim.Domain + 0.5f) * Grid - 0.5f, 0, Grid - 1), v = Mathf.Clamp((z / WaterSim.Domain + 0.5f) * Grid - 0.5f, 0, Grid - 1);
            int i = Mathf.Min((int)u, Grid - 2), j = Mathf.Min((int)v, Grid - 2);
            float H(int a, int b) => sand[b * Grid + a].r;
            return Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), u - i), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), u - i), v - j);
        }
    }
}
