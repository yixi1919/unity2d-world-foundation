using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  WormDiggerPassConfig
    // ═══════════════════════════════════════

    /// <summary>
    /// WormDiggerPass 的轻量级配置 struct。
    ///
    /// 蠕虫挖掘原理：
    ///   世界划分为 spawnCellSize×spawnCellSize 的网格，每格确定性生成若干蠕虫。
    ///   每条蠕虫从格内随机位置出发，沿 Perlin 方向场相关随机游走，
    ///   每步挖掘半径为 radius 的圆形区域，将 Stone 替换为 Air。
    ///
    /// 为什么是相关随机游走而非纯随机：
    ///   纯随机游走（每步随机转角）产生高度弯曲、自交的团状空洞。
    ///   Perlin 方向场提供空间相关性——相邻位置的转角相近，
    ///   蠕虫路径平滑蜿蜒，形成自然的隧道网络。
    ///
    /// 为什么只挖掘 Stone：
    ///   保留 Dirt 层作为洞穴顶部天然"天花板"。
    ///   保留矿石等后续 Pass 产物不受洞穴影响（WormDigger 在 Ore 之前执行）。
    /// </summary>
    [Serializable]
    public struct WormDiggerPassConfig
    {
        /// <summary>每个 spawn cell 内的蠕虫数量（实际为随机 1..WormCount）。</summary>
        public int WormCount;

        /// <summary>蠕虫最小步数。</summary>
        public int MinLength;

        /// <summary>蠕虫最大步数。</summary>
        public int MaxLength;

        /// <summary>最小挖掘半径（block 单位）。</summary>
        public int MinRadius;

        /// <summary>最大挖掘半径（block 单位）。</summary>
        public int MaxRadius;

        /// <summary>
        /// 最大转角速率（弧度/步）。
        /// 越大 → 隧道越蜿蜒曲折；越小 → 隧道越平直。
        /// 建议 0.3-1.5。
        /// </summary>
        public float TurnRate;

        /// <summary>
        /// 方向场 Perlin 噪声频率。
        /// 值越小 → 隧道方向变化越缓慢（长直段）。
        /// 值越大 → 隧道转折越频繁。
        /// 建议 0.01-0.08。
        /// </summary>
        public float DirectionNoiseScale;

        /// <summary>Spawn 网格单元大小（block 单位）。建议 48-96。</summary>
        public int SpawnCellSize;

        /// <summary>种子偏移（加在 world seed 上）。</summary>
        public int SeedOffset;

        /// <summary>FBM 叠层数（方向场噪声）。1 = 纯 Perlin（平滑），3+ = 折线状。</summary>
        public int Octaves;

        /// <summary>FBM 频率倍增因子。</summary>
        public float Lacunarity;

        /// <summary>FBM 振幅衰减因子。</summary>
        public float Persistence;

        // ───────────────────────────────
        //  默认
        // ───────────────────────────────

        /// <summary>
        /// 适中隧道密度，适合初次调试观察。
        /// 在 32×32 Chunk 中约可见 3-6 条蠕虫隧道穿过。
        /// </summary>
        public static WormDiggerPassConfig Default => new WormDiggerPassConfig
        {
            WormCount          = 3,
            MinLength          = 40,
            MaxLength          = 100,
            MinRadius          = 2,
            MaxRadius          = 4,
            TurnRate           = 0.7f,
            DirectionNoiseScale = 0.03f,
            SpawnCellSize      = 64,
            SeedOffset         = 3000,
            Octaves            = 1,
            Lacunarity         = 2.0f,
            Persistence        = 0.5f,
        };

        /// <summary>稀疏隧道 —— 少量大型洞室通道。</summary>
        public static WormDiggerPassConfig Sparse => new WormDiggerPassConfig
        {
            WormCount          = 1,
            MinLength          = 60,
            MaxLength          = 150,
            MinRadius          = 3,
            MaxRadius          = 6,
            TurnRate           = 0.5f,
            DirectionNoiseScale = 0.02f,
            SpawnCellSize      = 96,
            SeedOffset         = 3001,
            Octaves            = 1,
            Lacunarity         = 2.0f,
            Persistence        = 0.5f,
        };

        /// <summary>密集隧道 —— 蚁穴式连通网络。</summary>
        public static WormDiggerPassConfig Dense => new WormDiggerPassConfig
        {
            WormCount          = 5,
            MinLength          = 30,
            MaxLength          = 80,
            MinRadius          = 2,
            MaxRadius          = 3,
            TurnRate           = 1.0f,
            DirectionNoiseScale = 0.05f,
            SpawnCellSize      = 48,
            SeedOffset         = 3002,
            Octaves            = 1,
            Lacunarity         = 2.0f,
            Persistence        = 0.5f,
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 从此配置构建可执行的 WormDiggerPass。
        /// 方向场噪声在构造时一次性创建，后续 Execute 零分配。
        /// </summary>
        public readonly WormDiggerPass Build(int worldSeed)
        {
            var perlin = new PerlinNoise2D(worldSeed + SeedOffset, DirectionNoiseScale);
            INoise2D noise = Octaves > 1
                ? new FBMModifier(perlin, Octaves, Lacunarity, Persistence)
                : perlin;

            return new WormDiggerPass(noise, this);
        }
    }

    // ═══════════════════════════════════════
    //  WormDiggerPass
    // ═══════════════════════════════════════

    /// <summary>
    /// 蠕虫隧道挖掘 Pass — 基于 Perlin 方向场的相关随机游走。
    ///
    /// 执行时机：Order=110（在 CavePass 之后、OrePass 之前）。
    ///
    /// 职责：
    ///   将世界划分为 SpawnCell 网格，每格确定性地创建若干蠕虫。
    ///   每条蠕虫沿 Perlin 方向场游走，挖掘圆形隧道，仅将 Stone 替换为 Air。
    ///
    /// Chunk 边界连续性：
    ///   - Spawn 位置由 cell 坐标确定（ChunkRandom.CreatePositional）
    ///   - 方向场噪声在绝对世界坐标采样
    ///   - 相邻 Chunk 为同一蠕虫计算相同路径，各只挖掘自己范围内的 Block
    ///   - 边界处隧道形状天然连续，无断裂
    ///
    /// 线程安全：
    ///   Execute 只读写 ctx.ChunkData（每个 Chunk 独立），无共享状态。
    /// </summary>
    public readonly struct WormDiggerPass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        readonly INoise2D directionNoise;
        readonly int wormCount;
        readonly int minLength;
        readonly int maxLength;
        readonly int minRadius;
        readonly int maxRadius;
        readonly float turnRate;
        readonly int spawnCellSize;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public WormDiggerPass(INoise2D directionNoise, WormDiggerPassConfig config)
        {
            this.directionNoise = directionNoise
                ?? throw new ArgumentNullException(nameof(directionNoise));
            wormCount     = config.WormCount;
            minLength     = config.MinLength;
            maxLength     = config.MaxLength;
            minRadius     = config.MinRadius;
            maxRadius     = config.MaxRadius;
            turnRate      = config.TurnRate;
            spawnCellSize = config.SpawnCellSize;
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "WormDigger";
        public uint   PassId => GenerationPassSeed.WormDigger;
        public int    Order  => 110;

        /// <summary>
        /// 执行蠕虫隧道挖掘。零分配。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originX = ctx.OriginX;
            int originY = ctx.OriginY;
            var ws      = ctx.WorldSeed;

            int cellW   = spawnCellSize;
            int buffer  = maxLength + maxRadius;
            int cellMinX = WorldMath.FloorDiv(originX - buffer, cellW);
            int cellMaxX = WorldMath.FloorDiv(originX + sizeX + buffer, cellW);
            int cellMinY = WorldMath.FloorDiv(originY - buffer, cellW);
            int cellMaxY = WorldMath.FloorDiv(originY + sizeY + buffer, cellW);

            int carvedTotal = 0;

            for (int cy = cellMinY; cy <= cellMaxY; cy++)
            {
                for (int cx = cellMinX; cx <= cellMaxX; cx++)
                {
                    var cellRand = ChunkRandom.CreatePositional(
                        ws, cx * cellW, cy * cellW, GenerationPassSeed.WormDigger);

                    int wormsInCell = wormCount > 1
                        ? cellRand.NextInt(1, wormCount + 1)
                        : 1;

                    for (int w = 0; w < wormsInCell; w++)
                    {
                        float wormX = cx * cellW + cellRand.NextFloat(cellW);
                        float wormY = cy * cellW + cellRand.NextFloat(cellW);
                        int steps   = cellRand.NextInt(minLength, maxLength + 1);
                        int radius  = minRadius >= maxRadius
                            ? minRadius
                            : cellRand.NextInt(minRadius, maxRadius + 1);
                        float angle = cellRand.NextFloat() * 6.283185307f;
                        float dirX  = (float)Math.Cos(angle);
                        float dirY  = (float)Math.Sin(angle);

                        CarveWorm(ref ctx, directionNoise, turnRate,
                            wormX, wormY, dirX, dirY,
                            steps, radius, ref carvedTotal);
                    }
                }
            }

// #if UNITY_EDITOR // DISABLED: minimal diagnosis mode
//             if (carvedTotal > 0) { ... }
// #endif

            if (ChunkGenerationDebugger.Enabled)
            {
                int solid = ChunkGenerationDebugger.CountSolid(
                    ctx.ChunkData.Blocks.Raw, sizeX * sizeY);
                ChunkGenerationDebugger.RecordWorm(ctx.ChunkData.Position, solid);
            }

            return GenerationPassResult.Ok;
        }

        // ───────────────────────────────
        //  蠕虫游走 + 挖掘
        // ───────────────────────────────

        static void CarveWorm(
            ref ChunkGenerationContext ctx,
            INoise2D noise,
            float turnRate,
            float x, float y, float dirX, float dirY,
            int steps, int radius, ref int carvedTotal)
        {
            int originX = ctx.OriginX;
            int originY = ctx.OriginY;
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int r2      = radius * radius;

            for (int s = 0; s < steps; s++)
            {
                // ── 挖掘当前位置的圆形区域 ──
                int cx = (int)Math.Round(x);
                int cy = (int)Math.Round(y);

                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (dx * dx + dy * dy > r2)
                            continue;

                        int bx = cx + dx;
                        int by = cy + dy;

                        int lx = bx - originX;
                        int ly = by - originY;

                        if ((uint)lx >= (uint)sizeX || (uint)ly >= (uint)sizeY)
                            continue;

                        ref BlockData block = ref ctx.GetBlock(lx, ly);
                        if (block.typeId == (ushort)BlockType.Stone)
                        {
                            block = BlockData.Air;
                            carvedTotal++;
                        }
                    }
                }

                // ── 方向场调整角度 ──
                float noiseVal = noise.Sample(x, y);
                float angle = (float)Math.Atan2(dirY, dirX);
                angle += noiseVal * turnRate;

                dirX = (float)Math.Cos(angle);
                dirY = (float)Math.Sin(angle);

                x += dirX;
                y += dirY;
            }
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
            => $"WormDiggerPass(worms/cell={wormCount}, len={minLength}-{maxLength}, " +
               $"radius={minRadius}-{maxRadius}, turnRate={turnRate}, cellSize={spawnCellSize})";
    }
}
