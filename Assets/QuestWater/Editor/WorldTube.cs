using System;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Waves that break into a tunnel (Tube.hlsl). The water's map is a height for each place and cannot hang over, so the wave has a mesh of its own,
    /// whose points are worked out once a frame in a small texture. It needs no graph: all follows from the shared clock.
    /// While the great wave comes, the same mesh is the lip that it throws.
    /// </summary>
    public static partial class WorldSetup
    {
        const int TubeS = 56, TubeL = 80; // as in Tube.hlsl

        static void Tube(Transform root, Texture surface, Texture foam, Texture sand, Texture dig)
        {
            var m = MaterialAt("WorldTube", "QuestWater/World/Tube");
            m.renderQueue = 1999; // before the water that it hides
            m.SetTexture("_QWSurf", surface);
            m.SetTexture("_QWFoam", foam);
            m.SetTexture("_QWSand", sand);
            m.SetTexture("_QWDig", dig);
            m.SetTexture("_QWTube", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Tube.asset"));
            EditorUtility.SetDirty(m);
            Draw(root, "Tunnel wave", TubeMesh(), m);
        }

        static CustomRenderTexture TubeMap(Texture water)
        {
            var map = Map("Tube", "QuestWater/World/Water", 2 * (TubeS + 1), TubeL + 1, GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, false, null, 7);
            Wire(map, ("_State", water));
            return map;
        }

        // ---- the same wave for what floats on it

        const float TubeEvery = 20, TubeFrom = -80, TubePace = 6;

        /// <summary>TubeNow() in Tube.hlsl: how high the wave gets, where it begins to break, and to which side it runs.</summary>
        static void TellTube(FlowGraph g, Action<string, ValueOutput> tell, float x, float y)
        {
            ValueOutput M(string name, float x_, float y_, params object[] with) => Do(g, typeof(Mathf), name, x_, y_, with);
            ValueOutput Number(float y_) => M("Floor", x + 300, y_, Times(g, Global(g, "_QWClock", x, y_), null, 1 / TubeEvery, x + 150, y_));
            ValueOutput Dice(float k, float y_) => M("Repeat", x + 600, y_, Sum(g, Number(y_), 7 * 0.6180339887f, (3 * k + 1) * 0.6180339887f, x + 450, y_), 1f);
            ValueOutput Grows(float y_) => M("SmoothStep", x + 600, y_, 0f, 1f, M("InverseLerp", x + 450, y_, -78f, -52f, TubeCrests(g, x, y_)));
            ValueOutput Calm(float y_) => M("InverseLerp", x + 600, y_, 0.5f, 0f, Global(g, "_QWTsunami", x + 400, y_));
            var sea = Sum(g, M("Exp", x + 600, y, Times(g, Global(g, "_QWHigh", x + 300, y), null, -1.2f, x + 450, y)), -4.2f, 4.2f, x + 750, y);
            tell("_QWTubeHigh", Times(g, Times(g, sea, Sum(g, Dice(1, y + 200), 0.18f, 0.82f, x + 800, y + 200), 1, x + 950, y), Times(g, Grows(y + 400), Calm(y + 600), 1, x + 800, y + 400), 1, x + 1100, y));
            tell("_QWTubeStart", Sum(g, Dice(2, y + 800), 3, -50, x + 800, y + 800));
            tell("_QWTubeSide", Sum(g, M("Repeat", x + 600, y + 1000, Number(y + 1000), 2f), -2, 1, x + 800, y + 1000));
        }

        static ValueOutput TubeCrests(FlowGraph g, float x, float y) => Sum(g, Do(g, typeof(Mathf), "Repeat", x + 150, y, Global(g, "_QWClock", x, y), TubeEvery), TubePace, TubeFrom, x + 300, y);

        /// <summary>
        /// Lifts what this player rides on such a wave, as Tube.hlsl draws it, and lets the board slide down its wall: who gets in front of the
        /// lip and steers along the wall stays in the tunnel. Goes on from s; needs "along".
        /// </summary>
        static void RidesTheTube(FlowGraph g, Steps s, bool board, float y)
        {
            ValueOutput K(string name, float x_, float y_) => KeptAs(g, name, x_, y_);
            ValueOutput M(string name, float x_, float y_, params object[] with) => Do(g, typeof(Mathf), name, x_, y_, with);
            ValueOutput At(string axis, float x_, float y_) => Of(g, typeof(Vector3), axis, x_ + 150, y_, Of(g, typeof(Rigidbody), "position", x_, y_));
            Holds(s, "along", AlongWave(g, At, s.x - 700, y + 300), y);
            Holds(s, "tube aside", Plus(g, Times(g, At("x", s.x - 700, y + 300), null, SwellWay.y, s.x - 350, y + 300), Sum(g, At("z", s.x - 700, y + 450), -SwellWay.x, -1, s.x - 350, y + 450), s.x - 200, y + 300), y);
            Holds(s, "tube high", Times(g, Global(g, "_QWTubeHigh", s.x - 500, y + 300), Sum(g, M("SmoothStep", s.x - 350, y + 450, 0f, 1f, M("InverseLerp", s.x - 500, y + 450, 19f, 31f, M("Abs", s.x - 650, y + 450, K("tube aside", s.x - 800, y + 450)))), -1, 1, s.x - 200, y + 450), 1, s.x - 100, y + 300), y);
            s.x += 600;
            // In wave heights before its crest; and how far it has broken here.
            var off = Less(g, K("along", s.x - 900, y + 300), Plus(g, TubeCrests(g, s.x - 1200, y + 450), Times(g, K("tube aside", s.x - 1100, y + 600), K("tube aside", s.x - 1100, y + 700), -0.004f, s.x - 900, y + 600), s.x - 750, y + 450), s.x - 600, y + 300);
            var part = Add(g, new ScalarDivide(), s.x - 300, y + 300);
            off.ConnectToValid(part.dividend);
            M("Max", s.x - 450, y + 500, K("tube high", s.x - 600, y + 500), 0.6f).ConnectToValid(part.divisor);
            Holds(s, "tube before", part.quotient, y);
            s.x += 600;
            Holds(s, "tube breaks", Sum(g, Less(g, Less(g, TubeCrests(g, s.x - 1100, y + 300), Global(g, "_QWTubeStart", s.x - 800, y + 450), s.x - 650, y + 300),
                Times(g, Global(g, "_QWTubeSide", s.x - 800, y + 600), K("tube aside", s.x - 800, y + 700), 0.75f, s.x - 650, y + 600), s.x - 500, y + 300), 1 / 4.5f, -0.75f * 17 / 4.5f, s.x - 300, y + 300), y);
            ValueOutput Rise(float more, float y_)
            {
                float x = s.x - 1900;
                ValueOutput U(float y__) => Sum(g, K("tube before", x, y__), 1, more, x + 150, y__);
                ValueOutput Hump(float wide, float y__)
                {
                    ValueOutput V(float by, float y___) => M("Exp", x + 600, y___, M("Clamp", x + 450, y___, Times(g, U(y___), null, by, x + 300, y___), -9f, 9f));
                    return Times(g, M("Pow", x + 900, y__, Plus(g, V(1 / wide, y__), V(-1 / wide, y__ + 100), x + 750, y__), -2f), null, 4, x + 1050, y__);
                }
                var wall = M("Min", x + 1200, y_ + 300, Hump(1.7f, y_ + 300), Sum(g, M("SmoothStep", x + 600, y_ + 600, 0f, 1f, M("InverseLerp", x + 450, y_ + 600, -1f, 0.05f, U(y_ + 600))), -0.95f, 0.95f, x + 1050, y_ + 600));
                return M("Lerp", x + 1400, y_, Hump(1.3f, y_), wall, M("InverseLerp", x + 1200, y_ + 800, -1f, 0.2f, K("tube breaks", x + 1000, y_ + 800)));
            }
            s.x += 2200;
            // Once it has fallen in there is half of it left, and near the beach none.
            Holds(s, "tube high", Times(g, Times(g, K("tube high", s.x - 500, y + 300), Sum(g, M("InverseLerp", s.x - 500, y + 450, 1.45f, 2.2f, K("tube breaks", s.x - 700, y + 450)), -0.6f, 1, s.x - 300, y + 450), 1, s.x - 150, y + 300),
                M("InverseLerp", s.x - 300, y + 600, -13f, -18f, TubeCrests(g, s.x - 700, y + 600)), 1, s.x - 50, y + 300), y);
            Holds(s, "own surge", Times(g, Rise(0, y + 900), K("tube high", s.x - 300, y + 700), 1, s.x - 100, y + 700), y);
            Holds(s, "own", 1, y);
            if (!board) return;
            s.x += 2200;
            Holds(s, "tube steep", Times(g, Less(g, Rise(0.12f, y + 900), Rise(-0.12f, y + 2100), s.x - 300, y + 900), M("InverseLerp", s.x - 300, y + 700, 0.2f, 0.8f, K("tube high", s.x - 500, y + 700)), 1 / 0.24f, s.x - 100, y + 900), y);
            Holds(s, "tube pull", M("Clamp", s.x - 100, y + 300, Times(g, K("tube steep", s.x - 400, y + 300), null, -9.8f * 0.7f, s.x - 250, y + 300), -3f, 9f), y);
            // Its water takes along whoever is on its wall, as fast as it runs itself: ahead goes further out from under the lip, back lets go of it.
            s.x += 900;
            ValueOutput Within(float from, float to, string what, float y_) => M("InverseLerp", s.x - 700, y_, from, to, K(what, s.x - 900, y_));
            Holds(s, "tube takes", Times(g, Times(g, Within(-0.45f, -0.2f, "tube before", y + 300), Within(1.6f, 1.1f, "tube before", y + 450), 1, s.x - 500, y + 300),
                Times(g, Times(g, Within(2.1f, 1.7f, "tube breaks", y + 600), Within(0.4f, 1f, "tube high", y + 750), 1, s.x - 500, y + 600), Within(-0.8f, -0.4f, "steer y", y + 900), 1, s.x - 300, y + 600), 1, s.x - 150, y + 300), y);
            s.x += 1200;
            var place = Less(g, Sum(g, K("steer y", s.x - 1200, y + 300), 0.3f, 0.62f, s.x - 1000, y + 300), K("tube before", s.x - 1000, y + 450), s.x - 850, y + 300);
            var runs = AlongWave(g, (axis, x_, y_) => Of(g, typeof(Vector3), axis, x_ + 150, y_, Of(g, typeof(Rigidbody), "linearVelocity", x_, y_)), s.x - 1500, y + 600);
            var gains = Times(g, M("Clamp", s.x - 350, y + 300, Times(g, Less(g, Sum(g, place, 5, TubePace, s.x - 700, y + 300), runs, s.x - 600, y + 300), null, 0.12f, s.x - 450, y + 300), -0.3f, 0.45f), K("tube takes", s.x - 400, y + 500), 1, s.x - 200, y + 300);
            // Along the wall it slides the faster, the more it points that way: at its best as fast as the wave breaks, 8 m/s.
            ValueOutput Aside(Type of, string what, float y_) { ValueOutput V(string axis, float y__) => Of(g, typeof(Vector3), axis, s.x - 1100, y__, Of(g, of, what, s.x - 1250, y__));
                return Plus(g, Times(g, V("x", y_), null, SwellWay.y, s.x - 950, y_), Times(g, V("z", y_ + 100), null, -SwellWay.x, s.x - 950, y_ + 100), s.x - 800, y_); }
            var slides = Times(g, M("Clamp", s.x - 350, y + 900, Times(g, Less(g, Times(g, Aside(typeof(Transform), "forward", y + 900), null, 9, s.x - 700, y + 900), Aside(typeof(Rigidbody), "linearVelocity", y + 1200), s.x - 600, y + 900), null, 0.1f, s.x - 450, y + 900), -0.3f, 0.3f), K("tube takes", s.x - 400, y + 1100), 1, s.x - 200, y + 900);
            var push = Triple(g, s.x, y);
            Plus(g, Times(g, gains, null, SwellWay.x, s.x - 100, y + 300), Times(g, slides, null, SwellWay.y, s.x - 100, y + 900), s.x - 50, y + 300).ConnectToValid(push.inputParameters[0]);
            Give(push, 1, 0f);
            Plus(g, Times(g, gains, null, SwellWay.y, s.x - 100, y + 450), Times(g, slides, null, -SwellWay.x, s.x - 100, y + 1050), s.x - 50, y + 450).ConnectToValid(push.inputParameters[2]);
            s.Next(push.enter, push.exit);
            var go = Call(g, typeof(Rigidbody), "AddForce", s.x + 300, y, null, push.result, ForceMode.VelocityChange);
            s.Next(go.enter, go.exit);
            s.x += 900;
            Says(s, "_QWWaveSlope", M("Clamp", s.x - 100, y + 300, K("tube steep", s.x - 300, y + 300), -1f, 1f), y);
        }

        /// <summary>Each point holds which texel it stands for: how far along the wave's cross-section, and which cross-section.</summary>
        static Mesh TubeMesh()
        {
            var points = new Vector3[(TubeS + 1) * (TubeL + 1)];
            var triangles = new int[TubeS * TubeL * 6];
            for (int l = 0, i = 0; l <= TubeL; l++)
                for (int s = 0; s <= TubeS; s++)
                    points[i++] = new Vector3(s, l, 0);
            for (int l = 0, i = 0; l < TubeL; l++)
                for (int s = 0; s < TubeS; s++)
                {
                    int a = l * (TubeS + 1) + s, b = a + TubeS + 1;
                    foreach (int k in new[] { a, a + 1, b, b, a + 1, b + 1 }) triangles[i++] = k;
                }
            var mesh = new Mesh { vertices = points, triangles = triangles, bounds = new Bounds(new Vector3(0, 6, -110), new Vector3(300, 30, 270)) };
            return Put(mesh, $"{Folder}/Meshes/Tunnel wave.asset");
        }
    }
}
