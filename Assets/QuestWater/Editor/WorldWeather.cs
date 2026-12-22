using System;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

namespace QuestWater.EditorTools
{
    /// <summary>Weather, plants and the horizon. The shaders take the weather from one number (Weather.hlsl); here is what else follows it: rain, sound, the light on avatars.</summary>
    public static partial class WorldSetup
    {
        const string Forecast = "_QWSetWeather";

        // 0 to 1, told by the weather's row of the sea board while one weather fades into another.
        static ValueOutput Storm(FlowGraph g, float x, float y) => Global(g, "_QWStorm", x + 500, y);

        static void Weather()
        {
            var clouds = $"{Root}/Textures/Clouds.png";
            var i = (TextureImporter)AssetImporter.GetAtPath(clouds);
            if (i.sRGBTexture || i.wrapMode != TextureWrapMode.Repeat || i.anisoLevel != 4)
            {
                (i.sRGBTexture, i.wrapMode, i.anisoLevel) = (false, TextureWrapMode.Repeat, 4);
                i.SaveAndReimport();
            }
            RenderSettings.skybox.SetTexture("_Clouds", AssetDatabase.LoadAssetAtPath<Texture2D>(clouds));
            EditorUtility.SetDirty(RenderSettings.skybox);

            const int drops = 1100;
            var corners = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) };
            var rain = new Mesh
            {
                vertices = Enumerable.Range(1, drops).SelectMany(n => corners.Select(c => c + Vector3.forward * n)).ToArray(),
                triangles = Enumerable.Range(0, drops).SelectMany(n => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => 4 * n + c)).ToArray(),
                bounds = new Bounds(Vector3.zero, new Vector3(100, 60, 100)),
            };
            var look = MaterialAt("Rain", "QuestWater/World/Rain");
            var bar = GameObject.Find("Beach bar").transform.position;
            look.SetVector("_Roof", new Vector4(bar.x, bar.z, RoofWide + 0.15f, bar.y));
            EditorUtility.SetDirty(look);
            var foam = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/FoamStep.mat");
            foam.SetVector("_Roof", new Vector4(bar.x, bar.z, 2.8f, 0));
            EditorUtility.SetDirty(foam);
            Draw(null, "Rain", Put(rain, $"{Folder}/Meshes/Rain.asset"), look);
            Draw(null, "Gulls that circle", Put(GullsMesh(), $"{Folder}/Meshes/Gulls.asset"), MaterialAt("Gulls", "QuestWater/World/Gulls"));

            var sun = RenderSettings.sun;
            (sun.color, sun.intensity) = (Color.white, 1);
            Run(sun.gameObject, DaylightGraph());
            sun.GetComponent<Variables>().declarations.Set("next light", 0f);
        }

        static void WeatherSounds()
        {
            FireBurns();
            var sky = new GameObject("Sounds of the weather");
            var rain = Place("Rain falls", Vector3.zero, sky.transform);
            Sound(rain, "Rain", 0, 0, 0, true, true, true);
            Run(rain, LoudIn("Rain", g => Times(g, Storm(g, -1000, 300), null, 0.5f, -300, 300)));
            var thunder = Place("Thunder", Vector3.zero, sky.transform);
            Sound(thunder, "Thunder", 0.9f, 0, 0, false, false);
            Run(thunder, LightningGraph());
            var gulls = LoudIn("Gulls", g => Times(g, Do(g, typeof(Mathf), "Min", -450, 300, Do(g, typeof(Mathf), "InverseLerp", -600, 300, 0.8f, 0.2f, Plus(g, Storm(g, -1400, 300), Global(g, "_QWDark", -900, 400), -750, 300)), Sum(g, Global(g, "_QWNight", -900, 450), -1, 1, -600, 450)), null, 0.5f, -300, 300));
            for (int i = 1; i <= 3; i++) Run(GameObject.Find("Sounds").transform.Find("Gull " + i).gameObject, gulls);
        }

        static ScriptGraphAsset LoudIn(string what, Func<FlowGraph, ValueOutput> loud)
        {
            var g = new FlowGraph { title = what + " and weather", summary = "How loud it is in this weather." };
            Every(g, 0.25f, -1600, 0).ConnectToValid(Glide(g, loud(g), 0.4f, 0, 0, 0.25f).assign);
            return SaveGraph("Sound " + what.ToLower() + " weather", g);
        }

        // The light on avatars: sun, sunset, clouds, storm, night.
        static readonly Color[] SunOn = { new(1.6f, 1.44f, 1.22f), new(1.55f, 0.78f, 0.36f), new(0.5f, 0.51f, 0.52f), new(0.2f, 0.22f, 0.24f), new(0.13f, 0.18f, 0.29f) },
            SkyOn = { new(0.58f, 0.65f, 0.74f), new(0.55f, 0.46f, 0.55f), new(0.62f, 0.65f, 0.68f), new(0.40f, 0.43f, 0.47f), new(0.16f, 0.2f, 0.3f) };

        // And the light that all shaders of the world draw with, in the same order: TOLD in QuestLook.hlsl. Its sunny ones also stand there and in WorldLight.cs.
        static readonly (string name, Vector4[] of)[] Lights =
        {
            ("_QWSun", new Vector4[] { new(2.9f, 2.5f, 1.95f, 1), new(2.7f, 1.2f, 0.45f, 1), new(0.75f, 0.77f, 0.78f, 1), new(0.28f, 0.31f, 0.34f, 1), new(0.16f, 0.22f, 0.36f, 1) }),
            ("_QWAmbient", new Vector4[] { new(0.30f, 0.40f, 0.54f, 1), new(0.34f, 0.26f, 0.36f, 1), new(0.44f, 0.48f, 0.53f, 1), new(0.20f, 0.235f, 0.27f, 1), new(0.06f, 0.09f, 0.17f, 1) }),
            ("_QWHorizon", new Vector4[] { new(0.46f, 0.66f, 0.80f, 1), new(1.10f, 0.44f, 0.17f, 1), new(0.55f, 0.60f, 0.64f, 1), new(0.22f, 0.26f, 0.29f, 1), new(0.05f, 0.085f, 0.15f, 1) }),
            ("_QWZenith", new Vector4[] { new(0.035f, 0.20f, 0.56f, 1), new(0.09f, 0.13f, 0.42f, 1), new(0.33f, 0.38f, 0.44f, 1), new(0.09f, 0.11f, 0.135f, 1), new(0.006f, 0.012f, 0.04f, 1) }),
            ("_QWSide", new Vector4[] { new(0.10f, 0.045f, -0.01f, 1), new(0.42f, 0.03f, -0.09f, 1), new(0.03f, 0.03f, 0.02f, 1), new(0, 0, 0, 1), new(0.012f, 0.018f, 0.03f, 1) }),
        };

        static ScriptGraphAsset DaylightGraph()
        {
            var g = new FlowGraph { title = "Daylight", summary = "The light on avatars follows the weather and the night." };
            var s = new Steps(g, Often(g, "next light", 0.12f, -1500, 600), 0);
            ValueOutput Now<T>(T[] of)
            {
                object Mix(string weather, float y)
                {
                    object mixed = of[0];
                    for (int k = 1; k < of.Length; k++)
                        mixed = Do(g, typeof(T), "Lerp", s.x + 100, y + 200 * k, mixed, of[k], Sum(g, Global(g, weather, s.x - 300, y + 200 * k), 1, 1 - k, s.x - 100, y + 200 * k));
                    return mixed;
                }
                return Do(g, typeof(T), "Lerp", s.x + 300, 700, Do(g, typeof(T), "Lerp", s.x + 200, 700, Mix(Forecast, 700), Mix("_QWWeatherWas", 2000), Global(g, "_QWWeatherOld", s.x, 3300)), of[^1], Global(g, "_QWNight", s.x, 3400));
            }
            void Shine(Type type, string member, Color[] of)
            {
                var mix = Now(of);
                s.x += 400;
                var set = Add(g, new SetMember(new Member(type, member)), s.x, 600);
                mix.ConnectToValid(set.input);
                s.Next(set.assign, set.assigned);
                s.x += 400;
            }
            Shine(typeof(Light), "color", SunOn);
            Shine(typeof(RenderSettings), "ambientLight", SkyOn);
            foreach (var (name, of) in Lights)
            {
                var mix = Now(of);
                s.x += 400;
                var set = SetGlobal(g, "SetGlobalVector", typeof(Vector4), s.x, 600);
                Give(set, 0, name);
                mix.ConnectToValid(set.inputParameters[1]);
                s.Next(set.enter, set.exit);
                s.x += 400;
            }
            return SaveGraph("Daylight", g);
        }

        /// <summary>Two soft flickers, then thunder. Never more than that in some seconds: flashing light is bad for some people.</summary>
        static ScriptGraphAsset LightningGraph()
        {
            var g = new FlowGraph { title = "Lightning", summary = "In a storm: a flash, and thunder a little later." };
            var storm = Ask(g, Storm(g, -900, 900), true, 0.8f, -100, 600);
            Every(g, 9, -900, 600).ConnectToValid(storm.enter);
            var s = new Steps(g, storm.ifTrue, 200);
            void Flash(float bright, float seconds)
            {
                var set = SetGlobal(g, "SetGlobalFloat", typeof(float), s.x, 600);
                Give(set, 0, "_QWFlash");
                Give(set, 1, bright);
                s.Next(set.enter, set.exit);
                if (seconds > 0) s.Wait(seconds);
            }
            Flash(0.3f, 0.05f); Flash(0.65f, 0.1f); Flash(0.3f, 0.08f); Flash(0.08f, 0.35f); Flash(0.4f, 0.1f); Flash(0.15f, 0.1f); Flash(0, 0);
            var wait = Add(g, new WaitForSecondsUnit(), s.x, 600);
            Do(g, typeof(UnityEngine.Random), "Range", s.x - 200, 900, 0.4f, 2.5f).ConnectToValid(wait.seconds);
            s.Next(wait.enter, wait.exit);
            var play = Add(g, new InvokeMember(new Member(typeof(AudioSource), "Play", Type.EmptyTypes)), s.x, 600);
            s.Next(play.enter, play.exit);
            return SaveGraph("Lightning", g);
        }

        /// <summary>x across the wings, y up, z along the body plus ten for each bird.</summary>
        static Mesh GullsMesh()
        {
            var v = new List<Vector3>();
            var shade = new List<Vector2>();
            var t = new List<int>();
            for (int bird = 0; bird < 6; bird++)
            {
                int first = v.Count;
                void P(float x, float y, float z, float tint) { v.Add(new Vector3(x, y, z + 10 * bird)); shade.Add(new Vector2(tint, 0)); }
                P(0, 0.02f, 0.42f, 1.0f); P(-0.07f, 0.03f, 0.05f, 1.15f); P(0.07f, 0.03f, 0.05f, 1.15f); P(0, 0, -0.45f, 1.0f); P(-0.12f, 0, -0.55f, 1.1f); P(0.12f, 0, -0.55f, 1.1f);
                t.AddRange(new[] { 0, 1, 2, 1, 3, 2, 3, 4, 5 }.Select(k => first + k));
                foreach (float side in new[] { -1f, 1f })
                {
                    int w = v.Count;
                    P(0.04f * side, 0.03f, 0.17f, 0.95f); P(0.04f * side, 0.03f, -0.1f, 0.95f); P(0.5f * side, 0.03f, 0.22f, 0.85f); P(0.5f * side, 0.03f, -0.02f, 0.85f); P(1.05f * side, 0.03f, -0.12f, 0.12f);
                    t.AddRange(new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4 }.Select(k => w + k));
                }
            }
            return new Mesh { vertices = v.ToArray(), uv = shade.ToArray(), triangles = t.ToArray(), bounds = new Bounds(new Vector3(0, 15, -5), new Vector3(90, 30, 90)) };
        }

        // ---------------------------------------------------------------- what grows and lies about

        static void Dress(Color[] sand, Texture2D map)
        {
            var dice = new System.Random(5);
            float Any(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            // Grass moves the more the higher it is; its light comes through. Neither belongs to shells.
            var grows = Prop("Plants", "Hut.png", new Color(0.95f, 0.95f, 0.95f), false, 2048);
            grows.EnableKeyword("SWAY");
            var lies = Prop("Litter", "Hut.png", Color.white, false, 2048);
            var baked = Prop("Baked plants", "Hut.png", Color.white, true, 2048);
            baked.EnableKeyword("SWAY");
            baked.SetFloat("_Sway", 1);
            baked.SetFloat("_Cull", 0);
            baked.SetTexture("_QWDig", AssetDatabase.LoadAssetAtPath<Texture>(Folder + "/Dig.asset"));
            foreach (var m in new[] { grows, lies, baked }) EditorUtility.SetDirty(m);
            Mesh Model(string file, bool sways)
            {
                var mesh = Hut(file).Values.First();
                var v = mesh.vertices;
                mesh.colors = mesh.colors.Select((c, i) => { c.a = sways ? 0.22f * Mathf.Pow(Mathf.Clamp01(v[i].y / 0.7f), 1.5f) : 0; return c; }).ToArray();
                return mesh;
            }
            Mesh grass = Model("Dunegrass", true), plant = Model("Duneplant", true), shell = Model("Shell", false), star = Model("Starfish", false);

            // x, z and how far around it stays free.
            var free = new List<Vector3> { new(-4.5f, 11, 3.6f), new(-11.2f, 4.15f, 2.2f), new(-10.3f, 6.1f, 2.0f), new(3.1f, 5.6f, 1.7f), new(5.4f, 8.8f, 2.6f), new(10.3f, 4.9f, 1.8f), new(6.9f, 4.4f, 1.4f),
                new(8.6f, 4.6f, 1.3f), new(6, 1.7f, 1.5f), new(3.5f, 2.6f, 1.3f), new(8.2f, 11.2f, 2.9f), new(12.4f, 11.2f, 2.9f), new(-2.5f, 0.6f, 2f), new(-3.4f, 4f, 1.8f), new(-4, 7, 1.8f), new(FirePlace.x, FirePlace.y, 2.4f), new(14.35f, 8.55f, 1.6f), new(-9f, 3.85f, 1.5f), new(-11.3f, 10.8f, 2.4f), new(-9.8f, 12.8f, 2f), new(-8.4f, 14.6f, 2f), new(-12.6f, 4.55f, 1.9f) };
            foreach (string palm in new[] { "Palm", "Leaning palm", "Palm at the net", "Palm by the boards" }) { var p = GameObject.Find(palm).transform.position; free.Add(new Vector3(p.x, p.z, 0.45f)); }
            bool Free(float x, float z, float extra) => free.All(f => new Vector2(f.x - x, f.y - z).magnitude > f.z + extra);

            var corners = Enumerable.Range(0, 4).Select(i => new GameObject("Plants " + i).transform).ToArray();
            int made = 0;
            var kit = GameObject.Find("Sea board").transform.TransformPoint(new Vector3(2.2f, 0, -0.2f));
            void Put1(string name, Mesh mesh, Material look, float x, float z, float size, float tilt, float sink)
            {
                if (new Vector2(x - kit.x, z - kit.z).magnitude < 1.35f) return; // the sand moulds stand there
                var corner = corners[(x > 0 ? 1 : 0) + (z > 8 ? 2 : 0)];
                var o = Draw(corner, $"{name} {made++}", mesh, look);
                o.SetPositionAndRotation(OnSand(sand, x, z) + Vector3.down * sink, Quaternion.Euler(Any(-tilt, tilt), Any(0, 360), Any(-tilt, tilt)));
                o.localScale = Vector3.one * size;
            }
            float H(float x, float z) => ColliderBake.Height(sand, x, z);
            // Clumps, most of them along the rim of the dune and by the palms.
            for (int clump = 0, tries = 0; clump < 36 && tries < 4000; tries++)
            {
                float x = Any(-16, 17), z = Any(2.5f, 18.5f), h = H(x, z);
                if (h < 0.48f || !Free(x, z, 0.4f) || h > 1.02f && Any(0, 1) < 0.8f) continue;
                clump++;
                for (int k = dice.Next(2, 6); k > 0; k--)
                {
                    float a = x + Any(-0.75f, 0.75f), b = z + Any(-0.75f, 0.75f);
                    if (Free(a, b, 0) && H(a, b) > 0.42f) Put1("Grass", grass, grows, a, b, Any(0.7f, 1.2f), 4, 0);
                }
                if (Any(0, 1) < 0.55f) Put1("Plant", plant, grows, x + Any(-0.6f, 0.6f), z + Any(-0.6f, 0.6f), Any(0.8f, 1.5f), 4, 0.01f);
            }
            for (int n = 0, tries = 0; n < 46 && tries < 4000; tries++)
            {
                float x = Any(-13, 14), z = Any(-2.5f, 6), h = H(x, z);
                if (h is < 0.02f or > 0.6f) continue;
                n++;
                bool isStar = n % 8 == 0;
                Put1(isStar ? "Starfish" : "Shell", isStar ? star : shell, lies, x, z, isStar ? Any(0.9f, 1.4f) : Any(0.8f, 1.7f), 9, 0.002f);
            }
            CastShadows(sand, map, corners.Select(c => c.gameObject).ToArray());

            using var room = new LightRoom(sand, map);
            foreach (var c in corners) Bake(room, sand, c, 0, "All 0", c.GetComponentsInChildren<MeshRenderer>(), baked);

            var land = Prop("Baked far land", "Hut.png", Color.white, true, 2048);
            land.SetFloat("_Cull", 0);
            foreach (var (file, way, far, size, yaw) in new[] { ("Farislandlow", 112f, 640f, 120f, -50f), ("Farisland", 338f, 560f, 85f, 100f) })
            {
                var o = Made(file, $"Island at {way:0}", Quaternion.Euler(0, way, 0) * Vector3.forward * far, yaw);
                o.localScale = Vector3.one * size;
                Bake(room, sand, o, 0, "All 0", o.GetComponentsInChildren<MeshRenderer>(), land);
            }
        }
    }
}
