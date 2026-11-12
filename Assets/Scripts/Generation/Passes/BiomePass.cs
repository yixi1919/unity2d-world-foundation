using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  BiomeBand — 单条群系映射规则（旧版 noise→biome 模式，保留向后兼容）
    // ═══════════════════════════════════════

    /// <summary>
    /// 噪声值到群系的单条映射规则。
    ///
    /// 仅用于旧版 noise→biome 模式（无 WorldLayout 时）。
    /// 新版 layout-driven 模式下不使用 BiomeBand。
    ///
    /// BiomePass 按 Bands 数组顺序（MinNoise 升序）扫描：
    ///   对噪声值 n，最后一个满足 n ≥ MinNoise 的 band 的 BiomeType 即为该列群系。
    /// </summary>
    [Serializable]
    public struct BiomeBand
    {
        public BiomeType Biome;
        public float MinNoise;
    }

    // ═══════════════════════════════════════
    //  BiomePassConfig
    // ═══════════════════════════════════════

    /// <summary>
    /// BiomePass 的配置 struct。支持两种模式：
    ///
    /// 1. Layout-driven（推荐，Terraria 风格）：
    ///    WorldLayout 定义宏观区域分布，噪声仅用于边界扰动。
    ///    使用 Build(seed, layout) 构建。
    ///
    /// 2. Noise-driven（旧版，纯噪声映射）：
    ///    沿世界 X 轴采样超低频 1D 噪声，通过 Bands 映射为 BiomeType。
    ///    使用 Build(seed) 构建。
    ///
    /// 为什么 Layout-driven 更适合沙盒 progression：
    ///   - 纯噪声产生的 biome 碎片化严重，缺乏"区域感"
    ///   - Layout 保证大块连续区域，适合探索和 progression 设计
    ///   - 噪声仅扰动边界，使过渡自然但不破坏宏观结构
    ///   - 与 Terraria 设计理念一致：左边雪地、中间森林、右边沙漠
    ///
    /// BiomePass 在管线中先于 TerrainPass 执行（Order=5）：
    ///   群系是"气候带"概念 — 先有气候，后有地形。
    ///   TerrainPass 读取每列的群系参数来调整地表高度、粗糙度和 Block 类型。
    /// </summary>
    [Serializable]
    public struct BiomePassConfig
    {
        // ── 噪声参数（两种模式共用） ──

        /// <summary>
        /// 噪声的空间频率。
        /// Layout 模式：扰动噪声频率，建议 0.01-0.04（产生自然波浪边界）。
        /// Band 模式：群系噪声频率，建议 0.0005-0.002（大尺度群系变化）。
        /// </summary>
        public float NoiseFrequency;

        /// <summary>FBM 叠层数。</summary>
        public int Octaves;

        /// <summary>FBM 频率倍增因子。</summary>
        public float Lacunarity;

        /// <summary>FBM 振幅衰减因子。</summary>
        public float Persistence;

        // ── Layout 模式参数 ──

        /// <summary>
        /// 扰动幅度（世界 Block 单位）。
        /// 噪声值 [-1, 1] × PerturbationScale = 边界偏移量。
        /// 0 = 纯直线边界（调试用），20-40 = 自然波浪边界。
        /// 默认 30 blocks。
        /// </summary>
        public float PerturbationScale;

        /// <summary>
        /// 边界混合半径（世界 Block 单位）。
        /// 距离 region 边界在此范围内的列会计算 BlendTo/BlendWeight，
        /// 使 TerrainPass 能在两个群系之间平滑过渡地形参数。
        /// 0 = 硬边界，8-15 = 自然过渡。
        /// 默认 12 blocks。
        /// </summary>
        public int BlendRadius;

        // ── Band 模式参数（旧版兼容） ──

        /// <summary>
        /// 群系映射规则（仅 Band 模式）。必须按 MinNoise 升序排列。
        /// 第一个 Band 应是兜底群系（MinNoise 极低）。
        /// Layout 模式下忽略此字段。
        /// </summary>
        public BiomeBand[] Bands;

        /// <summary>
        /// 群系边界混合半径（噪声空间单位，仅 Band 模式）。
        /// Layout 模式下使用 BlendRadius（Block 单位）替代。
        /// </summary>
        public float BandBlendRadius;

        // ───────────────────────────────
        //  预设
        // ───────────────────────────────

        /// <summary>Layout 模式默认配置（Terraria 风格）。</summary>
        public static BiomePassConfig Default => new BiomePassConfig
        {
            NoiseFrequency    = 0.02f,
            Octaves           = 2,
            Lacunarity        = 2.0f,
            Persistence       = 0.5f,
            PerturbationScale = 30f,
            BlendRadius       = 12,
            // Bands 和 BandBlendRadius 在 Layout 模式下不使用
        };

        /// <summary>
        /// 调试用高频率配置。Layout 模式下频率更高，边界扰动更密集。
        /// 便于在较小区域内观察 biome 变化。
        /// </summary>
        public static BiomePassConfig DebugHighFreq => new BiomePassConfig
        {
            NoiseFrequency    = 0.04f,
            Octaves           = 1,
            Lacunarity        = 2.0f,
            Persistence       = 0.5f,
            PerturbationScale = 30f,
            BlendRadius       = 12,
        };

        /// <summary>旧版 Band 模式默认（纯噪声映射，向后兼容）。</summary>
        public static BiomePassConfig BandDefault => new BiomePassConfig
        {
            NoiseFrequency  = 0.0008f,
            Octaves         = 2,
            Lacunarity      = 2.0f,
            Persistence     = 0.5f,
            BandBlendRadius = 0.04f,
            Bands = new[]
            {
                new BiomeBand { Biome = BiomeType.Forest,     MinNoise = -1.0f },
                new BiomeBand { Biome = BiomeType.Desert,     MinNoise =  0.25f },
                new BiomeBand { Biome = BiomeType.Snow,       MinNoise =  0.55f },
                new BiomeBand { Biome = BiomeType.Corruption, MinNoise =  0.75f },
                new BiomeBand { Biome = BiomeType.Mushroom,   MinNoise =  0.90f },
            },
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 构建 Layout-driven BiomePass（推荐）。
        /// 使用 WorldLayout 确定 Primary 区域，噪声用于边界扰动。
        /// 可选 terrainNoise 用于估计地表高度以进行 surface + underground ecological 评估。
        /// 不传 terrainNoise 时 ecological 评估使用 Y=0。
        /// </summary>
        public readonly BiomePass Build(int seed, WorldLayout layout,
                                        INoise2D terrainNoise = null,
                                        float surfaceBaseY = 0f,
                                        float surfaceHeightScale = 40f)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            var perlin = new PerlinNoise2D(seed, NoiseFrequency);
            INoise2D noise = Octaves > 1
                ? new FBMModifier(perlin, Octaves, Lacunarity, Persistence)
                : perlin;

            return new BiomePass(noise, layout, PerturbationScale, BlendRadius,
                                 terrainNoise, surfaceBaseY, surfaceHeightScale);
        }

        /// <summary>
        /// 构建旧版 Band-driven BiomePass（向后兼容）。
        /// 纯噪声映射，不使用 WorldLayout。
        /// </summary>
        public readonly BiomePass Build(int seed)
        {
            if (Bands == null || Bands.Length == 0)
                throw new InvalidOperationException(
                    "BiomePassConfig.Bands 不能为空。至少需要一个兜底群系。");

            for (int i = 1; i < Bands.Length; i++)
            {
                if (Bands[i].MinNoise <= Bands[i - 1].MinNoise)
                    throw new InvalidOperationException(
                        $"BiomePassConfig.Bands 必须按 MinNoise 升序排列。" +
                        $"Band[{i}].MinNoise={Bands[i].MinNoise} ≤ Band[{i - 1}].MinNoise={Bands[i - 1].MinNoise}");
            }

            var perlin = new PerlinNoise2D(seed, NoiseFrequency);
            INoise2D noise = Octaves > 1
                ? new FBMModifier(perlin, Octaves, Lacunarity, Persistence)
                : perlin;

            return new BiomePass(noise, Bands, BandBlendRadius);
        }
    }

    // ═══════════════════════════════════════
    //  BiomePass
    // ═══════════════════════════════════════

    /// <summary>
    /// 群系生成 Pass — 为每列分配 BiomeType + 混合信息。
    ///
    /// 执行时机：Order=5（先于 TerrainPass，使地形可按群系差异化）。
    ///
    /// 两种模式：
    ///
    /// 1. Layout-driven（推荐）：
    ///    - 查询 WorldLayout 获取当前 worldX 的基础 biome
    ///    - 用噪声扰动 X 坐标使边界产生自然波浪
    ///    - 在 region 边界附近计算 BlendTo/BlendWeight
    ///    - 宏观结构由 Layout 保证，噪声仅修饰细节
    ///
    /// 2. Band-driven（旧版兼容）：
    ///    - 采样超低频噪声 → Bands 映射 → BiomeType
    ///    - 在 band 边界附近计算混合信息
    ///    - 纯噪声驱动，无宏观结构
    ///
    /// Chunk 边界连续性：
    ///   噪声在绝对世界坐标采样。Layout 查询也使用绝对坐标。
    ///   相同 worldX → 相同 biome 和 blend 信息，无论属于哪个 Chunk。
    ///
    /// Deterministic 保障：
    ///   - 噪声 seed 由 WorldSeed 决定
    ///   - Layout 由 WorldSeed 决定（WorldLayoutGenerator）
    ///   - 采样坐标使用绝对 worldX
    /// </summary>
    public readonly struct BiomePass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态（两种模式共用噪声）
        // ───────────────────────────────

        readonly INoise2D noise;

        // Band 模式字段
        readonly BiomeBand[] bands;
        readonly float bandBlendRadius;

        // Layout 模式字段
        readonly WorldLayout layout;
        readonly float perturbationScale;
        readonly int blendRadius;

        // 2D blob evaluation fields
        readonly INoise2D terrainNoise;
        readonly float surfaceBaseY;
        readonly float surfaceHeightScale;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        /// <summary>Layout-driven 构造（推荐）。</summary>
        internal BiomePass(INoise2D perturbationNoise, WorldLayout layout,
                           float perturbationScale, int blendRadius,
                           INoise2D terrainNoise = null,
                           float surfaceBaseY = 0f,
                           float surfaceHeightScale = 40f)
        {
            this.noise             = perturbationNoise
                ?? throw new ArgumentNullException(nameof(perturbationNoise));
            this.layout            = layout
                ?? throw new ArgumentNullException(nameof(layout));
            this.perturbationScale = perturbationScale;
            this.blendRadius       = blendRadius;
            this.bands             = null;
            this.bandBlendRadius   = 0f;
            this.terrainNoise      = terrainNoise;
            this.surfaceBaseY      = surfaceBaseY;
            this.surfaceHeightScale = surfaceHeightScale;
        }

        /// <summary>Band-driven 构造（旧版兼容）。</summary>
        internal BiomePass(INoise2D biomeNoise, BiomeBand[] bands, float blendRadius)
        {
            this.noise             = biomeNoise
                ?? throw new ArgumentNullException(nameof(biomeNoise));
            this.bands             = bands
                ?? throw new ArgumentNullException(nameof(bands));
            this.bandBlendRadius   = blendRadius;
            this.layout            = null;
            this.perturbationScale = 0f;
            this.blendRadius       = 0;
            this.terrainNoise      = null;
            this.surfaceBaseY      = 0f;
            this.surfaceHeightScale = 0f;
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Biome";
        public uint   PassId => GenerationPassSeed.Biome;
        public int    Order  => 5;

        /// <summary>执行群系分配和混合计算。零分配。</summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            // Layout 模式
            if (layout != null)
                return ExecuteLayout(ref ctx);

            // Band 模式（旧版兼容）
            return ExecuteBands(ref ctx);
        }

        // ═══════════════════════════════════════
        //  Layout-driven 执行
        // ═══════════════════════════════════════

        /// <summary>
        /// Layout 模式（Primary/Secondary hierarchy + ecological field evaluation）：
        ///   1. 对每列采样扰动噪声
        ///   2. 计算 effectiveX = worldX + noise * perturbationScale
        ///   3. 查询 primary = layout.GetPrimaryBiomeAt(effectiveX)
        ///   4. 估计地表 Y，查询 surface secondary = layout.EvaluateSecondaryBiome(effectiveX, surfaceY, surfaceY, noise)
        ///   5. 若无 surface 匹配，查询 underground secondary = layout.EvaluateSecondaryBiome(effectiveX, undergroundY, surfaceY, noise)
        ///   6. biome = secondary ?? primary
        ///   7. 在 Primary region 边界 blendRadius 范围内计算混合信息
        ///
        /// Ecological 评估：
        ///   EvaluateSecondaryBiome 计算 Temperature, Humidity, Elevation, CaveDepth 四个字段，
        ///   然后按 Priority 降序检查每个 EcologyRule，返回第一个匹配的 biome。
        ///   Surface 和 Underground 分别评估两次以捕获不同深度的 secondary。
        ///   混合仅使用 Primary 边界。
        /// </summary>
        GenerationPassResult ExecuteLayout(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int originX = ctx.OriginX;
            var nz      = noise;
            float pScale = perturbationScale;
            int bRadius  = blendRadius;
            var tn       = terrainNoise;
            float baseY  = surfaceBaseY;
            float hScale = surfaceHeightScale;

            var biomeData = ctx.ChunkData.BiomeData;
            if (biomeData == null)
            {
                biomeData = new ChunkBiomeData(sizeX);
                ctx.ChunkData.BiomeData = biomeData;
            }

            for (int lx = 0; lx < sizeX; lx++)
            {
                int worldX = originX + lx;

                // 1. 采样扰动噪声
                float n = nz.Sample(worldX, 0);

                // 2. 计算有效 X 并查询 primary
                int effectiveX = worldX + (int)(n * pScale);
                BiomeType primary = layout.GetPrimaryBiomeAt(effectiveX);

                // 3. 估计地表 Y 并评估 ecological secondary biomes
                BiomeType secondary = BiomeType.None;
                if (tn != null)
                {
                    float stn = tn.Sample(effectiveX, 0);
                    int surfaceY = (int)(baseY + stn * hScale);

                    // Surface-level evaluation (Plains, Savannah, Taiga, Tundra, Swamp)
                    secondary = layout.EvaluateSecondaryBiome(effectiveX, surfaceY, surfaceY, nz);

                    // Underground evaluation (Mushroom — only if no surface match)
                    if (secondary == BiomeType.None)
                    {
                        int undergroundY = surfaceY - 70;
                        secondary = layout.EvaluateSecondaryBiome(effectiveX, undergroundY, surfaceY, nz);
                    }
                }
                else
                {
                    // No terrain noise — evaluate at Y=0 (surface only)
                    secondary = layout.EvaluateSecondaryBiome(effectiveX, 0, 0, nz);
                }

                BiomeType biome = secondary != BiomeType.None ? secondary : primary;

                biomeData[lx]                 = biome;
                biomeData.PrimaryBiomes[lx]   = primary;
                biomeData.SecondaryBiomes[lx] = secondary;
                biomeData.NoiseValues[lx]     = n;

                // 4. 边界混合计算（使用原始 worldX，基于 Primary 边界）
                if (bRadius <= 0)
                    continue;

                int dist = layout.GetDistanceToNearestBoundary(worldX);
                if (dist < bRadius)
                {
                    var (adjacent, _) = layout.GetNearestBoundaryInfo(worldX);
                    if (adjacent != BiomeType.None && adjacent != primary)
                    {
                        float t = 1f - (float)dist / bRadius;
                        biomeData.BlendWeights[lx] = t * 0.5f;
                        biomeData.BlendTo[lx]      = adjacent;
                    }
                }
            }

            return GenerationPassResult.Ok;
        }

        // ═══════════════════════════════════════
        //  Band-driven 执行（旧版兼容）
        // ═══════════════════════════════════════

        /// <summary>
        /// Band 模式（旧版兼容）：
        ///   纯噪声 → Bands 阈值映射。
        ///   不使用 WorldLayout。
        /// </summary>
        GenerationPassResult ExecuteBands(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int originX = ctx.OriginX;
            var bnd     = bands;
            var nz      = noise;
            float r     = bandBlendRadius;

            var biomeData = ctx.ChunkData.BiomeData;
            if (biomeData == null)
            {
                biomeData = new ChunkBiomeData(sizeX);
                ctx.ChunkData.BiomeData = biomeData;
            }

            for (int lx = 0; lx < sizeX; lx++)
            {
                int worldX = originX + lx;

                float n = nz.Sample(worldX, 0);
                biomeData.NoiseValues[lx] = n;

                // Last match wins
                int bandIdx = 0;
                for (int i = 0; i < bnd.Length; i++)
                {
                    if (n >= bnd[i].MinNoise)
                        bandIdx = i;
                    else
                        break;
                }

                BiomeType primary = bnd[bandIdx].Biome;
                biomeData[lx] = primary;

                if (r <= 0f)
                    continue;

                float bestDist  = float.MaxValue;
                int   blendBand = -1;

                if (bandIdx + 1 < bnd.Length)
                {
                    float dist = bnd[bandIdx + 1].MinNoise - n;
                    if (dist < r && dist < bestDist)
                    {
                        bestDist = dist;
                        blendBand = bandIdx + 1;
                    }
                }

                if (bandIdx > 0)
                {
                    float dist = n - bnd[bandIdx].MinNoise;
                    if (dist < r && dist < bestDist)
                    {
                        bestDist = dist;
                        blendBand = bandIdx - 1;
                    }
                }

                if (blendBand >= 0)
                {
                    float t = 1f - (bestDist / r);
                    biomeData.BlendWeights[lx] = t * 0.5f;
                    biomeData.BlendTo[lx]      = bnd[blendBand].Biome;
                }
            }

            return GenerationPassResult.Ok;
        }

        public override readonly string ToString()
            => layout != null
                ? $"BiomePass(layout={layout.PrimaryRegions.Count} regions, " +
                  $"rules={layout.EcologyRules.Count}, " +
                  $"pertScale={perturbationScale}, blendRadius={blendRadius})"
                : $"BiomePass(bands={bands.Length}, blendRadius={bandBlendRadius})";
    }
}
