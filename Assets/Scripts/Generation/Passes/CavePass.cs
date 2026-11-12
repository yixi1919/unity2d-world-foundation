using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  CavePassConfig
    // ═══════════════════════════════════════

    /// <summary>
    /// CavePass 的轻量级配置 struct。
    ///
    /// 与 TerrainPassConfig 同模式：配置与 Pass 逻辑分离，Build() 编译为可执行 Pass。
    ///
    /// 洞穴生成原理：
    ///   对每个 Stone Block 在 (worldX, worldY) 采样 2D FBM 噪声。
    ///   noise &gt; Threshold → 替换为 Air（雕刻出洞穴空腔）。
    ///   noise ≤ Threshold → 保持 Stone。
    ///
    /// 为什么是 2D 噪声而非 1D：
    ///   地形高度是 1D 函数 f(x) → Y（地表高度只沿 X 变化）。
    ///   洞穴是 2D 结构 —— 在 X 和 Y 两个方向上都应有变化，
    ///   才能形成自然的洞室、通道、不规则边界。
    ///   如果在 (worldX, 0) 采样 1D 噪声，结果会是垂直条带状的柱状空洞，
    ///   完全不像洞穴。必须在 (worldX, worldY) 采样 2D 噪声。
    /// </summary>
    [Serializable]
    public struct CavePassConfig
    {
        /// <summary>
        /// 洞穴噪声的空间频率。
        /// 值越小 → 洞穴越大（低频 → 大面积连通区域超过阈值）。
        /// 值越大 → 洞穴越小且分散（高频 → 小孔洞）。
        /// 建议范围 0.02-0.15。
        /// </summary>
        public float NoiseFrequency;

        /// <summary>
        /// 洞穴雕刻阈值。
        /// 噪声值 &gt; Threshold 的 Block 被替换为 Air。
        ///
        /// 阈值越高 → 洞穴越少/越小（只有噪声峰值处成洞）。
        /// 阈值越低 → 洞穴越多/越大/越连通。
        ///
        /// FBM 噪声大致在 [-1.2, +1.2] 范围，建议 0.0-0.4。
        /// </summary>
        public float Threshold;

        /// <summary>
        /// FBM 叠层数。
        /// 1 = 纯 Perlin（圆润 blob），3-5 = 自然洞穴（壁面细节丰富）。
        /// </summary>
        public int Octaves;

        /// <summary>
        /// FBM 频率倍增因子。每层频率 = 上一层 × Lacunarity。典型值 2.0。
        /// 更高值（2.5-3.0）产生更蜿蜒的隧道状洞穴。
        /// </summary>
        public float Lacunarity;

        /// <summary>
        /// FBM 振幅衰减因子。每层振幅 = 上一层 × Persistence。典型值 0.5。
        /// 更高值保留更多高频细节在洞壁上。
        /// </summary>
        public float Persistence;

        // ───────────────────────────────
        //  默认
        // ───────────────────────────────

        /// <summary>
        /// 适中洞穴密度，适合初次调试观察。
        /// 在 32×32 Chunk 中约 25-40% 的 Stone 被雕刻为洞穴。
        /// </summary>
        public static CavePassConfig Default => new CavePassConfig
        {
            NoiseFrequency = 0.06f,
            Threshold = 0.15f,
            Octaves = 4,
            Lacunarity = 2.0f,
            Persistence = 0.5f,
        };
        /// <summary>
        /// 稀疏洞穴 —— 少量大型洞室，适合地下城风格。
        /// </summary>
        public static CavePassConfig Sparse => new CavePassConfig
        {
            NoiseFrequency = 0.03f,
            Threshold      = 0.35f,
            Octaves        = 3,
            Lacunarity     = 2.0f,
            Persistence    = 0.5f,
        };

        /// <summary>
        /// 密集洞穴 —— 大量连通隧道，适合蚁穴/矿道风格。
        /// </summary>
        public static CavePassConfig Dense => new CavePassConfig
        {
            NoiseFrequency = 0.08f,
            Threshold      = -0.05f,
            Octaves        = 5,
            Lacunarity     = 2.5f,
            Persistence    = 0.55f,
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 从此配置构建可执行的 CavePass。
        ///
        /// 噪声在构造时一次性创建（FBM 包装 Perlin），后续 Execute 零分配。
        /// </summary>
        public readonly CavePass Build(int seed)
        {
            var perlin = new PerlinNoise2D(seed, NoiseFrequency);
            INoise2D noise = Octaves > 1
                ? new FBMModifier(perlin, Octaves, Lacunarity, Persistence)
                : perlin;

            return new CavePass(noise, Threshold);
        }
    }

    // ═══════════════════════════════════════
    //  CavePass
    // ═══════════════════════════════════════

    /// <summary>
    /// 洞穴雕刻 Pass — 基于 2D FBM 噪声将 Stone 替换为 Air。
    ///
    /// 执行时机：Order=100（在 TerrainPass 之后，确保 Stone 已填充）。
    ///
    /// 职责：
    ///   遍历 Chunk 中每个 Block，若为 Stone 则在 (worldX, worldY) 采样 2D 噪声。
    ///   noise &gt; threshold → 替换为 Air，否则保持不变。
    ///
    /// 为什么只雕刻 Stone：
    ///   - Dirt 层保持完整，形成洞穴上方的天然"天花板"
    ///   - 矿石/结构等后续 Pass 产物不受洞穴影响（它们在 CavePass 之后执行）
    ///   - 洞穴只在地下岩层中出现，符合物理直觉
    ///
    /// 为什么 Order=100（而非推荐范围 20-29）：
    ///   - 允许在 20-99 之间插入更多地形修饰 Pass（如 BiomePass、地层变形等）
    ///   - 洞穴作为"后处理"雕刻，应在基础地形完全就绪后执行
    ///   - 实际项目中可根据 Pass 列表调整
    ///
    /// Chunk 边界连续性：
    ///   噪声在绝对世界坐标 (worldX, worldY) 采样。
    ///   相邻 Chunk 的共享边界 Block 使用相同的 (worldX, worldY) → 相同的噪声值。
    ///   边界处洞穴形状天然连续，无断裂。
    ///
    /// 为什么是 readonly struct：
    ///   - 配置不可变，天然线程安全
    ///   - 装箱在 Pipeline 构建时发生一次，不在热路径
    ///   - Execute 内部零分配（纯栈变量 + ref 访问）
    ///
    /// 线程安全：
    ///   Execute 只读写 ctx.ChunkData（每个 Chunk 独立），无共享状态。
    /// </summary>
    public readonly struct CavePass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        /// <summary>2D 洞穴噪声（FBM 包装的 Perlin，频率已内嵌）。</summary>
        readonly INoise2D caveNoise;

        /// <summary>
        /// 雕刻阈值。噪声采样值 &gt; threshold → Air。
        /// 阈值在构造时固定，同一世界使用同一阈值保证确定性。
        /// </summary>
        readonly float threshold;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public CavePass(INoise2D caveNoise, float threshold)
        {
            this.caveNoise = caveNoise
                ?? throw new ArgumentNullException(nameof(caveNoise));
            this.threshold = threshold;
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Cave";
        public uint   PassId => GenerationPassSeed.Cave;
        public int    Order  => 100;

        /// <summary>
        /// 执行洞穴雕刻。零分配。
        ///
        /// 逐 Block 采样 2D 噪声，对 Stone 执行阈值雕刻。
        /// 非 Stone Block（Air/Dirt/矿石等）原样保留。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            // ── 预取为局部变量 ──
            int   sizeX   = ctx.SizeX;
            int   sizeY   = ctx.SizeY;
            int   originX = ctx.OriginX;
            int   originY = ctx.OriginY;
            float thresh  = threshold;
            var   noise   = caveNoise;

            int carvedCount = 0;
            int stoneTotal  = 0;

            // ── 遍历所有 Block ──
            for (int ly = 0; ly < sizeY; ly++)
            {
                int worldY = originY + ly;

                for (int lx = 0; lx < sizeX; lx++)
                {
                    ref BlockData block = ref ctx.GetBlock(lx, ly);

                    // 只雕刻 Stone，保留 Dirt/Air/矿石等
                    if (block.typeId != (ushort)BlockType.Stone)
                        continue;

                    stoneTotal++;
                    int worldX = originX + lx;

                    // 在绝对世界坐标采样 2D 噪声 — 保证 Chunk 边界连续
                    float n = noise.Sample(worldX, worldY);

                    if (n > thresh)
                    {
                        block = BlockData.Air; // 雕刻为空气
                        carvedCount++;
                    }
                }
            }

// #if UNITY_EDITOR // DISABLED: minimal diagnosis mode
//             if (stoneTotal > 0) { ... }
// #endif

            if (ChunkGenerationDebugger.Enabled)
            {
                int solid = ChunkGenerationDebugger.CountSolid(
                    ctx.ChunkData.Blocks.Raw, sizeX * sizeY);
                ChunkGenerationDebugger.RecordCave(ctx.ChunkData.Position, solid);
            }

            return GenerationPassResult.Ok;
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
            => $"CavePass(thresh={threshold}, noise={caveNoise})";
    }
}
