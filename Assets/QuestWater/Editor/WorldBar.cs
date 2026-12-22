using System.Linq;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Two palms from Slipstream Island and a round thatched bar with drinks to take along. Each has a cheaper version for
    /// further away. WorldLight.cs bakes their light into their points and their shadow into the sand map.
    /// </summary>
    public static partial class WorldSetup
    {
        static void PalmsAndBar()
        {
            var sand = ColliderBake.ReadSand();
            var bark = Prop("Palm bark", "PalmBark.png", new Color(1.15f, 1.05f, 0.95f));
            var leaves = Prop("Palm leaves", "PalmLeaves.png", new Color(1.7f, 1.75f, 1.3f), false, 1024, true);
            var palm = Palm(sand, "Palme", "Palm", 1.6f, 12.4f, 0.86f, 30, bark, leaves);
            var leaning = Palm(sand, "PalmeBend", "Leaning palm", -9.6f, 9.4f, 0.8f, 170, bark, leaves);
            var third = Palm(sand, "Palme", "Palm at the net", 13.6f, 15.1f, 0.7f, 140, bark, leaves);
            var fourth = Palm(sand, "PalmeBend", "Palm by the boards", -13.1f, 12.3f, 0.66f, 215, bark, leaves);
            var bar = Bar(sand);
            LightAndJoin(sand, new[] { palm, leaning, third, fourth }, bar, new[] { GameObject.Find("Tool board").transform, GameObject.Find("Sea board").transform, Bench(sand), Hammock(sand), GameObject.Find("Hammock cloth").transform, Jetty(), Campfire(sand) }.Concat(Games(sand)).ToArray());
        }

        /// <param name="way">Degrees from inland (+z): which way it leans, or is turned if it stands straight.</param>
        static GameObject Palm(Color[] sand, string file, string name, float x, float z, float size, float way, Material bark, Material leaves)
        {
            var model = Model(file);
            var trunk = model.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == file + "_LOD0");
            var points = trunk.sharedMesh.vertices.Select(p => model.transform.InverseTransformPoint(trunk.transform.TransformPoint(p))).ToArray();
            float top = points.Max(p => p.y), foot = points.Min(p => p.y);
            Vector3 Middle(float at)
            {
                var near = points.OrderBy(p => Mathf.Abs(p.y - at)).Take(12).ToArray();
                return near.Aggregate(Vector3.zero, (a, b) => a + b) / near.Length;
            }
            Vector3 crown = Middle(top), drift = crown - Middle(foot);
            var palm = new GameObject(name);
            float turn = new Vector2(drift.x, drift.z).magnitude > 1 ? way - Mathf.Atan2(drift.x, drift.z) * Mathf.Rad2Deg : way;
            palm.transform.SetPositionAndRotation(OnSand(sand, x, z) + Vector3.down * 0.15f, Quaternion.Euler(0, turn, 0));
            palm.transform.localScale = Vector3.one * size;

            float Sway(Vector3 p) => Mathf.Clamp01((Vector3.Distance(p, crown) - 0.7f) / 3);
            for (int i = 0; i < 2; i++)
            {
                Draw(palm.transform, $"Trunk {i}", Copied(model, $"{file}_LOD{i}", null, _ => 0), bark);
                Draw(palm.transform, $"Leaves {i}", Copied(model, $"{file}Leafs_LOD{i}", null, Sway), leaves);
            }

            const int pieces = 4;
            float low = Mathf.Max(foot, 0);
            for (int i = 0; i < pieces; i++)
            {
                Vector3 a = Middle(Mathf.Lerp(low, top, (float)i / pieces)), b = Middle(Mathf.Lerp(low, top, (i + 1f) / pieces));
                var o = new GameObject("Trunk collider " + i) { layer = 20 }; // a hand that grabs it holds on: players can climb
                o.transform.SetParent(palm.transform, false);
                o.transform.SetLocalPositionAndRotation((a + b) / 2, Quaternion.FromToRotation(Vector3.up, b - a));
                var c = o.AddComponent<CapsuleCollider>();
                c.radius = i == 0 ? 0.36f : 0.27f;
                c.height = (b - a).magnitude + 2 * c.radius;
            }
            return palm;
        }

        /// <summary>The round bar on top of the island. Its front faces the sea, the way in is at the back.</summary>
        static Transform Bar(Color[] sand)
        {
            const float radius = 2f, top = 1f, wayIn = 0.1f; // as made by the generator
            var bar = Made("RoundBar", "Beach bar", OnSand(sand, -4.5f, 11), -12);

            // Straight pieces round the counter, posts on it.
            const int pieces = 18, posts = 8;
            for (int i = 0; i < pieces; i++)
            {
                float share = Mathf.Lerp(wayIn / 2, 1 - wayIn / 2, (i + 0.5f) / pieces), turn = 360 * share;
                var o = Block(bar, "Counter", Quaternion.Euler(0, turn, 0) * new Vector3(0, top / 2 - 0.2f, radius - 0.06f), new Vector3(2 * Mathf.PI * (radius + 0.25f) * (1 - wayIn) / pieces, top + 0.4f, 0.68f));
                o.localRotation = Quaternion.Euler(0, turn, 0);
            }
            for (int i = 0; i < posts; i++)
                Block(bar, "Post", Quaternion.Euler(0, 360f * (i + 0.5f) / posts, 0) * new Vector3(0, 1.2f, radius), new Vector3(0.26f, 2.6f, 0.26f));

            PearlBowl(bar, top, radius + 0.02f);

            // Drinks to take along. They come back by themselves, like the tools.
            var drink = Prop("Drinks", "Cocktail.png", Color.white);
            int number = 0;
            foreach (var (file, angle) in new[] { ("Cocktail_01", 150f), ("Cocktail_03", 170f), ("Cocktail_05", 190f), ("Cocktail_07", 212f) })
            {
                var mesh = Copied(Model(file), null, file, _ => 0.35f);
                const float size = 0.62f;
                var cup = Tool(bar, file.Replace("_0", " "), Quaternion.Euler(0, angle, 0) * new Vector3(0, top + 0.004f, radius + 0.12f), Quaternion.Euler(0, angle, 0), 0.3f);
                Drinkable(cup, mesh, drink, size, number++);
                Box(cup, new Vector3(0, 0.07f, 0), new Vector3(0.09f, 0.14f, 0.09f));
                Grip(cup, new Vector3(0, 0.07f, 0), Quaternion.identity, 0.14f, 0.04f);
            }
            return bar;
        }
    }
}
