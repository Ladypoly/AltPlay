using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace QuestWater
{
    /// <summary>Shallow-water solver on a square grid. One step is a momentum and a continuity pass.</summary>
    public sealed class WaterSim : IDisposable
    {
        public const float Domain = 72f;
        const float DeepestWater = 2.6f;
        const int MaxRocks = 16;

        public readonly int size;
        public double Time { get; private set; }
        /// <summary>Longest stable step for this grid: the Courant limit Swash's solver is built around.</summary>
        public float MaxStep => 0.66f * (Domain / size) / (Mathf.Sqrt(9.81f * DeepestWater) + 1.6f);
        public float Gain => Mathf.Clamp01((float)Time / 4f);
        public RenderTexture Surface { get; }
        public RenderTexture Sand { get; }
        public RenderTexture Foam => foam[0];

        readonly ComputeShader shader;
        readonly Swell swell;
        readonly RenderTexture[] state = new RenderTexture[2], foam = new RenderTexture[2];
        readonly RenderTexture bed;
        readonly int momentum, continuity, surface, groups;

        static readonly int S0 = Shader.PropertyToID("_S0"), S1 = Shader.PropertyToID("_S1"), Bed = Shader.PropertyToID("_Bed"),
            Foam0 = Shader.PropertyToID("_Foam0"), Foam1 = Shader.PropertyToID("_Foam1"), SurfOut = Shader.PropertyToID("_SurfOut"),
            Dt = Shader.PropertyToID("_Dt"), FrameDt = Shader.PropertyToID("_FrameDt");

        public WaterSim(ComputeShader shader, Swell swell, int size, Vector4[] rocks)
        {
            this.shader = shader;
            this.swell = swell;
            this.size = size;
            groups = Mathf.CeilToInt(size / 8f);
            for (int i = 0; i < 2; i++)
            {
                state[i] = Make("state", GraphicsFormat.R32G32B32A32_SFloat);
                foam[i] = Make("foam", GraphicsFormat.R16G16B16A16_SFloat);
            }
            Surface = Make("surface", GraphicsFormat.R16G16B16A16_SFloat);
            Sand = Make("sand", GraphicsFormat.R16G16B16A16_SFloat);
            bed = Make("bed", GraphicsFormat.R32G32_SFloat);

            momentum = shader.FindKernel("Momentum");
            continuity = shader.FindKernel("Continuity");
            surface = shader.FindKernel("Surface");
            Bind();

            var padded = new Vector4[MaxRocks];
            int count = Mathf.Min(rocks.Length, MaxRocks);
            Array.Copy(rocks, padded, count);
            int init = shader.FindKernel("InitBed");
            shader.SetVectorArray("_Rocks", padded);
            shader.SetInt("_RockCount", count);
            shader.SetTexture(init, "_BedOut", bed);
            shader.SetTexture(init, "_SandOut", Sand);
            shader.Dispatch(init, groups, groups, 1);

            init = shader.FindKernel("InitState");
            shader.SetTexture(init, Bed, bed);
            shader.SetTexture(init, S1, state[0]);
            shader.SetTexture(init, Foam1, foam[0]);
            shader.Dispatch(init, groups, groups, 1);
        }

        void Bind()
        {
            shader.SetInt("_N", size);
            shader.SetFloat("_Dx", Domain / size);
            shader.SetFloat("_Domain", Domain);
        }

        RenderTexture Make(string name, GraphicsFormat format)
        {
            var t = new RenderTexture(size, size, 0, format) { name = $"QuestWater.{name}", enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!t.Create()) throw new InvalidOperationException($"QuestWater: cannot create {format} {size}x{size}");
            return t;
        }

        public void Step(int steps, float dt)
        {
            Bind();
            shader.SetFloat(Dt, dt);
            for (int i = 0; i < steps; i++)
            {
                Time += dt;
                // The swell rises over the first seconds instead of hitting still water.
                swell.Apply(shader, Time, Gain);
                Run(momentum);
                Run(continuity);
            }
        }

        void Run(int kernel)
        {
            shader.SetTexture(kernel, S0, state[0]);
            shader.SetTexture(kernel, S1, state[1]);
            shader.Dispatch(kernel, groups, groups, 1);
            (state[0], state[1]) = (state[1], state[0]);
        }

        /// <summary>Foam and the textures the beach shader reads. Once per drawn frame.</summary>
        public void Compose(float dt)
        {
            Bind();
            shader.SetFloat(FrameDt, dt);
            shader.SetTexture(surface, S0, state[0]);
            shader.SetTexture(surface, Bed, bed);
            shader.SetTexture(surface, Foam0, foam[0]);
            shader.SetTexture(surface, Foam1, foam[1]);
            shader.SetTexture(surface, SurfOut, Surface);
            shader.Dispatch(surface, groups, groups, 1);
            (foam[0], foam[1]) = (foam[1], foam[0]);
        }

        /// <summary>Copies for walking and tests. These wait for the GPU: not for every frame.</summary>
        public Color[] ReadState() => Read(state[0]);
        public Color[] ReadSand() => Read(Sand);
        public Color[] ReadFoam() => Read(foam[0]);

        static Color[] Read(Texture t)
        {
            var request = AsyncGPUReadback.Request(t, 0, TextureFormat.RGBAFloat);
            request.WaitForCompletion();
            if (request.hasError) throw new InvalidOperationException($"QuestWater: cannot read {t.name}");
            return request.GetData<Color>().ToArray();
        }

        public void Dispose()
        {
            foreach (var t in new[] { state[0], state[1], foam[0], foam[1], Surface, Sand, bed })
            {
                if (t == null) continue;
                t.Release();
                if (UnityEngine.Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }
    }
}
