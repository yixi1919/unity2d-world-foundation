using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Cellular / Worley 噪声。
    ///
    /// 将空间划分为网格单元，每单元有一个随机特征点。
    /// 采样时搜索本地 3×3 邻域的特征点，计算距离。
    ///
    /// 输出模式:
    ///   F1        — 到最近特征点的距离。适合岛屿群、蜂窝空洞。
    ///   F2        — 到第二近特征点的距离。类似 F1 但更平滑。
    ///   F2MinusF1 — F2 - F1。产生网状/静脉结构。适合地下连接通道。
    ///   F1TimesF2 — F1 × F2。产生圆润的斑点。
    ///
    /// 距离度量:
    ///   Euclidean — 标准欧几里得距离。产生圆形细胞。
    ///   Manhattan — 曼哈顿距离。产生菱形细胞。
    ///   Chebyshev  — 切比雪夫距离。产生方形细胞。
    /// </summary>
    [Serializable]
    public struct CellularNoise2D : INoise2D
    {
        public enum OutputMode
        {
            F1,
            F2,
            F2MinusF1,
            F1TimesF2,
        }

        public enum DistanceMode
        {
            Euclidean,
            Manhattan,
            Chebyshev,
        }

        // ───────────────────────────────
        //  参数
        // ───────────────────────────────

        public int Seed;
        public float Frequency;
        public OutputMode Output;
        public DistanceMode Distance;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public CellularNoise2D(int seed, float frequency = 1f,
            OutputMode output = OutputMode.F1,
            DistanceMode distance = DistanceMode.Euclidean)
        {
            Seed      = seed;
            Frequency = frequency;
            Output    = output;
            Distance  = distance;
        }

        // ═══════════════════════════════════════
        //  INoise2D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y)
        {
            x *= Frequency;
            y *= Frequency;

            // 确定样本所在的主网格单元
            int cx = x >= 0f ? (int)x : (int)x - 1;
            int cy = y >= 0f ? (int)y : (int)y - 1;

            float f1 = float.MaxValue;
            float f2 = float.MaxValue;

            // 搜索 3×3 邻域
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx;
                    int gy = cy + dy;

                    // 确定性特征点位置 (在单元内 [0,1) × [0,1))
                    int h = Hash(gx, gy, Seed);
                    float px = gx + ((h & 0xFFFF) / 65536f);
                    float py = gy + (((h >> 16) & 0xFFFF) / 65536f);

                    float d = CalcDistance(x - px, y - py);

                    if (d < f1) { f2 = f1; f1 = d; }
                    else if (d < f2) { f2 = d; }
                }
            }

            return Output switch
            {
                OutputMode.F1        => f1,
                OutputMode.F2        => f2,
                OutputMode.F2MinusF1 => f2 - f1,
                OutputMode.F1TimesF2 => f1 * f2,
                _                    => f1,
            };
        }

        public readonly float Sample01(float x, float y)
        {
            // Cellular 的输出范围取决于距离度量和网格大小
            // 这里用简单的 clamp 映射到 [0, 1]
            float v = Sample(x, y);
            // F1 最大约 √2 ≈ 1.414, F2-F1 最大约 1.0
            float scale = Output == OutputMode.F2MinusF1 ? 1.0f : 0.7071f; // 1/√2
            v /= scale;
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        // ═══════════════════════════════════════
        //  内部
        // ═══════════════════════════════════════

        readonly float CalcDistance(float dx, float dy)
        {
            return Distance switch
            {
                DistanceMode.Manhattan => Math.Abs(dx) + Math.Abs(dy),
                DistanceMode.Chebyshev => Math.Max(Math.Abs(dx), Math.Abs(dy)),
                _                      => MathF.Sqrt(dx * dx + dy * dy), // Euclidean
            };
        }

        static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h ^= x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return h;
            }
        }

        /// <summary>
        /// 创建倒置 Cellular 噪声（用于洞穴空洞）。
        /// 倒置: 1 - F1，使特征点处为 0（空洞中心），远处为 1（岩石）。
        /// </summary>
        public static CellularNoise2D Inverted(int seed, float frequency)
        {
            // 倒置在调用侧处理: value = 1 - noise.Sample(x, y)
            return new CellularNoise2D(seed, frequency, OutputMode.F1);
        }

        public override readonly string ToString()
            => $"Cellular2D(seed={Seed}, freq={Frequency}, {Output}, {Distance})";
    }
}
