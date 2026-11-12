using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Fractal Brownian Motion (FBM) — 分形噪声叠加器。
    ///
    /// 包裹任意 INoise2D，叠加多个 octave：
    ///
    ///   result = Σ amplitude[i] × noise.Sample(x × frequency[i], y × frequency[i])
    ///
    ///   其中:
    ///     frequency[i] = baseFrequency × lacunarity^i
    ///     amplitude[i] = baseAmplitude × persistence^i
    ///
    /// 参数说明:
    ///   - Octaves:    叠加层数（1-8 典型值）
    ///   - Lacunarity: 频率倍增因子（> 1，典型 2.0）
    ///                  越大 → 细节越密集
    ///   - Persistence: 振幅衰减因子（0-1，典型 0.5）
    ///                  越小 → 细节越微弱
    ///   - Gain:        全局增益（归一化因子）
    ///
    /// 地形塑造建议:
    ///   - 起伏丘陵:  octaves=3, lacunarity=2.0, persistence=0.5
    ///   - 粗糙山地:  octaves=6, lacunarity=2.5, persistence=0.6
    ///   - 细节丰富:  octaves=8, lacunarity=2.0, persistence=0.5
    /// </summary>
    [Serializable]
    public struct FBMModifier : INoise2D
    {
        // ───────────────────────────────
        //  参数
        // ───────────────────────────────

        public INoise2D Source;
        public int Octaves;
        public float Lacunarity;
        public float Persistence;
        public float BaseFrequency;
        public float BaseAmplitude;
        public float Gain;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public FBMModifier(INoise2D source, int octaves = 4,
            float lacunarity = 2.0f, float persistence = 0.5f,
            float baseFrequency = 1.0f, float baseAmplitude = 1.0f)
        {
            Source         = source;
            Octaves        = octaves;
            Lacunarity     = lacunarity;
            Persistence    = persistence;
            BaseFrequency  = baseFrequency;
            BaseAmplitude  = baseAmplitude;
            Gain           = ComputeGain(octaves, persistence);
        }

        // ═══════════════════════════════════════
        //  INoise2D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y)
        {
            float sum       = 0f;
            float freq      = BaseFrequency;
            float amp       = BaseAmplitude;
            float maxSum    = 0f;

            for (int i = 0; i < Octaves; i++)
            {
                sum    += Source.Sample(x * freq, y * freq) * amp;
                maxSum += amp;
                freq   *= Lacunarity;
                amp    *= Persistence;
            }

            // 用 Gain 归一化到约 [-1, 1]
            return sum * Gain;
        }

        public readonly float Sample01(float x, float y)
        {
            return Sample(x, y) * 0.5f + 0.5f;
        }

        // ═══════════════════════════════════════
        //  内部
        // ═══════════════════════════════════════

        static float ComputeGain(int octaves, float persistence)
        {
            // gain = 1 / Σ(persistence^i)
            float sum = 0f;
            float amp = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp;
                amp *= persistence;
            }
            return sum > 0f ? 1f / sum : 1f;
        }

        // ═══════════════════════════════════════
        //  工厂
        // ═══════════════════════════════════════

        public static FBMModifier Create(INoise2D source, int octaves,
            float lacunarity = 2f, float persistence = 0.5f)
        {
            return new FBMModifier(source, octaves, lacunarity, persistence);
        }

        public static FBMModifier CreateTerrain(int seed, int octaves = 4)
        {
            var perlin = new PerlinNoise2D(seed);
            return new FBMModifier(perlin, octaves, 2.0f, 0.5f);
        }

        public override readonly string ToString()
            => $"FBM(src={Source}, octaves={Octaves}, lac={Lacunarity}, per={Persistence})";
    }
}
