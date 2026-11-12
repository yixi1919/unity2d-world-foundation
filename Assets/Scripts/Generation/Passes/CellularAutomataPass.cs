using System;
using RandomMap.Core;
using RandomMap.Runtime;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  CellularAutomataPassConfig
    // ═══════════════════════════════════════

    /// <summary>
    /// CellularAutomataPass 的轻量级配置 struct。
    ///
    /// 元胞自动机平滑原理：
    ///   对每个 Stone/Air Block，统计其 8-neighbor（Moore 邻域）中 solid block 数量。
    ///   应用 B/S（Birth/Survival）规则迭代，平滑洞穴壁面。
    ///
    /// B5678/S45678 效果解释：
    ///   - Air 周围有 ≥5 个 solid 邻居 → Birth（填充小孔）
    ///   - Stone 周围有 &lt;4 个 solid 邻居 → Death（移除孤立/悬空方块）
    ///   - 迭代 3-5 次后洞穴壁面平滑、小噪点消失
    ///
    /// 为什么只处理 Stone 和 Air：
    ///   - Dirt 层保留作为洞穴顶部天然天花板
    ///   - 矿石等后续 Pass 产物不受影响
    ///   - 仅平滑地下洞穴区域
    ///
    /// 为什么需要临时 buffer：
    ///   CA 必须基于上一代状态计算下一代。边迭代边修改会导致
    ///   同一迭代内先修改的 cell 影响后修改的 cell 的邻居计数，
    ///   破坏 CA 的数学性质和确定性。
    /// </summary>
    [Serializable]
    public struct CellularAutomataPassConfig
    {
        /// <summary>
        /// CA 迭代次数。每次迭代读取上一代状态、写入下一代。
        /// 建议 2-5。更多迭代 → 更平滑但洞穴可能收缩过多。
        /// </summary>
        public int Iterations;

        /// <summary>
        /// Birth 阈值：Air block 周围 solid 邻居数 ≥ 此值时变为 Stone。
        /// B5678 中 B=5 即 birthThreshold=5。
        /// 越高 → 越难填充孔洞；越低 → 洞穴快速收缩。
        /// 范围 0-8。
        /// </summary>
        public int BirthThreshold;

        /// <summary>
        /// Death 阈值：Stone block 周围 solid 邻居数 &lt; 此值时变为 Air。
        /// S45678 中 S=4 即 deathThreshold=4（&lt;4 个邻居时死亡）。
        /// 越高 → 更多 Stone 被移除（更激进平滑）；越低 → 保留更多 Stone。
        /// 范围 0-8。
        /// </summary>
        public int DeathThreshold;

        // ───────────────────────────────
        //  默认
        // ───────────────────────────────

        /// <summary>
        /// B5678/S45678 — 经典洞穴平滑规则。
        /// 3 次迭代，适合大多数地下场景。
        /// </summary>
        public static CellularAutomataPassConfig Default => new CellularAutomataPassConfig
        {
            Iterations     = 3,
            BirthThreshold = 5,
            DeathThreshold = 4,
        };

        /// <summary>
        /// B5678/S345678 — 更激进平滑。
        /// 5 次迭代，保留更多 Stone（S=3: 只需 3 个邻居即可存活）。
        /// </summary>
        public static CellularAutomataPassConfig Smooth => new CellularAutomataPassConfig
        {
            Iterations     = 5,
            BirthThreshold = 5,
            DeathThreshold = 3,
        };

        /// <summary>
        /// B45678/S45678 — 快速填充 + 适度平滑。
        /// 4 次迭代，更容易填充小孔洞（B=4）。
        /// </summary>
        public static CellularAutomataPassConfig Aggressive => new CellularAutomataPassConfig
        {
            Iterations     = 4,
            BirthThreshold = 4,
            DeathThreshold = 4,
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 从此配置构建可执行的 CellularAutomataPass。
        /// WorldData 用于跨 Chunk 邻居查询（WorldDataNeighborLookup）。
        /// </summary>
        public readonly CellularAutomataPass Build(WorldData worldData)
        {
            return new CellularAutomataPass(worldData, this);
        }
    }

    // ═══════════════════════════════════════
    //  CellularAutomataPass
    // ═══════════════════════════════════════

    /// <summary>
    /// 元胞自动机平滑 Pass — 对洞穴/隧道执行迭代 B/S 规则平滑。
    ///
    /// 执行时机：Order=120（在 WormDiggerPass 之后、OrePass 之前）。
    ///
    /// 职责：
    ///   使用双缓冲（bufferA ↔ bufferB）执行多次 CA 迭代。
    ///   每次迭代基于上一代状态计算所有 cell 的下一代状态。
    ///   仅修改 Stone ↔ Air，保留 Dirt/矿石等。
    ///
    /// 8-neighbor（Moore 邻域）：
    ///   比 4-neighbor 更适合洞穴平滑 —— 能检测对角线方向的连通性，
    ///   避免产生棋盘格 artifact。
    ///
    /// 新世界使用迭代次数宽的 halo，读取相同阶段的确定性邻块数据。
    /// 只写回中央区块，因此与全区域同步迭代一致。旧世界保留边缘 clamp。
    /// </summary>
    public readonly struct CellularAutomataPass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        readonly WorldData worldData;
        readonly Func<ChunkCoordinate, ChunkData> beforeCA;
        readonly int iterations;
        readonly int birthThreshold;
        readonly int deathThreshold;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public CellularAutomataPass(WorldData worldData, CellularAutomataPassConfig config, Func<ChunkCoordinate, ChunkData> beforeCA = null)
        {
            this.worldData = worldData
                ?? throw new ArgumentNullException(nameof(worldData));
            this.beforeCA = beforeCA;
            iterations     = Math.Max(0, config.Iterations);
            birthThreshold = ClampThreshold(config.BirthThreshold);
            deathThreshold = ClampThreshold(config.DeathThreshold);
        }

        static int ClampThreshold(int t) => t < 0 ? 0 : (t > 8 ? 8 : t);

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "CellularAutomata";
        public uint   PassId => GenerationPassSeed.CellularAutomata;
        public int    Order  => 120;

        /// <summary>
        /// 执行 CA 平滑。双缓冲覆盖中央区块与 halo。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            int sizeX      = ctx.SizeX;
            int sizeY      = ctx.SizeY;
            int totalCells = sizeX * sizeY;

            if (iterations <= 0 || totalCells == 0)
                return GenerationPassResult.Ok;

            int halo = beforeCA == null ? 0 : iterations;
            int width = sizeX + halo * 2, height = sizeY + halo * 2;
            var src = new BlockData[width * height];
            var dst = new BlockData[src.Length];
            var neighbors = new System.Collections.Generic.Dictionary<ChunkCoordinate, ChunkData>();
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int lx = x - halo, ly = y - halo;
                if ((uint)lx < (uint)sizeX && (uint)ly < (uint)sizeY)
                    src[y * width + x] = ctx.ChunkData.Blocks.Raw[ly * sizeX + lx];
                else
                {
                    int wx = ctx.OriginX + lx, wy = ctx.OriginY + ly;
                    var pos = new ChunkCoordinate(WorldMath.FloorDiv(wx, sizeX), WorldMath.FloorDiv(wy, sizeY));
                    if (!neighbors.TryGetValue(pos, out var chunk)) { chunk = beforeCA(pos); neighbors.Add(pos, chunk); }
                    src[y * width + x] = chunk.Blocks.Raw[(wy - pos.y * sizeY) * sizeX + wx - pos.x * sizeX];
                }
            }
            for (int iter = 0; iter < iterations; iter++)
            {
                ApplyCellularAutomata(src, dst, width, height, ctx.OriginX - halo, ctx.OriginY - halo, birthThreshold, deathThreshold);
                (src, dst) = (dst, src);
            }
            for (int y = 0; y < sizeY; y++)
                Array.Copy(src, (y + halo) * width + halo, ctx.ChunkData.Blocks.Raw, y * sizeX, sizeX);
            if (ChunkGenerationDebugger.Enabled)
            {
                int solid = ChunkGenerationDebugger.CountSolid(
                    ctx.ChunkData.Blocks.Raw, totalCells);
                ChunkGenerationDebugger.RecordCA(ctx.ChunkData.Position, solid);
            }

            return GenerationPassResult.Ok;
        }

        // ═══════════════════════════════════════
        //  CA 核心：单次迭代
        // ═══════════════════════════════════════

        /// <summary>
        /// 执行一次 CA 迭代：从 src（上一代）读取，写入 dst（下一代）。
        ///
        /// 规则：
        ///   - Air (typeId==0):
        ///       aliveNeighbors >= birthThreshold → Stone
        ///       否则 → 保持 Air
        ///   - Stone:
        ///       aliveNeighbors &lt; deathThreshold → Air（死亡）
        ///       否则 → 保持 Stone
        ///   - 其他类型（Dirt/Ore/etc.）: 原样保留
        ///
        /// 邻居统计：
        ///   - Chunk 内部 → 从 src buffer 直接索引（快速路径）
        ///   - Chunk 边界外 → WorldDataNeighborLookup.GetTypeId
        ///   - 任意 typeId != 0 计为 alive
        /// </summary>
        static void ApplyCellularAutomata(
            BlockData[] src,
            BlockData[] dst,
            int sizeX, int sizeY,
            int originX, int originY,
            int birthThreshold, int deathThreshold)
        {
            for (int ly = 0; ly < sizeY; ly++)
            {
                int worldY = originY + ly;

                for (int lx = 0; lx < sizeX; lx++)
                {
                    int idx = ly * sizeX + lx;
                    BlockData current = src[idx];
                    ushort type = current.typeId;

                    // 仅处理 Stone 和 Air
                    if (type != (ushort)BlockType.Stone && type != 0)
                    {
                        dst[idx] = current;
                        continue;
                    }

                    int worldX = originX + lx;
                    int aliveCount = 0;

                    // ── 8-neighbor（Moore 邻域） ──
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;

                            int nlx = lx + dx;
                            int nly = ly + dy;

                            ushort neighborType;
                            if ((uint)nlx < (uint)sizeX && (uint)nly < (uint)sizeY)
                            {
                                // 快速路径：Chunk 内部，从 src buffer 读取
                                neighborType = src[nly * sizeX + nlx].typeId;
                            }
                            else
                            {
                                // Clamp 到本 Chunk 的边缘，避免生成结果依赖邻块加载顺序。
                                int edgeX = nlx < 0 ? 0 : (nlx >= sizeX ? sizeX - 1 : nlx);
                                int edgeY = nly < 0 ? 0 : (nly >= sizeY ? sizeY - 1 : nly);
                                neighborType = src[edgeY * sizeX + edgeX].typeId;
                            }

                            if (neighborType != 0)
                                aliveCount++;
                        }
                    }

                    // ── 应用 B/S 规则 ──
                    if (type == 0)
                    {
                        // Air → Birth?
                        dst[idx] = aliveCount >= birthThreshold
                            ? BlockData.Create(BlockType.Stone)
                            : current;
                    }
                    else // Stone
                    {
                        // Stone → Death?
                        dst[idx] = aliveCount < deathThreshold
                            ? BlockData.Air
                            : current;
                    }
                }
            }
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
            => $"CellularAutomataPass(iters={iterations}, B{birthThreshold}/S{deathThreshold})";
    }
}
