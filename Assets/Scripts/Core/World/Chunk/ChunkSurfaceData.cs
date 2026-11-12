using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 地表缓存 —— 每列最顶部固体 Block 的世界 Y 坐标。
    ///
    /// 这是世界拓扑缓存层，不是"生成地表"，而是"分析已生成的地形并建立快速索引"。
    ///
    /// 数据含义:
    ///   SurfaceY[localX] = 该列最顶部 typeId != Air 的 Block 的 worldY。
    ///   若整列为 Air（如全空 Chunk），值为 int.MinValue。
    ///
    /// 为什么需要这个缓存：
    ///   TerrainPass/CavePass/OrePass 生成完毕后，地表位置已确定。
    ///   后续大量 Pass 需要知道"地表在哪里"：
    ///     - GrassPass:   地表 Dirt → Grass
    ///     - TreePass:    地表上方生成树
    ///     - SpawnPass:   地表生成生物刷新点
    ///     - BiomePass:   地表高度决定温度/湿度
    ///     - WeatherPass: 雨雪只落到地表
    ///     - Lighting:    天光从地表向下衰减
    ///   如果每个 Pass 都重新扫描整个 Chunk 找地表，浪费 CPU。
    ///   SurfacePass 一次性扫描并缓存，后续 Pass O(1) 查询。
    ///
    /// 内存:
    ///   每个 Chunk 一个 int[ChunkSizeX]，默认 ChunkSizeX=32 → 128 字节。
    ///   10000 个已加载 Chunk → 约 1.2 MB。完全可以接受。
    /// </summary>
    public sealed class ChunkSurfaceData
    {
        /// <summary>
        /// 每列地表 worldY。索引 = localX (0 到 ChunkSizeX-1)。
        /// int.MinValue 表示该列无固体 Block（全 Air）。
        /// </summary>
        public readonly int[] SurfaceY;

        /// <summary>Chunk 宽度（== SurfaceY.Length）。</summary>
        public int Length => SurfaceY.Length;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public ChunkSurfaceData(int chunkSizeX)
        {
            SurfaceY = new int[chunkSizeX];
            Clear();
        }

        // ───────────────────────────────
        //  操作
        // ───────────────────────────────

        /// <summary>所有列重置为 int.MinValue（无地表）。</summary>
        public void Clear()
        {
            Array.Fill(SurfaceY, int.MinValue);
        }

        /// <summary>获取 localX 处的地表 worldY。</summary>
        public int GetSurfaceY(int localX) => SurfaceY[localX];

        /// <summary>
        /// 按 ref 索引器 —— 允许 SurfacePass 直接写入而无方法调用开销。
        /// </summary>
        public ref int this[int localX] => ref SurfaceY[localX];

        public override string ToString()
            => $"ChunkSurfaceData[len={Length}]";
    }
}
