using System;
using System.Linq;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace QuestWater.EditorTools
{
    /// <summary>
    /// Waves that break into a tunnel (Tube.hlsl). The water's map is a height for each place and cannot hang over, so the wave has a mesh of its own,
    /// whose points are worked out once a frame in a small texture. It needs no graph: all follows from the shared clock.
    /// While the tsunami comes, the same mesh is the lip that it throws. These tunnels come only with the waves set as high as they go.
    /// A second mesh is for the "curls": waves of the solver itself that got high and steep enough to break.
    /// </summary>
    public static partial class WorldSetup
    {
        const int TubeS = 56, TubeL = 104, CurlM = 72, CurlWide = 52, CurlWaves = 2; // as in Tube.hlsl

        static void Tube(Transform root, Texture surface, Texture foam, Texture sand, Texture dig)
        {
            void One(string name, string material, string map, int rows, int waves, int puffs)
            {
                var points = AssetDatabase.LoadAssetAtPath<Texture>($"{Folder}/{map}.asset");
                var m = MaterialAt(material, "QuestWater/World/Tube");
                m.renderQueue = 1999; // before the water that it hides
                m.SetTexture("_QWSurf", surface);
                m.SetTexture("_QWFoam", foam);
                m.SetTexture("_QWSand", sand);
                m.SetTexture("_QWDig", dig);
                m.SetTexture("_QWTube", points);
                EditorUtility.SetDirty(m);
                Draw(root, name, TubeMesh(name, rows, waves), m);
                var spray = MaterialAt(material + "Spray", "QuestWater/World/TubeSpray");
                spray.SetTexture("_QWTube", points);
                spray.SetTexture("_PatternTex", m.GetTexture("_PatternTex"));
                spray.SetVector("_Rows", new Vector4(rows + 1, waves));
                EditorUtility.SetDirty(spray);
                var corners = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) };
                Draw(root, name + " spray", Put(new Mesh
                {
                    vertices = Enumerable.Range(0, puffs).SelectMany(i => corners.Select(c => c + Vector3.forward * i)).ToArray(),
                    triangles = Enumerable.Range(0, puffs).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * i + c)).ToArray(),
                    bounds = TubeBounds,
                }, $"{Folder}/Meshes/{name} spray.asset"), spray);
            }
            One("Tunnel wave", "WorldTube", "Tube", TubeL, 1, 200);
            One("Curling waves", "WorldCurl", "CurlPoints", CurlM, CurlWaves, 280);
        }

        static readonly Bounds TubeBounds = new(new Vector3(0, 6, -110), new Vector3(300, 30, 270));

        /// <summary>Follows the solver's own waves, see the pass "Curls" in WaterWorld.shader. What draws the water reads it.</summary>
        static CustomRenderTexture CurlMap(Texture water, Texture swell)
        {
            var curls = Map("Curls", "QuestWater/World/Water", CurlWide, 2 * CurlWaves, GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, true, null, 8);
            Wire(curls, ("_Swell", swell), ("_State", water));
            var points = Map("CurlPoints", "QuestWater/World/Water", 2 * (TubeS + 1), CurlWaves * (CurlM + 1), GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, false, null, 9);
            Wire(points, ("_Swell", swell), ("_State", water), ("_Curls", curls));
            return curls;
        }

        static CustomRenderTexture TubeMap(Texture water, Texture swell)
        {
            var map = Map("Tube", "QuestWater/World/Water", 2 * (TubeS + 1), TubeL + 1, GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, false, null, 7);
            Wire(map, ("_Swell", swell), ("_State", water));
            return map;
        }

        // ---- the same wave for what floats on it

        const float TubeEvery = 30, TubeFrom = -80, TubePace = 6, TubeLane = 31, TubeRuns = 58;

        /// <summary>TubeNow() in Tube.hlsl: how high its peak gets, where it begins to break, and where along it that is.</summary>
        static void TellTube(FlowGraph g, Action<string, ValueOutput> tell, float x, float y)
        {
            ValueOutput M(string name, float x_, float y_, params object[] with) => Do(g, typeof(Mathf), name, x_, y_, with);
            ValueOutput Number(float y_) => M("Floor", x + 300, y_, Times(g, Global(g, "_QWClock", x, y_), null, 1 / TubeEvery, x + 150, y_));
            ValueOutput Dice(float k, float y_) => M("Repeat", x + 600, y_, Sum(g, Number(y_), 7 * 0.6180339887f, (3 * k + 1) * 0.6180339887f, x + 450, y_), 1f);
            ValueOutput Step(float from, float to, float y_) => M("SmoothStep", x + 600, y_, 0f, 1f, M("InverseLerp", x + 450, y_, from, to, TubeCrests(g, x, y_)));
            ValueOutput Grows(float y_) => Times(g, Step(-78, -50, y_), Step(36, 14, y_ + 90), 1, x + 700, y_);
            ValueOutput Calm(float y_) => Times(g, M("InverseLerp", x + 600, y_, 0.5f, 0f, Global(g, "_QWTsunami", x + 400, y_)), M("InverseLerp", x + 600, y_ + 80, 5f, 6f, Global(g, "_QWSetWaves", x + 400, y_ + 80)), 1, x + 700, y_);
            var sea = Sum(g, M("Exp", x + 600, y, Times(g, Global(g, "_QWHigh", x + 300, y), null, -1.2f, x + 450, y)), -4.2f, 4.2f, x + 750, y);
            tell("_QWTubeHigh", Times(g, Times(g, sea, Sum(g, Dice(1, y + 200), 0.15f, 0.85f, x + 800, y + 200), 1, x + 950, y), Times(g, Grows(y + 400), Calm(y + 600), 1, x + 800, y + 400), 1, x + 1100, y));
            tell("_QWTubeStart", Sum(g, Dice(2, y + 800), 4, -45, x + 800, y + 800));
            tell("_QWTubePeak", Sum(g, Dice(3, y + 1000), 12, -6, x + 800, y + 1000));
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
            Holds(s, "tube aside", Plus(g, Times(g, At("x", s.x - 700, y + 300), null, SwellWay.y, s.x - 350, y + 300), Sum(g, At("z", s.x - 700, y + 450), -SwellWay.x, 0, s.x - 350, y + 450), s.x - 200, y + 300), y);
            // How far on its way past the island it is, and how far from its peak it has broken by now.
            s.x += 600;
            var runs = Less(g, TubeCrests(g, s.x - 900, y + 300), Global(g, "_QWTubeStart", s.x - 900, y + 450), s.x - 550, y + 300);
            Holds(s, "tube part", Sum(g, runs, 1 / TubeRuns, 0, s.x - 300, y + 300), y);
            ValueOutput Part(float x_, float y_) => M("Clamp01", x_ + 150, y_, K("tube part", x_, y_));
            Holds(s, "tube open", Plus(g, Times(g, Sum(g, Times(g, Part(s.x - 900, y + 300), Part(s.x - 900, y + 400), 1, s.x - 650, y + 300), -0.5f, 1.5f, s.x - 500, y + 300), Part(s.x - 900, y + 500), TubeLane, s.x - 350, y + 300),
                Times(g, M("Min", s.x - 500, y + 600, K("tube part", s.x - 700, y + 600), 0f), null, 0.8f * TubeRuns, s.x - 350, y + 600), s.x - 150, y + 300), y);
            Holds(s, "tube off", M("Abs", s.x - 100, y + 300, Less(g, K("tube aside", s.x - 700, y + 300), Times(g, Global(g, "_QWTubePeak", s.x - 700, y + 450), Sum(g, Part(s.x - 900, y + 550), -1, 1, s.x - 550, y + 550), 1, s.x - 400, y + 450), s.x - 250, y + 300)), y);
            // Highest where it breaks next, softly lower to its shoulders.
            s.x += 900;
            ValueOutput Out(float y_) => Less(g, K("tube off", s.x - 1100, y_), M("Max", s.x - 1000, y_ + 80, K("tube open", s.x - 1100, y_ + 80), 0f), s.x - 850, y_);
            ValueOutput Sided(float inner, float outer, float y_) => M("Lerp", s.x - 550, y_, inner, outer, M("InverseLerp", s.x - 700, y_, -0.01f, 0.01f, Out(y_)));
            var far = Add(g, new ScalarDivide(), s.x - 600, y + 300);
            Out(y + 300).ConnectToValid(far.dividend);
            Sided(13, 14, y + 500).ConnectToValid(far.divisor);
            var over = M("Clamp", s.x - 500, y + 300, far.quotient, -9f, 9f);
            var peak = Times(g, M("Pow", s.x - 200, y + 300, Plus(g, M("Exp", s.x - 400, y + 300, over), M("Exp", s.x - 400, y + 400, Times(g, over, null, -1, s.x - 450, y + 400)), s.x - 300, y + 300), -2f), null, 4, s.x - 100, y + 300);
            Holds(s, "tube high", Times(g, Times(g, Global(g, "_QWTubeHigh", s.x - 300, y + 900), M("Lerp", s.x - 50, y + 300, Sided(0.62f, 0.22f, y + 700), 1f, peak), 1, s.x + 50, y + 300),
                Sum(g, M("SmoothStep", s.x - 350, y + 1100, 0f, 1f, M("InverseLerp", s.x - 500, y + 1100, 34f, 46f, M("Abs", s.x - 650, y + 1100, K("tube aside", s.x - 800, y + 1100)))), -1, 1, s.x - 200, y + 1100), 1, s.x + 150, y + 300), y);
            s.x += 600;
            // In wave heights before its crest; and how far it has broken here.
            var off = Less(g, K("along", s.x - 900, y + 300), Plus(g, TubeCrests(g, s.x - 1200, y + 450), Times(g, K("tube aside", s.x - 1100, y + 600), K("tube aside", s.x - 1100, y + 700), -0.0035f, s.x - 900, y + 600), s.x - 750, y + 450), s.x - 600, y + 300);
            var part = Add(g, new ScalarDivide(), s.x - 300, y + 300);
            off.ConnectToValid(part.dividend);
            M("Max", s.x - 450, y + 500, K("tube high", s.x - 600, y + 500), 0.6f).ConnectToValid(part.divisor);
            Holds(s, "tube before", part.quotient, y);
            s.x += 600;
            // As q in TubeBreaks(): up to 2.3 it is a tunnel.
            var by = Add(g, new ScalarDivide(), s.x - 300, y + 300);
            Less(g, K("tube open", s.x - 700, y + 300), K("tube off", s.x - 700, y + 400), s.x - 500, y + 300).ConnectToValid(by.dividend);
            M("Lerp", s.x - 450, y + 500, 9f, 5f, M("Sqrt", s.x - 550, y + 500, M("Clamp01", s.x - 620, y + 500, K("tube part", s.x - 700, y + 500)))).ConnectToValid(by.divisor);
            Holds(s, "tube breaks", by.quotient, y);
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
            // Once it has fallen in there is little of it left.
            Holds(s, "tube high", Times(g, K("tube high", s.x - 500, y + 300), Sum(g, M("InverseLerp", s.x - 500, y + 450, 2.3f, 3.1f, K("tube breaks", s.x - 700, y + 450)), -0.8f, 1, s.x - 300, y + 450), 1, s.x - 150, y + 300), y);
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
                Times(g, Times(g, Within(2.8f, 2.3f, "tube breaks", y + 600), Within(0.4f, 1f, "tube high", y + 750), 1, s.x - 500, y + 600), Within(-0.8f, -0.4f, "steer y", y + 900), 1, s.x - 300, y + 600), 1, s.x - 150, y + 300), y);
            s.x += 1200;
            var place = Less(g, Sum(g, K("steer y", s.x - 1200, y + 300), 0.3f, 0.62f, s.x - 1000, y + 300), K("tube before", s.x - 1000, y + 450), s.x - 850, y + 300);
            var goes = AlongWave(g, (axis, x_, y_) => Of(g, typeof(Vector3), axis, x_ + 150, y_, Of(g, typeof(Rigidbody), "linearVelocity", x_, y_)), s.x - 1500, y + 600);
            var gains = Times(g, M("Clamp", s.x - 350, y + 300, Times(g, Less(g, Sum(g, place, 5, TubePace, s.x - 700, y + 300), goes, s.x - 600, y + 300), null, 0.12f, s.x - 450, y + 300), -0.3f, 0.45f), K("tube takes", s.x - 400, y + 500), 1, s.x - 200, y + 300);
            // Along the wall it slides the faster, the more it points that way: at its best as fast as the wave breaks, 5 to 6 m/s.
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
            Holds(s, "_QWWaveSlope", M("Clamp", s.x - 100, y + 300, K("tube steep", s.x - 300, y + 300), -1f, 1f), y);
        }

        /// <summary>Each point holds which texel it stands for: how far along the wave's cross-section, and which cross-section.</summary>
        static Mesh TubeMesh(string name, int rows, int waves)
        {
            var points = new Vector3[(TubeS + 1) * (rows + 1) * waves];
            var triangles = new int[TubeS * rows * waves * 6];
            for (int l = 0, i = 0; l < (rows + 1) * waves; l++)
                for (int s = 0; s <= TubeS; s++)
                    points[i++] = new Vector3(s, l, 0);
            for (int l = 0, i = 0; l < (rows + 1) * waves; l++)
                for (int s = 0; s < TubeS && l % (rows + 1) < rows; s++)
                {
                    int a = l * (TubeS + 1) + s, b = a + TubeS + 1;
                    foreach (int k in new[] { a, a + 1, b, b, a + 1, b + 1 }) triangles[i++] = k;
                }
            var mesh = new Mesh { vertices = points, triangles = triangles, bounds = TubeBounds };
            return Put(mesh, $"{Folder}/Meshes/{name}.asset");
        }
    }
}
