using System;
using System.Collections.Generic;

namespace RandomMap.Core
{
    /// <summary>
    /// 结构清单 — world-level 数据结构，存储所有已放置的 StructureInstance。
    ///
    /// 生命周期:
    ///   Phase 0: StructureReservePass.Execute() 创建并填充
    ///   Phase 1: StructurePass 查询 GetForChunk()
    ///   存档:   序列化为磁盘文件（world_structures.dat）
    ///
    /// 空间索引:
    ///   chunkIndex: Dictionary&lt;ChunkCoordinate, List&lt;int&gt;&gt;
    ///   每个 chunk 存储与之相交的所有结构在 allStructures 中的索引。
    ///   添加结构时更新索引，查询时 O(1)。
    ///
    /// 为什么需要空间索引而非线性扫描:
    ///   大世界可能有 5000+ 结构实例。每个 chunk 线性扫描 5000 次 AABB 检查
    ///   在 chunk 加载热路径上不可接受（5000 × 6 比较 × 100 chunks = 300 万次）。
    ///   空间索引将每次查询降到 O(N_chunk)，其中 N_chunk ≈ 0-5。
    ///
    /// 为什么用 List&lt;int&gt; 而非 List&lt;StructureInstance&gt;:
    ///   int 索引比 StructureInstance (28 bytes) 小，节省内存。
    ///   且避免同一 StructureInstance 出现在多个 chunk list 中时的复制。
    ///
    /// 线程安全: 构造完成后只读。无锁。
    /// </summary>
    public class StructureManifest
    {
        public int GenerationVersion = RandomMap.Generation.WorldGenerationProfile.CurrentVersion;
        /// <summary>所有已放置的结构实例（按放置顺序）。</summary>
        readonly List<StructureInstance> allStructures = new();

        /// <summary>Chunk → 与之相交的结构索引列表。</summary>
        readonly Dictionary<ChunkCoordinate, List<int>> chunkIndex = new();

        /// <summary>用于 GetForChunk 的空列表复用。</summary>
        static readonly List<StructureInstance> emptyResult = new();

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int TotalCount => allStructures.Count;
        public IReadOnlyList<StructureInstance> AllStructures => allStructures;

        // ───────────────────────────────
        //  添加
        // ───────────────────────────────

        /// <summary>
        /// 添加一个结构实例并更新空间索引。
        /// 调用顺序决定 InstanceIndex（第一个添加的为 #0）。
        /// StructureReservePass 按 Priority 降序放置，
        /// 因此高 Priority 结构先添加、先获得小索引。
        /// </summary>
        public void Add(StructureInstance instance)
        {
            int index = allStructures.Count;
            allStructures.Add(instance);

            // ── 更新空间索引 ──
            var bounds = instance.ReservedBounds;
            var ws = WorldSettings.Instance;
            int csx = ws.ChunkSizeX;
            int csy = ws.ChunkSizeY;

            // 计算结构覆盖的 chunk 范围
            // BlockMin → chunk index (floor division for negative coords)
            int minCX = FloorDiv(bounds.MinX, csx);
            int minCY = FloorDiv(bounds.MinY, csy);
            // BlockMax-1 因为 Max 是 exclusive
            int maxCX = FloorDiv(bounds.MaxX - 1, csx);
            int maxCY = FloorDiv(bounds.MaxY - 1, csy);

            for (int cy = minCY; cy <= maxCY; cy++)
            {
                for (int cx = minCX; cx <= maxCX; cx++)
                {
                    var chunk = new ChunkCoordinate(cx, cy);
                    if (!chunkIndex.TryGetValue(chunk, out var list))
                    {
                        list = new List<int>(2); // 大多数 chunk 只有 0-2 个结构
                        chunkIndex[chunk] = list;
                    }
                    list.Add(index);
                }
            }
        }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        /// <summary>
        /// 获取与指定 Chunk 相交的所有结构实例。
        ///
        /// 返回的 List 是只读引用 —— 调用方不可修改。
        /// 若无相交结构，返回空的 static 单例列表。
        ///
        /// 为什么返回 List 而非 new List:
        ///   避免每次查询分配新 List。调用方只读取，不需要副本。
        /// </summary>
        public IReadOnlyList<StructureInstance> GetForChunk(ChunkCoordinate chunk)
        {
            if (!chunkIndex.TryGetValue(chunk, out var indices) || indices.Count == 0)
                return emptyResult;

            // 将索引列表转换为结构实例列表（延迟分配，大多数 chunk 无结构）
            var result = new List<StructureInstance>(indices.Count);
            for (int i = 0; i < indices.Count; i++)
                result.Add(allStructures[indices[i]]);

            return result;
        }

        /// <summary>
        /// 获取与指定 Chunk 相交的结构数量（不含分配）。
        /// 用于快速的"是否需要执行 StructurePass"判断。
        /// </summary>
        public int CountForChunk(ChunkCoordinate chunk)
        {
            if (chunkIndex.TryGetValue(chunk, out var indices))
                return indices.Count;
            return 0;
        }

        // ───────────────────────────────
        //  统计
        // ───────────────────────────────

        /// <summary>按类型统计结构数量。</summary>
        public Dictionary<StructureType, int> CountByType()
        {
            var counts = new Dictionary<StructureType, int>();
            for (int i = 0; i < allStructures.Count; i++)
            {
                var t = allStructures[i].Type;
                counts.TryGetValue(t, out int c);
                counts[t] = c + 1;
            }
            return counts;
        }

        // ───────────────────────────────
        //  辅助
        // ───────────────────────────────

        /// <summary>
        /// 整数 floor division（C# 默认向零截断，负坐标需要向下取整）。
        /// 例如 FloorDiv(-1, 32) = -1（Chunk -1 覆盖 blocks -32..-1）。
        /// </summary>
        static int FloorDiv(int a, int b)
        {
            int q = a / b;
            // 若 a 为负且不能整除，商需要 -1
            if (a < 0 && a % b != 0)
                q--;
            return q;
        }

        public override string ToString()
            => $"StructureManifest[total={TotalCount}, indexedChunks={chunkIndex.Count}]";
    }
}
