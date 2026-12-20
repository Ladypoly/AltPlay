using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Extensions.PerformanceSettings;
using XRStats = UnityEngine.XR.Provider.XRStats;

namespace QuestWater
{
    /// <summary>
    /// Runs the test cases one after another and logs what each costs, with the tag [QW]. Started by
    /// adb shell am start -n package/activity --ez bench true [--ez lock true]. Otherwise the A button steps through them.
    /// </summary>
    public sealed class QuestBench : MonoBehaviour
    {
        public QuestBeach beach;
        public VisitorRig rig;
        public float settle = 3f, measure = 8f;

        sealed class Case { public string name; public int grid = 512; public bool simulate = true, draw = true; public float foveation; }

        static readonly Case[] Cases =
        {
            new() { name = "empty", simulate = false, draw = false },
            new() { name = "draw only", simulate = false },
            new() { name = "sim 512 only", draw = false },
            new() { name = "full 256", grid = 256 },
            new() { name = "full 512" },
            new() { name = "full 512 foveated", foveation = 1 },
            new() { name = "full 768", grid = 768 },
            new() { name = "full 1024", grid = 1024 },
            new() { name = "full 512 again" },
        };
        const int Standard = 4;

        InputAction next;
        int current = Standard;
        readonly List<XRDisplaySubsystem> displays = new();
        XRDisplaySubsystem Display => displays.Count > 0 ? displays[0] : null;

        IEnumerator Start()
        {
            next = new InputAction(binding: "<XRController>{RightHand}/{PrimaryButton}");
            next.Enable();
            while (!beach.WarmedUp) yield return null;
            SubsystemManager.GetSubsystems(displays);
            float hz = 0;
            Display?.TryGetDisplayRefreshRate(out hz);
            Debug.Log($"[QW] device {SystemInfo.deviceModel} | {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} | eye {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight} {XRSettings.stereoRenderingMode} | {hz:0} Hz");
            if (Extra("bench")) yield return Run();
        }

        void Update()
        {
            if (next == null || !next.WasPressedThisFrame()) return;
            current = (current + 1) % Cases.Length;
            Apply(Cases[current], false);
            Debug.Log($"[QW] case {Cases[current].name}");
        }

        void Apply(Case c, bool fixedRate)
        {
            beach.SetGrid(c.grid);
            beach.simulate = c.simulate;
            beach.fixedRate = fixedRate;
            beach.Visible = c.draw;
            if (Display == null) return;
            Display.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
            Display.foveatedRenderingLevel = c.foveation;
        }

        IEnumerator Run()
        {
            rig.lockView = Extra("lock");
            // Both clocks at the highest level an app may hold, so the cases compare.
            XrPerformanceSettingsFeature.SetPerformanceLevelHint(PerformanceDomain.Gpu, PerformanceLevelHint.SustainedHigh);
            XrPerformanceSettingsFeature.SetPerformanceLevelHint(PerformanceDomain.Cpu, PerformanceLevelHint.SustainedHigh);
            foreach (var c in Cases)
            {
                Apply(c, true);
                while (!beach.WarmedUp) yield return null;
                yield return new WaitForSecondsRealtime(settle);
                Debug.Log($"[QW] BEGIN {c.name}");
                var gpu = new List<float>();
                int frames = Time.frameCount;
                float begin = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - begin < measure)
                {
                    if (Display != null && XRStats.TryGetStat(Display, "perfmetrics.appgputime", out float g) && g > 0) gpu.Add(g);
                    yield return null;
                }
                float fps = (Time.frameCount - frames) / (Time.realtimeSinceStartup - begin);
                // As the runtime gives it: compare with App= of the VrApi log for the unit.
                Debug.Log($"[QW] END {c.name} | fps {fps:0.0} | gpu median {At(gpu, 0.5f)} p95 {At(gpu, 0.95f)} of {gpu.Count} | steps {(c.simulate ? beach.StepsPerFrame : 0)}");
            }
            Debug.Log("[QW] DONE");
            rig.lockView = false;
            current = Standard;
            Apply(Cases[Standard], false);
        }

        static float At(List<float> values, float quantile)
        {
            if (values.Count == 0) return float.NaN;
            values.Sort();
            return values[Mathf.Min(values.Count - 1, (int)(quantile * values.Count))];
        }

        static bool Extra(string key)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            return intent.Call<bool>("getBooleanExtra", key, false);
#else
            return false;
#endif
        }

        void OnDestroy() => next?.Dispose();
    }
}
