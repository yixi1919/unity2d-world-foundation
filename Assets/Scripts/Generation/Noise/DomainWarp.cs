using System;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Domain Warping — 域扭曲。
    ///
    /// 在采样主噪声之前，用独立的扭曲噪声位移采样坐标。
    ///
    ///   warpedX = x + warpNoiseX.Sample(x, y) * strength
    ///   warpedY = y + warpNoiseY.Sample(x + offset, y + offset) * strength
    ///   result  = mainNoise.Sample(warpedX, warpedY)
    ///
    /// 效果:
    ///   - 将平滑的 Perlin 扭曲为有机形态
    ///   - 小 strength → 轻微变形（自然的 biome 边界）
    ///   - 大 strength → 剧烈扭曲（蜿蜒的洞穴隧道）
    ///
    /// 典型用途:
    ///   - 生物群系边界扭曲 (strength ~10-30)
    ///   - 蜿蜒洞穴系统 (strength ~30-80)
    ///   - 熔岩管道 (2D warp + 3D perlin)
    ///
    /// 注意:
    ///   - warpNoiseX 和 warpNoiseY 使用不同 seed/offset 以确保各向异性扭曲
    ///   - 保持 warp 噪声频率低于主噪声，避免 self-intersection
    /// </summary>
    [Serializable]
    public struct DomainWarp : INoise2D
    {
        // ───────────────────────────────
        //  参数
        // ───────────────────────────────

        public INoise2D MainNoise;
        public INoise2D WarpNoiseX;
        public INoise2D WarpNoiseY;
        public float WarpStrength;
        public float WarpFrequency;    // 扭曲噪声频率（通常低于主频率）

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public DomainWarp(INoise2D mainNoise,
            INoise2D warpNoiseX, INoise2D warpNoiseY,
            float warpStrength = 10f, float warpFrequency = 0.1f)
        {
            MainNoise     = mainNoise;
            WarpNoiseX    = warpNoiseX;
            WarpNoiseY    = warpNoiseY;
            WarpStrength  = warpStrength;
            WarpFrequency = warpFrequency;
        }

        // ═══════════════════════════════════════
        //  INoise2D
        // ═══════════════════════════════════════

        public readonly float Sample(float x, float y)
        {
            // 先计算扭曲位移
            float dx = WarpNoiseX.Sample(x * WarpFrequency, y * WarpFrequency)
                       * WarpStrength;
            float dy = WarpNoiseY.Sample((x + 1000f) * WarpFrequency,
                                          (y + 1000f) * WarpFrequency)
                       * WarpStrength;

            // 在扭曲后的坐标上采样主噪声
            return MainNoise.Sample(x + dx, y + dy);
        }

        public readonly float Sample01(float x, float y)
        {
            return Sample(x, y) * 0.5f + 0.5f;
        }

        // ═══════════════════════════════════════
        //  工厂
        // ═══════════════════════════════════════

        /// <summary>
        /// 创建标准域扭曲：1 个主 Perlin + 2 个 warp Perlin。
        /// warp 噪声种子偏移以避免各向同性扭曲。
        /// </summary>
        public static DomainWarp Create(int seed,
            float mainFrequency = 0.05f,
            float warpStrength = 15f,
            float warpFrequency = 0.1f)
        {
            var main = new PerlinNoise2D(seed, mainFrequency);
            var wx   = new PerlinNoise2D(seed + 111, warpFrequency);
            var wy   = new PerlinNoise2D(seed + 222, warpFrequency);

            // 对 warp 噪声做 FBM 以获得更复杂的扭曲路径
            var fbmWx = new FBMModifier(wx, 2, 2.0f, 0.5f);
            var fbmWy = new FBMModifier(wy, 2, 2.0f, 0.5f);

            return new DomainWarp(main, fbmWx, fbmWy, warpStrength, 1.0f);
        }

        /// <summary>创建洞穴专用的域扭曲（强扭曲 + 高 lacunarity）。</summary>
        public static DomainWarp CreateCave(int seed,
            float mainFrequency = 0.05f,
            float warpStrength = 40f)
        {
            // 洞穴主噪声用 Ridged（产生管状结构）
            var caveBase = new PerlinNoise2D(seed, 1.0f);
            var ridged   = new RidgedNoise(caveBase, 3, 2.5f, 1.2f);
            var main     = new FBMModifier(ridged, 3, 2.0f, 0.6f, mainFrequency);

            // 扭曲源用独立 Perlin
            var wx = new PerlinNoise2D(seed + 1001, 1.0f);
            var wy = new PerlinNoise2D(seed + 2002, 1.0f);
            var fbmWx = new FBMModifier(wx, 2, 2.0f, 0.5f);
            var fbmWy = new FBMModifier(wy, 2, 2.0f, 0.5f);

            return new DomainWarp(main, fbmWx, fbmWy, warpStrength, 1.0f);
        }

        public override readonly string ToString()
            => $"DomainWarp(main={MainNoise}, strength={WarpStrength})";
    }
}
