using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: InternalsVisibleTo("QuestWater.Editor")]

namespace QuestWater
{
    /// <summary>The beach: runs the solver and draws it. Its parts can be switched off one by one to see what each costs.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class QuestBeach : MonoBehaviour
    {
        public ComputeShader solver;
        public Material beachMaterial, rockMaterial;
        [Tooltip("Cells along one side of the 72 m square.")] public int grid = 512;

        /// <summary>One frame's worth of steps every frame, whatever the clock says. For measuring.</summary>
        [System.NonSerialized] public bool fixedRate;
        [System.NonSerialized] public bool simulate = true;

        public WaterSim Sim { get; private set; }
        public bool WarmedUp => Sim != null && Sim.Time >= WarmUp;
        public int StepsPerFrame => Mathf.CeilToInt(Frame / Sim.MaxStep - 0.001f);
        public bool Visible { get => visuals.activeSelf; set => visuals.SetActive(value); }

        const float WarmUp = 16f;
        const float Frame = 1f / 72f;

        readonly Swell swell = new();
        GameObject visuals;
        Material farMaterial;
        Color[] sand;
        float owed;

        // Centre and radius. The solver sees them as raised ground.
        internal static readonly Vector4[] Rocks =
        {
            new(2.6f, -0.35f, -6.4f, 1.25f), new(4.6f, -0.45f, -7.5f, 0.95f), new(0.2f, -0.75f, -8.8f, 1.0f), new(7.4f, -0.2f, -4.6f, 1.0f),
            new(9.6f, -0.35f, -6.2f, 1.3f), new(-9.2f, -0.3f, -4.9f, 1.1f), new(-2.6f, -1.0f, -11.8f, 1.35f), new(-11.4f, -0.5f, -6.6f, 0.9f),
        };

        void Awake()
        {
            if (!SystemInfo.supportsComputeShaders) { Debug.LogError("QuestWater: no compute shaders on this device"); enabled = false; return; }
            SetGrid(grid);
            BuildVisuals();
            Publish();
        }

        public void SetGrid(int size)
        {
            if (Sim != null && Sim.size == size) return;
            Sim?.Dispose();
            grid = size;
            Sim = new WaterSim(solver, swell, size, Rocks);
            sand = Sim.ReadSand();
            owed = 0;
        }

        void Update()
        {
            int perFrame = StepsPerFrame;
            float dt = Frame / perFrame;
            if (!WarmedUp) Advance(perFrame * 8, dt); // Let the first waves come in: eight times as fast, still in stable steps.
            else if (!simulate) return;
            else if (fixedRate) Advance(perFrame, dt);
            else
            {
                owed = Mathf.Min(owed + Time.unscaledDeltaTime, 3 * Frame);
                int steps = Mathf.FloorToInt(owed / dt + 0.02f);
                owed -= steps * dt;
                if (steps > 0) Advance(steps, dt);
            }
            Publish();
        }

        void Advance(int steps, float dt)
        {
            Sim.Step(steps, dt);
            Sim.Compose(steps * dt);
        }

        void Publish()
        {
            swell.ApplyGlobal(Sim.Time, Sim.Gain);
            Shader.SetGlobalTexture("_QWSurf", Sim.Surface);
            Shader.SetGlobalTexture("_QWFoam", Sim.Foam);
            Shader.SetGlobalTexture("_QWSand", Sim.Sand);
            Shader.SetGlobalFloat("_QWDomain", WaterSim.Domain);
            Shader.SetGlobalFloat("_QWTime", (float)(Sim.Time % 1000));
        }

        public float GroundAt(float x, float z)
        {
            float u = (x / WaterSim.Domain + 0.5f) * grid - 0.5f, v = (z / WaterSim.Domain + 0.5f) * grid - 0.5f;
            int i = Mathf.Clamp((int)u, 0, grid - 2), j = Mathf.Clamp((int)v, 0, grid - 2);
            float a = Mathf.Lerp(sand[j * grid + i].r, sand[j * grid + i + 1].r, u - i);
            float b = Mathf.Lerp(sand[(j + 1) * grid + i].r, sand[(j + 1) * grid + i + 1].r, u - i);
            return Mathf.Lerp(a, b, v - j);
        }

        void BuildVisuals()
        {
            visuals = new GameObject("Visuals");
            visuals.transform.SetParent(transform, false);
            // 16 patches, so the ones behind the visitor are culled.
            const int patches = 4, quads = 64;
            float side = WaterSim.Domain / patches;
            for (int z = 0; z < patches; z++)
                for (int x = 0; x < patches; x++)
                    Draw($"Beach {x} {z}", BeachMeshes.Patch(new Vector2(x - patches / 2, z - patches / 2) * side, side, quads), beachMaterial);
            farMaterial = new Material(beachMaterial) { name = "Far sea" };
            farMaterial.EnableKeyword("FAR_SEA");
            Draw("Far sea", BeachMeshes.FarSea(WaterSim.Domain / 2, 64, 36, 2500), farMaterial);
            for (int i = 0; i < Rocks.Length; i++)
            {
                var rock = Draw($"Rock {i}", BeachMeshes.Rock(i), rockMaterial);
                rock.SetLocalPositionAndRotation(Rocks[i], Quaternion.Euler(0, i * 77, 0));
                rock.localScale = Vector3.one * Rocks[i].w;
            }
        }

        Transform Draw(string name, Mesh mesh, Material material)
        {
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(visuals.transform, false);
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return o.transform;
        }

        void OnDestroy()
        {
            Sim?.Dispose();
            if (farMaterial) Destroy(farMaterial);
        }
    }
}
