using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using Object = UnityEngine.Object;

namespace QuestWater.EditorTools
{
    /// <summary>Makes the textures, the render settings, the scene and the Quest build. Each step can run again.</summary>
    public static class QuestWaterSetup
    {
        const string Root = "Assets/QuestWater";
        const string ScenePath = Root + "/QuestWater.unity";
        const string Pipeline = Root + "/Settings/QuestWater_RPAsset.asset";
        const string Apk = "Builds/QuestWater.apk";

        [MenuItem("QuestWater/1 Set up project and scene")]
        public static void SetUp()
        {
            BakeTextures();
            SetUpPipeline();
            SetUpPlayer();
            SetUpXR();
            BuildScene();
            AssetDatabase.SaveAssets();
            Debug.Log("QuestWater: set up");
        }

        // ---------------------------------------------------------------- textures

        static void BakeTextures()
        {
            Directory.CreateDirectory(Root + "/Textures");
            const int n = 512;
            var random = new System.Random(7);

            // Ripples: waves with whole numbers of periods, so the tile repeats without a seam.
            var waves = Enumerable.Range(0, 34).Select(_ =>
            {
                double a = random.NextDouble() * Math.PI * 2, k = 3 + 26 * Math.Pow(random.NextDouble(), 1.5);
                return (x: Math.Round(k * Math.Cos(a)), y: Math.Round(k * Math.Sin(a)), phase: random.NextDouble() * Math.PI * 2);
            }).Where(w => w.x != 0 || w.y != 0).ToArray();
            var cells = Points(random, 11);
            var small = Points(random, 23);
            var detail = new Color[n * n];
            var pattern = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double u = (x + 0.5) / n, v = (y + 0.5) / n, sx = 0, sy = 0;
                    foreach (var w in waves)
                    {
                        double len = Math.Sqrt(w.x * w.x + w.y * w.y), c = Math.Cos(2 * Math.PI * (w.x * u + w.y * v) + w.phase) / Math.Pow(len, 0.35);
                        sx += c * w.x / len;
                        sy += c * w.y / len;
                    }
                    float wu = (float)u + 0.018f * Mathf.Sin(2 * Mathf.PI * (3 * (float)v + 0.2f)), wv = (float)v + 0.018f * Mathf.Sin(2 * Mathf.PI * (4 * (float)u));
                    float edge = Edge(cells, 11, wu, wv), fine = Edge(small, 23, wu, wv);
                    float caustic = Mathf.Pow(1 - Mathf.Clamp01(edge * 1.5f), 5);
                    detail[y * n + x] = new Color(0.5f + 0.13f * (float)sx, 0.5f + 0.13f * (float)sy, caustic);
                    float lace = Mathf.Max(1 - edge * 1.35f, 0.85f * (1 - fine * 1.5f));
                    float tone = 0.5f + 0.5f * Tile(u, v, 5, 4);
                    float grain = 0.6f * (float)random.NextDouble() + 0.4f * (0.5f + 0.5f * Tile(u, v, 64, 1));
                    pattern[y * n + x] = new Color(Mathf.Clamp01(lace), Mathf.Clamp01(tone), grain);
                }
            Save(detail, n, "Detail");
            Save(pattern, n, "Pattern");
        }

        static Vector2[] Points(System.Random r, int cells) =>
            Enumerable.Range(0, cells * cells).Select(_ => new Vector2((float)r.NextDouble(), (float)r.NextDouble())).ToArray();

