using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace QuestWater.EditorTools
{
    /// <summary>Making props: meshes from models and from the hut generator, their shadow on the sand, their cheaper versions.</summary>
    public static partial class WorldSetup
    {
        const string Props = Root + "/Props";
        static readonly Vector3 ToSun = new Vector3(0.557f, 0.371f, -0.743f).normalized; // as in QuestLook.hlsl

        static Material Prop(string name, string texture, Color tint, bool baked = false, int size = 1024, bool leaves = false)
        {
            var m = new Material(Shader.Find("QuestWater/World/Prop"));
            if (texture != null)
            {
                string path = $"{Props}/{texture}";
                var i = (TextureImporter)AssetImporter.GetAtPath(path);
                if (i.mipMapsPreserveCoverage != leaves || i.alphaIsTransparency != leaves || i.anisoLevel != 4 || i.maxTextureSize != size)
                {
                    i.mipMapsPreserveCoverage = i.alphaIsTransparency = leaves;
                    i.alphaTestReferenceValue = 0.45f;
                    i.anisoLevel = 4;
                    i.maxTextureSize = size;
                    i.SaveAndReimport();
                }
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            m.SetColor("_Tint", tint);
            if (baked) { m.EnableKeyword("BAKED"); m.SetFloat("_Baked", 1); }
            if (leaves)
            {
                m.EnableKeyword("LEAVES");
                m.SetFloat("_Leaves", 1);
                m.SetFloat("_Cull", 0);
                m.SetFloat("_Soft", 1);
                m.renderQueue = 1996; // after the solid props that hide part of them
            }
            return Put(m, $"{Folder}/{name}.mat");
        }

        static GameObject Model(string file)
        {
            string path = $"{Props}/{file}.fbx";
            var i = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!i.isReadable || i.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                i.isReadable = true;
                i.materialImportMode = ModelImporterMaterialImportMode.None;
                i.importAnimation = false;
                i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>One part of a model, standing upright in metres, with one number for each point: how far the wind moves it, or its gloss.</summary>
        static Mesh Copied(GameObject model, string part, string save, Func<Vector3, float> extra)
        {
            var f = model.GetComponentsInChildren<MeshFilter>(true).First(x => part == null || x.name == part);
            var to = f.transform.localToWorldMatrix; // a model with one part keeps its turning on the root
            var from = f.sharedMesh;
            // Some models lie on their back: what stands on the ground starts at zero.
            float Foot(Matrix4x4 m) => Mathf.Abs(from.vertices.Min(p => m.MultiplyPoint3x4(p).y));
            if (part == null) to = new[] { to, Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)) * to, Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)) * to }.OrderBy(Foot).First();
            var v = from.vertices.Select(p => to.MultiplyPoint3x4(p)).ToArray();
            var m = new Mesh { vertices = v, normals = from.normals.Select(p => to.MultiplyVector(p).normalized).ToArray(), uv = from.uv, triangles = from.triangles };
            if (to.determinant < 0) m.triangles = m.triangles.Reverse().ToArray();
            m.colors = v.Select(x => new Color(1, 1, 1, extra(x))).ToArray();
            m.RecalculateBounds();
            return save == null ? m : Put(m, $"{Folder}/Meshes/{save}.asset");
        }

        static void Lods(GameObject o, params (float until, Transform[] parts)[] levels)
        {
            var group = o.AddComponent<LODGroup>();
            group.SetLODs(levels.Select(l => new LOD(l.until, l.parts.Select(p => (Renderer)p.GetComponent<MeshRenderer>()).ToArray())).ToArray());
            group.RecalculateBounds();
        }

        static Vector3 OnSand(Color[] sand, float x, float z) => new(x, ColliderBake.Height(sand, x, z), z);

        static Transform Block(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var o = new GameObject(name + " collider");
            o.transform.SetParent(parent, false);
            o.transform.localPosition = centre;
            o.AddComponent<BoxCollider>().size = size;
            return o.transform;
        }

        /// <summary>Meshes written by Art/export_hut.py from the generator in Art/TropicalHuts.blend, by material and level.</summary>
        static Dictionary<string, Mesh> Hut(string file)
        {
            var made = new Dictionary<string, Mesh>();
            using var f = new BinaryReader(File.OpenRead($"{Props}/{file}.bytes"));
            for (int parts = f.ReadInt32(); parts > 0; parts--)
            {
                string name = System.Text.Encoding.UTF8.GetString(f.ReadBytes(f.ReadInt32()));
                int points = f.ReadInt32(), corners = f.ReadInt32();
                Vector3[] v = new Vector3[points], n = new Vector3[points];
                var uv = new Vector2[points];
                var tint = new Color[points];
                for (int i = 0; i < points; i++)
                {
                    v[i] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    n[i] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    uv[i] = new(f.ReadSingle(), f.ReadSingle());
                    tint[i] = new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle(), 0);
                }
                var m = new Mesh { vertices = v, normals = n, uv = uv, colors = tint, triangles = Enumerable.Range(0, corners).Select(_ => f.ReadInt32()).ToArray() };
                m.RecalculateBounds();
                made[name] = m;
            }
            return made;
        }

        /// <summary>Follows the light through every triangle down to the sand and marks the sand map there, below zero in its fourth number.</summary>
        static void CastShadows(Color[] sand, Texture2D map, params GameObject[] from)
        {
            const int fine = 4, n = Grid * fine;
            const float side = WaterSim.Domain;
            var dark = new bool[n * n];
            foreach (var r in from.SelectMany(o => o.GetComponentsInChildren<MeshRenderer>()))
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !Painted(r) || r.name.EndsWith(" 1")) continue;
                Texture2D cut = null;
                if (r.sharedMaterial.IsKeywordEnabled("LEAVES"))
                {
                    cut = new Texture2D(2, 2);
                    cut.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(r.sharedMaterial.mainTexture)));
                }
                var v = f.sharedMesh.vertices.Select(p => r.transform.TransformPoint(p)).ToArray();
                var uv = f.sharedMesh.uv;
                var t = f.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    float longest = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude);
                    int steps = Mathf.Clamp(Mathf.CeilToInt(longest / 0.025f), 1, 200);
                    for (int j = 0; j <= steps; j++)
                        for (int k = 0; k <= steps - j; k++)
                        {
                            float g = (float)j / steps, h = (float)k / steps;
                            if (cut)
                            {
                                var w = uv[t[i]] * (1 - g - h) + uv[t[i + 1]] * g + uv[t[i + 2]] * h;
                                if (cut.GetPixelBilinear(w.x, w.y).a < 0.45f) continue;
                            }
                            var p = a * (1 - g - h) + b * g + c * h;
                            var q = p;
                            for (int s = 0; s < 4; s++) q = p - ToSun * ((p.y - ColliderBake.Height(sand, q.x, q.z)) / ToSun.y);
                            int x = (int)((q.x / side + 0.5f) * n), z = (int)((q.z / side + 0.5f) * n);
                            if (x >= 0 && z >= 0 && x < n && z < n) dark[z * n + x] = true;
                        }
                }
                if (cut) Object.DestroyImmediate(cut);
            }
            var pixels = map.GetPixels();
            for (int z = 0; z < Grid; z++)
                for (int x = 0; x < Grid; x++)
                {
                    // Somewhat wider than its own square: soft edges.
                    int sum = 0, all = 0;
                    for (int b = -2; b < fine + 2; b++)
                        for (int a = -2; a < fine + 2; a++)
                        {
                            int i = x * fine + a, j = z * fine + b;
                            if (i < 0 || j < 0 || i >= n || j >= n) continue;
                            all++;
                            if (dark[j * n + i]) sum++;
                        }
                    int at = z * Grid + x;
                    if (sum > 0 && pixels[at].a <= 0) pixels[at].a = -(float)sum / all;
                }
            map.SetPixels(pixels);
            map.Apply(false);
            EditorUtility.SetDirty(map);
        }
    }
}
