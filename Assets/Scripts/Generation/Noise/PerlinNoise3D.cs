using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// 确定性 3D Perlin 噪声。
    ///
    /// 用于 3D 洞穴密度、体积雾、3D 域扭曲位移源。
    ///
    /// 与 2D 版本相同的 hash + fade 架构，扩展到三个维度。
    /// 3D 梯度: 12 个指向立方体棱中点的向量。
    /// </summary>
    [Serializable]
    public struct PerlinNoise3D : INoise3D
    {
        public int Seed;
        public float Frequency;
        public bool Tiling;
        public int TileSizeX;
        public int TileSizeY;
        public int TileSizeZ;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public PerlinNoise3D(int seed, float frequency = 1.0f)
        {
            Seed      = seed;
            Frequency = frequency;
            Tiling    = false;
            TileSizeX = 0;
            TileSizeY = 0;
            TileSizeZ = 0;
        }

        public PerlinNoise3D(int seed, float frequency,
            int tileX, int tileY, int tileZ)
        {
            Seed      = seed;
            Frequency = frequency;
            Tiling    = true;
            TileSizeX = tileX;
            TileSizeY = tileY;
            TileSizeZ = tileZ;
        }

        // ═══════════════════════════════════════
        //  INoise3D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y, float z)
        {
            x *= Frequency;
            y *= Frequency;
            z *= Frequency;

            int xi = x >= 0f ? (int)x : (int)x - 1;
            int yi = y >= 0f ? (int)y : (int)y - 1;
            int zi = z >= 0f ? (int)z : (int)z - 1;

            float xf = x - xi;
            float yf = y - yi;
            float zf = z - zi;

            int ax = xi, ay = yi, az = zi;
            int bx = ax + 1, by = ay + 1, bz = az + 1;

            if (Tiling)
            {
                ax &= TileSizeX - 1; ay &= TileSizeY - 1; az &= TileSizeZ - 1;
                bx &= TileSizeX - 1; by &= TileSizeY - 1; bz &= TileSizeZ - 1;
            }

            // 8 个顶点的梯度点积
            float n000 = Grad(Hash(ax, ay, az, Seed), xf, yf, zf);
            float n100 = Grad(Hash(bx, ay, az, Seed), xf - 1f, yf, zf);
            float n010 = Grad(Hash(ax, by, az, Seed), xf, yf - 1f, zf);
            float n110 = Grad(Hash(bx, by, az, Seed), xf - 1f, yf - 1f, zf);
            float n001 = Grad(Hash(ax, ay, bz, Seed), xf, yf, zf - 1f);
            float n101 = Grad(Hash(bx, ay, bz, Seed), xf - 1f, yf, zf - 1f);
            float n011 = Grad(Hash(ax, by, bz, Seed), xf, yf - 1f, zf - 1f);
            float n111 = Grad(Hash(bx, by, bz, Seed), xf - 1f, yf - 1f, zf - 1f);

            float u = Fade(xf);
            float v = Fade(yf);
            float w = Fade(zf);

            // 三线性插值
            return Lerp(
                Lerp(
                    Lerp(n000, n100, u),
                    Lerp(n010, n110, u), v),
                Lerp(
                    Lerp(n001, n101, u),
                    Lerp(n011, n111, u), v),
                w);
        }

        public readonly float Sample01(float x, float y, float z)
        {
            return Sample(x, y, z) * 0.5f + 0.5f;
        }

        // ═══════════════════════════════════════
        //  内部
        // ═══════════════════════════════════════

        static float Fade(float t)
            => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Lerp(float a, float b, float t) => a + t * (b - a);

        static int Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                int h = seed;
                h ^= x * 374761393 + y * 668265263 + z * 136639579;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>3D 梯度：12 个指向立方体棱中点的方向。</summary>
        static float Grad(int hash, float dx, float dy, float dz)
        {
            int h = hash & 15; // 0-15, 只取前 12 个有效
            // 取 12 个梯度: (x, y, 0) × 4 + (x, 0, z) × 4 + (0, y, z) × 4
            float u = h < 8 ? dx : dy;
            float v = h < 4 ? dy : (h < 12 ? dz : dx); // 简化版: 用位运算选两个轴
            float w = h < 8 ? (h < 4 ? dz : dx) : dz;

            // 符号
            if ((h & 1) == 1) u = -u;
            if ((h & 2) == 2) v = -v;
            if ((h & 4) == 4) w = -w;

            return u + v + w;
        }

        public override readonly string ToString()
            => $"Perlin3D(seed={Seed}, freq={Frequency})";
    }
}
