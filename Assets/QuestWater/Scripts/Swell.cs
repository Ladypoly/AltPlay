using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QuestWater
{
    /// <summary>
    /// A long groundswell plus eleven components of a weaker, crossing swell.
    /// Ported from Swash (https://github.com/Zicore/swash, MIT, see LICENSE-Swash.txt): ocean/longwaves.ts.
    /// </summary>
    public sealed class Swell
    {
        public const int Count = 12;
        const double G = 9.81, ShelfDepth = 2.2, Limit = Math.PI / 4, SideBlend = 0.05;

        public double height = 0.42, period = 7.7, direction = Math.PI / 2 - 0.16;
        const double Spreading = 25, Peakedness = 7, Regular = 0.9, Crossing = Math.PI / 4, YoungPeak = 1.15;

        struct Component { public double kx, kz, omega, phase, amp, speed, dx, dz; }
        readonly Component[] components = new Component[Count];
        internal readonly Vector4[] wave = new Vector4[Count], amplitude = new Vector4[Count];

        public Swell() => Build();

        public void Build()
        {
            int young = Count - 1;
            const double normal = Math.PI / 2;
            double side = Clamp((direction - normal) / SideBlend, -1, 1);
            double core = normal + Clamp(direction + side * (1 - Regular) * Crossing - normal, -Limit, Limit);
            double mean = normal + Clamp(direction - side * Regular * Crossing - normal, -Limit, Limit);
            int step = (int)Math.Round(young * 0.61803398875);
            var own = EqualEnergyFrequencies(Peakedness, young);
            var off = own.Select((f, j) => SpreadQuantile(Spreading * (f <= 1 ? Math.Pow(f, 5) : Math.Pow(f, -2.5)), ((j * step) % young + 0.5) / young)).ToArray();
            double m = mean - normal;
            double narrow = Clamp(Math.Min((Limit - m) / Math.Max(off.Max(), 1e-9), (Limit + m) / Math.Max(off.Max(v => -v), 1e-9)), 0, 1);
            for (int i = 0; i < Count; i++)
            {
                double f = i == 0 ? 1 : own[i - 1] * YoungPeak;
                double dir = i == 0 ? core : mean + narrow * off[i - 1];
                double omega = 2 * Math.PI * f / period, k = Wavenumber(omega, ShelfDepth);
                double share = i == 0 ? Regular : (1 - Regular) / young;
                components[i] = new Component
                {
                    kx = k * Math.Cos(dir), kz = k * Math.Sin(dir), omega = omega, phase = 2 * Math.PI * ((i * 0.5698402909 + 0.17) % 1),
                    amp = height / 4 * Math.Sqrt(2 * share), speed = omega / (k * ShelfDepth), dx = Math.Cos(dir), dz = Math.Sin(dir),
                };
            }
        }

        static readonly int WaveId = Shader.PropertyToID("_SwellWave"), AmpId = Shader.PropertyToID("_SwellAmp"), HeadingId = Shader.PropertyToID("_SwellHeading");

        /// <summary>Phases are formed in double precision here, so crests stay in place for hours.</summary>
        internal void Pack(double time, float gain)
        {
            for (int i = 0; i < Count; i++)
            {
                var c = components[i];
                double phase = c.phase - c.omega * time;
                phase -= 2 * Math.PI * Math.Floor(phase / (2 * Math.PI) + 0.5);
                wave[i] = new Vector4((float)c.kx, (float)c.kz, (float)c.omega, (float)phase);
                amplitude[i] = new Vector4((float)c.amp * gain, (float)c.speed, (float)c.dx, (float)c.dz);
            }
        }

        internal Vector4 Heading => new((float)Math.Cos(direction), (float)Math.Sin(direction));

        public void Apply(ComputeShader shader, double time, float gain)
        {
            Pack(time, gain);
            shader.SetVectorArray(WaveId, wave);
            shader.SetVectorArray(AmpId, amplitude);
            shader.SetVector(HeadingId, Heading);
        }

        public void ApplyGlobal(double time, float gain)
        {
            Pack(time, gain);
            Shader.SetGlobalVectorArray(WaveId, wave);
            Shader.SetGlobalVectorArray(AmpId, amplitude);
            Shader.SetGlobalVector(HeadingId, Heading);
        }

        static double Clamp(double v, double lo, double hi) => Math.Min(hi, Math.Max(lo, v));

        static double Wavenumber(double omega, double depth)
        {
            double deep = omega * omega / G, k = deep / Math.Sqrt(Math.Tanh(Math.Max(deep * depth, 1e-6)));
            for (int i = 0; i < 6; i++)
            {
                double t = Math.Tanh(k * depth);
                k -= (G * k * t - omega * omega) / (G * (t + k * depth * (1 - t * t)));
            }
            return k;
        }

        static double Jonswap(double f, double gamma)
        {
            double sigma = f <= 1 ? 0.07 : 0.09;
            return Math.Pow(f, -5) * Math.Exp(-1.25 * Math.Pow(f, -4)) * Math.Pow(gamma, Math.Exp(-(f - 1) * (f - 1) / (2 * sigma * sigma)));
        }

        static double SpreadQuantile(double s, double u)
        {
            const int n = 720;
            double Density(int i) => Math.Pow(Math.Max(Math.Cos((-Math.PI + 2 * Math.PI * i / n) / 2), 0), 2 * s);
            var cdf = new double[n + 1];
            for (int i = 1; i <= n; i++) cdf[i] = cdf[i - 1] + 0.5 * (Density(i - 1) + Density(i));
            double target = u * cdf[n];
            int at = 1;
            while (at < n && cdf[at] < target) at++;
            return -Math.PI + 2 * Math.PI / n * (at - 1 + (target - cdf[at - 1]) / Math.Max(cdf[at] - cdf[at - 1], 1e-300));
        }

        static double[] EqualEnergyFrequencies(double gamma, int count)
        {
            const int n = 400;
            const double lo = 0.85, hi = 1.25, step = (hi - lo) / n;
            var cdf = new double[n + 1];
            for (int i = 1; i <= n; i++) cdf[i] = cdf[i - 1] + 0.5 * (Jonswap(lo + (i - 1) * step, gamma) + Jonswap(lo + i * step, gamma)) * step;
            var result = new List<double>();
            int at = 1;
            for (int j = 0; j < count; j++)
            {
                double target = (j + 0.5) / count * cdf[n];
                while (at < n && cdf[at] < target) at++;
                result.Add(lo + step * (at - 1 + (target - cdf[at - 1]) / Math.Max(cdf[at] - cdf[at - 1], 1e-300)));
            }
            return result.ToArray();
        }
    }
}
