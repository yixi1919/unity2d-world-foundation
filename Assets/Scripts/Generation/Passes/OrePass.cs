using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  OreLayerConfig — 单种矿物配置
    // ═══════════════════════════════════════

    /// <summary>
    /// 单种矿物的生成参数。
    ///
    /// 每种矿物有独立的噪声种子（通过 FeatureSalt），不同矿物的矿脉位置完全无关。
    /// 新增矿物类型不影响已有矿物的分布。
    ///
    /// 为什么每种矿物使用独立噪声 seed：
    ///   如果所有矿物共享同一噪声场，增加新矿物会改变 threshold 判断逻辑，
    ///   导致已有矿物的分布发生变化。独立 seed 保证矿物之间完全解耦 ——
    ///   新增/删除/调整一种矿物，其他矿物不受任何影响。
    ///   这是 deterministic generation 的核心保障。
    /// </summary>
    [Serializable]
    public struct OreLayerConfig
    {
        /// <summary>矿物 Block 类型（如 CoalOre, IronOre）。</summary>
        public BlockType OreType;

        /// <summary>
        /// 噪声空间频率。值越小 → 矿脉越大（低频 → 大面积连续）。
        /// 矿石通常比洞穴频率更低以形成团块状矿脉。建议 0.03-0.10。
        /// </summary>
        public float Frequency;

        /// <summary>
        /// 生成阈值。noise &gt; threshold → 替换为矿物。
        /// 阈值越高 → 矿脉越稀少/越小。建议 0.2-0.6。
        /// </summary>
        public float Threshold;

        /// <summary>
        /// 最小深度（绝对世界 Y 坐标，含）。
        /// worldY &lt; MinDepth 的 Stone 不会替换为此矿物。
        /// </summary>
        public int MinDepth;

        /// <summary>
        /// 最大深度（绝对世界 Y 坐标，含）。
        /// worldY &gt; MaxDepth 的 Stone 不会替换为此矿物。
        /// </summary>
        public int MaxDepth;

        /// <summary>FBM 叠层数。3-5 产生自然的矿脉边缘不规则性。</summary>
        public int Octaves;

        /// <summary>FBM 频率倍增因子。典型值 2.0。</summary>
        public float Lacunarity;

        /// <summary>FBM 振幅衰减因子。典型值 0.5。</summary>
        public float Persistence;

        /// <summary>
        /// 独立噪声盐值。用于从 world seed 派生此矿物的独立噪声种子。
        /// 应使用 GenerationPassSeed 中的常量（IronVein/CopperVein/CoalVein/GoldVein/DiamondVein）。
        /// </summary>
        public uint FeatureSalt;

        // ───────────────────────────────
        //  预设
        // ───────────────────────────────

        /// <summary>煤矿 — 常见，大矿脉，分布广泛。</summary>
        public static OreLayerConfig Coal => new OreLayerConfig
        {
            OreType     = BlockType.CoalOre,
            Frequency   = 0.07f,
            Threshold   = 0.35f,
            MinDepth    = int.MinValue,
            MaxDepth    = int.MaxValue,
            Octaves     = 3,
            Lacunarity  = 2.0f,
            Persistence = 0.5f,
            FeatureSalt = GenerationPassSeed.CoalVein,
        };

        /// <summary>铁矿 — 常见，中等矿脉。</summary>
        public static OreLayerConfig Iron => new OreLayerConfig
        {
            OreType     = BlockType.IronOre,
            Frequency   = 0.06f,
            Threshold   = 0.40f,
            MinDepth    = int.MinValue,
            MaxDepth    = int.MaxValue,
            Octaves     = 3,
            Lacunarity  = 2.0f,
            Persistence = 0.5f,
            FeatureSalt = GenerationPassSeed.IronVein,
        };

        /// <summary>铜矿 — 较稀有，中等矿脉。</summary>
        public static OreLayerConfig Copper => new OreLayerConfig
        {
            OreType     = BlockType.CopperOre,
            Frequency   = 0.05f,
            Threshold   = 0.45f,
            MinDepth    = int.MinValue,
            MaxDepth    = int.MaxValue,
            Octaves     = 4,
            Lacunarity  = 2.0f,
            Persistence = 0.5f,
            FeatureSalt = GenerationPassSeed.CopperVein,
        };

        /// <summary>金矿 — 稀有，小矿脉，深层。</summary>
        public static OreLayerConfig Gold => new OreLayerConfig
        {
            OreType     = BlockType.GoldOre,
            Frequency   = 0.04f,
            Threshold   = 0.52f,
            MinDepth    = int.MinValue,
            MaxDepth    = int.MaxValue,
            Octaves     = 4,
            Lacunarity  = 2.0f,
            Persistence = 0.5f,
            FeatureSalt = GenerationPassSeed.GoldVein,
        };

        /// <summary>钻石 — 极稀有，微小矿脉，极深层。</summary>
        public static OreLayerConfig Diamond => new OreLayerConfig
        {
            OreType     = BlockType.DiamondOre,
            Frequency   = 0.03f,
            Threshold   = 0.60f,
            MinDepth    = int.MinValue,
            MaxDepth    = int.MaxValue,
            Octaves     = 4,
            Lacunarity  = 2.5f,
            Persistence = 0.5f,
            FeatureSalt = GenerationPassSeed.DiamondVein,
        };
    }

    // ═══════════════════════════════════════
    //  OrePassConfig — 矿物总配置
    // ═══════════════════════════════════════

    /// <summary>
    /// OrePass 的总配置。
    ///
    /// 包含多个 OreLayerConfig，按数组顺序决定优先级：
    ///   对同一 Stone Block，先匹配到的矿物先生效（first-match-wins）。
    ///
    /// 建议将常见矿物放在前面（Coal 先于 Iron 先于 Gold），
    /// 这样稀有矿物不会被常见矿物"覆盖"。
    ///
    /// 约定：
    ///   - 常见矿物放数组前面（大矿脉、低阈值优先占据空间）
    ///   - 稀有矿物放数组后面（仅在没有更常见矿物命中时出现）
    ///   - 如果两种矿物 threshold 接近且都想出现，调整顺序即可
    /// </summary>
    [Serializable]
    public struct OrePassConfig
    {
        /// <summary>矿物层列表。按数组顺序匹配（first-match-wins）。</summary>
        public OreLayerConfig[] Layers;

        // ───────────────────────────────
        //  预设
        // ───────────────────────────────

        /// <summary>
        /// 默认四矿物配置：Coal → Iron → Copper → Gold。
        /// 不含 Diamond（极稀有，按需添加）。
        /// </summary>
        public static OrePassConfig Default => new OrePassConfig
        {
            Layers = new[]
            {
                OreLayerConfig.Coal,
                OreLayerConfig.Iron,
                OreLayerConfig.Copper,
                OreLayerConfig.Gold,
            },
        };

        /// <summary>全部五种矿物，含钻石。</summary>
        public static OrePassConfig AllOres => new OrePassConfig
        {
            Layers = new[]
            {
                OreLayerConfig.Coal,
                OreLayerConfig.Iron,
                OreLayerConfig.Copper,
                OreLayerConfig.Gold,
                OreLayerConfig.Diamond,
            },
        };

        /// <summary>仅煤矿+铁矿，最小测试配置。</summary>
        public static OrePassConfig Minimal => new OrePassConfig
        {
            Layers = new[]
            {
                OreLayerConfig.Coal,
                OreLayerConfig.Iron,
            },
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 从此配置构建可执行的 OrePass。
        ///
        /// 每种矿物创建独立的 FBM 噪声：
        ///   oreSeed = seed ^ (int)layer.FeatureSalt
        /// 保证不同矿物的噪声场完全独立。
        /// </summary>
        public readonly OrePass Build(int seed)
        {
            if (Layers == null || Layers.Length == 0)
                throw new InvalidOperationException("OrePassConfig.Layers 不能为空。至少需要一种矿物。");

            var runtimeLayers = new OrePass.OreLayer[Layers.Length];

            for (int i = 0; i < Layers.Length; i++)
            {
                var cfg = Layers[i];

                // 每种矿物使用独立噪声 seed：baseSeed XOR featureSalt
                // 不同矿物 → 不同 seed → 不相关的噪声场 → 矿脉位置完全独立
                int oreSeed = seed ^ (int)cfg.FeatureSalt;

                var perlin = new PerlinNoise2D(oreSeed, cfg.Frequency);
                INoise2D noise = cfg.Octaves > 1
                    ? new FBMModifier(perlin, cfg.Octaves, cfg.Lacunarity, cfg.Persistence)
                    : perlin;

                runtimeLayers[i] = new OrePass.OreLayer(
                    noise,
                    cfg.Threshold,
                    cfg.MinDepth,
                    cfg.MaxDepth,
                    (ushort)cfg.OreType);
            }

            return new OrePass(runtimeLayers);
        }
    }

    // ═══════════════════════════════════════
    //  OrePass
    // ═══════════════════════════════════════

    /// <summary>
    /// 矿石生成 Pass — 基于 2D FBM 噪声将 Stone 替换为矿物。
    ///
    /// 执行时机：Order=200（TerrainPass → CavePass → OrePass）。
    ///
    /// 生成规则（按优先级）：
    ///   1. 只替换 Stone（保留 Dirt/Air/已有矿物）
    ///   2. worldY 必须在 [MinDepth, MaxDepth] 范围内
    ///   3. noise(worldX, worldY) &gt; Threshold
    ///   4. 按 Layers 数组顺序匹配（first-match-wins）
    ///
    /// 为什么 Order=200：
    ///   TerrainPass(0) 填充 Stone → CavePass(100) 雕刻洞穴 → OrePass(200) 在剩余 Stone 中生成矿脉。
    ///   矿石出现在洞穴壁面上，符合 Terraria 体验。
    ///
    /// 为什么 first-match-wins：
    ///   同一 Block 只能是一种矿物。按数组顺序匹配保证：
    ///   - 常见矿物（数组前面，大矿脉）先占据空间
    ///   - 稀有矿物（数组后面）仅在常见矿物未命中时出现
    ///   - 无需复杂的优先级计算
    ///
    /// Chunk 边界连续性：
    ///   每种矿物的噪声在 (worldX, worldY) 绝对坐标采样。
    ///   相邻 Chunk 边界处的共享 Block → 相同坐标 → 相同噪声值 → 相同矿物判定。
    ///
    /// Deterministic 保障：
    ///   - 每种矿物用独立 noise seed（seed XOR featureSalt）
    ///   - 新增/删除矿物不影响其他矿物的噪声场
    ///   - 相同 (worldSeed, worldX, worldY, FeatureSalt) → 永远相同的矿物判定
    ///
    /// 线程安全：
    ///   layers 数组在构造后只读，Execute 只写 ctx.ChunkData。
    ///   不同 Chunk 可并行执行。
    /// </summary>
    public readonly struct OrePass : IGenerationPass
    {
        // ───────────────────────────────
        //  OreLayer（内部运行时 struct）
        // ───────────────────────────────

        /// <summary>
        /// 单个矿物层的运行时数据。
        /// 在 Build() 时创建，包含预构建的噪声和所有判定参数。
        /// Execute 时只读访问 —— 零分配，线程安全。
        /// </summary>
        internal readonly struct OreLayer
        {
            /// <summary>预构建的 2D FBM 噪声。</summary>
            public readonly INoise2D Noise;

            /// <summary>雕刻阈值。</summary>
            public readonly float Threshold;

            /// <summary>最小深度（绝对世界 Y）。</summary>
            public readonly int MinDepth;

            /// <summary>最大深度（绝对世界 Y）。</summary>
            public readonly int MaxDepth;

            /// <summary>矿物 BlockType 的 ushort 表示。</summary>
            public readonly ushort OreTypeId;

            public OreLayer(INoise2D noise, float threshold,
                int minDepth, int maxDepth, ushort oreTypeId)
            {
                Noise     = noise;
                Threshold = threshold;
                MinDepth  = minDepth;
                MaxDepth  = maxDepth;
                OreTypeId = oreTypeId;
            }
        }

        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        /// <summary>矿物层数组（按优先级排序）。构造后只读。</summary>
        readonly OreLayer[] layers;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        internal OrePass(OreLayer[] layers)
        {
            this.layers = layers ?? throw new ArgumentNullException(nameof(layers));
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Ore";
        public uint   PassId => GenerationPassSeed.Ore;
        public int    Order  => 200;

        /// <summary>
        /// 执行矿物生成。零分配。
        ///
        /// 逐 Block 检查 Stone → 逐 Layer 检查深度+噪声 → first-match 替换。
        /// 非 Stone Block（Air/Dirt/洞穴/已有矿物）原样保留。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originX = ctx.OriginX;
            int originY = ctx.OriginY;
            var lyrs    = layers;
            int count   = lyrs.Length;

            // ── 逐行遍历 ──
            for (int ly = 0; ly < sizeY; ly++)
            {
                int worldY = originY + ly;

                for (int lx = 0; lx < sizeX; lx++)
                {
                    ref BlockData block = ref ctx.GetBlock(lx, ly);

                    // 只替换 Stone（保留 Dirt/Air/Cave/已有矿物）
                    if (block.typeId != (ushort)BlockType.Stone)
                        continue;

                    int worldX = originX + lx;

                    // ── 按优先级尝试每种矿物 ──
                    for (int i = 0; i < count; i++)
                    {
                        // 深度检查：worldY 必须在 [MinDepth, MaxDepth] 内
                        if (worldY < lyrs[i].MinDepth || worldY > lyrs[i].MaxDepth)
                            continue;

                        // 2D 噪声采样（绝对世界坐标，保证 Chunk 边界连续）
                        float n = lyrs[i].Noise.Sample(worldX, worldY);

                        if (n > lyrs[i].Threshold)
                        {
                            block.typeId = lyrs[i].OreTypeId;
                            break; // first-match-wins，不再检查后续矿物
                        }
                    }
                }
            }

            return GenerationPassResult.Ok;
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
            => $"OrePass(layers={layers.Length})";
    }
}
