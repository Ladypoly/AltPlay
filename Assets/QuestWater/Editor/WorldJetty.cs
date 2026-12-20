using System.Collections.Generic;
using System.Linq;
using BS;
using BS.VisualScripting;
using Unity.VisualScripting;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>A driftwood jetty between the stones on the left, with a plank that throws whoever jumps on it.</summary>
    public static partial class WorldSetup
    {
        // The same curve and heights as in build_jetty of Art/props_generator.py; the origin lies at the level of the calm sea.
        static readonly Vector3 JettyPlace = new(-10.5f, 0, -4);
        static readonly Vector2[] JettyWay = { new(-0.25f, 5.6f), new(-1.1f, 2.1f), new(-1.0f, -1.6f), new(1.1f, -4.9f) };
        const float JettyLow = 0.42f, JettyHigh = 1.15f, JettyWide = 1.25f, PlankOut = 1.9f, PlankBack = 1.5f;

        /// <summary>Along the jetty, 0 to 1: the place, the height of the deck, the direction out to sea.</summary>
        static (Vector3 at, float deck, Vector3 way) JettyAt(float t)
        {
            float u = 1 - t, s = Mathf.Min(t / 0.8f, 1);
            var p = JettyWay[0] * (u * u * u) + JettyWay[1] * (3 * u * u * t) + JettyWay[2] * (3 * u * t * t) + JettyWay[3] * (t * t * t);
            var d = (JettyWay[1] - JettyWay[0]) * (u * u) + (JettyWay[2] - JettyWay[1]) * (2 * u * t) + (JettyWay[3] - JettyWay[2]) * (t * t);
            return (new Vector3(p.x, 0, p.y), Mathf.Lerp(JettyLow, JettyHigh, s * s * (3 - 2 * s)), new Vector3(d.x, 0, d.y).normalized);
        }

        static Vector3[] jettyPosts;
        /// <summary>Where the posts pass the level of the calm sea, in the world: read from the model, where each leans and stands a little off.</summary>
        static Vector3[] JettyPosts
        {
            get
            {
                if (jettyPosts != null) return jettyPosts;
                var mesh = Hut("Jetty")["Hut wood 0"];
                var tint = mesh.colors;
                // The dark part of each post: a ring at its foot, 2 m down, and one above the water.
                var dark = mesh.vertices.Where((_, i) => Mathf.Abs(tint[i].r - 0.30f) + Mathf.Abs(tint[i].g - 0.33f) + Mathf.Abs(tint[i].b - 0.24f) < 0.01f).ToArray();
                var feet = new List<List<Vector3>>();
                foreach (var v in dark.Where(v => v.y < -1.5f))
                {
                    var same = feet.Find(f => Flat(f[0] - v) < 0.25f);
                    if (same == null) feet.Add(new List<Vector3> { v }); else same.Add(v);
                }
                static Vector3 Middle(IEnumerable<Vector3> ring)
                {
                    var box = new Bounds(ring.First(), Vector3.zero);
                    foreach (var v in ring) box.Encapsulate(v);
                    return box.center;
                }
                return jettyPosts = feet.Select(f =>
                {
                    Vector3 low = Middle(f), high = Middle(dark.Where(v => v.y > -0.5f && Flat(v - low) < 0.35f));
                    return JettyPlace + Vector3.Lerp(low, high, Mathf.InverseLerp(low.y, high.y, 0));
                }).ToArray();
            }
        }
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>The middle of the ladder at the water.</summary>
        static Vector3 JettyLadder
        {
            get
            {
                var (end, _, way) = JettyAt(1);
                return JettyPlace + end - new Vector3(-way.z, 0, way.x) * (JettyWide / 2 + 0.17f) - way * 0.95f;
            }
        }

        /// <summary>The cells of the water map that the posts fill, where waves can reach them.</summary>
        static IEnumerable<int> PostCells(Color[] sand) => JettyPosts
            .Select(p => (int)((p.z / WaterSim.Domain + 0.5f) * Grid) * Grid + (int)((p.x / WaterSim.Domain + 0.5f) * Grid)).Where(i => sand[i].r < 0.6f);

        /// <summary>Which of the posts a point of the jetty belongs to: its row in the Stones map plus one, or 0.</summary>
        static float PostRow(Vector3 at)
        {
            int best = -1;
            float near = 0.3f;
            for (int i = QuestBeach.Rocks.Length; i < Stones.Length; i++)
                if (Flat((Vector3)Stones[i] - at) is var far && far < near) (best, near) = (i, far);
            return best + 1;
        }

        static Transform Jetty()
        {
            var jetty = Made("Jetty", "Jetty", JettyPlace, 0);
            void Bar(string name, Vector3 a, Vector3 b, float wide, float thick)
            {
                var o = Block(jetty, name, (a + b) / 2 + Vector3.down * (thick / 2), new Vector3(wide, thick, (b - a).magnitude + 0.06f));
                o.localRotation = Quaternion.LookRotation(b - a);
            }
            const int pieces = 14;
            for (int i = 0; i < pieces; i++)
            {
                var (a, low, _) = JettyAt((float)i / pieces);
                var (b, high, _) = JettyAt((i + 1f) / pieces);
                Bar("Deck", a + Vector3.up * low, b + Vector3.up * high, JettyWide, 0.12f);
            }
            // The plank hangs down a little towards its end.
            var (end, _, way) = JettyAt(1);
            Vector3 Plank(float y) => end + way * y + Vector3.up * (JettyHigh + 0.178f + 0.05f * (y + PlankBack) / (PlankOut + PlankBack) - 0.03f * Mathf.Pow(Mathf.Max(y, 0), 2));
            Bar("Plank", Plank(-PlankBack), Plank(0), 0.46f, 0.06f);
            Bar("Plank", Plank(0), Plank(1), 0.45f, 0.06f);
            Bar("Plank", Plank(1), Plank(PlankOut), 0.43f, 0.06f);

            // A ladder to climb out of the water again: what a hand can hold on to.
            var side = new Vector3(-way.z, 0, way.x); // the model's +x, with its -y along the way
            Vector3 Beside(float x, float back, float y) => end + side * -x - way * back + Vector3.up * y;
            float beside = JettyWide / 2 + 0.2f;
            for (int i = 0; i < Mathf.FloorToInt((JettyHigh + 0.5f) / 0.3f) + 1; i++)
                Hold(jetty, "Rung", Beside(beside + 0.1f - (i * 0.3f + 0.5f) * 0.1f / (JettyHigh + 1.95f), 0.95f, -0.65f + 0.3f * i), way, 0.5f, 0.026f);
            foreach (float back in new[] { 0.71f, 1.19f })
                Hold(jetty, "Rail", Beside(beside + 0.01f, back, JettyHigh + 0.4f), Vector3.up, 0.8f, 0.036f);

            var spring = new GameObject("Springs").transform;
            spring.SetParent(jetty, false);
            spring.localPosition = Plank(PlankOut - 0.3f);
            spring.localRotation = Quaternion.LookRotation(way);
            Run(spring.gameObject, BoardGraph(way));
            var kept = spring.GetComponent<Variables>().declarations;
            foreach (string name in new[] { "next look", "rise", "was", "at", "ready", "power" }) kept.Set(name, 0f);
            kept.Set("last", -10f);
            return jetty;
        }

        /// <summary>Something fixed to hold on to and climb, as the SDK's handhold.</summary>
        static void Hold(Transform on, string name, Vector3 at, Vector3 along, float length, float radius)
        {
            var o = new GameObject(name) { layer = 20 };
            o.transform.SetParent(on, false);
            o.transform.SetLocalPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, along));
            var shape = o.AddComponent<CapsuleCollider>();
            shape.height = length;
            shape.radius = radius;
            var handle = o.AddComponent<BSGrabHandle>();
            Set(handle, "grabType", p => p.intValue = (int)BSGrabType.Cylinder);
            Set(handle, "grabRadius", p => p.floatValue = radius);
        }

        /// <summary>A function of this object's own component.</summary>
        static ValueOutput OfOwn(FlowGraph g, System.Type type, string name, float x, float y, ValueOutput with)
        {
            var call = Add(g, new InvokeMember(new Member(type, name, new[] { with.type })), x, y);
            with.ConnectToValid(call.inputParameters[0]);
            return call.result;
        }
    }
}
