using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestWater
{
    static class BeachMeshes
    {
        /// <summary>One square of the beach. The vertex shader lifts it, so the bounds are given.</summary>
        public static Mesh Patch(Vector2 min, float side, int quads)
        {
            int n = quads + 1;
            var vertices = new Vector3[n * n];
            var indices = new int[quads * quads * 6];
            for (int z = 0, v = 0; z < n; z++)
                for (int x = 0; x < n; x++, v++)
                    vertices[v] = new Vector3(min.x + side * x / quads, 0, min.y + side * z / quads);
            for (int z = 0, t = 0; z < quads; z++)
                for (int x = 0; x < quads; x++)
                {
                    int a = z * n + x;
                    indices[t++] = a; indices[t++] = a + n; indices[t++] = a + 1;
                    indices[t++] = a + 1; indices[t++] = a + n; indices[t++] = a + n + 1;
                }
            return Build("Beach patch", vertices, indices, new Bounds(new Vector3(min.x + side / 2, 0, min.y + side / 2), new Vector3(side, 28, side)));
        }

        /// <summary>Open sea around the square: rings that grow towards the horizon.</summary>
        public static Mesh FarSea(float half, int perSide, int rings, float reach)
        {
            int around = perSide * 4;
            var vertices = new List<Vector3>();
            var points = new List<Vector2>(); // which one it is: its texel in the world's texture of the far sea
            var indices = new List<int>();
            float grows = Mathf.Log(reach / half);
            rings++; // the apron is one more
            for (int r = 0; r <= rings; r++)
            {
                // The first ring hangs down inside the seam like an apron: whenever the far sea stood higher than the near edge,
                // one saw the sky below it as a thin white line.
                float s = r == 0 ? half - 0.5f : half * Mathf.Exp(grows * Mathf.Pow((r - 1) / (rings - 1f), 1.35f)); // the second one is the seam itself; close together there, as in the pass "Far swell"
                float y = r == 0 ? -1f : 0f;
                for (int i = 0; i < around; i++)
                {
                    float t = 2f * (i % perSide) / perSide - 1f;
                    Vector2 p = (i / perSide) switch { 0 => new(t, -1), 1 => new(1, t), 2 => new(-t, 1), _ => new(-1, -t) };
                    // Square at the seam, round at the horizon.
                    p = Vector2.Lerp(p, p.normalized, Mathf.Max(r - 1, 0) / (rings - 1f));
                    vertices.Add(new Vector3(p.x * s, y, p.y * s));
                    points.Add(new Vector2(i, r));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < around; i++)
                {
                    int a = r * around + i, b = r * around + (i + 1) % around;
                    indices.AddRange(new[] { a, b, a + around, b, b + around, a + around });
                }
            var mesh = Build("Far sea", vertices.ToArray(), indices.ToArray(), new Bounds(Vector3.zero, new Vector3(reach * 2, 28, reach * 2)));
            mesh.SetUVs(0, points);
            // Where each point goes while the far water is flat, beyond the last of the swell (FarKeep in Swell.hlsl): 23 rings within eleven pixels cost
            // as much as all the rest of the sea. Place, and which texel.
            var plain = new List<Vector4>();
            for (int i = 0; i < vertices.Count; i++)
            {
                int r = i / around, to = r;
                foreach (int stays in new[] { 18, 22, 27, 32 }) if (r >= stays && r < rings) to = stays;
                int j = to * around + i % around;
                plain.Add(new Vector4(vertices[j].x, vertices[j].z, points[j].x, points[j].y));
            }
            mesh.SetUVs(1, plain);
            return mesh;
        }

        public static Mesh Rock(int seed)
        {
            const int rows = 20, columns = 32;
            var vertices = new Vector3[(rows + 1) * (columns + 1)];
            var indices = new List<int>();
            float o = seed * 13.7f;
            for (int r = 0, v = 0; r <= rows; r++)
                for (int c = 0; c <= columns; c++, v++)
                {
                    float a = Mathf.PI * r / rows, b = 2 * Mathf.PI * (c % columns) / columns;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    float n = Noise(d * 1.3f, o) * 0.45f + Noise(d * 3.1f, o + 5) * 0.16f;
                    vertices[v] = Vector3.Scale(d, new Vector3(1, 0.85f, 1)) * (0.8f + n);
                }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int a = r * (columns + 1) + c, b = a + columns + 1;
                    indices.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            var mesh = new Mesh { name = "Rock", vertices = vertices };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            // The first and last column share a place, so they share a normal.
            var normals = mesh.normals;
            for (int r = 0; r <= rows; r++)
            {
                int a = r * (columns + 1), b = a + columns;
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Noise(Vector3 p, float o) =>
            (Mathf.PerlinNoise(p.x + o + 20, p.y + 20) + Mathf.PerlinNoise(p.y + o + 40, p.z + 40) + Mathf.PerlinNoise(p.z + o + 60, p.x + 60)) / 3f;

        static Mesh Build(string name, Vector3[] vertices, int[] indices, Bounds bounds)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = vertices };
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
