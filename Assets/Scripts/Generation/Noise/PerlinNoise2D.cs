using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// 确定性 2D Perlin 噪声。
    ///
    /// 自实现，不依赖 Unity Mathf.PerlinNoise。
    ///
    /// 算法：
    ///   - Hash 函数从 seed + 整数格点坐标派生梯度方向（无排列表，零分配构造）
    ///   - 经典 Perlin 梯度点积 + fade 曲线 (6t⁵ - 15t⁴ + 10t³)
    ///   - 支持 tiling（周期性边界）
    ///
    /// 性能：
    ///   - 每次采样：4 次 hash + 4 次 grad + 3 次 lerp + 2 次 fade = ~50 ops
    ///   - 零内存分配（struct）
    ///   - Burst 兼容（纯数学运算）
    /// </summary>
    [Serializable]
    public struct PerlinNoise2D : INoise2D
    {
        // ───────────────────────────────
        //  参数
        // ───────────────────────────────

        public int Seed;
        public float Frequency;
        public bool Tiling;
        public int TileSizeX;
        public int TileSizeY;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public PerlinNoise2D(int seed, float frequency = 1.0f)
        {
            Seed      = seed;
            Frequency = frequency;
            Tiling    = false;
            TileSizeX = 0;
            TileSizeY = 0;
        }

        public PerlinNoise2D(int seed, float frequency, int tileSizeX, int tileSizeY)
        {
            Seed      = seed;
            Frequency = frequency;
            Tiling    = true;
            TileSizeX = tileSizeX;
            TileSizeY = tileSizeY;
        }

        // ═══════════════════════════════════════
        //  INoise2D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y)
        {
            x *= Frequency;
            y *= Frequency;

            // ── 整数格点 ──
            int xi = x >= 0f ? (int)x : (int)x - 1;
            int yi = y >= 0f ? (int)y : (int)y - 1;

            // ── 小数部分 ──
            float xf = x - xi;
            float yf = y - yi;

            // ── 格点索引（可选 tiling） ──
            int ax = xi;
            int ay = yi;
            int bx = ax + 1;
            int by = ay + 1;

            if (Tiling)
            {
                ax &= TileSizeX - 1;
                ay &= TileSizeY - 1;
                bx &= TileSizeX - 1;
                by &= TileSizeY - 1;
            }

            // ── Hash 四个角的梯度和 ──
            float n00 = Grad(Hash(ax, ay, Seed), xf, yf);
            float n10 = Grad(Hash(bx, ay, Seed), xf - 1f, yf);
            float n01 = Grad(Hash(ax, by, Seed), xf, yf - 1f);
            float n11 = Grad(Hash(bx, by, Seed), xf - 1f, yf - 1f);

            // ── Fade ──
            float u = Fade(xf);
            float v = Fade(yf);

            // ── 双线性插值 ──
            float nx0 = n00 + u * (n10 - n00);
            float nx1 = n01 + u * (n11 - n01);
            return nx0 + v * (nx1 - nx0);
        }

        public readonly float Sample01(float x, float y)
        {
            return Sample(x, y) * 0.5f + 0.5f;
        }

        // ═══════════════════════════════════════
        //  内部算法
        // ═══════════════════════════════════════

        /// <summary>Perlin fade 曲线: 6t⁵ - 15t⁴ + 10t³。</summary>
        static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>
        /// 确定性 hash 函数。
        /// 输入整数格点 + seed，输出伪随机整数用于选择梯度方向。
        /// </summary>
        static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h ^= x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>
        /// 梯度点积。
        /// 用 hash 的低 3 位选择 8 个方向之一，与 (dx, dy) 点积。
        /// </summary>
        static float Grad(int hash, float dx, float dy)
        {
            int h = hash & 7;
            // 8 个梯度方向：(1,1), (-1,1), (1,-1), (-1,-1), (1,0), (-1,0), (0,1), (0,-1)
            float u = (h < 4) ? dx : dy;
            float v = (h < 4) ? dy : dx;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        // ═══════════════════════════════════════
        //  工厂
        // ═══════════════════════════════════════

        public static PerlinNoise2D FromSeed(int seed, float frequency = 1f)
            => new PerlinNoise2D(seed, frequency);

        public override readonly string ToString()
            => $"Perlin2D(seed={Seed}, freq={Frequency})";
    }
}
