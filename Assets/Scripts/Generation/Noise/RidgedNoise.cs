using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Ridged Multifractal 噪声。
    ///
    /// 对每层 octave 取绝对值并反转: 1 - |noise|。
    /// 产生锐利的山脊线，而非 Perlin 的圆润起伏。
    ///
    /// 公式:
    ///   result = Σ weight[i] × (1 - |noise(x × freq[i], y × freq[i])|)
    ///
    ///   其中 weight 受上层的值影响（层间反馈）:
    ///     signal = 1 - |noise|
    ///     signal *= signal  (sharpen)
    ///     weight  = signal × clamp(prevWeight, 0, 1)
    ///
    /// 适合: 山脉脊线、峡谷、石笋/钟乳石
    ///
    /// 参数建议:
    ///   - 山脉: octaves=4, lacunarity=2.0, power=1.5
    ///   - 峡谷: octaves=3, lacunarity=3.0, power=2.0
    ///
    /// 参考: F. Kenton Musgrave "Texturing and Modeling: A Procedural Approach"
    /// </summary>
    [Serializable]
    public struct RidgedNoise : INoise2D
    {
        public INoise2D Source;
        public int Octaves;
        public float Lacunarity;
        public float Power;       // sharpening exponent
        public float BaseFrequency;
        public float Gain;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public RidgedNoise(INoise2D source, int octaves = 4,
            float lacunarity = 2.0f, float power = 1.5f,
            float baseFrequency = 1.0f)
        {
            Source         = source;
            Octaves        = octaves;
            Lacunarity     = lacunarity;
            Power          = power;
            BaseFrequency  = baseFrequency;
            Gain           = ComputeGain(octaves);
        }

        // ═══════════════════════════════════════
        //  INoise2D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y)
        {
            float sum    = 0f;
            float freq   = BaseFrequency;
            float weight = 1f;
            float maxSum = 0f;

            for (int i = 0; i < Octaves; i++)
            {
                float signal = Source.Sample(x * freq, y * freq);

                // Ridge: 取绝对值后反转
                signal = 1f - Math.Abs(signal);

                // Sharpen
                signal = PowPositive(signal, Power);

                // 权重反馈：上层的强信号削弱下层
                signal *= weight;

                sum    += signal;
                maxSum += 1f;

                // 更新权重：当前 signal 越低，下层权重越高（强调山谷细节）
                weight = signal;
                freq  *= Lacunarity;
            }

            // 归一化: 映射到 [-1, 1] (ridging 产生 [0, 1] 范围，转为 [-1, 1])
            float normalized = maxSum > 0f ? sum / maxSum : 0f;
            return normalized * 2f - 1f;
        }

        public readonly float Sample01(float x, float y)
        {
            // Ridged 已经是 [0, 1] 占主导，但归一化后变为 [-1, 1]
            return Sample(x, y) * 0.5f + 0.5f;
        }

        // ═══════════════════════════════════════
        //  内部
        // ═══════════════════════════════════════

        static float PowPositive(float v, float p)
        {
            if (v <= 0f) return 0f;
            return MathF.Pow(v, p);
        }

        static float ComputeGain(int octaves)
        {
            float sum = 0f;
            float w = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += w;
                w *= 0.5f;
            }
            return sum > 0f ? 1f / sum : 1f;
        }

        // ═══════════════════════════════════════
        //  工厂
        // ═══════════════════════════════════════

        public static RidgedNoise Create(INoise2D source, int octaves = 4,
            float lacunarity = 2f, float power = 1.5f)
        {
            return new RidgedNoise(source, octaves, lacunarity, power);
        }

        public static RidgedNoise CreateMountains(int seed, int octaves = 5)
        {
            var perlin = new PerlinNoise2D(seed, 1.0f);
            return new RidgedNoise(perlin, octaves, 2.0f, 1.5f);
        }

        public override readonly string ToString()
            => $"Ridged(src={Source}, oct={Octaves}, lac={Lacunarity}, pow={Power})";
    }
}
