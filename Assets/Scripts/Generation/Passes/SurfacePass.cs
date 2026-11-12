using RandomMap.Core;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  SurfacePass
    // ═══════════════════════════════════════

    /// <summary>
    /// 地表分析 Pass — 建立 ChunkSurfaceData 拓扑缓存。
    ///
    /// 执行时机：Order=300（Terrain→Cave→Ore→Surface）。
    ///          在所有地形修改 Pass 之后、地表修饰 Pass 之前。
    ///
    /// 职责：
    ///   逐列从 Chunk 顶部向下扫描，找到第一个非 Air Block，
    ///   将其 worldY 写入 ChunkSurfaceData.SurfaceY[localX]。
    ///   全 Air 列记为 int.MinValue。
    ///
    /// 这不是"生成地表"——地表已由 TerrainPass/CavePass 确定。
    /// 这是"分析并缓存地表位置"，为后续所有需要地表信息的 Pass 提供 O(1) 查询。
    ///
    /// 为什么需要专门的 SurfacePass：
    ///
    ///   如果每个后续 Pass 都自行扫描地表：
    ///     GrassPass:  扫描 32×32 = 1024 次比较
    ///     TreePass:   扫描 32×32 = 1024 次比较
    ///     SpawnPass:  扫描 32×32 = 1024 次比较
    ///     BiomePass:  扫描 32×32 = 1024 次比较
    ///     → 每个 Chunk 重复扫描 4 次 = 4096 次比较
    ///
    ///   使用 SurfacePass 缓存：
    ///     SurfacePass: 扫描 32×32 = 1024 次（一次性）
    ///     后续 Pass:   O(ChunkSizeX) = 32 次读取
    ///     → 每个 Chunk 总计 1024 + 32×N ≈ 1152（N=4 时）
    ///
    ///   更重要的是语义清晰：后续 Pass 不关心"如何找到地表"，
    ///   只关心"地表在哪里"。这是单一职责的体现。
    ///
    /// 为什么不需要配置：
    ///   地表分析是确定性操作 —— 给定相同的 ChunkData，结果永远相同。
    ///   无参数可调，不需要 Config 包装。
    ///
    /// Chunk 边界连续性：
    ///   SurfaceY 存储的是 worldY（绝对坐标），非 localY。
    ///   相邻 Chunk 的相邻列共享相同的绝对空间参考，
    ///   可无缝拼接形成连续的地表曲线。
    /// </summary>
    public readonly struct SurfacePass : IGenerationPass
    {
        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Surface";
        public uint   PassId => GenerationPassSeed.Surface;
        public int    Order  => 300;

        /// <summary>
        /// 全局单例。SurfacePass 无状态，所有 Chunk 可共享同一实例。
        /// </summary>
        public static readonly SurfacePass Instance = default;

        /// <summary>
        /// 执行地表分析。零分配。
        ///
        /// 逐列从顶部向下扫描第一个固体 Block，记录其 worldY。
        /// 只读取 Blocks，不修改任何 Block 数据。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originX = ctx.OriginX;
            int originY = ctx.OriginY;

            // ── 获取或创建 SurfaceData ──
            var surfaceData = ctx.ChunkData.SurfaceData;
            if (surfaceData == null)
            {
                surfaceData = new ChunkSurfaceData(sizeX);
                ctx.ChunkData.SurfaceData = surfaceData;
            }
            else
            {
                // 重生成场景：清空旧缓存
                surfaceData.Clear();
            }

            var raw = ctx.ChunkData.Blocks.Raw;

            // ── 逐列扫描 ──
            for (int lx = 0; lx < sizeX; lx++)
            {
                // 从 Chunk 顶部 (localY = sizeY-1) 向下扫描
                for (int ly = sizeY - 1; ly >= 0; ly--)
                {
                    // 使用 flat index 直接访问底层数组，避免二维索引开销
                    if (raw[ly * sizeX + lx].typeId != 0)
                    {
                        // 找到第一个非 Air Block → 记录 worldY
                        surfaceData[lx] = originY + ly;
                        break; // 退出内层循环，继续下一列
                    }
                }
                // 未找到 → 保持 int.MinValue（Clear() 已初始化）
            }

            return GenerationPassResult.Ok;
        }

        public override readonly string ToString() => "SurfacePass";
    }
}