        /// <summary>Distance to the border between cells (second nearest minus nearest point), 0 on it.</summary>
        static float Edge(Vector2[] points, int cells, float u, float v)
        {
            float x = u * cells, y = v * cells, first = 9, second = 9;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            for (int b = -2; b <= 2; b++)
                for (int a = -2; a <= 2; a++)
                {
                    var p = points[Wrap(j + b, cells) * cells + Wrap(i + a, cells)];
                    float d = new Vector2(i + a + p.x - x, j + b + p.y - y).magnitude;
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
            return second - first;
        }

        static float Tile(double u, double v, int period, int octaves)
        {
            float sum = 0, amp = 0.6f;
            for (int o = 0; o < octaves; o++, period *= 2, amp *= 0.55f)
            {
                float x = (float)u * period, y = (float)v * period;
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                float fx = x - i, fy = y - j, sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
                float H(int a, int b) => Mathf.Repeat(Mathf.Sin(Wrap(a, period) * 127.1f + Wrap(b, period) * 311.7f + period) * 43758.547f, 1) * 2 - 1;
                sum += amp * Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), sx), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), sx), sy);
            }
            return sum;
        }

        static int Wrap(int a, int n) => ((a % n) + n) % n;

        static void Save(Color[] pixels, int n, string name)
        {
            var t = new Texture2D(n, n, TextureFormat.RGB24, false, true);
            t.SetPixels(pixels);
            string path = $"{Root}/Textures/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 2;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = n, format = TextureImporterFormat.ASTC_5x5 });
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- render pipeline, player, XR

        static void SetUpPipeline()
        {
            const string renderer = Root + "/Settings/QuestWater_Renderer.asset";
            if (!File.Exists(renderer)) AssetDatabase.CopyAsset("Assets/Settings/Mobile_Renderer.asset", renderer);
            if (!File.Exists(Pipeline)) AssetDatabase.CopyAsset("Assets/Settings/Mobile_RPAsset.asset", Pipeline);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(renderer);
            Set(data, ("postProcessData", null), ("m_IntermediateTextureMode", 0));
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Pipeline);
            Set(asset, ("m_MSAA", 4), ("m_RenderScale", 1f), ("m_SupportsHDR", false), ("m_RequireDepthTexture", false), ("m_RequireOpaqueTexture", false),
                ("m_MainLightRenderingMode", 0), ("m_MainLightShadowsSupported", false), ("m_AdditionalLightsRenderingMode", 0), ("m_SoftShadowsSupported", false),
                ("m_UseAdaptivePerformance", false), ("m_SupportsLightCookies", false), ("m_VolumeProfile", null));
            var s = new SerializedObject(asset);
            s.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = data;
            s.ApplyModifiedPropertiesWithoutUndo();

            // Android uses the quality level "Mobile"; only that level gets the new pipeline asset.
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
                if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Mobile")
                    levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline").objectReferenceValue = asset;
            quality.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(Object target, params (string name, object value)[] values)
        {
            var s = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                var p = s.FindProperty(name) ?? throw new InvalidOperationException($"{target.name} has no {name}");
                switch (value)
                {
                    case null: p.objectReferenceValue = null; break;
                    case bool b: p.boolValue = b; break;
                    case int i: p.intValue = i; break;
                    case float f: p.floatValue = f; break;
                }
            }
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        static void SetUpPlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.DefaultCompany.AltPlay");
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetMobileMTRendering(android, true);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        static void SetUpXR()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || !perTarget)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var manager = perTarget.ManagerSettingsForBuildTarget(group);
            if (!manager.activeLoaders.Any(l => l is OpenXRLoader) && !XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, group))
                throw new InvalidOperationException("QuestWater: the OpenXR loader was not assigned");
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(group);
            foreach (string id in new[]
            {
                "com.unity.openxr.feature.metaquest", "com.unity.openxr.feature.input.oculustouch", "com.unity.openxr.feature.input.metaquestplus",
                "com.unity.openxr.feature.foveatedrendering", "com.unity.openxr.feature.extension.performance_settings",
            })
            {
                var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, id) ?? throw new InvalidOperationException($"QuestWater: no OpenXR feature {id}");
                feature.enabled = true;
                if (id.EndsWith("metaquest"))
                {
                    Set(feature, ("m_foveatedRenderingApi", (int)OpenXRSettings.BackendFovationApi.SRPFoveation));
                    TargetQuest3(feature);
                }
                EditorUtility.SetDirty(feature);
            }
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            EditorUtility.SetDirty(settings);
        }

        /// <summary>With Quest Pro among the targets, foveation makes the manifest demand eye tracking, which Quest 3 lacks.</summary>
        static void TargetQuest3(Object feature)
        {
            var s = new SerializedObject(feature);
            var devices = s.FindProperty("targetDevices");
            for (int i = 0; i < devices.arraySize; i++)
            {
                var d = devices.GetArrayElementAtIndex(i);
                d.FindPropertyRelative("enabled").boolValue = d.FindPropertyRelative("visibleName").stringValue.StartsWith("Quest 3");
            }
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- scene

        static Material MaterialAt(string name, string shader, params string[] textures)
        {
            string path = $"{Root}/Settings/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
            m.shader = Shader.Find(shader);
            foreach (string t in textures) m.SetTexture($"_{t}Tex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{t}.png"));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            RenderSettings.skybox = MaterialAt("Sky", "QuestWater/Sky");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var beach = new GameObject("Beach").AddComponent<QuestBeach>();
            beach.solver = AssetDatabase.LoadAssetAtPath<ComputeShader>(Root + "/Shaders/QuestWater.compute");
            beach.beachMaterial = MaterialAt("Beach", "QuestWater/Beach", "Detail", "Pattern");
            beach.rockMaterial = MaterialAt("Rock", "QuestWater/Rock", "Pattern");

            var rig = new GameObject("Visitor").AddComponent<VisitorRig>();
            var head = new GameObject("Head", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            head.transform.SetParent(rig.transform, false);
            var camera = head.GetComponent<Camera>();
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 4000;
            camera.allowHDR = false;
            rig.beach = beach;
            rig.head = head.transform;

            var bench = beach.gameObject.AddComponent<QuestBench>();
            bench.beach = beach;
            bench.rig = rig;

            ColliderBake.AddTo(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        // ---------------------------------------------------------------- build

        [MenuItem("QuestWater/2 Build APK")]
        public static void Build()
        {
            // OpenXR's own checks read the settings of the selected tab and stop with an exception on any other.
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            SetUpXR();
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            // Release code, so the numbers are those of a shipped app. The scene list of the project stays as it is.
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = Apk, target = BuildTarget.Android, options = BuildOptions.None });
            var s = report.summary;
            Debug.Log($"QuestWater: build {s.result}, {s.totalErrors} errors, {s.totalSize / 1048576} MB, {s.totalTime.TotalSeconds:0} s");
            if (s.result != BuildResult.Succeeded) throw new BuildFailedException("QuestWater: build failed");
        }
    }
}
